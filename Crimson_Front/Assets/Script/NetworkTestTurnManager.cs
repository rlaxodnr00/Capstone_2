using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;

/// <summary>
/// NetworkTestScene 전용 턴제 매니저 (2D)
/// - 15초마다 자동 턴 전환
/// - 현재 턴 플레이어의 카메라로 시점 전환
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class NetworkTestTurnManager : MonoBehaviourPunCallbacks
{
    // === 싱글톤 ===
    public static NetworkTestTurnManager Instance { get; private set; }
    
    // === Room Properties 키 ===
    private const string PROP_CURRENT_TURN = "CurrentTurn";
    private const string PROP_TURN_START_TIME = "TurnStartTime";
    private const string PROP_GAME_STARTED = "GameStarted";
    
    // === 턴 설정 ===
    [Header("Turn Settings")]
    public float turnDuration = 15f; // Turn time limit (15 seconds)
    
    [Header("Camera Settings (2D)")]
    public Vector2 cameraOffset = new Vector2(0, 0); // Camera offset (XY only for 2D)
    public float cameraTransitionSpeed = 3f; // Camera transition speed

	[Header("Team/Spawn Settings (2D)")]
	public float spawnSideOffset = 2f; // [요구사항 4] 두 캐릭터가 가까이 스폰되어 한 카메라에 담기도록
	public float spawnYLift = -3.5f; // [문제 해결] Ground 위에 배치 (Ground Y=-5, 높이=1, 상단=-4.5. 캐릭터 Collider offset=0.89, size.y=1.94이므로 중심을 Y=-3.5에 배치)
	public Material blueTeamMaterial;
	public Material redTeamMaterial;
	public Transform bluePortal; // Optional: portal transform
	public Transform redPortal; // Optional: portal transform
    
    [Header("UI (선택사항)")]
    public TMP_Text turnInfoText; // 턴 정보 텍스트
    public TMP_Text timerText; // 타이머 텍스트
    
    // === 게임 상태 ===
    private int currentTurnPlayerActorNumber = -1;
    private double turnStartTime = 0; // Photon 서버 시간
    private bool isGameStarted = false;
    
    // === 참조 ===
    private Camera mainCamera;
    private PhotonView photonView;
    private Dictionary<int, GameObject> playerCharacters = new Dictionary<int, GameObject>();

	private enum Team { Blue, Red }
	private Dictionary<int, Team> playerTeams = new Dictionary<int, Team>();
	private bool teamsInitialized = false;
	private bool introPlayed = false;
	private bool isPlayingIntro = false;

	// 2D alignment baseline (XY plane)
	private float introBaselineY = 0f;
	private float introBaselineX = 0f;

	[Header("연출/카운트다운 UI")]
	public TMP_Text centerPromptText; // 화면 중앙 Ready/GO 텍스트
    
    void Awake()
    {
        // 싱글톤 설정
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
        
        photonView = GetComponent<PhotonView>();
    }
    
    void Start()
    {
        mainCamera = Camera.main;
        
        // [요구사항 2] 2D 게임 구성: 카메라를 완전한 전면 뷰로 설정
        if (mainCamera != null)
        {
            // Orthographic 설정
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 5f;
            
            // 카메라를 2D 전면 뷰로 설정 (Z=-10, 회전 없음)
            mainCamera.transform.position = new Vector3(0, 0, -10);
            mainCamera.transform.rotation = Quaternion.identity; // (0, 0, 0) - 전면 뷰
            
            Debug.Log("[TurnManager] Camera set to 2D front view (orthographic, position: (0,0,-10), rotation: (0,0,0))");
        }
        
        Debug.Log("[TurnManager] Initialized");
        
        // Wait 1 second before starting game (allow character spawn)
        Invoke("InitializeGame", 1f);
    }
    
    void Update()
    {
        if (!isGameStarted) return;
		if (isPlayingIntro) return; // 인트로 중에는 메인 카메라 추적 중지
        
        // 턴 타이머 업데이트
        UpdateTurnTimer();
        
        // 카메라 부드럽게 이동
        UpdateCamera();
    }
    
    // ===================================
    // 게임 초기화
    // ===================================
    
    private void InitializeGame()
    {
        // 플레이어 캐릭터 찾기
        FindPlayerCharacters();
        
        // Room Properties 확인
        if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PROP_GAME_STARTED))
        {
            isGameStarted = (bool)PhotonNetwork.CurrentRoom.CustomProperties[PROP_GAME_STARTED];
            
            if (isGameStarted)
            {
                LoadGameState();
                return;
            }
        }
        
		// 마스터가 게임 시작
        if (PhotonNetwork.IsMasterClient)
        {
            StartGame();
        }

        // 캐릭터가 모두 탐지될 때까지 폴링 후 팀/연출 시도
        StartCoroutine(WaitCharactersThenInit());
    }

    private IEnumerator WaitCharactersThenInit()
    {
        // 기대 인원 수
        int expectedPlayers = PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.PlayerCount : 0;

        float timeout = 5f; // 최장 5초 대기 (네트워크 지연 대비)
        float elapsed = 0f;
        while (isActiveAndEnabled)
        {
            if (playerCharacters.Count < expectedPlayers)
            {
                FindPlayerCharacters();
            }
            if (playerCharacters.Count >= Mathf.Max(1, expectedPlayers))
                break;

            if (elapsed >= timeout) break;
            elapsed += 0.2f;
            yield return new WaitForSeconds(0.2f);
        }

		// 게임 시작 상태에서 팀/연출 시도 (마스터/클라 공통)
		TryInitializeTeamsAndCinematic();
    }
    
    private void FindPlayerCharacters()
    {
        // Clear existing to avoid duplicates
        playerCharacters.Clear();
        
        // Find all PhotonViews in scene
        PhotonView[] allPhotonViews = FindObjectsOfType<PhotonView>();
        
        foreach (PhotonView pv in allPhotonViews)
        {
            // Skip if no owner
            if (pv.Owner == null) continue;
            
            // Only find characters with PlayerMovement components (avoid other PhotonViews like TurnManager, GameManager, etc.)
            if (pv.gameObject.GetComponent<PlayerMovement2D>() != null || pv.gameObject.GetComponent<PlayerMovement3D>() != null)
            {
                // Only add if this actor number is a real player (not already added)
                int actorNum = pv.Owner.ActorNumber;
                if (!playerCharacters.ContainsKey(actorNum))
                {
                    playerCharacters[actorNum] = pv.gameObject;
                    Debug.Log($"[TurnManager] Found Actor#{actorNum} character: {pv.gameObject.name}");
                }
                else
                {
                    Debug.LogWarning($"[TurnManager] Duplicate character found for Actor#{actorNum}: {pv.gameObject.name}");
                }
            }
        }
        
        Debug.Log($"[TurnManager] Found {playerCharacters.Count} player characters (expected {PhotonNetwork.CurrentRoom?.PlayerCount})");
    }
    
    // ===================================
    // 게임 시작
    // ===================================
    
    private void StartGame()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        // 랜덤으로 선공 결정
        List<Player> players = PhotonNetwork.CurrentRoom.Players.Values.ToList();
        int randomIndex = Random.Range(0, players.Count);
        int firstPlayerActorNumber = players[randomIndex].ActorNumber;
        
        Debug.Log($"[TurnManager] 게임 시작! 선공: Actor#{firstPlayerActorNumber}");
        
        Hashtable props = new Hashtable
        {
            { PROP_CURRENT_TURN, firstPlayerActorNumber },
            { PROP_GAME_STARTED, true }
        };
        
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }
    
    // ===================================
    // 턴 관리
    // ===================================
    
    public bool IsMyTurn()
    {
        return currentTurnPlayerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber;
    }
    
    public int GetCurrentTurnPlayer()
    {
        return currentTurnPlayerActorNumber;
    }
    
    private void UpdateTurnTimer()
    {
        if (turnStartTime <= 0)
        {
            // 타이머가 시작되지 않았으면 UI 숨김
            if (timerText != null && timerText.gameObject.activeSelf)
            {
                // 타이머가 설정되지 않았지만 UI가 활성화되어 있으면 표시 유지
                timerText.text = "Time: Waiting...";
                timerText.color = Color.yellow;
            }
            return;
        }
        
        // 남은 시간 계산 (Photon 서버 시간 기준)
        double elapsed = PhotonNetwork.Time - turnStartTime;
        float remaining = turnDuration - (float)elapsed;
        
        // UI 업데이트
        if (timerText != null)
        {
            timerText.text = $"Time: {Mathf.Max(0, remaining):F1}s";
            
            // 5초 이하면 빨간색
            if (remaining <= 5f)
            {
                timerText.color = Color.red;
            }
            else if (remaining <= 10f)
            {
                timerText.color = Color.yellow;
            }
            else
            {
                timerText.color = Color.white;
            }
            
            timerText.gameObject.SetActive(true);
        }
        
        // 시간 종료 시 자동 턴 전환 (마스터만)
        if (PhotonNetwork.IsMasterClient && remaining <= 0f)
        {
            Debug.Log("[TurnManager] ⏰ 턴 시간 종료! 자동으로 다음 턴으로 전환");
            NextTurn();
        }
    }
    
    private void NextTurn()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        // 다음 플레이어 결정
        List<Player> players = new List<Player>(PhotonNetwork.CurrentRoom.Players.Values);
        int currentIndex = players.FindIndex(p => p.ActorNumber == currentTurnPlayerActorNumber);
        
        int nextIndex = (currentIndex + 1) % players.Count;
        int nextPlayerActorNumber = players[nextIndex].ActorNumber;
        
        Debug.Log($"[TurnManager] 턴 전환: Actor#{currentTurnPlayerActorNumber} → Actor#{nextPlayerActorNumber}");
        
        Hashtable props = new Hashtable
        {
            { PROP_CURRENT_TURN, nextPlayerActorNumber },
            { PROP_TURN_START_TIME, PhotonNetwork.Time }
        };
        
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }
    
    // ===================================
    // Room Properties 동기화
    // ===================================
    
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        // 게임 시작 상태
        if (propertiesThatChanged.ContainsKey(PROP_GAME_STARTED))
        {
            isGameStarted = (bool)propertiesThatChanged[PROP_GAME_STARTED];
            
            if (isGameStarted)
            {
                Debug.Log("[TurnManager] 게임 시작!");
                // 캐릭터가 모두 준비되었는지 확인 후 진행
                StartCoroutine(WaitCharactersThenInit());
            }
        }
        
        // 현재 턴 플레이어 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_CURRENT_TURN))
        {
            currentTurnPlayerActorNumber = (int)propertiesThatChanged[PROP_CURRENT_TURN];
            
            string turnInfo = IsMyTurn() ? "My Turn" : $"Opponent's Turn (Actor#{currentTurnPlayerActorNumber})";
            Debug.Log($"[TurnManager] {turnInfo}");
            
            // UI 업데이트
            if (turnInfoText != null)
            {
                if (IsMyTurn())
                {
                    turnInfoText.text = "My Turn";
                    turnInfoText.color = Color.green;
                }
                else
                {
                    turnInfoText.text = $"Opponent's Turn (Actor#{currentTurnPlayerActorNumber})";
                    turnInfoText.color = Color.gray;
                }
            }
        }
        
        // 턴 시작 시간 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_TURN_START_TIME))
        {
            double newTurnStartTime = (double)propertiesThatChanged[PROP_TURN_START_TIME];
            
            // turnStartTime이 0이었는데 갑자기 설정되면 첫 타이머 시작
            if (turnStartTime <= 0 && newTurnStartTime > 0)
            {
                Debug.Log($"[TurnManager] ⏰ First turn timer started: {turnDuration} seconds");
            }
            else
            {
                Debug.Log($"[TurnManager] ⏰ Turn timer updated: {turnDuration} seconds, start time: {newTurnStartTime}");
            }
            
            turnStartTime = newTurnStartTime;
            
            // 타이머 시작 시 UI 즉시 업데이트
            if (timerText != null)
            {
                timerText.text = $"Time: {turnDuration:F1}s";
                timerText.color = Color.white;
                timerText.gameObject.SetActive(true);
            }
            
            // 턴 변경 시에도 인트로가 아직이라면 다시 시도 (보통 첫 1회만 실행됨)
            // 하지만 이미 인트로가 재생되었다면 스킵
            if (!introPlayed)
            {
                TryInitializeTeamsAndCinematic();
            }
        }
    }
    
    private void LoadGameState()
    {
        var props = PhotonNetwork.CurrentRoom.CustomProperties;
        
        if (props.ContainsKey(PROP_CURRENT_TURN))
        {
            currentTurnPlayerActorNumber = (int)props[PROP_CURRENT_TURN];
        }
        
        if (props.ContainsKey(PROP_TURN_START_TIME))
        {
            turnStartTime = (double)props[PROP_TURN_START_TIME];
        }
        
        if (props.ContainsKey(PROP_GAME_STARTED))
        {
            isGameStarted = (bool)props[PROP_GAME_STARTED];
        }
        
        Debug.Log($"[TurnManager] 게임 상태 로드 완료 - 현재 턴: Actor#{currentTurnPlayerActorNumber}");

        // 재접속/씬 재진입 등: 캐릭터가 모두 준비되었는지 확인 후 시도
        StartCoroutine(WaitCharactersThenInit());
    }

	// ===================================
	// 팀 배정/스폰/포탈/메터리얼/인트로 연출
	// ===================================

	private void TryInitializeTeamsAndCinematic()
	{
		if (!isGameStarted)
		{
			Debug.LogWarning("[TurnManager] Game not started yet, skipping initialization");
			return;
		}
		if (mainCamera == null)
		{
			Debug.LogWarning("[TurnManager] Main camera is null");
			return;
		}
		
		// [문제 3 해결] currentTurnPlayerActorNumber가 -1이어도 팀 배정은 진행
		// 턴 정보는 나중에 설정될 수 있으므로 팀 배정은 독립적으로 진행
		if (playerCharacters.Count < 1)
		{
			FindPlayerCharacters();
		}

        // 모든 참가자의 캐릭터가 탐지될 때까지 대기
        int expectedPlayers = PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.PlayerCount : playerCharacters.Count;
        if (playerCharacters.Count < Mathf.Max(1, expectedPlayers))
		{
			Debug.Log($"[TurnManager] Waiting for characters: {playerCharacters.Count}/{expectedPlayers}");
			return;
		}

		if (!teamsInitialized)
		{
			bool ok = InitializeTeamsAndPlace();
			if (ok)
			{
				ApplyTeamMaterials();
				SetupPortals();
				teamsInitialized = true;
			}
		}

		// [요구사항 1] 연출 없이 바로 시작
		if (teamsInitialized && !introPlayed)
		{
			introPlayed = true;
			
			// 카메라를 두 캐릭터 중간에 배치
			if (playerCharacters.Count >= 2)
			{
				var actors = playerCharacters.Keys.ToList();
				GameObject char1 = playerCharacters[actors[0]];
				GameObject char2 = playerCharacters[actors[1]];
				
				if (char1 != null && char2 != null)
				{
					Vector3 midPoint = (char1.transform.position + char2.transform.position) / 2f;
					mainCamera.transform.position = new Vector3(midPoint.x, 0f, -10f);
					mainCamera.transform.rotation = Quaternion.identity;
				}
			}
			
			// [문제 3 해결] 타이머 시작 + 현재 턴이 설정되지 않았으면 설정
			if (PhotonNetwork.IsMasterClient)
			{
				// currentTurnPlayerActorNumber가 -1이면 첫 번째 플레이어로 설정
				if (currentTurnPlayerActorNumber <= 0)
				{
					List<Player> players = PhotonNetwork.CurrentRoom.Players.Values.ToList();
					if (players.Count > 0)
					{
						int firstPlayer = players[0].ActorNumber;
						Hashtable props = new Hashtable
						{
							{ PROP_CURRENT_TURN, firstPlayer },
							{ PROP_TURN_START_TIME, PhotonNetwork.Time }
						};
						PhotonNetwork.CurrentRoom.SetCustomProperties(props);
						Debug.Log($"[TurnManager] First turn set to Actor#{firstPlayer} and timer started");
					}
				}
				else
				{
					// 이미 턴이 설정되어 있으면 타이머만 시작
					Hashtable props = new Hashtable
					{
						{ PROP_TURN_START_TIME, PhotonNetwork.Time }
					};
					PhotonNetwork.CurrentRoom.SetCustomProperties(props);
					Debug.Log("[TurnManager] Timer started");
				}
			}
		}
	}

	private bool InitializeTeamsAndPlace()
	{
		// Sort players by ActorNumber (ascending)
		List<int> actorNumbers = playerCharacters.Keys.OrderBy(a => a).ToList();
		if (actorNumbers.Count == 0) return false;

		// For 2 players. Safe handling for single player test
		int blueActor = actorNumbers[0];
		int redActor = actorNumbers.Count > 1 ? actorNumbers[1] : actorNumbers[0];

		playerTeams[blueActor] = Team.Blue;
		playerTeams[redActor] = Team.Red;

		Debug.Log($"[TurnManager] Team assignment - Blue: Actor#{blueActor}, Red: Actor#{redActor}");

		// [요구사항 2, 4] 2D 게임 구성: Ground 위에 정확히 배치
		// Ground: Y=-5, 높이=1 → 상단 Y=-4.5
		// 캐릭터 Collider: offset.y=0.89, size.y=1.94 → Collider 하단 = 중심 - 0.89 + 1.94/2 = 중심 - 0.08
		// Ground 상단(-4.5) 위에 서있으려면 캐릭터 Collider 하단이 -4.5보다 약간 위에 있어야 함
		// 중심 Y=-3.5일 때 Collider 하단 ≈ -3.5 - 0.08 = -3.58 (Ground 상단 -4.5 위에 있음)
		float baselineX = 0f; // 카메라 중심 X=0
		float baselineY = spawnYLift; // Ground 위에 배치 (Y=-3.5, Ground 상단 Y=-4.5 위)

		introBaselineX = baselineX;
		introBaselineY = baselineY;

		// [요구사항 4] 두 캐릭터를 가까이 배치하여 한 카메라에 담기
		// Z는 0으로 설정 (2D에서는 Z 위치가 중요하지 않음, 카메라가 Z=-10에 있음)
		float characterZ = 0f; // 2D에서는 Z=0 (카메라 Z=-10에서 바라봄)
		Vector3 bluePos = new Vector3(baselineX - spawnSideOffset, baselineY, characterZ);
		Vector3 redPos = new Vector3(baselineX + spawnSideOffset, baselineY, characterZ);

		Debug.Log($"[TurnManager] Placing characters - Blue at {bluePos}, Red at {redPos}");

		// Actually place characters
		PlaceCharacter(playerCharacters[blueActor], bluePos, Quaternion.identity);
		PlaceCharacter(playerCharacters[redActor], redPos, Quaternion.identity);

		return true;
	}

	private void PlaceCharacter(GameObject character, Vector3 position, Quaternion rotation)
	{
		// [문제 1 해결] 모든 캐릭터의 Y, Z를 강제로 동일하게 설정
		var rb2d = character.GetComponent<Rigidbody2D>();
		if (rb2d != null)
		{
			// Dynamic으로 설정 - 물리력 적용
			rb2d.bodyType = RigidbodyType2D.Dynamic;
			rb2d.gravityScale = 1f; // [문제 5 해결] 중력 활성화하여 Ground 위에 서있도록
			rb2d.constraints = RigidbodyConstraints2D.FreezeRotation; // Z축 회전 고정
			
			// [핵심] Transform과 Rigidbody2D 위치를 강제로 동일하게 설정
			// Y, Z를 정확히 지정하여 모든 캐릭터가 같은 평면에 있도록
			Vector3 exactPosition = new Vector3(position.x, position.y, position.z);
			character.transform.position = exactPosition;
			character.transform.rotation = rotation;
			character.transform.localScale = Vector3.one; // Scale도 일치시키기
			
			// Rigidbody2D 위치도 정확히 동기화
			rb2d.position = new Vector2(exactPosition.x, exactPosition.y);
			rb2d.linearVelocity = Vector2.zero;
			rb2d.angularVelocity = 0f;
			
			// [문제 해결] 캐릭터가 Ground 위에 정확히 서있도록 Collider2D 확인
			var col2d = character.GetComponent<Collider2D>();
			if (col2d != null)
			{
				Debug.Log($"[TurnManager] Character {character.name} has Collider2D: {col2d.GetType().Name}, offset: {col2d.offset}, size/bounds: {col2d.bounds.size}");
			}
			else
			{
				Debug.LogWarning($"[TurnManager] Character {character.name} has NO Collider2D! Ground collision will fail!");
			}
			
			Debug.Log($"[TurnManager] Placed character {character.name} at EXACT position {exactPosition} (Y={exactPosition.y}, Ground top=-4.5, Z={exactPosition.z})");
		}
		else
		{
			// Fallback to 3D Rigidbody for compatibility
			var rb = character.GetComponent<Rigidbody>();
			if (rb != null)
			{
				rb.position = position;
				character.transform.rotation = rotation;
				rb.linearVelocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
			}
			else
			{
				// Direct transform placement
				character.transform.SetPositionAndRotation(position, rotation);
				Debug.Log($"[TurnManager] Placed character {character.name} at {position} (Direct Transform)");
			}
		}
	}

	private void ApplyTeamMaterials()
	{
		Debug.Log("[TurnManager] Applying team materials...");
		
		foreach (var kvp in playerCharacters)
		{
			int actor = kvp.Key;
			GameObject go = kvp.Value;
			
			if (!playerTeams.ContainsKey(actor))
			{
				Debug.LogWarning($"[TurnManager] No team assigned for Actor#{actor}");
				continue;
			}

			Material mat = playerTeams[actor] == Team.Blue ? blueTeamMaterial : redTeamMaterial;
			
			if (mat == null)
			{
				Debug.LogError($"[TurnManager] Team material is null for Actor#{actor} (Team: {playerTeams[actor]})! Please assign in Inspector.");
				continue;
			}

			Debug.Log($"[TurnManager] Applying {playerTeams[actor]} material to Actor#{actor} ({go.name})");

			// Apply to all Renderers (including SpriteRenderer for 2D)
			Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
			
			if (renderers.Length == 0)
			{
				Debug.LogWarning($"[TurnManager] No Renderers found on {go.name}");
			}
			
			foreach (var r in renderers)
			{
				// Replace all materials in array with team color material
				Material[] materials = new Material[r.sharedMaterials.Length];
				for (int i = 0; i < materials.Length; i++)
				{
					materials[i] = mat;
				}
				r.sharedMaterials = materials;
				Debug.Log($"[TurnManager] Applied material to {r.gameObject.name}");
			}
			
			// SpriteRenderer 별도 처리 (2D 게임)
			SpriteRenderer[] spriteRenderers = go.GetComponentsInChildren<SpriteRenderer>(true);
			foreach (var sr in spriteRenderers)
			{
				sr.color = playerTeams[actor] == Team.Blue ? Color.blue : Color.red;
				Debug.Log($"[TurnManager] Applied color to SpriteRenderer on {sr.gameObject.name}");
			}
		}
		
		Debug.Log("[TurnManager] Team materials application completed");
	}

	private void SetupPortals()
	{
		if (bluePortal == null && redPortal == null) return;

		// 2D alignment: Use XY plane, place portals on left and right
		Vector3 camPos = mainCamera.transform.position;
		float portalXOffset = spawnSideOffset * 2f; // Place portals further out

    if (bluePortal != null)
		{
			Vector3 p = new Vector3(introBaselineX - portalXOffset, introBaselineY, camPos.z);
			bluePortal.position = p;
		}

    if (redPortal != null)
		{
			Vector3 p = new Vector3(introBaselineX + portalXOffset, introBaselineY, camPos.z);
			redPortal.position = p;
		}
	}

	private Vector3? GetTeamCenter(Team team)
	{
		var actors = playerTeams.Where(p => p.Value == team).Select(p => p.Key).ToList();
		if (actors.Count == 0) return null;
		Vector3 sum = Vector3.zero;
		int n = 0;
		foreach (var a in actors)
		{
			if (!playerCharacters.ContainsKey(a) || playerCharacters[a] == null) continue;
			sum += playerCharacters[a].transform.position;
			n++;
		}
		if (n == 0) return null;
		return sum / n;
	}

	private IEnumerator PlayIntroCinematicCoroutine(float duration)
	{
		isPlayingIntro = true;
		Debug.Log("[TurnManager] Starting intro cinematic");
		
		// Camera cinematic: right (larger x) → left (smaller x)
		if (playerCharacters.Count < 1) 
		{ 
			Debug.LogError("[TurnManager] No characters found for intro!");
			isPlayingIntro = false; 
			yield break; 
		}

		var actors = playerCharacters.Keys.ToList();
		int a0 = actors[0];
		int a1 = actors.FirstOrDefault(a => a != a0);
		
		if (!playerCharacters.ContainsKey(a0) || playerCharacters[a0] == null) 
		{ 
			Debug.LogError($"[TurnManager] Character for Actor#{a0} is null!");
			isPlayingIntro = false; 
			yield break; 
		}
		
		if (playerCharacters.Count > 1 && (!playerCharacters.ContainsKey(a1) || playerCharacters[a1] == null)) 
		{ 
			Debug.LogError($"[TurnManager] Character for Actor#{a1} is null!");
			isPlayingIntro = false; 
			yield break; 
		}

		Vector3 p0 = playerCharacters[a0].transform.position;
		Vector3 p1 = playerCharacters.Count > 1 ? playerCharacters[a1].transform.position : (p0 + Vector3.right * spawnSideOffset);

		int rightActor = p0.x >= p1.x ? a0 : a1;
		int leftActor  = p0.x  < p1.x ? a0 : a1;

		Vector3 secondaryTarget = playerCharacters[rightActor].transform.position; // Start: right
		Vector3 primaryTarget   = playerCharacters[leftActor].transform.position;  // End: left

		Debug.Log($"[TurnManager] Intro - Right actor: {rightActor} at {secondaryTarget}, Left actor: {leftActor} at {primaryTarget}");

		// 2D alignment: Fix Y to baseline, keep Z same as camera
		Vector3 camPos = mainCamera.transform.position;
    primaryTarget.y = introBaselineY;
		primaryTarget.z = camPos.z + 1f; // 캐릭터와 같은 Z
    secondaryTarget.y = introBaselineY;
		secondaryTarget.z = camPos.z + 1f; // 캐릭터와 같은 Z

		// 2D camera positions (no LookAt needed for orthographic)
		// 카메라를 캐릭터보다 위/뒤에 배치
		Vector3 startPos = new Vector3(secondaryTarget.x + cameraOffset.x, secondaryTarget.y + cameraOffset.y, camPos.z);
		Vector3 endPos = new Vector3(primaryTarget.x + cameraOffset.x, primaryTarget.y + cameraOffset.y, camPos.z);

		Debug.Log($"[TurnManager] Intro camera - Start: {startPos}, End: {endPos}");

		float t = 0f;
		while (t < 1f)
		{
			t += Time.deltaTime / Mathf.Max(0.01f, duration);
			// Interpolate camera position (focus moves from right to left)
        Vector3 focus = Vector3.Lerp(secondaryTarget, primaryTarget, t);
        focus.y = introBaselineY;
			focus.z = camPos.z + 1f;
			
			Vector3 targetCamPos = new Vector3(focus.x + cameraOffset.x, focus.y + cameraOffset.y, camPos.z);
			mainCamera.transform.position = targetCamPos;
			yield return null;
		}

		// Snap to final position
		mainCamera.transform.position = endPos;
		Debug.Log("[TurnManager] Intro cinematic completed, starting countdown");
    isPlayingIntro = false;

		// After intro, show Ready/GO countdown
    yield return StartCoroutine(PlayReadyGoCountdown());
	}

