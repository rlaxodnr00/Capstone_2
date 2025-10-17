using System.Collections.Generic;
using UnityEngine;

namespace CrimsonFront.LineTerrain
{
    /// <summary>
    /// 2D terrain generator using a LineRenderer (no grid).
    /// Adds: total width control, min/max height clamp, and optional smoothing.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [DisallowMultipleComponent]
    public class LineTerrainGenerator : MonoBehaviour
    {
        public enum SegmentKind { Flat, GentleHill, SteepHill }
        public enum StopMode { BySegments, ByWidth }
        public enum SmoothingMode { None, MovingAverage, Chaikin }

        [System.Serializable]
        public struct SegmentSettings
        {
            [Tooltip("Type of segment to generate.")]
            public SegmentKind kind;
            [Tooltip("Number of points in this segment when StopMode = BySegments.")]
            public int pointCount;
            [Tooltip("Min Y delta per step (units/step). Negative allows downhill.")]
            public float minStepDY;
            [Tooltip("Max Y delta per step (units/step).")]
            public float maxStepDY;
            [Tooltip("Perlin noise scale along X. 0 = disabled.")]
            public float noiseScale;
            [Tooltip("Amplitude of Perlin noise added to step delta.")]
            public float noiseAmplitude;
        }

        [Header("Global")]
        [Header("Random Seed")]
        [Tooltip("시드를 Inspector에서 직접 지정할지, 매번 무작위로 생성할지 선택합니다.")]
        public bool randomizeSeedEachPlay = false;

        [Tooltip("randomizeSeedEachPlay가 꺼져있을 때만 적용됩니다. -1을 주면 자동으로 무작위.")]
        public int seed = 1234;

        [Tooltip("Distance in world units between consecutive points on X.")]
        public float xStep = 1f;
        [Tooltip("Starting Y value (world units).")]
        public float startY = 0f;

        [Tooltip("How generation stops. BySegments uses totalSegments; ByWidth uses totalWidth.")]
        public StopMode stopMode = StopMode.ByWidth;

        [Tooltip("Only used when StopMode = BySegments.")]
        public int totalSegments = 6;

        [Tooltip("Only used when StopMode = ByWidth. Total width in world units to generate.")]
        public float totalWidth = 100f;

        [Tooltip("When true, picks segment types randomly using weights. When false, cycles the presets order flat->gentle->steep.")]
        public bool randomizeSegments = true;

        [Tooltip("How many points to cap the line at to avoid huge meshes. 0 = unlimited.")]
        public int hardPointLimit = 0;

        [Tooltip("Automatically generate on Start().")]
        public bool generateOnStart = true;

        [Header("Height Limits")]
        [Tooltip("Clamp Y within these bounds during generation.")]
        public float minHeight = -10f;
        public float maxHeight = 10f;

        [Header("Segment Weights & Presets")]
        [Tooltip("Probability weights when randomizeSegments = true. (Flat, Gentle, Steep)")]
        public Vector3 segmentWeights = new Vector3(2, 3, 1);

        public SegmentSettings flatPreset = new SegmentSettings
        {
            kind = SegmentKind.Flat,
            pointCount = 25,
            minStepDY = -0.1f,
            maxStepDY = 0.1f,
            noiseScale = 0.2f,
            noiseAmplitude = 0.2f
        };

        public SegmentSettings gentlePreset = new SegmentSettings
        {
            kind = SegmentKind.GentleHill,
            pointCount = 35,
            minStepDY = -0.3f,
            maxStepDY = 0.3f,
            noiseScale = 0.15f,
            noiseAmplitude = 0.4f
        };

        public SegmentSettings steepPreset = new SegmentSettings
        {
            kind = SegmentKind.SteepHill,
            pointCount = 20,
            minStepDY = -0.8f,
            maxStepDY = 0.8f,
            noiseScale = 0.1f,
            noiseAmplitude = 0.6f
        };

        [Header("Line Renderer Styling")]
        public float lineWidth = 0.25f;
        public Color startColor = Color.white;
        public Color endColor = Color.white;
        public bool useWorldSpace = true;

        [Header("Smoothing (post-process)")]
        public SmoothingMode smoothing = SmoothingMode.MovingAverage;
        [Tooltip("Number of passes for smoothing. 0 = disabled.")]
        public int smoothingIterations = 2;
        [Tooltip("Window radius for MovingAverage (window = 2*radius+1).")]
        public int movingAverageRadius = 1;
        [Tooltip("When true, first/last points are preserved from smoothing.")]
        public bool smoothingPreserveEnds = true;

        LineRenderer lr;
        System.Random rnd;
        float noiseOffset;

        void Awake() => lr = GetComponent<LineRenderer>();

        void Start()
        {
            if (generateOnStart) Generate();
        }

