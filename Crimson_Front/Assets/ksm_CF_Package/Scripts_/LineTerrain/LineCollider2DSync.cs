using System.Linq;
using UnityEngine;

namespace CrimsonFront.LineTerrain
{
    /// <summary>
    /// Optional helper: keeps an EdgeCollider2D in sync with a LineRenderer's points.
    /// Add this to the same GameObject as LineRenderer and (optionally) EdgeCollider2D.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [DisallowMultipleComponent]
    public class LineCollider2DSync : MonoBehaviour
    {
        [Tooltip("Create EdgeCollider2D automatically if missing.")]
        public bool createIfMissing = true;

        [Tooltip("Extra down offset for collider to avoid hovering.")]
        public float colliderYOffset = 0f;

        LineRenderer lr;
        EdgeCollider2D edge;

        void Awake()
        {
            lr = GetComponent<LineRenderer>();
            edge = GetComponent<EdgeCollider2D>();
            if (!edge && createIfMissing)
                edge = gameObject.AddComponent<EdgeCollider2D>();
        }

        public void SyncNow()
        {
            if (!lr) lr = GetComponent<LineRenderer>();
            if (!edge) edge = GetComponent<EdgeCollider2D>();
            if (!lr || !edge) return;

            var pts3 = new Vector3[lr.positionCount];
            lr.GetPositions(pts3);

            // Convert to local 2D points
            var pts2 = pts3.Select(p3 => (Vector2)transform.InverseTransformPoint(p3) + Vector2.down * colliderYOffset).ToArray();
            if (pts2.Length >= 2)
                edge.SetPoints(pts2.ToList());
        }

        void LateUpdate()
        {
            // Keep simple & robust: update each frame.
            SyncNow();
        }
    }
}
