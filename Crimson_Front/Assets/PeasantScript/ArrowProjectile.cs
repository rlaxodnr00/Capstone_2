using UnityEngine;

<<<<<<< HEAD
public enum ArrowType { Normal, Snipe }

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class ArrowProjectile : MonoBehaviour
{
    [Header("Damage/Type")]
    public int damage = 15;
    public ArrowType arrowType = ArrowType.Normal;

    [Header("Physics")]
    public float gravityScaleNormal = 1.1f;
    public float gravityScaleSnipe  = 0.05f;   // 거의 직선
    public float linearDrag = 0.0f;            // 0~0.05 권장

    [Header("Orientation")]
    public Transform rotateTarget;                 // 자식 스프라이트면 지정
    public Vector2  spriteForward = Vector2.up;    // 프리팹이 '위'를 봄
    public float    additionalAngleOffsetDeg = 0f; // 필요시 ±90
    public float    rotationLerp = 20f;
    public float    minAlignSpeed = 0.05f;
    public bool     compensateForParentFlipX = false;
=======
/// <summary>
/// 2D 화살 발사체.
/// - Rigidbody2D + Collider2D 필수(콜라이더는 IsTrigger 권장)
/// - Launch()로 초기 속도 부여, 중력(scale) 적용
/// - 비행 중 속도 방향으로 자연스럽게 회전(스프라이트 기본 방향을 고려)
/// - 수명(lifeTimer) 경과 또는 충돌 시 파괴
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class ArrowProjectile : MonoBehaviour
{
    [Header("Combat")]
    [Tooltip("피격 대상에 줄 데미지")]
    public int damage = 15;

    [Header("Physics")]
    [Tooltip("중력 영향 크기(포물선 곡률)")]
    public float gravityScale = 1.2f;

    [Header("Orientation")]
    [Tooltip("속도 방향으로 회전할 Transform (비워두면 자신)")]
    public Transform rotateTarget;

    [Tooltip("비행 중 속도 방향으로 정렬")]
    public bool alignToVelocity = true;

    [Tooltip("회전 반응 속도(값↑ = 빠르게 따라감)")]
    public float rotationLerp = 20f;

    [Tooltip("이 속도보다 느리면 회전하지 않음(떨림 방지)")]
    public float minAlignSpeed = 0.05f;

    [Header("Sprite Forward 설정")]
    [Tooltip("스프라이트가 '기본적으로' 보고 있는 방향\n예) 오른쪽(1,0), 위(0,1), 왼쪽(-1,0), 아래(0,-1)")]
    public Vector2 spriteForward = Vector2.up; // ← 프리팹이 '위'를 본다고 하셨으니 기본값을 위(0,1)로 설정

    [Tooltip("추가 각도 오프셋(도 단위). 필요 시 미세 조정")]
    public float additionalAngleOffsetDeg = 0f;

    [Tooltip("부모가 X-플립(localScale.x<0)일 때 180도 보정")]
    public bool compensateForParentFlipX = false;
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d

    private Rigidbody2D rb;
    private GameObject owner;
    private float lifeTimer = 5f;

<<<<<<< HEAD
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (!rotateTarget) rotateTarget = transform;

        // 물리 기본값 권장
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.linearDamping = linearDrag;                 // 과도한 Drag 금지
        rb.angularDamping = 0f;
        // Freeze Rotation Z 는 꺼두기
        // rb.freezeRotation = false;
    }

    public void SetLifeTime(float t)
    {
        lifeTimer = t;
        if (lifeTimer > 0f) Destroy(gameObject, lifeTimer);
    }

=======
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rotateTarget == null) rotateTarget = transform;

        // 안전하게 정규화
        if (spriteForward.sqrMagnitude < 1e-6f) spriteForward = Vector2.up;
        else spriteForward.Normalize();
    }

    /// <summary>외부에서 수명 설정(테스트/튜닝용)</summary>
    public void SetLifeTime(float t) => lifeTimer = t;

    private void OnEnable()
    {
        if (lifeTimer > 0f) Destroy(gameObject, lifeTimer);

        // 추천 물리 옵션
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        // Rigidbody2D Constraints에서 Freeze Rotation Z는 반드시 꺼두세요.
    }

    /// <summary>
    /// 초기 속도와 소유자를 설정하고 발사.
    /// </summary>
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
    public void Launch(Vector2 initialVelocity, GameObject owner)
    {
        this.owner = owner;

<<<<<<< HEAD
        rb.gravityScale = (arrowType == ArrowType.Snipe) ? gravityScaleSnipe : gravityScaleNormal;
        rb.linearVelocity     = initialVelocity;

        // 즉시 초기 방향 정렬
        ApplyOrientationImmediate(initialVelocity);
    }

    void FixedUpdate()
    {
        Vector2 v = rb.linearVelocity;
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;

        float targetAngle = ComputeAngleDeg(v);
        if (rotateTarget == transform)
        {
=======
        rb.gravityScale = gravityScale;
        rb.linearVelocity     = initialVelocity;

        // 스폰 직후 즉시 방향 맞추기
        ApplyOrientationImmediate(initialVelocity);
    }

    private void FixedUpdate()
    {
        if (!alignToVelocity) return;

        Vector2 v = rb.linearVelocity;
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;

        float targetAngle = ComputeTargetAngleDeg(v);

        if (rotateTarget == transform)
        {
            // 루트(리짓바디)를 부드럽게 회전
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
            float newAngle = Mathf.LerpAngle(rb.rotation, targetAngle, rotationLerp * Time.fixedDeltaTime);
            rb.MoveRotation(newAngle);
        }
        else
        {
<<<<<<< HEAD
            var from = rotateTarget.rotation;
            var to   = Quaternion.Euler(0,0,targetAngle);
=======
            // 자식(스프라이트)만 회전
            Quaternion from = rotateTarget.rotation;
            Quaternion to   = Quaternion.Euler(0f, 0f, targetAngle);
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
            rotateTarget.rotation = Quaternion.Lerp(from, to, rotationLerp * Time.fixedDeltaTime);
        }
    }

    // --- helpers ---
<<<<<<< HEAD
    void ApplyOrientationImmediate(Vector2 v)
    {
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;
        float angle = ComputeAngleDeg(v);
        if (rotateTarget == transform) rb.SetRotation(angle);
        else rotateTarget.rotation = Quaternion.Euler(0,0,angle);
    }

    float ComputeAngleDeg(Vector2 v)
    {
        float velRad = Mathf.Atan2(v.y, v.x);
        float fwdRad = Mathf.Atan2(spriteForward.y, spriteForward.x);
        float deg    = (velRad - fwdRad) * Mathf.Rad2Deg + additionalAngleOffsetDeg;

=======

    /// <summary>즉시 한 번 방향을 맞추는 처리(스폰 시)</summary>
    private void ApplyOrientationImmediate(Vector2 v)
    {
        if (!alignToVelocity) return;
        if (v.sqrMagnitude < (minAlignSpeed * minAlignSpeed)) return;

        float angle = ComputeTargetAngleDeg(v);

        if (rotateTarget == transform)
            rb.SetRotation(angle);
        else
            rotateTarget.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    /// <summary>
    /// v(속도) 방향을 스프라이트의 '기본 진행방향'과 부모 플립을 고려하여 최종 각도로 변환
    /// </summary>
    private float ComputeTargetAngleDeg(Vector2 v)
    {
        // 속도 각도(라디안)
        float velRad = Mathf.Atan2(v.y, v.x);
        // 스프라이트 기본 진행방향 각도(라디안)
        float fwdRad = Mathf.Atan2(spriteForward.y, spriteForward.x);

        // 기본: "속도 각도 - 기본방향 각도 + 추가오프셋"
        float deg = (velRad - fwdRad) * Mathf.Rad2Deg + additionalAngleOffsetDeg;

        // 부모가 좌우 플립(X 음수 스케일)인 경우 보정(프로젝트 구조에 따라 필요)
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
        if (compensateForParentFlipX && transform.lossyScale.x < 0f)
            deg += 180f;

        return deg;
    }

<<<<<<< HEAD
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject == owner) return;

        var hp = other.GetComponent<CharacterHealth>();
        if (hp) hp.ApplyDamage(damage);

=======
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 자기 자신/소유자 무시
        if (other.gameObject == owner) return;

        // 데미지 적용(프로젝트의 체력 컴포넌트에 맞춰 호출)
        var hp = other.GetComponent<CharacterHealth>();
        if (hp != null) hp.ApplyDamage(damage);

        // 관통이 아니라면 즉시 파괴
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
        Destroy(gameObject);
    }
}
