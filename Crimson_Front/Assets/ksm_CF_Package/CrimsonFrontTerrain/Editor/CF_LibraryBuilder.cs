#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Linq;
using System.Collections.Generic;

public class CF_LibraryBuilder : EditorWindow
{
    [System.Serializable]
    public class TempEntry
    {
        public string name;
        public GameObject mapPrefab;
        public MapMeta meta;
        public int weight = 1;
    }

    List<TempEntry> entries = new List<TempEntry>();
    Vector2 scroll;
    string saveFolder = "Assets/CrimsonFrontSamples/Library";
    string saveName = "MapLibrary_Custom.asset";

    // Filters
    string[] requiredTags = new string[0];
    int minDifficulty = 1;
    int maxDifficulty = 3;

    // Sources
    Object existingLibraryObj; // MapLibrary
    DefaultAsset metaFolder;   // folder containing MapMeta assets (e.g., Assets/CrimsonFrontSamples/Meta)
    DefaultAsset prefabFolder; // folder containing prefabs (e.g., Assets/CrimsonFrontSamples/Prefabs)

    [MenuItem("CrimsonFront/Library Builder")]
    public static void Open()
    {
        var win = GetWindow<CF_LibraryBuilder>("Library Builder");
        win.minSize = new Vector2(600, 420);
        win.Show();
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Build a new MapLibrary", EditorStyles.boldLabel);

        EditorGUILayout.Space(6);
        DrawSaveSection();
        EditorGUILayout.Space(8);
        DrawSourceSection();
        EditorGUILayout.Space(8);
        DrawFilterSection();
        EditorGUILayout.Space(8);
        DrawEntriesSection();

        EditorGUILayout.Space(8);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("New Empty List"))
            {
                entries.Clear();
            }
            if (GUILayout.Button("Add Selected (Prefabs or MapMeta)"))
            {
                AddFromSelection();
            }
            if (GUILayout.Button("Import From Existing Library"))
            {
                ImportFromExisting();
            }
            if (GUILayout.Button("Scan Folders by Filter"))
            {
                ScanFoldersByFilter();
            }
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(entries.Count == 0))
            {
                if (GUILayout.Button("Save MapLibrary"))
                {
                    SaveLibrary();
                }
            }
        }
    }

    void DrawSaveSection()
    {
        EditorGUILayout.LabelField("Save Target", EditorStyles.miniBoldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            saveFolder = EditorGUILayout.TextField("Folder", saveFolder);
            if (GUILayout.Button("Pick", GUILayout.Width(64)))
            {
                string p = EditorUtility.OpenFolderPanel("Pick folder within project", "Assets", "");
                if (!string.IsNullOrEmpty(p))
                {
                    if (p.StartsWith(Application.dataPath))
                    {
                        saveFolder = "Assets" + p.Substring(Application.dataPath.Length);
                    }
                    else EditorUtility.DisplayDialog("Invalid", "Pick a folder under this project's Assets/", "OK");
                }
            }
        }
        saveName = EditorGUILayout.TextField("File Name", saveName);
    }

    void DrawSourceSection()
    {
        EditorGUILayout.LabelField("Sources (optional)", EditorStyles.miniBoldLabel);
        existingLibraryObj = EditorGUILayout.ObjectField("Existing Library", existingLibraryObj, typeof(MapLibrary), false);
        metaFolder = (DefaultAsset)EditorGUILayout.ObjectField("Meta Folder", metaFolder, typeof(DefaultAsset), false);
        prefabFolder = (DefaultAsset)EditorGUILayout.ObjectField("Prefab Folder", prefabFolder, typeof(DefaultAsset), false);
        EditorGUILayout.HelpBox("Tips:\n• Meta Folder: place with MapMeta assets (e.g., Assets/CrimsonFrontSamples/Meta)\n• Prefab Folder: matching map prefabs (e.g., Assets/CrimsonFrontSamples/Prefabs)\n• 'Scan Folders by Filter' finds pairs of prefab+meta by name or mapId.", MessageType.Info);
    }

    void DrawFilterSection()
    {
        EditorGUILayout.LabelField("Filter (for scanning)", EditorStyles.miniBoldLabel);
        minDifficulty = EditorGUILayout.IntField("Min Difficulty", minDifficulty);
        maxDifficulty = EditorGUILayout.IntField("Max Difficulty", maxDifficulty);

        EditorGUILayout.LabelField("Required Tags (ALL must match)");
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+", GUILayout.Width(24)))
            {
                var list = requiredTags.ToList();
                list.Add("");
                requiredTags = list.ToArray();
            }
            if (GUILayout.Button("-", GUILayout.Width(24)))
            {
                var list = requiredTags.ToList();
                if (list.Count > 0) list.RemoveAt(list.Count - 1);
                requiredTags = list.ToArray();
            }
        }
        for (int i = 0; i < requiredTags.Length; i++)
        {
            requiredTags[i] = EditorGUILayout.TextField($"Tag {i+1}", requiredTags[i]);
        }
    }

    void DrawEntriesSection()
    {
        EditorGUILayout.LabelField($"Entries ({entries.Count})", EditorStyles.miniBoldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.Height(200));
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    e.name = EditorGUILayout.TextField("Name", e.name);
                    e.weight = EditorGUILayout.IntSlider("Weight", e.weight, 0, 10);
                }
                e.mapPrefab = (GameObject)EditorGUILayout.ObjectField("Map Prefab", e.mapPrefab, typeof(GameObject), false);
                e.meta = (MapMeta)EditorGUILayout.ObjectField("Map Meta", e.meta, typeof(MapMeta), false);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Up", GUILayout.Width(48)) && i > 0) { var tmp = entries[i-1]; entries[i-1] = e; entries[i] = tmp; }
                    if (GUILayout.Button("Down", GUILayout.Width(48)) && i < entries.Count-1) { var tmp = entries[i+1]; entries[i+1] = e; entries[i] = tmp; }
                    if (GUILayout.Button("Remove", GUILayout.Width(72))) { entries.RemoveAt(i); i--; continue; }
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    void AddFromSelection()
    {
        var objs = Selection.objects;
        if (objs == null || objs.Length == 0) return;

        foreach (var o in objs)
        {
            if (o is GameObject go) // prefab
            {
                entries.Add(new TempEntry { name = go.name, mapPrefab = go, meta = null, weight = 1 });
            }
            else if (o is MapMeta meta) // meta asset
            {
                // try find prefab with similar name
                GameObject prefab = FindPrefabByMeta(meta);
                entries.Add(new TempEntry { name = string.IsNullOrEmpty(meta.mapId) ? meta.name : meta.mapId, mapPrefab = prefab, meta = meta, weight = 1 });
            }
        }
    }

    void ImportFromExisting()
    {
        var lib = existingLibraryObj as MapLibrary;
        if (lib == null) { EditorUtility.DisplayDialog("No Library", "Assign an existing MapLibrary asset first.", "OK"); return; }
        if (lib.entries == null) return;
        foreach (var e in lib.entries)
        {
            if (e == null) continue;
            entries.Add(new TempEntry { name = e.name, mapPrefab = e.mapPrefab, meta = e.meta, weight = e.weight });
        }
    }

    void ScanFoldersByFilter()
    {
        var metas = FindAssetsInFolder<MapMeta>(metaFolder);
        var prefabs = FindAssetsInFolder<GameObject>(prefabFolder);

        int added = 0;
        foreach (var meta in metas)
        {
            if (!PassesFilter(meta)) continue;
            var prefab = FindMatchingPrefab(meta, prefabs);
            if (prefab == null) continue;
            entries.Add(new TempEntry { name = string.IsNullOrEmpty(meta.mapId) ? meta.name : meta.mapId, mapPrefab = prefab, meta = meta, weight = 1 });
            added++;
        }
        EditorUtility.DisplayDialog("Scan Folders", $"Added {added} entries.", "OK");
    }

    bool PassesFilter(MapMeta meta)
    {
        if (meta == null) return false;
        if (meta.difficulty < minDifficulty || meta.difficulty > maxDifficulty) return false;
        if (requiredTags != null && requiredTags.Length > 0)
        {
            if (meta.tags == null) return false;
            foreach (var t in requiredTags)
            {
                if (string.IsNullOrEmpty(t)) continue;
                if (!meta.tags.Contains(t)) return false;
            }
        }
        return true;
    }

    GameObject FindMatchingPrefab(MapMeta meta, List<GameObject> prefabs)
    {
        // Try by normalized key: Map_{MetaName or mapId}.prefab
        string key = string.IsNullOrEmpty(meta.mapId) ? meta.name : meta.mapId;
        key = key.Replace("Map_", "").Replace("map_", "");
        string[] tryNames = new string[] { "Map_" + key, key, meta.name };
        foreach (var p in prefabs)
        {
            if (p == null) continue;
            foreach (var n in tryNames)
            {
                if (p.name.Equals(n, System.StringComparison.OrdinalIgnoreCase))
                    return p;
            }
        }
        return null;
    }

    GameObject FindPrefabByMeta(MapMeta meta)
    {
        // Best effort: search all prefabs in project with similar name
        string key = string.IsNullOrEmpty(meta.mapId) ? meta.name : meta.mapId;
        string[] guids = AssetDatabase.FindAssets("t:prefab " + key);
        foreach (var g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p != null) return p;
        }
        return null;
    }

    List<T> FindAssetsInFolder<T>(DefaultAsset folder) where T : Object
    {
        var list = new List<T>();
        string path = (folder != null) ? AssetDatabase.GetAssetPath(folder) : "Assets";
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { path });
        foreach (var g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var a = AssetDatabase.LoadAssetAtPath<T>(p);
            if (a != null) list.Add(a);
        }
        return list;
    }

    void SaveLibrary()
    {
        if (!AssetDatabase.IsValidFolder(saveFolder))
        {
            // attempt to create the folder structure
            string[] parts = saveFolder.Split('/');
            string acc = "";
            for (int i=0;i<parts.Length;i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                if (i==0 && parts[i] != "Assets") { EditorUtility.DisplayDialog("Invalid Folder", "Path must start with Assets/", "OK"); return; }
                if (i==0) { acc = "Assets"; continue; }
                string next = acc + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(acc, parts[i]);
                acc = next;
            }
        }

        var lib = ScriptableObject.CreateInstance<MapLibrary>();
        lib.entries = entries.Select(e => new MapLibrary.Entry { name = e.name, mapPrefab = e.mapPrefab, meta = e.meta, weight = Mathf.Max(0, e.weight) }).ToArray();

        string path = saveFolder.TrimEnd('/') + "/" + saveName;
        AssetDatabase.CreateAsset(lib, path);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Saved", "MapLibrary saved to:\n" + path, "OK");
        EditorGUIUtility.PingObject(lib);
    }
}
#endif
