using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[DefaultExecutionOrder(100)] // 타일 생성 후 동작
public class TilemapObstacleSpawner2D : MonoBehaviour
{
    [Header("필수 참조")]
    public Tilemap solidTilemap;            // 지형(충돌) 타일맵 (Body/Top/Side가 합쳐진 맵 또는 CompositeCollider2D 대상)
    public Transform obstacleParent;        // 생성물 부모 (비우면 자동 생성)
    
    [Header("프리팹 & 규칙")]
    public List<ObstacleEntry> obstacles;   // 후보 프리팹 리스트
    [Range(0f, 1f)] public float density = 0.06f; // 설치 가능 셀 대비 배치 비율
    public int fixedCount = -1;             // -1이면 density 사용, 아니면 고정 개수
    public float minSpacing = 1.0f;         // 장애물끼리 최소 간격(월드 단위)
    public LayerMask blockLayers;           // 금지 영역/충돌 체크 레이어 (PlayerSpawn, Portal, Trigger 등)
    public Vector2 overlapPadding = new Vector2(0.1f, 0.1f); // 겹침 여유
    
    [Header("지형 분석 옵션")]
    [Tooltip("열마다 '맨 위 노출 고체 타일 위'를 설치 후보로 인식")]
    public bool useTopExposedCells = true;
    [Tooltip("바닥 위로 yOffset 만큼 띄워서 배치(프리팹 pivot 보정)")]
    public float placeYOffset = 0.0f;
    [Tooltip("경사 허용 높이차(타일 단위). 0이면 완전 평지에서만")]
    [Range(0, 3)] public int maxSlopeStep = 1;

    [Header("대칭/시드")]
    public bool mirrorSymmetry = true;
    public float mirrorCenterX = 0f; // 월드 기준 대칭 중심 (비우면 Bounds.center.x 사용)
    public int randomSeed = 12345;
    public bool randomizeSeedEachRun = false;

    [Header("금지 박스(선택)")]
    public List<BoxArea> forbidAreas; // 겹치면 배치 금지

    [Header("디버그")]
    public bool drawGizmos = true;
    public Color candidateColor = new Color(0f, 1f, 0.6f, 0.35f);
    public Color placedColor = new Color(0.2f, 0.6f, 1f, 0.5f);
    public Color forbidColor = new Color(1f, 0.2f, 0.2f, 0.2f);

    [Header("자동 지형 대기")]
    [Tooltip("지형(타일맵)이 비어 있을 때 자동으로 채워질 때까지 기다렸다가 장애물을 생성합니다.")]
    public bool waitForTerrainBeforeSpawning = true;
    [Tooltip("타일맵이 채워질 때까지 대기하는 최대 시간(초). 0 이하이면 무한 대기합니다.")]
    public float terrainReadyTimeout = 3f;

    [Header("디버그")]
    [Tooltip("콘솔에 스폰 과정을 상세히 출력합니다.")]
    public bool enableDebugLogs = false;

    // 내부 상태
    private readonly List<Vector3> _candidates = new();
    private readonly List<Vector3> _placed = new();
    private Coroutine _waitForTerrainRoutine;

    [System.Serializable]
    public class ObstacleEntry
    {
        public GameObject prefab;
        [Tooltip("설치 확률 가중치")]
        public float weight = 1f;
        [Tooltip("경사면 설치 허용 여부")]
        public bool allowSlope = true;
        [Tooltip("지형/금지 레이어 충돌 검사를 건너뜁니다.")]
        public bool skipBlockLayerCheck = false;
        [Tooltip("프리팹 대략 폭/높이(겹침 체크용). 비우면 Renderer/Collider에서 추정")]
        public Vector2 approxSize = new Vector2(1f, 1f);
        [Tooltip("추가 Y 오프셋(개별 프리팹 피벗 보정)")]
        public float yOffset = 0f;
        [Tooltip("클러스터 크기(1이면 단독). 예: 1~3개 랜덤")]
        public Vector2Int clusterCountRange = new Vector2Int(1,1);
        [Tooltip("클러스터 반경(월드 단위)")]
        public float clusterRadius = 1.5f;
    }

    [System.Serializable]
    public class BoxArea
    {
        public Vector2 center;
        public Vector2 size;
        public float angle;
    }

    void LogDebug(string message)
    {
        if (!enableDebugLogs) return;
        Debug.Log($"[TilemapObstacleSpawner2D] {message}", this);
    }

    void Reset()
    {
        solidTilemap = GetComponentInChildren<Tilemap>();
    }

    void OnDisable()
    {
        if (_waitForTerrainRoutine != null)
        {
            StopCoroutine(_waitForTerrainRoutine);
            _waitForTerrainRoutine = null;
        }
    }

