using UnityEngine;

/// <summary>
/// 2D 스피어(창) 투사체.
/// - Launch로 초기 속도 설정 (Rigidbody2D.velocity 사용)
/// - 이동 중 회전을 속도 방향으로 보정(옵션)
/// - 충돌 시 대상에 피해 후 파괴
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class SpearProjectile : MonoBehaviour
{
    [Header("세팅")]
    public float lifeTime = 5f;          // 자동 파괴까지의 시간
    public int damage = 20;              // 기본 피해량

    [Header("이펙트/사운드(선택)")]
    public GameObject hitEffectPrefab;
    public AudioClip hitSound;

    private FaceVelocity2D _faceVelocity;    // 회전 처리를 위한 참조

    private Rigidbody2D _rb;
    private GameObject _owner;               // 발사한 주체 (자기 자신 피해 무시 등에 사용)

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _faceVelocity = GetComponent<FaceVelocity2D>(); // 같은 오브젝트에 있는 FaceVelocity2D를 찾음
    }

    private void OnEnable()
    {
        // 일정 시간이 지나면 자동 파괴
        if (lifeTime > 0f) Destroy(gameObject, lifeTime);
    }

    /// <summary>
    /// 외부에서 초기 속도를 지정하고 소유자를 저장합니다.
    /// </summary>
    public void Launch(Vector2 initialVelocity, GameObject owner)
    {
        _owner = owner;
        _rb.linearVelocity = initialVelocity;
        
        // FaceVelocity2D가 있다면 즉시 회전하도록 호출
        _faceVelocity?.SnapNow();
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 자기 자신(발사자)에게는 피해/충돌 무시
        if (_owner && other.gameObject == _owner) return;

        // 피격 대상에 피해 주기
        var health = other.GetComponent<CharacterHealth>();
        if (health != null)
        {
            health.ApplyDamage(damage);
        }

        // 히트 이펙트
        if (hitEffectPrefab) Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);

        // [추가] 충돌 사운드 재생
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position);
        }

        Destroy(gameObject);
    }
}
