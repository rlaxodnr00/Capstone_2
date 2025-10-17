using System.Collections.Generic;
using UnityEngine;

namespace CrimsonFront.LineTerrain
{
    /// <summary>
    /// Assembles a map by instantiating prebuilt terrain segment prefabs that each contain a LineRenderer.
    /// Segments are positioned end-to-start horizontally, preserving each segment's shape.
    /// </summary>
    public class LineTerrainFromPrefabs : MonoBehaviour
    {
        [Tooltip("Prefabs containing a LineRenderer (local X should start at 0 and end > 0).")]
        public List<GameObject> segmentPrefabs = new List<GameObject>();

        [Tooltip("Number of segments to place (inclusive).")]
        public Vector2Int segmentCountRange = new Vector2Int(4, 8);

        [Tooltip("Horizontal gap inserted between segments.")]
        public float gap = 0f;

        [Tooltip("Random seed. -1 = random every play.")]
        public int seed = 42;

        [Tooltip("Optional parent for spawned segments. If null, uses this transform.")]
        public Transform segmentsParent;

        [Tooltip("Automatically build on Start().")]
        public bool buildOnStart = true;

        System.Random rnd;

        void Start()
        {
            if (buildOnStart) Build();
        }

        [ContextMenu("Build")]
        public void Build()
        {
            if (segmentsParent == null) segmentsParent = transform;
            // Clean existing children
            for (int i = segmentsParent.childCount - 1; i >= 0; i--)
            {
                #if UNITY_EDITOR
                if (!Application.isPlaying)
                    DestroyImmediate(segmentsParent.GetChild(i).gameObject);
                else
                #endif
                Destroy(segmentsParent.GetChild(i).gameObject);
            }

            if (seed >= 0) rnd = new System.Random(seed);
            else rnd = new System.Random(Random.Range(int.MinValue, int.MaxValue));

            int count = Mathf.Clamp(rnd.Next(segmentCountRange.x, segmentCountRange.y + 1), 1, 1000);
            float cursorX = 0f;

            for (int i = 0; i < count; i++)
            {
                if (segmentPrefabs == null || segmentPrefabs.Count == 0) break;

                var prefab = segmentPrefabs[rnd.Next(0, segmentPrefabs.Count)];
                var go = Instantiate(prefab, segmentsParent);
                go.name = $"{prefab.name}_inst_{i}";

                // Find the LineRenderer in the instance
                var lr = go.GetComponentInChildren<LineRenderer>();
                if (!lr || lr.positionCount < 2)
                {
                    Debug.LogWarning($"Prefab {prefab.name} has no valid LineRenderer.");
                    continue;
                }

                // Measure local length in X
                var pts = new Vector3[lr.positionCount];
                lr.GetPositions(pts);
                float localStartX = pts[0].x;
                float localEndX = pts[pts.Length - 1].x;
                float span = localEndX - localStartX;
                if (span <= 0f) span = Mathf.Abs(span) < 0.0001f ? 1f : Mathf.Abs(span);

                // Offset instance so its first point aligns at cursorX
                var worldFirst = lr.transform.TransformPoint(pts[0]);
                float offset = cursorX - worldFirst.x;
                go.transform.position += new Vector3(offset, 0f, 0f);

                // Advance cursor
                cursorX += span + gap;

                // Optional: keep collider synced
                var sync = go.GetComponentInChildren<LineCollider2DSync>();
                if (sync) sync.SyncNow();
            }
        }
    }
}
