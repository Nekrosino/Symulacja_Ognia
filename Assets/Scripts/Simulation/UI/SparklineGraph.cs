using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FireSimulation.UI
{
    /// <summary>
    /// Custom uGUI component that draws a single-channel line graph (sparkline).
    /// Extend by adding multiple SparklineGraph children for multi-channel display.
    /// Attach to a RectTransform child of a Canvas. Set raycast target = false.
    /// Data added via AddSample(). Graph redraws only when new data arrives.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SparklineGraph : MaskableGraphic
    {
        [Header("Data")]
        [Tooltip("Maximum number of samples retained (oldest discarded)")]
        public int MaxDataPoints = 100;

        [Header("Appearance")]
        public Color LineColor = Color.red;
        [Tooltip("Line thickness in pixels")]
        public float LineThickness = 2f;

        private readonly Queue<float> _data    = new Queue<float>();
        private float _currentMax = 1f; // track dynamic max for normalization

        public int SampleCount => _data.Count;

        protected override void Awake()
        {
            base.Awake();
            color = LineColor;
        }

        public void AddSample(float value)
        {
            while (_data.Count >= MaxDataPoints)
                _data.Dequeue();

            _data.Enqueue(value);

            // Update dynamic max
            _currentMax = 1f;
            foreach (var s in _data)
                if (s > _currentMax) _currentMax = s;

            SetVerticesDirty(); // triggers OnPopulateMesh next frame
        }

        public void ClearData()
        {
            _data.Clear();
            _currentMax = 1f;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            var samples = _data.ToArray();
            if (samples.Length < 2) return;

            Rect r     = rectTransform.rect;
            float w    = r.width;
            float h    = r.height;
            float xMin = r.xMin;
            float yMin = r.yMin;

            float xStep = w / (samples.Length - 1);

            for (int i = 0; i < samples.Length - 1; i++)
            {
                float x0 = xMin + i * xStep;
                float x1 = xMin + (i + 1) * xStep;
                float y0 = yMin + (samples[i]     / _currentMax) * h;
                float y1 = yMin + (samples[i + 1] / _currentMax) * h;

                AddLineSegment(vh, new Vector2(x0, y0), new Vector2(x1, y1), LineThickness, color);
            }
        }

        private static void AddLineSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color c)
        {
            Vector2 dir  = (b - a).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);

            int startIdx = vh.currentVertCount;

            vh.AddVert(a - perp, c, Vector2.zero);
            vh.AddVert(a + perp, c, Vector2.zero);
            vh.AddVert(b + perp, c, Vector2.zero);
            vh.AddVert(b - perp, c, Vector2.zero);

            vh.AddTriangle(startIdx,     startIdx + 1, startIdx + 2);
            vh.AddTriangle(startIdx + 2, startIdx + 3, startIdx);
        }
    }
}
