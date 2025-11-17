using System;
using UnityEngine;
using UnityEngine.Tilemaps;
using Photon.Pun;
using ExitGames.Client.Photon;

[RequireComponent(typeof(Grid))]
[DisallowMultipleComponent]
public class TilemapHillsGenerator : MonoBehaviourPunCallbacks // MonoBehaviour -> MonoBehaviourPunCallbacks로 변경
{
    [Header("Tilemaps (없으면 자동 생성)")]
    public Tilemap bodyMap;    // 내부(채움) 타일
    public Tilemap topMap;     // 상단(잔디) 타일
    public Tilemap sideMap;    // 측면(사이드) 타일

    [Header("Tiles")]
    public TileBase bodyTile; // 내부(흙/돌)
    public TileBase topTile;  // 상단(잔디)
    public TileBase sideTile; // 측면(사이드 텍스처)

    [Header("크기/채움")]
    [Min(1)] public int mapWidth = 60;
    [Min(1)] public int minHeight = 2;
    [Min(2)] public int maxHeight = 12;
    public bool fillSolid = true;
    public bool surfaceOnly = false;
    public bool clearOnGenerate = true;

    [Header("대칭 옵션")]
    public bool mirrorHorizontally = false;
    public enum MirrorSource { LeftHalfDrives, RightHalfDrives }
    public MirrorSource mirrorSource = MirrorSource.LeftHalfDrives;

    [Header("자동 생성")]
    public bool autoGenerateOnStart = true;
    public bool deferOneFrame = true;

    [Header("시드")]
    public bool randomizeSeed = true; // 로컬 테스트 시에만 사용
    public int seed = 12345;

    [Header("Seed Relay")]
    public bool useSeedRelay = true;

    [Header("다중 노이즈(언덕 뼈대)")]
    public int targetWavelength = 14;
    [Range(1, 5)] public int octaves = 3;
    [Min(0.001f)] public float baseFrequency = 0.05f;
    [Range(0.1f, 4f)] public float lacunarity = 2f;
    [Range(0.2f, 1f)] public float persistence = 0.55f;
    [Range(0f, 10f)] public float baseAmplitude = 4.5f;
    public bool ridgeNoise = false;

    [Header("도메인 워핑")]
    [Range(0f, 2f)] public float warpStrength = 0.6f;
    [Min(0.001f)] public float warpFrequency = 0.09f;

    [Header("형상 제약")]
    [Min(1)] public int maxStepPerColumn = 2;
    [Min(0)] public int minPlateauLen = 2;
    [Min(0)] public int minValleyLen = 2;

    [Header("후처리 스무딩")]
    [Range(0, 3)] public int smoothingPasses = 1;
    [Range(1, 4)] public int smoothingRadius = 1;

    [Header("정렬")]
    public bool centerHorizontally = true;
    public bool floorAtYZero = true;

    [Header("Spawn Markers")]
    public bool generateSpawnMarkers = true;
    [Min(1)] public int spawnPairs = 3;
    [Min(0)] public int spawnEdgePadding = 2;
    [Min(1)] public int spawnColumnSpacing = 4;
    public Transform spawnMarkersRoot;
    public GameObject spawnMarkerPrefab;
    public Vector3 spawnMarkerOffset = Vector3.zero;

    // === 네트워크 로직 추가 ===
    [Header("네트워크 시드 동기화")]
    public bool useNetworkSeed = true; // 룸 프로퍼티의 시드 사용
    private const string PROP_MAP_SEED = "MapSeed";
    private bool generationRequested = false;

    System.Random prng;

    void Reset()
    {
        var grid = GetComponent<Grid>();
        grid.cellSize = Vector3.one;

        if (!bodyMap)  bodyMap  = CreateLayer("Tilemap_Body",  sortingOrder: 0);
        if (!sideMap)  sideMap  = CreateLayer("Tilemap_Side",  sortingOrder: 1);
        if (!topMap)   topMap   = CreateLayer("Tilemap_Top",   sortingOrder: 2);
    }

    Tilemap CreateLayer(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(transform, false);
        var tm = go.GetComponent<Tilemap>();
        var rend = go.GetComponent<TilemapRenderer>();
        rend.sortingOrder = sortingOrder; // 위로 갈수록 앞에 그림
        return tm;
    }

