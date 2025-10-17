using UnityEngine;

[CreateAssetMenu(menuName="CrimsonFront/MapMeta")]
public class MapMeta : ScriptableObject
{
    public string mapId;
    public Sprite preview;

    [Header("Spawn zones (tile coords)")]
    public RectInt leftSpawn = new RectInt(4, 18, 10, 4);
    public RectInt rightSpawn = new RectInt(72, 18, 10, 4);

    [Header("Matchmaking tags")]
    public int difficulty = 1;
    public string[] tags;

    [TextArea]
    public string notes;
}