using UnityEngine;
using UnityEngine.Tilemaps;

public class ObstacleSpawner : MonoBehaviour
{
    public Tilemap groundTilemap;
    public GameObject[] obstaclePrefabs;
    public MapConfig config;

    public void Spawn()
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0 || groundTilemap == null || config == null) return;

        int placed = 0;
        int lastX = -999;
        int W = config.width;
        int H = config.height;

        for (int x = 2; x < W - 2 && placed < config.obstacleCount; x++)
        {
            if ((x >= config.leftSpawn.xMin && x < config.leftSpawn.xMax) ||
                (x >= config.rightSpawn.xMin && x < config.rightSpawn.xMax))
                continue;

            int yTop = -1;
            for (int y = H-1; y >= 0; y--)
            {
                if (groundTilemap.HasTile(new Vector3Int(x, y, 0)))
                {
                    yTop = y; break;
                }
            }
            if (yTop < 0) continue;
            if (Mathf.Abs(x - lastX) < config.obstacleMinSpacing) continue;

            var prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            var go = GameObject.Instantiate(prefab, new Vector3(x + 0.5f, yTop + 1f, 0), Quaternion.identity, transform);
            lastX = x;
            placed++;
        }
    }

    void Start()
    {
        Spawn();
    }
}