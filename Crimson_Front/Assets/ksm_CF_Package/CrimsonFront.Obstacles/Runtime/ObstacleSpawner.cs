using System.Collections.Generic;
using UnityEngine;

namespace CrimsonFront.Obstacles
{
    /// <summary>
    /// Grid(셀) 부모 아래에 장애물을 무작위 배치하는 간단한 스포너.
    /// 맵 생성 직후 SpawnNow()를 1회 호출하세요.
    /// </summary>
    public class ObstacleSpawner : MonoBehaviour
    {
        [Header("Sources")]
        [Tooltip("Grid의 부모 Transform (셀들이 자식으로 있음)")]
        public Transform gridParent;

        [Tooltip("배치에 사용할 장애물 프리팹들")]
        public GameObject[] obstaclePrefabs;

        [Header("Sampling")]
        [Range(0f, 1f)] public float spawnChance = 0.2f;
        [Min(0)] public int maxObstacles = 12;

        [Header("Variation")]
        public bool parentToCell = true;
        public bool randomYRotation = true;   // 2D면 Z축으로 변경하세요.
        public Vector2 positionJitter = new Vector2(0.1f, 0.1f);

        [Header("Exclusions")]
        [Tooltip("이 지점들 주변 반경에는 스폰하지 않음 (플레이어 시작 위치 등)")]
        public List<Transform> excludePoints = new List<Transform>();
        public float excludeRadius = 1.0f;

        [Tooltip("씬상의 금지영역(콜라이더)이 있으면 활성화")]
        public bool respectNoSpawnZones = true;
        public LayerMask noSpawnLayers;

        [Tooltip("이 태그를 가진 셀은 건너뜀 (예: 'NoObstacleCell')")]
        public string skipCellTag = "";

        // 내부 관리
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly System.Random _rng = new System.Random();

        [ContextMenu("Spawn Now")]
        public void SpawnNow()
        {
            if (gridParent == null || obstaclePrefabs == null || obstaclePrefabs.Length == 0)
            {
                Debug.LogWarning("[ObstacleSpawner] gridParent 또는 obstaclePrefabs가 비어있습니다.");
                return;
            }

            ClearObstacles();

            int spawned = 0;
            // 셀 순서를 섞어서 편향 방지
            var cells = new List<Transform>();
            foreach (Transform t in gridParent) cells.Add(t);
            Shuffle(cells);

            foreach (var cell in cells)
            {
                if (spawned >= maxObstacles) break;
                if (!cell.gameObject.activeInHierarchy) continue;
                if (!string.IsNullOrEmpty(skipCellTag) && cell.CompareTag(skipCellTag)) continue;

                // 확률 필터
                if (Random.value > spawnChance) continue;

                Vector3 spawnPos = cell.position + new Vector3(
                    Random.Range(-positionJitter.x, positionJitter.x),
                    Random.Range(-positionJitter.y, positionJitter.y),
                    0f);

                // 제외 포인트 반경 체크
                if (excludePoints != null && excludePoints.Count > 0)
                {
                    bool nearExcluded = false;
                    foreach (var p in excludePoints)
                    {
                        if (p == null) continue;
                        if (Vector3.SqrMagnitude(spawnPos - p.position) <= excludeRadius * excludeRadius)
                        {
                            nearExcluded = true; break;
                        }
                    }
                    if (nearExcluded) continue;
                }

                // 금지 구역(콜라이더) 체크 - 2D/3D 둘 다 지원 (필요한 쪽만 쓰임)
                if (respectNoSpawnZones)
                {
                    // 2D
                    var hit2D = Physics2D.OverlapPoint(spawnPos, noSpawnLayers);
                    if (hit2D) continue;
                    // 3D
                    var hit3D = Physics.OverlapSphere(spawnPos, 0.05f, noSpawnLayers);
                    if (hit3D != null && hit3D.Length > 0) continue;
                }

                // 프리팹 선택 & 생성
                int idx = Random.Range(0, obstaclePrefabs.Length);
                var prefab = obstaclePrefabs[idx];
                if (prefab == null) continue;

                var rot = Quaternion.identity;
                if (randomYRotation) rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f); // 2D면 Z축

                GameObject inst = Instantiate(prefab, spawnPos, rot);
                _spawned.Add(inst);

                if (parentToCell) inst.transform.SetParent(cell);

                spawned++;
            }
        }

        [ContextMenu("Clear Obstacles")]
        public void ClearObstacles()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var go = _spawned[i];
                if (go != null) DestroyImmediate(go);
            }
            _spawned.Clear();
        }

        private void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}