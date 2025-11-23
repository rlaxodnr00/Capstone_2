using UnityEngine;
using Photon.Pun;
using System.Collections;

// 화살 종류를 구분하는 열거형
public enum ArrowType { Normal, Snipe }

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PhotonView))] // [수정] PhotonView 추가
public class ArrowProjectile : MonoBehaviour
{
    [Header("Damage/Type")]
    public int damage = 15;                 // 화살 데미지
    public ArrowType arrowType = ArrowType.Normal;  // 화살 종류 (일반 / 스나이프)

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

    // 화살 발사 초기화
    public void Launch(Vector2 initialVelocity, GameObject owner)
    {
        this.owner = owner; // 소유자 기록

        // 화살 종류에 따라 중력 다르게 설정
        rb.gravityScale = (arrowType == ArrowType.Snipe) ? gravityScaleSnipe : gravityScaleNormal;

        // 초기 속도 부여
        rb.linearVelocity = initialVelocity;
        
        // 디버깅용
        Debug.Log($"[Projectile] v0 = {initialVelocity}  speed = {initialVelocity.magnitude}");

        // 발사 즉시 진행 방향으로 회전 정렬
        ApplyOrientationImmediate(initialVelocity);
    }

    void FixedUpdate()
    {
        Vector2 v = rb.linearVelocity;
        // 너무 느리면 회전 정렬 생략
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;

        // 이동 속도 벡터 기준으로 각도 계산
        float targetAngle = ComputeAngleDeg(v);

        // 회전 대상이 자기 자신이면 Rigidbody 회전으로 처리
        if (rotateTarget == transform)
        {
            float newAngle = Mathf.LerpAngle(rb.rotation, targetAngle, rotationLerp * Time.fixedDeltaTime);
            rb.MoveRotation(newAngle);
        }
        else // 별도의 자식 오브젝트를 회전시킬 경우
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
        // 자기 자신(소유자)과는 충돌 무시
        if (owner != null && other.gameObject == owner) return;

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

        // [수정] 이펙트와 사운드 재생을 RPC로 모든 클라이언트에 동기화합니다.
        pv.RPC(nameof(PlayHitEffectsRPC), RpcTarget.All);

        // [수정] 네트워크 객체는 PhotonNetwork.Destroy로 파괴해야 합니다.
        PhotonNetwork.Destroy(gameObject);
    }

    [PunRPC]
    private void PlayHitEffectsRPC()
    {
        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position);
    }

    private IEnumerator DestroyAfterTime(float delay)
    {
        yield return new WaitForSeconds(delay);
        // 아직 파괴되지 않았다면 네트워크를 통해 파괴합니다.
        if (this != null && this.gameObject != null) PhotonNetwork.Destroy(gameObject);
    }
}
