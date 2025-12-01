using UnityEngine;

public class CharacterAnimation : MonoBehaviour
{
    // [수정] Animator 컴포넌트에 접근하기 위한 public 필드 추가
    public Animator animator;
    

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
        Destroy(gameObject);
    }

    //  추가: 캐스팅 상태 플래그 제어
    public void SetCastingFlag(bool value)
    {
        animator.SetBool("Casting", value);
    }
}
