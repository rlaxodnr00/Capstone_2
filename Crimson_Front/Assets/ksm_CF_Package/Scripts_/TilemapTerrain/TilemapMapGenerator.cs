using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(Grid))]
[DisallowMultipleComponent]
public class TilemapMapGenerator : MonoBehaviour
{
    [Header("타일맵 레이어")]
    public Tilemap bodyMap;
    public Tilemap topMap;
    public Tilemap sideMap;

    [Header("사용 타일")]
    public TileBase bodyTile;
    public TileBase topTile;
    public TileBase sideTile;

    [Header("맵 크기")]
    [Min(1)] public int mapWidth = 60;
    [Min(1)] public int minHeight = 2;
    [Min(2)] public int maxHeight = 12;
    public bool fillSolid = true;
    public bool surfaceOnly = false;
    public bool clearOnGenerate = true;

    [Header("대칭 설정")]
    public bool mirrorHorizontally = false;
    public enum MirrorSource { LeftHalfDrives, RightHalfDrives }
    public MirrorSource mirrorSource = MirrorSource.LeftHalfDrives;

    [Header("자동 생성")]
    public bool autoGenerateOnStart = true;
    public bool deferOneFrame = true;

    [Header("시드")]
    public bool randomizeSeed = true;
    public int seed = 12345;

    [Header("노이즈 설정")]
    public int targetWavelength = 14;
    [Range(1, 5)] public int octaves = 3;
    [Min(0.001f)] public float baseFrequency = 0.05f;
    [Range(0.1f, 4f)] public float lacunarity = 2f;
    [Range(0.2f, 1f)] public float persistence = 0.55f;
    [Range(0f, 10f)] public float baseAmplitude = 4.5f;
    public bool ridgeNoise = false;

    [Header("도메인 왜곡")]
    [Range(0f, 2f)] public float warpStrength = 0.6f;
    [Min(0.001f)] public float warpFrequency = 0.09f;

    [Header("경사 제한")]
    [Min(1)] public int maxStepPerColumn = 2;
    [Min(0)] public int minPlateauLen = 2;
    [Min(0)] public int minValleyLen = 2;

    [Header("스무딩")]
    [Range(0, 3)] public int smoothingPasses = 1;
    [Range(1, 4)] public int smoothingRadius = 1;

    [Header("스폰 플랫폼")]
    public bool ensureSpawnPlatforms = true;
    [Min(1)] public int spawnPlatformLength = 6;
    [Min(0)] public int spawnPlatformBlend = 3;
    [Min(1)] public int spawnPlatformHeight = 4;

    [Header("스폰 위치 마커")]
    public GameObject spawnMarkerPrefab;
    [Min(0)] public int spawnMarkersPerPlatform = 0;
    public Transform spawnMarkerParent;
    public float spawnMarkerHeightOffset = 0.5f;
    [Min(0f)] public float spawnMarkerEdgePadding = 0.25f;

    [Header("정렬")]
    public bool centerHorizontally = true;
    public bool floorAtYZero = true;

    private System.Random prng;
    private readonly List<GameObject> spawnMarkerInstances = new List<GameObject>();
    private readonly List<Vector3> spawnMarkerWorldPositions = new List<Vector3>();

    public IReadOnlyList<Vector3> SpawnMarkerWorldPositions => spawnMarkerWorldPositions;

    void Reset()
    {
        var grid = GetComponent<Grid>();
        grid.cellSize = Vector3.one;

        if (!bodyMap) bodyMap = CreateLayer("Tilemap_Body", 0);
        if (!sideMap) sideMap = CreateLayer("Tilemap_Side", 1);
        if (!topMap) topMap = CreateLayer("Tilemap_Top", 2);
    }

    Tilemap CreateLayer(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(transform, false);
        var tilemap = go.GetComponent<Tilemap>();
        var renderer = go.GetComponent<TilemapRenderer>();
        renderer.sortingOrder = sortingOrder; // 그리기 순서를 맞춰 레이어 앞뒤를 정한다.
        return tilemap;
    }

