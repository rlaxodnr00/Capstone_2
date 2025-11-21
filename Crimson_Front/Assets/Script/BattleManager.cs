using System;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

/// <summary>
/// 전투 진행의 전체 흐름을 조율하는 매니저입니다.
/// </summary>
public class BattleManager : MonoBehaviourPunCallbacks
{
    public enum BattleState
    {
        None,
        Initializing,
        MapGenerating,
        AssigningTeams,
        SpawningCharacters,
        BattleInProgress,
        BattleEnded
    }

    private const string LogPrefix = "[BattleManager]";

    public static BattleManager Instance { get; private set; }

    [Header("매니저 참조")]
    [SerializeField] private TeamManager TeamManager;
    [SerializeField] private TurnManager turnManager;
    [SerializeField] private CharacterManager characterManager;
    [SerializeField] private BattleCamera battleCamera;
    [SerializeField] private CF_BattleUIController battleUIController;

    [Header("상태 설정")]
    [SerializeField] private BattleState initialState = BattleState.Initializing;

    private PhotonView photonView;
    private Coroutine gameFlowRoutine;

    public BattleState CurrentState { get; private set; } = BattleState.None;

    public event Action<BattleState> OnBattleStateChanged;

    [Header("Debug")]
    [SerializeField] private bool enableVerboseLogging = true;


    protected virtual void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"{LogPrefix} 중복 인스턴스가 감지되어 기존 오브젝트를 유지합니다.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        photonView = GetComponent<PhotonView>();

        EnsureManagerReference(ref TeamManager);
        EnsureManagerReference(ref turnManager);
        EnsureManagerReference(ref characterManager);
        EnsureManagerReference(ref battleCamera);
        EnsureManagerReference(ref battleUIController);

        if (turnManager != null && battleCamera != null)
        {
            battleCamera.RegisterTurnManager(turnManager);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (battleCamera != null)
        {
            battleCamera.UnregisterTurnManager(turnManager);
        }

        if (turnManager != null)
        {
            turnManager.OnTurnStarted -= HandleTurnStarted;
            turnManager.OnTurnTimerChanged -= HandleTurnTimerChanged;
            turnManager.OnTurnPreviewUpdated -= HandleTurnPreviewUpdated;
        }
    }

    protected virtual void Start()
    {
        LogWithActor($"씬 시작 (방 이름: {PhotonNetwork.CurrentRoom?.Name ?? "N/A"}, 플레이어 수: {PhotonNetwork.CurrentRoom?.PlayerCount ?? 0})");

        if (TeamManager == null || turnManager == null)
        {
            Debug.LogError($"{LogPrefix} TeamManager 또는 TurnManager 참조를 찾을 수 없습니다. 씬 구성을 확인하세요.");
            return;
        }

        if (turnManager != null)
        {
            turnManager.OnTurnStarted += HandleTurnStarted;
            // BattleManager가 CharacterManager에게 현재 턴 캐릭터를 알리도록 수정
            turnManager.OnTurnTimerChanged += HandleTurnTimerChanged;
            turnManager.OnTurnPreviewUpdated += HandleTurnPreviewUpdated;
        }

        if (battleUIController == null)
        {
            Debug.LogWarning($"{LogPrefix} BattleUIController 참조가 없습니다. UI 갱신이 이루어지지 않습니다.");
        }
        else
        {
            float remaining = turnManager != null ? turnManager.GetRemainingTurnTime() : 0f;
            float total = turnManager != null ? turnManager.GetTurnDurationSeconds() : 0f;
            battleUIController.UpdateTurnTimer(remaining, total);
        }

        TeamManager.LoadAndDisplayPlayerSelections();

        TransitionState(initialState);
        gameFlowRoutine = StartCoroutine(GameFlowRoutine());
    }

