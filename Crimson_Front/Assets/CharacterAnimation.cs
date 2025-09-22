using UnityEngine;

[RequireComponent(typeof(Animator))]
public class CharacterAnimation : MonoBehaviour
{
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();
    }

    // Idle 상태는 별도 트리거 필요 없음 (bool 해제 시 자동 Idle)
    public void SetIdle()
    {
        animator.SetBool("Walk", false);
    }

    // Walk 상태
    public void SetWalk(bool isWalking)
    {
        animator.SetBool("Walk", isWalking);
    }

    // Casting 상태
    public void SetCasting()
    {
        animator.SetTrigger("Casting");
    }

    // Attack 상태
    public void SetAttack()
    {
        animator.SetTrigger("Attack");
    }

    // Hurt 상태
    public void SetHurt()
    {
        animator.SetTrigger("Hurt");
    }

    // Die 상태
    public void SetDie()
    {
        animator.SetTrigger("Die");
    }

    // Victory 상태
    public void SetVictory()
    {
        animator.SetTrigger("Victory");
    }
}