    [ContextMenu("Spawn Now")]
    public void SpawnNow()
    {
        LogDebug($"SpawnNow invoked (playing={Application.isPlaying}, wait={waitForTerrainBeforeSpawning}).");
        if (solidTilemap == null)
        {
            Debug.LogWarning("Tilemap reference missing.");
            return;
        }

        if (!Application.isPlaying || !waitForTerrainBeforeSpawning)
        {
            LogDebug("Immediate spawn requested (waiting disabled or not playing).");
            ExecuteSpawn();
            return;
        }

        if (IsTerrainReady())
        {
            LogDebug("Terrain already ready. Spawning immediately.");
            ExecuteSpawn();
            return;
        }

        LogDebug("Terrain not ready; clearing existing obstacles and waiting.");
        ClearSpawned();
        RequestDeferredSpawn();
    }

    void RequestDeferredSpawn()
    {
        if (!Application.isPlaying)
        {
            LogDebug("RequestDeferredSpawn ignored because application is not playing.");
            return;
        }

        if (_waitForTerrainRoutine != null)
        {
            LogDebug("Cancelling previous terrain wait coroutine.");
            StopCoroutine(_waitForTerrainRoutine);
        }

        LogDebug("Starting terrain wait coroutine.");
        _waitForTerrainRoutine = StartCoroutine(WaitForTerrainAndSpawn());
    }

