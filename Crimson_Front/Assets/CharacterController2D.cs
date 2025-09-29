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

    void Update()
    {
        // 전투 중(캐스팅 중)에는 이동 불가
        if (combat.IsCasting())
        {
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            anim.SetWalk(false);
            return;
        }

        float moveInput = 0f;

        // A/D 입력 처리
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            moveInput = -1f;
        else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            moveInput = 1f;

        // Rigidbody2D의 속도를 이용한 이동
        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);

        // 이동 방향에 따라 캐릭터 뒤집기
        if (moveInput != 0)
        {
            transform.localScale = new Vector3(Mathf.Sign(moveInput) * -1, 1, 1);
            anim.SetWalk(true);
        }
        else
        {
            anim.SetWalk(false);
        }
    }
}
