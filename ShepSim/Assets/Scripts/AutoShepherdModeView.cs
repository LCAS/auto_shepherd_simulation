using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AutoShepherd
{
    [Serializable]
    public sealed class AutoShepherdMetricBinding
    {
        [SerializeField] private GameObject container;
        [SerializeField] private TMP_Text value;
        private Image occupancyFill;
        private RectTransform occupancyThresholdMarker;

        public void Configure(GameObject metricContainer, TMP_Text metricValue)
        {
            container = metricContainer;
            value = metricValue;
        }

        public void Render(bool available, string text)
        {
            if (container != null)
            {
                container.SetActive(available);
            }

            if (available && value != null)
            {
                value.text = text;
            }
        }

        public void SetOccupancy(float proportion, float threshold)
        {
            if (container == null)
            {
                return;
            }

            EnsureOccupancyFill();
            float normalizedOccupancy = Mathf.Clamp01(proportion);
            float normalizedThreshold = Mathf.Clamp01(threshold);
            if (occupancyFill != null)
            {
                occupancyFill.fillAmount = normalizedOccupancy;
                occupancyFill.color = GetOccupancyColor(normalizedOccupancy, normalizedThreshold);
            }
            if (occupancyThresholdMarker != null)
            {
                occupancyThresholdMarker.anchorMin = new Vector2(normalizedThreshold, 0f);
                occupancyThresholdMarker.anchorMax = new Vector2(normalizedThreshold, 1f);
            }
        }

        public bool HasContainer => container != null;

        private void EnsureOccupancyFill()
        {
            if (occupancyFill != null)
            {
                return;
            }

            Transform track = container.transform.Find("TargetOccupancyTrack");
            if (track == null)
            {
                GameObject trackObject = new GameObject("TargetOccupancyTrack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                trackObject.layer = container.layer;
                track = trackObject.transform;
                track.SetParent(container.transform, false);

                RectTransform trackRect = (RectTransform)track;
                trackRect.anchorMin = new Vector2(0f, 0f);
                trackRect.anchorMax = new Vector2(1f, 0f);
                trackRect.pivot = new Vector2(0.5f, 0f);
                trackRect.anchoredPosition = new Vector2(0f, 3f);
                trackRect.sizeDelta = new Vector2(0f, 4f);

                Image trackImage = track.GetComponent<Image>();
                trackImage.color = new Color(0.22f, 0.29f, 0.31f, 0.9f);
                trackImage.raycastTarget = false;
                trackRect.sizeDelta = new Vector2(0f, 6f);

                GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                fillObject.layer = container.layer;
                fillObject.transform.SetParent(track, false);
                RectTransform fillRect = (RectTransform)fillObject.transform;
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = Vector2.zero;
                fillRect.offsetMax = Vector2.zero;

                occupancyFill = fillObject.GetComponent<Image>();
                occupancyFill.type = Image.Type.Filled;
                occupancyFill.fillMethod = Image.FillMethod.Horizontal;
                occupancyFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                occupancyFill.color = new Color(0.4745098f, 0.84313726f, 0.63529414f, 1f);
                occupancyFill.raycastTarget = false;

                GameObject markerObject = new GameObject("Threshold", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                markerObject.layer = container.layer;
                markerObject.transform.SetParent(track, false);
                occupancyThresholdMarker = markerObject.GetComponent<RectTransform>();
                occupancyThresholdMarker.pivot = new Vector2(0.5f, 0.5f);
                occupancyThresholdMarker.sizeDelta = new Vector2(2f, 0f);
                Image markerImage = markerObject.GetComponent<Image>();
                markerImage.color = new Color(0.92f, 0.96f, 0.93f, 0.9f);
                markerImage.raycastTarget = false;
            }
            else
            {
                Transform fill = track.Find("Fill");
                if (fill != null)
                {
                    occupancyFill = fill.GetComponent<Image>();
                }
                Transform marker = track.Find("Threshold");
                if (marker != null)
                {
                    occupancyThresholdMarker = marker as RectTransform;
                }
            }
        }

        private static Color GetOccupancyColor(float occupancy, float threshold)
        {
            float progress = Mathf.Clamp01(occupancy / Mathf.Max(0.01f, threshold));
            Color red = new Color(0.86f, 0.31f, 0.27f, 1f);
            Color amber = new Color(0.94f, 0.68f, 0.27f, 1f);
            Color green = new Color(0.34f, 0.76f, 0.49f, 1f);
            return progress < 0.5f
                ? Color.Lerp(red, amber, progress * 2f)
                : Color.Lerp(amber, green, (progress - 0.5f) * 2f);
        }
    }

    public sealed class AutoShepherdModeView : MonoBehaviour
    {
        [Header("Compact contextual line")]
        [SerializeField] private TMP_Text compactSummaryText;

        [Header("Analytical metrics")]
        [SerializeField] private AutoShepherdMetricBinding population = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding robotCount = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding clusterCount = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding flockDispersion = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding flockCohesion = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding flockSeparation = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding flockAlignment = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding shepherdingActivity = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding meanSheepVelocity = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding robotVelocity = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding robotDistance = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding robotToFlock = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding robotToNearestSheep = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding primaryTarget = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding outerTarget = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding targetProgress = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding completedObjectives = new AutoShepherdMetricBinding();
        [SerializeField] private AutoShepherdMetricBinding elapsedTime = new AutoShepherdMetricBinding();

        public void Configure(
            TMP_Text summaryText,
            AutoShepherdMetricBinding populationBinding,
            AutoShepherdMetricBinding robotCountBinding,
            AutoShepherdMetricBinding clusterCountBinding,
            AutoShepherdMetricBinding flockDispersionBinding,
            AutoShepherdMetricBinding flockCohesionBinding,
            AutoShepherdMetricBinding flockSeparationBinding,
            AutoShepherdMetricBinding flockAlignmentBinding,
            AutoShepherdMetricBinding activityBinding,
            AutoShepherdMetricBinding meanSheepVelocityBinding,
            AutoShepherdMetricBinding robotVelocityBinding,
            AutoShepherdMetricBinding robotDistanceBinding,
            AutoShepherdMetricBinding robotToFlockBinding,
            AutoShepherdMetricBinding robotToNearestSheepBinding,
            AutoShepherdMetricBinding primaryTargetBinding,
            AutoShepherdMetricBinding outerTargetBinding,
            AutoShepherdMetricBinding targetProgressBinding,
            AutoShepherdMetricBinding completedObjectivesBinding,
            AutoShepherdMetricBinding elapsedTimeBinding)
        {
            compactSummaryText = summaryText;
            population = populationBinding ?? new AutoShepherdMetricBinding();
            robotCount = robotCountBinding ?? new AutoShepherdMetricBinding();
            clusterCount = clusterCountBinding ?? new AutoShepherdMetricBinding();
            flockDispersion = flockDispersionBinding ?? new AutoShepherdMetricBinding();
            flockCohesion = flockCohesionBinding ?? new AutoShepherdMetricBinding();
            flockSeparation = flockSeparationBinding ?? new AutoShepherdMetricBinding();
            flockAlignment = flockAlignmentBinding ?? new AutoShepherdMetricBinding();
            shepherdingActivity = activityBinding ?? new AutoShepherdMetricBinding();
            meanSheepVelocity = meanSheepVelocityBinding ?? new AutoShepherdMetricBinding();
            robotVelocity = robotVelocityBinding ?? new AutoShepherdMetricBinding();
            robotDistance = robotDistanceBinding ?? new AutoShepherdMetricBinding();
            robotToFlock = robotToFlockBinding ?? new AutoShepherdMetricBinding();
            robotToNearestSheep = robotToNearestSheepBinding ?? new AutoShepherdMetricBinding();
            primaryTarget = primaryTargetBinding ?? new AutoShepherdMetricBinding();
            outerTarget = outerTargetBinding ?? new AutoShepherdMetricBinding();
            targetProgress = targetProgressBinding ?? new AutoShepherdMetricBinding();
            completedObjectives = completedObjectivesBinding ?? new AutoShepherdMetricBinding();
            elapsedTime = elapsedTimeBinding ?? new AutoShepherdMetricBinding();
        }

        private void Start()
        {
            ApplyAnalyticalLayout();
        }

        public void Render(AutoShepherdFlockSnapshot snapshot)
        {
            RenderSummary(snapshot);
            population.Render(snapshot.hasFlock, $"{snapshot.sheepCount:0} sheep");
            robotCount.Render(snapshot.activeRobotDogCount > 0, $"{snapshot.activeRobotDogCount:0} robot dog{(snapshot.activeRobotDogCount == 1 ? string.Empty : "s")}");
            clusterCount.Render(snapshot.hasFlock, $"{snapshot.clusterCount:0}");
            flockDispersion.Render(snapshot.hasFlock, $"{snapshot.flockDispersion:0.0} m");
            flockCohesion.Render(snapshot.hasFlock, $"{snapshot.globalCohesionRadius:0.0} m");
            flockSeparation.Render(snapshot.hasFlock && snapshot.sheepCount > 1, $"{snapshot.globalSeparationGap:0.0} m");
            flockAlignment.Render(snapshot.hasFlock && snapshot.globalAlignment > 0f, $"{snapshot.globalAlignment * 100f:0}%");
            shepherdingActivity.Render(snapshot.hasShepherdingActivity, snapshot.shepherdingActivity);
            meanSheepVelocity.Render(snapshot.hasFlock && snapshot.meanSheepVelocity > 0f, $"{snapshot.meanSheepVelocity:0.0} m/s");
            robotVelocity.Render(snapshot.hasRobot, $"{snapshot.robotVelocity:0.0} m/s");
            robotDistance.Render(snapshot.hasRobot, $"{snapshot.robotDistanceTravelled:0.0} m");
            robotToFlock.Render(snapshot.hasRobot && snapshot.hasFlock, $"{snapshot.robotToFlockDistance:0.0} m");
            robotToNearestSheep.Render(snapshot.hasRobot && snapshot.hasFlock && snapshot.robotToNearestSheepDistance > 0f, $"{snapshot.robotToNearestSheepDistance:0.0} m");
            primaryTarget.Render(snapshot.hasTarget, $"{snapshot.proportionWithinPrimaryTarget * 100f:0}%");
            outerTarget.Render(snapshot.hasTarget, $"{snapshot.proportionWithinOuterTolerance * 100f:0}%");
            primaryTarget.SetOccupancy(snapshot.proportionWithinPrimaryTarget, snapshot.requiredPrimaryTargetProportion);
            outerTarget.SetOccupancy(snapshot.proportionWithinOuterTolerance, snapshot.requiredOuterToleranceProportion);
            targetProgress.Render(false, string.Empty);
            completedObjectives.Render(snapshot.hasTarget, snapshot.completedObjectives.ToString("0"));
            elapsedTime.Render(true, FormatDuration(snapshot.elapsedSimulationSeconds));
        }

        private void RenderSummary(AutoShepherdFlockSnapshot snapshot)
        {
            if (compactSummaryText == null)
            {
                return;
            }

            StringBuilder summary = new StringBuilder(96);
            if (snapshot.hasFlock)
            {
                summary.Append(snapshot.sheepCount.ToString("0"));
                summary.Append(" sheep");
            }

            if (snapshot.activeRobotDogCount > 0)
            {
                AppendSeparator(summary);
                summary.Append(snapshot.activeRobotDogCount.ToString("0"));
                summary.Append(snapshot.activeRobotDogCount == 1 ? " robot dog" : " robot dogs");
            }

            if (snapshot.hasFlock)
            {
                AppendSeparator(summary);
                summary.Append("dispersion ");
                summary.Append(snapshot.flockDispersion.ToString("0.0"));
                summary.Append(" m");
            }

            compactSummaryText.text = summary.ToString();
        }

        private void ApplyAnalyticalLayout()
        {
            Transform column = transform.Find("InformationColumn");
            if (column == null)
            {
                return;
            }

            TMP_Text template = column.Find("Title")?.GetComponent<TMP_Text>();
            if (template == null)
            {
                return;
            }

            string[][] groups = flockAlignment.HasContainer
                ? new[]
                {
                    new[] { "Flockpopulation", "Flockclusters", "Dispersion", "Cohesionradius", "Nearestneighbourgap" },
                    new[] { "Globalalignment" },
                    new[] { "Withintarget", "Outertolerance", "Objectivescompleted", "Runtime" }
                }
                : new[]
                {
                    new[] { "Flockpopulation", "Flockclusters", "Dispersion", "Cohesionradius", "Nearestneighbourgap" },
                    new[] { "Currentactivity", "MeanSheepVelocity" },
                    new[] { "Robotvelocity", "Robottoflock", "Nearestsheep", "Runtime" }
                };
            string[] headings = { "FLOCK STRUCTURE", "COLLECTIVE BEHAVIOUR", "SHEPHERDING PROGRESS" };
            float cursorTop = 0.735f;
            const float headingHeight = 0.025f;
            const float rowHeight = 0.045f;
            const float rowGap = 0.004f;
            const float groupGap = 0.006f;

            for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            {
                AddSectionHeading(column, template, headings[groupIndex], cursorTop, headingHeight);
                cursorTop -= headingHeight + groupGap;

                for (int rowIndex = 0; rowIndex < groups[groupIndex].Length; rowIndex++)
                {
                    Transform row = column.Find("Metric_" + groups[groupIndex][rowIndex]);
                    RectTransform rowRect = row as RectTransform;
                    if (rowRect == null)
                    {
                        continue;
                    }

                    rowRect.anchorMin = new Vector2(rowRect.anchorMin.x, cursorTop - rowHeight);
                    rowRect.anchorMax = new Vector2(rowRect.anchorMax.x, cursorTop);
                    rowRect.anchoredPosition = Vector2.zero;
                    rowRect.sizeDelta = Vector2.zero;
                    cursorTop -= rowHeight + rowGap;
                }

                cursorTop -= groupGap;
            }
        }

        private static void AddSectionHeading(Transform column, TMP_Text template, string title, float top, float height)
        {
            GameObject headingObject = new GameObject("Section_" + title.Replace(' ', '_'), typeof(RectTransform), typeof(CanvasRenderer));
            headingObject.layer = column.gameObject.layer;
            headingObject.transform.SetParent(column, false);

            TextMeshProUGUI heading = headingObject.AddComponent<TextMeshProUGUI>();
            heading.font = template.font;
            heading.fontSharedMaterial = template.fontSharedMaterial;
            heading.fontSize = 12f;
            heading.fontStyle = FontStyles.Bold;
            heading.color = new Color(0.55f, 0.72f, 0.68f, 1f);
            heading.text = title;
            heading.alignment = TextAlignmentOptions.Left;
            heading.verticalAlignment = VerticalAlignmentOptions.Middle;
            heading.raycastTarget = false;

            RectTransform rect = (RectTransform)headingObject.transform;
            rect.anchorMin = new Vector2(0.08f, top - height);
            rect.anchorMax = new Vector2(0.96f, top);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private static void AppendSeparator(StringBuilder summary)
        {
            if (summary.Length > 0)
            {
                summary.Append("  /  ");
            }
        }

        private static string FormatDuration(float seconds)
        {
            TimeSpan duration = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));
            return duration.TotalHours >= 1d
                ? duration.ToString(@"hh\:mm\:ss")
                : duration.ToString(@"mm\:ss");
        }
    }
}
