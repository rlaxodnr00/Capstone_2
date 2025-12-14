using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterCombat))]
public class CharacterController2D : MonoBehaviour
{
    [Header("이동/점프 설정")]
    public float moveSpeed = 3f;
    public float jumpForce = 35f;

    [Header("바닥 판정")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.18f;     // 살짝 키움
    public LayerMask groundLayer;
    public Collider2D bodyCollider;

    [Header("모바일 입력(옵션)")]
    public CF_Joystick joystick;

    [Header("점프 보조")]
    public float coyoteTime = 0.12f;            // 살짝 여유
    public float jumpBufferTime = 0.15f;        // 살짝 여유

    [Header("행동력(AP) 소모")]
    public int jumpAPCost = 15;
    public int moveAPCostPerSecond = 5;

    [Header("사운드")]
    public AudioClip[] footstepSounds; // 걷기/뛰기 시 재생할 발소리 (다양하게)
    [Tooltip("발소리가 재생되는 간격 (초)")]
    public float footstepInterval = 0.5f;

    [Header("네트워크 충돌 설정")]
    [Tooltip("위치 동기화가 잘 되면 충돌을 허용합니다. false면 Kinematic으로 밀림 방지")]
    public bool allowCollisionWhenSynced = false;
    [Tooltip("충돌 허용 시 상대방 캐릭터의 질량 (높을수록 밀기 어려움)")]
    public float remoteCharacterMass = 100f;
    [Tooltip("충돌 허용 시 상대방 캐릭터의 선형 저항 (높을수록 느리게 움직임)")]
    public float remoteCharacterDrag = 10f;

    [Header("디버그")]
    public bool debugLogs = true;
    public bool enableKeyboardInput = true; // 키보드 입력 온오프 설정
    public bool ignoreCastingForJumpTest = false;

    private Rigidbody2D rb;
    private CharacterAnimation anim;
    private CharacterCombat combat;
    private AudioSource audioSource;
    private CharacterAP characterAP;
    private PhotonView pv;

    private float coyoteTimer = 0f;
    private float jumpBufferTimer = 0f;
    private float footstepTimer = 0f;
    private bool jumpButtonQueued = false;
    private float accumulatedMoveAPCost = 0f; // 이동 AP 소모 누적용
    
    // 상대방 캐릭터의 원래 Collider 설정 저장용
    private bool originalColliderIsTrigger = false;
    private bool hasInitializedRemoteCharacter = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<CharacterAnimation>();
        combat = GetComponent<CharacterCombat>();
        pv = GetComponent<PhotonView>();

        // [수정] AudioSource를 안전하게 가져오거나 추가합니다.
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        characterAP = GetComponent<CharacterAP>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
    }

