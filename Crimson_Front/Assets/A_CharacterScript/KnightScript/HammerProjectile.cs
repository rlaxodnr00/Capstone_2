using UnityEngine;

// 미사용 수정 안함

/// <summary>
/// 2D 해머 투사체: 이동 후 충돌/타이머에 따라 폭발.
/// - Rigidbody2D로 이동 (velocity)
/// - 폭발 시 원형 범위 내 대상에게 피해
/// - 상속 훅(virtual OnExplodeAffect) 제공 → 자식 클래스에서 소유자/아군 무시 등 필터링 가능
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class HammerProjectile : MonoBehaviour
{
    [Header("세팅")]
    public float lifeTime = 6f;                  // 자동 폭발까지 시간
    public int explosionDamage = 40;             // 폭발 피해량
    public float explosionRadius = 2.5f;         // 폭발 반경
    public LayerMask enemyMask;                  // 폭발 영향 받을 레이어
    public bool destroyOnExplode = true;         // 폭발 후 파괴

    [Header("이펙트/사운드(선택)")]
    public GameObject explosionEffectPrefab;

    protected Rigidbody2D _rb;
    protected bool _exploded;

    protected virtual void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    protected virtual void OnEnable()
    {
        if (lifeTime > 0f) Invoke(nameof(Explode), lifeTime);
    }

    /// <summary>
    /// 외부에서 초기 속도를 직접 주고 싶다면 Rigidbody2D.velocity를 사용하세요.
    /// ex) rb.velocity = new Vector2(dir * speedX, speedY);
    /// </summary>

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 이동 중 벽/지형/적과 충돌하면 폭발
        if (!_exploded) Explode();
    }

    /// <summary>
    /// 폭발 처리 본체. (자식에서 호출 가능하도록 protected)
    /// - 반경 내 Collider2D들을 수집하고, 각 대상에 대해 OnExplodeAffect 훅 호출
    /// - 자신 Collider 비활성화 후 파괴(옵션)
    /// </summary>
    protected void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        if (explosionEffectPrefab)
            Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);

        // 반경 내 대상 탐색
        Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, explosionRadius, enemyMask);
        foreach (var hit in cols)
        {
            OnExplodeAffect(hit);
        }

        // 이후 더 이상 충돌하지 않도록 자신의 콜라이더 비활성화
        foreach (var col in GetComponents<Collider2D>())
            col.enabled = false;

        if (destroyOnExplode)
            Destroy(gameObject);
    }

    /// <summary>
    /// 폭발 시 '하나의 대상'에 대해 수행할 동작.
    /// 기본은 CharacterHealth가 있으면 피해 적용.
    /// 자식 클래스에서 오버라이드하여 소유자/아군 필터링 등을 구현할 수 있습니다.
    /// </summary>
    protected virtual void OnExplodeAffect(Collider2D hit)
    {
        var health = hit.GetComponent<CharacterHealth>();
        if (health != null)
        {
            health.ApplyDamage(explosionDamage);
        }
    }

#if UNITY_EDITOR
    // Scene에서 폭발 반경 시각화(디버그)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
        Gizmos.DrawSphere(transform.position, explosionRadius);
    }
#endif
}
