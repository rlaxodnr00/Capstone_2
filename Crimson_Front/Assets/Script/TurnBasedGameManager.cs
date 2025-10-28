using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;

/// <summary>
/// 턴제 게임의 턴 관리 시스템
/// AllTestSceneManager와 함께 사용하거나 독립적으로 사용 가능
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class TurnBasedGameManager : MonoBehaviourPunCallbacks
{
    // === 싱글톤 ===
    public static TurnBasedGameManager Instance { get; private set; }
    
    // === Room Properties 키 ===
    private const string PROP_CURRENT_TURN = "CurrentTurn"; // 현재 턴 플레이어
    private const string PROP_TURN_NUMBER = "TurnNumber";   // 현재 턴 번호
    private const string PROP_GAME_STATE = "GameState";     // 게임 상태
    
    // === 게임 상태 ===
    public enum GameState
    {
        WaitingForPlayers,  // 플레이어 대기 중
        GameStarting,       // 게임 시작 중
        PlayerTurn,         // 플레이어 턴
        Processing,         // 턴 처리 중 (애니메이션 재생 등)
        GameOver            // 게임 종료
    }
    
    [Header("게임 상태")]
    public GameState currentGameState = GameState.WaitingForPlayers;
    public int currentTurnPlayerActorNumber = -1;
    public int turnNumber = 0;
    
    [Header("턴 설정")]
    public float turnTimeLimit = 30f; // 턴 제한 시간 (초)
    public bool enableTurnTimer = false; // 턴 타이머 활성화
    
    private float currentTurnTimeRemaining = 0f;
    
    // === 이벤트 (UI 업데이트 등에 사용) ===
    public delegate void TurnChangedHandler(int newTurnPlayerActorNumber);
    public event TurnChangedHandler OnTurnChanged;
    
    public delegate void GameStateChangedHandler(GameState newState);
    public event GameStateChangedHandler OnGameStateChanged;
    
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
    }
    
    void Start()
    {
        Debug.Log("[TurnManager] 초기화 완료");
        
        // 초기 상태 로드
        LoadGameState();
    }
    
    void Update()
    {
        // 턴 타이머 업데이트
        if (enableTurnTimer && currentGameState == GameState.PlayerTurn)
        {
            if (IsMyTurn())
            {
                currentTurnTimeRemaining -= Time.deltaTime;
                
                if (currentTurnTimeRemaining <= 0f)
                {
                    Debug.LogWarning("[TurnManager] 턴 시간 초과! 자동으로 턴 종료");
                    EndTurn();
                }
            }
        }
    }
    
    // ===================================
    // 게임 시작
    // ===================================
    
    /// <summary>
    /// 게임 시작 (마스터만 호출)
    /// </summary>
    public void StartGame(int firstPlayerActorNumber)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogError("[TurnManager] 마스터만 게임을 시작할 수 있습니다!");
            return;
        }
        
        Debug.Log($"[TurnManager] 게임 시작! 선공: Actor#{firstPlayerActorNumber}");
        
        Hashtable props = new Hashtable
        {
            { PROP_CURRENT_TURN, firstPlayerActorNumber },
            { PROP_TURN_NUMBER, 1 },
            { PROP_GAME_STATE, (int)GameState.PlayerTurn }
        };
        
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }
    
    // ===================================
    // 턴 관리
    // ===================================
    
    /// <summary>
    /// 내 턴인지 확인
    /// </summary>
    public bool IsMyTurn()
    {
        return currentTurnPlayerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber 
               && currentGameState == GameState.PlayerTurn;
    }
    
    /// <summary>
    /// 턴 종료 (현재 턴 플레이어만 호출 가능)
    /// </summary>
    public void EndTurn()
    {
        if (!IsMyTurn())
        {
            Debug.LogWarning("[TurnManager] 내 턴이 아닙니다!");
            return;
        }
        
        Debug.Log("[TurnManager] 턴 종료 요청");
        
        // RPC로 모든 클라이언트에게 알림
        PhotonView pv = GetComponent<PhotonView>();
        if (pv != null)
        {
            pv.RPC("RPC_EndTurn", RpcTarget.AllBuffered, PhotonNetwork.LocalPlayer.ActorNumber);
        }
    }
    
    /// <summary>
    /// [RPC] 턴 종료 처리
    /// </summary>
    [PunRPC]
    void RPC_EndTurn(int playerActorNumber)
    {
        if (playerActorNumber != currentTurnPlayerActorNumber)
        {
            Debug.LogWarning($"[TurnManager] Actor#{playerActorNumber}가 턴 종료를 시도했지만 현재 턴이 아닙니다!");
            return;
        }
        
        Debug.Log($"[TurnManager] Actor#{playerActorNumber} 턴 종료");
        
        // 마스터가 다음 턴으로 전환
        if (PhotonNetwork.IsMasterClient)
        {
            NextTurn();
        }
    }
    
    /// <summary>
    /// 다음 턴으로 전환 (마스터만 호출)
    /// </summary>
    private void NextTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }
        
        // 다음 플레이어 결정
        List<Player> players = new List<Player>(PhotonNetwork.CurrentRoom.Players.Values);
        int currentIndex = players.FindIndex(p => p.ActorNumber == currentTurnPlayerActorNumber);
        
        int nextIndex = (currentIndex + 1) % players.Count;
        int nextPlayerActorNumber = players[nextIndex].ActorNumber;
        
        // 새 턴 시작
        int newTurnNumber = turnNumber;
        
        // 한 바퀴 돌았으면 턴 번호 증가
        if (nextIndex == 0)
        {
            newTurnNumber++;
        }
        
        Debug.Log($"[TurnManager] 턴 전환: Actor#{currentTurnPlayerActorNumber} → Actor#{nextPlayerActorNumber} (턴 {newTurnNumber})");
        
        Hashtable props = new Hashtable
        {
            { PROP_CURRENT_TURN, nextPlayerActorNumber },
            { PROP_TURN_NUMBER, newTurnNumber },
            { PROP_GAME_STATE, (int)GameState.PlayerTurn }
        };
        
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }
    
    // ===================================
    // Room Properties 동기화
    // ===================================
    
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        bool stateChanged = false;
        
        // 현재 턴 플레이어 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_CURRENT_TURN))
        {
            currentTurnPlayerActorNumber = (int)propertiesThatChanged[PROP_CURRENT_TURN];
            stateChanged = true;
            
            Debug.Log($"[TurnManager] 턴 변경: Actor#{currentTurnPlayerActorNumber}");
            
            // 턴 타이머 초기화
            if (IsMyTurn() && enableTurnTimer)
            {
                currentTurnTimeRemaining = turnTimeLimit;
            }
            
            // 이벤트 발생
            OnTurnChanged?.Invoke(currentTurnPlayerActorNumber);
        }
        
        // 턴 번호 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_TURN_NUMBER))
        {
            turnNumber = (int)propertiesThatChanged[PROP_TURN_NUMBER];
            Debug.Log($"[TurnManager] 턴 번호: {turnNumber}");
        }
        
        // 게임 상태 업데이트
        if (propertiesThatChanged.ContainsKey(PROP_GAME_STATE))
        {
            GameState newState = (GameState)(int)propertiesThatChanged[PROP_GAME_STATE];
            
            if (newState != currentGameState)
            {
                Debug.Log($"[TurnManager] 게임 상태 변경: {currentGameState} → {newState}");
                currentGameState = newState;
                OnGameStateChanged?.Invoke(newState);
            }
        }
        
        // UI 업데이트
        if (stateChanged)
        {
            UpdateTurnUI();
        }
    }
    
    /// <summary>
    /// Room Properties에서 게임 상태 로드
    /// </summary>
    private void LoadGameState()
    {
        if (PhotonNetwork.CurrentRoom == null)
        {
            return;
        }
        
        var props = PhotonNetwork.CurrentRoom.CustomProperties;
        
        if (props.ContainsKey(PROP_CURRENT_TURN))
        {
            currentTurnPlayerActorNumber = (int)props[PROP_CURRENT_TURN];
        }
        
        if (props.ContainsKey(PROP_TURN_NUMBER))
        {
            turnNumber = (int)props[PROP_TURN_NUMBER];
        }
        
        if (props.ContainsKey(PROP_GAME_STATE))
        {
            currentGameState = (GameState)(int)props[PROP_GAME_STATE];
        }
        
        UpdateTurnUI();
    }
    
    // ===================================
    // UI 업데이트
    // ===================================
    
    private void UpdateTurnUI()
    {
        string turnInfo = IsMyTurn() ? "내 턴" : $"상대방 턴 (Actor#{currentTurnPlayerActorNumber})";
        Debug.Log($"[TurnManager] ========== {turnInfo} (턴 {turnNumber}) ==========");
    }
    
    // ===================================
    // 유틸리티
    // ===================================
    
    /// <summary>
    /// 게임 상태 변경 (마스터만)
    /// </summary>
    public void SetGameState(GameState newState)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogError("[TurnManager] 마스터만 게임 상태를 변경할 수 있습니다!");
            return;
        }
        
        Hashtable props = new Hashtable
        {
            { PROP_GAME_STATE, (int)newState }
        };
        
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }
    
    /// <summary>
    /// 남은 턴 시간 가져오기
    /// </summary>
    public float GetTurnTimeRemaining()
    {
        return currentTurnTimeRemaining;
    }
}