    // === Start() 함수를  네트워크 로직으로 대체 ===
    void Start()
    {
        if (!autoGenerateOnStart) return;

        // 1. Photon 룸에 연결되어 있고, 네트워크 시드를 사용하도록 설정된 경우
        if (useNetworkSeed && PhotonNetwork.InRoom)
        {
            // 룸 속성에서 "MapSeed"를 찾아봄
            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PROP_MAP_SEED, out object seedFromProps))
            {
                // 이미 시드가 설정되어 있음 (로비 씬에서 설정했거나, 마스터가 이미 설정함)
                Debug.Log($"[MapGenerator] 룸 속성에서 시드({seedFromProps})를 찾았습니다.");
                randomizeSeed = false; // 시드를 찾았으므로 무작위 시드 비활성화
                seed = (int)seedFromProps;
                RequestGenerate(); // 찾은 시드로 맵 생성 요청
            }
            else
            {
                // 룸 속성에 시드가 없음
                if (PhotonNetwork.IsMasterClient)
                {
                    // 내가 마스터 클라이언트라면, 시드를 생성하고 룸 속성에 전파
                    Debug.Log("[MapGenerator] 마스터 클라이언트: 새 시드를 생성하고 전파합니다.");
                    int s = randomizeSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : seed;
                    var props = new Hashtable { { PROP_MAP_SEED, s } };
                    PhotonNetwork.CurrentRoom.SetCustomProperties(props);

                    // 전파한 시드로 자신도 설정
                    randomizeSeed = false;
                    seed = s;
                    RequestGenerate(); // 생성한 시드로 맵 생성 요청
                }
                else
                {
                    // 내가 일반 클라이언트라면, 마스터가 시드를 설정할 때까지 대기
                    Debug.Log("[MapGenerator] 클라이언트: 마스터가 시드를 설정할 때까지 대기합니다.");
                    // (OnRoomPropertiesUpdate 콜백이 자동으로 시드를 감지하고 생성할 것입니다)
                }
            }
        }
        else
        {
            // 2. 오프라인 테스트 (네트워크 사용 안 함)
            Debug.Log("[MapGenerator] 오프라인 모드로 맵을 생성합니다.");
            RequestGenerate(); // 인스펙터의 시드 설정대로 맵 생성
        }
    }

    // 룸 속성이 변경될 때마다 호출되는 Photon 콜백
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        // 1. 이미 맵 생성을 요청했다면 무시 (중복 생성 방지)
        if (generationRequested) return;

        // 2. 변경된 속성 중에 "MapSeed"가 있는지 확인
        if (propertiesThatChanged.TryGetValue(PROP_MAP_SEED, out object seedFromProps))
        {
            // 3. 마스터가 설정한 시드를 드디어 받음
            Debug.Log($"[MapGenerator] OnRoomPropertiesUpdate: 시드({seedFromProps})를 수신했습니다.");
            randomizeSeed = false;
            seed = (int)seedFromProps;
            RequestGenerate(); // 수신한 시드로 맵 생성
        }
    }

    // 맵 생성 중복 실행 방지용
    private void RequestGenerate()
    {
        if (generationRequested) return;
        generationRequested = true;

        if (deferOneFrame) { StartCoroutine(_Defer()); }
        else { Generate(); }
    }


    System.Collections.IEnumerator _Defer(){ yield return null; Generate(); }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (!bodyMap || !topMap || !sideMap) Reset();
        if (!bodyMap || !topMap || !sideMap) { Debug.LogWarning("Tilemap 레이어 준비 실패"); return; }

        if (clearOnGenerate)
        {
            bodyMap.ClearAllTiles();
            topMap.ClearAllTiles();
            sideMap.ClearAllTiles();
        }

        if (!topTile && !bodyTile && !sideTile)
        {
            Debug.LogWarning("Tiles가 지정되지 않았습니다.");
            return;
        }

        InitSeed();

        // 1) 높이맵 생성
        var heights = BuildHeightMapSmart();

        // 2) 대칭 적용(옵션)
        if (mirrorHorizontally)
            ApplyMirror(heights, mirrorSource);

        // 3) 페인트
        Paint(heights);
        GenerateSpawnMarkers(heights);

