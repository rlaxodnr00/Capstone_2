using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;

// 화살 종류를 구분하는 열거형
public enum ArrowType { Normal, Snipe, Spear } // [수정] Spear 타입 추가

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PhotonView))] // [수정] PhotonView 추가
public class ArrowProjectile : MonoBehaviour, IPunInstantiateMagicCallback
{
    [Header("Damage/Type")]
    public int damage = 15;                 // 화살 데미지
    public ArrowType arrowType = ArrowType.Normal;  // 화살 종류 (일반 / 스나이프)
    public float gravityScaleSpear = 1.0f;  // [추가] 창의 중력 값

    [Header("Physics")]
    public float gravityScaleNormal = 1.1f; // 일반 화살 중력
    public float gravityScaleSnipe  = 0.05f; // 스나이프 화살 중력 (거의 직선)
    public float linearDrag = 0.0f;          // 공기 저항 (0~0.05 권장)

    [Header("Orientation")]
    public Transform rotateTarget;               // 회전시킬 오브젝트 (화살 스프라이트 등)
    public Vector2  spriteForward = Vector2.up;  // 프리팹이 바라보는 기본 방향
    public float    additionalAngleOffsetDeg = 0f; // 필요 시 추가 회전 오프셋 (예: +90도)
    public float    rotationLerp = 20f;          // 회전 보간 속도
    public float    minAlignSpeed = 0.05f;       // 이 속도보다 느리면 회전 정렬 안 함
    public bool     compensateForParentFlipX = false; // 부모 객체가 좌우 반전일 때 보정 여부

    [Header("Sound")]
    public AudioClip hitSound; // 충돌 시 재생할 사운드

    private PhotonView pv;   // [추가] PhotonView 참조
    private Rigidbody2D rb;      // Rigidbody2D 캐시
    private GameObject owner;    // 발사한 주체 (자기 자신에게 맞지 않도록)
    private float lifeTimer = 5f; // 기본 생존 시간
    private bool isInitialized = false; // Launch가 이미 호출되었는지 확인

    // 대미지에 배율 적용
    public void SetDamageMultiplier(float multiplier)
    {
        float m = Mathf.Max(0.01f, multiplier);
        damage = Mathf.RoundToInt(damage * m);
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        pv = GetComponent<PhotonView>(); // [추가] PhotonView 초기화
        if (!rotateTarget) rotateTarget = transform; // 지정 안 됐으면 자기 자신 회전

        // Rigidbody 물리 설정
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 빠른 물체 충돌 정확도 향상
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;        // 부드러운 이동 보간
        rb.linearDamping = linearDrag;                                  // 드래그(저항) 설정
        rb.angularDamping = 0f;                                         // 회전 감쇠 없음
        // Freeze Rotation Z 는 끄기 (화살이 회전해야 하므로)
    }

    // 화살의 생존 시간 설정 (지정된 시간 후 자동 삭제)
    public void SetLifeTime(float t)
    {
        lifeTimer = t;
        // [수정] 소유자만 자동 파괴 코루틴을 실행합니다.
        if (pv.IsMine && lifeTimer > 0f)
        {
            StartCoroutine(DestroyAfterTime(lifeTimer));
        }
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
            // 데이터 형식: [velocityX, velocityY, damage, power, projectileType, lifeTime, ownerViewID, arrowType]
            float velX = (float)pv.InstantiationData[0];
            float velY = (float)pv.InstantiationData[1];
            Vector2 velocity = new Vector2(velX, velY);
            
            int instantiatedDamage = (int)pv.InstantiationData[2];
            float power = (float)pv.InstantiationData[3];
            int projectileType = (int)pv.InstantiationData[4]; // 0: ArrowProjectile, 1: HolyProjectile
            float instantiatedLifeTime = (float)pv.InstantiationData[5];
            
            // 화살 타입 설정 (PeasantSkillAttack에서 전달하는 경우)
            if (pv.InstantiationData.Length > 7 && pv.InstantiationData[7] is int arrowTypeInt)
            {
                arrowType = (ArrowType)arrowTypeInt;
            }
            
            damage = instantiatedDamage;
            SetDamageMultiplier(power);
            lifeTimer = instantiatedLifeTime;
            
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
                LaunchInternal(velocity);
                isInitialized = true;
            }
            
