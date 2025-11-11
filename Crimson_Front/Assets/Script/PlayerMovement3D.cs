using UnityEngine;
using Photon.Pun;

/// <summary>
/// 3D 환경에서 플레이어 캐릭터를 방향키로 이동시키는 스크립트
/// Photon 네트워크 환경에서 각 플레이어가 자신의 캐릭터만 조종할 수 있도록 합니다.
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class PlayerMovement3D : MonoBehaviourPun
{
    [Header("이동 설정")]
    [Tooltip("이동 속도")]
    public float moveSpeed = 5f;
    
    [Tooltip("회전 속도")]
    public float rotationSpeed = 720f; // 도/초
    
    [Header("디버그")]
    public bool showDebugLogs = true;
    
    private Rigidbody rb;
    private PhotonView pv;
    private bool isInitialized = false;
    
    void Start()
    {
        InitializeComponents();
    }
    
    /// <summary>
    /// 필요한 컴포넌트를 초기화합니다.
    /// </summary>
    private void InitializeComponents()
    {
        // PhotonView 가져오기
        pv = GetComponent<PhotonView>();
        
        if (pv == null)
        {
            Debug.LogError($"[PlayerMovement3D] PhotonView가 없습니다! {gameObject.name}에 PhotonView를 추가해주세요.");
            enabled = false;
            return;
        }
        
        // Rigidbody 가져오기 또는 추가
        rb = GetComponent<Rigidbody>();
        
        if (rb == null)
        {
            Debug.LogWarning($"[PlayerMovement3D] Rigidbody가 없어 자동으로 추가합니다.");
            rb = gameObject.AddComponent<Rigidbody>();
        }
        
        // Rigidbody 설정
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; // Y축 회전만 허용
        rb.angularDamping = 4f; // 충돌 후 잔여 회전 빠르게 감쇠
        
        isInitialized = true;
        
        if (showDebugLogs)
        {
            Debug.Log($"[PlayerMovement3D] 초기화 완료 - IsMine: {pv.IsMine}, Owner: Actor#{pv.OwnerActorNr}");
        }
    }
    
    void Update()
    {
        if (!isInitialized)
        {
            return;
        }
        
        // ⭐ 중요: 내 캐릭터만 조종 가능
        if (!pv.IsMine)
        {
            return;
        }
        
        // ⭐ 턴제: 내 턴일 때만 조종 가능
        if (NetworkTestTurnManager.Instance != null && !NetworkTestTurnManager.Instance.IsMyTurn())
        {
            return;
        }
        
        HandleMovementInput();
    }

    void FixedUpdate()
    {
        if (!isInitialized || rb == null) return;
        // 입력이 거의 없고 미세하게 회전 중이면 정지시켜 느린 빙글빙글 방지
        if (Mathf.Abs(Input.GetAxis("Horizontal")) < 0.05f && Mathf.Abs(Input.GetAxis("Vertical")) < 0.05f)
        {
            if (rb.angularVelocity.sqrMagnitude < 0.01f)
            {
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
    
    /// <summary>
    /// 방향키 입력을 처리하고 캐릭터를 이동시킵니다.
    /// </summary>
    private void HandleMovementInput()
    {
        // 방향키 입력 받기
        float horizontal = Input.GetAxis("Horizontal"); // A/D 또는 ←/→
        float vertical = Input.GetAxis("Vertical");     // W/S 또는 ↑/↓
        
        // 이동 벡터 계산 (XZ 평면에서 이동)
        Vector3 movement = new Vector3(horizontal, 0f, vertical).normalized;
        
        if (movement.magnitude > 0.1f)
        {
            // 이동 적용
            Vector3 newPosition = transform.position + movement * moveSpeed * Time.deltaTime;
            rb.MovePosition(newPosition);
            
            // 이동 방향으로 회전
            Quaternion targetRotation = Quaternion.LookRotation(movement);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
            
            if (showDebugLogs && Time.frameCount % 60 == 0) // 1초마다 로그
            {
                Debug.Log($"[PlayerMovement3D] 이동 중: {transform.position}, 방향: {movement}");
            }
        }
    }
    
    /// <summary>
    /// Gizmo를 그려서 이동 가능 여부를 시각적으로 표시합니다.
    /// </summary>
    private void OnDrawGizmos()
    {
        if (pv != null && pv.IsMine)
        {
            // 내 캐릭터는 초록색으로 표시
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        }
        else
        {
            // 다른 플레이어 캐릭터는 빨간색으로 표시
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        }
    }
}