#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    void InitSeed()
    {
        SeedRelay relay = useSeedRelay ? SeedRelay.Instance : null;
        if (relay != null)
        {
            int relaySeed;
            if (relay.CurrentSeed.HasValue)
            {
                relaySeed = relay.CurrentSeed.Value;
            }
            else
            {
                relaySeed = randomizeSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : seed;
                relay.SetSeed(relaySeed);
            }

            prng = new System.Random(relaySeed);
            seed = relaySeed;
            return;
        }

        int fallbackSeed = randomizeSeed ? UnityEngine.Random.Range(int.MinValue, int.MaxValue) : seed;
        prng = new System.Random(fallbackSeed);
        seed = fallbackSeed;
    }

    int[] BuildHeightMapSmart()
    {
        float offset = (float)prng.NextDouble() * 1000f;
        float[] raw = new float[mapWidth];

        for (int x = 0; x < mapWidth; x++)
        {
            float u = x * baseFrequency;
            // domain warp
            float wx = Mathf.PerlinNoise(u * warpFrequency + offset, 17.123f) - 0.5f;
            float wy = Mathf.PerlinNoise(u * warpFrequency + 333.7f, 9.87f)   - 0.5f;
            float warped = u + warpStrength * (wx + wy);

            float amp = baseAmplitude;
            float freq = 1f;
            float sum = 0f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                float n = Mathf.PerlinNoise(warped * freq + offset * 0.123f * (o + 1), 0.5f);
                if (ridgeNoise) n = 1f - Mathf.Abs(n * 2f - 1f);
                sum  += n * amp;
                norm += amp;
                amp  *= persistence;
                freq *= lacunarity;
            }
            float v = (norm > 0f) ? sum / norm : 0.5f;
            raw[x] = v;
        }

        // 목표 파장 혼합
        if (targetWavelength > 3)
        {
            float k = Mathf.PI * 2f / Mathf.Max(1f, targetWavelength);
            for (int x = 0; x < mapWidth; x++)
            {
                float slow = 0.5f + 0.5f * Mathf.Sin(x * k + offset);
                raw[x] = Mathf.Lerp(raw[x], slow, 0.35f);
            }
        }

        // 범위 → 높이
        int[] h = new int[mapWidth];
        for (int x = 0; x < mapWidth; x++)
        {
            float t = Mathf.Clamp01(raw[x]);
            h[x] = Mathf.RoundToInt(Mathf.Lerp(minHeight, maxHeight, t));
        }

        // 경사 제한
        for (int x = 1; x < mapWidth; x++)
        {
            int prev = h[x - 1];
            int delta = Mathf.Clamp(h[x] - prev, -maxStepPerColumn, maxStepPerColumn);
            h[x] = Mathf.Clamp(prev + delta, minHeight, maxHeight);
        }

        // 평탄 구간 보장
        if (minPlateauLen > 0 || minValleyLen > 0)
            EnforcePlateaus(h, minPlateauLen, minValleyLen);

        // 스무딩
        for (int p = 0; p < smoothingPasses; p++)
            h = Smooth(h, smoothingRadius);

        for (int i = 0; i < h.Length; i++)
            h[i] = Mathf.Clamp(h[i], minHeight, maxHeight);

        return h;
    }

    void ApplyMirror(int[] h, MirrorSource source)
    {
        int n = h.Length;
        int half = n / 2;
        if (source == MirrorSource.LeftHalfDrives)
        {
            for (int i = 0; i < half; i++)
                h[n - 1 - i] = h[i];
        }
        else // RightHalfDrives
        {
            for (int i = 0; i < half; i++)
                h[i] = h[n - 1 - i];
        }
        // 홀수 폭이면 중앙 열은 그대로 유지됨
    }

    void EnforcePlateaus(int[] h, int minPeakLen, int minBottomLen)
    {
        int n = h.Length;
        for (int x = 1; x < n - 1; x++)
        {
            int dL = h[x] - h[x - 1];
            int dR = h[x + 1] - h[x];
            if (dL > 0 && dR < 0 && minPeakLen > 0)
            {
                int y = h[x], len = 1;
                int r = x + 1; while (r < n && len < minPeakLen) { h[r] = y; r++; len++; }
                int l = x - 1; while (l >= 0 && len < minPeakLen) { h[l] = y; l--; len++; }
                x = Mathf.Min(r, n - 2);
            }
            else if (dL < 0 && dR > 0 && minBottomLen > 0)
            {
                int y = h[x], len = 1;
                int r = x + 1; while (r < n && len < minBottomLen) { h[r] = y; r++; len++; }
                int l = x - 1; while (l >= 0 && len < minBottomLen) { h[l] = y; l--; len++; }
                x = Mathf.Min(r, n - 2);
            }
        }
    }

    int[] Smooth(int[] src, int radius)
    {
        if (radius <= 0) return src;
        int[] dst = new int[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            int from = Mathf.Max(0, i - radius);
            int to = Mathf.Min(src.Length - 1, i + radius);
            int sum = 0, cnt = 0;
            for (int j = from; j <= to; j++) { sum += src[j]; cnt++; }
            dst[i] = Mathf.RoundToInt((float)sum / cnt);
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
                if (topTile) topMap.SetTile(new Vector3Int(x + xOffset, topY, 0), topTile);
                continue;
            }

            // 1) Body(내부) 채움
            if (fillSolid && bodyTile)
            {
                for (int y = 0; y < h; y++)
                    bodyMap.SetTile(new Vector3Int(x + xOffset, baseY + y, 0), bodyTile);
            }

            // 2) Top(상단) 한 줄
            if (topTile)
                topMap.SetTile(new Vector3Int(x + xOffset, topY, 0), topTile);

            // 3) Side(측면): 좌/우가 공기면 현재 셀에 측면을 오버레이
            //    (동일 셀에 side를 그려도 렌더 순서로 바디 위에 보이게 처리)
            if (sideTile)
            {
                int leftH  = (x > 0)                 ? heights[x - 1] : 0;
                int rightH = (x < heights.Length-1)  ? heights[x + 1] : 0;

                // 왼쪽 면 노출
                if (leftH < h)
                {
                    for (int y = 0; y < h; y++)
                    {
                        // 바닥/상단 제외하고 옆면만 오버레이(원하면 조건 수정)
                        if (y > 0 && y < h - 1)
                            sideMap.SetTile(new Vector3Int(x + xOffset, baseY + y, 0), sideTile);
                    }
                }
                // 오른쪽 면 노출
                if (rightH < h)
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

    void GenerateSpawnMarkers(int[] heights)
    {
        if (!generateSpawnMarkers || heights == null || heights.Length == 0)
            return;
        if (spawnPairs <= 0)
            return;

        var parent = GetSpawnMarkersRoot();
        ClearSpawnMarkers(parent);

        int maxIndex = heights.Length - 1;
        int spacing = Mathf.Max(1, spawnColumnSpacing);
        int edge = Mathf.Clamp(spawnEdgePadding, 0, maxIndex);
        int xOffset = centerHorizontally ? -(mapWidth - 1) / 2 : 0;
        int baseY = floorAtYZero ? 0 : 0;

        int createdPairs = 0;
        for (int i = 0; i < spawnPairs; i++)
        {
            int leftColumn = edge + i * spacing;
            if (leftColumn > maxIndex)
                break;

            int rightColumn = maxIndex - leftColumn;
            if (rightColumn < 0)
                break;
            if (rightColumn <= leftColumn)
                break;

            CreateSpawnMarker(parent, $"LeftSpawn_{createdPairs}", leftColumn, heights[leftColumn], xOffset, baseY);
            CreateSpawnMarker(parent, $"RightSpawn_{createdPairs}", rightColumn, heights[rightColumn], xOffset, baseY);
            createdPairs++;
        }
    }

    Transform GetSpawnMarkersRoot()
    {
        if (spawnMarkersRoot)
            return spawnMarkersRoot;

        var existing = transform.Find("SpawnMarkers");
        if (existing)
        {
            spawnMarkersRoot = existing;
            return spawnMarkersRoot;
        }

        var container = new GameObject("SpawnMarkers");
        container.transform.SetParent(transform, false);
        spawnMarkersRoot = container.transform;
        return spawnMarkersRoot;
    }

    void ClearSpawnMarkers(Transform parent)
    {
        if (!parent)
            return;

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i);
            if (Application.isPlaying)
            {
                Destroy(child.gameObject);
            }
            else
            {
                DestroyImmediate(child.gameObject);
            }
        }
    }

    void CreateSpawnMarker(Transform parent, string markerName, int column, int columnHeight, int xOffset, int baseY)
    {
        if (!parent)
            return;

        int safeHeight = Mathf.Max(1, columnHeight);
        float cellCenterX = column + xOffset + 0.5f;
        float cellCenterY = baseY + safeHeight - 0.5f;
        Vector3 localPos = new Vector3(cellCenterX, cellCenterY, 0f) + spawnMarkerOffset;

        GameObject marker;
        if (spawnMarkerPrefab)
        {
            if (Application.isPlaying)
            {
                marker = Instantiate(spawnMarkerPrefab, parent);
            }
            else
            {
#if UNITY_EDITOR
                if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(spawnMarkerPrefab))
                    marker = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(spawnMarkerPrefab, parent);
                else
                    marker = Instantiate(spawnMarkerPrefab, parent);
#else
                marker = Instantiate(spawnMarkerPrefab, parent);
#endif
            }
        }
        else
        {
            marker = new GameObject(markerName);
            marker.transform.SetParent(parent, false);
        }

        marker.name = markerName;
        marker.transform.localPosition = localPos;
    }
}