    void Start()
    {
        if (autoGenerateOnStart)
        {
            if (deferOneFrame)
            {
                StartCoroutine(DeferGenerate());
            }
            else
            {
                Generate();
            }
        }
    }

    System.Collections.IEnumerator DeferGenerate()
    {
        yield return null;
        Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (!bodyMap || !topMap || !sideMap)
            Reset();
        if (!bodyMap || !topMap || !sideMap)
        {
            Debug.LogWarning("Tilemap 레이어가 준비되지 않았습니다.");
            return;
        }

        if (clearOnGenerate)
        {
            bodyMap.ClearAllTiles();
            topMap.ClearAllTiles();
            sideMap.ClearAllTiles();
        }

        if (!topTile && !bodyTile && !sideTile)
        {
            Debug.LogWarning("사용할 타일이 지정되지 않았습니다.");
            return;
        }

        InitSeed();

        var heights = BuildHeightMapSmart();

        if (mirrorHorizontally)
            ApplyMirror(heights, mirrorSource);

        if (ensureSpawnPlatforms)
            ApplySpawnPlatforms(heights);

        Paint(heights);
        PlaceSpawnMarkers(heights);

#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    void InitSeed()
    {
        int s = randomizeSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : seed;
        prng = new System.Random(s);
        seed = s;
    }

    int[] BuildHeightMapSmart()
    {
        float offset = (float)prng.NextDouble() * 1000f;
        float[] raw = new float[mapWidth];

        for (int x = 0; x < mapWidth; x++)
        {
            float u = x * baseFrequency;
            float wx = Mathf.PerlinNoise(u * warpFrequency + offset, 17.123f) - 0.5f;
            float wy = Mathf.PerlinNoise(u * warpFrequency + 333.7f, 9.87f) - 0.5f;
            float warped = u + warpStrength * (wx + wy); // 도메인 왜곡으로 좌표를 흔들어 자연스러운 패턴을 만든다.

            float amp = baseAmplitude;
            float freq = 1f;
            float sum = 0f;
            float norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                float n = Mathf.PerlinNoise(warped * freq + offset * 0.123f * (o + 1), 0.5f);
                if (ridgeNoise)
                    n = 1f - Mathf.Abs(n * 2f - 1f);
                sum += n * amp;
                norm += amp;
                amp *= persistence;
                freq *= lacunarity;
            }

            float value = norm > 0f ? sum / norm : 0.5f;
            raw[x] = value;
        }

        if (targetWavelength > 3)
        {
            float k = Mathf.PI * 2f / Mathf.Max(1f, targetWavelength);
            for (int x = 0; x < mapWidth; x++)
            {
                float slow = 0.5f + 0.5f * Mathf.Sin(x * k + offset);
                raw[x] = Mathf.Lerp(raw[x], slow, 0.35f); // 저주파 사인을 섞어 전체 리듬을 맞춘다.
            }
        }

        int[] heights = new int[mapWidth];
        for (int x = 0; x < mapWidth; x++)
        {
            float t = Mathf.Clamp01(raw[x]);
            heights[x] = Mathf.RoundToInt(Mathf.Lerp(minHeight, maxHeight, t));
        }

        for (int x = 1; x < mapWidth; x++)
        {
            int previous = heights[x - 1];
            int delta = Mathf.Clamp(heights[x] - previous, -maxStepPerColumn, maxStepPerColumn);
            heights[x] = Mathf.Clamp(previous + delta, minHeight, maxHeight);
        }

        if (minPlateauLen > 0 || minValleyLen > 0)
            EnforcePlateaus(heights, minPlateauLen, minValleyLen);

        for (int pass = 0; pass < smoothingPasses; pass++)
            heights = Smooth(heights, smoothingRadius);

        for (int i = 0; i < heights.Length; i++)
            heights[i] = Mathf.Clamp(heights[i], minHeight, maxHeight);

        return heights;
    }

