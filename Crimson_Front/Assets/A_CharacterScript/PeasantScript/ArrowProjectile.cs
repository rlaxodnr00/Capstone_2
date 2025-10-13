using UnityEngine;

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

    private Rigidbody2D rb;
    private GameObject owner;
    private float lifeTimer = 5f;
    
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

    public void Launch(Vector2 initialVelocity, GameObject owner)
    {
        this.owner = owner;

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
            float newAngle = Mathf.LerpAngle(rb.rotation, targetAngle, rotationLerp * Time.fixedDeltaTime);
            rb.MoveRotation(newAngle);
        }
        else
        {
            var from = rotateTarget.rotation;
            var to   = Quaternion.Euler(0,0,targetAngle);
            rotateTarget.rotation = Quaternion.Lerp(from, to, rotationLerp * Time.fixedDeltaTime);
        }
    }

    // --- helpers ---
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

        if (compensateForParentFlipX && transform.lossyScale.x < 0f)
            deg += 180f;

        return deg;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject == owner) return;

        var hp = other.GetComponent<CharacterHealth>();
        if (hp) hp.ApplyDamage(damage);

        Destroy(gameObject);
    }
}