    private IEnumerator GameFlowRoutine()
    {
        // 1. 맵 생성 완료 대기
        TransitionState(BattleState.MapGenerating);
        yield return TeamManager.WaitForMapReady();

        // 2. 스폰 마커 탐색
        TeamManager.FindSpawnMarkers();

        // 3. 팀 배정 완료 대기
        TransitionState(BattleState.AssigningTeams);
        yield return TeamManager.EnsureTeamsAssigned();

        // 4. 캐릭터 스폰
        TransitionState(BattleState.SpawningCharacters);
        yield return TeamManager.SpawnAllCharacters();

        // 5. CharacterManager 초기화 (모든 클라이언트에서 각자 실행)
        // 턴 시스템보다 먼저 초기화하여 UI나 카메라가 잘못된 대상을 참조하는 것을 방지합니다.
        if (characterManager != null)
        {
            // 이 메서드는 현재 로컬 플레이어가 소유한(IsMine) 캐릭터 GameObject 리스트를 반환합니다.
            List<GameObject> myCharacters = TeamManager.GetMySpawnedCharacters();
            characterManager.Initialize(myCharacters);
        }

        // 6. 턴 시스템 시작 (마스터 클라이언트만 실행)
        TransitionState(BattleState.BattleInProgress);
        // 마스터 클라이언트만 전투 시작을 명령하여 모든 클라이언트의 턴 순서가 동일하도록 보장합니다.
        if (PhotonNetwork.IsMasterClient) 
        {
            turnManager.StartBattle(TeamManager.GetAllSpawnedCharacters());
        }
    }

    private void TransitionState(BattleState nextState)
    {
        if (CurrentState == nextState)
        {
            return;
        }

        CurrentState = nextState;
        LogWithActor($"상태 전환 → {CurrentState}");
        OnBattleStateChanged?.Invoke(CurrentState);
    }

    private void EnsureManagerReference<T>(ref T manager) where T : Component
    {
        if (manager != null)
        {
            return;
        }

        manager = GetComponentInChildren<T>();
        if (manager == null)
        {
            manager = FindFirstObjectByType<T>();
            //manager = FindObjectOfType<T>();
        }
    }

    private void HandleTurnStarted(GameObject character)
    {
        string className = ExtractClassName(character);
        Color teamColor = Color.white;
        string teamDisplay = "unknown team";

        if (character == null)
        {
            Debug.LogWarning($"{LogPrefix} TurnManager에서 null 캐릭터로 턴 시작 알림이 도착했습니다.");
            // 캐릭터가 null이더라도 CharacterManager와 UIController를 호출하여 상태를 초기화/갱신합니다.
        }
        else
        {
            PhotonView view = character.GetComponent<PhotonView>();
            string viewInfo = view != null ? $"ViewID {view.ViewID}, IsMine {view.IsMine}" : "PhotonView 없음";
            Debug.Log($"{LogPrefix} 턴 시작 알림 수신 - 캐릭터 {character.name}, {viewInfo}");

            if (view != null)
            {
                ResolveTeamInfo(view.OwnerActorNr, out teamDisplay, out teamColor);
            }
        }

        // [수정] CharacterManager 활성화 로직을 if-else 블록 밖으로 이동
        // character가 null이더라도 호출하여 모든 캐릭터를 비활성화하도록 합니다.
        if (characterManager != null)
        {
            characterManager.SetActiveTurnCharacter(character);
        }

        // [수정] UI 업데이트 로직을 if-else 블록 밖으로 이동
        // character가 null일 때도 UI가 "unknown team"으로 갱신되도록 합니다.
        if (battleUIController != null)
        {
            if (string.IsNullOrWhiteSpace(className))
            {
                battleUIController.UpdateTurnOwner(teamDisplay, teamColor);
            }
            else
            {
                battleUIController.UpdateTurnOwner(teamDisplay, teamColor, className);
            }
        }
    }

    private void HandleTurnTimerChanged(float remainingSeconds, float totalSeconds)
    {
        if (battleUIController != null)
        {
            battleUIController.UpdateTurnTimer(remainingSeconds, totalSeconds);
        }
    }

    /// <summary>
    /// TurnManager로부터 턴 미리보기 순서(ViewID 리스트)를 받아 UI에 갱신을 요청합니다.
    /// </summary>
    private void HandleTurnPreviewUpdated(List<int> turnPreviewViewIDs)
    {
        if (battleUIController != null)
        {
            // TODO: CF_BattleUIController에 UpdateTurnPreview(List<int> viewIDs) 메서드를 구현해야 합니다.
            // 이 메서드는 전달받은 ViewID 리스트를 기반으로 턴 순서 아이콘 등을 갱신합니다.

            // battleUIController.UpdateTurnPreview(turnPreviewViewIDs);

            LogVerbose($"턴 미리보기 UI 갱신 요청: {string.Join(", ", turnPreviewViewIDs)}");
        }
    }


