using UnityEngine;

// 미사용 수정 안함

/// <summary>
/// 해머 폭발 시 '소유자(발사자)' 또는 아군을 피해 대상에서 제외하는 버전.
/// - 사용하려면 Instantiate 직후 Init(owner) 호출.
/// - 팀/아군 판정이 필요하면 CompareTag/레이어 등을 활용해 추가 필터링.
/// </summary>
public class HammerProjectileOwnerSafe : HammerProjectile
{
    private GameObject _owner;

    /// <summary> KnightSkillAttack에서 Instantiate 후 바로 호출하세요. </summary>
    public void Init(GameObject owner) => _owner = owner;

    protected override void OnExplodeAffect(Collider2D hit)
    {
        // 1) 자기 자신(발사자) 무시
        if (_owner && hit.gameObject == _owner) return;

        // 2) (선택) 아군 필터링: 태그/레이어 활용
        // if (_owner && hit.CompareTag(_owner.tag)) return;

        // 기본 동작: 대상에 피해
        var health = hit.GetComponent<CharacterHealth>();
        if (health != null)
        {
            health.ApplyDamage(explosionDamage);
        }
    }
}
