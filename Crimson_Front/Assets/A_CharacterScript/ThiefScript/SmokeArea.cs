using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 연막 영역을 관리합니다.
/// - 프리팹에 Collider2D(isTrigger=true)와 이 스크립트를 붙여 사용하세요.
/// - 영역 내의 객체는 SmokeArea 헬퍼를 통해 "받는 피해 증가" 및 "주는 피해 감소" 보정값을 얻을 수 있습니다.
/// - 다른 공격(투사체, 근접 데미지 등)에서 SmokeArea.ModifyIncomingDamage / ModifyOutgoingDamage 를 호출하도록 연동하세요.
/// </summary>
public class SmokeArea : MonoBehaviour
{
    // 활성 영역 전역 목록
    private static readonly List<SmokeArea> activeAreas = new List<SmokeArea>();

    // 해당 영역 내에 들어와 있는 객체 집합
    private readonly HashSet<GameObject> objectsInside = new HashSet<GameObject>();

    [Header("연막 설정")]
    public float duration = 6f;                    // 지속 시간(초)
    [Tooltip("영역 내에 있으면 받는 피해가 여기에 비례해 증가합니다. 예: 0.5 = +50%")]
    public float incomingDamageBonus = 0.5f;       // 받는 피해 증가 비율 (예: 0.5 = +50%)
    [Tooltip("영역 내에 있으면 주는 피해가 여기에 비례해 감소합니다. 예: 0.2 = -20%")]
    public float outgoingDamageReduction = 0.2f;   // 주는 피해 감소 비율 (예: 0.2 = -20%)

    private Collider2D triggerCol;

    private void Awake()
    {
        triggerCol = GetComponent<Collider2D>();
        if (triggerCol == null)
        {
            Debug.LogWarning("SmokeArea: Collider2D (isTrigger=true) 필요합니다.");
        }
        else
        {
            triggerCol.isTrigger = true;
        }
    }

    private void OnEnable()
    {
        activeAreas.Add(this);
        if (duration > 0f) StartCoroutine(Co_DestroyAfter(duration));
    }

    private void OnDisable()
    {
        activeAreas.Remove(this);
    }

    private IEnumerator Co_DestroyAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (gameObject != null) Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;
        var go = other.gameObject;
        if (go == null) return;
        objectsInside.Add(go);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other == null) return;
        var go = other.gameObject;
        if (go == null) return;
        objectsInside.Remove(go);
    }

    private void OnDestroy()
    {
        activeAreas.Remove(this);
    }

    // -----------------------
    // Static helper API
    // -----------------------

    /// <summary>
    /// 대상이 어떠한 연막 영역의 내부에 있는지 확인합니다.
    /// </summary>
    public static bool IsInAnySmoke(GameObject target)
    {
        if (target == null) return false;
        foreach (var area in activeAreas)
        {
            if (area.objectsInside.Contains(target)) return true;
        }
        return false;
    }

    /// <summary>
    /// 대상이 받는 피해(들어가는 피해)를 연막에 의해 보정합니다.
    /// 여러 영역이 겹칠 경우 최대 보너스를 적용합니다.
    /// 호출 시 baseDamage를 넣으면 보정된 damage를 반환합니다.
    /// </summary>
    public static float ModifyIncomingDamage(GameObject target, float baseDamage)
    {
        if (target == null) return baseDamage;
        float maxBonus = 0f;
        foreach (var area in activeAreas)
        {
            if (area.objectsInside.Contains(target))
            {
                if (area.incomingDamageBonus > maxBonus) maxBonus = area.incomingDamageBonus;
            }
        }
        return baseDamage * (1f + maxBonus);
    }

    /// <summary>
    /// 대상이 내보내는(주는) 피해를 연막에 의해 보정합니다.
    /// 여러 영역이 겹칠 경우 최대 감소율을 적용합니다.
    /// 반환값은 최종 적용될 damage (baseDamage * (1 - maxReduction))
    /// </summary>
    public static float ModifyOutgoingDamage(GameObject source, float baseDamage)
    {
        if (source == null) return baseDamage;
        float maxReduction = 0f;
        foreach (var area in activeAreas)
        {
            if (area.objectsInside.Contains(source))
            {
                if (area.outgoingDamageReduction > maxReduction) maxReduction = area.outgoingDamageReduction;
            }
        }
        return baseDamage * Mathf.Max(0f, 1f - maxReduction);
    }
}