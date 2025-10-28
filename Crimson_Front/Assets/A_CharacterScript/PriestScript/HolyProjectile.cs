using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class HolyProjectile : MonoBehaviour
{
    [Header("충돌 설정")]
    public LayerMask hitMask; // 충돌을 감지할 레이어
    public GameObject explosionPrefab; // 충돌 시 생성할 폭발/이펙트 프리팹
    public bool stopOnHit = true; // 충돌 시 멈출지 여부

    [Header("수명")]
    public float lifeTime = 5f; // 최대 생존 시간

    private Rigidbody2D rb;
    private Collider2D col;
    private bool hasHit = false;
    float effectDuration = 0.1f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        // 트리거로 사용하는 것을 권장합니다.
        col.isTrigger = true;

        if (lifeTime > 0)
        {
            Destroy(gameObject, lifeTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 이미 충돌했거나, 충돌 대상이 hitMask에 포함되지 않으면 무시
        if (hasHit || ((1 << other.gameObject.layer) & hitMask) == 0)
        {
            return;
        }

        hasHit = true;

        
        // 폭발 프리팹 생성
        if (explosionPrefab != null)
        {
            Vector3 hitPoint = other.ClosestPoint(transform.position);
            Instantiate(explosionPrefab, hitPoint, Quaternion.identity);
            var explosionInstance = Instantiate(explosionPrefab, hitPoint, Quaternion.identity);

            // 폭발 프리팹의 파티클 시스템 재생 시간을 가져옵니다.
            var particleSystem = explosionInstance.GetComponentInChildren<ParticleSystem>();
            if (particleSystem != null)
            {
                effectDuration = particleSystem.main.duration;
            }
        }

        // 충돌 시 멈춤 처리
        if (stopOnHit)
        {
            // 콜라이더를 비활성화하여 더 이상 다른 충돌을 일으키지 않도록 합니다.
            if(col != null) col.enabled = false;

            // 물리적 움직임과 콜라이더를 비활성화하여 그 자리에 멈춘 것처럼 보이게 함
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                //rb.isKinematic = true;
            }

            // 이펙트가 모두 보일 수 있도록 바로 삭제하지 않고, 잠시 후 삭제
            // (또는 폭발 프리팹의 ParticleSystem에서 StopAction을 Destroy로 설정)
            Destroy(gameObject, 0.1f);
            
        }
        else
        {
            // 관통하는 경우라면 여기서 파괴하지 않음
        }
    }

    /// <summary>
    /// 발사체에 초기 속도를 부여합니다.
    /// </summary>
    public void Launch(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
        UpdateOrientation(velocity);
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
