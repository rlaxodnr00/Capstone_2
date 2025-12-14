using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

[System.Serializable]
public struct TurnPreviewData
{
    public enum SlotType
    {
        Character,   // 캐릭터
        RoundMarker, // 30라운드 종료
        BattleEvent  // 전투 이벤트 (번개, 함정 등)
    }

    public SlotType Type;
    public int ViewID;
    public float ActionValue;
    public bool IsMyTurn;

    // 이벤트 아이콘을 띄우기 위한 정보 (예: "Lightning", "HealArea")
    public string EventID;
}

/// <summary>
/// 속도 기반 턴 시스템을 관리합니다.
/// </summary>
public class TurnManager : MonoBehaviourPunCallbacks
{
    public static TurnManager Instance { get; private set; }

    [Header("Turn Settings")]
    [SerializeField] private float turnDurationSeconds = 30f;
    [SerializeField] private float timerUpdateInterval = 0.25f;

    [Header("Random Event Settings")]
    [SerializeField] private bool enableRandomTurnEvents = false;
    [SerializeField, Range(0f, 100f)] private float randomEventChancePercent = 20f;
    [SerializeField] private List<BattleEventDefinition> randomEventPool = new();
    [SerializeField] private CF_EventManager hazardEventManager;
    private bool hazardEventManagerMissingLogged;
    private string lastSyncedHazardEventId;

    [Header("Debug")]
    [SerializeField] private bool enableVerboseLogging = true;

    private const string LogPrefix = "[TurnManager]";
    private const string PropCurrentTurnView = "CurrentTurnView";
    private const string PropCurrentTurnEndTime = "CurrentTurnEnds";
    private const string PropActiveBattleEvent = "ActiveBattleEvent";
    private const string PropTurnNumber = "TurnNumber";
    private const string PropTurnPreview = "TurnPreview";
    private const string PropGameEnded = "GameEnded";
    private const string PropRoundInfo = "RoundInfo"; // 라운드 정보 동기화용
    private const string PropTimelineSeed = "TimelineSeed"; // TimelineCalculator 랜덤 시드

    private readonly List<GameObject> battleCharacters = new();

    private PhotonView photonView;
    private PhotonView currentTurnView;
    private GameObject currentTurnCharacter;
    private int currentTurnViewId = -1;

    public event Action<GameObject> OnTurnStarted;
    public event Action<float, float> OnTurnTimerChanged;
    public event Action<BattleEventState> OnBattleEventChanged;
    public event Action<int> OnTurnNumberChanged;
    public event Action<List<TurnPreviewData>> OnTurnPreviewUpdated; // 턴 미리보기 UI 갱신 이벤트
    public event Action<GameResult> OnGameEnded; // 게임 종료 이벤트
    public event Action<GameObject> OnTurnEnded; // [NEW] 턴 종료 이벤트

    // 턴 계산 및 게임 상태 변수
    private double currentTurnEndTime = -1;
    private float nextTimerBroadcastTime;
    private TimelineCalculator timelineCalculator; // 턴 계산기 (마스터 클라이언트만 사용)
    private bool isGameEnded = false;
    private bool gameEndProcessed = false; // 게임 종료 처리가 완료되었는지 추적

    // 랜덤 이벤트 및 턴 카운트 변수
    private BattleEventState activeBattleEvent;
    private int currentTurnNumber;
    
    // 라운드 정보 (비마스터 클라이언트용 동기화된 값)
    private int currentRound = 1;
    private float actionValueToNextRound = 0f;

    // 게임 종료 및 승패 판별 관련 Enum
    public enum GameResult
    {
        Win,
        Lose,
        Draw
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(Instance.gameObject);
        }
        Instance = this;
        photonView = GetComponent<PhotonView>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Log(string message)
    {
        Debug.Log($"{LogPrefix} {message}");
    }

    private void LogVerbose(string message)
    {
        if (!enableVerboseLogging) return;
        Log(message);
    }

    public void StartBattle(List<GameObject> allCharacters)
    {
        battleCharacters.Clear();
        battleCharacters.AddRange(allCharacters.Where(go => go != null));
        currentTurnNumber = 0;

        Log($"전투 시작: 총 {battleCharacters.Count}개의 캐릭터");

        if (enableVerboseLogging)
        {
            for (int i = 0; i < battleCharacters.Count; i++)
            {
                GameObject character = battleCharacters[i];
                PhotonView view = character != null ? character.GetComponent<PhotonView>() : null;
                LogVerbose($" - 캐릭터[{i}] {character?.name ?? "NULL"} / ViewID {(view != null ? view.ViewID.ToString() : "N/A")}");
            }
        }

        if (PhotonNetwork.IsMasterClient)
        {
            // [수정] 마스터 클라이언트가 시드를 생성하고 Room Properties에 저장
            int timelineSeed = EnsureTimelineSeed();
            
            timelineCalculator = new TimelineCalculator();
            // CharacterInitialData 리스트 생성
            var initialData = battleCharacters
                .Where(go => go != null && go.GetComponent<PhotonView>() != null)
                .Select(go => new CharacterInitialData
                {
                    CharacterID = go.GetComponent<PhotonView>().ViewID,
                    CharacterObject = go
                });

            timelineCalculator.Initialize(initialData, timelineSeed);
            Log($"타임라인 계산기 초기화 완료 (마스터, 시드: {timelineSeed})");

            StartNextTurn();

            if (enableRandomTurnEvents)
            {
                ValidateRandomEventPool();
            }
        }
        else
        {
            // [수정] 비마스터 클라이언트도 이미 설정된 턴 정보를 즉시 동기화
            SyncExistingTurnState();
        }
    }

