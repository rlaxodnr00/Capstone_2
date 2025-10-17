#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;
#if UNITY_2D_SPRITE
using UnityEditor.U2D.Sprites;
#endif

public static class CF_SymmetricMapsGenerator
{
    [MenuItem("CrimsonFront/Generate MORE Symmetric Maps (+Platforms)")]
    public static void GenerateMore()
    {
        string root = "Assets/CrimsonFrontSamples";
        if (!AssetDatabase.IsValidFolder(root))
            AssetDatabase.CreateFolder("Assets", "CrimsonFrontSamples");

        // Tileset expect path (from previous package)
        string tilesPath = "Assets/CrimsonFrontTerrain/Runtime/Sprites/tileset_ground_16x16.png";
        Texture2D tilesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(tilesPath);
        if (tilesTex == null)
        {
            Debug.LogError("[CF] Tileset not found at " + tilesPath + ". Import main package first.");
            return;
        }

        // Ensure sliced as Multiple 16x16
        var importer = (TextureImporter)AssetImporter.GetAtPath(tilesPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.spritePixelsPerUnit = 16;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Slice grid 16x16 if not sliced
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

        // Pick first sprite as tile graphic (simple)
        Sprite anySprite = null;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(tilesPath))
            if (a is Sprite sp) { anySprite = sp; break; }

        if (anySprite == null) { Debug.LogError("[CF] Could not find any sliced sprites."); return; }

        // Create basic Tile assets (center/top)
        string tileDir = $"{root}/Tiles";
        if (!AssetDatabase.IsValidFolder(tileDir)) AssetDatabase.CreateFolder(root, "Tiles");
        Tile centerTile = CreateTile($"{tileDir}/Tile_Center.asset", anySprite);
        Tile topTile    = centerTile;

        // Ensure folders
        string pfDir = $"{root}/Prefabs";
        if (!AssetDatabase.IsValidFolder(pfDir)) AssetDatabase.CreateFolder(root, "Prefabs");
        string metaDir = $"{root}/Meta";
        if (!AssetDatabase.IsValidFolder(metaDir)) AssetDatabase.CreateFolder(root, "Meta");
        string libDir = $"{root}/Library";
        if (!AssetDatabase.IsValidFolder(libDir)) AssetDatabase.CreateFolder(root, "Library");

        int W = 96, H = 48;

        // Helpers to build maps
        GameObject MakeMapGO(string name)
        {
            var go = new GameObject(name);
            var grid = go.AddComponent<Grid>();
            grid.cellSize = new Vector3(1,1,0);

            // Ground
            var ground = new GameObject("Ground"); ground.transform.SetParent(go.transform);
            var tmG = ground.AddComponent<Tilemap>();
            ground.AddComponent<TilemapRenderer>();
            var colG = ground.AddComponent<TilemapCollider2D>(); colG.compositeOperation = Collider2D.CompositeOperation.Merge;
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            ground.AddComponent<CompositeCollider2D>();

            // Platforms (floating)
            var plats = new GameObject("Platforms"); plats.transform.SetParent(go.transform);
            var tmP = plats.AddComponent<Tilemap>();
            plats.AddComponent<TilemapRenderer>();
            var colP = plats.AddComponent<TilemapCollider2D>(); colP.compositeOperation = Collider2D.CompositeOperation.Merge;
            plats.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            plats.AddComponent<CompositeCollider2D>();

            // Spawn gizmos
            var markers = new GameObject("Markers"); markers.transform.SetParent(go.transform);
            var left = new GameObject("LeftSpawn"); left.transform.SetParent(markers.transform);
            var right = new GameObject("RightSpawn"); right.transform.SetParent(markers.transform);
            var lbc = left.AddComponent<BoxCollider2D>(); lbc.isTrigger = true; left.transform.position = new Vector3(10, 18, 0); lbc.size = new Vector2(10,4);
            var rbc = right.AddComponent<BoxCollider2D>(); rbc.isTrigger = true; right.transform.position = new Vector3(W-10, 18, 0); rbc.size = new Vector2(10,4);

            return go;
        }

        void PaintGround(Tilemap tm, System.Func<int,int,bool> solid)
        {
            for (int x = 0; x < W; x++)
            {
                for (int y = 0; y < H; y++)
                {
                    if (solid(x,y)) tm.SetTile(new Vector3Int(x,y,0), centerTile);
                }
            }
        }
        void PaintPlatforms(Tilemap tm, IEnumerable<Vector3Int> cells)
        {
            foreach (var c in cells) if (c.x>=0 && c.x<W && c.y>=0 && c.y<H) tm.SetTile(c, topTile);
        }

        // Map A: Symmetric Arena (raised edges, central dip)
        {
            var go = MakeMapGO("Map_SymmArena");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats = go.transform.Find("Platforms").GetComponent<Tilemap>();

            PaintGround(ground, (x,y) => {
                int baseY = 14;
                // bowl shape
                int rim = 6;
                int dx = Mathf.Abs(x - W/2);
                int offset = Mathf.Clamp(rim - dx/8, 0, rim);
                return y <= baseY + offset;
            });
            // floating bridges
            var cells = new List<Vector3Int>();
            for (int x = 20; x <= 30; x++) cells.Add(new Vector3Int(x, 26, 0));
            for (int x = W-31; x <= W-21; x++) cells.Add(new Vector3Int(x, 26, 0));
            PaintPlatforms(plats, cells);

            SaveAll(go, "SymmArena", metaDir, pfDir, new[]{"symmetric","arena"}, 2);
        }

        // Map B: Two Towers (symmetric pillars + mid air steps)
        {
            var go = MakeMapGO("Map_TwoTowers");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats = go.transform.Find("Platforms").GetComponent<Tilemap>();

            PaintGround(ground, (x,y) => {
                if (y <= 12) return true; // base floor
                // left tower
                if (x >= 18 && x <= 26 && y <= 30) return true;
                // right tower
                if (x >= W-27 && x <= W-19 && y <= 30) return true;
                return false;
            });
            var cells = new List<Vector3Int>();
            // stepped platforms between towers
            for (int i=0;i<6;i++)
            {
                cells.Add(new Vector3Int(28 + i*4, 18 + i*2, 0));
                cells.Add(new Vector3Int(W-29 - i*4, 18 + i*2, 0));
            }
            PaintPlatforms(plats, cells);

            SaveAll(go, "TwoTowers", metaDir, pfDir, new[]{"symmetric","towers","platforms"}, 2);
        }

        // Map C: Central Bridge (gap in middle + bridge platforms)
        {
            var go = MakeMapGO("Map_CentralBridge");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats = go.transform.Find("Platforms").GetComponent<Tilemap>();

            PaintGround(ground, (x,y) => {
                if (y <= 12)
                {
                    // central pit
                    if (x >= W/2 - 10 && x <= W/2 + 10) return false;
                    return true;
                }
                return false;
            });
            var cells = new List<Vector3Int>();
            // 3-tier central bridges
            for (int x = W/2 - 12; x <= W/2 + 12; x++)
            {
                cells.Add(new Vector3Int(x, 18, 0));
                if (x % 2 == 0) cells.Add(new Vector3Int(x, 22, 0));
            }
            PaintPlatforms(plats, cells);

            SaveAll(go, "CentralBridge", metaDir, pfDir, new[]{"symmetric","bridge","gap"}, 2);
        }

        // Map D: Islands (two high islands with floating connectors)
        {
            var go = MakeMapGO("Map_Islands");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats = go.transform.Find("Platforms").GetComponent<Tilemap>();

            PaintGround(ground, (x,y) => {
                // left island
                if (x>=10 && x<=26 && y <= 12 + Mathf.RoundToInt(6*Mathf.Sin((x-10)*0.3f))) return true;
                // right island
                if (x>=W-27 && x<=W-11 && y <= 12 + Mathf.RoundToInt(6*Mathf.Sin((x-(W-27))*0.3f))) return true;
                return false;
            });
            var cells = new List<Vector3Int>();
            // floating chain between islands
            for (int i=0;i<8;i++)
            {
                int x = 30 + i*4;
                int y = 22 + ((i%2==0)?0:2);
                cells.Add(new Vector3Int(x, y, 0));
                cells.Add(new Vector3Int(W-1 - x, y, 0));
            }
            PaintPlatforms(plats, cells);
            SaveAll(go, "Islands", metaDir, pfDir, new[]{"symmetric","islands","platforms"}, 2);
        }

        // Map E: Terraced (mirrored terraces)
        {
            var go = MakeMapGO("Map_Terraced");
            var ground = go.transform.Find("Ground").GetComponent<Tilemap>();
            var plats = go.transform.Find("Platforms").GetComponent<Tilemap>();

            PaintGround(ground, (x,y) => {
                int baseY = 10;
                int terr = (x/8)%4; // 0..3
                int height = baseY + terr*3;
                // mirror around center
                int mx = Mathf.Min(x, (W-1)-x);
                int bonus = (mx/16);
                return y <= height + bonus;
            });
            // add symmetric floating ledges
            var cells = new List<Vector3Int>();
            for (int i=0;i<6;i++)
            {
                cells.Add(new Vector3Int(12 + i*6, 26, 0));
                cells.Add(new Vector3Int(W-13 - i*6, 26, 0));
            }
            PaintPlatforms(plats, cells);
            SaveAll(go, "Terraced", metaDir, pfDir, new[]{"symmetric","terrace"}, 1);
        }

        // Extend or create library asset
        string libPath = $"{libDir}/MapLibrary_Extended.asset";
        MapLibrary lib = AssetDatabase.LoadAssetAtPath<MapLibrary>(libPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<MapLibrary>(); lib.entries = new MapLibrary.Entry[0]; AssetDatabase.CreateAsset(lib, libPath); }

        // Append newly created maps
        var newEntries = new List<MapLibrary.Entry>(lib.entries ?? new MapLibrary.Entry[0]);
        void AddToLibrary(string keyName, string prefabPath, MapMeta meta, int weight)
        {
            var entry = new MapLibrary.Entry();
            entry.name = keyName;
            entry.mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            entry.meta = meta;
            entry.weight = weight;
            newEntries.Add(entry);
        }

        foreach (var rec in _savedRecords)
        {
            AddToLibrary(rec.name, rec.prefabPath, rec.meta, rec.weight);
        }
        lib.entries = newEntries.ToArray();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("CrimsonFront", "More symmetric/platform maps generated!\n-> Check Assets/CrimsonFrontSamples/Prefabs & Library/MapLibrary_Extended.asset", "OK");
        _savedRecords.Clear();
    }

    // --- helpers ---
    static Tile CreateTile(string path, Sprite sp)
    {
        Tile t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = sp;
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    class SavedRec
    {
        public string name;
        public string prefabPath;
        public MapMeta meta;
        public int weight;
    }
    static List<SavedRec> _savedRecords = new List<SavedRec>();

    static void SaveAll(GameObject go, string key, string metaDir, string pfDir, string[] tags, int difficulty, int weight=1)
    {
        string pPath = $"{pfDir}/Map_{key}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, pPath);
        GameObject.DestroyImmediate(go);

        // Meta
        MapMeta meta = ScriptableObject.CreateInstance<MapMeta>();
        meta.mapId = key.ToLower();
        meta.difficulty = difficulty;
        meta.tags = tags;
        string mPath = $"{metaDir}/MapMeta_{key}.asset";
        AssetDatabase.CreateAsset(meta, mPath);

        _savedRecords.Add(new SavedRec{ name=key, prefabPath=pPath, meta=meta, weight=weight });
    }
}
#endif


