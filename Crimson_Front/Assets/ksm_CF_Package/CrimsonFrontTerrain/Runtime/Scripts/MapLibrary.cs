using UnityEngine;

[CreateAssetMenu(menuName="CrimsonFront/MapLibrary")]
public class MapLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string name;
        public GameObject mapPrefab;
        public MapMeta meta;
        public int weight = 1;
    }

    public Entry[] entries;
}