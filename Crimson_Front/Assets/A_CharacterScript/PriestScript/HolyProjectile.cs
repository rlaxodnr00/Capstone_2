using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class HolyProjectile : MonoBehaviour
{
    [Header("설정")]
    public int damage = 15; // 기본 데미지 (PriestSkillAttack에서 덮어씁니다)
    public float lifeTime = 5f; // 최대 생존 시간
    public GameObject explosionPrefab; // 충돌 시 생성할 폭발 이펙트

    [Header("Sound")]
    public AudioClip hitSound; // 충돌 시 재생할 사운드
    public float soundVolume = 1.0f;

    // 내부 변수
    private Rigidbody2D rb;
    private GameObject owner; // 발사한 캐릭터 (자신에게 맞는 것 방지)
    private bool hasHit = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        // 물리 효과가 더 정확하도록 설정
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 이미 다른 것에 부딪혔거나, 자기 자신과 충돌했다면 무시
        if (hasHit || (owner != null && other.gameObject == owner)) return;

        // 피격 대상의 체력 컴포넌트를 찾아서 데미지 전달
        var hp = other.GetComponent<CharacterHealth>();
        if (hp != null)
        {
            hp.ApplyDamage(damage);
            ProcessHit(other);
        }
        // CharacterHealth가 없는 벽 같은 오브젝트와 부딪혔을 때도 처리
        else if (other.gameObject.layer != owner.layer)
        {
            ProcessHit(other);
        }
    }

    private void ProcessHit(Collider2D hitCollider)
    {
        hasHit = true;

        // 폭발 프리팹 생성
        if (explosionPrefab != null)
        {
            Vector3 hitPoint = hitCollider.ClosestPoint(transform.position);
            Instantiate(explosionPrefab, hitPoint, Quaternion.identity);
        }

        // [추가] 충돌 사운드 재생
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position, soundVolume);
        }

        // 충돌 후 투사체는 즉시 파괴 (폭발 이펙트는 별도로 생존)
        Destroy(gameObject);
    }

    /// <summary>
    /// 발사체에 초기 속도를 부여합니다.
    /// </summary>
    public void Launch(Vector2 velocity, GameObject owner = null)
    {
        this.owner = owner;
        rb.linearVelocity = velocity;
        UpdateOrientation(velocity);

        if (lifeTime > 0)
        {
            Destroy(gameObject, lifeTime);
        }
    }

    /// <summary>
    /// 발사체의 방향을 속도에 맞춰 즉시 회전시킵니다.
    /// </summary>
    private void UpdateOrientation(Vector2 velocity)
    {
        if (velocity.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }
}