    int DetermineSpawnHeight(int[] heights)
    {
        if (heights == null || heights.Length == 0)
            return Mathf.Clamp(spawnPlatformHeight, minHeight, maxHeight);

        int actualMin = int.MaxValue;
        int actualMax = int.MinValue;

        for (int i = 0; i < heights.Length; i++)
        {
            int value = heights[i];
            if (value < actualMin) actualMin = value;
            if (value > actualMax) actualMax = value;
        }

        int desired = Mathf.Clamp(spawnPlatformHeight, minHeight, maxHeight);
        if (actualMin == int.MaxValue || actualMax == int.MinValue)
            return desired;

        if (actualMin == actualMax)
            return Mathf.Clamp(actualMin, minHeight, maxHeight);

        float baseMin = minHeight;
        float baseMax = maxHeight;
        float normalized = baseMax > baseMin ? Mathf.InverseLerp(baseMin, baseMax, desired) : 0.5f;

        int target = Mathf.RoundToInt(Mathf.Lerp(actualMin, actualMax, normalized));
        return Mathf.Clamp(target, actualMin, actualMax);
    }

    void ApplySpawnPlatforms(int[] heights)
    {
        if (heights == null || heights.Length == 0) return;

        int n = heights.Length;
        int platformLen = Mathf.Clamp(spawnPlatformLength, 1, n);
        int target = DetermineSpawnHeight(heights);

        if (platformLen * 2 >= n)
        {
            for (int i = 0; i < n; i++)
                heights[i] = target;
            return;
        }

        int leftEnd = Mathf.Min(platformLen, n);
        int rightStart = Mathf.Max(0, n - platformLen);
        int spaceBetweenPlatforms = Mathf.Max(0, rightStart - leftEnd);
        int blendLen = Mathf.Clamp(spawnPlatformBlend, 0, Mathf.Max(0, spaceBetweenPlatforms - 1));

        var original = (int[])heights.Clone();

        for (int i = 0; i < leftEnd; i++)
            heights[i] = target;
        for (int i = rightStart; i < n; i++)
            heights[i] = target;

        if (spaceBetweenPlatforms <= 0)
            return;

        int leftBoundary = leftEnd;
        if (leftBoundary < rightStart)
            TaperBoundary(leftBoundary, 1, rightStart, target, original, heights, blendLen);

        int rightBoundary = rightStart - 1;
        if (rightBoundary > leftBoundary)
            TaperBoundary(rightBoundary, -1, leftEnd - 1, target, original, heights, blendLen);
    }

    void TaperBoundary(int startIndex, int direction, int limitExclusive, int target, int[] original, int[] heights, int blendLen)
    {
        if (startIndex < 0 || startIndex >= heights.Length)
            return;

        int boundaryHeight = CalculateBoundaryHeight(target, original[startIndex]);
        boundaryHeight = Mathf.Clamp(boundaryHeight, minHeight, maxHeight);
        heights[startIndex] = boundaryHeight;

        int previous = boundaryHeight;
        for (int step = 1; step <= blendLen; step++)
        {
            int idx = startIndex + direction * step;
            if (idx < 0 || idx >= heights.Length)
                break;

            if (direction > 0)
            {
                if (idx >= limitExclusive)
                    break;
            }
            else
            {
                if (idx <= limitExclusive)
                    break;
            }

            int desired = original[idx];
            int next = Mathf.Clamp(desired, previous - 1, previous + 1); // 직전 칸 대비 높이 차이를 1로 제한
            next = Mathf.Clamp(next, minHeight, maxHeight);
            heights[idx] = next;
            previous = next;
        }
    }

    int CalculateBoundaryHeight(int target, int originalValue)
    {
        if (originalValue > target && target < maxHeight)
            return target + 1;
        if (originalValue < target && target > minHeight)
            return target - 1;

        if (target < maxHeight)
            return target + 1;
        if (target > minHeight)
            return target - 1;

        return target;
    }