    /// <summary>
    /// 마스터 클라이언트가 TimelineCalculator용 시드를 생성하고 Room Properties에 저장합니다.
    /// </summary>
    /// <returns>사용할 시드 값</returns>
    private int EnsureTimelineSeed()
    {
        // 이미 Room Properties에 시드가 있으면 사용
        if (PhotonNetwork.CurrentRoom != null && 
            PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropTimelineSeed, out var existingSeed) &&
            existingSeed is int seed)
        {
            LogVerbose($"기존 Timeline 시드 사용: {seed}");
            return seed;
        }

        // 새 시드 생성 (1 ~ int.MaxValue)
        int newSeed = UnityEngine.Random.Range(1, int.MaxValue);
        
        // Room Properties에 저장
        Hashtable props = new Hashtable
        {
            { PropTimelineSeed, newSeed }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        
        Log($"새 Timeline 시드 생성 및 저장: {newSeed}");
        return newSeed;
    }

    /// <summary>
    /// 비마스터 클라이언트가 게임 시작 시 이미 설정된 턴 정보를 동기화합니다.
    /// </summary>
    private void SyncExistingTurnState()
    {
        if (PhotonNetwork.CurrentRoom == null || PhotonNetwork.CurrentRoom.CustomProperties == null)
        {
            LogVerbose("룸 프로퍼티가 아직 준비되지 않았습니다. 나중에 다시 시도합니다.");
            return;
        }

        Hashtable props = PhotonNetwork.CurrentRoom.CustomProperties;
        
        // 현재 턴 정보 동기화
        if (props.ContainsKey(PropCurrentTurnView))
        {
            int viewId = (int)props[PropCurrentTurnView];
            ResolveCurrentTurn(viewId);
            LogVerbose($"기존 턴 정보 동기화: ViewID {viewId}");
        }

        // 턴 종료 시간 동기화
        if (props.ContainsKey(PropCurrentTurnEndTime))
        {
            double endTime = Convert.ToDouble(props[PropCurrentTurnEndTime]);
            ResolveCurrentTurnEndTime(endTime);
        }

        // 턴 번호 동기화
        if (props.ContainsKey(PropTurnNumber))
        {
            int turnNum = Convert.ToInt32(props[PropTurnNumber]);
            ResolveTurnNumber(turnNum);
        }

        // 턴 미리보기 동기화
        if (props.ContainsKey(PropTurnPreview))
        {
            string serializedPreview = props[PropTurnPreview] as string;
            if (!string.IsNullOrEmpty(serializedPreview))
            {
                List<TurnPreviewData> previewList = DeserializeTurnPreview(serializedPreview);
                OnTurnPreviewUpdated?.Invoke(previewList);
            }
        }

        // 배틀 이벤트 동기화
        if (props.ContainsKey(PropActiveBattleEvent))
        {
            ResolveActiveBattleEvent(props[PropActiveBattleEvent]);
        }

        // 라운드 정보 동기화
        if (props.ContainsKey(PropRoundInfo))
        {
            ResolveRoundInfo(props[PropRoundInfo] as string);
        }
    }

    /// <summary>
    /// Room Custom Properties에서 받은 라운드 정보를 파싱하여 저장합니다.
    /// </summary>
    private void ResolveRoundInfo(string roundInfoJson)
    {
        if (string.IsNullOrEmpty(roundInfoJson)) return;

        try
        {
            // JSON 파싱: {"round":1,"value":78.5}
            // 간단한 파싱 (JsonUtility 사용)
            var wrapper = JsonUtility.FromJson<RoundInfoWrapper>(roundInfoJson);
            if (wrapper != null)
            {
                currentRound = wrapper.round;
                actionValueToNextRound = wrapper.value;
                LogVerbose($"라운드 정보 동기화: 라운드 {currentRound}, 행동값 {actionValueToNextRound:F1}");
            }
        }
        catch (System.Exception e)
        {
            Log($"라운드 정보 파싱 실패: {e.Message}, JSON: {roundInfoJson}");
        }
    }

    public int GetCurrentTurnNumber()
    {
        return currentTurnNumber;
    }

    /// <summary>
    /// 현재 라운드 정보와 다음 라운드까지의 행동 값을 반환합니다.
    /// </summary>
    /// <returns>튜플: (현재 라운드 번호, 다음 라운드까지 남은 행동 값). timelineCalculator가 없으면 동기화된 값 반환</returns>
    public (int currentRound, float actionValueToNextRound)? GetRoundInfo()
    {
        // 마스터 클라이언트는 TimelineCalculator에서 직접 가져옴
        if (timelineCalculator != null)
        {
            var info = timelineCalculator.GetRoundInfo();
            // 로컬에도 저장 (동기화)
            currentRound = info.currentRound;
            actionValueToNextRound = info.actionValueToNextRound;
            return info;
        }
        
        // 비마스터 클라이언트는 동기화된 값 반환
        return (currentRound, actionValueToNextRound);
    }

    public void StartNextTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("StartNextTurn은 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        // 게임 종료 상태 확인
        if (isGameEnded)
        {
            LogVerbose("게임이 이미 종료되어 턴을 시작하지 않습니다.");
            return;
        }

        if (timelineCalculator == null)
        {
            Log("TimelineCalculator가 초기화되지 않았습니다.");
            return;
        }

        // 게임 종료 조건 확인 (HEAD 기능)
        if (CheckGameEndConditions())
        {
            Log($"게임 종료 조건 도달 (라운드: {timelineCalculator.GetCurrentRound()}). 게임 종료 처리합니다.");
            HandleGameEnd();
            return;
        }

        // 턴 계산기에서 다음 턴 ID를 가져옵니다.
        int nextTurnViewID = timelineCalculator.GetNextTurnCharacterID();
        if (nextTurnViewID == -1)
        {
            Log("턴 큐가 비었습니다. 턴을 시작할 수 없습니다.");
            return;
        }

        LogVerbose($"다음 턴 ID: {nextTurnViewID} (라운드: {timelineCalculator.GetCurrentRound()})");

        PhotonView view = PhotonView.Find(nextTurnViewID);
        if (view == null)
        {
            Log($"ViewID {nextTurnViewID}를 찾을 수 없어 턴을 스킵합니다. (캐릭터 사망 또는 퇴장 가능성)");
            StartNextTurn();
            return;
        }

        // 턴 미리보기 정보 생성 (대기열 5개 표시)
        List<TurnPreviewData> turnPreviewList = timelineCalculator.GetTurnPreview(nextTurnViewID, 6);

        // 턴 전파
        BroadcastCurrentTurn(view.gameObject, view, turnPreviewList);

        // 랜덤 이벤트 처리 추가
        if (enableRandomTurnEvents)
        {
            HandleRandomEventAtTurnStart();
        }
    }

