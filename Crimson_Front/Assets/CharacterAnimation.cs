using UnityEngine;

public class CharacterAnimation : MonoBehaviour
{
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void SetWalk(bool value)
    {
        animator.SetBool("Walk", value);
    }

    public void SetAttack()
    {
        animator.SetTrigger("Attack");
    }

    public void SetIdle()
    {
        animator.SetTrigger("Idle");
    }

    public void SetHurt()
    {
        animator.SetTrigger("Hurt");
    }

    public void SetDie()
    {
        animator.SetTrigger("Die");
    }

    // 🔽 추가: 캐스팅 상태 플래그 제어
    public void SetCastingFlag(bool value)
    {
        animator.SetBool("Casting", value);
    }
}
