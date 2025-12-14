using System.Collections;
using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterHealth))]
[RequireComponent(typeof(PhotonView))]
public class CharacterCombat : MonoBehaviour
{
    [Header("경직 설정")]
    [SerializeField] private float stunDuration = 0.4f; // 경직 지속 시간

    private CharacterAnimation anim;
    private CharacterHealth health;
    private PhotonView pv;
    private CharacterController2D controller; // 이동 제어를 위해 참조

    // 이동/입력 차단용 캐스팅 상태 (외부에서 on/off)
    private bool isCasting = false;
    public bool IsCasting() => isCasting;
    public bool IsStunned() => controller != null && !controller.enabled;

    private void Awake()
    {
        anim = GetComponent<CharacterAnimation>();
        health = GetComponent<CharacterHealth>();
        pv = GetComponent<PhotonView>();
        controller = GetComponent<CharacterController2D>();
    }

    private void OnEnable()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded += HandleTurnEnded;
        }
    }

    private void OnDisable()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded -= HandleTurnEnded;
        }
    }

    // ==== 외부(애니/SMB)에서 호출 ====
    public void SetCasting(bool value)
    {
        isCasting = value;
        // 필요하면 애니 파라미터도 함께 세팅
        anim.SetCastingFlag(value);
    }

    public void CancelCasting()
    {
        if (!isCasting) return;
        isCasting = false;
        anim.SetCastingFlag(false);
    }

    public bool IsCurrentTurnOwner()
    {
        return TurnManager.Instance == null || pv == null || TurnManager.Instance.IsCurrentTurn(pv);
    }

    /// <summary>
    /// 이 캐릭터에게 데미지를 입히도록 네트워크에 요청합니다.
    /// </summary>
    public void RequestTakeDamage(int damage, PhotonView attackerView)
    {
        // 자신의 PhotonView를 통해 모든 클라이언트에게 TakeDamageRPC를 실행하도록 요청합니다.
        if (attackerView == null)
        {
            Debug.LogError("공격자 정보(attackerView)가 없습니다!");
            return;
        }
        pv.RPC(nameof(TakeDamageRPC), RpcTarget.All, damage, attackerView.ViewID);
    }

    /// <summary>
    /// [RPC] 모든 클라이언트에서 실행되는 실제 피격 처리 함수입니다.
    /// </summary>
    [PunRPC]
    private void TakeDamageRPC(int damage, int attackerViewID)
    {
        PhotonView attackerView = PhotonView.Find(attackerViewID);
        if (attackerView == null) return; // 공격자를 찾을 수 없으면 중단

        // 공격자와 피격자의 레이어(팀)가 같으면 데미지를 적용하지 않음
        if (gameObject.layer == attackerView.gameObject.layer)
        {
            return;
        }

        health.ApplyDamage(damage);
        
        // 사망 처리는 CharacterHealth의 OnDied 이벤트에서 처리되므로
        // 여기서는 피격 애니메이션만 처리합니다.
        if (!health.IsDead())
        {
            // [추가] 경직 효과 적용
            if (controller != null)
            {
                StartCoroutine(ApplyStun(stunDuration));
            }

            // 피격 애니메이션은 각 클라이언트에서 개별적으로 처리합니다.
            StartCoroutine(HurtThenIdle());
        }
    }

    private IEnumerator HurtThenIdle()
    {
        anim.SetHurt();
        yield return new WaitForSeconds(0.5f);
        anim.SetIdle();
    }

    private IEnumerator ApplyStun(float duration)
    {
        // 컨트롤러를 비활성화하여 이동 및 입력을 막습니다.
        controller.enabled = false;
        yield return new WaitForSeconds(duration);
        // 지정된 시간이 지나면 다시 활성화합니다.
        controller.enabled = true;
    }
    private void HandleTurnEnded(GameObject endedCharacter)
    {
        if (endedCharacter == null) return;
        var endedView = endedCharacter.GetComponent<PhotonView>();
        if (endedCharacter == gameObject || (endedView != null && pv != null && endedView.ViewID == pv.ViewID))
        {
            CancelCasting();
            // [추가] 턴 종료 시 공격 애니메이션을 Idle로 리셋
            if (anim != null)
            {
                anim.SetIdle();
                // Attack 트리거도 리셋
                if (anim.animator != null)
                {
                    anim.animator.ResetTrigger("Attack");
                }
            }
        }
    }
}
