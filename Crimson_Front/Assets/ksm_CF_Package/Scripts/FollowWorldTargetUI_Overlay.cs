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
    public bool followTargetDirection = true;    // [요청사항] 타겟의 방향(localScale.x)을 따라 UI를 뒤집을지 여부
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

        // [문제 해결] 위치를 먼저 계산한 후, 방향을 설정해야 올바르게 적용됩니다.
        if (followTargetDirection)
        {
            // 캐릭터의 localScale.x가 오른쪽일 때 -1, 왼쪽일 때 1이므로,
            // UI에 적용할 때는 반대로 뒤집어주어야 올바른 방향을 보게 됩니다.
            float characterDirection = Mathf.Sign(target.localScale.x) * -1f;
            self.localScale = new Vector3(characterDirection, 1f, 1f);
        }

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
