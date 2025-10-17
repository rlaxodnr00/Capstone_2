using UnityEngine;

namespace CrimsonFront.Obstacles
{
    [RequireComponent(typeof(Collider2D))]
    public class NoSpawnZone2D : MonoBehaviour
    {
        // 존재 자체가 금지 레이어 마커 역할을 합니다.
        // 오브젝트의 레이어를 ObstacleSpawner.noSpawnLayers에 포함시키세요.
        private void OnDrawGizmos()
        {
            var col = GetComponent<Collider2D>();
            if (!col) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.25f);
            var box = col as BoxCollider2D;
            if (box) Gizmos.DrawCube(box.offset, box.size);
        }
    }
}