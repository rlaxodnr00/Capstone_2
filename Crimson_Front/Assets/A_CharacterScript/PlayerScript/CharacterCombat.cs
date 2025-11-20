using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(CharacterAnimation))]
[RequireComponent(typeof(CharacterHealth))]
[RequireComponent(typeof(PhotonView))]
public class CharacterCombat : MonoBehaviour
{
    private CharacterAnimation anim;
    private CharacterHealth health;
    private PhotonView pv;

    // 이동/입력 차단용 캐스팅 상태 (외부에서 on/off)
    private bool isCasting = false;
    public bool IsCasting() => isCasting;

    private void Awake()
    {
        anim = GetComponent<CharacterAnimation>();
        health = GetComponent<CharacterHealth>();
        pv = GetComponent<PhotonView>();
    }

    // ==== 외부(애니/SMB)에서 호출 ====
    public void SetCasting(bool value)
    {
        isCasting = value;
        // 필요하면 애니 파라미터도 함께 세팅
        anim.SetCastingFlag(value);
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
        
        // 사망 처리는 로컬에서 각자 수행합니다.
        if (health.IsDead())
        {
            anim.SetDie();
            enabled = false;
        }
        else
        {
            // 피격 애니메이션은 각 클라이언트에서 개별적으로 처리합니다.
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
