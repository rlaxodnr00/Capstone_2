#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;
#if UNITY_2D_SPRITE
using UnityEditor.U2D.Sprites;
#endif

public static class CF_LowSymmetricMapsGenerator
{
    [MenuItem("CrimsonFront/Generate LOW Symmetric Maps (No Pits + Platforms)")]
    public static void GenerateLowSym()
    {
        string root = "Assets/CrimsonFrontSamples";
        if (!AssetDatabase.IsValidFolder(root))
            AssetDatabase.CreateFolder("Assets", "CrimsonFrontSamples");

        string tilesPath = "Assets/CrimsonFrontTerrain/Runtime/Sprites/tileset_ground_16x16.png";
        Texture2D tilesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(tilesPath);
        if (tilesTex == null)
        {
            Debug.LogError("[CF] Tileset not found at " + tilesPath + ". Import main package first.");
            return;
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(tilesPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.spritePixelsPerUnit = 16;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Ensure import settings and slice 16x16
        int w = tilesTex.width, h = tilesTex.height;
#if UNITY_2D_SPRITE
        var dataProvider = SpriteDataProviderFactories.GetSpriteEditorDataProvider(importer);
        dataProvider.InitSpriteEditorData();
        var spriteRects = new List<SpriteRect>();
        for (int y = 0; y < h; y += 16)
        {
            for (int x = 0; x < w; x += 16)
            {
                var rect = new SpriteRect
                {
                    name = $"tile_{x/16}_{y/16}",
                    rect = new Rect(x, h - y - 16, 16, 16),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero,
                    spriteID = GUID.Generate()
                };
                spriteRects.Add(rect);
            }
        }
        dataProvider.SetSpriteRects(spriteRects.ToArray());
        dataProvider.Apply();
#else
        var metas = new List<SpriteMetaData>();
        for (int y = 0; y < h; y += 16)
        {
            for (int x = 0; x < w; x += 16)
            {
                var smd = new SpriteMetaData
                {
                    rect = new Rect(x, h - y - 16, 16, 16),
                    alignment = (int)SpriteAlignment.Center,
                    name = $"tile_{x/16}_{y/16}"
                };
                metas.Add(smd);
            }
        }
#pragma warning disable CS0618
        importer.spritesheet = metas.ToArray();
#pragma warning restore CS0618
#endif
        importer.SaveAndReimport();

        // Pick first sliced sprite
        Sprite anySprite = null;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(tilesPath))
            if (a is Sprite sp) { anySprite = sp; break; }
        if (anySprite == null) { Debug.LogError("[CF] No sliced sprites found."); return; }

        // Ensure folders
        string pfDir = $"{root}/Prefabs";
        if (!AssetDatabase.IsValidFolder(pfDir)) AssetDatabase.CreateFolder(root, "Prefabs");
        string metaDir = $"{root}/Meta";
        if (!AssetDatabase.IsValidFolder(metaDir)) AssetDatabase.CreateFolder(root, "Meta");
        string libDir = $"{root}/Library";
        if (!AssetDatabase.IsValidFolder(libDir)) AssetDatabase.CreateFolder(root, "Library");
        string tileDir = $"{root}/Tiles";
        if (!AssetDatabase.IsValidFolder(tileDir)) AssetDatabase.CreateFolder(root, "Tiles");

        // Create basic tile assets
        Tile groundTile = CreateTile($"{tileDir}/Tile_LowSym_Center.asset", anySprite);
        Tile platformTile = groundTile;

        int W = 96, H = 48;
        int baseY = 12;        // low baseline
        int maxBump = 4;       // small undulations only

        GameObject MakeMapGO(string name)
        {
            var go = new GameObject(name);
            var grid = go.AddComponent<Grid>(); grid.cellSize = new Vector3(1,1,0);

            var groundGO = new GameObject("Ground"); groundGO.transform.SetParent(go.transform);
            var tmG = groundGO.AddComponent<Tilemap>(); groundGO.AddComponent<TilemapRenderer>();
            var colG = groundGO.AddComponent<TilemapCollider2D>(); colG.compositeOperation = Collider2D.CompositeOperation.Merge;
            groundGO.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            groundGO.AddComponent<CompositeCollider2D>();

            var platGO = new GameObject("Platforms"); platGO.transform.SetParent(go.transform);
            var tmP = platGO.AddComponent<Tilemap>(); platGO.AddComponent<TilemapRenderer>();
            var colP = platGO.AddComponent<TilemapCollider2D>(); colP.compositeOperation = Collider2D.CompositeOperation.Merge;
            platGO.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            platGO.AddComponent<CompositeCollider2D>();

            var markers = new GameObject("Markers"); markers.transform.SetParent(go.transform);
            var left = new GameObject("LeftSpawn"); left.transform.SetParent(markers.transform);
            var right = new GameObject("RightSpawn"); right.transform.SetParent(markers.transform);
            var lbc = left.AddComponent<BoxCollider2D>(); lbc.isTrigger = true; left.transform.position = new Vector3(8, baseY+6, 0); lbc.size = new Vector2(10,4);
            var rbc = right.AddComponent<BoxCollider2D>(); rbc.isTrigger = true; right.transform.position = new Vector3(W-8, baseY+6, 0); rbc.size = new Vector2(10,4);

            return go;
        }

        void FillGround(Tilemap tm, System.Func<int,int,bool> solid)
        {
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                    if (solid(x,y)) tm.SetTile(new Vector3Int(x,y,0), groundTile);
        }
        void PlacePlatforms(Tilemap tm, IEnumerable<Vector3Int> cells)
        { foreach (var c in cells) if (c.x>=0 && c.x<W && c.y>=0 && c.y<H) tm.SetTile(c, platformTile); }

        // Helper to save prefab + meta + record
        var records = new List<(string key, string prefabPath, MapMeta meta, int weight)>();
        void SaveAll(GameObject go, string key, string[] tags, int difficulty, int weight = 1)
        {
            string pPath = $"{pfDir}/Map_{key}.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, pPath);
            GameObject.DestroyImmediate(go);

            MapMeta meta = ScriptableObject.CreateInstance<MapMeta>();
            meta.mapId = key.ToLower();
            meta.difficulty = difficulty;
            meta.tags = tags;
            string mPath = $"{metaDir}/MapMeta_{key}.asset";
            AssetDatabase.CreateAsset(meta, mPath);

            records.Add((key, pPath, meta, weight));
        }

        // --- VARIANT 1: LowFlat_SymmPlatforms ---
        {
            var go = MakeMapGO("Map_LowFlat_SymmPlatforms");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats  = go.transform.Find("Platforms").GetComponent<Tilemap>();

            // Continuous low ground
            FillGround(ground, (x,y)=> y <= baseY);

            // Symmetric mid platforms
            var cells = new List<Vector3Int>();
            for (int x = 16; x <= 32; x++) cells.Add(new Vector3Int(x, baseY+8, 0));
            for (int x = 16; x <= 32; x++) cells.Add(new Vector3Int((W-1)-x, baseY+8, 0));
            // Upper short pads
            for (int x = 22; x <= 26; x++) cells.Add(new Vector3Int(x, baseY+12, 0));
            for (int x = 22; x <= 26; x++) cells.Add(new Vector3Int((W-1)-x, baseY+12, 0));
            PlacePlatforms(plats, cells);

            SaveAll(go, "LowFlat_SymmPlatforms", new[]{"low","symmetric","platforms"}, 1);
        }

        // --- VARIANT 2: LowRidges_Symm --- (small symmetric bumps, no pits)
        {
            var go = MakeMapGO("Map_LowRidges_Symm");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats  = go.transform.Find("Platforms").GetComponent<Tilemap>();

            FillGround(ground, (x,y)=> {
                int dx = Mathf.Abs(x - W/2);
                int bump = Mathf.RoundToInt(maxBump * Mathf.Cos(dx * 0.08f));
                return y <= baseY + bump; // always above/at baseline (no holes)
            });

            var cells = new List<Vector3Int>();
            for (int x = 20; x <= 30; x++) cells.Add(new Vector3Int(x, baseY+9, 0));
            for (int x = 20; x <= 30; x++) cells.Add(new Vector3Int((W-1)-x, baseY+9, 0));
            for (int x = 40; x <= 45; x++) cells.Add(new Vector3Int(x, baseY+13, 0));
            for (int x = 40; x <= 45; x++) cells.Add(new Vector3Int((W-1)-x, baseY+13, 0));
            PlacePlatforms(plats, cells);

            SaveAll(go, "LowRidges_Symm", new[]{"low","symmetric","ridges","platforms"}, 1);
        }

        // --- VARIANT 3: LowSteps_Mirrored --- (gentle mirrored terraces)
        {
            var go = MakeMapGO("Map_LowSteps_Mirrored");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats  = go.transform.Find("Platforms").GetComponent<Tilemap>();

            FillGround(ground, (x,y)=> {
                int mx = Mathf.Min(x, (W-1)-x);        // mirror distance from edges
                int step = (mx / 12);                 // 0..
                int height = baseY + Mathf.Min(step, maxBump);
                return y <= height;
            });

            var cells = new List<Vector3Int>();
            for (int x = 18; x <= 28; x++) cells.Add(new Vector3Int(x, baseY+10, 0));
            for (int x = 18; x <= 28; x++) cells.Add(new Vector3Int((W-1)-x, baseY+10, 0));
            for (int x = 34; x <= 38; x++) cells.Add(new Vector3Int(x, baseY+12, 0));
            for (int x = 34; x <= 38; x++) cells.Add(new Vector3Int((W-1)-x, baseY+12, 0));
            PlacePlatforms(plats, cells);

            SaveAll(go, "LowSteps_Mirrored", new[]{"low","symmetric","steps","platforms"}, 1);
        }

        // --- VARIANT 4: LowBridgePads --- (continuous floor + mirrored hovering pads)
        {
            var go = MakeMapGO("Map_LowBridgePads");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats  = go.transform.Find("Platforms").GetComponent<Tilemap>();

            FillGround(ground, (x,y)=> y <= baseY);

            var cells = new List<Vector3Int>();
            // central row of pads (no hole below)
            for (int x = 40; x <= 55; x++) cells.Add(new Vector3Int(x, baseY+9, 0));
            // mirrored wings
            for (int x = 24; x <= 28; x++) cells.Add(new Vector3Int(x, baseY+11, 0));
            for (int x = 24; x <= 28; x++) cells.Add(new Vector3Int((W-1)-x, baseY+11, 0));
            // upper pair
            for (int x = 15; x <= 18; x++) cells.Add(new Vector3Int(x, baseY+14, 0));
            for (int x = 15; x <= 18; x++) cells.Add(new Vector3Int((W-1)-x, baseY+14, 0));
            PlacePlatforms(plats, cells);

            SaveAll(go, "LowBridgePads", new[]{"low","symmetric","bridges","platforms"}, 1);
        }

        // Build/extend a library asset
        string libPath = $"{libDir}/MapLibrary_LowSymmetric.asset";
        MapLibrary lib = AssetDatabase.LoadAssetAtPath<MapLibrary>(libPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<MapLibrary>(); lib.entries = new MapLibrary.Entry[0]; AssetDatabase.CreateAsset(lib, libPath); }

        var entries = new List<MapLibrary.Entry>(lib.entries ?? new MapLibrary.Entry[0]);
        foreach (var rec in records)
        {
            var entry = new MapLibrary.Entry();
            entry.name = rec.key;
            entry.mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rec.prefabPath);
            entry.meta = rec.meta;
            entry.weight = rec.weight;
            entries.Add(entry);
        }
        lib.entries = entries.ToArray();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("CrimsonFront", "LOW symmetric maps generated!\n-> Check Assets/CrimsonFrontSamples/Prefabs & Library/MapLibrary_LowSymmetric.asset", "OK");
    }

    static Tile CreateTile(string path, Sprite sp)
    {
        Tile t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = sp;
        AssetDatabase.CreateAsset(t, path);
        return t;
    }
}
#endif