    // [병합] 매개변수: HEAD 방식(GameObject, View, List) + 내부 로직: Remote 방식(TurnNumber) 포함
    private void BroadcastCurrentTurn(GameObject character, PhotonView view, List<TurnPreviewData> turnPreviewList)
    {
        currentTurnCharacter = character;
        currentTurnView = view;
        currentTurnViewId = view.ViewID;

        double endTime = PhotonNetwork.Time + turnDurationSeconds;
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;

        // 턴 횟수 증가 로직
        currentTurnNumber = Mathf.Max(0, currentTurnNumber) + 1;
        OnTurnNumberChanged?.Invoke(currentTurnNumber);

        // TurnPreviewData를 직렬화 가능한 형태로 변환
        string serializedPreview = SerializeTurnPreview(turnPreviewList);

        // 라운드 정보 가져오기 (마스터 클라이언트만 가능)
        int roundInfoCurrentRound = 1;
        float roundInfoActionValue = 0f;
        if (timelineCalculator != null)
        {
            var roundInfo = timelineCalculator.GetRoundInfo();
            roundInfoCurrentRound = roundInfo.currentRound;
            roundInfoActionValue = roundInfo.actionValueToNextRound;
            // 로컬에도 저장 (마스터 클라이언트)
            currentRound = roundInfoCurrentRound;
            actionValueToNextRound = roundInfoActionValue;
        }

        // 라운드 정보를 직렬화 (JSON 형식: "{\"round\":1,\"value\":78.5}")
        string roundInfoJson = $"{{\"round\":{roundInfoCurrentRound},\"value\":{roundInfoActionValue}}}";

        Hashtable props = new Hashtable
        {
            { PropCurrentTurnView, currentTurnViewId },
            { PropCurrentTurnEndTime, endTime },
            { PropTurnPreview, serializedPreview }, // [HEAD] 미리보기 (JSON 문자열)
            { PropTurnNumber, currentTurnNumber },          // [Remote] 턴 횟수
            { PropRoundInfo, roundInfoJson }                // [NEW] 라운드 정보 (JSON 문자열)
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        Log($"현재 턴 ViewID: {currentTurnViewId}, 종료 예정 시각: {endTime:F3}, 턴 수: {currentTurnNumber}, 라운드: {roundInfoCurrentRound}, 행동값: {roundInfoActionValue:F1}");

        // 로컬에서 즉시 UI 업데이트
        OnTurnPreviewUpdated?.Invoke(turnPreviewList);
        NotifyTimerChanged();
    }

    // [Remote] 랜덤 이벤트 관련 메서드들
    private void HandleRandomEventAtTurnStart()
    {
        if (!PhotonNetwork.IsMasterClient) return;

        if (activeBattleEvent != null)
        {
            if (currentTurnNumber < activeBattleEvent.StartTurn) return;

            int eventEndTurn = Mathf.Max(activeBattleEvent.EndTurn, activeBattleEvent.StartTurn + 1);
            if (currentTurnNumber < eventEndTurn)
            {
                activeBattleEvent.RemainingTurns = Mathf.Max(0, eventEndTurn - currentTurnNumber);
                BroadcastActiveBattleEvent(activeBattleEvent);
                return;
            }

            ClearActiveBattleEvent();
            return;
        }

        if (randomEventPool == null || randomEventPool.Count == 0) return;
        if (!TryResolveHazardEventManager()) return;
        if (hazardEventManager != null && hazardEventManager.HasActiveOrPendingEventForTurn(currentTurnNumber)) return;

        if (UnityEngine.Random.value * 100f > randomEventChancePercent) return;

        BattleEventDefinition pickedDefinition = PickRandomEventDefinition();
        if (pickedDefinition == null) return;

        if (!TryScheduleHazardEvent(pickedDefinition, out int scheduledDuration, out int scheduledStartTurn)) return;

        BattleEventState newState = BattleEventState.FromDefinition(pickedDefinition);
        newState.RemainingTurns = scheduledDuration;
        newState.StartTurn = scheduledStartTurn;
        newState.EndTurn = scheduledStartTurn + scheduledDuration;
        if (timelineCalculator != null && !string.IsNullOrWhiteSpace(newState.EventId))
        {
            timelineCalculator.ScheduleEvent(newState.StartTurn, newState.EventId);
            RefreshTimelinePreview();
        }
        BroadcastActiveBattleEvent(newState);
    }

    private bool TryResolveHazardEventManager()
    {
        if (hazardEventManager != null) return true;
        hazardEventManager = CF_EventManager.Instance;
        if (hazardEventManager == null)
            hazardEventManager = FindFirstObjectByType<CF_EventManager>(FindObjectsInactive.Include);

        if (hazardEventManager == null)
        {
            if (!hazardEventManagerMissingLogged)
            {
                LogVerbose("CF_EventManager 참조를 찾을 수 없어 랜덤 이벤트가 비활성화됩니다.");
                hazardEventManagerMissingLogged = true;
            }
            return false;
        }
        hazardEventManagerMissingLogged = false;
        return true;
    }

    private bool TryScheduleHazardEvent(BattleEventDefinition definition, out int scheduledDuration, out int scheduledStartTurn)
    {
        scheduledDuration = 0;
        scheduledStartTurn = 0;
        if (definition == null || !TryResolveHazardEventManager() || definition.HazardDefinition == null) return false;

        HazardEventDef runtimeDef = ScriptableObject.Instantiate(definition.HazardDefinition);
        scheduledStartTurn = Mathf.Max(1, currentTurnNumber + 1);
        runtimeDef.startTurn = scheduledStartTurn;

        int configuredDuration = definition.DurationTurns > 0 ? definition.DurationTurns : runtimeDef.durationTurns;
        runtimeDef.durationTurns = Mathf.Max(1, configuredDuration);
        scheduledDuration = runtimeDef.durationTurns;

        if (!string.IsNullOrWhiteSpace(definition.EventId)) runtimeDef.eventId = definition.EventId;

        hazardEventManager.Schedule(runtimeDef);
        LogVerbose($"랜덤 Hazard 이벤트 설정: {runtimeDef.eventId}");
        return true;
    }

    private void ValidateRandomEventPool()
    {
        if (randomEventPool == null) return;
        for (int i = 0; i < randomEventPool.Count; i++)
        {
            if (randomEventPool[i] == null) Log($"RandomEventPool[{i}] 비어있음");
            else if (randomEventPool[i].HazardDefinition == null) Log($"RandomEventPool[{i}] HazardDefinition 없음");
        }
    }

    private void SyncHazardEventForState(BattleEventState state)
    {
        if (state == null || string.IsNullOrWhiteSpace(state.EventId))
        {
            CancelSyncedHazardEvent();
            return;
        }
        if (!TryResolveHazardEventManager()) return;
        if (hazardEventManager.IsActive(state.EventId) || hazardEventManager.IsScheduled(state.EventId))
        {
            lastSyncedHazardEventId = state.EventId;
            return;
        }

        BattleEventDefinition definition = FindRandomEventDefinition(state.EventId);
        if (definition == null || definition.HazardDefinition == null) return;

        int targetStartTurn = state.StartTurn > 0 ? state.StartTurn : Mathf.Max(1, currentTurnNumber + 1);
        HazardEventDef runtimeDef = ScriptableObject.Instantiate(definition.HazardDefinition);
        runtimeDef.startTurn = targetStartTurn;
        runtimeDef.durationTurns = Mathf.Max(1, state.RemainingTurns);
        if (!string.IsNullOrWhiteSpace(state.EventId)) runtimeDef.eventId = state.EventId;

        hazardEventManager.Schedule(runtimeDef);
        if (PhotonNetwork.IsMasterClient && timelineCalculator != null && !string.IsNullOrWhiteSpace(state.EventId))
        {
            timelineCalculator.ScheduleEvent(targetStartTurn, state.EventId);
            RefreshTimelinePreview();
        }
        lastSyncedHazardEventId = state.EventId;
    }

    private void CancelSyncedHazardEvent()
    {
        if (string.IsNullOrEmpty(lastSyncedHazardEventId)) return;
        if (TryResolveHazardEventManager()) hazardEventManager.Cancel(lastSyncedHazardEventId);
        if (timelineCalculator != null)
        {
            timelineCalculator.UnscheduleEvent(lastSyncedHazardEventId);
            RefreshTimelinePreview();
        }
        lastSyncedHazardEventId = null;
    }

    private BattleEventDefinition FindRandomEventDefinition(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId) || randomEventPool == null) return null;
        return randomEventPool.FirstOrDefault(d => d != null && string.Equals(d.EventId, eventId, StringComparison.OrdinalIgnoreCase));
    }

    private void BroadcastActiveBattleEvent(BattleEventState state)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (state == null) { ClearActiveBattleEvent(); return; }

        activeBattleEvent = state;
        Hashtable props = new Hashtable { { PropActiveBattleEvent, state.ToHashtable() } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        OnBattleEventChanged?.Invoke(activeBattleEvent);
    }

    private void ClearActiveBattleEvent()
    {
        if (activeBattleEvent != null && timelineCalculator != null && !string.IsNullOrWhiteSpace(activeBattleEvent.EventId))
        {
            timelineCalculator.UnscheduleEvent(activeBattleEvent.EventId);
            RefreshTimelinePreview();
        }
        activeBattleEvent = null;
        Hashtable props = new Hashtable { { PropActiveBattleEvent, null } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        OnBattleEventChanged?.Invoke(null);
    }

    private BattleEventDefinition PickRandomEventDefinition()
    {
        if (randomEventPool == null || randomEventPool.Count == 0) return null;

        // [수정] EventId가 비어있지 않은 유효한 이벤트만 대상으로 가중치를 계산합니다.
        var validEvents = randomEventPool.Where(d => d != null && d.HazardDefinition != null && !string.IsNullOrWhiteSpace(d.EventId)).ToList();

        float totalWeight = validEvents.Sum(d => d.Weight);
        if (totalWeight <= 0f)
        {
            return null; // 유효한 이벤트가 없으면 null을 반환합니다.
        }

        float roll = UnityEngine.Random.value * totalWeight;
        float accumulator = 0f;
        foreach (var def in validEvents)
        {
            if (def == null || def.Weight <= 0f || def.HazardDefinition == null) continue;
            accumulator += def.Weight;
            if (roll <= accumulator) return def;
        }
        return validEvents.LastOrDefault(); // 만약의 경우를 대비해 마지막 유효한 이벤트를 반환합니다.
    }

    public void EndTurn()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        currentTurnEndTime = -1;
        NotifyTimerChanged();
        FinishCurrentTurnAndProceed();
    }

    public void RequestEndTurn()
    {
        if (isGameEnded || !IsLocalPlayersTurn() || photonView == null) return;
        photonView.RPC(nameof(RPC_RequestEndTurn), RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RPC_RequestEndTurn(PhotonMessageInfo messageInfo)
    {
        if (!PhotonNetwork.IsMasterClient || currentTurnView == null) return;
        if (currentTurnView.OwnerActorNr != messageInfo.Sender.ActorNumber) return;
        EndTurn();
    }

    public bool IsLocalPlayersTurn() => currentTurnView != null && currentTurnView.IsMine;
    public PhotonView GetCurrentTurnView() => currentTurnView;
    public bool IsCurrentTurn(PhotonView view) => view != null && currentTurnView != null && view.ViewID == currentTurnViewId;
    public bool IsCurrentTurn(GameObject character) => character != null && IsCurrentTurn(character.GetComponent<PhotonView>());

    private void FinishCurrentTurnAndProceed()
    {
        var endedCharacter = currentTurnCharacter;
        OnTurnEnded?.Invoke(endedCharacter);
        StartNextTurn();
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        // 모든 키 확인
        bool turnViewChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnView);
        bool endTimeChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnEndTime);
        bool previewChanged = propertiesThatChanged.ContainsKey(PropTurnPreview); // HEAD
        bool gameEndedChanged = propertiesThatChanged.ContainsKey(PropGameEnded); // HEAD
        bool eventChanged = propertiesThatChanged.ContainsKey(PropActiveBattleEvent); // Remote
        bool turnNumberChanged = propertiesThatChanged.ContainsKey(PropTurnNumber); // Remote
        bool roundInfoChanged = propertiesThatChanged.ContainsKey(PropRoundInfo); // 라운드 정보

        if (!turnViewChanged && !endTimeChanged && !previewChanged && !gameEndedChanged && !eventChanged && !turnNumberChanged && !roundInfoChanged) return;

        //데이터를 먼저 갱신합니다. (순서 중요)
        if (turnViewChanged) ResolveCurrentTurn((int)propertiesThatChanged[PropCurrentTurnView]);
        if (endTimeChanged) ResolveCurrentTurnEndTime(Convert.ToDouble(propertiesThatChanged[PropCurrentTurnEndTime]));

        if (gameEndedChanged)
        {
            bool gameEnded = propertiesThatChanged.ContainsKey(PropGameEnded) && 
                            propertiesThatChanged[PropGameEnded] != null &&
                            (bool)propertiesThatChanged[PropGameEnded];
            if (gameEnded && !isGameEnded) 
            {
                ProcessGameEnd();
            }
        }

        if (eventChanged) ResolveActiveBattleEvent(propertiesThatChanged[PropActiveBattleEvent]);
        if (turnNumberChanged) ResolveTurnNumber(Convert.ToInt32(propertiesThatChanged[PropTurnNumber]));
        if (roundInfoChanged) ResolveRoundInfo(propertiesThatChanged[PropRoundInfo] as string);
        //모든 데이터가 최신화된 후, 마지막에 UI 갱신 이벤트를 보냅니다.
        if (previewChanged)
        {
            string serializedPreview = propertiesThatChanged[PropTurnPreview] as string;
            if (!string.IsNullOrEmpty(serializedPreview))
            {
                List<TurnPreviewData> previewList = DeserializeTurnPreview(serializedPreview);
                OnTurnPreviewUpdated?.Invoke(previewList);
            }
        }
    }

    private void ResolveCurrentTurn(int viewId)
    {
        currentTurnViewId = viewId;
        if (viewId <= 0)
        {
            currentTurnView = null;
            currentTurnCharacter = null;
            currentTurnEndTime = -1;
            NotifyTimerChanged();
            return;
        }
        PhotonView view = PhotonView.Find(viewId);
        if (view == null)
        {
            LogVerbose($"ViewID {viewId}를 즉시 찾을 수 없어 대기 코루틴을 시작합니다.");
            StartCoroutine(WaitForViewResolution(viewId));
        }
        else
        {
            UpdateCurrentTurn(view);
        }
    }

    private void ResolveTurnNumber(int turnNumber)
    {
        if (turnNumber > currentTurnNumber)
        {
            currentTurnNumber = turnNumber;
            OnTurnNumberChanged?.Invoke(currentTurnNumber);
        }
    }

    private IEnumerator WaitForViewResolution(int viewId)
    {
        float timeout = 5f; // [수정] 타임아웃을 5초로 증가
        float elapsed = 0f;
        float checkInterval = 0.1f; // 0.1초마다 체크
        
        while (elapsed < timeout)
        {
            PhotonView view = PhotonView.Find(viewId);
            if (view != null)
            {
                LogVerbose($"ViewID {viewId} 찾기 성공 (대기 시간: {elapsed:F2}초)");
                UpdateCurrentTurn(view);
                yield break;
            }
            
            elapsed += checkInterval;
            yield return new WaitForSeconds(checkInterval);
        }
        
        Log($"ViewID {viewId} 찾기 실패 (타임아웃: {timeout}초). 턴 정보가 불완전할 수 있습니다.");
        
        // [수정] 타임아웃 후에도 ViewID는 유지하여 나중에 찾을 수 있도록 함
        // currentTurnViewId는 이미 설정되어 있으므로, 나중에 OnRoomPropertiesUpdate에서 다시 시도할 수 있음
    }

    private void UpdateCurrentTurn(PhotonView view)
    {
        currentTurnView = view;
        currentTurnCharacter = view.gameObject;
        TryRegenerateTurnAP(currentTurnCharacter);
        OnTurnStarted?.Invoke(currentTurnCharacter);
        NotifyTimerChanged();
    }

    private void ResolveActiveBattleEvent(object rawValue)
    {
        if (rawValue is Hashtable eventTable)
        {
            activeBattleEvent = BattleEventState.FromHashtable(eventTable);
            OnBattleEventChanged?.Invoke(activeBattleEvent);
            SyncHazardEventForState(activeBattleEvent);
        }
        else
        {
            activeBattleEvent = null;
            OnBattleEventChanged?.Invoke(null);
            CancelSyncedHazardEvent();
        }
    }

    private void ResolveCurrentTurnEndTime(double endTime)
    {
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;
        NotifyTimerChanged();
    }

    // 현재 턴 캐릭터의 AP를 턴 시작 시 회복
    private void TryRegenerateTurnAP(GameObject character)
    {
        if (character == null) return;
        var characterAP = character.GetComponent<CharacterAP>();
        if (characterAP == null) return;
        characterAP.RegenerateAPPerTurn();
    }

    private void Update()
    {
        if (isGameEnded) return;
        if (currentTurnEndTime <= 0 || currentTurnView == null) return;

        if (Time.unscaledTime >= nextTimerBroadcastTime)
        {
            NotifyTimerChanged();
            nextTimerBroadcastTime = Time.unscaledTime + timerUpdateInterval;
        }

        if (PhotonNetwork.IsMasterClient && GetRemainingTurnTime() <= 0f)
        {
            currentTurnEndTime = -1;
            NotifyTimerChanged();
            FinishCurrentTurnAndProceed();
        }
    }

    public float GetRemainingTurnTime()
    {
        if (currentTurnEndTime <= 0) return 0f;
        double remaining = currentTurnEndTime - PhotonNetwork.Time;
        return remaining > 0 ? (float)remaining : 0f;
    }
    public float GetTurnDurationSeconds() => turnDurationSeconds;

    private void NotifyTimerChanged()
    {
        float remaining = Mathf.Max(0f, GetRemainingTurnTime());
        OnTurnTimerChanged?.Invoke(remaining, turnDurationSeconds);
    }

    // [HEAD] RPC 속도 변경 유지
    [PunRPC]
    private void RPC_NotifySpeedChange(int viewID, float newSpeed)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (timelineCalculator == null) return;

        Log($"속도 변경 감지: ViewID {viewID}, 새 속도 {newSpeed}");
        timelineCalculator.UpdateCharacterSpeed(viewID, newSpeed);

        // 현재 턴 캐릭터 ID 가져오기
        RefreshTimelinePreview();
    }

    private void RefreshTimelinePreview()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (timelineCalculator == null) return;

        int currentActorID = currentTurnViewId > 0 ? currentTurnViewId : -1;
        List<TurnPreviewData> updatedPreviewList = timelineCalculator.GetTurnPreview(currentActorID, 6);
        string serializedPreview = SerializeTurnPreview(updatedPreviewList);
        
        // 라운드 정보도 함께 업데이트
        var roundInfo = timelineCalculator.GetRoundInfo();
        currentRound = roundInfo.currentRound;
        actionValueToNextRound = roundInfo.actionValueToNextRound;
        string roundInfoJson = $"{{\"round\":{roundInfo.currentRound},\"value\":{roundInfo.actionValueToNextRound}}}";
        
        Hashtable props = new Hashtable 
        { 
            { PropTurnPreview, serializedPreview },
            { PropRoundInfo, roundInfoJson }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        OnTurnPreviewUpdated?.Invoke(updatedPreviewList);
    }

    public void RequestSpeedChange(int viewID, float newSpeed)
    {
        photonView.RPC(nameof(RPC_NotifySpeedChange), RpcTarget.MasterClient, viewID, newSpeed);
    }

    /// <summary>
    /// 캐릭터를 전투에서 제거합니다 (사망 시 호출)
    /// </summary>
    /// <param name="character">제거할 캐릭터 GameObject</param>
    public void RemoveCharacterFromBattle(GameObject character)
    {
        if (character == null) return;

        PhotonView view = character.GetComponent<PhotonView>();
        if (view == null) return;

        int viewID = view.ViewID;

        // battleCharacters 리스트에서 제거
        battleCharacters.RemoveAll(go => go == character);

        // 마스터 클라이언트만 TimelineCalculator에서 제거
        if (PhotonNetwork.IsMasterClient && timelineCalculator != null)
        {
            timelineCalculator.RemoveCharacter(viewID);
            Log($"캐릭터 제거: ViewID {viewID}");

            // 게임 종료 조건 즉시 체크 (팀 전멸 확인)
            if (!isGameEnded && CheckGameEndConditions())
            {
                Log($"캐릭터 사망으로 인한 게임 종료 조건 도달");
                HandleGameEnd();
                return; // 게임 종료 시 더 이상 처리하지 않음
            }

            // 현재 턴이 이 캐릭터라면 다음 턴으로 진행
            if (currentTurnViewId == viewID)
            {
                Log($"현재 턴 캐릭터가 사망했습니다. 다음 턴으로 진행합니다.");
                EndTurn(); // 현재 턴을 즉시 종료하고 다음 턴을 시작합니다.
            }
            else
            {
                // 턴 미리보기 갱신
                RefreshTimelinePreview();
            }
        }
    }

    /// <summary>
    /// 게임 종료 조건을 즉시 체크합니다 (외부에서 호출 가능).
    /// </summary>
    public bool CheckGameEndConditionsImmediate()
    {
        if (isGameEnded) return true;
        return CheckGameEndConditions();
    }

    #region 게임 종료 및 승패 판별 (HEAD 기능)
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        // 이미 게임이 끝났으면 무시
        if (isGameEnded) return;

        Log($"플레이어 {otherPlayer.NickName} 님이 퇴장하셨습니다.");

        // 1:1 게임이므로, 상대가 나갔고 내가 방장(Master)이 되었다면
        // 즉시 게임 종료 처리를 진행 (남은 나의 승리)
        if (PhotonNetwork.IsMasterClient)
        {
            // 1. 방 닫기
            PhotonNetwork.CurrentRoom.IsOpen = false;
            PhotonNetwork.CurrentRoom.IsVisible = false;

            // 2. 강제로 게임 종료 플래그 설정 (CheckGameEndConditions가 true가 되도록 유도하거나 직접 호출)
            Hashtable props = new Hashtable { { "GameEnded", true } };
            PhotonNetwork.CurrentRoom.SetCustomProperties(props);

            // *참고: 상대가 나가면 캐릭터가 사라질 수 있으므로, 
            // DetermineGameResult()가 꼬일 수 있음.
            // 여기서 바로 승리 UI를 띄우거나, 상대 캐릭터를 강제로 Kill 처리하는 것이 좋음.
        }
    }

    private bool CheckGameEndConditions()
    {
        if (isGameEnded) return true;
        
        // 팀 전멸 체크를 먼저 수행 (우선순위)
        if (CheckTeamAllDead())
        {
            Log("게임 종료 조건 도달: 한 팀 전멸");
            return true;
        }
        
        // [수정] 라운드 기반 게임 종료 조건 체크 (더 정확함)
        if (timelineCalculator != null)
        {
            // TimelineCalculator의 IsGameEndConditionMet()가 이미 라운드 체크를 포함하므로 직접 호출
            if (timelineCalculator.IsGameEndConditionMet())
            {
                int currentRound = timelineCalculator.GetCurrentRound();
                Log($"게임 종료 조건 도달: 라운드 {currentRound}");
                return true;
            }
        }
        
        // 비마스터 클라이언트는 동기화된 라운드 정보로 체크
        if (!PhotonNetwork.IsMasterClient)
        {
            // 20라운드 도달 시 종료 (20라운드가 시작되면 종료)
            if (currentRound >= 20)
            {
                Log($"게임 종료 조건 도달: 라운드 {currentRound} (비마스터, 20라운드 도달)");
                return true;
            }
        }
        
        return false;
    }

    private bool CheckTeamAllDead()
    {
        TeamManager teamManager = FindObjectOfType<TeamManager>();
        if (teamManager == null)
        {
            Log("CheckTeamAllDead: TeamManager를 찾을 수 없습니다.");
            return false;
        }

        // TeamManager의 GetAllSpawnedCharacters()를 사용하여 모든 스폰된 캐릭터 확인
        // battleCharacters는 이미 제거된 캐릭터를 포함하지 않을 수 있으므로
        // TeamManager에서 직접 가져온 리스트를 사용합니다.
        List<GameObject> allSpawnedCharacters = teamManager.GetAllSpawnedCharacters();
        
        if (allSpawnedCharacters == null || allSpawnedCharacters.Count == 0)
        {
            Log("CheckTeamAllDead: 스폰된 캐릭터가 없습니다.");
            return false;
        }

        Dictionary<TeamManager.TeamSide, int> aliveCountByTeam = new Dictionary<TeamManager.TeamSide, int>();
        Dictionary<TeamManager.TeamSide, int> totalCountByTeam = new Dictionary<TeamManager.TeamSide, int>();

        // 모든 스폰된 캐릭터를 확인
        foreach (GameObject character in allSpawnedCharacters)
        {
            if (character == null) continue;
            
            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null) continue;
            
            int ownerActorNr = view.OwnerActorNr;
            if (!teamManager.PlayerTeams.TryGetValue(ownerActorNr, out TeamManager.TeamSide team))
            {
                Log($"CheckTeamAllDead: Actor#{ownerActorNr}의 팀 정보를 찾을 수 없습니다.");
                continue;
            }

            if (!totalCountByTeam.ContainsKey(team))
            {
                totalCountByTeam[team] = 0;
                aliveCountByTeam[team] = 0;
            }
            
            totalCountByTeam[team]++;
            
            CharacterHealth health = character.GetComponent<CharacterHealth>();
            if (health != null && !health.IsDead())
            {
                aliveCountByTeam[team]++;
            }
        }

        // 각 팀의 생존 여부 확인
        foreach (var team in totalCountByTeam.Keys)
        {
            int total = totalCountByTeam[team];
            int alive = aliveCountByTeam.ContainsKey(team) ? aliveCountByTeam[team] : 0;
            
            Log($"CheckTeamAllDead: 팀 {team} - 전체: {total}, 생존: {alive}");
            
            if (total > 0 && alive == 0)
            {
                Log($"게임 종료 조건: 팀 {team} 전멸 (전체 {total}명 중 생존 0명)");
                return true;
            }
        }
        
        return false;
    }

    private void HandleGameEnd()
    {
        if (isGameEnded || !PhotonNetwork.IsMasterClient) 
        {
            Log($"HandleGameEnd: 게임이 이미 종료되었거나 마스터 클라이언트가 아닙니다. isGameEnded={isGameEnded}, IsMasterClient={PhotonNetwork.IsMasterClient}");
            return;
        }
        
        Log("HandleGameEnd: 게임 종료 처리 시작");
        
        // 게임 종료 플래그 먼저 설정 (중복 호출 방지)
        isGameEnded = true;
        
        // 방 닫기 및 게임 종료 상태 동기화
        PhotonNetwork.CurrentRoom.IsOpen = false;
        PhotonNetwork.CurrentRoom.IsVisible = false;
        Hashtable props = new Hashtable { { PropGameEnded, true } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        
        // 즉시 ProcessGameEnd 호출하여 마스터 클라이언트에서도 승리 연출 즉시 실행
        // OnRoomPropertiesUpdate에서도 호출되지만, 마스터 클라이언트는 즉시 처리하여 지연 없음
        Log("HandleGameEnd: ProcessGameEnd 즉시 호출");
        ProcessGameEnd();
    }

    private GameResult DetermineGameResult()
    {
        TeamManager teamManager = FindObjectOfType<TeamManager>();
        if (teamManager == null) return GameResult.Draw;

        Dictionary<TeamManager.TeamSide, int> totalHealthByTeam = new Dictionary<TeamManager.TeamSide, int>();
        foreach (GameObject character in battleCharacters)
        {
            if (character == null) continue;
            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null) continue;
            int ownerActorNr = view.OwnerActorNr;
            if (!teamManager.PlayerTeams.TryGetValue(ownerActorNr, out TeamManager.TeamSide team)) continue;

            CharacterHealth health = character.GetComponent<CharacterHealth>();
            if (health == null) continue;

            if (!totalHealthByTeam.ContainsKey(team)) totalHealthByTeam[team] = 0;
            totalHealthByTeam[team] += health.CurrentHP;
        }

        int localActorNr = PhotonNetwork.LocalPlayer?.ActorNumber ?? -1;
        if (!teamManager.PlayerTeams.TryGetValue(localActorNr, out TeamManager.TeamSide myTeam)) return GameResult.Draw;

        int blueHealth = totalHealthByTeam.ContainsKey(TeamManager.TeamSide.Blue) ? totalHealthByTeam[TeamManager.TeamSide.Blue] : 0;
        int redHealth = totalHealthByTeam.ContainsKey(TeamManager.TeamSide.Red) ? totalHealthByTeam[TeamManager.TeamSide.Red] : 0;

        if (blueHealth > redHealth) return myTeam == TeamManager.TeamSide.Blue ? GameResult.Win : GameResult.Lose;
        else if (redHealth > blueHealth) return myTeam == TeamManager.TeamSide.Red ? GameResult.Win : GameResult.Lose;
        else return GameResult.Draw;
    }

    private void ProcessGameEnd()
    {
        // 중복 호출 방지
        if (gameEndProcessed)
        {
            Log("ProcessGameEnd: 이미 게임 종료 처리가 완료되었습니다. 스킵합니다.");
            return;
        }
        
        gameEndProcessed = true;
        
        // 플래그가 설정되지 않았다면 설정 (비마스터 클라이언트의 경우)
        if (!isGameEnded)
        {
            isGameEnded = true;
        }
        
        Log("ProcessGameEnd: 게임 결과 결정 및 이벤트 발송");
        GameResult result = DetermineGameResult();
        Log($"ProcessGameEnd: 게임 결과 = {result}");
        OnGameEnded?.Invoke(result);
    }

    public bool IsGameEnded() => isGameEnded;

    /// <summary>
    /// TurnPreviewData 리스트를 JSON 문자열로 직렬화합니다.
    /// </summary>
    private string SerializeTurnPreview(List<TurnPreviewData> previewList)
    {
        if (previewList == null || previewList.Count == 0) return "[]";

        // 간단한 JSON 형식으로 직렬화 (Unity JsonUtility는 배열을 직접 지원하지 않으므로 래퍼 클래스 사용)
        var wrapper = new TurnPreviewDataWrapper { data = previewList.ToArray() };
        return JsonUtility.ToJson(wrapper);
    }

    /// <summary>
    /// JSON 문자열을 TurnPreviewData 리스트로 역직렬화합니다.
    /// </summary>
    private List<TurnPreviewData> DeserializeTurnPreview(string json)
    {
        if (string.IsNullOrEmpty(json)) return new List<TurnPreviewData>();

        try
        {
            var wrapper = JsonUtility.FromJson<TurnPreviewDataWrapper>(json);
            if (wrapper?.data != null)
            {
                return new List<TurnPreviewData>(wrapper.data);
            }
        }
        catch (System.Exception e)
        {
            Log($"TurnPreview 역직렬화 실패: {e.Message}");
        }

        return new List<TurnPreviewData>();
    }

    #endregion
}