    private void Start()
    {
        // [수정] 조이스틱 자동 바인딩을 Update의 IsMine 체크 이후로 이동하여 다른 플레이어의 캐릭터에 할당되는 것을 방지합니다.
        
        // TurnManager 이벤트 구독 (턴 종료 시 애니메이션 리셋)
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded += HandleTurnEnded;
        }
    }
    
    private void OnDestroy()
    {
        // TurnManager 이벤트 구독 해제
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded -= HandleTurnEnded;
        }
    }
    
    /// <summary>
    /// 턴이 끝날 때 호출되어 이동 애니메이션을 Idle로 되돌립니다.
    /// </summary>
    private void HandleTurnEnded(GameObject endedCharacter)
    {
        // 내 캐릭터이고, 이 캐릭터의 턴이 끝났을 때만 처리
        if (pv != null && pv.IsMine && endedCharacter == gameObject)
        {
            // 즉시 Walk 애니메이션을 false로 설정 (로컬과 네트워크 모두)
            if (anim != null)
            {
                anim.SetWalk(false);
            }
            pv.RPC(nameof(SetWalkAnimationRPC), RpcTarget.All, false);
            
            // Idle 애니메이션 트리거 (점프 중이거나 공중에 있어도 Idle로 전환)
            if (anim != null)
            {
                anim.SetIdle();
                // [추가] Attack 트리거도 리셋하여 공격 애니메이션 루프 방지
                if (anim.animator != null)
                {
                    anim.animator.ResetTrigger("Attack");
                }
            }
            
            // 수평 속도도 즉시 0으로 설정 (타임오버 시에도 확실하게 멈춤)
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            }
            
            if (debugLogs)
            {
                Debug.Log($"[CharacterController2D] 턴 종료 - 애니메이션 Idle로 전환, 속도 0으로 설정");
            }
        }
    }

    //상대방 캐릭터 밀리지 않게(유저 간 위치 불일치 방지용)
    private void FixedUpdate()
    {
        if (!pv.IsMine)
        {
            // 상대방 캐릭터 초기 설정 (한 번만 실행)
            if (!hasInitializedRemoteCharacter)
            {
                InitializeRemoteCharacter();
                hasInitializedRemoteCharacter = true;
            }
            
            // 위치 동기화가 잘 되고 충돌을 허용하는 경우
            if (allowCollisionWhenSynced)
            {
                // Dynamic으로 유지하되 무겁고 느리게 설정
                if (rb.bodyType != RigidbodyType2D.Dynamic)
                {
                    rb.bodyType = RigidbodyType2D.Dynamic;
                }
                rb.mass = remoteCharacterMass;
                rb.linearDamping = remoteCharacterDrag;
                // Collider를 원래대로 복원 (물리 충돌 허용)
                if (bodyCollider != null && bodyCollider.isTrigger != originalColliderIsTrigger)
                {
                    bodyCollider.isTrigger = originalColliderIsTrigger;
                }
            }
            else
            {
                // 위치 동기화 문제가 있거나 충돌을 막아야 하는 경우
                // Kinematic으로 설정하여 물리 충돌에 반응하지 않게 함
                if (rb.bodyType != RigidbodyType2D.Kinematic)
                {
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    rb.gravityScale = 0f; // Kinematic이면 중력 불필요
                }
                
                // Collider를 Trigger로 변경하여 물리 충돌 완전 차단
                // (Physics2D.OverlapCircleAll은 여전히 작동하므로 피격 판정은 가능)
                if (bodyCollider != null && !bodyCollider.isTrigger)
                {
                    bodyCollider.isTrigger = true;
                }
                
                // 속도를 0으로 설정하여 움직임 방지
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }
        else
        {
            // 내 캐릭터는 정상적인 Dynamic 물리 설정 유지
            if (rb.bodyType != RigidbodyType2D.Dynamic)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
            }
            // Collider를 원래대로 복원
            if (bodyCollider != null && bodyCollider.isTrigger != originalColliderIsTrigger)
            {
                bodyCollider.isTrigger = originalColliderIsTrigger;
            }
            // gravityScale은 Update에서 상황에 따라 설정되므로 여기서는 건드리지 않음
        }
    }
    
    /// <summary>
    /// 상대방 캐릭터의 초기 설정을 저장합니다.
    /// </summary>
    private void InitializeRemoteCharacter()
    {
        if (bodyCollider != null)
        {
            originalColliderIsTrigger = bodyCollider.isTrigger;
        }
        
        if (debugLogs)
        {
            Debug.Log($"[CharacterController2D] 상대방 캐릭터 초기화: Collider Trigger={originalColliderIsTrigger}");
        }
    }

    /// <summary>
    /// 이 컴포넌트가 비활성화될 때 호출됩니다. (경직 효과 등)
    /// </summary>
    private void OnDisable()
    {
        // 경직 상태가 되면 즉시 수평 속도를 0으로 만들어 움직임을 멈춥니다.
        // 중력은 계속 적용되도록 y축 속도는 유지합니다.
        if (rb != null) rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
    }

    void Update()
    {
        // [핵심 수정] 이 컨트롤러가 현재 조작 가능한 상태인지 확인합니다.
        // 1. 내 소유의 캐릭터가 아니거나 (Not IsMine)
        // 2. 현재 이 캐릭터의 턴이 아니면 (Not IsThisCharactersTurn)
        // 모든 입력을 무시하고 즉시 함수를 종료합니다.
        if (!pv.IsMine || !IsThisCharactersTurn())
        {
            // 만약 내 캐릭터인데 턴이 아니라면, 물리적 움직임과 애니메이션을 멈춥니다.
            if (pv.IsMine) 
            {
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
                // 턴이 끝났을 때 Walk 애니메이션을 명시적으로 false로 설정
                pv.RPC(nameof(SetWalkAnimationRPC), RpcTarget.All, false);
                if (anim != null)
                {
                    anim.SetWalk(false);
                }
            }
            else
            {
                // 상대방 캐릭터는 위치 동기화 문제 방지를 위해 속도를 0으로 유지
                // (PhotonRigidbody2DView가 위치를 보정하므로 물리 충돌 방지)
                if (!allowCollisionWhenSynced)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                }
            }
            return;
        }

        // [추가] 내 캐릭터의 턴일 때, 조이스틱이 아직 할당되지 않았다면 찾아서 할당합니다.
        if (joystick == null)
        {
            joystick = FindFirstObjectByType<CF_Joystick>();
        }

        // 1) 바닥 판정/타이머
        bool grounded = IsGroundedRobust();

        if (grounded)
        {
            rb.gravityScale = 2f;
            rb.linearDamping = 3f; 
        }
        else
        {
            // 공중: 저항을 0으로 설정 -> 중력 가속도를 100% 받아서 뚝 떨어짐
            rb.linearDamping = 0f;

            //  만약 아래로 떨어지는 중(음수 속도)이라면 더 무겁게 만들기
            if (rb.linearVelocity.y < 0)
            {
                rb.gravityScale = 2.3f;
                rb.linearDamping = 0f;
            }
        }

        coyoteTimer = grounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - Time.deltaTime);
        jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);

        if (enableKeyboardInput && Input.GetKeyDown(KeyCode.Space))
        {
            JumpButtonDown();
        }

        // 2) 입력(키보드 OR 조이스틱) - 턴 체크
        float moveInput = 0f;
        // 키보드 입력을 먼저 처리합니다.
        if (enableKeyboardInput)
        {
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveInput = -1f;
            else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveInput = 1f;
        }

        // 키보드 입력이 없을 경우에만 조이스틱 입력을 받습니다.
        if (moveInput == 0f && joystick != null)
        {
            moveInput = joystick.Horizontal();
        }

        // 3) 캐스팅 중 이동/점프 차단 (테스트시 우회 가능)
        if (combat.IsCasting() && !ignoreCastingForJumpTest)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            pv.RPC(nameof(SetWalkAnimationRPC), RpcTarget.All, false); // [수정] RPC로 애니메이션 동기화
            if (debugLogs && jumpButtonQueued) Debug.Log("[Controller] Casting중: 점프 입력 큐만 기록됨");
            return;
        }

        // 4) 이동
        if (moveInput != 0)
        {
            if (characterAP != null && characterAP.CurrentAP <= 0)
            {
                moveInput = 0f; // AP가 0 이하면 이동 입력 무시
            }
            else if (characterAP != null && moveAPCostPerSecond > 0)
            {
                // AP 소모량을 누적했다가 1 이상이 되면 소모
                // 바람의 방향에 따라 누적되는 소모량이 달라짐 (GetAdjustedCost)
                // GlobalWindService는 정적(static) 클래스
                accumulatedMoveAPCost += GlobalWindService.GetAdjustedCost(new Vector2(moveInput, 0f), moveAPCostPerSecond) * Time.deltaTime;
                
                if (accumulatedMoveAPCost >= 1f)
                {
                    int costToConsume = Mathf.FloorToInt(accumulatedMoveAPCost);
                    if (characterAP.ConsumeAP(costToConsume))
                    {
                        accumulatedMoveAPCost -= costToConsume;
                    }
                }
            }
        }

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
        pv.RPC(nameof(SetWalkAnimationRPC), RpcTarget.All, moveInput != 0); // [수정] RPC로 애니메이션 동기화
        
        // [수정] 캐릭터 방향 전환 로직을 RPC로 동기화합니다.
        if (moveInput != 0)
        {
            float newScaleX = Mathf.Sign(moveInput) * -1f;
            pv.RPC(nameof(FlipCharacterRPC), RpcTarget.All, newScaleX);
        }

        // [수정] 발소리 재생 로직
        if (moveInput != 0 && grounded)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                PlayFootstepSound();
                footstepTimer = footstepInterval;
            }
        }

        // 5) 점프 처리 (버퍼 + 코요테)
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            DoJump();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }
        /*
                if (debugLogs)
                {
                    // 프레임 상태 보기
                    if (Time.frameCount % 10 == 0) // 너무 시끄럽지 않게
                        Debug.Log($"[Controller] grounded={grounded}, coyote={coyoteTimer:F2}, buffer={jumpBufferTimer:F2}, vy={rb.linearVelocity.y:F2}");
                }*/
    }

    public void JumpButtonDown()
    {
        // 버튼 눌리는 즉시 버퍼 기록
        jumpBufferTimer = jumpBufferTime;
        jumpButtonQueued = true;

        // 즉시 점프 시도(조건 맞으면 바로 뜀)
        bool grounded = IsGroundedRobust();
        if (grounded || coyoteTimer > 0f)
        {   
            DoJump();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        if (debugLogs)
            Debug.Log($"[Controller] JumpButtonDown -> grounded={IsGroundedRobust()}, coyote={coyoteTimer:F2}, buffer={jumpBufferTimer:F2}");
    }

    private void DoJump()
    {
        // AP가 0 이하면 점프 시도조차 하지 않음
        if (characterAP != null && characterAP.CurrentAP <= 0)
        {
            if (debugLogs) Debug.Log("[Controller] JUMP FAILED - AP가 0입니다.");
            return;
        }
        // AP 소모 체크
        if (characterAP != null)
        {
            if (!characterAP.ConsumeAP(jumpAPCost))
            {
                if (debugLogs) Debug.Log("[Controller] JUMP FAILED - AP 부족");
                return; // AP가 부족하면 점프하지 않음
            }
        }
        // 수직속도 초기화 후 임펄스
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
        jumpButtonQueued = false;

        if (debugLogs) Debug.Log("[Controller] JUMP!");
    }

    private bool IsGroundedRobust()
    {
        // A) groundCheck 원형 오버랩
        if (groundCheck != null)
        {
            if (Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer))
                return true;
        }

        // B) bodyCollider 기준 BoxCast 보조
        if (bodyCollider != null)
        {
            Bounds b = bodyCollider.bounds;
            float extra = 0.06f;
            RaycastHit2D hit = Physics2D.BoxCast(
                new Vector2(b.center.x, b.min.y + 0.02f),
                new Vector2(b.size.x * 0.9f, 0.05f),
                0f,
                Vector2.down,
                extra,
                groundLayer
            );
            if (hit.collider != null) return true;
        }

        return false;
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }

    /// <summary>
    /// 이 캐릭터의 턴인지 확인합니다.
    /// </summary>
    private bool IsThisCharactersTurn()
    {
        if (pv == null)
        {
            // PhotonView가 없는 경우 (네트워크 객체가 아닌 경우) 항상 제어 가능
            return true;
        }

        // 내 소유의 캐릭터가 아니면 제어 불가
        if (!pv.IsMine)
        {
            return false;
        }

        // TurnManager가 없으면 제어 허용 (테스트 환경 등)
        if (TurnManager.Instance == null)
        {
            return true;
        }

        // TurnManager를 통해 현재 턴이 이 캐릭터의 턴인지 확인
        return TurnManager.Instance.IsCurrentTurn(pv);
    }

    [PunRPC]
    private void SetWalkAnimationRPC(bool isWalking)
    {
        anim.SetWalk(isWalking);
    }

    [PunRPC]
    private void FlipCharacterRPC(float newScaleX)
    {
        transform.localScale = new Vector3(newScaleX, transform.localScale.y, transform.localScale.z);
    }

    // [추가] 모든 클라이언트에서 캐스팅 애니메이션을 재생하는 RPC 함수
    [PunRPC]
    public void PlayCastingAnimationRPC()
    {
        // [수정] CharacterAnimation 클래스에 ResetTrigger가 없으므로,
        // 내부의 Animator 컴포넌트에 직접 접근하여 호출합니다.
        // CharacterAnimation 클래스에 public Animator animator; 필드가 있다고 가정합니다.
        anim.animator.ResetTrigger("Attack");
        anim.animator.SetTrigger("Casting");
    }

    /// <summary>
    /// 발소리를 재생하는 메서드입니다.
    /// </summary>
    private void PlayFootstepSound()
    {
        if (audioSource == null || footstepSounds == null || footstepSounds.Length == 0) return;

        // 발소리 배열에서 무작위로 하나를 선택하여 재생합니다.
        AudioClip clip = footstepSounds[Random.Range(0, footstepSounds.Length)];
        audioSource.PlayOneShot(clip);
    }
}
