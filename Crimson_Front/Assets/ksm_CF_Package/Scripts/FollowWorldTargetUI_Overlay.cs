using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class FollowWorldTargetUI_Overlay : MonoBehaviour
{
    public Transform target;                     // World-space transform to follow
    public Vector3 worldOffset = new Vector3(0f, 0.8f, 0f);
    public RectTransform canvasRect;             // Root canvas RectTransform
    public Camera worldCamera;                   // Camera used for world-to-screen projection
    public RectTransform self;                   // RectTransform of this UI element
    public Vector2 screenOffset = new Vector2(0f, 40f);
    public bool clampToCanvas = true;

    private Canvas rootCanvas;

    private void Awake()
    {
        CacheReferences();
    }

    private void Reset()
    {
        CacheReferences();
    }

    private void CacheReferences()
    {
        if (!self)
        {
            self = transform as RectTransform;
        }

        if (!worldCamera)
        {
            worldCamera = Camera.main;
        }

        if (!canvasRect || !rootCanvas)
        {
            var canvas = GetComponentInParent<Canvas>();
            rootCanvas = canvas ? canvas.rootCanvas : null;
            if (rootCanvas)
            {
                canvasRect = rootCanvas.transform as RectTransform;
            }
        }
    }

    private void LateUpdate()
    {
        if (!target)
        {
            if (self && self.gameObject.activeSelf)
            {
                self.gameObject.SetActive(false);
            }
            return;
        }

        if (!self || !canvasRect || !rootCanvas)
        {
            CacheReferences();
            if (!self || !canvasRect || !rootCanvas)
            {
                return;
            }
        }

        if (!worldCamera)
        {
            worldCamera = Camera.main;
            if (!worldCamera)
            {
                return;
            }
        }

        Vector3 screenPoint = worldCamera.WorldToScreenPoint(target.position + worldOffset);

        bool behind = screenPoint.z < 0f;
        self.gameObject.SetActive(!behind);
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
