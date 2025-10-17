#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.IO;
using System.Collections.Generic;
#if UNITY_2D_SPRITE
using UnityEditor.U2D.Sprites;
#endif

public static class CF_SampleGenerator
{
    [MenuItem("CrimsonFront/Generate Samples (Maps, Meta, Library)")]
    public static void GenerateSamples()
    {
        string root = "Assets/CrimsonFrontSamples";
        if (!AssetDatabase.IsValidFolder(root))
            AssetDatabase.CreateFolder("Assets", "CrimsonFrontSamples");

        // 1) Import tileset from package path
        string packageTilesPath = "Assets/CrimsonFrontTerrain/Runtime/Sprites/tileset_ground_16x16.png";
        Texture2D tilesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(packageTilesPath);
        if (tilesTex == null)
        {
            Debug.LogError("Tileset not found at: " + packageTilesPath);
            return;
        }

        // Ensure proper import settings & slice 16x16
        string texPath = AssetDatabase.GetAssetPath(tilesTex);
        var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.spritePixelsPerUnit = 16;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Slice grid 16x16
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

        // Grab sliced sprites
        var sprites = AssetDatabase.LoadAllAssetsAtPath(texPath);
        Sprite center = null, top = null, left = null, right = null, tl = null, tr = null, bl = null, br = null;
        foreach (var s in sprites)
        {
            if (s is Sprite sp)
            {
                // crude mapping by index
                if (sp.name.Contains("tile_0_0")) center = sp;
                if (sp.name.Contains("tile_1_0")) top = sp;
                if (sp.name.Contains("tile_3_0")) left = sp;
                if (sp.name.Contains("tile_4_0")) right = sp;
                if (sp.name.Contains("tile_1_1")) tl = sp;
                if (sp.name.Contains("tile_2_1")) tr = sp;
                if (sp.name.Contains("tile_1_2")) bl = sp;
                if (sp.name.Contains("tile_2_2")) br = sp;
            }
        }
        if (center == null) { Debug.LogWarning("Center sprite auto-detect failed; using first sprite."); 
            foreach(var s in sprites) if (s is Sprite sp) { center = sp; break; } }

        // Helper to make a Tile asset
        Tile CreateTile(string name, Sprite sp)
        {
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = sp;
            AssetDatabase.CreateAsset(t, $"{root}/{name}.asset");
            return t;
        }

        var tCenter = CreateTile("Tile_Center", center);
        var tTop    = top ? CreateTile("Tile_Top", top) : tCenter;
        var tLeft   = left ? CreateTile("Tile_Left", left) : tCenter;
        var tRight  = right ? CreateTile("Tile_Right", right) : tCenter;

        // 2) Build three map prefabs (flat / hills / steps)
        GameObject MakeMapGO(string name, int W, int H, System.Func<int,int,bool> isGround)
        {
            var go = new GameObject(name);
            var grid = go.AddComponent<Grid>();
            var ground = new GameObject("Ground");
            ground.transform.SetParent(go.transform);
            var tm = ground.AddComponent<Tilemap>();
            var rdr = ground.AddComponent<TilemapRenderer>();
            var col = ground.AddComponent<TilemapCollider2D>();
            col.compositeOperation = Collider2D.CompositeOperation.Merge;
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            ground.AddComponent<CompositeCollider2D>();

            // paint
            for (int x = 0; x < W; x++)
            {
                for (int y = 0; y < H; y++)
                {
                    if (isGround(x,y))
                    {
                        tm.SetTile(new Vector3Int(x,y,0), tCenter);
                        // grass on top row if above empty
                        if (y+1 < H && !isGround(x,y+1))
                            tm.SetTile(new Vector3Int(x,y,0), tTop);
                    }
                }
            }

            // Spawn markers (visual only)
            var markers = new GameObject("Markers"); markers.transform.SetParent(go.transform);
            var left = new GameObject("LeftSpawn"); left.transform.SetParent(markers.transform);
            var right = new GameObject("RightSpawn"); right.transform.SetParent(markers.transform);
            var lbc = left.AddComponent<BoxCollider2D>(); lbc.isTrigger = true; left.transform.position = new Vector3(6, 20, 0);
            lbc.size = new Vector2(10,4);
            var rbc = right.AddComponent<BoxCollider2D>(); rbc.isTrigger = true; right.transform.position = new Vector3(W-10, 20, 0);
            rbc.size = new Vector2(10,4);

            return go;
        }

        int Wd = 96, Hd = 48;
        var flat = MakeMapGO("Map_Flat", Wd, Hd, (x,y) => y <= 16);
        var hills = MakeMapGO("Map_Hills", Wd, Hd, (x,y) => y <= 16 + Mathf.RoundToInt(6*Mathf.Sin(x*0.07f)));
        var steps = MakeMapGO("Map_Steps", Wd, Hd, (x,y) => y <= 12 + ((x/8)%2==0?0:6));

        // Save prefabs
        string pfDir = $"{root}/Prefabs";
        if (!AssetDatabase.IsValidFolder(pfDir)) AssetDatabase.CreateFolder(root, "Prefabs");
        string pFlat = $"{pfDir}/Map_Flat.prefab";
        string pHills= $"{pfDir}/Map_Hills.prefab";
        string pSteps= $"{pfDir}/Map_Steps.prefab";
        PrefabUtility.SaveAsPrefabAsset(flat, pFlat);
        PrefabUtility.SaveAsPrefabAsset(hills, pHills);
        PrefabUtility.SaveAsPrefabAsset(steps, pSteps);
        GameObject.DestroyImmediate(flat); GameObject.DestroyImmediate(hills); GameObject.DestroyImmediate(steps);

        // 3) Create MapMeta assets
        string metaDir = $"{root}/Meta";
        if (!AssetDatabase.IsValidFolder(metaDir)) AssetDatabase.CreateFolder(root, "Meta");
        MapMeta mFlat = ScriptableObject.CreateInstance<MapMeta>(); mFlat.mapId = "flat"; mFlat.difficulty = 1; mFlat.tags = new string[]{"flat"};
        MapMeta mHills= ScriptableObject.CreateInstance<MapMeta>(); mHills.mapId = "hills"; mHills.difficulty = 2; mHills.tags = new string[]{"hills"};
        MapMeta mSteps= ScriptableObject.CreateInstance<MapMeta>(); mSteps.mapId = "steps"; mSteps.difficulty = 2; mSteps.tags = new string[]{"steps","platform"};

        AssetDatabase.CreateAsset(mFlat,  $"{metaDir}/MapMeta_Flat.asset");
        AssetDatabase.CreateAsset(mHills, $"{metaDir}/MapMeta_Hills.asset");
        AssetDatabase.CreateAsset(mSteps, $"{metaDir}/MapMeta_Steps.asset");

        // 4) Create MapLibrary asset
        string libDir = $"{root}/Library";
        if (!AssetDatabase.IsValidFolder(libDir)) AssetDatabase.CreateFolder(root, "Library");
        MapLibrary lib = ScriptableObject.CreateInstance<MapLibrary>();
        lib.entries = new MapLibrary.Entry[3];
        lib.entries[0] = new MapLibrary.Entry(){ name="Flat",  mapPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(pFlat),  meta=mFlat,  weight=1 };
        lib.entries[1] = new MapLibrary.Entry(){ name="Hills", mapPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(pHills), meta=mHills, weight=1 };
        lib.entries[2] = new MapLibrary.Entry(){ name="Steps", mapPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(pSteps), meta=mSteps, weight=1 };

        AssetDatabase.CreateAsset(lib, $"{libDir}/MapLibrary_Default.asset");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("CrimsonFront", "Sample maps, metas, and library have been generated under Assets/CrimsonFrontSamples.", "OK");
    }
}
#endif





