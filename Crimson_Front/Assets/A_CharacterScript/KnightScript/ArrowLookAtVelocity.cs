using UnityEngine;

// 미사용 수정 안함

[RequireComponent(typeof(Rigidbody2D))]
public class FaceVelocity2D : MonoBehaviour
{
    [Header("회전 대상(자식 스프라이트)")]
    public Transform visual;                // SpriteRenderer 달린 자식
    [Header("옵션")]
    public bool spriteFacesRight = true;    // 스프라이트 기본 방향: 오른쪽이면 true, 위쪽이면 false
    public float minSpeedToAlign = 0.005f;  // 이보다 느리면 회전 안함(정지 떨림 방지)
    public float rotationLerp = 30f;        // 보간 속도(높을수록 즉각)
    public float extraAngleDeg = 0f;        // 추가 각도 보정(필요시)
    public bool debugLog = false;           // 디버그 로그

    private Rigidbody2D _rb;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        if (visual == null)
        {
            // 자식 자동 탐색(첫 SpriteRenderer 가진 자식)
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr) visual = sr.transform;
            if (visual == null && debugLog)
                Debug.LogWarning("[FaceVelocity2D] visual 미지정 + SpriteRenderer도 못 찾음");
        }
    }

    void FixedUpdate()
    {
        if (visual == null) return;

        Vector2 v = _rb.linearVelocity;
        float sq = v.sqrMagnitude;
        if (sq < (minSpeedToAlign * minSpeedToAlign)) return;

        // 속도→각도(Z), 스프라이트 기본 방향 보정
        float target = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        if (!spriteFacesRight) target -= 90f;  // 위쪽이 기본이면 -90도
        target += extraAngleDeg;

        // 자식(비물리)만 회전 → 물리와 충돌 없음
        float current = visual.eulerAngles.z;
        float newZ = Mathf.LerpAngle(current, target, rotationLerp * Time.fixedDeltaTime);
        visual.rotation = Quaternion.Euler(0f, 0f, newZ);

        if (debugLog) Debug.Log($"[FaceVelocity2D] v={v}, targetZ={target:0.0}, newZ={newZ:0.0}");
    }

    // 발사 시 즉시 방향 맞추고 싶으면 외부에서 호출
    public void SnapNow()
    {
        if (visual == null) return;
        Vector2 v = _rb.linearVelocity;
        if (v.sqrMagnitude < (minSpeedToAlign * minSpeedToAlign)) return;
        float z = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        if (!spriteFacesRight) z -= 90f;
        z += extraAngleDeg;
        visual.rotation = Quaternion.Euler(0f, 0f, z);
    }

    // 에디터에서 속도 벡터 확인(선택)
    void OnDrawGizmosSelected()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody2D>();
        Vector2 v = Application.isPlaying ? _rb.linearVelocity : Vector2.right;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, (Vector2)transform.position + v * 0.2f);
    }
}
