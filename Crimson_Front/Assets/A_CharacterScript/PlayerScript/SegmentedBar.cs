// Assets/SharedUI/SegmentedBar.cs
using UnityEngine;
using UnityEngine.UI;

// 현재 미사용 수정안함

public class SegmentedBar : MonoBehaviour
{
    [Header("세그먼트 생성(선택)")]
    public RectTransform segmentContainer; // 세그먼트들을 넣을 부모
    public Image segmentPrefab;            // 단색 이미지 프리팹
    public int segmentCount = 12;
    public Color[] segmentColors;          // 예: [초록, 노랑, 빨강, …] 길이 부족하면 반복

    [Header("인디케이터")]
    public RectTransform indicator;        // 이동하는 작은 바/화살표
    public float padding = 4f;             // 좌우 여백(픽셀)

    // 0~1 위치 (외부 제어용)
    public float Indicator01 { get; private set; } = 0.5f;

    void Start()
    {
        if (segmentContainer && segmentPrefab && segmentCount > 0)
        {
            BuildSegments();
        }
        SetIndicator01(Indicator01); // 초기 위치
    }

    public void SetIndicator01(float t01)
    {
        Indicator01 = Mathf.Clamp01(t01);

        if (!indicator || !segmentContainer) return;

        var width = segmentContainer.rect.width;
        float x = Mathf.Lerp(padding, width - padding, Indicator01);
        var pos = indicator.anchoredPosition;
        pos.x = x - width * 0.5f; // 부모 중심 기준
        indicator.anchoredPosition = pos;
    }

    void BuildSegments()
    {
        // 기존 자식 제거
        for (int i = segmentContainer.childCount - 1; i >= 0; --i)
            Destroy(segmentContainer.GetChild(i).gameObject);

        float w = segmentContainer.rect.width;
        float h = segmentContainer.rect.height;
        float segW = Mathf.Max(1f, (w - padding * 2f) / segmentCount);

        for (int i = 0; i < segmentCount; i++)
        {
            var img = Instantiate(segmentPrefab, segmentContainer);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot     = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(segW - 1f, h); // 1px 간격
            rt.anchoredPosition = new Vector2(padding + i * segW, 0f);

            if (segmentColors != null && segmentColors.Length > 0)
                img.color = segmentColors[i % segmentColors.Length];
        }
    }
}
