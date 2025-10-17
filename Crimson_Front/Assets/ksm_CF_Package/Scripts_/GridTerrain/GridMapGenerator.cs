using System;
using System.Collections.Generic;
using UnityEngine;

public class GridMapGenerator : MonoBehaviour
{
    [Header("기본 설정")]
    [Min(1)] public int mapWidth = 50;          // 맵의 가로 칸 수
    [Min(1)] public int minHeight = 1;          // 각 열의 최소 높이(칸 수)
    [Min(1)] public int maxHeight = 8;          // 각 열의 최대 높이(칸 수)
    [Min(0.1f)] public float tileSize = 1f;     // 타일 간격(월드 유닛)
    public GameObject tilePrefab;               // 생성할 타일(큐브/스프라이트 등)
    public Transform gridParent;                // 타일들을 담을 부모(없으면 자동 생성)
    public bool clearOnGenerate = true;         // 재생성 시 기존 타일 제거
    public bool autoGenerateOnStart = false;    // 시작 시 자동 생성

    [Header("시드")]
    public bool randomizeSeed = true;           // 매번 무작위 시드
    public int seed = 12345;                    // 고정 시드(재현용)

    [Header("지형 사전 설정")]
    public TerrainPreset preset = TerrainPreset.GentleHills;
    [Tooltip("사전 설정값 대신 수동 파라미터를 쓰고 싶다면 체크 해제")]
    public bool usePresetParams = true;

    [Header("지형 파라미터(사전 설정 또는 수동)")]
    [Range(0.01f, 1.0f)] public float hillFrequency = 0.08f; // 노이즈 주기(작을수록 완만/큰 지형 스케일)
    [Range(0f, 10f)] public float hillAmplitude = 3f;        // 노이즈 진폭(높낮이 변화량)
    [Range(0, 5)] public int smoothingRadius = 1;            // 이동평균 반경(부드럽게)
    [Range(0, 100)] public int plateauChance = 10;           // 평지(plateau) 확률(%)
    [Range(0f, 1f)] public float stepBias = 0.5f;            // 랜덤워크 사용 시 상승/하강 균형(0~1)

    [Header("출력 미세 옵션")]
    public bool centerHorizontally = true;      // 맵을 X=0 기준으로 중앙 정렬
    public bool floorAtYZero = true;            // 최저 타일을 y=0에 맞춤(시각적 정렬)

    System.Random prng;

    public enum TerrainPreset
    {
        Flat,           // 평지 중심
        GentleHills,    // 완만한 언덕
        SteepHills,     // 가파른 언덕
        RandomWalk,     // 난수 보행(플랫+계단형 변화)
        Custom          // 수동
    }

    void Start()
    {
        if (autoGenerateOnStart)
            Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (tilePrefab == null)
        {
            Debug.LogWarning("[GridMapGenerator] tilePrefab이 비어있습니다.");
            return;
        }

        if (gridParent == null)
        {
            var go = new GameObject("GridParent");
            go.transform.SetParent(transform, false);
            gridParent = go.transform;
        }

        if (clearOnGenerate)
            ClearChildren(gridParent);

        InitSeed();

        // 사전 설정을 사용하면 파라미터를 적용
        if (usePresetParams)
            ApplyPreset(preset);

        // 높이 맵 생성
        var heights = BuildHeightMap();

        // 타일 스폰
        SpawnTiles(heights);
    }

    void InitSeed()
    {
        int s = randomizeSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : seed;
        prng = new System.Random(s);
        seed = s; // 실제 사용된 시드를 인스펙터에 남겨 재현 가능
    }

    void ApplyPreset(TerrainPreset p)
    {
        switch (p)
        {
            case TerrainPreset.Flat:
                hillFrequency = 0.03f;
                hillAmplitude = 0.5f;
                smoothingRadius = 2;
                plateauChance = 40;
                stepBias = 0.5f;
                break;

            case TerrainPreset.GentleHills:
                hillFrequency = 0.06f;
                hillAmplitude = 2.5f;
                smoothingRadius = 2;
                plateauChance = 15;
                stepBias = 0.5f;
                break;

            case TerrainPreset.SteepHills:
                hillFrequency = 0.1f;
                hillAmplitude = 5f;
                smoothingRadius = 1;
                plateauChance = 5;
                stepBias = 0.5f;
                break;

            case TerrainPreset.RandomWalk:
                hillFrequency = 0.05f;  // 혼합용(경계 완화)
                hillAmplitude = 1.5f;
                smoothingRadius = 1;
                plateauChance = 20;
                stepBias = 0.5f;        // 0.5면 상승/하강 동일 확률
                break;

            case TerrainPreset.Custom:
            default:
                // 사용자가 수동 설정값 유지
                break;
        }
    }

