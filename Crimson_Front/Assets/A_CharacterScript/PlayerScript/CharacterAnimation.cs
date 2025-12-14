using UnityEngine;
using Photon.Pun;

public class CharacterAnimation : MonoBehaviour
{
    // [수정] Animator 컴포넌트에 접근하기 위한 public 필드 추가
    public Animator animator;
    private PhotonView pv;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        pv = GetComponent<PhotonView>();
    }

    public void SetWalk(bool value)
    {
        animator.SetBool("Walk", value);
    }

    public void SetAttack()
    {
        if (animator == null) return;
        
        // [추가] Attack 트리거를 리셋한 후 발동하여 중복 발동 방지
        animator.ResetTrigger("Attack");
        animator.SetTrigger("Attack");
        
        // [추가] 네트워크로 공격 애니메이션 동기화
        if (pv != null && pv.IsMine)
        {
            pv.RPC(nameof(SetAttackRPC), RpcTarget.Others);
        }
    }

    [PunRPC]
    private void SetAttackRPC()
    {
        if (animator != null)
        {
            // [추가] 원격 클라이언트에서도 트리거를 리셋한 후 발동
            animator.ResetTrigger("Attack");
            animator.SetTrigger("Attack");
        }
    }

    public void SetIdle()
    {
        animator.SetTrigger("Idle");
        // [추가] 네트워크로 Idle 애니메이션 동기화
        if (pv != null && pv.IsMine)
        {
            pv.RPC(nameof(SetIdleRPC), RpcTarget.Others);
        }
    }

    [PunRPC]
    private void SetIdleRPC()
    {
        if (animator != null)
        {
            animator.SetTrigger("Idle");
        }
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