// TurnPreviewData 배열 직렬화를 위한 래퍼 클래스
[System.Serializable]
internal class TurnPreviewDataWrapper
{
    public TurnPreviewData[] data;
}

// 라운드 정보 직렬화를 위한 래퍼 클래스
[System.Serializable]
internal class RoundInfoWrapper
{
    public int round;
    public float value;
}

// [Remote] 클래스 정의들 (파일 하단으로 이동)
[Serializable]
public class BattleEventDefinition
{
    public string EventId = "lightning";
    public string DisplayName = "Lightning";
    public int DurationTurns = 1;
    public float Weight = 1f;
    [Tooltip("무작위로 선택된 이벤트를 CF_EventManager에 등록하기 위해 사용할 HazardEventDef 템플릿입니다.")]
    public HazardEventDef HazardDefinition;
}

[Serializable]
public class BattleEventState
{
    public string EventId;
    public string DisplayName;
    public int RemainingTurns;
    public int Seed;
    public int StartTurn;
    public int EndTurn;

    public Hashtable ToHashtable()
    {
        return new Hashtable
        {
            { "EventId", EventId },
            { "DisplayName", DisplayName },
            { "RemainingTurns", RemainingTurns },
            { "Seed", Seed },
            { "StartTurn", StartTurn },
            { "EndTurn", EndTurn }
        };
    }

