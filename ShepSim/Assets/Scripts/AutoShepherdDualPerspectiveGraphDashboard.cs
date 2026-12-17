using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AutoShepherd
{
    public sealed class AutoShepherdDualPerspectiveGraphDashboard : MonoBehaviour
    {
        private static readonly AutoShepherdGraphMetric[] Metrics =
        {
            AutoShepherdGraphMetric.CohesionRadius,
            AutoShepherdGraphMetric.NearestNeighbourSeparation,
            AutoShepherdGraphMetric.Alignment
        };

        private static readonly string[] Titles =
        {
            "Cohesion radius",
            "Mean nearest-neighbour gap",
            "Global alignment"
        };

        private static readonly Color[] LineColors =
        {
            new Color(0.34f, 0.78f, 0.88f, 1f),
            new Color(0.94f, 0.62f, 0.34f, 1f),
            new Color(0.48f, 0.84f, 0.64f, 1f)
        };

        [SerializeField] private AutoShepherdFlockAnalysis analysis;
        [SerializeField] private RectTransform graphRegion;
        private readonly List<AutoShepherdDispersionGraph> _graphs = new List<AutoShepherdDispersionGraph>(3);

        public IReadOnlyList<AutoShepherdDispersionGraph> Graphs => _graphs;

        private void Awake()
        {
            BuildDashboard();
        }

        public void Configure(AutoShepherdFlockAnalysis flockAnalysis, RectTransform region)
        {
            analysis = flockAnalysis;
            graphRegion = region;
            BuildDashboard();
        }

        public void SetVerticalBounds(float bottom, float top)
        {
            if (graphRegion == null)
            {
                return;
            }

            graphRegion.anchorMin = new Vector2(graphRegion.anchorMin.x, Mathf.Clamp01(bottom));
            graphRegion.anchorMax = new Vector2(graphRegion.anchorMax.x, Mathf.Clamp01(top));

            Transform summary = transform.Find("Summary");
            if (summary is RectTransform summaryRect)
            {
                summaryRect.anchorMin = new Vector2(summaryRect.anchorMin.x, 0.27f);
                summaryRect.anchorMax = new Vector2(summaryRect.anchorMax.x, 0.33f);
                summaryRect.anchoredPosition = Vector2.zero;
            }
        }

        public void BuildDashboard()
        {
            if (analysis == null || graphRegion == null || _graphs.Count > 0)
            {
                return;
            }

            for (int i = 0; i < graphRegion.childCount; i++)
            {
                graphRegion.GetChild(i).gameObject.SetActive(false);
            }

            for (int i = 0; i < Metrics.Length; i++)
            {
                _graphs.Add(CreateGraphPanel(i));
            }
        }

        private AutoShepherdDispersionGraph CreateGraphPanel(int index)
        {
            GameObject panelObject = new GameObject(Titles[index].Replace(' ', '_'), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform panel = panelObject.GetComponent<RectTransform>();
            panel.SetParent(graphRegion, false);
            panel.anchorMin = new Vector2(index / 3f, 0.04f);
            panel.anchorMax = new Vector2((index + 1) / 3f, 0.96f);
            panel.offsetMin = new Vector2(4f, 2f);
            panel.offsetMax = new Vector2(-4f, -2f);
            panelObject.GetComponent<Image>().color = new Color(0.055f, 0.09f, 0.105f, 0.62f);

            TMP_Text title = CreateLabel(panel, "Title", Titles[index], new Vector2(0.035f, 0.78f), new Vector2(0.66f, 0.98f), 16f, TextAlignmentOptions.Left);
            TMP_Text current = CreateLabel(panel, "Current", "--", new Vector2(0.67f, 0.78f), new Vector2(0.97f, 0.98f), 16f, TextAlignmentOptions.Right);
            TMP_Text scale = CreateLabel(panel, "Scale", "Awaiting samples", new Vector2(0.035f, 0.015f), new Vector2(0.58f, 0.17f), 12f, TextAlignmentOptions.Left);
            TMP_Text time = CreateLabel(panel, "TimeRange", "t = 0 s", new Vector2(0.58f, 0.015f), new Vector2(0.97f, 0.17f), 12f, TextAlignmentOptions.Right);

            GameObject plotObject = new GameObject("Plot", typeof(RectTransform), typeof(CanvasRenderer));
            RectTransform plotRect = plotObject.GetComponent<RectTransform>();
            plotRect.SetParent(panel, false);
            plotRect.anchorMin = new Vector2(0.01f, 0.17f);
            plotRect.anchorMax = new Vector2(0.99f, 0.77f);
            plotRect.offsetMin = Vector2.zero;
            plotRect.offsetMax = Vector2.zero;
            AutoShepherdDispersionGraph graph = plotObject.AddComponent<AutoShepherdDispersionGraph>();
            graph.Configure(analysis, current, scale, Metrics[index], time);
            graph.SetLineColor(LineColors[index]);
            graph.raycastTarget = false;
            return graph;
        }

        private static TMP_Text CreateLabel(
            RectTransform parent,
            string objectName,
            string initialText,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            GameObject labelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.SetParent(parent, false);
            labelRect.anchorMin = anchorMin;
            labelRect.anchorMax = anchorMax;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.text = initialText;
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = fontSize;
            label.color = new Color(0.86f, 0.91f, 0.92f, 1f);
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMin = 9f;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }
    }
}