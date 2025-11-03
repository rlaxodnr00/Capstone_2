using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class WindOverlay : MonoBehaviour
{
    [Header("Screen Fit")]
    public Camera targetCamera;                    // null이면 mainCamera
    public float extraMargin = 0.5f;               // 화면 밖 여유

    [Header("Scroll")]
    public Vector2 windDirection = new Vector2(1f, 0f); // 오른쪽=+X, 위=+Y
    public float scrollSpeed = 0.1f;               // 초당 UV 이동량
    public Vector2 tiling = new Vector2(2f, 2f);   // 화면 내 반복 빈도(클수록 패턴 작아짐)

    [Header("Sorting")]
    public string sortingLayerName = "Default";
    public int orderInLayer = -10;                 // 지형보다 뒤에 두고 싶다면 지형보다 작은 값

    [Header("Opacity/Color")]
    [Range(0f,1f)] public float opacity = 0.35f;   // 전체 투명도
    public Color tint = Color.white;

    // 내부
    SpriteRenderer _sr;
    MaterialPropertyBlock _mpb;
    Vector2 _uvOffset;

    void OnEnable()
    {
        _sr = GetComponent<SpriteRenderer>();
        if (targetCamera == null) targetCamera = Camera.main;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        ApplySorting();
        FitToScreen();
        ApplyStaticMaterialProps();
    }

    void Update()
    {
        if (targetCamera == null) return;

        // 카메라 따라다니며 화면을 항상 덮기
        transform.position = new Vector3(targetCamera.transform.position.x,
                                         targetCamera.transform.position.y,
                                         transform.position.z);

        // 바람 방향으로 UV 스크롤
        Vector2 dir = windDirection.sqrMagnitude > 0 ? windDirection.normalized : Vector2.zero;
        _uvOffset += -dir * scrollSpeed * Time.deltaTime;

        _sr.GetPropertyBlock(_mpb);
        _mpb.SetVector("_Offset", new Vector4(_uvOffset.x, _uvOffset.y, 0, 0));
        _sr.SetPropertyBlock(_mpb);
    }

    void OnValidate()
    {
        if (_sr == null) _sr = GetComponent<SpriteRenderer>();
        ApplySorting();
        FitToScreen();
        ApplyStaticMaterialProps();
    }

    void ApplySorting()
    {
        _sr.sortingLayerName = sortingLayerName;
        _sr.sortingOrder = orderInLayer;
    }

    void ApplyStaticMaterialProps()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _sr.GetPropertyBlock(_mpb);
        _mpb.SetColor("_Color", tint);
        _mpb.SetFloat("_Opacity", opacity);
        _mpb.SetVector("_Tiling", new Vector4(Mathf.Max(0.0001f, tiling.x),
                                              Mathf.Max(0.0001f, tiling.y), 0, 0));
        _sr.SetPropertyBlock(_mpb);
    }

    void FitToScreen()
    {
        if (_sr.sprite == null || targetCamera == null || !targetCamera.orthographic) return;

        var spriteSize = _sr.sprite.bounds.size; // 월드 단위
        float camHeight = targetCamera.orthographicSize * 2f;
        float camWidth  = camHeight * targetCamera.aspect;

        float scaleX = (camWidth  + extraMargin) / Mathf.Max(0.0001f, spriteSize.x);
        float scaleY = (camHeight + extraMargin) / Mathf.Max(0.0001f, spriteSize.y);

        transform.localScale = new Vector3(scaleX, scaleY, 1f);
    }
}
