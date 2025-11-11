using System.Collections;
using UnityEngine;

/// <summary>
/// 손에 들고 있는 '가시 무기'를 스킬 동안만 잠깐 바꿔 보여주는 매우 얇은 스왑 컴포넌트.
/// - 프리팹을 파괴/생성하지 않고, 미리 배치한 GO들의 활성/비활성만 토글합니다.
/// - 원무기, 스피어, 해머, 쉴드 중 하나만 표시되게 보장합니다.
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

    private void Awake()
    {
        // 시작 시 원무기만 켜두기
        ShowOnly(originalWeaponGO);
    }

    /// <summary>
    /// target만 활성화하고 나머지는 비활성화
    /// </summary>
    private void ShowOnly(GameObject target)
    {
        if (originalWeaponGO) originalWeaponGO.SetActive(target == originalWeaponGO);
        if (spearWeaponGO)    spearWeaponGO.SetActive(target == spearWeaponGO);
        if (hammerWeaponGO)   hammerWeaponGO.SetActive(target == hammerWeaponGO);
        if (shieldGO)         shieldGO.SetActive(target == shieldGO);
    }

    public void ShowOriginal() => ShowOnly(originalWeaponGO);
    public void ShowSpear()    => ShowOnly(spearWeaponGO);
    public void ShowHammer()   => ShowOnly(hammerWeaponGO);
    public void ShowShield()   => ShowOnly(shieldGO);

    /// <summary>
    /// 지정한 비주얼을 revertDelay 동안만 보여주고 자동으로 원무기로 복귀.
    /// 외부(MonoBehaviour)에서 코루틴을 시작해야 하므로 owner를 받습니다.
    /// </summary>
    public Coroutine SwapOnce(SkillVisual visual, float revertDelay, MonoBehaviour owner)
    {
        return owner.StartCoroutine(Co_SwapOnce(visual, revertDelay));
    }

    private IEnumerator Co_SwapOnce(SkillVisual visual, float revertDelay)
    {
        switch (visual)
        {
            case SkillVisual.Spear:  ShowSpear();  break;
            case SkillVisual.Hammer: ShowHammer(); break;
            case SkillVisual.Shield: ShowShield(); break;
            default: ShowOriginal(); break;
        }

        // 발사 연출이 보이도록 잠깐 유지
        yield return new WaitForSeconds(revertDelay);

        // 자동 원복
        ShowOriginal();
    }
}
