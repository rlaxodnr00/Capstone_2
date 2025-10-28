using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// NetworkTestScene 전용 턴제 매니저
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
    [Header("턴 설정")]
    public float turnDuration = 15f; // 턴 제한 시간 (15초)
    
    [Header("카메라 설정")]
    public Vector3 cameraOffset = new Vector3(0, 5, -8); // 카메라 오프셋
    public float cameraTransitionSpeed = 3f; // 카메라 전환 속도
    
    [Header("UI (선택사항)")]
    public UnityEngine.UI.Text turnInfoText; // 턴 정보 텍스트
    public UnityEngine.UI.Text timerText; // 타이머 텍스트
    
    // === 게임 상태 ===
    private int currentTurnPlayerActorNumber = -1;
    private double turnStartTime = 0; // Photon 서버 시간
    private bool isGameStarted = false;
    
    // === 참조 ===
    private Camera mainCamera;
    private PhotonView photonView;
    private Dictionary<int, GameObject> playerCharacters = new Dictionary<int, GameObject>();
    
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
        
        Debug.Log("[TurnManager] 초기화 완료");
        
        // 1초 후 게임 시작 (캐릭터 스폰 대기)
        Invoke("InitializeGame", 1f);
    }
    
    void Update()
    {
        if (!isGameStarted) return;
        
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
    }
    
    private void FindPlayerCharacters()
    {
        // 씬에서 모든 PhotonView 찾기
        PhotonView[] allPhotonViews = FindObjectsOfType<PhotonView>();
        
        foreach (PhotonView pv in allPhotonViews)
        {
            if (pv.Owner != null && pv.gameObject.GetComponent<PlayerMovement3D>() != null)
            {
                playerCharacters[pv.Owner.ActorNumber] = pv.gameObject;
                Debug.Log($"[TurnManager] Actor#{pv.Owner.ActorNumber} 캐릭터 발견: {pv.gameObject.name}");
            }
        }
        
        Debug.Log($"[TurnManager] 총 {playerCharacters.Count}명의 플레이어 캐릭터 발견");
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
            { PROP_TURN_START_TIME, PhotonNetwork.Time },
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
        if (turnStartTime <= 0) return;
        
        // 남은 시간 계산 (Photon 서버 시간 기준)
        double elapsed = PhotonNetwork.Time - turnStartTime;
        float remaining = turnDuration - (float)elapsed;
        
        // UI 업데이트
        if (timerText != null)
        {
            timerText.text = $"남은 시간: {Mathf.Max(0, remaining):F1}초";
            
            // 5초 이하면 빨간색
            if (remaining <= 5f)
            {
                timerText.color = Color.red;
            }
            else
            {
                timerText.color = Color.white;
            }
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
            }
        }
        
        // 현재 턴 플레이어 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_CURRENT_TURN))
        {
            currentTurnPlayerActorNumber = (int)propertiesThatChanged[PROP_CURRENT_TURN];
            
            string turnInfo = IsMyTurn() ? "🎮 내 턴!" : $"⏳ Actor#{currentTurnPlayerActorNumber}의 턴";
            Debug.Log($"[TurnManager] {turnInfo}");
            
            // UI 업데이트
            if (turnInfoText != null)
            {
                if (IsMyTurn())
                {
                    turnInfoText.text = "🎮 내 턴!";
                    turnInfoText.color = Color.green;
                }
                else
                {
                    turnInfoText.text = $"⏳ 상대방 턴 (Actor#{currentTurnPlayerActorNumber})";
                    turnInfoText.color = Color.gray;
                }
            }
        }
        
        // 턴 시작 시간 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_TURN_START_TIME))
        {
            turnStartTime = (double)propertiesThatChanged[PROP_TURN_START_TIME];
            Debug.Log($"[TurnManager] 턴 타이머 시작: {turnDuration}초");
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
    }
    
    // ===================================
    // 카메라 제어
    // ===================================
    
    private void UpdateCamera()
    {
        if (mainCamera == null) return;
        if (currentTurnPlayerActorNumber <= 0) return;
        
        // 현재 턴 플레이어의 캐릭터 찾기
        if (!playerCharacters.ContainsKey(currentTurnPlayerActorNumber))
        {
            // 캐릭터를 다시 찾아보기
            FindPlayerCharacters();
            return;
        }
        
        GameObject targetCharacter = playerCharacters[currentTurnPlayerActorNumber];
        
        if (targetCharacter == null) return;
        
        // 목표 카메라 위치 계산
        Vector3 targetPosition = targetCharacter.transform.position + cameraOffset;
        
        // 부드럽게 이동
        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position,
            targetPosition,
            Time.deltaTime * cameraTransitionSpeed
        );
        
        // 캐릭터를 바라보도록
        mainCamera.transform.LookAt(targetCharacter.transform.position + Vector3.up * 0.5f);
    }
    
    // ===================================
    // 디버그 및 유틸리티
    // ===================================
    
    void OnGUI()
    {
        // 디버그 정보 표시
        if (!isGameStarted) return;
        
        GUIStyle style = new GUIStyle();
        style.fontSize = 20;
        style.normal.textColor = IsMyTurn() ? Color.green : Color.gray;
        style.alignment = TextAnchor.UpperCenter;
        
        string turnInfo = IsMyTurn() ? "🎮 내 턴!" : $"⏳ 상대방 턴";
        
        if (turnStartTime > 0)
        {
            double elapsed = PhotonNetwork.Time - turnStartTime;
            float remaining = turnDuration - (float)elapsed;
            turnInfo += $"\n남은 시간: {Mathf.Max(0, remaining):F1}초";
        }
        
        GUI.Label(new Rect(Screen.width / 2 - 100, 10, 200, 80), turnInfo, style);
    }
    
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


