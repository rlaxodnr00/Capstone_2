using UnityEngine;

[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterHealth))]
public class CharacterCombat : MonoBehaviour
{
    private CharacterAnimation anim;
    private CharacterHealth health;

    // 이동/입력 차단용 캐스팅 상태 (외부에서 on/off)
    private bool isCasting = false;
    public bool IsCasting() => isCasting;

    private void Awake()
    {
        anim = GetComponent<CharacterAnimation>();
        health = GetComponent<CharacterHealth>();
    }

    // ==== 외부(애니/SMB)에서 호출 ====
    public void SetCasting(bool value)
    {
        isCasting = value;
        // 필요하면 애니 파라미터도 함께 세팅
        anim.SetCastingFlag(value);
    }

    // 피격 처리 (그대로 유지)
    public void TakeDamage(int damage)
    {
        health.ApplyDamage(damage);

        if (health.IsDead())
        {
            anim.SetDie();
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
