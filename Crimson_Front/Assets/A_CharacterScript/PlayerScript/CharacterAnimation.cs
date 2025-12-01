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
        // 즉시 파괴하는 대신 코루틴을 시작하여 애니메이션 재생 후 비활성화합니다.
        StartCoroutine(DieAndDeactivate());
    }

    private System.Collections.IEnumerator DieAndDeactivate()
    {
        animator.SetTrigger("Die");
        yield return new WaitForSeconds(1f); // Die 애니메이션 길이에 맞춰 조정 
        gameObject.SetActive(false);
    }

    //  추가: 캐스팅 상태 플래그 제어
    public void SetCastingFlag(bool value)
    {
        animator.SetBool("Casting", value);
    }
}
