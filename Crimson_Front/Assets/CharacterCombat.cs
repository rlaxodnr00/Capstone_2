using UnityEngine;

[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterHealth))]
public class CharacterCombat : MonoBehaviour
{
    private CharacterAnimation anim;
    private CharacterHealth health;

    private bool isCasting = false;

    // isCasting 상태를 외부에서 읽을 수 있도록 프로퍼티 추가
    public bool IsCasting() => isCasting;

    void Start()
    {
        anim = GetComponent<CharacterAnimation>();
        health = GetComponent<CharacterHealth>();
    }

    void Update()
    {
        // 공격 (마우스 클릭)
        if (Input.GetMouseButtonDown(0) && !isCasting)
        {
            StartCoroutine(CastAndAttack());
        }
    }

    // 캐스팅 후 공격
    private System.Collections.IEnumerator CastAndAttack()
    {
        isCasting = true;
        anim.SetCasting();
        yield return new WaitForSeconds(0.2f); // 캐스팅 시간

        anim.SetAttack();
        yield return new WaitForSeconds(0.5f); // 공격 모션 시간

        anim.SetIdle();
        isCasting = false;
    }

    // 피격 처리
    public void TakeDamage(int damage)
    {
        health.ApplyDamage(damage);

        if (health.IsDead())
        {
            anim.SetDie();
            // 사망 시 추가 로직 (비활성화 등)
            enabled = false;
        }
        else
        {
            StartCoroutine(HurtThenIdle());
        }
    }

    private System.Collections.IEnumerator HurtThenIdle()
    {
        anim.SetHurt();
        yield return new WaitForSeconds(0.5f);
        anim.SetIdle();
    }
}