    public static BattleEventState FromDefinition(BattleEventDefinition definition)
    {
        if (definition == null) return null;

        int duration = Mathf.Max(1, definition.DurationTurns);
        int startTurn = 0;
        return new BattleEventState
        {
            EventId = definition.EventId,
            DisplayName = string.IsNullOrWhiteSpace(definition.DisplayName) ? definition.EventId : definition.DisplayName,
            RemainingTurns = duration,
            Seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue),
            StartTurn = startTurn,
            EndTurn = startTurn + duration
        };
    }

    public static BattleEventState FromHashtable(Hashtable table)
    {
        if (table == null) return null;

        return new BattleEventState
        {
            EventId = table.ContainsKey("EventId") ? table["EventId"] as string : null,
            DisplayName = table.ContainsKey("DisplayName") ? table["DisplayName"] as string : null,
            RemainingTurns = table.ContainsKey("RemainingTurns") ? Convert.ToInt32(table["RemainingTurns"]) : 0,
            Seed = table.ContainsKey("Seed") ? Convert.ToInt32(table["Seed"]) : 0,
            StartTurn = table.ContainsKey("StartTurn") ? Convert.ToInt32(table["StartTurn"]) : 0,
            EndTurn = table.ContainsKey("EndTurn") ? Convert.ToInt32(table["EndTurn"]) : 0
        };
    }
}
