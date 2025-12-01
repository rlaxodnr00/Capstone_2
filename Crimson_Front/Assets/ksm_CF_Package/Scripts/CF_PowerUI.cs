using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CFPowerUI : MonoBehaviour
{
    [Header("필수 레퍼런스")]
    public RectTransform track;   // 트랙(부모)
    public RectTransform marker;  // 표시 마커
    [Tooltip("마커 왕복 속도. 높을수록 빠르게 움직임.")]
    public float speed = 1.5f;

    [Header("판정 세그먼트")]
    [Tooltip("판정 정의 목록. 최소 폭/가중치를 이용해 전체 0~1 구간에 무작위 배치합니다.")]
    public List<SegmentDefinition> segmentDefinitions = new();
    [Tooltip("세그먼트 최소 폭 기본값(정의에 명시 없을 때 사용).")]
    public float defaultMinWidthRatio = 0.08f;
    [Tooltip("최소/최대 타일 수(랜덤). 타일 하나의 폭은 1 / tileCount 입니다.")]
    public Vector2Int tileCountRange = new Vector2Int(6, 12);
    [Tooltip("세그먼트를 시각화할 부모(선택). 트랙과 같은 RectTransform 좌표계를 사용하세요.")]
    public RectTransform segmentParent;
    [Tooltip("세그먼트 렌더용 이미지 템플릿(비활성 상태로 두세요). 선택 사항.")]
    public Image segmentTemplate;

    [Header("판정 결과 UI")]
    public TextMeshProUGUI resultText;
    [Tooltip("판정 텍스트가 유지되는 시간(초).")]
    public float resultDisplaySeconds = 1.2f;
    [Header("판정 텍스트 위치/추적")]
    public ResultTextFollower resultFollower;
    public Vector3 resultWorldOffset = new Vector3(0f, 1.5f, 0f);
    public Vector2 resultScreenOffset = new Vector2(0f, 40f);

    float t; // 0..1
    bool barVisible = true;
    Transform currentTarget;
    readonly List<SegmentInstance> segments = new();
    readonly List<Image> segmentVisualPool = new();
    Coroutine resultRoutine;

    void Update()
    {
        if (!barVisible) return;
        if (track == null || marker == null) return;

        // 1) 0..1 반복 값
        t = Mathf.PingPong(Time.unscaledTime * speed, 1f);

        // 2) 트랙의 가로 길이/마커 반폭 계산
        float trackW = track.rect.width;
        float halfTrack = trackW * 0.5f;
        float halfMarker = marker.rect.width * 0.5f;

        // 3) 이동 가능한 범위(양끝에서 마커 반폭만큼 안쪽)
        float minX = -halfTrack + halfMarker;
        float maxX = halfTrack - halfMarker;

        // 4) 보간으로 위치 적용
        float x = Mathf.Lerp(minX, maxX, t);
        marker.anchoredPosition = new Vector2(x, marker.anchoredPosition.y);
    }

    void OnEnable()
    {
        RefreshSegments();
        HideResultImmediate();
    }

    public void SetTarget(Transform target)
    {
        currentTarget = target;
        if (resultFollower != null)
        {
            resultFollower.SetTarget(target);
            resultFollower.worldOffset = resultWorldOffset;
            resultFollower.screenOffset = resultScreenOffset;
        }
    }

    /// <summary>현재 마커 위치를 기반으로 판정/배율을 반환합니다.</summary>
    public JudgmentResult SampleJudgment()
    {
        var result = new JudgmentResult
        {
            normalizedPosition = GetNormalizedMarkerPosition(),
            label = "Default",
            multiplier = 1f,
            color = Color.white
        };

        if (segments.Count == 0)
        {
            // 기존 중앙-가장자리 배율 로직(세그먼트 미사용 시)
            float d = Mathf.Abs(result.normalizedPosition - 0.5f) / 0.5f; // 0(center)~1(edge)
            result.multiplier = Mathf.Lerp(1f, 0.5f, d);
            if (result.multiplier >= 0.9f) { result.label = "Perfect"; result.color = Color.yellow; }
            else if (result.multiplier >= 0.75f) { result.label = "Good"; result.color = Color.green; }
            else { result.label = "Bad"; result.color = Color.red; }
            return result;
        }

        foreach (var s in segments)
        {
            if (result.normalizedPosition < s.start || result.normalizedPosition > s.end) continue;
            result.label = string.IsNullOrWhiteSpace(s.def.label) ? "Judge" : s.def.label;
            result.multiplier = Mathf.Max(0.01f, s.def.multiplier);
            result.color = s.def.color == default ? Color.white : s.def.color;
            return result;
        }

        // 예외: 범위를 벗어나면 마지막 세그먼트로 처리
        var last = segments[segments.Count - 1];
        result.label = string.IsNullOrWhiteSpace(last.def.label) ? "Judge" : last.def.label;
        result.multiplier = Mathf.Max(0.01f, last.def.multiplier);
        result.color = last.def.color == default ? Color.white : last.def.color;
        return result;
    }

    /// <summary>기존 API 호환: 배율만 반환.</summary>
    public float SampleMultiplier() => SampleJudgment().multiplier;

    /// <summary>세그먼트를 새로 섞어 배치하고, 비주얼을 재구성합니다.</summary>
    public void RefreshSegments()
    {
        BuildSegments();
        BuildSegmentVisuals();
    }

    /// <summary>바(게이지) 비주얼만 숨깁니다. 결과 텍스트는 유지됩니다.</summary>
    public void HideBarVisuals()
    {
        barVisible = false;
        // 트랙은 활성 상태를 유지하고 그래픽만 끄면 자식 텍스트가 사라지지 않습니다.
        if (track != null)
        {
            var img = track.GetComponent<Image>();
            if (img != null) img.enabled = false;
        }
        if (marker != null) marker.gameObject.SetActive(false);
        if (segmentParent != null) segmentParent.gameObject.SetActive(false);
    }

    /// <summary>바(게이지) 비주얼을 다시 보이게 합니다.</summary>
    public void ShowBarVisuals()
    {
        barVisible = true;
        if (track != null)
        {
            var img = track.GetComponent<Image>();
            if (img != null) img.enabled = true;
            track.gameObject.SetActive(true);
        }
        if (marker != null) marker.gameObject.SetActive(true);
        if (segmentParent != null) segmentParent.gameObject.SetActive(true);
    }

    /// <summary>판정 결과 텍스트를 표시.</summary>
    public void ShowResult(JudgmentResult result)
    {
        if (resultText == null) return;

        if (resultRoutine != null) StopCoroutine(resultRoutine);
        EnsureResultTextUpright();
        resultRoutine = StartCoroutine(Co_ShowResult(result));
    }

    public void HideResultImmediate()
    {
        if (resultRoutine != null) StopCoroutine(resultRoutine);
        if (resultText != null) resultText.gameObject.SetActive(false);
    }

    IEnumerator Co_ShowResult(JudgmentResult result)
    {
        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
            resultText.text = result.label;
            resultText.color = result.color;

            var timed = resultText.GetComponent<TimedDeactivate>();
            if (timed != null)
            {
                timed.Restart(resultDisplaySeconds);
            }

            // 추적 위치 갱신
            if (resultFollower != null)
            {
                if (currentTarget != null) resultFollower.SetTarget(currentTarget);
                resultFollower.worldOffset = resultWorldOffset;
                resultFollower.screenOffset = resultScreenOffset;
            }
        }
        yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, resultDisplaySeconds));
        if (resultText != null) resultText.gameObject.SetActive(false);
    }

    void EnsureResultTextUpright()
    {
        if (resultText == null) return;
        var rt = resultText.rectTransform;
        float parentSign = rt.parent != null ? Mathf.Sign(rt.parent.lossyScale.x) : 1f;
        float baseX = Mathf.Abs(rt.localScale.x);
        rt.localScale = new Vector3(parentSign < 0f ? -baseX : baseX, rt.localScale.y, rt.localScale.z);
    }

    // --- 내부 유틸 ---

    float GetNormalizedMarkerPosition()
    {
        if (track == null || marker == null) return 0.5f;

        float trackW = track.rect.width;
        float halfTrack = trackW * 0.5f;
        float halfMarker = marker.rect.width * 0.5f;
        float minX = -halfTrack + halfMarker;
        float maxX = halfTrack - halfMarker;
        return Mathf.InverseLerp(minX, maxX, marker.anchoredPosition.x);
    }

    void BuildSegments()
    {
        segments.Clear();
        if (segmentDefinitions == null || segmentDefinitions.Count == 0) return;

        // 타일 수 결정 (랜덤)
        int minTile = Mathf.Max(1, tileCountRange.x);
        int maxTileFromWidth = Mathf.Max(1, Mathf.FloorToInt(1f / Mathf.Max(0.0001f, defaultMinWidthRatio)));
        int maxTile = Mathf.Max(minTile, Mathf.Min(tileCountRange.y, maxTileFromWidth));
        int tileCount = Random.Range(minTile, maxTile + 1);
        float tileWidth = 1f / tileCount;

        // 비중 기반 목표 타일 수 산출
        float weightSum = 0f;
        foreach (var def in segmentDefinitions) weightSum += Mathf.Max(0.01f, def.weight);

        var desiredTiles = new List<int>(segmentDefinitions.Count);
        var remainders = new List<float>(segmentDefinitions.Count);
        int assigned = 0;
        for (int i = 0; i < segmentDefinitions.Count; i++)
        {
            float w = Mathf.Max(0.01f, segmentDefinitions[i].weight);
            float exact = (w / weightSum) * tileCount;
            int baseCount = Mathf.FloorToInt(exact);
            desiredTiles.Add(baseCount);
            remainders.Add(exact - baseCount);
            assigned += baseCount;
        }
        // 남은 타일을 소수점 큰 순서로 배분
        int remaining = tileCount - assigned;
        while (remaining > 0)
        {
            int bestIndex = 0;
            float bestRem = -1f;
            for (int i = 0; i < remainders.Count; i++)
            {
                if (remainders[i] > bestRem)
                {
                    bestRem = remainders[i];
                    bestIndex = i;
                }
            }
            desiredTiles[bestIndex] += 1;
            remainders[bestIndex] = 0f;
            remaining--;
        }

        // 타일 순서를 무작위로 섞으면서 채움
        var bag = new List<int>();
        for (int i = 0; i < desiredTiles.Count; i++)
        {
            for (int c = 0; c < desiredTiles[i]; c++) bag.Add(i);
        }
        // 안전장치
        if (bag.Count == 0) bag.Add(0);
        Shuffle(bag);

        float cursor = 0f;
        foreach (int defIndex in bag)
        {
            var def = segmentDefinitions[Mathf.Clamp(defIndex, 0, segmentDefinitions.Count - 1)];
            float start = cursor;
            float end = Mathf.Min(1f, cursor + tileWidth);
            segments.Add(new SegmentInstance(def, start, end));
            cursor = end;
        }

        // 마지막 세그먼트를 1에 정렬
        if (segments.Count > 0)
        {
            var last = segments[segments.Count - 1];
            last.end = 1f;
            segments[segments.Count - 1] = last;
        }
    }

    void BuildSegmentVisuals()
    {
        if (segmentParent == null || segmentTemplate == null || track == null) return;

        if (segmentTemplate.gameObject.activeSelf) segmentTemplate.gameObject.SetActive(false);

        while (segmentVisualPool.Count < segments.Count)
        {
            var img = Instantiate(segmentTemplate, segmentParent);
            segmentVisualPool.Add(img);
        }

        float trackW = track.rect.width;
        float height = segmentTemplate.rectTransform.sizeDelta.y;

        for (int i = 0; i < segmentVisualPool.Count; i++)
        {
            var img = segmentVisualPool[i];
            if (i >= segments.Count)
            {
                img.gameObject.SetActive(false);
                continue;
            }

            var seg = segments[i];
            float width = (seg.end - seg.start) * trackW;
            float centerX = (seg.start + seg.end) * 0.5f * trackW - (trackW * 0.5f);

            img.rectTransform.sizeDelta = new Vector2(width, height);
            img.rectTransform.anchoredPosition = new Vector2(centerX, 0f);
            img.color = seg.def.color == default ? Color.white : seg.def.color;
            img.gameObject.SetActive(true);
        }
    }

    // --- 데이터 구조 ---

    [System.Serializable]
    public struct SegmentDefinition
    {
        public string label;
        [Range(0.01f, 2f)] public float multiplier;
        [Range(0f, 1f)] public float minWidthRatio;
        [Range(0.01f, 5f)] public float weight;
        public Color color;
    }

    public struct JudgmentResult
    {
        public string label;
        public float multiplier;
        public float normalizedPosition;
        public Color color;
    }

    struct SegmentInstance
    {
        public SegmentDefinition def;
        public float start;
        public float end;

        public SegmentInstance(SegmentDefinition def, float start, float end)
        {
            this.def = def;
            this.start = start;
            this.end = end;
        }
    }

    // Fisher–Yates 셔플
    static void Shuffle<T>(IList<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int j = Random.Range(i, list.Count);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
