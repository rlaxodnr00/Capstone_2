using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PhotonView))]
public class HolyProjectile : MonoBehaviour, IPunInstantiateMagicCallback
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
    private bool isInitialized = false; // Launch가 이미 호출되었는지 확인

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
        if (combat != null && owner != null)
        {
            var ownerPv = owner.GetComponent<PhotonView>();
            if (ownerPv != null)
            {
                combat.RequestTakeDamage(damage, ownerPv);
            }
            else
            {
                Debug.LogWarning($"[HolyProjectile] Owner의 PhotonView를 찾을 수 없습니다. owner={owner.name}");
            }
        }
        else if (owner == null)
        {
            Debug.LogWarning("[HolyProjectile] Owner가 설정되지 않아 데미지를 줄 수 없습니다.");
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
    /// 네트워크 인스턴스화 시 호출됩니다. InstantiationData에서 속도를 받아 설정합니다.
    /// </summary>
    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        // Awake가 아직 호출되지 않았을 수 있으므로 초기화를 보장합니다.
        if (pv == null) pv = GetComponent<PhotonView>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        
        // InstantiationData가 있으면 속도와 데미지를 설정합니다.
        if (pv.InstantiationData != null && pv.InstantiationData.Length >= 4)
        {
            // 데이터 형식: [velocityX, velocityY, damage, power, projectileType, lifeTime, ownerViewID]
            float velX = (float)pv.InstantiationData[0];
            float velY = (float)pv.InstantiationData[1];
            Vector2 velocity = new Vector2(velX, velY);
            
            int instantiatedDamage = (int)pv.InstantiationData[2];
            float power = (float)pv.InstantiationData[3];
            int projectileType = (int)pv.InstantiationData[4]; // 0: ArrowProjectile, 1: HolyProjectile
            float instantiatedLifeTime = (float)pv.InstantiationData[5];
            
            damage = instantiatedDamage;
            SetDamageMultiplier(power);
            lifeTime = instantiatedLifeTime;
            
            // 소유자 찾기 (발사한 캐릭터)
            // InstantiationData에 owner의 PhotonView ID가 포함되어 있으면 사용
            if (pv.InstantiationData.Length > 6 && pv.InstantiationData[6] is int ownerViewID)
            {
                var ownerView = PhotonView.Find(ownerViewID);
                if (ownerView != null) owner = ownerView.gameObject;
            }
            // 없으면 Owner의 GameObject를 찾습니다
            else if (pv.Owner != null)
            {
                // 모든 PhotonView를 검색하여 OwnerActorNr과 일치하는 것을 찾습니다.
                var allViews = FindObjectsOfType<PhotonView>();
                foreach (var view in allViews)
                {
                    if (view.OwnerActorNr == pv.OwnerActorNr)
                    {
                        owner = view.gameObject;
                        break;
                    }
                }
            }
            
            // 속도 설정 (모든 클라이언트에서, isInitialized가 false일 때만)
            if (!isInitialized)
            {
                rb.linearVelocity = velocity;
                UpdateOrientation(velocity);
                isInitialized = true;
            }
            
            // 소유자만 자동 파괴 코루틴을 실행합니다.
            if (pv.IsMine && lifeTime > 0f)
            {
                StartCoroutine(DestroyAfterTime(lifeTime));
            }
        }
    }

    /// <summary>
    /// 발사체에 초기 속도를 부여합니다. (로컬 호출용, OnPhotonInstantiate에서도 처리됨)
    /// </summary>
    public void Launch(Vector2 velocity, float lifeTime, GameObject owner = null)
    {
        // owner가 제공되면 항상 설정합니다 (중요: 데미지 처리를 위해 필요)
        if (owner != null)
        {
            this.owner = owner;
        }
        
        // 이미 OnPhotonInstantiate에서 초기화되었으면 속도 설정은 건너뜁니다.
        if (!isInitialized)
        {
            this.lifeTime = lifeTime;
            rb.linearVelocity = velocity;
            UpdateOrientation(velocity);
            isInitialized = true;

            // [수정] 소유자만 자동 파괴 코루틴을 실행합니다.
            if (pv.IsMine && lifeTime > 0f)
            {
                StartCoroutine(DestroyAfterTime(lifeTime));
            }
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
