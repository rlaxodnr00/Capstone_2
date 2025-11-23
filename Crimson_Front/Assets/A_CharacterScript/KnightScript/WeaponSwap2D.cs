using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 손에 들고 있는 '가시 무기'를 스킬 동안만 잠깐 바꿔 보여주는 매우 얇은 스왑 컴포넌트.
/// - 프리팹을 파괴/생성하지 않고, 미리 배치한 GO들의 활성/비활성만 토글합니다.
/// - 원무기, 스피어, 해머, 쉴드 중 하나만 표시되게 보장합니다.
/// - 모든 시각적 변경은 RPC를 통해 동기화됩니다.
/// </summary>
public enum SkillVisual { None, Spear, Hammer, Shield }

public class WeaponSwap2D : MonoBehaviour
{
    [Header("손/무기 비주얼 (씬에 이미 존재하는 자식 GO를 연결)")]
    public Transform handSocket;      // 손 소켓(선택, 지금은 미사용)
    public GameObject originalWeaponGO;   // 평소 보여줄 무기(기본)
    public GameObject spearWeaponGO;      // 스킬: 창
    public GameObject hammerWeaponGO;     // 스킬: 해머
    public GameObject shieldGO;           // 스킬: 방패(아이언월 등)

    private PhotonView pv;

    private void Awake()
    {
        pv = GetComponentInParent<PhotonView>(); // 부모의 PhotonView를 사용
        // 시작 시의 초기화는 마스터 클라이언트가 담당하거나, 각자 로컬에서 처리해도 무방합니다.
        ShowOnlyLocal(originalWeaponGO);
    }

    /// <summary>
    /// target만 활성화하고 나머지는 비활성화
    /// </summary>
    private void ShowOnly(GameObject target)
    {
        // [수정] RPC를 통해 모든 클라이언트에서 실행되도록 요청합니다.
        SkillVisual visual = SkillVisual.None;
        if (target == spearWeaponGO) visual = SkillVisual.Spear;
        else if (target == hammerWeaponGO) visual = SkillVisual.Hammer;
        else if (target == shieldGO) visual = SkillVisual.Shield;

        pv.RPC(nameof(ShowOnlyRPC), RpcTarget.All, visual);
    }

    [PunRPC]
    private void ShowOnlyRPC(SkillVisual visual)
    {
        switch (visual)
        {
            case SkillVisual.Spear:  ShowOnlyLocal(spearWeaponGO);  break;
            case SkillVisual.Hammer: ShowOnlyLocal(hammerWeaponGO); break;
            case SkillVisual.Shield: ShowOnlyLocal(shieldGO);         break;
            default:                 ShowOnlyLocal(originalWeaponGO); break;
        }
    }

    /// <summary>
    /// 로컬에서 실제로 GameObject의 활성 상태를 변경하는 함수입니다.
    /// </summary>
    private void ShowOnlyLocal(GameObject target)
    {
        if (originalWeaponGO) originalWeaponGO.SetActive(target == originalWeaponGO);
        if (spearWeaponGO)    spearWeaponGO.SetActive(target == spearWeaponGO);
        if (hammerWeaponGO)   hammerWeaponGO.SetActive(target == hammerWeaponGO);
        if (shieldGO)         shieldGO.SetActive(target == shieldGO);
    }

    public void ShowOriginal() => pv.RPC(nameof(ShowOnlyRPC), RpcTarget.All, SkillVisual.None);
    public void ShowSpear()    => pv.RPC(nameof(ShowOnlyRPC), RpcTarget.All, SkillVisual.Spear);
    public void ShowHammer()   => pv.RPC(nameof(ShowOnlyRPC), RpcTarget.All, SkillVisual.Hammer);
    public void ShowShield()   => pv.RPC(nameof(ShowOnlyRPC), RpcTarget.All, SkillVisual.Shield);

    /// <summary>
    /// 지정한 비주얼을 revertDelay 동안만 보여주고 자동으로 원무기로 복귀.
    /// 이 함수는 RPC를 호출하여 모든 클라이언트에서 코루틴을 실행시킵니다.
    /// </summary>
    public void SwapOnce(SkillVisual visual, float revertDelay)
    {
        pv.RPC(nameof(Co_SwapOnceRPC), RpcTarget.All, visual, revertDelay);
    }

    [PunRPC]
    private IEnumerator Co_SwapOnceRPC(SkillVisual visual, float revertDelay)
    {
        ShowOnlyRPC(visual); // 먼저 즉시 무기를 바꿉니다.
        yield return new WaitForSeconds(revertDelay);
        ShowOnlyRPC(SkillVisual.None); // 지정된 시간 후 원래 무기로 돌아갑니다.
    }
}