private IEnumerator PlayReadyGoCountdown()
{
	Debug.Log("[TurnManager] Starting Ready/GO countdown");
	
	if (centerPromptText != null)
	{
		centerPromptText.gameObject.SetActive(true);
		centerPromptText.text = "Ready?";
		Debug.Log("[TurnManager] Ready? text shown");
	}
	else
	{
		Debug.LogWarning("[TurnManager] centerPromptText is null! Cannot show countdown.");
	}
	
	yield return new WaitForSeconds(0.6f);
	
	if (centerPromptText != null)
	{
		centerPromptText.text = "GO!";
		Debug.Log("[TurnManager] GO! text shown");
	}
	
	yield return new WaitForSeconds(0.6f);
	
	if (centerPromptText != null)
	{
		centerPromptText.gameObject.SetActive(false);
		Debug.Log("[TurnManager] Countdown text hidden");
	}

	// 카운트다운 종료 후 마스터가 턴 타이머 시작 시간 설정
	// 모든 클라이언트가 동일한 타이밍에 타이머를 받도록 Room Properties 사용
	if (PhotonNetwork.IsMasterClient)
	{
		Debug.Log("[TurnManager] MasterClient setting turn start time");
		Hashtable props = new Hashtable
		{
			{ PROP_TURN_START_TIME, PhotonNetwork.Time }
		};
		PhotonNetwork.CurrentRoom.SetCustomProperties(props);
		Debug.Log($"[TurnManager] Turn start time set to: {PhotonNetwork.Time}");
	}
	else
	{
		Debug.Log("[TurnManager] Non-master client waiting for turn start time from master");
	}
}
    
    // ===================================
    // 카메라 제어
    // ===================================
    
    // [요구사항 5] 턴 변경 시 카메라가 턴 소유 객체를 보여줌
    private void UpdateCamera()
    {
        if (mainCamera == null) return;
        if (currentTurnPlayerActorNumber <= 0) return;
        if (isPlayingIntro) return; // 인트로 중에는 카메라 이동 안함
        
        // Find current turn player's character
        if (!playerCharacters.ContainsKey(currentTurnPlayerActorNumber))
        {
            // Try finding characters again
            FindPlayerCharacters();
            if (!playerCharacters.ContainsKey(currentTurnPlayerActorNumber))
            {
                Debug.LogWarning($"[TurnManager] Cannot find character for Actor#{currentTurnPlayerActorNumber}");
                return;
            }
        }
        
        GameObject targetCharacter = playerCharacters[currentTurnPlayerActorNumber];
        
        if (targetCharacter == null) 
        {
            Debug.LogWarning($"[TurnManager] Character for Actor#{currentTurnPlayerActorNumber} is null!");
            return;
        }
        
        // [요구사항 2] 2D 전면 뷰: 카메라를 캐릭터 X 위치에 따라만 이동 (Y, Z는 고정)
        Vector3 charPos = targetCharacter.transform.position;
        
        // 2D 전면 뷰: 카메라 Y=0, Z=-10 고정, X만 캐릭터를 따라감
        Vector3 targetPosition = new Vector3(
            charPos.x + cameraOffset.x, // 캐릭터 X 위치
            0f, // Y는 항상 0 (2D 전면 뷰)
            -10f // Z는 항상 -10 (2D orthographic)
        );
        
        // Smoothly move camera (X축만 이동)
        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position,
            targetPosition,
            Time.deltaTime * cameraTransitionSpeed
        );
        
        // 카메라 회전은 항상 (0, 0, 0) 유지 (전면 뷰)
        mainCamera.transform.rotation = Quaternion.identity;
    }
    
    // ===================================
    // 디버그 및 유틸리티
    // ===================================
    
    // OnGUI 제거 - Inspector에 할당한 TMP_Text만 사용
    
    // 플레이어가 방을 나갔을 때
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"[TurnManager] Actor#{otherPlayer.ActorNumber} 퇴장");
        
        // 캐릭터 리스트에서 제거
        if (playerCharacters.ContainsKey(otherPlayer.ActorNumber))
        {
            playerCharacters.Remove(otherPlayer.ActorNumber);
        }
        
        // 나간 플레이어가 현재 턴이었다면 다음 턴으로
        if (PhotonNetwork.IsMasterClient && currentTurnPlayerActorNumber == otherPlayer.ActorNumber)
        {
            Debug.Log("[TurnManager] 현재 턴 플레이어가 퇴장하여 다음 턴으로 전환");
            NextTurn();
        }
    }
}



