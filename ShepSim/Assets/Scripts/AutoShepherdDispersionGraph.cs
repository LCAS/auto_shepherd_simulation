using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AutoShepherd
{
    public sealed class AutoShepherdDispersionGraph : MaskableGraphic
    {
        [Header("Source")]
        [SerializeField] private AutoShepherdFlockAnalysis analysis;
        [SerializeField] private AutoShepherdGraphMetric metric = AutoShepherdGraphMetric.Dispersion;
        [SerializeField] private TMP_Text currentValueLabel;
        [SerializeField] private TMP_Text maximumValueLabel;
        [SerializeField] private TMP_Text timeRangeLabel;
        [Min(0.05f)]
        [SerializeField] private float graphUpdateInterval = 0.25f;

        [Header("Appearance")]
        [SerializeField] private Color gridColor = new Color(0.6039216f, 0.68235296f, 0.7058824f, 0.16f);
        [SerializeField] private Color lineColor = new Color(0.4745098f, 0.84313726f, 0.63529414f, 1f);
        [SerializeField] private Color areaColor = new Color(0.4745098f, 0.84313726f, 0.63529414f, 0.12f);
        [Min(0.5f)]
        [SerializeField] private float lineThickness = 3f;
        [SerializeField] private RectOffset plotPadding;

        private float _refreshTimer;
        private int _lastHistoryCount = -1;
        private float _lastValue = float.NaN;
        private float _lastMaximum = float.NaN;
        private float _lastLabelTime = float.NaN;
        private int _lastRenderedHistoryCount = -1;
        private float _lastRenderedSampleTime = float.NaN;
        private float _lastRenderedSampleValue = float.NaN;
        private Vector2 _lastRenderedSize = new Vector2(float.NaN, float.NaN);
        private readonly List<Vector2> _pointBuffer = new List<Vector2>(128);
        private int _generatedVertexCount;
        private int _plottedSampleCount;
        private float _displayMinimum;
        private float _displayMaximum;

        public int HistorySampleCount => analysis != null ? analysis.DispersionHistory.Count : 0;
        public int PlottedSampleCount => _plottedSampleCount;
        public int GeneratedVertexCount => _generatedVertexCount;
        public Vector2 PlotSize => rectTransform.rect.size;
        public float DisplayMinimum => _displayMinimum;
        public float DisplayMaximum => _displayMaximum;
        public AutoShepherdGraphMetric Metric => metric;
        public string MetricName => metric switch
        {
            AutoShepherdGraphMetric.CohesionRadius => "Cohesion radius",
            AutoShepherdGraphMetric.NearestNeighbourSeparation => "Mean nearest-neighbour gap",
            AutoShepherdGraphMetric.Alignment => "Global alignment",
            _ => "Flock dispersion"
        };
        public string MetricUnits => metric == AutoShepherdGraphMetric.Alignment ? "0-1" : "m";

        public void Configure(
            AutoShepherdFlockAnalysis flockAnalysis,
            TMP_Text currentValue,
            TMP_Text maximumValue,
            AutoShepherdGraphMetric graphMetric = AutoShepherdGraphMetric.Dispersion,
            TMP_Text timeRange = null)
        {
            analysis = flockAnalysis;
            metric = graphMetric;
            currentValueLabel = currentValue;
            maximumValueLabel = maximumValue;
            timeRangeLabel = timeRange;
            _lastHistoryCount = -1;
            _lastValue = float.NaN;
            _lastMaximum = float.NaN;
            _lastLabelTime = float.NaN;
            _lastRenderedHistoryCount = -1;
            _lastRenderedSampleTime = float.NaN;
            _lastRenderedSampleValue = float.NaN;
            SetVerticesDirty();
            UpdateLabels();
        }

        public void SetLineColor(Color color)
        {
            lineColor = color;
            areaColor = new Color(color.r, color.g, color.b, 0.12f);
            SetVerticesDirty();
        }

        protected override void Awake()
        {
            base.Awake();
            if (plotPadding == null || (plotPadding.left == 0 && plotPadding.right == 0 && plotPadding.top == 0 && plotPadding.bottom == 0))
            {
                plotPadding = new RectOffset(34, 12, 12, 18);
            }
            raycastTarget = false;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _refreshTimer = 0f;
            _lastRenderedHistoryCount = -1;
            _lastRenderedSampleTime = float.NaN;
            _lastRenderedSampleValue = float.NaN;
            SetVerticesDirty();
            UpdateLabels();
        }

        private void Update()
        {
            if (!AutoShepherdLoopDiagnostics.Enabled)
            {
                UpdateCore();
                return;
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                UpdateCore();
            }
            finally
            {
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.DispersionGraph, startedAt);
            }
        }

        private void UpdateCore()
        {
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f)
            {
                return;
            }

            _refreshTimer = graphUpdateInterval;
            UpdateLabels();
            if (analysis == null || analysis.DispersionHistory == null || analysis.DispersionHistory.Count == 0)
            {
                if (_lastRenderedHistoryCount != 0)
                {
                    _lastRenderedHistoryCount = 0;
                    SetVerticesDirty();
                }
                return;
            }

            IReadOnlyList<AutoShepherdDispersionSample> history = analysis.DispersionHistory;
            AutoShepherdDispersionSample latest = history[history.Count - 1];
            Vector2 currentSize = rectTransform.rect.size;
            float latestValue = GetValue(latest);
            if (history.Count != _lastRenderedHistoryCount ||
                !Mathf.Approximately(latest.elapsedSeconds, _lastRenderedSampleTime) ||
                !Mathf.Approximately(latestValue, _lastRenderedSampleValue) ||
                currentSize != _lastRenderedSize)
            {
                _lastRenderedHistoryCount = history.Count;
                _lastRenderedSampleTime = latest.elapsedSeconds;
                _lastRenderedSampleValue = latestValue;
                _lastRenderedSize = currentSize;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            if (!AutoShepherdLoopDiagnostics.Enabled)
            {
                PopulateGraphMesh(vertexHelper);
                return;
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                PopulateGraphMesh(vertexHelper);
            }
            finally
            {
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.GraphMeshBuild, startedAt);
            }
        }

        private void PopulateGraphMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            Rect rect = rectTransform.rect;
            RectOffset padding = plotPadding ?? new RectOffset(34, 12, 12, 18);
            float left = rect.xMin + padding.left;
            float right = rect.xMax - padding.right;
            float bottom = rect.yMin + padding.bottom;
            float top = rect.yMax - padding.top;
            if (right <= left || top <= bottom)
            {
                _generatedVertexCount = 0;
                _plottedSampleCount = 0;
                return;
            }

            DrawGrid(vertexHelper, left, right, bottom, top);
            if (analysis == null || analysis.DispersionHistory == null || analysis.DispersionHistory.Count == 0)
            {
                _plottedSampleCount = 0;
                _generatedVertexCount = vertexHelper.currentVertCount;
                return;
            }

            IReadOnlyList<AutoShepherdDispersionSample> history = analysis.DispersionHistory;
            float latestTime = history[history.Count - 1].elapsedSeconds;
            float startTime = Mathf.Max(0f, latestTime - Mathf.Max(1f, analysis.HistorySeconds));
            float endTime = Mathf.Max(startTime + 1f, latestTime);
            CalculateDisplayRange(history, out _displayMinimum, out _displayMaximum);

            List<Vector2> points = _pointBuffer;
            points.Clear();
            if (points.Capacity < history.Count)
            {
                points.Capacity = history.Count;
            }
            for (int i = 0; i < history.Count; i++)
            {
                float x = Mathf.InverseLerp(startTime, endTime, history[i].elapsedSeconds);
                float value = GetValue(history[i]);
                float y = Mathf.Clamp01(Mathf.InverseLerp(_displayMinimum, _displayMaximum, value));
                points.Add(new Vector2(Mathf.Lerp(left, right, x), Mathf.Lerp(bottom, top, y)));
            }

            _plottedSampleCount = points.Count;
            DrawArea(vertexHelper, points, history, bottom);
            for (int i = 1; i < points.Count; i++)
            {
                if (history[i].startsNewSegment)
                {
                    continue;
                }
                AddLine(vertexHelper, points[i - 1], points[i], lineColor, lineThickness);
            }
            _generatedVertexCount = vertexHelper.currentVertCount;
        }

        private void DrawGrid(VertexHelper vertexHelper, float left, float right, float bottom, float top)
        {
            const int horizontalLines = 4;
            const int verticalLines = 4;
            for (int i = 0; i <= horizontalLines; i++)
            {
                float y = Mathf.Lerp(bottom, top, (float)i / horizontalLines);
                AddLine(vertexHelper, new Vector2(left, y), new Vector2(right, y), gridColor, 1f);
            }

            for (int i = 0; i <= verticalLines; i++)
            {
                float x = Mathf.Lerp(left, right, (float)i / verticalLines);
                AddLine(vertexHelper, new Vector2(x, bottom), new Vector2(x, top), gridColor, 1f);
            }
        }

        private void DrawArea(
            VertexHelper vertexHelper,
            IReadOnlyList<Vector2> points,
            IReadOnlyList<AutoShepherdDispersionSample> history,
            float bottom)
        {
            if (points == null || points.Count < 2)
            {
                return;
            }

            for (int i = 1; i < points.Count; i++)
            {
                if (history[i].startsNewSegment)
                {
                    continue;
                }

                Vector2 first = points[i - 1];
                Vector2 second = points[i];
                int startIndex = vertexHelper.currentVertCount;
                vertexHelper.AddVert(new Vector3(first.x, bottom), Color.clear, Vector2.zero);
                vertexHelper.AddVert(new Vector3(first.x, first.y), areaColor, Vector2.zero);
                vertexHelper.AddVert(new Vector3(second.x, second.y), areaColor, Vector2.zero);
                vertexHelper.AddVert(new Vector3(second.x, bottom), Color.clear, Vector2.zero);
                vertexHelper.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
                vertexHelper.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
            }
        }

        private static void AddLine(VertexHelper vertexHelper, Vector2 first, Vector2 second, Color lineColor, float thickness)
        {
            Vector2 delta = second - first;
            if (delta.sqrMagnitude < 0.000001f)
            {
                return;
            }

            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * 0.5f);
            int startIndex = vertexHelper.currentVertCount;
            vertexHelper.AddVert(first + normal, lineColor, Vector2.zero);
            vertexHelper.AddVert(first - normal, lineColor, Vector2.zero);
            vertexHelper.AddVert(second - normal, lineColor, Vector2.zero);
            vertexHelper.AddVert(second + normal, lineColor, Vector2.zero);
            vertexHelper.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
            vertexHelper.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
        }

        private float GetValue(AutoShepherdDispersionSample sample)
        {
            return metric switch
            {
                AutoShepherdGraphMetric.CohesionRadius => sample.cohesionRadius,
                AutoShepherdGraphMetric.NearestNeighbourSeparation => sample.nearestNeighbourSeparation,
                AutoShepherdGraphMetric.Alignment => sample.alignment,
                _ => sample.dispersion
            };
        }

        private void CalculateDisplayRange(IReadOnlyList<AutoShepherdDispersionSample> history, out float minimum, out float maximum)
        {
            minimum = float.PositiveInfinity;
            maximum = float.NegativeInfinity;
            for (int i = 0; i < history.Count; i++)
            {
                float value = GetValue(history[i]);
                if (float.IsNaN(value) || float.IsInfinity(value))
                {
                    continue;
                }

                minimum = Mathf.Min(minimum, value);
                maximum = Mathf.Max(maximum, value);
            }

            if (metric == AutoShepherdGraphMetric.Alignment)
            {
                minimum = 0f;
                maximum = 1f;
                return;
            }

            if (float.IsPositiveInfinity(minimum) || float.IsNegativeInfinity(maximum))
            {
                minimum = 0f;
                maximum = 1f;
                return;
            }

            float padding = Mathf.Max(0.25f, (maximum - minimum) * 0.1f);
            if (maximum - minimum < 0.01f)
            {
                padding = Mathf.Max(0.5f, Mathf.Abs(maximum) * 0.1f);
            }
            minimum = Mathf.Max(0f, minimum - padding);
            maximum += padding;
            if (maximum - minimum < 0.01f)
            {
                maximum = minimum + 1f;
            }
        }

        private void UpdateLabels()
        {
            if (analysis == null || analysis.DispersionHistory == null || analysis.DispersionHistory.Count == 0)
            {
                if (currentValueLabel != null) currentValueLabel.text = "--";
                if (maximumValueLabel != null) maximumValueLabel.text = "Awaiting samples";
                if (timeRangeLabel != null) timeRangeLabel.text = "t = 0 s";
                return;
            }

            IReadOnlyList<AutoShepherdDispersionSample> history = analysis.DispersionHistory;
            float current = GetValue(history[history.Count - 1]);
            CalculateDisplayRange(history, out float minimum, out float maximum);
            float latestTime = history[history.Count - 1].elapsedSeconds;
            if (Mathf.Approximately(current, _lastValue) && Mathf.Approximately(maximum, _lastMaximum) &&
                history.Count == _lastHistoryCount && Mathf.Approximately(latestTime, _lastLabelTime))
            {
                return;
            }

            _lastValue = current;
            _lastMaximum = maximum;
            _lastHistoryCount = history.Count;
            _lastLabelTime = latestTime;
            if (currentValueLabel != null)
            {
                currentValueLabel.text = metric == AutoShepherdGraphMetric.Alignment
                    ? current.ToString("0.00")
                    : $"{current:0.00} m";
            }

            if (maximumValueLabel != null)
            {
                maximumValueLabel.text = metric == AutoShepherdGraphMetric.Alignment
                    ? $"{minimum:0.0} to {maximum:0.0}"
                    : $"{minimum:0.0} to {maximum:0.0} m";
            }

            if (timeRangeLabel != null)
            {
                float startTime = Mathf.Max(0f, latestTime - Mathf.Max(1f, analysis.HistorySeconds));
                timeRangeLabel.text = $"t {startTime:0}s to {latestTime:0}s";
            }
        }
    }
}
