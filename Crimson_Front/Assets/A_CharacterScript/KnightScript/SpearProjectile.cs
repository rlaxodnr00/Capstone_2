using UnityEngine;
using Photon.Pun;
using System.Collections;

// 안쓰긴 하는데 혹시몰라서 수정해둠

/// <summary>
/// 2D 스피어(창) 투사체.
/// - Launch로 초기 속도 설정 (Rigidbody2D.velocity 사용)
/// - 이동 중 회전을 속도 방향으로 보정(옵션)
/// - 충돌 시 대상에 피해 후 파괴
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PhotonView))]
public class SpearProjectile : MonoBehaviour
{
    [Header("세팅")]
    public float lifeTime = 5f;          // 자동 파괴까지의 시간
    public int damage = 20;              // 기본 피해량

    [Header("이펙트/사운드(선택)")]
    public GameObject hitEffectPrefab;
    public AudioClip hitSound;

    private FaceVelocity2D _faceVelocity;    // 회전 처리를 위한 참조

    private PhotonView pv;
    private Rigidbody2D _rb;
    private GameObject _owner;               // 발사한 주체 (자기 자신 피해 무시 등에 사용)

    private void Awake()
    {
        pv = GetComponent<PhotonView>();
        _rb = GetComponent<Rigidbody2D>();
        _faceVelocity = GetComponent<FaceVelocity2D>(); // 같은 오브젝트에 있는 FaceVelocity2D를 찾음
    }

    private void OnEnable()
    {
        // [수정] 소유자만 자동 파괴 코루틴을 실행합니다.
        if (pv.IsMine && lifeTime > 0f)
        {
            StartCoroutine(DestroyAfterTime(lifeTime));
        }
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
        if (_owner != null && other.gameObject == _owner) return;

        // [수정] 발사한 클라이언트(소유자)만 데미지 판정을 수행합니다.
        if (!pv.IsMine)
        {
            return;
        }

        // [수정] 피격 대상에 피해를 '요청'합니다.
        var combat = other.GetComponent<CharacterCombat>();
        if (combat != null)
        {
            combat.RequestTakeDamage(damage, _owner.GetComponent<PhotonView>());
        }

        // 히트 이펙트와 사운드는 로컬에서 즉시 재생합니다.
        // 이 RPC는 모든 클라이언트에서 이펙트와 사운드를 재생하도록 합니다.
        pv.RPC(nameof(PlayHitEffectsRPC), RpcTarget.All);

        // [수정] 네트워크 객체는 PhotonNetwork.Destroy로 파괴해야 합니다.
        PhotonNetwork.Destroy(gameObject);
    }

    [PunRPC]
    private void PlayHitEffectsRPC()
    {
        if (hitEffectPrefab) Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position);
    }
    
    private IEnumerator DestroyAfterTime(float delay)
    {
        yield return new WaitForSeconds(delay);
        // 아직 파괴되지 않았다면 네트워크를 통해 파괴합니다.
        if (this != null && this.gameObject != null) PhotonNetwork.Destroy(gameObject);
    }
}
