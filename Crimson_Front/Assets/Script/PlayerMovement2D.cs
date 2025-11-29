using UnityEngine;
using Photon.Pun;

/// <summary>
/// 2D 환경에서 플레이어 캐릭터를 방향키로 이동시키는 스크립트
/// Photon 네트워크 환경에서 각 플레이어가 자신의 캐릭터만 조종할 수 있도록 합니다.
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class PlayerMovement2D : MonoBehaviourPun
{
    [Header("Movement Settings")]
    [Tooltip("Movement speed")]
    public float moveSpeed = 5f;
    
    [Tooltip("Rotation speed (degrees per second)")]
    public float rotationSpeed = 720f;
    
    [Header("Debug")]
    public bool showDebugLogs = true;
    
    private Rigidbody2D rb2d;
    private PhotonView pv;
    private TurnManager turnManager;
    private bool hasAttemptedTurnManagerLookup = false;
    private bool hasLoggedMissingTurnManager = false;
    private bool isInitialized = false;
    private bool? lastIsMyTurnState = null;
    
    void Start()
    {
        InitializeComponents();
    }
    
    /// <summary>
    /// Initialize required components.
    /// </summary>
    private void InitializeComponents()
    {
        // PhotonView 가져오기
        pv = GetComponent<PhotonView>();
        
        if (pv == null)
        {
            Debug.LogError($"[PlayerMovement2D] PhotonView not found! Please add PhotonView to {gameObject.name}.");
            enabled = false;
            return;
        }
        
        // Rigidbody2D 가져오기 또는 추가
        rb2d = GetComponent<Rigidbody2D>();
        
        if (rb2d == null)
        {
            Debug.LogWarning($"[PlayerMovement2D] Rigidbody2D not found, adding automatically.");
            rb2d = gameObject.AddComponent<Rigidbody2D>();
        }
        
        // [문제 2 해결] 2D 게임: Rigidbody2D를 Dynamic으로 설정하여 물리 적용
        rb2d.bodyType = RigidbodyType2D.Dynamic;
        // gravityScale은 Update/FixedUpdate에서 턴에 따라 동적으로 설정
        rb2d.gravityScale = 1f; // 초기값 (턴 시작 전)
        rb2d.constraints = RigidbodyConstraints2D.FreezeRotation; // Z축 회전 고정
        rb2d.angularDamping = 4f; // 회전 감쇠
        
        isInitialized = true;
        CacheTurnManagerReference();

        if (showDebugLogs)
        {
            Debug.Log($"[PlayerMovement2D] Initialized - IsMine: {pv.IsMine}, Owner: Actor#{pv.OwnerActorNr}");
        }
    }

    private void CacheTurnManagerReference()
    {
        if (turnManager != null)
        {
            return;
        }

        turnManager = TurnManager.Instance;

        if (turnManager == null && !hasAttemptedTurnManagerLookup)
        {
            turnManager = FindObjectOfType<TurnManager>();
            hasAttemptedTurnManagerLookup = true;
        }

        if (turnManager != null)
        {
            hasLoggedMissingTurnManager = false;
        }
    }

    private TurnManager GetTurnManager()
    {
        if (turnManager == null)
        {
            CacheTurnManagerReference();
        }

        return turnManager;
    }
    
    void Update()
    {
        if (!isInitialized) return;
        
        // [문제 3 해결] 모든 캐릭터에 턴 체크 적용 (IsMine과 무관)
        // Only control own character (입력은 자신의 캐릭터만)
        bool isMyCharacter = pv.IsMine;
        
        // [문제 2 해결] 모든 캐릭터에 동일한 중력 적용
        TurnManager currentTurnManager = GetTurnManager();

        if (currentTurnManager != null && rb2d != null)
        {
            // 모든 캐릭터에 동일한 중력 (1.0)
            rb2d.gravityScale = 1f;
            
            bool isMyTurn = currentTurnManager.IsLocalPlayersTurn();

            if (showDebugLogs && isMyCharacter)
            {
                if (!lastIsMyTurnState.HasValue || lastIsMyTurnState.Value != isMyTurn)
                {
                    Debug.Log($"[PlayerMovement2D] 턴 상태 변경 - 캐릭터 {gameObject.name}, IsMyTurn: {isMyTurn}, 뷰 소유자 Actor#{pv.OwnerActorNr}");
                    lastIsMyTurnState = isMyTurn;
                }
            }
            
            // 입력 처리는 자신의 캐릭터이고 자신의 턴일 때만
            if (isMyCharacter && isMyTurn)
            {
                HandleMovementInput();
            }
            else if (isMyCharacter && !isMyTurn)
            {
                // [문제 2 해결] 자신의 턴이 아니면 완전히 이동 차단 및 애니메이션 정지
                if (rb2d != null)
                {
                    rb2d.linearVelocity = new Vector2(0f, rb2d.linearVelocity.y); // X만 차단, Y는 중력 유지
                }
                
                // 이동 애니메이션도 정지 (CharacterAnimation이 있으면)
                var characterAnim = GetComponent<CharacterAnimation>();
                if (characterAnim != null)
                {
                    characterAnim.SetWalk(false);
                }
            }
        }
        else
        {
            if (showDebugLogs && !hasLoggedMissingTurnManager)
            {
                Debug.LogWarning("[PlayerMovement2D] TurnManager 참조를 찾을 수 없습니다. BattleManager/TurnManager 구성이 완료되었는지 확인하세요.");
                hasLoggedMissingTurnManager = true;
            }
            // TurnManager가 없으면 완전 차단
            if (rb2d != null && isMyCharacter)
            {
                rb2d.linearVelocity = Vector2.zero;
            }
        }
    }
    
    void FixedUpdate()
    {
        if (!isInitialized || rb2d == null) return;
        
        // [문제 3 해결] FixedUpdate에서도 모든 캐릭터에 턴 체크 적용
        bool isMyCharacter = pv.IsMine;
        
        TurnManager currentTurnManager = GetTurnManager();

        if (currentTurnManager != null)
        {
            // [문제 2 해결] 모든 캐릭터에 동일한 중력 적용
            rb2d.gravityScale = 1f;
            
            bool isMyTurn = currentTurnManager.IsLocalPlayersTurn();
            
            // 자신의 캐릭터이지만 턴이 아닌 경우 속도 차단
            if (isMyCharacter && !isMyTurn)
            {
                rb2d.linearVelocity = new Vector2(0f, rb2d.linearVelocity.y); // X만 차단
                rb2d.angularVelocity = 0f;
            }
        }
        else
        {
            lastIsMyTurnState = null;
        }
        
        if (currentTurnManager == null && isMyCharacter)
        {
            // TurnManager가 없으면 완전 차단
            rb2d.linearVelocity = Vector2.zero;
            rb2d.angularVelocity = 0f;
        }
        
        // Stop slow rotation when no input (자신의 캐릭터만)
        if (isMyCharacter && Mathf.Abs(Input.GetAxis("Horizontal")) < 0.05f)
        {
            if (Mathf.Abs(rb2d.angularVelocity) < 0.1f)
            {
                rb2d.angularVelocity = 0f;
            }
        }
    }
    
    /// <summary>
    /// Handle directional input and move the character.
    /// </summary>
    private void HandleMovementInput()
    {
        // [요구사항 3] X축만 이동 (좌우 이동만 가능)
        float horizontal = Input.GetAxis("Horizontal"); // A/D or Left/Right
        
        // Y축 입력은 무시 (위/아래 이동 불가)
        if (Mathf.Abs(horizontal) > 0.1f)
        {
            // X축만 이동
            Vector2 movement = new Vector2(horizontal, 0f); // Y는 항상 0
            
            // Rigidbody2D로 힘을 가하여 이동 (Dynamic이므로)
            Vector2 force = new Vector2(movement.x * moveSpeed, 0f);
            rb2d.linearVelocity = new Vector2(force.x, rb2d.linearVelocity.y); // Y 속도는 유지 (중력/물리 영향)
            
            // [문제 4 해결] 회전 없이 scale만 사용 (X축 반전)
            // [네트워크 동기화] IsMine일 때만 Transform 변경 (PhotonTransformView가 동기화)
            if (pv.IsMine)
            {
                if (horizontal > 0.1f)
                {
                    // 오른쪽 이동: scale.x를 양수로
                    transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
                    transform.rotation = Quaternion.identity; // 회전 없음
                }
                else if (horizontal < -0.1f)
                {
                    // 왼쪽 이동: scale.x를 음수로 (반전)
                    transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
                    transform.rotation = Quaternion.identity; // 회전 없음
                }
            }
            
            if (showDebugLogs && Time.frameCount % 60 == 0) // Log every second
            {
                Debug.Log($"[PlayerMovement2D] Moving: X={transform.position.x}, Velocity: {rb2d.linearVelocity}");
            }
        }
        else
        {
            // 입력 없으면 X축 속도만 멈춤 (Y는 중력 영향 유지)
            rb2d.linearVelocity = new Vector2(0f, rb2d.linearVelocity.y);
        }
    }
    
    /// <summary>
    /// Draw gizmos to visually show movement availability.
    /// </summary>
    private void OnDrawGizmos()
    {
        if (pv != null && pv.IsMine)
        {
            // Own character in green
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        }
        else
        {
            // Other player characters in red
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        }
    }
}


