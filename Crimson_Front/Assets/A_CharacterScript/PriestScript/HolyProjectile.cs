using UnityEngine;
using Photon.Pun;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PhotonView))]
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
    private PhotonView pv;
    private Rigidbody2D rb;
    private GameObject owner; // 발사한 캐릭터 (자신에게 맞는 것 방지)
    private bool hasHit = false;

    // 대미지에 배율 적용
    public void SetDamageMultiplier(float multiplier)
    {
        float m = Mathf.Max(0.01f, multiplier);
        damage = Mathf.RoundToInt(damage * m);
    }

    private void Awake()
    {
        pv = GetComponent<PhotonView>();
        rb = GetComponent<Rigidbody2D>();
        // 물리 효과가 더 정확하도록 설정
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 이미 다른 것에 부딪혔거나, 자기 자신과 충돌했다면 무시
        if (hasHit || (owner != null && other.gameObject == owner)) return;

        // [수정] 발사한 클라이언트(소유자)만 데미지 판정을 수행합니다.
        if (!pv.IsMine)
        {
            return;
        }

        // [수정] 피격 대상에 피해를 '요청'합니다.
        var combat = other.GetComponent<CharacterCombat>();
        if (combat != null)
        {
            combat.RequestTakeDamage(damage, owner.GetComponent<PhotonView>());
        }

        hasHit = true;

        // [수정] 이펙트와 사운드 재생을 RPC로 모든 클라이언트에 동기화합니다.
        Vector3 hitPoint = other.ClosestPoint(transform.position);
        pv.RPC(nameof(ProcessHitRPC), RpcTarget.All, hitPoint);

        // [수정] 네트워크 객체는 PhotonNetwork.Destroy로 파괴해야 합니다.
        PhotonNetwork.Destroy(gameObject);
    }

    [PunRPC]
    private void ProcessHitRPC(Vector3 hitPoint)
    {
        if (explosionPrefab != null) Instantiate(explosionPrefab, hitPoint, Quaternion.identity);
        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position, soundVolume);
    }

    /// <summary>
    /// 발사체에 초기 속도를 부여합니다.
    /// </summary>
    public void Launch(Vector2 velocity, float lifeTime, GameObject owner = null)
    {
        this.owner = owner;
        rb.linearVelocity = velocity;
        UpdateOrientation(velocity);

        // [수정] 소유자만 자동 파괴 코루틴을 실행합니다.
        if (pv.IsMine && lifeTime > 0f)
        {
            StartCoroutine(DestroyAfterTime(lifeTime));
        }
    }
    
    private IEnumerator DestroyAfterTime(float delay)
    {
        yield return new WaitForSeconds(delay);
        // 아직 파괴되지 않았다면 네트워크를 통해 파괴합니다.
        if (this != null && this.gameObject != null) PhotonNetwork.Destroy(gameObject);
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
