using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterCombat))]
public class CharacterController2D : MonoBehaviour
{
    [Header("이동 속도")]
    public float moveSpeed = 5f;

    private Rigidbody2D rb;
    private CharacterAnimation anim;
    private CharacterCombat combat;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<CharacterAnimation>();
        combat = GetComponent<CharacterCombat>();
    }

    private void Update()
    {
        // 캐스팅 중엔 이동 불가
        if (combat.IsCasting())
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);  // ← velocity 로 교정
            anim.SetWalk(false);
            return;
        }

        float moveInput = 0f;

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            moveInput = -1f;
        else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            moveInput = 1f;

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);

        if (moveInput != 0)
        {
            // 프로젝트 좌우 플립 규칙에 맞게 부호 확인
            transform.localScale = new Vector3(Mathf.Sign(moveInput) * -1f, 1f, 1f);
            anim.SetWalk(true);
        }
        else
        {
            anim.SetWalk(false);
        }
    }
}
