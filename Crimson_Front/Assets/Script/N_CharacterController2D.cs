using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterCombat))]
public class N_CharacterController2D : MonoBehaviour
{
    [Header("�̵�/���� ����")]
    public float moveSpeed = 5f;
    public float jumpForce = 5f;

    [Header("�ٴ� ����")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.18f;     // ��¦ Ű��
    public LayerMask groundLayer;
    public Collider2D bodyCollider;

    [Header("����� �Է�(�ɼ�)")]
    public CF_Joystick joystick;

    [Header("���� ����")]
    public float coyoteTime = 0.12f;            // ��¦ ����
    public float jumpBufferTime = 0.15f;        // ��¦ ����

    [Header("�ൿ��(AP) �Ҹ�")]
    public int jumpAPCost = 10;
    public int moveAPCostPerSecond = 5;

    [Header("�����")]
    public bool debugLogs = true;
    public bool ignoreCastingForJumpTest = false;

    private Rigidbody2D rb;
    private CharacterAnimation anim;
    private CharacterCombat combat;
    private CharacterAP characterAP;
    private PhotonView pv;

    private float coyoteTimer = 0f;
    private float jumpBufferTimer = 0f;
    private bool jumpButtonQueued = false;
    private float accumulatedMoveAPCost = 0f; // �̵� AP �Ҹ� ������
    private bool hasWarnedMissingTurnManager;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<CharacterAnimation>();
        combat = GetComponent<CharacterCombat>();
        characterAP = GetComponent<CharacterAP>();
        pv = GetComponent<PhotonView>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
    }

    void Update()
    {
        // �ڽ��� ĳ���Ͱ� �ƴϸ� ����
        if (pv != null && !pv.IsMine) return;

        // [���� 2 �ذ�] �ڽ��� ���� ���� �̵� ����
        bool isMyTurn = IsThisCharactersTurn();

        // 1) �ٴ� ����/Ÿ�̸�
        bool grounded = IsGroundedRobust();
        coyoteTimer = grounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - Time.deltaTime);
        jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);

        // 2) �Է�(Ű���� OR ���̽�ƽ) - �� üũ
        float moveInput = 0f;
        if (!isMyTurn)
        {
            // �ڽ��� ���� �ƴϸ� �̵� �Է� ����
            moveInput = 0f;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            anim.SetWalk(false);
            accumulatedMoveAPCost = 0f;
            return;
        }

        if (joystick != null) moveInput = joystick.Horizontal();
        else
        {
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveInput = -1f;
            else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveInput = 1f;
        }

        // 3) ĳ���� �� �̵�/���� ���� (�׽�Ʈ�� ��ȸ ����)
        if (combat != null && combat.IsCasting() && !ignoreCastingForJumpTest)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            anim.SetWalk(false);
            if (debugLogs && jumpButtonQueued) Debug.Log("[Controller] Casting��: ���� �Է� ť�� ��ϵ�");
            return;
        }

        // 4) �̵�
        if (moveInput != 0)
        {
            if (characterAP != null && characterAP.CurrentAP <= 0)
            {
                moveInput = 0f; // AP�� 0 ���ϸ� �̵� �Է� ����
            }
            else if (characterAP != null && moveAPCostPerSecond > 0)
            {
                // AP �Ҹ��� �����ߴٰ� 1 �̻��� �Ǹ� �Ҹ�
                accumulatedMoveAPCost += moveAPCostPerSecond * Time.deltaTime;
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
        anim.SetWalk(moveInput != 0);
        if (moveInput != 0) transform.localScale = new Vector3(Mathf.Sign(moveInput) * -1f, 1f, 1f);

        // 5) ���� ó�� (���� + �ڿ���)
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            DoJump();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }
        /*
                if (debugLogs)
                {
                    // ������ ���� ����
                    if (Time.frameCount % 10 == 0) // �ʹ� �ò����� �ʰ�
                        Debug.Log($"[Controller] grounded={grounded}, coyote={coyoteTimer:F2}, buffer={jumpBufferTimer:F2}, vy={rb.linearVelocity.y:F2}");
                }*/
    }

    public void JumpButtonDown()
    {
        if (pv != null && !pv.IsMine) return;

        if (!IsThisCharactersTurn())
        {
            if (debugLogs) Debug.Log("[Controller] JumpButtonDown -> �� üũ ���ؼ� ���� ����");
            return;
        }

        // ��ư ������ ��� ���� ���
        jumpBufferTimer = jumpBufferTime;
        jumpButtonQueued = true;

        // ��� ���� �õ�(���� ������ �ٷ� ��)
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
        if (!IsThisCharactersTurn())
        {
            if (debugLogs) Debug.Log("[Controller] JUMP FAILED - ���� ������ �ƴմϴ�.");
            return;
        }

        // AP�� 0 ���ϸ� ���� �õ����� ���� ����
        if (characterAP != null && characterAP.CurrentAP <= 0)
        {
            if (debugLogs) Debug.Log("[Controller] JUMP FAILED - AP�� 0�Դϴ�.");
            return;
        }
        // AP �Ҹ� üũ
        if (characterAP != null)
        {
            if (!characterAP.ConsumeAP(jumpAPCost))
            {
                if (debugLogs) Debug.Log("[Controller] JUMP FAILED - AP ����");
                return; // AP�� �����ϸ� �������� ����
            }
        }
        // �����ӵ� �ʱ�ȭ �� ���޽�
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
        jumpButtonQueued = false;

        if (debugLogs) Debug.Log("[Controller] JUMP!");
    }

    private bool IsGroundedRobust()
    {
        // A) groundCheck ���� ������
        if (groundCheck != null)
        {
            if (Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer))
                return true;
        }

        // B) bodyCollider ���� BoxCast ����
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

    private bool IsThisCharactersTurn()
    {
        if (pv == null)
        {
            return true;
        }

        if (!pv.IsMine)
        {
            return false;
        }

        if (TurnManager.Instance == null)
        {
            if (!hasWarnedMissingTurnManager && debugLogs)
            {
                Debug.LogWarning("[Controller] TurnManager ��ũ������ ���� �Ұ��� -> 턴 제어를 건너뜁니다.");
                hasWarnedMissingTurnManager = true;
            }

            return true;
        }

        hasWarnedMissingTurnManager = false;
        return TurnManager.Instance.IsCurrentTurn(pv);
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
