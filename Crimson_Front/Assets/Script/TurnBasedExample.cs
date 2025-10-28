using UnityEngine;
using Photon.Pun;

/// <summary>
/// 턴제 시스템 사용 예제
/// 실제 게임에서 참고하여 구현하세요
/// </summary>
public class TurnBasedExample : MonoBehaviour
{
    [Header("참조")]
    public TurnBasedCharacterController myCharacter;
    public TurnBasedGameManager turnManager;
    
    void Start()
    {
        // 턴 변경 이벤트 구독
        if (turnManager != null)
        {
            turnManager.OnTurnChanged += OnTurnChanged;
            turnManager.OnGameStateChanged += OnGameStateChanged;
        }
    }
    
    void Update()
    {
        // 예제: 마우스 클릭으로 캐릭터 이동
        ExampleMouseClick();
        
        // 예제: 스페이스바로 턴 종료
        ExampleEndTurn();
    }
    
    // ===================================
    // 예제 1: 마우스 클릭으로 이동
    // ===================================
    
    void ExampleMouseClick()
    {
        // 내 턴이 아니면 무시
        if (!turnManager.IsMyTurn())
        {
            return;
        }
        
        // 캐릭터가 이동 중이면 무시
        if (myCharacter.isMoving)
        {
            return;
        }
        
        // 마우스 왼쪽 클릭
        if (Input.GetMouseButtonDown(0))
        {
            // 마우스 위치를 월드 좌표로 변환 (2D)
            Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            
            Debug.Log($"[Example] 클릭 위치로 이동: {mouseWorldPos}");
            
            // 캐릭터 이동 (RPC로 모든 클라이언트에 전송)
            myCharacter.MoveTo(mouseWorldPos);
        }
    }
    
    // ===================================
    // 예제 2: 턴 종료
    // ===================================
    
    void ExampleEndTurn()
    {
        // 스페이스바로 턴 종료
        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (turnManager.IsMyTurn())
            {
                Debug.Log("[Example] 턴 종료!");
                turnManager.EndTurn();
            }
            else
            {
                Debug.Log("[Example] 내 턴이 아닙니다!");
            }
        }
    }
    
    // ===================================
    // 예제 3: 공격
    // ===================================
    
    void ExampleAttack(TurnBasedCharacterController target)
    {
        // 내 턴이 아니면 무시
        if (!turnManager.IsMyTurn())
        {
            Debug.Log("[Example] 내 턴이 아닙니다!");
            return;
        }
        
        // 공격 실행
        Debug.Log($"[Example] {target.characterID} 공격!");
        myCharacter.AttackTarget(target.characterID);
        
        // 공격 후 자동으로 턴 종료 (선택사항)
        // turnManager.EndTurn();
    }
    
    // ===================================
    // 이벤트 핸들러
    // ===================================
    
    void OnTurnChanged(int newTurnPlayerActorNumber)
    {
        Debug.Log($"[Example] 턴 변경 이벤트: Actor#{newTurnPlayerActorNumber}");
        
        if (newTurnPlayerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
        {
            Debug.Log("[Example] 🎮 내 턴 시작!");
            // TODO: UI 업데이트, 효과음 재생 등
        }
        else
        {
            Debug.Log("[Example] ⏳ 상대방 턴...");
            // TODO: UI 업데이트
        }
    }
    
    void OnGameStateChanged(TurnBasedGameManager.GameState newState)
    {
        Debug.Log($"[Example] 게임 상태 변경: {newState}");
        
        switch (newState)
        {
            case TurnBasedGameManager.GameState.PlayerTurn:
                Debug.Log("[Example] 플레이어 턴 시작");
                break;
                
            case TurnBasedGameManager.GameState.Processing:
                Debug.Log("[Example] 처리 중...");
                break;
                
            case TurnBasedGameManager.GameState.GameOver:
                Debug.Log("[Example] 게임 종료!");
                break;
        }
    }
    
    void OnDestroy()
    {
        // 이벤트 구독 해제
        if (turnManager != null)
        {
            turnManager.OnTurnChanged -= OnTurnChanged;
            turnManager.OnGameStateChanged -= OnGameStateChanged;
        }
    }
}


