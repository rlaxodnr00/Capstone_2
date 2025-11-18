using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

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

    private readonly Queue<TurnEntry> turnQueue = new();
    private readonly List<GameObject> battleCharacters = new();

    private PhotonView currentTurnView;
    private GameObject currentTurnCharacter;
    private int currentTurnViewId = -1;

    public event Action<GameObject> OnTurnStarted;
    public event Action<float, float> OnTurnTimerChanged;
    public event Action<BattleEventState> OnBattleEventChanged;
    public event Action<int> OnTurnNumberChanged;

    private bool turnOrderInitialized;
    private BattleEventState activeBattleEvent;
    private double currentTurnEndTime = -1;
    private float nextTimerBroadcastTime;
    private int currentTurnNumber;
    

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"{LogPrefix} 중복 인스턴스가 감지되어 새로운 오브젝트를 제거합니다.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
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
        if (!enableVerboseLogging)
        {
            return;
        }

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

        turnOrderInitialized = false;

        if (PhotonNetwork.IsMasterClient)
        {
            CalculateTurnOrder();
            StartNextTurn();

            if (enableRandomTurnEvents)
            {
                ValidateRandomEventPool();
            }
        }
    }

    public int GetCurrentTurnNumber()
    {
        return currentTurnNumber;
    }

    public void RecalculateTurnOrder()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("RecalculateTurnOrder는 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        CalculateTurnOrder();
    }

    private void CalculateTurnOrder()
    {
        turnQueue.Clear();

        LogVerbose("턴 순서를 재계산합니다.");

        foreach (GameObject character in battleCharacters)
        {
            if (character == null)
            {
                LogVerbose(" - NULL 캐릭터는 턴에 포함되지 않습니다.");
                continue;
            }

            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null)
            {
                Log($"PhotonView가 없는 캐릭터는 턴 순서에 포함되지 않습니다: {character.name}");
                continue;
            }

            float speed = UnityEngine.Random.Range(5f, 15f); // TODO: 실제 속도 스탯 기반으로 변경

            turnQueue.Enqueue(new TurnEntry
            {
                Character = character,
                View = view,
                Speed = speed
            });
        }

        if (turnQueue.Count == 0)
        {
            Log("턴 큐가 비었습니다. 캐릭터가 스폰되었는지 확인하세요.");
            return;
        }

        // 속도 내림차순으로 정렬
        List<TurnEntry> sorted = turnQueue.OrderByDescending(entry => entry.Speed).ToList();

        turnQueue.Clear();
        foreach (TurnEntry entry in sorted)
        {
            turnQueue.Enqueue(entry);
            Log($"턴 순서 등록: {entry.View.ViewID} ({entry.Character.name}) - Speed {entry.Speed:F1}");
        }

        turnOrderInitialized = true;
        LogVerbose($"턴 순서 초기화 완료 - 큐 크기: {turnQueue.Count}");
    }

    public void StartNextTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("StartNextTurn은 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        if (!turnOrderInitialized || turnQueue.Count == 0)
        {
            LogVerbose("턴 큐가 초기화되지 않아 재계산을 시도합니다.");
            CalculateTurnOrder();
        }

        if (turnQueue.Count == 0)
        {
            Log("턴 큐가 여전히 비었습니다. 턴을 시작할 수 없습니다.");
            return;
        }

        LogVerbose($"다음 턴 시작 - 남은 큐 크기: {turnQueue.Count}");

        TurnEntry entry = turnQueue.Dequeue();

        // 사용한 엔트리는 큐 끝에 재등록하여 순환
        turnQueue.Enqueue(entry);

        BroadcastCurrentTurn(entry);

        if (enableRandomTurnEvents)
        {
            HandleRandomEventAtTurnStart();
        }
    }

    private void BroadcastCurrentTurn(TurnEntry entry)
    {
        currentTurnCharacter = entry.Character;
        currentTurnView = entry.View;
        currentTurnViewId = entry.View.ViewID;

        double endTime = PhotonNetwork.Time + turnDurationSeconds;
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;
        currentTurnNumber = Mathf.Max(0, currentTurnNumber) + 1;
        OnTurnNumberChanged?.Invoke(currentTurnNumber);

        Hashtable props = new Hashtable
        {
            { PropCurrentTurnView, currentTurnViewId },
            { PropCurrentTurnEndTime, endTime },
            { PropTurnNumber, currentTurnNumber }
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        Log($"현재 턴 ViewID: {currentTurnViewId}, 종료 예정 시각(Photon 시간): {endTime:F3}, 남은 시간(초): {turnDurationSeconds:F1}");
        NotifyTimerChanged();
    }

    private void HandleRandomEventAtTurnStart()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        if (activeBattleEvent != null)
        {
            // 아직 시작 턴이 안 되었다면 카운트다운을 멈춘다.
            if (currentTurnNumber < activeBattleEvent.StartTurn)
            {
                LogVerbose("랜덤 이벤트가 시작 턴을 기다리는 중이라 RemainingTurns를 유지합니다.");
                return;
            }

            int eventEndTurn = Mathf.Max(activeBattleEvent.EndTurn, activeBattleEvent.StartTurn + 1);
            if (currentTurnNumber < eventEndTurn)
            {
                // UI만 새 잔여 턴을 보여주고 오브젝트는 유지한다.
                activeBattleEvent.RemainingTurns = Mathf.Max(0, eventEndTurn - currentTurnNumber);
                BroadcastActiveBattleEvent(activeBattleEvent);
                return;
            }

            // 이벤트가 실제 종료 턴에 도달했을 때만 정리한다.
            ClearActiveBattleEvent();
            return;
        }

        if (randomEventPool == null || randomEventPool.Count == 0)
        {
            LogVerbose("RandomEventPool이 비어 있거나 설정되지 않아 이벤트를 만들 수 없습니다.");
            return;
        }

        if (!TryResolveHazardEventManager())
        {
            LogVerbose("CF_EventManager를 찾지 못해 Hazard 이벤트를 스케줄하지 못했습니다.");
            return;
        }

        if (hazardEventManager != null && hazardEventManager.HasActiveOrPendingEventForTurn(currentTurnNumber))
        {
            LogVerbose("CF_EventManager에 이미 활성 또는 대기 중인 이벤트가 있어 랜덤 스폰을 건너뜁니다.");
            return;
        }

        if (UnityEngine.Random.value * 100f > randomEventChancePercent)
        {
            LogVerbose($"무작위 굴림이 실패했습니다. (확률 {randomEventChancePercent}%, 현재 턴 {currentTurnNumber})");
            return;
        }

        BattleEventDefinition pickedDefinition = PickRandomEventDefinition();
        if (pickedDefinition == null)
        {
            LogVerbose("가중치 추첨 결과 유효한 이벤트를 찾지 못했습니다. HazardDefinition 설정을 확인해주세요.");
            return;
        }

        if (!TryScheduleHazardEvent(pickedDefinition, out int scheduledDuration, out int scheduledStartTurn))
        {
            LogVerbose("Hazard 이벤트 스케줄에 실패했습니다. 상세 로그를 참조하세요.");
            return;
        }

        BattleEventState newState = BattleEventState.FromDefinition(pickedDefinition);
        newState.RemainingTurns = scheduledDuration;
        newState.StartTurn = scheduledStartTurn;
        newState.EndTurn = scheduledStartTurn + scheduledDuration;
        BroadcastActiveBattleEvent(newState);
    }

    private bool TryResolveHazardEventManager()
    {
        if (hazardEventManager != null)
        {
            return true;
        }

        hazardEventManager = CF_EventManager.Instance;
        if (hazardEventManager == null)
        {
            hazardEventManager = FindFirstObjectByType<CF_EventManager>(FindObjectsInactive.Include);
        }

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

        if (definition == null)
        {
            return false;
        }

        if (!TryResolveHazardEventManager())
        {
            return false;
        }

        if (hazardEventManager == null)
        {
            return false;
        }

        if (definition.HazardDefinition == null)
        {
            Log($"RandomEventPool에서 '{definition.DisplayName}'에 매핑된 HazardEventDef를 찾지 못해 스케줄하지 못했습니다.");
            return false;
        }

        HazardEventDef runtimeDef = ScriptableObject.Instantiate(definition.HazardDefinition);
        scheduledStartTurn = Mathf.Max(1, currentTurnNumber + 1);
        runtimeDef.startTurn = scheduledStartTurn;

        int configuredDuration = definition.DurationTurns > 0 ? definition.DurationTurns : runtimeDef.durationTurns;
        runtimeDef.durationTurns = Mathf.Max(1, configuredDuration);
        scheduledDuration = runtimeDef.durationTurns;

        if (!string.IsNullOrWhiteSpace(definition.EventId))
        {
            runtimeDef.eventId = definition.EventId;
        }

        LogVerbose($"Hazard 이벤트 스케줄 시도 - EventId:{runtimeDef.eventId}, 시작 턴:{runtimeDef.startTurn}, 지속:{runtimeDef.durationTurns}, SO:{definition.HazardDefinition.name}, 핸들러:{definition.HazardDefinition.eventHandlerPrefab?.name ?? "(없음)"}");
        hazardEventManager.Schedule(runtimeDef);
        LogVerbose($"랜덤 Hazard 이벤트 설정: {runtimeDef.eventId} (StartTurn {runtimeDef.startTurn}, Duration {runtimeDef.durationTurns})");
        return true;
    }


    private void ValidateRandomEventPool()
    {
        if (randomEventPool == null || randomEventPool.Count == 0)
        {
            LogVerbose("RandomEventPool이 비어 있어 Hazard 이벤트를 만들 수 없습니다.");
            return;
        }

        for (int i = 0; i < randomEventPool.Count; i++)
        {
            BattleEventDefinition definition = randomEventPool[i];
            if (definition == null)
            {
                Log($"RandomEventPool[{i}] 항목이 비어 있습니다. Inspector 설정을 확인하세요.");
                continue;
            }

            if (definition.HazardDefinition == null)
            {
                Log($"RandomEventPool[{i}] '{definition.DisplayName}'에 연결된 HazardEventDef가 없습니다. SO 참조를 지정하지 않으면 이벤트가 생성되지 않습니다.");
                continue;
            }

            string handlerName = definition.HazardDefinition.eventHandlerPrefab != null
                ? definition.HazardDefinition.eventHandlerPrefab.name
                : "(eventHandlerPrefab 미지정)";
            LogVerbose($"RandomEventPool[{i}] '{definition.DisplayName}' -> SO:{definition.HazardDefinition.name}, 핸들러:{handlerName}, 기본 지속:{definition.HazardDefinition.durationTurns}");
        }
    }

    private void SyncHazardEventForState(BattleEventState state)
    {
        if (state == null || string.IsNullOrWhiteSpace(state.EventId))
        {
            CancelSyncedHazardEvent();
            return;
        }

        if (!TryResolveHazardEventManager())
        {
            return;
        }

        if (hazardEventManager.IsActive(state.EventId) || hazardEventManager.IsScheduled(state.EventId))
        {
            lastSyncedHazardEventId = state.EventId;
            return;
        }

        BattleEventDefinition definition = FindRandomEventDefinition(state.EventId);
        if (definition == null || definition.HazardDefinition == null)
        {
            Log($"랜덤 이벤트 '{state.EventId}'와 매칭되는 HazardEventDef를 찾지 못했습니다.");
            return;
        }

        int targetStartTurn = state.StartTurn > 0
            ? state.StartTurn
            : Mathf.Max(1, currentTurnNumber + 1);

        HazardEventDef runtimeDef = ScriptableObject.Instantiate(definition.HazardDefinition);
        runtimeDef.startTurn = targetStartTurn;
        runtimeDef.durationTurns = Mathf.Max(1, state.RemainingTurns);
        if (!string.IsNullOrWhiteSpace(state.EventId))
        {
            runtimeDef.eventId = state.EventId;
        }

        hazardEventManager.Schedule(runtimeDef);
        lastSyncedHazardEventId = state.EventId;
        LogVerbose($"동기화된 Hazard 이벤트 스케줄: {runtimeDef.eventId} (StartTurn {runtimeDef.startTurn}, Duration {runtimeDef.durationTurns})");
    }

    private void CancelSyncedHazardEvent()
    {
        if (string.IsNullOrEmpty(lastSyncedHazardEventId))
        {
            return;
        }

        if (TryResolveHazardEventManager())
        {
            hazardEventManager.Cancel(lastSyncedHazardEventId);
        }

        lastSyncedHazardEventId = null;
    }

    private BattleEventDefinition FindRandomEventDefinition(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId) || randomEventPool == null)
        {
            return null;
        }

        foreach (BattleEventDefinition definition in randomEventPool)
        {
            if (definition == null)
            {
                continue;
            }

            if (string.Equals(definition.EventId, eventId, StringComparison.OrdinalIgnoreCase))
            {
                return definition;
            }
        }

        return null;
    }
    private void BroadcastActiveBattleEvent(BattleEventState state)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        if (state == null)
        {
            ClearActiveBattleEvent();
            return;
        }

        activeBattleEvent = state;
        Hashtable props = new Hashtable
        {
            { PropActiveBattleEvent, state.ToHashtable() }
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        LogVerbose($"랜덤 이벤트 브로드캐스트 - {state.EventId}, 잔여 턴 {state.RemainingTurns}");
        OnBattleEventChanged?.Invoke(activeBattleEvent);
    }

    private void ClearActiveBattleEvent()
    {
        activeBattleEvent = null;
        Hashtable props = new Hashtable
        {
            { PropActiveBattleEvent, null }
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        LogVerbose("랜덤 이벤트 종료");
        OnBattleEventChanged?.Invoke(null);
    }

    private BattleEventDefinition PickRandomEventDefinition()
    {
        if (randomEventPool == null || randomEventPool.Count == 0)
        {
            return null;
        }

        float totalWeight = 0f;
        foreach (BattleEventDefinition definition in randomEventPool)
        {
            if (definition == null || definition.Weight <= 0f || definition.HazardDefinition == null)
            {
                continue;
            }

            totalWeight += definition.Weight;
        }

        if (totalWeight <= 0f)
        {
            return null;
        }

        float roll = UnityEngine.Random.value * totalWeight;
        float accumulator = 0f;

        foreach (BattleEventDefinition definition in randomEventPool)
        {
            if (definition == null || definition.Weight <= 0f || definition.HazardDefinition == null)
            {
                continue;
            }

            accumulator += definition.Weight;
            if (roll <= accumulator)
            {
                return definition;
            }
        }

        return randomEventPool[randomEventPool.Count - 1];
    }

    public void EndTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("EndTurn은 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        LogVerbose("EndTurn 호출됨 - 다음 턴으로 넘어갑니다.");
        currentTurnEndTime = -1;
        NotifyTimerChanged();

        StartNextTurn();
    }

    public void RequestEndTurn()
    {
        if (!IsLocalPlayersTurn())
        {
            LogVerbose("RequestEndTurn 호출 - 현재 로컬 플레이어의 턴이 아닙니다.");
            return;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            EndTurn();
            return;
        }

        if (photonView == null)
        {
            Log("PhotonView를 찾을 수 없어 턴 종료 요청을 전송할 수 없습니다.");
            return;
        }

        LogVerbose($"턴 종료 요청을 마스터 클라이언트에게 전송합니다. 요청자 Actor#{PhotonNetwork.LocalPlayer?.ActorNumber ?? -1}");
        photonView.RPC(nameof(RPC_RequestEndTurn), RpcTarget.MasterClient, PhotonNetwork.LocalPlayer.ActorNumber);
    }

    [PunRPC]
    private void RPC_RequestEndTurn(int requestingActorNumber, PhotonMessageInfo messageInfo)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        if (currentTurnView == null)
        {
            Log($"턴 종료 요청을 수신했지만 currentTurnView가 null입니다. 요청자 Actor#{requestingActorNumber}");
            return;
        }

        if (currentTurnView.OwnerActorNr != requestingActorNumber)
        {
            Log($"턴 종료 요청을 무시합니다. 요청자 Actor#{requestingActorNumber}, 현재 턴 소유자 Actor#{currentTurnView.OwnerActorNr}, 송신자 Actor#{messageInfo.Sender?.ActorNumber ?? -1}");
            return;
        }

        LogVerbose($"턴 종료 요청 수락 - 요청자 Actor#{requestingActorNumber}, 송신자 Actor#{messageInfo.Sender?.ActorNumber ?? -1}");
        EndTurn();
    }

    public bool IsLocalPlayersTurn()
    {
        if (currentTurnView == null)
        {
            LogVerbose("IsLocalPlayersTurn 호출 - currentTurnView가 null입니다.");
        }

        if (currentTurnView == null)
        {
            return false;
        }

        return currentTurnView.IsMine;
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        bool turnViewChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnView);
        bool endTimeChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnEndTime);
        bool eventChanged = propertiesThatChanged.ContainsKey(PropActiveBattleEvent);
        bool turnNumberChanged = propertiesThatChanged.ContainsKey(PropTurnNumber);

        if (!turnViewChanged && !endTimeChanged && !eventChanged && !turnNumberChanged)
        {
            return;
        }

        if (turnViewChanged)
        {
            int viewId = (int)propertiesThatChanged[PropCurrentTurnView];
            LogVerbose($"룸 프로퍼티 업데이트 - CurrentTurnView: {viewId}");
            ResolveCurrentTurn(viewId);
        }

        if (endTimeChanged)
        {
            double endTime = Convert.ToDouble(propertiesThatChanged[PropCurrentTurnEndTime]);
            LogVerbose($"룸 프로퍼티 업데이트 - CurrentTurnEnds: {endTime:F3}");
            ResolveCurrentTurnEndTime(endTime);
        }

        if (eventChanged)
        {
            object rawEvent = propertiesThatChanged[PropActiveBattleEvent];
            ResolveActiveBattleEvent(rawEvent);
        }

        if (turnNumberChanged)
        {
            int turnNumber = Convert.ToInt32(propertiesThatChanged[PropTurnNumber]);
            ResolveTurnNumber(turnNumber);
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
            StartCoroutine(WaitForViewResolution(viewId));
            return;
        }

        UpdateCurrentTurn(view);
    }

    private void ResolveTurnNumber(int turnNumber)
    {
        if (turnNumber <= 0)
        {
            return;
        }

        if (turnNumber <= currentTurnNumber)
        {
            currentTurnNumber = Mathf.Max(currentTurnNumber, turnNumber);
            return;
        }

        currentTurnNumber = turnNumber;
        OnTurnNumberChanged?.Invoke(currentTurnNumber);
    }

    private IEnumerator WaitForViewResolution(int viewId)
    {
        float timeout = 3f;
        float elapsed = 0f;

        while (elapsed < timeout)
        {
            PhotonView view = PhotonView.Find(viewId);
            if (view != null)
            {
                UpdateCurrentTurn(view);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        Log($"ViewID {viewId}를 찾을 수 없습니다. 캐릭터 스폰 상태를 확인하세요.");
    }

    private void UpdateCurrentTurn(PhotonView view)
    {
        currentTurnView = view;
        currentTurnCharacter = view.gameObject;
        Log($"턴 시작: ViewID {view.ViewID}, 소유자 Actor#{view.OwnerActorNr}");
        OnTurnStarted?.Invoke(currentTurnCharacter);
        NotifyTimerChanged();
    }

    private void ResolveActiveBattleEvent(object rawValue)
    {
        if (rawValue is Hashtable eventTable)
        {
            activeBattleEvent = BattleEventState.FromHashtable(eventTable);
            LogVerbose($"랜덤 이벤트 동기화 - {activeBattleEvent.EventId}, 잔여 턴 {activeBattleEvent.RemainingTurns}");
            OnBattleEventChanged?.Invoke(activeBattleEvent);
            SyncHazardEventForState(activeBattleEvent);
            return;
        }

        activeBattleEvent = null;
        LogVerbose("랜덤 이벤트 해제");
        OnBattleEventChanged?.Invoke(null);
        CancelSyncedHazardEvent();
    }

    private void ResolveCurrentTurnEndTime(double endTime)
    {
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;
        LogVerbose($"턴 종료 예정 시각 업데이트: {endTime:F3}, 남은 시간(초): {GetRemainingTurnTime():F2}");
        NotifyTimerChanged();
    }

    private void Update()
    {
        if (currentTurnEndTime <= 0 || currentTurnView == null)
        {
            return;
        }

        float remaining = Mathf.Max(0f, GetRemainingTurnTime());

        if (Time.unscaledTime >= nextTimerBroadcastTime)
        {
            NotifyTimerChanged();
            nextTimerBroadcastTime = Time.unscaledTime + timerUpdateInterval;
        }

        if (PhotonNetwork.IsMasterClient && remaining <= 0f)
        {
            Log("턴 제한 시간이 만료되어 자동으로 다음 턴을 시작합니다.");
            currentTurnEndTime = -1;
            NotifyTimerChanged();
            StartNextTurn();
        }
    }

    public float GetRemainingTurnTime()
    {
        if (currentTurnEndTime <= 0)
        {
            return 0f;
        }

        double remaining = currentTurnEndTime - PhotonNetwork.Time;
        return remaining > 0 ? (float)remaining : 0f;
    }

    public float GetTurnDurationSeconds()
    {
        return turnDurationSeconds;
    }

    private void NotifyTimerChanged()
    {
        if (OnTurnTimerChanged == null)
        {
            return;
        }

        float remaining = Mathf.Max(0f, GetRemainingTurnTime());
        OnTurnTimerChanged.Invoke(remaining, turnDurationSeconds);
    }

    private class TurnEntry
    {
        public GameObject Character;
        public PhotonView View;
        public float Speed;
    }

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
                {"EndTurn", EndTurn }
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
            if (table == null)
            {
                return null;
            }

            BattleEventState state = new BattleEventState
            {
                EventId = table.ContainsKey("EventId") ? table["EventId"] as string : null,
                DisplayName = table.ContainsKey("DisplayName") ? table["DisplayName"] as string : null,
                RemainingTurns = table.ContainsKey("RemainingTurns") ? Convert.ToInt32(table["RemainingTurns"]) : 0,
                Seed = table.ContainsKey("Seed") ? Convert.ToInt32(table["Seed"]) : 0,
                StartTurn = table.ContainsKey("StartTurn") ? Convert.ToInt32(table["StartTurn"]) : 0,
                EndTurn = table.ContainsKey("EndTurn") ? Convert.ToInt32(table["EndTurn"]) : 0
            };

            return state;
        }
    }
}

