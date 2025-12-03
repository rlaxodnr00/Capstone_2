using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Transform(target)을 따라가며 화면 위치를 업데이트합니다.
/// 부모 뒤집힘과 관계없이 텍스트가 정방향을 유지하도록 localScale.x를 양수로 고정합니다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ResultTextFollower : MonoBehaviour
{
    public Transform target;
    public Vector3 worldOffset = new Vector3(0f, 1.5f, 0f);
    public Vector2 screenOffset = new Vector2(0f, 40f);
    public RectTransform canvasRect;
    public Camera worldCamera;
    public bool clampToCanvas = true;

    RectTransform self;
    Canvas rootCanvas;

    void Awake()
    {
        self = transform as RectTransform;
        CacheCanvas();
    }

    void Reset()
    {
        self = transform as RectTransform;
        CacheCanvas();
    }

    void CacheCanvas()
    {
        if (canvasRect != null && rootCanvas != null) return;
        var canvas = GetComponentInParent<Canvas>();
        rootCanvas = canvas ? canvas.rootCanvas : null;
        if (rootCanvas) canvasRect = rootCanvas.transform as RectTransform;
    }

    public void SetTarget(Transform t)
    {
        target = t;
    }

    void LateUpdate()
    {
        if (!target || !self)
        {
            return;
        }

        if (!canvasRect || !rootCanvas) CacheCanvas();
        if (!worldCamera)
        {
            worldCamera = Camera.main;
            if (!worldCamera) return;
        }

        Vector3 screenPoint = worldCamera.WorldToScreenPoint(target.position + worldOffset);
        bool behind = screenPoint.z < 0f;
        if (behind)
        {
            return;
        }

        Camera canvasCamera = null;
        if (rootCanvas.renderMode == RenderMode.ScreenSpaceCamera || rootCanvas.renderMode == RenderMode.WorldSpace)
        {
            canvasCamera = rootCanvas.worldCamera;
        }

        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out localPoint);
        self.anchoredPosition = localPoint + screenOffset;

        // 텍스트가 뒤집히지 않도록 보정
        float baseX = Mathf.Abs(self.localScale.x);
        self.localScale = new Vector3(baseX, self.localScale.y, self.localScale.z);

        if (!clampToCanvas)
        {
            return;
        }

        Vector2 half = canvasRect.rect.size * 0.5f;
        Vector2 size = self.rect.size;
        Vector2 clamped = self.anchoredPosition;
        clamped.x = Mathf.Clamp(clamped.x, -half.x + size.x * 0.5f, half.x - size.x * 0.5f);
        clamped.y = Mathf.Clamp(clamped.y, -half.y + size.y * 0.5f, half.y - size.y * 0.5f);
        self.anchoredPosition = clamped;
    }
}