            // 소유자만 자동 파괴 코루틴을 실행합니다.
            if (pv.IsMine && lifeTimer > 0f)
            {
                StartCoroutine(DestroyAfterTime(lifeTimer));
            }
        }
    }

    // 화살 발사 초기화
    public void Launch(Vector2 initialVelocity, GameObject owner)
    {
        // owner가 제공되면 항상 설정합니다 (중요: 데미지 처리를 위해 필요)
        if (owner != null)
        {
            this.owner = owner;
        }
        
        // 이미 OnPhotonInstantiate에서 초기화되었으면 속도 설정은 건너뜁니다.
        if (!isInitialized)
        {
            LaunchInternal(initialVelocity);
            isInitialized = true;
        }
    }
    
    private void LaunchInternal(Vector2 initialVelocity)
    {
        // 화살 종류에 따라 중력 다르게 설정
        switch (arrowType)
        {
            case ArrowType.Snipe:
                rb.gravityScale = gravityScaleSnipe;
                break;
            case ArrowType.Spear:
                rb.gravityScale = gravityScaleSpear;
                break;
            case ArrowType.Normal:
            default:
                rb.gravityScale = gravityScaleNormal;
                break;
        }

        // 초기 속도 부여
        rb.linearVelocity = initialVelocity;
        
        // 디버깅용
        Debug.Log($"[Projectile] v0 = {initialVelocity}  speed = {initialVelocity.magnitude}");

        // 발사 즉시 진행 방향으로 회전 정렬
        ApplyOrientationImmediate(initialVelocity);
    }

    void FixedUpdate()
    {
        // [수정] 소유자가 아닌 클라이언트는 물리 연산을 직접 하지 않고 PhotonTransformView 동기화에 맡깁니다.
        if (!pv.IsMine)
        {
            return;
        }

        Vector2 v = rb.linearVelocity;
        // 너무 느리면 회전 정렬 생략
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;

        // 이동 속도 벡터 기준으로 각도 계산
        float targetAngle = ComputeAngleDeg(v);
        
        // [개선] Rigidbody 회전과 Transform 회전을 구분할 필요 없이 일관된 방식으로 처리합니다.
        // Rigidbody를 직접 회전시키는 것이 물리적으로 더 안정적입니다.
        if (rotateTarget == transform) // 회전 대상이 자기 자신(Rigidbody가 있는 오브젝트)일 경우
        {
            var from = rotateTarget.rotation;
            var to   = Quaternion.Euler(0, 0, targetAngle);
            rotateTarget.rotation = Quaternion.Lerp(from, to, rotationLerp * Time.fixedDeltaTime);
        }
    }

    // --- helpers ---

    // 즉시 회전 정렬 (초기 발사 시 사용)
    void ApplyOrientationImmediate(Vector2 v)
    {
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;
        float angle = ComputeAngleDeg(v);
        if (rotateTarget == transform) rb.SetRotation(angle);
        else rotateTarget.rotation = Quaternion.Euler(0, 0, angle);
    }

    // 속도 벡터로부터 화살이 바라봐야 할 각도 계산
    float ComputeAngleDeg(Vector2 v)
    {
        float velRad = Mathf.Atan2(v.y, v.x); // 속도 벡터의 각도
        float fwdRad = Mathf.Atan2(spriteForward.y, spriteForward.x); // 스프라이트의 기본 전방 각도
        float deg    = (velRad - fwdRad) * Mathf.Rad2Deg + additionalAngleOffsetDeg; // 오프셋 보정 포함

        // 부모가 좌우 반전된 경우 각도 보정
        if (compensateForParentFlipX && transform.lossyScale.x < 0f)
            deg += 180f;

        return deg;
    }

    // 충돌 처리
    void OnTriggerEnter2D(Collider2D other)
    {
        // [수정] 소유자가 아닌 클라이언트는 충돌 처리를 하지 않습니다.
        if (!pv.IsMine)
        {
            return;
        }

        // 자기 자신(소유자)과는 충돌 무시
        if (owner != null && other.gameObject == owner) return;

        // [추가] 만약 충돌한 상대가 다른 화살(ArrowProjectile)이라면 무시합니다.
        if (other.GetComponent<ArrowProjectile>() != null) return;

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
                Debug.LogWarning($"[ArrowProjectile] Owner의 PhotonView를 찾을 수 없습니다. owner={owner.name}");
            }
        }
        else if (owner == null)
        {
            Debug.LogWarning("[ArrowProjectile] Owner가 설정되지 않아 데미지를 줄 수 없습니다.");
        }

        // [수정] 모든 클라이언트에게 충돌 효과(사운드 등)를 재생하도록 RPC를 호출합니다.
        pv.RPC(nameof(PlayHitEffectsRPC), RpcTarget.All);

        // [수정] 즉시 파괴하지 않고, 먼저 보이지 않게 처리합니다.
        // 이렇게 하면 다른 클라이언트에서 RPC가 실행될 시간을 벌 수 있습니다.
        GetComponent<Collider2D>().enabled = false;
        GetComponent<Renderer>().enabled = false;

        // [수정] 짧은 지연 후 네트워크 파괴를 요청하여 RPC가 먼저 처리되도록 합니다.
        // PhotonNetwork.Destroy는 버퍼링되므로, 약간의 지연만으로도 충분합니다.
        if (this.gameObject.activeInHierarchy)
            StartCoroutine(DestroyAfterDelay(0.1f));
    }

    [PunRPC]
    private void PlayHitEffectsRPC()
    {
        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position);
    }

    // [추가] 지연 후 파괴하는 코루틴
    private IEnumerator DestroyAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        PhotonNetwork.Destroy(gameObject);
    }

    private IEnumerator DestroyAfterTime(float delay)
    {
        yield return new WaitForSeconds(delay);
        // 아직 파괴되지 않았다면 네트워크를 통해 파괴합니다.
        if (this != null && this.gameObject != null) PhotonNetwork.Destroy(gameObject);
    }
}
