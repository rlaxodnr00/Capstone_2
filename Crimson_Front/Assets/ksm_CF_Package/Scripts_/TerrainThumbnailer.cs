using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 지정된 게임 오브젝트 그룹(지형 등)의 썸네일 이미지를 생성합니다.
/// 씬에 있는 지형의 경계를 계산하여 카메라로 캡처한 후 PNG 파일로 저장합니다.
/// </summary>
public class TerrainThumbnailer : MonoBehaviour
{
    [Header("대상 설정")]
    [Tooltip("썸네일을 생성할 지형 오브젝트들이 포함된 부모 트랜스폼입니다.")]
    public Transform targetParent;

    [Header("출력 설정")]
    [Tooltip("생성될 썸네일의 해상도입니다.")]
    public Vector2Int outputSize = new Vector2Int(256, 256);

    [Tooltip("파일이 저장될 Assets 폴더 내의 상대 경로입니다.")]
    public string outputPath = "Thumbnails";

    [Tooltip("저장될 파일의 이름입니다 (확장자 제외).")]
    public string outputFilename = "terrain_thumbnail";

    [Header("카메라 설정")]
    [Tooltip("캡처에 사용할 카메라입니다. 비어있으면 임시 카메라를 생성합니다.")]
    public Camera thumbnailCamera;

    [Tooltip("캡처 영역 주변에 추가할 여백입니다.")]
    public float padding = 1.0f;

    [Tooltip("카메라의 배경색입니다.")]
    public Color cameraBackgroundColor = Color.clear;

    /// <summary>
    /// 인스펙터의 컨텍스트 메뉴를 통해 썸네일 생성을 시작합니다.
    /// </summary>
    [ContextMenu("지형 썸네일 생성 (Generate Terrain Thumbnail)")]
    public void CaptureThumbnail()
    {
#if UNITY_EDITOR
        // 런타임에서도 호출 가능한 캡처 로직을 실행하고, 결과를 파일로 저장합니다.
        Texture2D thumbnail = Capture(targetParent, outputSize, padding, cameraBackgroundColor, thumbnailCamera);
        if (thumbnail == null) return;

        SaveTextureToFile(thumbnail);

        // Texture2D 객체는 더 이상 필요 없으므로 파괴합니다.
        DestroyImmediate(thumbnail);
#else
        Debug.LogWarning("썸네일 생성은 에디터 모드에서만 가능합니다.");
#endif
    }

    /// <summary>
    /// 지정된 대상을 캡처하여 Texture2D 썸네일을 생성하고 반환합니다. (런타임 호출 가능)
    /// </summary>
    /// <param name="target">썸네일로 만들 오브젝트들의 부모 트랜스폼</param>
    /// <param name="size">결과 이미지의 해상도</param>
    /// <param name="camPadding">이미지 주변의 여백</param>
    /// <param name="bgColor">배경색</param>
    /// <param name="captureCam">사용할 카메라 (null이면 임시 생성)</param>
    /// <returns>생성된 Texture2D 썸네일. 실패 시 null.</returns>
    public static Texture2D Capture(Transform target, Vector2Int size, float camPadding, Color bgColor, Camera captureCam = null)
    {
        if (target == null)
        {
            Debug.LogError("[TerrainThumbnailer] Target이 설정되지 않았습니다.");
            return null;
        }

        // 1. 캡처 영역 계산
        Bounds bounds = CalculateBounds(target.gameObject);
        if (bounds.size == Vector3.zero)
        {
            Debug.LogWarning("[TerrainThumbnailer] Target 아래에 렌더링할 오브젝트가 없습니다.");
            return null;
        }

        // 2. 카메라 준비
        Camera cam = captureCam;
        bool isTemporaryCamera = false;
        if (cam == null)
        {
            GameObject camGo = new GameObject("ThumbnailerCam_Runtime");
            cam = camGo.AddComponent<Camera>();
            isTemporaryCamera = true;
        }

        // 3. 카메라 위치 및 프로젝션 설정
        SetupCamera(cam, bounds, size, camPadding, bgColor);

        // 4. RenderTexture에 렌더링
        RenderTexture rt = RenderTexture.GetTemporary(size.x, size.y, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();

        // 5. Texture2D로 변환
        Texture2D thumbnail = new Texture2D(rt.width, rt.height, TextureFormat.ARGB32, false);
        RenderTexture.active = rt;
        thumbnail.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        thumbnail.Apply();
        RenderTexture.active = null;

        // 6. 정리
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        if (isTemporaryCamera)
        {
            // 런타임에서는 Destroy, 에디터에서는 DestroyImmediate 사용
            if (Application.isPlaying)
                Destroy(cam.gameObject);
            else
                DestroyImmediate(cam.gameObject);
        }

        return thumbnail;
    }

    private static Bounds CalculateBounds(GameObject parent)
    {
        Renderer[] renderers = parent.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(parent.transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds;
    }

    private static void SetupCamera(Camera cam, Bounds bounds, Vector2Int outputSize, float padding, Color backgroundColor)
    {
        cam.orthographic = true;
        cam.transform.position = bounds.center + new Vector3(0, 0, -10); // Z축은 뒤로
        cam.transform.rotation = Quaternion.identity;

        // 영역에 맞게 카메라 크기 조절
        float screenAspect = (float)outputSize.x / Mathf.Max(1, outputSize.y);
        float boundsAspect = bounds.size.y > 0 ? bounds.size.x / bounds.size.y : 1f;

        if (screenAspect >= boundsAspect)
        {
            cam.orthographicSize = (bounds.size.y / 2f) + padding;
        }
        else
        {
            float newSize = (bounds.size.x / 2f) + padding;
            cam.orthographicSize = newSize / screenAspect;
        }
        cam.orthographicSize = Mathf.Max(cam.orthographicSize, 0.1f); // 크기가 0이 되는 것을 방지

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = backgroundColor;
    }

    private void SaveTextureToFile(Texture2D texture)
    {
#if UNITY_EDITOR
        byte[] bytes = texture.EncodeToPNG();
        string dirPath = Path.Combine(Application.dataPath, outputPath);

        if (!Directory.Exists(dirPath))
        {
            Directory.CreateDirectory(dirPath);
        }

        string filePath = Path.Combine(dirPath, $"{outputFilename}.png");
        File.WriteAllBytes(filePath, bytes);

        Debug.Log($"썸네일이 저장되었습니다: {filePath.Replace(Application.dataPath, "Assets")}");

        // 에디터에서 파일을 즉시 인식하도록 AssetDatabase를 새로고침합니다.
        AssetDatabase.Refresh();
#endif
    }
}