    void PlaceSpawnMarkers(int[] heights)
    {
        ClearSpawnMarkers();

        if (heights == null || heights.Length == 0)
            return;
        if (!ensureSpawnPlatforms)
            return;

        int n = heights.Length;
        int markersPerPlatform = Mathf.Max(0, spawnMarkersPerPlatform);

        if (markersPerPlatform <= 0)
            return;

        int platformLen = Mathf.Clamp(spawnPlatformLength, 1, n);

        if (platformLen * 2 >= n)
        {
            PlaceMarkersForPlatform(0, n, heights, markersPerPlatform);
            return;
        }

        int leftCount = Mathf.Max(1, Mathf.Min(platformLen, n));
        PlaceMarkersForPlatform(0, leftCount, heights, markersPerPlatform);

        int rightStart = Mathf.Clamp(n - platformLen, 0, Mathf.Max(0, n - 1));
        int rightCount = Mathf.Max(1, n - rightStart);
        PlaceMarkersForPlatform(rightStart, rightCount, heights, markersPerPlatform);
    }

    void ClearSpawnMarkers()
    {
        if (spawnMarkerInstances.Count > 0)
        {
            for (int i = 0; i < spawnMarkerInstances.Count; i++)
            {
                var marker = spawnMarkerInstances[i];
                if (!marker)
                    continue;

                if (Application.isPlaying)
                    Destroy(marker);
                else
                    DestroyImmediate(marker);
            }
            spawnMarkerInstances.Clear();
        }

        spawnMarkerWorldPositions.Clear();
    }

    void PlaceMarkersForPlatform(int startIndex, int cellCount, int[] heights, int markersPerPlatform)
    {
        if (cellCount <= 0 || markersPerPlatform <= 0)
            return;

        float span = Mathf.Max(0f, cellCount - 1);
        float edgePadding = Mathf.Clamp(spawnMarkerEdgePadding, 0f, span * 0.5f);
        float startOffset;
        float step;

        if (markersPerPlatform <= 1)
        {
            startOffset = span * 0.5f;
            step = 0f;
        }
        else
        {
            float availableSpan = span - edgePadding * 2f;
            if (availableSpan <= 0f)
            {
                edgePadding = 0f;
                availableSpan = span;
            }

            startOffset = edgePadding;
            step = availableSpan / (markersPerPlatform - 1);
        }

        AddMarkersForPlatform(startIndex, heights, markersPerPlatform, startOffset, step);
    }

    void AddMarkersForPlatform(int startIndex, int[] heights, int markersPerPlatform, float horizontalStart, float step)
    {
        if (markersPerPlatform <= 0)
            return;

        var grid = GetComponent<Grid>();
        var parent = spawnMarkerParent ? spawnMarkerParent : transform;
        bool hasPrefab = spawnMarkerPrefab != null;
        int xOffset = centerHorizontally ? -(mapWidth - 1) / 2 : 0;
        int baseY = floorAtYZero ? 0 : 0;
        Vector3 cellSize = grid ? grid.cellSize : Vector3.one;
        Vector3 halfCell = new Vector3(cellSize.x * 0.5f, cellSize.y * 0.5f, cellSize.z * 0.5f);

        for (int i = 0; i < markersPerPlatform; i++)
        {
            float localOffset = horizontalStart + i * step;
            float columnF = startIndex + localOffset;
            int column = Mathf.Clamp(Mathf.FloorToInt(columnF), 0, heights.Length - 1);

            int height = Mathf.Clamp(heights[column], minHeight, maxHeight);
            int topY = baseY + height - 1;
            var cell = new Vector3Int(column + xOffset, topY, 0);

            Vector3 cellCenter;
            if (topMap)
                cellCenter = topMap.GetCellCenterWorld(cell);
            else if (grid)
                cellCenter = grid.CellToWorld(cell) + halfCell;
            else
                cellCenter = new Vector3(column + xOffset + 0.5f, topY + 0.5f, 0f);

            float cellWorldWidth = grid ? grid.cellSize.x : 1f;
            float fractional = columnF - Mathf.Floor(columnF);
            Vector3 worldPos = cellCenter + new Vector3((fractional - 0.5f) * cellWorldWidth, spawnMarkerHeightOffset, 0f);
            spawnMarkerWorldPositions.Add(worldPos);

            if (hasPrefab)
            {
                var marker = Instantiate(spawnMarkerPrefab, worldPos, Quaternion.identity, parent);
                spawnMarkerInstances.Add(marker);
            }
        }
    }

