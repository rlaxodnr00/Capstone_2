using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class CF_TrajectoryPreview : MonoBehaviour
{
    [SerializeField] int steps = 30;
    [SerializeField] float timeStep = 0.05f;
    [SerializeField] LayerMask collisionMask;
    [SerializeField] Gradient normalColor;
    [SerializeField] Gradient blockedColor;
    [Tooltip("충돌 판정을 더 안정화하기 위한 미세 오프셋(미터).")]
    [SerializeField] float skin = 0.005f;

    [SerializeField] LineRenderer lr;
    Vector3[] points;
    ContactFilter2D filter;

    void Awake()
    {
        if (lr == null) lr = GetComponent<LineRenderer>();
        points = new Vector3[steps];
        lr.positionCount = 0;
        lr.useWorldSpace = true;

        filter = new ContactFilter2D();
        filter.useLayerMask = true;
        filter.layerMask = collisionMask;
        filter.useTriggers = true; // 트리거 바닥도 감지
    }

    public void Draw(Vector2 startPos, Vector2 startVelocity, float gravityScale = 1f)
    {
        // Debug.Log($"[Draw] origin={startPos}, v0={startVelocity}, steps={steps}, stepTime={timeStep:F2}");
        lr.positionCount = 0;
        var g = Physics2D.gravity * gravityScale;
        Vector2 prev = startPos;
        bool hitFound = false;

        // 시작점이 이미 콜라이더 내부인 경우 바로 히트 처리
        if (Physics2D.OverlapPoint(startPos, collisionMask))
        {
            SetHit(0, startPos);
            return;
        }

        for (int i = 0; i < steps; i++)
        {
            float t = i * timeStep;
            Vector2 p = startPos + startVelocity * t + 0.5f * g * (t * t);

            // prev -> p 구간을 Raycast로 판단(시작이 내부인 특수 케이스는 위에서 처리)
            Vector2 dir = (p - prev);
            float dist = dir.magnitude;
            if (dist > Mathf.Epsilon)
            {
                dir /= dist;
                // 약간의 skin을 더해 표면을 지나치지 않게
                var hit = Physics2D.Raycast(prev + dir * skin, dir, dist + skin, collisionMask);
                if (hit.collider != null)
                {
                    SetHit(i, hit.point);
                    return;
                }
            }

            points[i] = p;
            prev = p;
        }

        lr.positionCount = steps;
        lr.SetPositions(points);
        lr.colorGradient = normalColor;
    }

    void SetHit(int idx, Vector2 point)
    {
        points[idx] = point;
        lr.positionCount = idx + 1;
        for (int i = 0; i <= idx; i++)
            lr.SetPosition(i, points[i]);
        lr.colorGradient = blockedColor;
    }

    void EnsureInit() {
    if (lr == null) lr = GetComponent<LineRenderer>();
    }

    public void Hide() {
        EnsureInit();
        if (lr == null) return;   // 안전망
        lr.positionCount = 0;     // 오브젝트 비활성 대신 라인만 비우기
    }
}