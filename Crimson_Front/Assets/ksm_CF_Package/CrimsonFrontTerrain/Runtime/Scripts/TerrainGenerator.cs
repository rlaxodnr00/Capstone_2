using UnityEngine;
using UnityEngine.Tilemaps;
using System;

public class TerrainGenerator : MonoBehaviour
{
    [Header("References")]
    public Tilemap groundTilemap;
    public TileBase groundTile;
    public MapConfig config;

    int _seed;

    void Awake()
    {
        if (config == null) { Debug.LogError("MapConfig not assigned"); return; }
        _seed = config.useTimeAsSeed ? Environment.TickCount : config.seed;
        Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (groundTilemap == null || groundTile == null)
        {
            Debug.LogError("Assign groundTilemap & groundTile.");
            return;
        }

        groundTilemap.ClearAllTiles();

        int W = config.width;
        int H = config.height;
        System.Random rng = new System.Random(_seed);

        int[] heights = new int[W];
        float baseH = config.baseHeight01 * H;

        for (int x = 0; x < W; x++)
        {
            float noiseVal = 0f;
            float freq = config.noiseScale;
            float amp  = 1f;
            float totalAmp = 0f;

            float nx = (x + rng.Next(-9999, 9999)) * freq;
            for (int o = 0; o < config.octaves; o++)
            {
                noiseVal += (Mathf.PerlinNoise(nx, _seed * 0.001f + o * 10f) * 2f - 1f) * amp;
                totalAmp += amp;
                amp *= config.persistence;
                nx  *= config.lacunarity;
            }
            noiseVal /= Mathf.Max(0.0001f, totalAmp);

            int h = Mathf.Clamp(Mathf.RoundToInt(baseH + noiseVal * config.amplitude), 2, H - 2);
            heights[x] = h;
        }

        BoundsInt bounds = new BoundsInt(0, 0, 0, W, H, 1);
        TileBase[] tiles = new TileBase[W * H];

        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                bool belowSurface = (y <= heights[x]);
                tiles[(y * W) + x] = belowSurface ? groundTile : null;
            }
        }

        ClearRect(tiles, W, config.leftSpawn);
        ClearRect(tiles, W, config.rightSpawn);

        groundTilemap.SetTilesBlock(bounds, tiles);

        FlattenSpawnPad(config.leftSpawn, heights);
        FlattenSpawnPad(config.rightSpawn, heights);
        ApplyHeightsToTilemap(heights, W, H);
    }

    void ClearRect(TileBase[] tiles, int W, RectInt r)
    {
        for (int x = r.xMin; x < r.xMax; x++)
            for (int y = r.yMin; y < r.yMax; y++)
                if (x >= 0 && x < W && y >= 0 && y < r.yMax)
                    tiles[(y * W) + x] = null;
    }

    void FlattenSpawnPad(RectInt r, int[] heights)
    {
        int floorY = r.yMin - 1;
        for (int x = r.xMin; x < r.xMax; x++)
        {
            if (x >= 0 && x < heights.Length)
                heights[x] = Mathf.Max(heights[x], floorY);
        }
    }

    void ApplyHeightsToTilemap(int[] heights, int W, int H)
    {
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y <= heights[x] && y < H; y++)
            {
                Vector3Int pos = new Vector3Int(x, y, 0);
                if (!groundTilemap.HasTile(pos))
                    groundTilemap.SetTile(pos, groundTile);
            }
        }
    }
}