    private void ResolveTeamInfo(int actorNumber, out string display, out Color color)
    {
        display = actorNumber > 0 ? $"actor #{actorNumber}" : "unknown team";
        color = Color.white;

        if (actorNumber <= 0)
        {
            return;
        }

        Player photonPlayer = PhotonNetwork.CurrentRoom?.GetPlayer(actorNumber);

        if (photonPlayer != null && photonPlayer.CustomProperties != null && photonPlayer.CustomProperties.TryGetValue("TeamSide", out var rawTeam))
        {
            if (rawTeam is int teamSideInt && Enum.IsDefined(typeof(TeamManager.TeamSide), teamSideInt))
            {
                ApplyTeamStyle((TeamManager.TeamSide)teamSideInt, out display, out color);
                return;
            }
        }

        if (TeamManager != null && TeamManager.PlayerTeams != null && TeamManager.PlayerTeams.TryGetValue(actorNumber, out var fallbackTeam))
        {
            ApplyTeamStyle(fallbackTeam, out display, out color);
        }
    }

    private void ApplyTeamStyle(TeamManager.TeamSide teamSide, out string display, out Color color)
    {
        switch (teamSide)
        {
            case TeamManager.TeamSide.Blue:
                display = "blue team";
                color = new Color32(0x3A, 0x6D, 0xFF, 0xFF);
                break;
            case TeamManager.TeamSide.Red:
                display = "red team";
                color = new Color32(0xFF, 0x55, 0x55, 0xFF);
                break;
            default:
                display = $"{teamSide.ToString().ToLowerInvariant()} team";
                color = Color.white;
                break;
        }
    }

    private string ExtractClassName(GameObject character)
    {
        if (character == null)
        {
            return null;
        }

        string raw = character.name;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        int cloneIndex = raw.IndexOf('(');
        if (cloneIndex > 0)
        {
            raw = raw.Substring(0, cloneIndex);
        }

        raw = raw.Trim();

        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        return raw.ToLowerInvariant();
    }

    private void LogWithActor(string message)
    {
        int actorNumber = PhotonNetwork.LocalPlayer != null ? PhotonNetwork.LocalPlayer.ActorNumber : -1;
        Debug.Log($"{LogPrefix} [Actor#{actorNumber}] {message}");
    }

    #region Public API (기존 호환성 유지)

    public int[] GetMyCharacters()
    {
        return TeamManager?.GetCharactersForPlayer(PhotonNetwork.LocalPlayer?.ActorNumber ?? -1) ?? Array.Empty<int>();
    }

    public bool IsMyTurn()
    {
        return turnManager != null && turnManager.IsLocalPlayersTurn();
    }

    public Dictionary<int, int[]> GetAllPlayerSelections()
    {
        return TeamManager != null
            ? new Dictionary<int, int[]>(TeamManager.PlayerSelections)
            : new Dictionary<int, int[]>();
    }

    #endregion

    #region Photon Callbacks

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"{LogPrefix} 마스터 클라이언트 변경: Actor#{newMasterClient.ActorNumber}");

        if (PhotonNetwork.IsMasterClient && CurrentState == BattleState.BattleInProgress)
        {
            Debug.Log($"{LogPrefix} 새로운 마스터 클라이언트가 턴 시스템을 재초기화합니다.");

            // [수정] RecalculateTurnOrder()는 더 이상 존재하지 않습니다.
            // StartBattle()을 다시 호출하면 새 마스터 클라이언트가 
            // 자신의 TimelineCalculator를 생성하고 현재 캐릭터 목록으로 타임라인을 빌드한 뒤 턴을 시작합니다.
            if (TeamManager != null && turnManager != null)
            {
                turnManager.StartBattle(TeamManager.GetAllSpawnedCharacters());
            }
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

    #endregion
}
