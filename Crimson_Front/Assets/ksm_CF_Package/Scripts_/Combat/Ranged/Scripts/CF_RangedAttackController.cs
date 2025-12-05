using UnityEngine;

public class CF_RangedAttackController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] CF_TrajectoryPreview preview;

    public CF_TrajectoryPreview Preview => preview;

    [SerializeField] Transform muzzle;          // 발사 위치
    [SerializeField] GameObject projectilePrefab;

    [Header("Ballistics")]
    [SerializeField] float speed = 12f;        // 초기 속도(가속)
    [SerializeField] float gravityScale = 1f;
    [SerializeField] float minDeg = 5f, maxDeg = 80f;

    float currentDeg = 45f;

    float lastPreviewDeg = float.NaN;
    Vector3 lastPreviewOrigin;
    int lastPreviewFacing = int.MinValue;
    bool previewDirty = true;
    bool previewEnabled;

    public void SetAngleDeg(float deg)
    {
        Debug.Log($"[SetAngleDeg] {deg}");
        currentDeg = Mathf.Clamp(deg, minDeg, maxDeg);
        previewDirty = true;
        RefreshPreview();
    }

    public void SetPreviewEnabled(bool enabled)
    {
        if (previewEnabled == enabled)
        {
            if (enabled && preview != null && !preview.gameObject.activeSelf)
                RefreshPreview(); // 꺼져있으면 다시 켜줌
            return;
        }

        previewEnabled = enabled;

        if (previewEnabled)
        {
            // 프리뷰를 켤 때, 상태를 초기화하여 다음 프레임에 무조건 갱신되도록 함
            previewDirty = true;
            lastPreviewDeg = float.NaN;
            RefreshPreview();
        }
        else
        {
            preview?.Hide();
        }
    }

    void LateUpdate()
    {
        RefreshPreview();
    }

    void RefreshPreview()
    {
        if (!previewEnabled || preview == null || muzzle == null)
            return;

        Vector3 origin = muzzle.position;
        int facing = transform.localScale.x >= 0 ? 1 : -1;

        // // '첫 프레임 강제 갱신' 플래그: lastPreviewDeg가 NaN이면 아직 그린 적 없음
        // bool firstDraw = float.IsNaN(lastPreviewDeg);

        // // 허용오차(원하는 값으로 조절)
        // const float ORIGIN_EPS_SQR = 1e-8f;  // 위치 비교 (제곱 거리)
        // const float DEG_EPS = 0.01f;         // 각도 비교 (도 단위)

        // if (!previewDirty && !firstDraw)
        // {
        //     bool degSame    = Mathf.Abs(currentDeg - lastPreviewDeg) < DEG_EPS; 
        //     bool facingSame = (facing == lastPreviewFacing);
        //     bool originSame = (origin - lastPreviewOrigin).sqrMagnitude < ORIGIN_EPS_SQR;

        //     if (degSame && facingSame && originSame)
        //         return;
        // }

        if (!preview.gameObject.activeSelf)
            preview.gameObject.SetActive(true);

        var v0 = DirFromDeg(currentDeg) * speed;
        // Debug.Log($"[Preview] deg={currentDeg:F1}, origin={origin}, v0={DirFromDeg(currentDeg)*speed}, enabled={previewEnabled}");
        preview.Draw(origin, v0, gravityScale);

        previewDirty = false;
        lastPreviewDeg = currentDeg;
        lastPreviewFacing = facing;
        lastPreviewOrigin = origin;
    }

    public void Fire(float multiplier)
    {
        if (projectilePrefab == null || muzzle == null) return;
        var go = Instantiate(projectilePrefab, muzzle.position, Quaternion.identity);
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = gravityScale;
            rb.linearVelocity = DirFromDeg(currentDeg) * (speed * multiplier);
        }
        // TODO: 발사체에 공격력/이펙트 주입
        var proj = go.GetComponent<ArrowProjectile>();
        if (proj != null)
        {
            proj.SetDamageMultiplier(multiplier); // 파워를 피해량에도 반영
        }
    }

    Vector2 DirFromDeg(float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        // X-스케일 기준으로 좌우 방향 반영
        float xSign = transform.localScale.x >= 0 ? 1f : -1f;
        return new Vector2(Mathf.Cos(rad) * xSign, Mathf.Sin(rad));
    }
}
