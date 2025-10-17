using UnityEngine;

public interface CF_IDamageable
{
    void ApplyDamage(float amount);
}

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class CF_ProjectileDamage : MonoBehaviour
{
    public float baseDamage = 10f;
    public int team = 0;
    public LayerMask hitMask;
    [Tooltip("트리거 충돌도 타격으로 처리합니다.")]
    public bool hitTriggers = true;

    void Reset()
    {
        // 권장 설정 자동 반영
        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        var col = GetComponent<Collider2D>();
        col.isTrigger = false; // 기본은 일반 충돌
    }

    void OnCollisionEnter2D(Collision2D col)
    {
        if (((1 << col.collider.gameObject.layer) & hitMask) == 0) return;
        Hit(col.collider);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!hitTriggers) return;
        if (((1 << other.gameObject.layer) & hitMask) == 0) return;
        Hit(other);
    }

    void Hit(Collider2D col)
    {
        var dmg = col.GetComponent<CF_IDamageable>();
        if (dmg != null) dmg.ApplyDamage(baseDamage);
        Destroy(gameObject);
    }
}