        [ContextMenu("Generate")]
        public void Generate()
        {
            if (randomizeSeedEachPlay)
            {
                // 매번 실행할 때마다 새 랜덤 시드
                rnd = new System.Random(Random.Range(int.MinValue, int.MaxValue));
            }
            else
            {
                if (seed >= 0) rnd = new System.Random(seed);
                else rnd = new System.Random(Random.Range(int.MinValue, int.MaxValue));
            }

            noiseOffset = (float)rnd.NextDouble() * 10000f;

            ApplyStyling();

            var points = new List<Vector3>();
            float x = 0f;
            float y = startY;

            if (stopMode == StopMode.ByWidth)
            {
                float targetWidth = Mathf.Max(0.01f, totalWidth);
                int maxSteps = Mathf.CeilToInt(targetWidth / Mathf.Max(0.001f, xStep));
                int s = 0;
                while (points.Count < maxSteps && (hardPointLimit == 0 || points.Count < hardPointLimit))
                {
                    var settings = PickSettings(s++);
                    // We'll fill until we hit the maxSteps.
                    int stepsThisSegment = Mathf.Max(2, settings.pointCount);
                    for (int i = 0; i < stepsThisSegment; i++)
                    {
                        Step(settings, ref x, ref y, points);
                        if (points.Count >= maxSteps) break;
                        if (hardPointLimit > 0 && points.Count >= hardPointLimit) break;
                    }
                }
            }
            else // BySegments
            {
                for (int s = 0; s < totalSegments; s++)
                {
                    var settings = PickSettings(s);
                    for (int i = 0; i < Mathf.Max(2, settings.pointCount); i++)
                    {
                        Step(settings, ref x, ref y, points);
                        if (hardPointLimit > 0 && points.Count >= hardPointLimit) break;
                    }
                    if (hardPointLimit > 0 && points.Count >= hardPointLimit) break;
                }
            }

            // add origin at start for nicer look
            points.Insert(0, new Vector3(0f, startY, 0f));

            // Post smoothing
            if (smoothingIterations > 0 && smoothing != SmoothingMode.None && points.Count > 3)
            {
                for (int it = 0; it < smoothingIterations; it++)
                {
                    switch (smoothing)
                    {
                        case SmoothingMode.MovingAverage:
                            SmoothMovingAverage(points, movingAverageRadius, smoothingPreserveEnds);
                            break;
                        case SmoothingMode.Chaikin:
                            ChaikinCurve(points, smoothingPreserveEnds);
                            break;
                    }
                }
            }

            lr.positionCount = points.Count;
            lr.SetPositions(points.ToArray());

            var sync = GetComponent<LineCollider2DSync>();
            if (sync) sync.SyncNow();
        }

        void Step(SegmentSettings settings, ref float x, ref float y, List<Vector3> outPts)
        {
            float dx = xStep;
            float dy = Mathf.Lerp(settings.minStepDY, settings.maxStepDY, (float)rnd.NextDouble());
            if (settings.noiseScale > 0f && settings.noiseAmplitude != 0f)
            {
                float n = Mathf.PerlinNoise((x * settings.noiseScale) + noiseOffset, 0.1234f + noiseOffset);
                dy += (n - 0.5f) * 2f * settings.noiseAmplitude;
            }

            y += dy;
            y = Mathf.Clamp(y, minHeight, maxHeight);
            x += dx;

            outPts.Add(new Vector3(x, y, 0f));
        }

        SegmentSettings PickSettings(int index)
        {
            if (!randomizeSegments)
            {
                var order = new SegmentSettings[] { flatPreset, gentlePreset, steepPreset };
                return order[index % order.Length];
            }

            float wFlat = Mathf.Max(0.0001f, segmentWeights.x);
            float wGentle = Mathf.Max(0.0001f, segmentWeights.y);
            float wSteep = Mathf.Max(0.0001f, segmentWeights.z);
            float sum = wFlat + wGentle + wSteep;
            float r = (float)rnd.NextDouble() * sum;

            if (r < wFlat) return flatPreset;
            r -= wFlat;
            if (r < wGentle) return gentlePreset;
            return steepPreset;
        }

        void ApplyStyling()
        {
            lr.widthMultiplier = lineWidth;
            lr.startColor = startColor;
            lr.endColor = endColor;
            lr.useWorldSpace = useWorldSpace;
            lr.loop = false;
            lr.alignment = LineAlignment.View;
        }

        // --------- Smoothing Implementations ---------

        static void SmoothMovingAverage(List<Vector3> pts, int radius, bool preserveEnds)
        {
            int n = pts.Count;
            if (radius <= 0 || n < 3) return;

            var copy = new List<Vector3>(pts);
            for (int i = 0; i < n; i++)
            {
                if (preserveEnds && (i == 0 || i == n - 1)) continue;
                int a = Mathf.Max(0, i - radius);
                int b = Mathf.Min(n - 1, i + radius);
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int k = a; k <= b; k++)
                {
                    sum += copy[k];
                    count++;
                }
                Vector3 avg = sum / Mathf.Max(1, count);
                pts[i] = new Vector3(pts[i].x, avg.y, pts[i].z); // keep X spacing, smooth Y only
            }
        }

        static void ChaikinCurve(List<Vector3> pts, bool preserveEnds)
        {
            // Chaikin corner cutting; keep number of points constant by blending in-place.
            // Simple single-pass approximation: move each interior point toward the average of neighbors.
            int n = pts.Count;
            if (n < 3) return;
            var copy = new List<Vector3>(pts);
            for (int i = 1; i < n - 1; i++)
            {
                if (preserveEnds && (i == 0 || i == n - 1)) continue;
                Vector3 prev = copy[i - 1];
                Vector3 next = copy[i + 1];
                Vector3 target = (prev + next) * 0.5f;
                // Blend only Y to preserve X spacing
                float y = Mathf.Lerp(copy[i].y, target.y, 0.5f);
                pts[i] = new Vector3(pts[i].x, y, copy[i].z);
            }
        }
    }
}