    void ApplyMirror(int[] heights, MirrorSource source)
    {
        int n = heights.Length;
        int half = n / 2;
        if (source == MirrorSource.LeftHalfDrives)
        {
            for (int i = 0; i < half; i++)
                heights[n - 1 - i] = heights[i];
        }
        else
        {
            for (int i = 0; i < half; i++)
                heights[i] = heights[n - 1 - i];
        }
    }

    void EnforcePlateaus(int[] heights, int minPeakLen, int minBottomLen)
    {
        int n = heights.Length;
        for (int x = 1; x < n - 1; x++)
        {
            int dL = heights[x] - heights[x - 1];
            int dR = heights[x + 1] - heights[x];
            if (dL > 0 && dR < 0 && minPeakLen > 0)
            {
                int value = heights[x];
                int len = 1;
                int r = x + 1;
                while (r < n && len < minPeakLen)
                {
                    heights[r] = value;
                    r++;
                    len++;
                }
                int l = x - 1;
                while (l >= 0 && len < minPeakLen)
                {
                    heights[l] = value;
                    l--;
                    len++;
                }
                x = Mathf.Min(r, n - 2);
            }
            else if (dL < 0 && dR > 0 && minBottomLen > 0)
            {
                int value = heights[x];
                int len = 1;
                int r = x + 1;
                while (r < n && len < minBottomLen)
                {
                    heights[r] = value;
                    r++;
                    len++;
                }
                int l = x - 1;
                while (l >= 0 && len < minBottomLen)
                {
                    heights[l] = value;
                    l--;
                    len++;
                }
                x = Mathf.Min(r, n - 2);
            }
        }
    }

    int[] Smooth(int[] source, int radius)
    {
        if (radius <= 0) return source;
        int[] dst = new int[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            int from = Mathf.Max(0, i - radius);
            int to = Mathf.Min(source.Length - 1, i + radius);
            int sum = 0;
            int count = 0;
            for (int j = from; j <= to; j++)
            {
                sum += source[j];
                count++;
            }
            dst[i] = Mathf.RoundToInt((float)sum / count);
        }
        return dst;
    }

    void Paint(int[] heights)
    {
        int xOffset = centerHorizontally ? -(mapWidth - 1) / 2 : 0;
        int baseY = floorAtYZero ? 0 : 0;

        for (int x = 0; x < heights.Length; x++)
        {
            int h = heights[x];
            int topY = baseY + h - 1;

            if (surfaceOnly)
            {
                if (topTile)
                    topMap.SetTile(new Vector3Int(x + xOffset, topY, 0), topTile); // 표면만 타일 하나로 표시
                continue;
            }

            if (fillSolid && bodyTile)
            {
                for (int y = 0; y < h; y++)
                    bodyMap.SetTile(new Vector3Int(x + xOffset, baseY + y, 0), bodyTile);
            }

            if (topTile)
                topMap.SetTile(new Vector3Int(x + xOffset, topY, 0), topTile);

            if (sideTile)
            {
                int leftHeight = (x > 0) ? heights[x - 1] : 0;
                int rightHeight = (x < heights.Length - 1) ? heights[x + 1] : 0;

                if (leftHeight < h)
                {
                    for (int y = 0; y < h; y++)
                    {
                        if (y > 0 && y < h - 1)
                            sideMap.SetTile(new Vector3Int(x + xOffset, baseY + y, 0), sideTile);
                    }
                }

                if (rightHeight < h)
                {
                    for (int y = 0; y < h; y++)
                    {
                        if (y > 0 && y < h - 1)
                            sideMap.SetTile(new Vector3Int(x + xOffset, baseY + y, 0), sideTile);
                    }
                }
            }
        }
    }
}
