using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterCombat))]
public class CharacterController2D : MonoBehaviour
{
    [Header("이동/점프 설정")]
    public float moveSpeed = 5f;
    public float jumpForce = 5f;

    [Header("바닥 판정")]
    public Transform groundCheck;            // 발밑 빈 오브젝트(권장)
    public float groundCheckRadius = 0.15f;  // 0.1~0.2
    public LayerMask groundLayer;            // 바닥 레이어
    public Collider2D bodyCollider;          // 캐릭터 본체 콜라이더(Trigger 꺼짐)

    private Rigidbody2D rb;
    private CharacterAnimation anim;
    private CharacterCombat combat;

    // 점프 보조(코요테/버퍼)
    private float coyoteTime = 0.1f;
    private float coyoteTimer = 0f;
    private float jumpBufferTime = 0.1f;
    private float jumpBufferTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<CharacterAnimation>();
        combat = GetComponent<CharacterCombat>();

        if (bodyCollider == null)
            bodyCollider = GetComponent<Collider2D>();
    }

    private void Update()
    {
        // ── 1) 바닥 판정 갱신
        bool grounded = IsGroundedRobust();

        // 코요테/버퍼 타이머 업데이트 (음수 방지)
        coyoteTimer = grounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - Time.deltaTime);
        if (Input.GetKeyDown(KeyCode.Space)) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);

        // ── 2) 캐스팅 중 이동/점프 불가
        if (combat.IsCasting())
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
            rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
            anim.SetWalk(false);
            return;
        }

        // ── 3) 좌우 이동
        float moveInput = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveInput = -1f;
        else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveInput = 1f;

#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
#else
        rb.velocity = new Vector2(moveInput * moveSpeed, rb.velocity.y);
#endif

        anim.SetWalk(moveInput != 0);
        if (moveInput != 0)
            transform.localScale = new Vector3(Mathf.Sign(moveInput) * -1f, 1f, 1f);

        // ── 4) 점프: 버퍼 && 코요테 둘 다 유효할 때 한 번
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            Jump();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        // 점프/낙하 애니 없으면 주석 유지해도 OK
        // anim.SetJump(!grounded && CurrentVy() > 0.1f);
        // anim.SetFall(!grounded && CurrentVy() < -0.1f);
    }

    private void Jump()
    {
        // 수직 속도 초기화 후 임펄스
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
#else
        rb.velocity = new Vector2(rb.velocity.x, 0f);
#endif
        rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
        // anim.SetJump(true);
    }

    // ───────────────── 바닥 판정(신뢰도 높게) ─────────────────
    private bool IsGroundedRobust()
    {
        // A) groundCheck 원형 오버랩 (가장 직관적)
        if (groundCheck != null)
        {
            if (Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer))
                return true;
        }

        // B) bodyCollider 기준 Raycast 보조 (groundCheck 미지정 대비)
        if (bodyCollider != null)
        {
            Bounds b = bodyCollider.bounds;
            float rayLen = 0.05f + 0.02f; // 여유
            Vector2 origin = new Vector2(b.center.x, b.min.y + 0.01f);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayLen, groundLayer);
            if (hit.collider != null) return true;
        }

        return false;
    }

    // 현재 수직 속도 헬퍼
    private float CurrentVy()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity.y;
#else
        return rb.velocity.y;
#endif
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