    IEnumerator WaitForTerrainAndSpawn()
    {
        yield return null;

        float timeout = terrainReadyTimeout > 0f ? terrainReadyTimeout : float.PositiveInfinity;
        if (timeout < float.PositiveInfinity)
        {
            LogDebug($"Waiting for terrain (timeout {terrainReadyTimeout:F2}s).");
        }
        else
        {
            LogDebug("Waiting for terrain without timeout.");
        }

        float elapsed = 0f;
        while (!IsTerrainReady() && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        _waitForTerrainRoutine = null;

        if (IsTerrainReady())
        {
            LogDebug($"Terrain ready after {elapsed:F2}s. Executing spawn.");
            ExecuteSpawn();
        }
        else
        {
            LogDebug($"Terrain wait timed out after {elapsed:F2}s.");
            Debug.LogWarning($"[TilemapObstacleSpawner2D] Timed out waiting for terrain on {solidTilemap.name}.", this);
        }
    }

    bool IsTerrainReady()
    {
        if (solidTilemap == null) return false;

        var bounds = solidTilemap.cellBounds;
        foreach (var pos in bounds.allPositionsWithin)
        {
            if (solidTilemap.HasTile(pos))
            {
                return true;
            }
        }

        return false;
    }

    void ExecuteSpawn()
    {
        LogDebug("ExecuteSpawn invoked. Clearing previous obstacles.");
        ClearSpawned();
        if (solidTilemap == null) { Debug.LogWarning("Tilemap reference missing."); return; }
        if (obstacleParent == null)
        {
            var go = new GameObject("Obstacles");
            go.transform.SetParent(transform, false);
            obstacleParent = go.transform;
            LogDebug("Created new obstacle parent transform.");
        }

        int seed = randomizeSeedEachRun ? Random.Range(int.MinValue, int.MaxValue) : randomSeed;
        Random.InitState(seed);
        LogDebug($"Random seed initialized: {seed}.");

        _candidates.Clear();
        BuildCandidatesFromTilemap();
        int candidateCount = _candidates.Count;
        LogDebug($"Candidate sample size: {candidateCount}.");
        if (candidateCount == 0)
        {
            LogDebug("No valid candidate cells found. Nothing to spawn.");
            return;
        }

        if (obstacles == null || obstacles.Count == 0)
        {
            LogDebug("Obstacle list is empty. Aborting spawn.");
            return;
        }

        int targetCount = fixedCount > -1 ? fixedCount : Mathf.RoundToInt(_candidates.Count * density);
        targetCount = Mathf.Clamp(targetCount, 0, _candidates.Count);
        LogDebug($"Target obstacle count: {targetCount} (fixedCount={fixedCount}).");
        if (targetCount <= 0)
        {
            LogDebug("Target obstacle count is zero. Nothing to spawn.");
            return;
        }

        var forbidBoxes = forbidAreas ?? new List<BoxArea>();

        Shuffle(_candidates);

        int rejectedPrefabs = 0;
        int rejectedSlope = 0;
        int rejectedBlocked = 0;
        int rejectedSpacing = 0;

        foreach (var pos in _candidates)
        {
            if (_placed.Count >= targetCount) break;

            var pick = PickWeighted(obstacles);
            if (pick == null || pick.prefab == null)
            {
                rejectedPrefabs++;
                continue;
            }

            if (!pick.allowSlope && !IsFlatCell(pos))
            {
                rejectedSlope++;
                continue;
            }

            Vector2 size = EstimateSize(pick);
            if (!IsPlaceable(pos, size, pick.yOffset, forbidBoxes, pick.skipBlockLayerCheck))
            {
                rejectedBlocked++;
                continue;
            }
            if (!KeepMinSpacing(pos, size, minSpacing))
            {
                rejectedSpacing++;
                continue;
            }

            PlaceObstacle(pick, pos);

            int clusterCnt = Mathf.Clamp(Random.Range(pick.clusterCountRange.x, pick.clusterCountRange.y + 1), 1, 16);
            for (int i = 1; i < clusterCnt; i++)
            {
                var offset = Random.insideUnitCircle * pick.clusterRadius;
                var cpos = new Vector3(pos.x + offset.x, pos.y, pos.z);
                if (!IsPlaceable(cpos, size, pick.yOffset, forbidBoxes, pick.skipBlockLayerCheck)) { rejectedBlocked++; continue; }
                if (!KeepMinSpacing(cpos, size, minSpacing)) { rejectedSpacing++; continue; }
                PlaceObstacle(pick, cpos);
            }

            if (mirrorSymmetry)
            {
                float cx = float.IsNaN(mirrorCenterX) || mirrorCenterX == 0f
                    ? solidTilemap.localBounds.center.x + solidTilemap.transform.position.x
                    : mirrorCenterX;
                var mirrored = new Vector3(2f * cx - pos.x, pos.y, pos.z);
                if (Mathf.Abs(mirrored.x - pos.x) > 0.05f)
                {
                    if (IsPlaceable(mirrored, size, pick.yOffset, forbidBoxes, pick.skipBlockLayerCheck) && KeepMinSpacing(mirrored, size, minSpacing))
                    {
                        PlaceObstacle(pick, mirrored);
                    }
                }
            }
        }

        if (_placed.Count == 0)
        {
            int totalRejected = rejectedPrefabs + rejectedSlope + rejectedBlocked + rejectedSpacing;
            if (totalRejected == 0)
            {
                LogDebug("No obstacles spawned; generation skipped before placement loop. Check candidate count and target settings.");
            }
            else
            {
                LogDebug($"No obstacles spawned. Reject breakdown -> prefab:{rejectedPrefabs}, slope:{rejectedSlope}, blocked:{rejectedBlocked}, spacing:{rejectedSpacing}.");
            }
        }
        LogDebug($"Spawn finished. Placed {_placed.Count} instances. Rejected -> prefab:{rejectedPrefabs}, slope:{rejectedSlope}, blocked:{rejectedBlocked}, spacing:{rejectedSpacing}.");
    }

    [ContextMenu("Clear Spawned")]
    public void ClearSpawned()
    {
        int removedPositions = _placed.Count;
        int childCount = obstacleParent != null ? obstacleParent.childCount : 0;
        LogDebug($"ClearSpawned called. Removing {removedPositions} tracked positions and destroying {childCount} children.");

        _placed.Clear();
        if (obstacleParent != null)
        {
            for (int i = obstacleParent.childCount - 1; i >= 0; i--)
                DestroyImmediate(obstacleParent.GetChild(i).gameObject);
        }
    }

    // --- 타일맵 스캔 ---
    void BuildCandidatesFromTilemap()
    {
        var bounds = solidTilemap.cellBounds;
        var origin = solidTilemap.origin;
        var cellSize = solidTilemap.cellSize;

        // 열(column) 단위로 위에서 아래로 스캔하여 "맨 위 노출 고체 타일" 윗면을 후보로
        for (int x = bounds.xMin; x < bounds.xMax; x++)
        {
            int? topY = null;

            // 위에서 아래로 찾되, 해당 셀에 타일이 있고, 그 위(y+1)는 비어있는 경우를 top으로 간주
            for (int y = bounds.yMax; y >= bounds.yMin; y--)
            {
                Vector3Int above = new Vector3Int(x, y + 1, 0);
                Vector3Int curr  = new Vector3Int(x, y, 0);

                if (solidTilemap.HasTile(curr) && !solidTilemap.HasTile(above))
                {
                    topY = y; // 윗면
                    break;
                }
            }

            if (topY.HasValue)
            {
                var cell = new Vector3Int(x, topY.Value, 0);
                // 셀 중앙의 월드 좌표 + 셀 반높이 만큼 위(윗면 정렬) + 옵션 yOffset
                var world = solidTilemap.GetCellCenterWorld(cell);
                world.y += cellSize.y * 0.5f + placeYOffset;
                _candidates.Add(world);
            }
        }

    }

    bool IsFlatCell(Vector3 pos)
    {
        // 좌우 인접 열의 top 높이 비교로 "계단" 정도를 추정
        var left  = NearestTopYAtX(pos.x - solidTilemap.cellSize.x);
        var right = NearestTopYAtX(pos.x + solidTilemap.cellSize.x);
        var cur   = NearestTopYAtX(pos.x);
        if (!cur.HasValue || !left.HasValue || !right.HasValue) return true; // 모르면 허용
        int dl = Mathf.Abs(cur.Value - left.Value);
        int dr = Mathf.Abs(cur.Value - right.Value);
        return dl <= maxSlopeStep && dr <= maxSlopeStep;
    }

    int? NearestTopYAtX(float worldX)
    {
        Vector3Int cell = solidTilemap.WorldToCell(new Vector3(worldX, solidTilemap.transform.position.y, 0f));
        // 해당 x열의 top을 다시 계산
        int? topY = null;
        var bounds = solidTilemap.cellBounds;
        if (cell.x < bounds.xMin || cell.x >= bounds.xMax) return null;
        for (int y = bounds.yMax; y >= bounds.yMin; y--)
        {
            var above = new Vector3Int(cell.x, y + 1, 0);
            var curr  = new Vector3Int(cell.x, y, 0);
            if (solidTilemap.HasTile(curr) && !solidTilemap.HasTile(above))
            {
                topY = y;
                break;
            }
        }
        return topY;
    }

    bool IsPlaceable(Vector3 pos, Vector2 size, float yOffset, List<BoxArea> forbids, bool skipBlockLayerCheck)
    {
        // 금지 박스 체크
        foreach (var f in forbids)
        {
            if (PointInOBB(pos, f.center, f.size, f.angle)) return false;
        }

        // 충돌(겹침) 체크
        if (!skipBlockLayerCheck)
        {
            Vector2 half = (size + overlapPadding) * 0.5f;
            var hits = Physics2D.OverlapBoxAll(pos + Vector3.up * yOffset, half * 2f, 0f, blockLayers);
            if (hits != null && hits.Length > 0) return false;
        }

        return true;
    }

    bool KeepMinSpacing(Vector3 pos, Vector2 size, float spacing)
    {
        float minDist = Mathf.Max(spacing, Mathf.Max(size.x, size.y) * 0.5f);
        foreach (var p in _placed)
        {
            if (Vector2.Distance(p, pos) < minDist) return false;
        }
        return true;
    }

    GameObject PlaceObstacle(ObstacleEntry pick, Vector3 basePos)
    {
        var go = Instantiate(pick.prefab, obstacleParent);
        var pos = basePos;
        pos.y += pick.yOffset;
        go.transform.position = pos;
        _placed.Add(pos);
        return go;
    }

    Vector2 EstimateSize(ObstacleEntry e)
    {
        if (e.prefab == null) return new Vector2(1f, 1f);
        // approxSize가 정의되어 있으면 우선 사용
        if (e.approxSize.x > 0f && e.approxSize.y > 0f) return e.approxSize;

        // 그렇지 않으면 Renderer/Collider에서 유추
        var r = e.prefab.GetComponentInChildren<Renderer>();
        if (r != null) return (Vector2)r.bounds.size;
        var c = e.prefab.GetComponentInChildren<Collider2D>();
        if (c != null) return c.bounds.size;

        return new Vector2(1f, 1f);
    }

    ObstacleEntry PickWeighted(List<ObstacleEntry> list)
    {
        if (list == null || list.Count == 0) return null;
        float sum = 0f;
        foreach (var o in list) sum += Mathf.Max(0f, o.weight);
        if (sum <= 0f) return null;
        float r = Random.value * sum;
        float acc = 0f;
        foreach (var o in list)
        {
            acc += Mathf.Max(0f, o.weight);
            if (r <= acc) return o;
        }
        return list[list.Count - 1];
    }

    void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    bool PointInOBB(Vector2 p, Vector2 center, Vector2 size, float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        Vector2 d = p - center;
        // 좌표 회전(반대로)
        float rx =  cos * d.x + sin * d.y;
        float ry = -sin * d.x + cos * d.y;
        return Mathf.Abs(rx) <= size.x * 0.5f && Mathf.Abs(ry) <= size.y * 0.5f;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;

        // 금지영역
        Gizmos.color = forbidColor;
        if (forbidAreas != null)
        {
            foreach (var f in forbidAreas)
            {
                Gizmos.matrix = Matrix4x4.TRS(new Vector3(f.center.x, f.center.y, 0f), Quaternion.Euler(0,0,f.angle), Vector3.one);
                Gizmos.DrawCube(Vector3.zero, new Vector3(f.size.x, f.size.y, 0.1f));
            }
        }

        // 후보/배치
        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.color = candidateColor;
        foreach (var c in _candidates) Gizmos.DrawSphere(c, 0.1f);
        Gizmos.color = placedColor;
        foreach (var p in _placed) Gizmos.DrawCube(p, new Vector3(0.4f, 0.4f, 0.1f));
    }
}
