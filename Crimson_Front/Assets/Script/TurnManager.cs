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

    [Header("Debug")]
    [SerializeField] private bool enableVerboseLogging = true;

    private const string LogPrefix = "[TurnManager]";
    private const string PropCurrentTurnView = "CurrentTurnView";
    private const string PropCurrentTurnEndTime = "CurrentTurnEnds";

    private readonly List<GameObject> battleCharacters = new();

    private PhotonView currentTurnView;
    private GameObject currentTurnCharacter;
    private int currentTurnViewId = -1;

    public event Action<GameObject> OnTurnStarted;
    public event Action<float, float> OnTurnTimerChanged;

    private double currentTurnEndTime = -1;
    private float nextTimerBroadcastTime;

    //턴 계산기 (마스터 클라이언트만 사용)
    private TimelineCalculator timelineCalculator;

    //턴 미리보기 UI 갱신을 위한 이벤트
    public event Action<List<int>> OnTurnPreviewUpdated;

    //룸 프로퍼티 동기화용 상수
    private const string PropTurnPreview = "TurnPreview";
    private const string PropGameEnded = "GameEnded";

    //게임 종료 및 승패 판별 관련
    public enum GameResult
    {
        Win,
        Lose,
        Draw
    }

    public event Action<GameResult> OnGameEnded;

    private bool isGameEnded = false;

    private void Awake()
    {
        // 씬이 새로 로드될 때마다 새로운 매니저가 권력을 잡도록 변경합니다.
        if (Instance != null && Instance != this)
        {
            // 혹시라도 이전 씬에서 살아남은 인스턴스가 있다면, 그 녀석을 죽입니다.
            Destroy(Instance.gameObject);
        }
        Instance = this;
        // DontDestroyOnLoad(gameObject);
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
            timelineCalculator = new TimelineCalculator();
            // CharacterInitialData 리스트 생성
            var initialData = battleCharacters
                .Where(go => go != null && go.GetComponent<PhotonView>() != null)
                .Select(go => new CharacterInitialData
                {
                    CharacterID = go.GetComponent<PhotonView>().ViewID,
                    CharacterObject = go
                });

            timelineCalculator.Initialize(initialData);
            Log("타임라인 계산기 초기화 완료 (마스터)");

            StartNextTurn();
        }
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

        // timelineCalculator null 체크
        if (timelineCalculator == null)
        {
            Log("TimelineCalculator가 초기화되지 않았습니다.");
            // (선택) 여기서 StartBattle을 다시 호출하거나 에러 처리를 해야 할 수 있습니다.
            return;
        }

        // 게임 종료 조건 확인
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

        // ViewID로 뷰를 찾습니다.
        PhotonView view = PhotonView.Find(nextTurnViewID);
        if (view == null)
        {
            // [사망 처리] 캐릭터가 파괴되어 PhotonView를 찾을 수 없는 경우,
            // 타임라인에서 해당 캐릭터를 제거하고 즉시 다음 턴을 다시 시도합니다.
            // [수정] RemoveCharacter 호출을 제거하고, 단순히 다음 턴을 시작하도록 되돌립니다.
            Log($"ViewID {nextTurnViewID}를 찾을 수 없어 턴을 스킵합니다. (캐릭터 사망 또는 퇴장 가능성)");
            // timelineCalculator.RemoveCharacter(nextTurnViewID);
            StartNextTurn(); 
            return;
        }

        // [신규] 턴 미리보기 정보 생성 (요구사항 1)
        // [0] = 현재 턴, [1]~[4] = 다음 4개 턴
        List<int> turnPreviewIDs = timelineCalculator.GetTurnPreview(5);

        // [수정] BroadcastCurrentTurn 호출 방식 변경
        BroadcastCurrentTurn(view.gameObject, view, turnPreviewIDs);
    }

    private void BroadcastCurrentTurn(GameObject character, PhotonView view, List<int> turnPreviewIDs)
    {
        currentTurnCharacter = character;
        currentTurnView = view;
        currentTurnViewId = view.ViewID;

        double endTime = PhotonNetwork.Time + turnDurationSeconds;
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;

        Hashtable props = new Hashtable
        {
            { PropCurrentTurnView, currentTurnViewId },
            { PropCurrentTurnEndTime, endTime },
            { PropTurnPreview, turnPreviewIDs.ToArray() } // 턴 미리보기 배열을 룸 프로퍼티에 추가
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        Log($"현재 턴 ViewID: {currentTurnViewId}, 종료 예정 시각: {endTime:F3}");

        // 로컬(마스터) 클라이언트의 이벤트 즉시 호출
        OnTurnPreviewUpdated?.Invoke(turnPreviewIDs);
        NotifyTimerChanged();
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
        if (isGameEnded)
        {
            LogVerbose("게임이 종료되어 턴 종료를 요청할 수 없습니다.");
            return;
        }

        if (!IsLocalPlayersTurn())
        {
            LogVerbose("RequestEndTurn 호출 - 현재 로컬 플레이어의 턴이 아닙니다.");
            return;
        }

        if (photonView == null)
        {
            Log("PhotonView를 찾을 수 없어 턴 종료 요청을 전송할 수 없습니다.");
            return;
        }

        LogVerbose($"턴 종료 요청을 마스터 클라이언트에게 전송합니다. 요청자 Actor#{PhotonNetwork.LocalPlayer?.ActorNumber ?? -1}");
        // 마스터/클라이언트 구분 없이 모든 턴 종료 요청은 RPC를 통해 마스터가 처리하도록 통일합니다.
        // 이렇게 하면 모든 요청이 동일한 검증 로직을 거치게 됩니다.
        photonView.RPC(nameof(RPC_RequestEndTurn), RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RPC_RequestEndTurn(PhotonMessageInfo messageInfo)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        if (currentTurnView == null)
        {
            Log($"턴 종료 요청을 수신했지만 currentTurnView가 null입니다. 요청자 Actor#{messageInfo.Sender.ActorNumber}");
            return;
        }

        // RPC를 보낸 플레이어(messageInfo.Sender)가 현재 턴의 캐릭터 소유자인지 확인합니다.
        // 이렇게 하면 다른 플레이어가 임의로 턴을 종료시키는 것을 방지할 수 있습니다.
        if (currentTurnView.OwnerActorNr != messageInfo.Sender.ActorNumber)
        {
            Log($"[보안] 턴 종료 요청을 무시합니다. 요청자(송신자): Actor#{messageInfo.Sender.ActorNumber}, 현재 턴 소유자: Actor#{currentTurnView.OwnerActorNr}");
            return;
        }

        LogVerbose($"턴 종료 요청 수락 - 요청자 Actor#{messageInfo.Sender.ActorNumber}");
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

    public PhotonView GetCurrentTurnView()
    {
        return currentTurnView;
    }

    public bool IsCurrentTurn(PhotonView view)
    {
        if (view == null || currentTurnView == null)
        {
            return false;
        }

        return view.ViewID == currentTurnViewId;
    }

    public bool IsCurrentTurn(GameObject character)
    {
        if (character == null)
        {
            return false;
        }

        PhotonView view = character.GetComponent<PhotonView>();
        return IsCurrentTurn(view);
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        bool turnViewChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnView);
        bool endTimeChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnEndTime);
        bool previewChanged = propertiesThatChanged.ContainsKey(PropTurnPreview);
        bool gameEndedChanged = propertiesThatChanged.ContainsKey(PropGameEnded);

        if (!turnViewChanged && !endTimeChanged && !previewChanged && !gameEndedChanged)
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

        // 턴 미리보기 프로퍼티가 변경되면 UI 갱신 이벤트를 호출합니다.
        if (previewChanged)
        {
            int[] previewIDs = (int[])propertiesThatChanged[PropTurnPreview];
            List<int> previewList = previewIDs.ToList();
            LogVerbose($"룸 프로퍼티 업데이트 - TurnPreview: {string.Join(", ", previewList)}");

            // UI가 구독할 이벤트를 호출합니다.
            OnTurnPreviewUpdated?.Invoke(previewList);
        }

        // 게임 종료 프로퍼티가 변경되면 게임 종료 처리
        if (gameEndedChanged)
        {
            bool gameEnded = (bool)propertiesThatChanged[PropGameEnded];
            if (gameEnded && !isGameEnded)
            {
                Log("룸 프로퍼티 업데이트 - GameEnded: true");
                ProcessGameEnd();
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
            StartCoroutine(WaitForViewResolution(viewId));
            return;
        }

        UpdateCurrentTurn(view);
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

    private void ResolveCurrentTurnEndTime(double endTime)
    {
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;
        LogVerbose($"턴 종료 예정 시각 업데이트: {endTime:F3}, 남은 시간(초): {GetRemainingTurnTime():F2}");
        NotifyTimerChanged();
    }

    private void Update()
    {
        // 게임 종료 시 업데이트 중단
        if (isGameEnded)
        {
            return;
        }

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

    /// <summary>
    /// 캐릭터 스탯 스크립트에서 속도 변경(버프/디버프) 시 호출할 RPC
    /// </summary>
    [PunRPC]
    private void RPC_NotifySpeedChange(int viewID, float newSpeed)
    {
        if (!PhotonNetwork.IsMasterClient) return; // 마스터만 처리
        if (timelineCalculator == null) return;

        Log($"속도 변경 감지: ViewID {viewID}, 새 속도 {newSpeed}");

        // 1. 계산기에서 속도 업데이트 (타임라인 즉시 재정렬됨)
        timelineCalculator.UpdateCharacterSpeed(viewID, newSpeed);

        // 2. 변경된 턴 미리보기(순서)를 모든 클라이언트에게 다시 브로드캐스트
        List<int> updatedPreviewIDs = timelineCalculator.GetTurnPreview(5);

        Hashtable props = new Hashtable
    {
        { PropTurnPreview, updatedPreviewIDs.ToArray() }
    };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        // 마스터 클라이언트의 UI도 즉시 갱신
        OnTurnPreviewUpdated?.Invoke(updatedPreviewIDs);
    }

    // 캐릭터가 버프를 받는 등 속도가 변경될 때 이 함수를 호출합니다.
    public void RequestSpeedChange(int viewID, float newSpeed)
    {
        // RPC를 마스터 클라이언트에게 전송
        photonView.RPC(nameof(RPC_NotifySpeedChange), RpcTarget.MasterClient, viewID, newSpeed);
    }

    #region 게임 종료 및 승패 판별

    /// <summary>
    /// 게임 종료 조건을 확인합니다.
    /// 1. 제한 턴까지 도달
    /// 2. 한 쪽 팀 캐릭터 전원이 체력 0
    /// </summary>
    private bool CheckGameEndConditions()
    {
        if (isGameEnded) return true;

        // 조건 1: 제한 턴까지 도달
        if (timelineCalculator != null && timelineCalculator.IsGameEndConditionMet())
        {
            Log("게임 종료 조건: 제한 턴 도달");
            return true;
        }

        // 조건 2: 한 쪽 팀 캐릭터 전원이 체력 0
        if (CheckTeamAllDead())
        {
            Log("게임 종료 조건: 한 쪽 팀 전원 사망");
            return true;
        }

        return false;
    }

    /// <summary>
    /// 한 쪽 팀의 모든 캐릭터가 사망했는지 확인합니다.
    /// </summary>
    private bool CheckTeamAllDead()
    {
        if (battleCharacters == null || battleCharacters.Count == 0)
        {
            return false;
        }

        // TeamManager를 통해 팀 정보 가져오기
        TeamManager teamManager = FindObjectOfType<TeamManager>();
        if (teamManager == null)
        {
            LogVerbose("TeamManager를 찾을 수 없어 팀별 사망 확인을 건너뜁니다.");
            return false;
        }

        // 팀별로 살아있는 캐릭터 수 확인
        Dictionary<TeamManager.TeamSide, int> aliveCountByTeam = new Dictionary<TeamManager.TeamSide, int>();
        Dictionary<TeamManager.TeamSide, int> totalCountByTeam = new Dictionary<TeamManager.TeamSide, int>();

        foreach (GameObject character in battleCharacters)
        {
            if (character == null) continue;

            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null) continue;

            // 플레이어의 팀 정보 가져오기
            int ownerActorNr = view.OwnerActorNr;
            if (!teamManager.PlayerTeams.TryGetValue(ownerActorNr, out TeamManager.TeamSide team))
            {
                continue;
            }

            // 팀별 총 캐릭터 수 증가
            if (!totalCountByTeam.ContainsKey(team))
            {
                totalCountByTeam[team] = 0;
                aliveCountByTeam[team] = 0;
            }
            totalCountByTeam[team]++;

            // 살아있는 캐릭터 수 확인
            CharacterHealth health = character.GetComponent<CharacterHealth>();
            if (health != null && !health.IsDead())
            {
                aliveCountByTeam[team]++;
            }
        }

        // 한 팀이라도 모든 캐릭터가 사망했는지 확인
        foreach (var team in totalCountByTeam.Keys)
        {
            int total = totalCountByTeam[team];
            int alive = aliveCountByTeam.ContainsKey(team) ? aliveCountByTeam[team] : 0;

            if (total > 0 && alive == 0)
            {
                Log($"팀 {team}의 모든 캐릭터({total}명)가 사망했습니다.");
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 게임 종료를 처리하고 승패를 판별합니다.
    /// </summary>
    private void HandleGameEnd()
    {
        if (isGameEnded) return;

        if (!PhotonNetwork.IsMasterClient)
        {
            Log("게임 종료 처리는 마스터 클라이언트만 수행합니다.");
            return;
        }

        Log("게임 종료 처리 시작 - 방을 닫습니다.");

        // 방 닫기
        PhotonNetwork.CurrentRoom.IsOpen = false;
        PhotonNetwork.CurrentRoom.IsVisible = false;

        // 룸 프로퍼티 설정 -> 이게 마스터 자신의 OnRoomPropertiesUpdate도 호출합니다
        Hashtable props = new Hashtable
        {
            { "GameEnded", true }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }

    /// <summary>
    /// 양측 팀의 체력을 합산하여 승패를 판별합니다.
    /// 각 클라이언트에서 자신의 팀 기준으로 결과를 계산합니다.
    /// </summary>
    private GameResult DetermineGameResult()
    {
        TeamManager teamManager = FindObjectOfType<TeamManager>();
        if (teamManager == null)
        {
            Log("TeamManager를 찾을 수 없어 무승부로 처리합니다.");
            return GameResult.Draw;
        }

        // 팀별 체력 합산
        Dictionary<TeamManager.TeamSide, int> totalHealthByTeam = new Dictionary<TeamManager.TeamSide, int>();

        foreach (GameObject character in battleCharacters)
        {
            if (character == null) continue;

            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null) continue;

            int ownerActorNr = view.OwnerActorNr;
            if (!teamManager.PlayerTeams.TryGetValue(ownerActorNr, out TeamManager.TeamSide team))
            {
                continue;
            }

            CharacterHealth health = character.GetComponent<CharacterHealth>();
            if (health == null) continue;

            if (!totalHealthByTeam.ContainsKey(team))
            {
                totalHealthByTeam[team] = 0;
            }

            totalHealthByTeam[team] += health.CurrentHP;
        }

        // 로컬 플레이어의 팀 확인
        int localActorNr = PhotonNetwork.LocalPlayer?.ActorNumber ?? -1;
        if (!teamManager.PlayerTeams.TryGetValue(localActorNr, out TeamManager.TeamSide myTeam))
        {
            Log("로컬 플레이어의 팀 정보를 찾을 수 없어 무승부로 처리합니다.");
            return GameResult.Draw;
        }

        // 팀별 체력 비교
        int blueHealth = totalHealthByTeam.ContainsKey(TeamManager.TeamSide.Blue) ? totalHealthByTeam[TeamManager.TeamSide.Blue] : 0;
        int redHealth = totalHealthByTeam.ContainsKey(TeamManager.TeamSide.Red) ? totalHealthByTeam[TeamManager.TeamSide.Red] : 0;

        Log($"팀별 체력 합산 - Blue: {blueHealth}, Red: {redHealth}, 내 팀: {myTeam}");

        if (blueHealth > redHealth)
        {
            return myTeam == TeamManager.TeamSide.Blue ? GameResult.Win : GameResult.Lose;
        }
        else if (redHealth > blueHealth)
        {
            return myTeam == TeamManager.TeamSide.Red ? GameResult.Win : GameResult.Lose;
        }
        else
        {
            return GameResult.Draw;
        }
    }

    /// <summary>
    /// 게임 종료를 처리합니다. (모든 클라이언트에서 호출)
    /// 각 클라이언트가 자신의 팀 기준으로 결과를 계산합니다.
    /// </summary>
    private void ProcessGameEnd()
    {
        if (isGameEnded) return;
        isGameEnded = true;

        // 각 클라이언트에서 자신의 결과 계산
        GameResult result = DetermineGameResult();
        Log($"게임 종료 처리 - 결과: {result} (Actor#{PhotonNetwork.LocalPlayer?.ActorNumber ?? -1})");
        Log($"[Check] 이벤트를 발생시킵니다. 구독자 수 확인 필요. 결과: {result}");

        // 이벤트 발생 (CF_BattleUIController에서 구독)
        OnGameEnded?.Invoke(result);
    }

    /// <summary>
    /// 게임이 종료되었는지 확인합니다.
    /// </summary>
    public bool IsGameEnded()
    {
        return isGameEnded;
    }

    #endregion
}
