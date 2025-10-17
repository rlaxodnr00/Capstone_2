using UnityEngine;

[CreateAssetMenu(menuName="CrimsonFront/MapConfig")]
public class MapConfig : ScriptableObject
{
    [Header("Grid Size")]
    public int width = 96;
    public int height = 48;

    [Header("Ground Shape")]
    [Range(0, 1f)] public float baseHeight01 = 0.35f;
    public int amplitude = 8;
    public float noiseScale = 0.06f;
    public int octaves = 2;
    [Range(0,1f)] public float persistence = 0.5f;
    public float lacunarity = 2f;

    [Header("Spawn Zones (tile-space)")]
    public RectInt leftSpawn = new RectInt(4, 18, 10, 4);
    public RectInt rightSpawn = new RectInt(72, 18, 10, 4);

    [Header("Obstacles")]
    public int obstacleCount = 12;
    public int obstacleMinSpacing = 3;

    [Header("Random")]
    public int seed = 12345;
    public bool useTimeAsSeed = true;
}