    int[] BuildHeightMap()
    {
        int[] h = new int[mapWidth];

        // 기본값: 퍼린 노이즈 기반
        for (int x = 0; x < mapWidth; x++)
        {
            float nx = x * hillFrequency;
            float n = Mathf.PerlinNoise(nx, 0f) * 2f - 1f; // [-1,1]
            float raw = Remap(n, -1f, 1f, 0f, 1f) * hillAmplitude;
            int height = Mathf.RoundToInt(Mathf.Lerp(minHeight, maxHeight, Mathf.Clamp01(raw)));
            h[x] = height;
        }

        // RandomWalk 프리셋이면 계단형 변화 섞기
        if (preset == TerrainPreset.RandomWalk)
        {
            int cur = Mathf.Clamp((minHeight + maxHeight) / 2, minHeight, maxHeight);
            for (int x = 0; x < mapWidth; x++)
            {
                // plateauChance에 따라 평지 유지
                bool keep = prng.Next(0, 100) < plateauChance;
                if (!keep)
                {
                    float r = (float)prng.NextDouble();
                    if (r < stepBias) cur++;
                    else cur--;
                }

                cur = Mathf.Clamp(cur, minHeight, maxHeight);
                // 기존 퍼린 값과 혼합(경계 연화)
                h[x] = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(h[x], cur, 0.6f)), minHeight, maxHeight);
            }
        }

        // 간단한 이동평균 스무딩
        if (smoothingRadius > 0)
            h = Smooth(h, smoothingRadius);

        // 안전 클램프
        for (int i = 0; i < h.Length; i++)
            h[i] = Mathf.Clamp(h[i], minHeight, maxHeight);

        return h;
    }

    int[] Smooth(int[] src, int radius)
    {
        int[] dst = new int[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            int from = Mathf.Max(0, i - radius);
            int to = Mathf.Min(src.Length - 1, i + radius);
            int sum = 0;
            int cnt = 0;
            for (int j = from; j <= to; j++)
            {
                sum += src[j];
                cnt++;
            }
            dst[i] = Mathf.RoundToInt((float)sum / cnt);
        }
        return dst;
    }

    void SpawnTiles(int[] heights)
    {
        // x 기준 위치 계산(중앙 정렬 여부)
        float xOffset = 0f;
        if (centerHorizontally)
            xOffset = -((mapWidth - 1) * tileSize) * 0.5f;

        // y 기준 바닥 정렬 여부
        float baseY = floorAtYZero ? 0f : transform.position.y;

        for (int x = 0; x < heights.Length; x++)
        {
            int h = heights[x];
            for (int y = 0; y < h; y++)
            {
                Vector3 pos = new Vector3(
                    transform.position.x + x * tileSize + xOffset,
                    baseY + y * tileSize,
                    transform.position.z
                );

                var tile = Instantiate(tilePrefab, pos, Quaternion.identity, gridParent);
                tile.name = $"Tile_{x}_{y}";
            }
        }
    }

    void ClearChildren(Transform parent)
    {
        var toDestroy = new List<GameObject>();
        foreach (Transform t in parent)
            toDestroy.Add(t.gameObject);
#if UNITY_EDITOR
        // 에디터에서도 즉시 정리되도록
        for (int i = 0; i < toDestroy.Count; i++)
            DestroyImmediate(toDestroy[i]);
#else
        for (int i = 0; i < toDestroy.Count; i++)
            Destroy(toDestroy[i]);
#endif
    }

    float Remap(float v, float inMin, float inMax, float outMin, float outMax)
    {
        return outMin + (v - inMin) / (inMax - inMin) * (outMax - outMin);
    }
}
