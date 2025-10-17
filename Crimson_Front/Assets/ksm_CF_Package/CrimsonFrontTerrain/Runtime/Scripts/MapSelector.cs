using UnityEngine;
using System;
using System.Linq;
using System.Collections.Generic;

public class MapSelector : MonoBehaviour
{
    [Header("Setup")]
    public Transform gridParent;       // 비워두면 자동으로 Grid를 찾거나 생성
    public MapLibrary library;

    [Header("Filter (optional)")]
    public int minDifficulty = 1;
    public int maxDifficulty = 3;
    public string[] requiredTags;

    [Header("Random")]
    public bool useTimeAsSeed = true;
    public int seed = 12345;
    public bool useBagShuffle = true;

    [Header("Auto")]
    public bool autoLoadOnStart = true;   // ✅ 인스펙터에서 켜두면 Start에서 자동 로드

    Queue<MapLibrary.Entry> _bag;
    System.Random _rng;

    void Awake()
    {
        if (library == null || library.entries == null || library.entries.Length == 0)
        {
            Debug.LogError("[MapSelector] MapLibrary is empty or null.");
            return;
        }
        _rng = new System.Random(useTimeAsSeed ? Environment.TickCount : seed);
        RefillBag();
    }

    void Start()
    {
        if (autoLoadOnStart)
        {
            Debug.Log("[MapSelector] autoLoadOnStart → SelectAndLoad()");
            SelectAndLoad();
        }
    }

    void RefillBag()
    {
        var candidates = library.entries.Where(e =>
            e != null && e.mapPrefab != null && e.meta != null &&
            e.meta.difficulty >= minDifficulty && e.meta.difficulty <= maxDifficulty &&
            (requiredTags == null || requiredTags.Length == 0 ||
             (e.meta.tags != null && requiredTags.All(t => e.meta.tags.Contains(t))))
        ).ToList();

        if (candidates.Count == 0)
        {
            Debug.LogWarning("[MapSelector] No candidates after filtering. Using all entries.");
            candidates = library.entries.Where(e => e != null && e.mapPrefab != null && e.meta != null).ToList();
        }

        var weighted = new List<MapLibrary.Entry>();
        foreach (var c in candidates)
        {
            int w = Mathf.Max(1, c.weight);
            for (int i = 0; i < w; i++) weighted.Add(c);
        }

        for (int i = weighted.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (weighted[i], weighted[j]) = (weighted[j], weighted[i]);
        }
        _bag = new Queue<MapLibrary.Entry>(weighted);
    }

    public GameObject SelectAndLoad()
    {
        EnsureGridParent(); // ✅ 여기서 반드시 Grid를 보장

        if (_bag == null || _bag.Count == 0) RefillBag();
        var entry = useBagShuffle ? _bag.Dequeue() : PickOne();
        return InstantiateMap(entry);
    }

    void EnsureGridParent()
    {
        if (gridParent != null) return;

        // 1) 씬에 이미 있는 Grid를 우선 탐색
#if UNITY_2022_2_OR_NEWER
        var existing = UnityEngine.Object.FindFirstObjectByType<Grid>();
#else
        var existing = FindObjectOfType<Grid>();
#endif
        if (existing != null)
        {
            gridParent = existing.transform;
            Debug.Log("[MapSelector] Found existing Grid in scene.");
            return;
        }

        // 2) 없으면 새로 생성
        var gridGO = new GameObject("Grid");
        var grid = gridGO.AddComponent<Grid>();
        grid.cellSize = new Vector3(1, 1, 0);
        gridParent = gridGO.transform;
        Debug.Log("[MapSelector] Created new Grid GameObject.");
    }

    MapLibrary.Entry PickOne()
    {
        var pool = new List<MapLibrary.Entry>();
        foreach (var e in library.entries)
        {
            if (e?.mapPrefab == null || e.meta == null) continue;
            if (e.meta.difficulty < minDifficulty || e.meta.difficulty > maxDifficulty) continue;
            if (requiredTags != null && requiredTags.Length > 0)
            {
                if (e.meta.tags == null || !requiredTags.All(t => e.meta.tags.Contains(t))) continue;
            }
            int w = Mathf.Max(1, e.weight);
            for (int i = 0; i < w; i++) pool.Add(e);
        }
        if (pool.Count == 0) pool = library.entries.ToList();
        return pool[_rng.Next(pool.Count)];
    }

    GameObject InstantiateMap(MapLibrary.Entry entry)
    {
        if (entry == null)
        {
            Debug.LogError("[MapSelector] Entry is null.");
            return null;
        }
        if (entry.mapPrefab == null)
        {
            Debug.LogError("[MapSelector] mapPrefab is null on entry " + entry.name);
            return null;
        }
        var go = Instantiate(entry.mapPrefab, gridParent);
        go.name = $"Map_{(entry.meta != null ? entry.meta.mapId : entry.name)}";
        Debug.Log("[MapSelector] Instantiated map: " + go.name);
        return go;
    }

    // 에디터에서 수동 실행용
    [ContextMenu("Select And Load Now")]
    void ContextLoad() => SelectAndLoad();
}
