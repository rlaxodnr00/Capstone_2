using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterCombat))]
public class CharacterController2D : MonoBehaviour
{
    [Header("이동/점프 설정")]
    public float moveSpeed = 5f;
    public float jumpForce = 5f;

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
    public int jumpAPCost = 10;
    public int moveAPCostPerSecond = 5;

    [Header("사운드")]
    public AudioClip[] footstepSounds; // 걷기/뛰기 시 재생할 발소리 (다양하게)
    [Tooltip("발소리가 재생되는 간격 (초)")]
    public float footstepInterval = 0.5f;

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
        // [수정] 조이스틱 자동 바인딩을 Start로 이동하여 다른 오브젝트가 초기화될 시간을 줍니다.
        if (joystick == null)
        {
            joystick = FindFirstObjectByType<CF_Joystick>();
        }
    }

    void Update()
    {
        // [핵심 수정] 이 컨트롤러가 현재 조작 가능한 상태인지 확인합니다.
        // 1. 내 소유의 캐릭터가 아니거나 (Not IsMine)
        // 2. 현재 이 캐릭터의 턴이 아니면 (Not IsThisCharactersTurn)
        // 모든 입력을 무시하고 즉시 함수를 종료합니다.
        if (!pv.IsMine || !IsThisCharactersTurn())
        {
            // 만약 내 캐릭터인데 턴이 아니라면, 물리적 움직임을 멈춥니다.
            if (pv.IsMine) rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            return;
        }


        // 1) 바닥 판정/타이머
        bool grounded = IsGroundedRobust();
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
        if (joystick == null) joystick = FindFirstObjectByType<CF_Joystick>();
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
