using System;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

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
    private const string PROP_BATTLE_READY = "BattleReady"; // 전투 준비 완료 여부

    public static BattleManager Instance { get; private set; }

    [Header("매니저 참조")]
    [SerializeField] private TeamManager TeamManager;
    [SerializeField] private TurnManager turnManager;
    [SerializeField] private CharacterManager characterManager;
    [SerializeField] private BattleCamera battleCamera;
    [SerializeField] private CF_BattleUIController battleUIController;

    [Header("Hazard Settings")]
    [SerializeField] private CF_EventManager hazardEventManager;
    [SerializeField] private CF_MapProfile hazardProfile;
    [SerializeField] private bool autoScheduleHazards = true;
    [SerializeField] private int hazardSeedOverride;

    [Header("상태 설정")]
    [SerializeField] private BattleState initialState = BattleState.Initializing;

    private PhotonView photonView;
    private Coroutine gameFlowRoutine;
    private BattleContext hazardContext;
    private bool hazardContextReady;
    private bool hazardPlanInitialized;
    private bool hazardSeedResolved;
    private int hazardSeed;
    private const string PropHazardSeed = "HazardSeed";
    private readonly List<string> _removedEventsBuffer = new();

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
            turnManager.OnTurnNumberChanged -= HandleTurnNumberAdvanced;
        }

        if (hazardEventManager != null)
        {
            hazardEventManager.OnEventTelegraph -= HandleHazardTelegraph;
        }
    }

    /// <summary>
    /// 로컬 플레이어 전용 카메라 전경 토글 (UI 버튼에서 호출).
    /// </summary>
    public void ToggleCameraOverview()
    {
        if (battleCamera == null)
        {
            Debug.LogWarning($"{LogPrefix} BattleCamera 참조가 없습니다. 전경 시점을 토글할 수 없습니다.");
            return;
        }

        battleCamera.ToggleOverview();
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
            turnManager.OnTurnNumberChanged += HandleTurnNumberAdvanced;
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
        InitializeHazardSystem();

        TransitionState(initialState);
        
        // 로딩 완료 후 게임 플로우 시작
        StartCoroutine(WaitForAllPlayersReady());
    }

    /// <summary>
    /// 모든 플레이어의 로딩 완료를 기다립니다 (GameSceneManager와 동일한 구조)
    /// </summary>
    private IEnumerator WaitForAllPlayersReady()
    {
        LogWithActor("전투 씬 로딩 시작...");
        
        // 리소스 로딩 시뮬레이션 (실제 로딩 시간)
        yield return new WaitForSeconds(1.0f);
        
        // 로컬 플레이어 Ready 설정
        SetBattleReady(true);
        
        // 모든 플레이어가 Ready될 때까지 대기
        float timeout = 30f;
        float elapsed = 0f;
        float checkInterval = 0.5f;
        
        while (elapsed < timeout)
        {
            // 상대방이 로딩 중 나갔는지 확인
            if (PhotonNetwork.CurrentRoom.PlayerCount < 2)
            {
                Debug.LogError("상대방이 연결을 끊었습니다. 로비로 돌아갑니다.");
                // TODO: 로비로 이동하는 함수 호출 (예: LeaveRoomAndLoadLobby())
                yield break; 
            }

            //이미 게임이 시작되었다면(변수가 null이 아니면) 코루틴 종료
            if (gameFlowRoutine != null) 
            {
                 yield break;
            }

            if (AreAllPlayersBattleReady())
            {
                LogWithActor("모든 플레이어 로딩 완료! 게임 플로우 시작");
                gameFlowRoutine = StartCoroutine(GameFlowRoutine());
                yield break;
            }
            
            elapsed += checkInterval;
            yield return new WaitForSeconds(checkInterval);
        }
        
        LogWithActor($"로딩 대기 타임아웃 ({timeout}초). 게임 플로우를 강제로 시작합니다."); //추후 게임 종료로 수정
        gameFlowRoutine = StartCoroutine(GameFlowRoutine());
    }

    /// <summary>
    /// 로컬 플레이어의 전투 준비 상태를 설정합니다.
    /// </summary>
    private void SetBattleReady(bool ready)
    {
        Hashtable props = new Hashtable
        {
            { PROP_BATTLE_READY, ready }
        };
        PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        LogWithActor($"전투 준비 상태 설정: {ready}");
    }

    /// <summary>
    /// 모든 플레이어가 전투 준비를 마쳤는지 확인합니다.
    /// </summary>
    private bool AreAllPlayersBattleReady()
    {
        if (!PhotonNetwork.InRoom) return false;
        
        int readyCount = 0;
        int totalCount = 0;
        
        foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            totalCount++;
            if (player.CustomProperties.ContainsKey(PROP_BATTLE_READY) && 
                (bool)player.CustomProperties[PROP_BATTLE_READY])
            {
                readyCount++;
            }
        }
        
        bool allReady = readyCount == totalCount && totalCount >= 2;
        if (allReady)
        {
            LogWithActor($"모든 플레이어 준비 완료: {readyCount}/{totalCount}");
        }
        
        return allReady;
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

        // [문제 해결] 스폰된 모든 캐릭터의 레이어를 확정된 팀 정보에 따라 설정합니다.
        // 이 시점에는 모든 클라이언트가 PlayerTeams 정보를 동기화한 상태입니다.
        TeamManager.SetCharacterLayers();

        // [추가] 모든 캐릭터의 사망 이벤트 구독
        SubscribeToCharacterDeathEvents();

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
        // [수정] 비마스터 클라이언트도 StartBattle을 호출하여 기존 턴 정보를 동기화할 수 있도록 함
        if (PhotonNetwork.IsMasterClient) 
        {
            turnManager.StartBattle(TeamManager.GetAllSpawnedCharacters());
        }
        else
        {
            // 비마스터 클라이언트는 약간의 지연 후 동기화 시도 (룸 프로퍼티가 설정될 시간 확보)
            StartCoroutine(DelayedTurnSync());
        }
    }

    /// <summary>
    /// 비마스터 클라이언트가 턴 정보를 동기화하기 전에 잠시 대기합니다.
    /// </summary>
    private IEnumerator DelayedTurnSync()
    {
        yield return new WaitForSeconds(0.5f); // 룸 프로퍼티 동기화 대기
        
        if (turnManager != null && TeamManager != null)
        {
            turnManager.StartBattle(TeamManager.GetAllSpawnedCharacters());
        }
    }

    private void InitializeHazardSystem()
    {
        if (hazardContextReady)
        {
            return;
        }

        if (hazardEventManager == null)
        {
            hazardEventManager = CF_EventManager.Instance;
            if (hazardEventManager == null)
            {
                hazardEventManager = FindFirstObjectByType<CF_EventManager>(FindObjectsInactive.Include);
            }
        }

        if (hazardEventManager == null)
        {
            Debug.LogWarning($"{LogPrefix} CF_EventManager 참조를 찾을 수 없어 Hazard 시스템이 비활성화됩니다.");
            return;
        }

        if (battleUIController != null)
        {
            CF_EnvUI.BindUI(battleUIController);
        }

        hazardContext = new BattleContext
        {
            EnumerateActors = EnumerateBattleActors,
            OnEnvIcon = (id, remain) => CF_EnvUI.UpdateIcon(id, remain),
            rng = ResolveSharedSeed(),
            CurrentTurn = turnManager != null ? turnManager.GetCurrentTurnNumber() : 0,
            IsAuthoritative = PhotonNetwork.IsMasterClient
        };
        hazardEventManager.InjectContext(hazardContext);
        hazardEventManager.OnEventTelegraph += HandleHazardTelegraph;
        hazardContextReady = true;

        if (PhotonNetwork.IsMasterClient)
        {
            EnsureHazardSeed();
            TryBuildHazardPlan();
        }
    }

    private System.Random ResolveSharedSeed()
    {
        const string PropMapSeed = "MapSeed";
        if (PhotonNetwork.CurrentRoom != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropMapSeed, out var value) &&
            value is int mapSeed)
        {
            return new System.Random(mapSeed);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            int newSeed = UnityEngine.Random.Range(1, int.MaxValue);
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { PropMapSeed, newSeed } });
            return new System.Random(newSeed);
        }

        return new System.Random(); // fallback (시드가 들어올 때까지 동일 상태 보장 어려움)
    }

    private void EnsureHazardSeed()
    {
        if (!autoScheduleHazards || hazardSeedResolved)
        {
            if (hazardSeedResolved && hazardContext != null)
            {
                hazardContext.rng = new System.Random(hazardSeed);
            }

            return;
        }

        if (PhotonNetwork.CurrentRoom != null &&
            PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropHazardSeed, out var rawSeed) &&
            rawSeed is int storedSeed)
        {
            hazardSeed = storedSeed;
            hazardSeedResolved = true;
            if (hazardContext != null)
            {
                hazardContext.rng = new System.Random(hazardSeed);
            }

            TryBuildHazardPlan();
            return;
        }

        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        hazardSeed = hazardSeedOverride != 0 ? hazardSeedOverride : UnityEngine.Random.Range(1, int.MaxValue);
        hazardSeedResolved = true;
        if (hazardContext != null)
        {
            hazardContext.rng = new System.Random(hazardSeed);
        }

        if (PhotonNetwork.CurrentRoom != null)
        {
            Hashtable props = new Hashtable
            {
                { PropHazardSeed, hazardSeed }
            };
            PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        }

        TryBuildHazardPlan();
    }

    private void TryBuildHazardPlan()
    {
        if (hazardPlanInitialized || !hazardContextReady || !hazardSeedResolved || !autoScheduleHazards)
        {
            return;
        }

        if (hazardEventManager == null)
        {
            return;
        }

        if (hazardProfile == null)
        {
            Debug.LogWarning($"{LogPrefix} HazardProfile이 지정되지 않아 환경 이벤트를 스케줄하지 않습니다.");
            hazardPlanInitialized = true;
            return;
        }

        foreach (HazardEventDef definition in CF_EventPlanner.Build(hazardSeed, hazardProfile))
        {
            if (definition == null)
            {
                continue;
            }

            HazardEventDef runtimeDef = ScriptableObject.Instantiate(definition);
            hazardEventManager.Schedule(runtimeDef);
        }

        hazardPlanInitialized = true;
    }

    private IEnumerable<IBattleActor> EnumerateBattleActors()
    {
        if (TeamManager == null)
        {
            yield break;
        }

        List<GameObject> characters = TeamManager.GetAllSpawnedCharacters();
        foreach (GameObject character in characters)
        {
            if (character == null)
            {
                continue;
            }

            if (character.TryGetComponent<IBattleActor>(out var actor) && actor != null)
            {
                yield return actor;
            }
        }
    }

    private void HandleTurnNumberAdvanced(int turnNumber)
    {
        if (!hazardContextReady || hazardEventManager == null)
            return;

        hazardContext.CurrentTurn = turnNumber;

        // 모든 클라이언트가 같은 턴 처리
        IReadOnlyList<string> removed = hazardEventManager.OnTurnStart(turnNumber);

        if (!PhotonNetwork.IsMasterClient)
            return;

        _removedEventsBuffer.Clear();
        _removedEventsBuffer.AddRange(removed);

        photonView.RPC(nameof(RPC_SyncHazardTurn),
            RpcTarget.Others,
            turnNumber,
            _removedEventsBuffer.ToArray());
    }

    [PunRPC]
    private void RPC_SyncHazardTurn(int turnNumber, string[] removedEventIds)
    {
        if (!hazardContextReady || hazardEventManager == null)
            return;

        // 비마스터도 같은 턴 수치를 기록(스폰/틱은 기존대로)
        hazardContext.CurrentTurn = turnNumber;
        hazardEventManager.OnTurnStart(turnNumber);

        if (removedEventIds != null && removedEventIds.Length > 0)
        {
            hazardEventManager.ForceDisarmEvents(removedEventIds);
        }
    }

    private void HandleHazardTelegraph(HazardEventRuntimeInfo info)
    {
        // 마스터 클라이언트만 RPC로 모든 클라이언트에 이벤트 UI 동기화
        if (PhotonNetwork.IsMasterClient && photonView != null)
        {
            // HazardEventRuntimeInfo를 직렬화 가능한 형태로 변환 (RPC 파라미터로 전달)
            string eventId = info.eventId ?? "";
            Vector2 worldPos = info.worldPos;
            float areaRadius = info.areaRadius;
            int startTurn = info.startTurn;
            int endTurn = info.endTurn;
            int currentTurn = info.currentTurn;
            
            photonView.RPC(nameof(RPC_SyncHazardTelegraph), RpcTarget.All, 
                eventId, worldPos, areaRadius, startTurn, endTurn, currentTurn);
        }
    }
    
    /// <summary>
    /// [RPC] 모든 클라이언트에서 이벤트 UI를 동기화합니다.
    /// </summary>
    [PunRPC]
    private void RPC_SyncHazardTelegraph(string eventId, Vector2 worldPos, float areaRadius, 
        int startTurn, int endTurn, int currentTurn)
    {
        if (battleUIController != null)
        {
            // HazardEventRuntimeInfo 객체 생성
            var info = new HazardEventRuntimeInfo
            {
                eventId = eventId,
                worldPos = worldPos,
                areaRadius = areaRadius,
                startTurn = startTurn,
                endTurn = endTurn,
                currentTurn = currentTurn
            };
            battleUIController.NotifyHazardTelegraph(info);
        }
    }

    private void RefreshHazardAuthority()
    {
        if (hazardContext != null)
        {
            hazardContext.IsAuthoritative = PhotonNetwork.IsMasterClient;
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

            if (battleUIController != null)
            {
                // [수정] 턴 변경 시 UI 버튼 활성화/비활성화
                battleUIController.SetPlayerActionButtonsActive(turnManager != null && turnManager.IsLocalPlayersTurn());
            }

            // [문제 해결] SkillUIManager에 현재 턴 캐릭터를 직접 전달하여 AP 바와 스킬 UI를 갱신합니다.
            // 이렇게 하면 내 턴이 아니더라도 상대방의 AP를 정확하게 표시할 수 있습니다.
            var skillUIManager = FindFirstObjectByType<SkillUIManager>();
            if (skillUIManager != null)
            {
                skillUIManager.SetCharacter(character);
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
    /// TurnManager로부터 턴 미리보기 데이터를 받아 UI에 갱신을 요청합니다.
    /// </summary>
    private void HandleTurnPreviewUpdated(List<TurnPreviewData> turnPreviewList)
    {
        if (battleUIController != null)
        {
            // CF_BattleUIController는 이미 OnTurnPreviewUpdated 이벤트를 직접 구독하므로
            // 여기서는 로그만 남깁니다.
            LogVerbose($"턴 미리보기 UI 갱신 요청: {turnPreviewList?.Count ?? 0}개 항목");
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

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (changedProps.ContainsKey(PROP_BATTLE_READY))
        {
            bool readyValue = (bool)changedProps[PROP_BATTLE_READY];
            LogWithActor($"Actor#{targetPlayer.ActorNumber} 전투 준비 상태 변경: {readyValue}");
            /*
            // 구조 개선, WaitForAllPlayersReady 코루틴과 중복되므로 주석 처리
            // 마스터 클라이언트가 모든 플레이어 준비 여부 확인
            if (PhotonNetwork.IsMasterClient && AreAllPlayersBattleReady())
            {
                // 이미 게임 플로우가 시작되지 않았다면 시작
                if (gameFlowRoutine == null && CurrentState == BattleState.Initializing)
                {
                    LogWithActor("모든 플레이어 준비 완료 확인 - 게임 플로우 시작");
                    gameFlowRoutine = StartCoroutine(GameFlowRoutine());
                }
            }
            */
        }
    }

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"{LogPrefix} 마스터 클라이언트 변경: Actor#{newMasterClient.ActorNumber}");
        RefreshHazardAuthority();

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

        if (PhotonNetwork.IsMasterClient)
        {
            InitializeHazardSystem();
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        base.OnRoomPropertiesUpdate(propertiesThatChanged);

        if (propertiesThatChanged == null || propertiesThatChanged.Count == 0)
        {
            return;
        }

        if (propertiesThatChanged.ContainsKey(PropHazardSeed) && propertiesThatChanged[PropHazardSeed] != null)
        {
            hazardSeed = Convert.ToInt32(propertiesThatChanged[PropHazardSeed]);
            hazardSeedResolved = true;

            if (hazardContext != null)
            {
                hazardContext.rng = new System.Random(hazardSeed);
            }

            TryBuildHazardPlan();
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

    /// <summary>
    /// 모든 캐릭터의 사망 이벤트를 구독합니다.
    /// </summary>
    private void SubscribeToCharacterDeathEvents()
    {
        List<GameObject> allCharacters = TeamManager.GetAllSpawnedCharacters();
        foreach (GameObject character in allCharacters)
        {
            if (character == null) continue;

            CharacterHealth health = character.GetComponent<CharacterHealth>();
            if (health != null)
            {
                health.OnDied += () => HandleCharacterDeath(character);
                LogVerbose($"캐릭터 사망 이벤트 구독: {character.name}");
            }
        }
    }

    /// <summary>
    /// 캐릭터 사망 시 호출되는 핸들러입니다.
    /// 사망 모션을 재생하고 캐릭터를 비활성화합니다 (삭제하지 않음).
    /// </summary>
    private void HandleCharacterDeath(GameObject character)
    {
        if (character == null) return;

        Log($"캐릭터 사망 처리 시작: {character.name}");

        // 1. TurnManager에서 행동 서열에서 제거
        if (turnManager != null)
        {
            turnManager.RemoveCharacterFromBattle(character);
        }

        // 2. 게임 종료 조건 즉시 체크 (팀 전멸 확인)
        if (turnManager != null && !turnManager.IsGameEnded())
        {
            if (turnManager.CheckGameEndConditionsImmediate())
            {
                Log("팀 전멸로 인한 게임 종료 조건 감지");
                // HandleGameEnd는 StartNextTurn에서 호출되므로 여기서는 체크만
            }
        }

        // 3. 사망 애니메이션 재생 후 컴포넌트 비활성화 (지연 처리)
        PhotonView pv = character.GetComponent<PhotonView>();
        if (pv != null)
        {
            // 사망 애니메이션 완료 후 비활성화하기 위해 코루틴 시작
            StartCoroutine(DisableCharacterAfterDeathAnimation(character, pv));
        }
        else
        {
            // PhotonView가 없으면 로컬에서만 지연 비활성화
            StartCoroutine(DisableCharacterAfterDeathAnimationLocal(character));
        }
    }

    /// <summary>
    /// 사망 애니메이션 완료 후 캐릭터 컴포넌트를 비활성화합니다.
    /// </summary>
    private IEnumerator DisableCharacterAfterDeathAnimation(GameObject character, PhotonView pv)
    {
        // 사망 애니메이션이 재생되는 시간 대기 (CharacterAnimation.DieAndDeactivate의 WaitForSeconds와 동일)
        yield return new WaitForSeconds(1.2f); // 애니메이션 시간 + 약간의 여유

        // 모든 클라이언트에서 컴포넌트 비활성화
        if (pv != null && pv.gameObject != null)
        {
            pv.RPC(nameof(RPC_DisableCharacter), RpcTarget.All);
        }
    }

    /// <summary>
    /// 사망 애니메이션 완료 후 캐릭터 컴포넌트를 로컬에서만 비활성화합니다.
    /// </summary>
    private IEnumerator DisableCharacterAfterDeathAnimationLocal(GameObject character)
    {
        yield return new WaitForSeconds(1.2f); // 애니메이션 시간 + 약간의 여유
        
        if (character != null)
        {
            DisableCharacterComponents(character);
            Log($"캐릭터 비활성화 완료 (일반): {character.name}");
        }
    }

    /// <summary>
    /// [RPC] 모든 클라이언트에서 캐릭터를 비활성화합니다.
    /// </summary>
    [PunRPC]
    private void RPC_DisableCharacter(PhotonMessageInfo info)
    {
        PhotonView pv = info.photonView;
        if (pv != null && pv.gameObject != null)
        {
            DisableCharacterComponents(pv.gameObject);
            Log($"캐릭터 비활성화 완료: {pv.gameObject.name}");
        }
    }

    /// <summary>
    /// 캐릭터의 물리적 영향을 제거하고 비활성화합니다.
    /// </summary>
    private void DisableCharacterComponents(GameObject character)
    {
        if (character == null) return;

        // 1. Rigidbody2D 비활성화 (물리 영향 제거)
        Rigidbody2D rb = character.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.isKinematic = true;
            rb.simulated = false;
        }

        // 2. Collider2D 비활성화 (충돌 제거)
        Collider2D[] colliders = character.GetComponents<Collider2D>();
        foreach (var collider in colliders)
        {
            if (collider != null)
            {
                collider.enabled = false;
            }
        }

        // 3. CharacterController2D 비활성화 (이동 제거)
        CharacterController2D controller = character.GetComponent<CharacterController2D>();
        if (controller != null)
        {
            controller.enabled = false;
        }

        // 4. CharacterCombat 비활성화 (전투 제거)
        CharacterCombat combat = character.GetComponent<CharacterCombat>();
        if (combat != null)
        {
            combat.enabled = false;
        }

        // 5. CharacterAP 비활성화 (AP 관리 제거)
        CharacterAP characterAP = character.GetComponent<CharacterAP>();
        if (characterAP != null)
        {
            characterAP.enabled = false;
        }

        // 캐릭터는 삭제하지 않고 그대로 유지 (사망 모션 표시용)
        // gameObject.SetActive(false)는 하지 않음 (애니메이션이 보이도록)
    }

    #endregion
}
