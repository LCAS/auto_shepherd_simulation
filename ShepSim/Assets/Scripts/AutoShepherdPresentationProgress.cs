using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AutoShepherd
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AutoShepherdPresentationProgress : Graphic
    {
        [SerializeField] private Image fillImage;
        [SerializeField] private Color progressColor = new Color(0.25f, 0.75f, 0.42f, 1f);
        [SerializeField] private bool logProgressDiagnostics = true;

        private RectTransform _trackRect;
        private RectTransform _fillRect;
        private RectTransform _sharedFooter;
        private TMP_Text _gatheringCounterText;
        private AutoShepherdTargetObjectiveController _objectiveController;
        [SerializeField] private AutoShepherdPlatformEnergyTelemetry energyTelemetry;
        private TMP_Text _sharedEnergyText;
        private float _normalizedProgress;
        private float _elapsedSeconds;
        private float _durationSeconds;
        private float _nextDiagnosticTime;
        private string _modeName = string.Empty;
        private bool _isTransitioning;

        public float TrackWidth => _trackRect != null ? _trackRect.rect.width : 0f;
        public float FillWidth => _fillRect != null ? _fillRect.rect.width : 0f;
        public bool FillActive => _fillRect != null && _fillRect.gameObject.activeInHierarchy && isActiveAndEnabled;

        public void Configure(Image fill)
        {
            fillImage = fill;
            EnsureGraphics();
            ApplyFillWidth();
        }

        public void ConfigureEnergyTelemetry(AutoShepherdPlatformEnergyTelemetry energy)
        {
            energyTelemetry = energy;
            UpdateSharedEnergyText();
        }

        public void SetProgress(float progress)
        {
            _normalizedProgress = Mathf.Clamp01(progress);
            EnsureSharedFooter();
            EnsureGraphics();
            if (_objectiveController == null)
            {
                BindObjectiveCounter();
            }
            ApplyFillWidth();
        }

        public void SetPresentationState(string modeName, float elapsedSeconds, float durationSeconds, float progress, bool isTransitioning)
        {
            _modeName = modeName ?? string.Empty;
            _elapsedSeconds = Mathf.Max(0f, elapsedSeconds);
            _durationSeconds = Mathf.Max(0f, durationSeconds);
            _isTransitioning = isTransitioning;
            SetProgress(progress);
        }

        private void Awake()
        {
            EnsureSharedFooter();
            EnsureGraphics();
            BindEnergyTelemetry();
            SetProgress(0f);
            BindObjectiveCounter();
        }

        private void OnDestroy()
        {
            if (_objectiveController != null)
            {
                _objectiveController.ObjectiveCompleted -= OnObjectiveCompleted;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            if (!AutoShepherdLoopDiagnostics.Enabled)
            {
                PopulateProgressMesh(vertexHelper);
                return;
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                PopulateProgressMesh(vertexHelper);
            }
            finally
            {
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.ProgressMeshBuild, startedAt);
            }
        }

        private void PopulateProgressMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            AddQuad(vertexHelper, rect.xMin, rect.xMax, rect.yMin, rect.yMax, Color.white);
            float greenWidth = _fillRect != null
                ? Mathf.Clamp(_fillRect.rect.width, 0f, rect.width)
                : rect.width * _normalizedProgress;
            if (greenWidth > 0f)
            {
                AddQuad(vertexHelper, rect.xMin, rect.xMin + greenWidth, rect.yMin, rect.yMax, progressColor);
            }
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.PresentationProgress, startedAt);
            }
        }

        private void UpdateCore()
        {
            ApplyFillWidth();
            UpdateSharedEnergyText();
            LogDiagnosticsWhenDue();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyFillWidth();
        }

        private void EnsureGraphics()
        {
            if (_trackRect == null)
            {
                _trackRect = transform as RectTransform;
            }

            if (fillImage != null && _fillRect == null)
            {
                _fillRect = fillImage.rectTransform;
            }

            if (_trackRect == null || _fillRect == null)
            {
                return;
            }

            Image trackImage = GetComponent<Image>();
            if (trackImage != null && trackImage != this)
            {
                trackImage.enabled = false;
                trackImage.raycastTarget = false;
            }

            if (fillImage != null)
            {
                fillImage.enabled = false;
                fillImage.raycastTarget = false;
            }

            color = Color.white;
            raycastTarget = false;

            _fillRect.anchorMin = new Vector2(0f, 0f);
            _fillRect.anchorMax = new Vector2(0f, 1f);
            _fillRect.pivot = new Vector2(0f, 0.5f);
            _fillRect.anchoredPosition = Vector2.zero;
            _trackRect.SetAsLastSibling();
        }

        private void EnsureSharedFooter()
        {
            if (_sharedFooter != null)
            {
                return;
            }

            Transform parent = transform.parent;
            if (parent == null)
            {
                return;
            }

            if (parent.name == "SharedFooter")
            {
                _sharedFooter = parent as RectTransform;
            }
            else
            {
                GameObject footerObject = new GameObject("SharedFooter", typeof(RectTransform));
                _sharedFooter = footerObject.GetComponent<RectTransform>();
                _sharedFooter.SetParent(parent, false);
                _sharedFooter.anchorMin = new Vector2(0f, 0f);
                _sharedFooter.anchorMax = new Vector2(1f, 0f);
                _sharedFooter.pivot = new Vector2(0.5f, 0f);
                _sharedFooter.anchoredPosition = Vector2.zero;
                _sharedFooter.sizeDelta = new Vector2(0f, 44f);

                RectTransform trackRect = transform as RectTransform;
                trackRect.SetParent(_sharedFooter, false);
                trackRect.anchorMin = new Vector2(0f, 0f);
                trackRect.anchorMax = new Vector2(1f, 0f);
                trackRect.pivot = new Vector2(0.5f, 0f);
                trackRect.anchoredPosition = Vector2.zero;
                trackRect.sizeDelta = new Vector2(0f, 8f);
                gameObject.name = "PresentationProgressTrack";
            }

            EnsureGatheringCounter();
            EnsureSharedEnergyText();
            _sharedFooter.SetAsLastSibling();
        }

        private void EnsureGatheringCounter()
        {
            if (_sharedFooter == null || _gatheringCounterText != null)
            {
                return;
            }

            Transform existingCounter = _sharedFooter.Find("SuccessfulGatheringsCounter");
            if (existingCounter != null)
            {
                _gatheringCounterText = existingCounter.GetComponent<TMP_Text>();
                return;
            }

            GameObject counterObject = new GameObject(
                "SuccessfulGatheringsCounter",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            RectTransform counterRect = counterObject.GetComponent<RectTransform>();
            counterRect.SetParent(_sharedFooter, false);
            counterRect.anchorMin = Vector2.zero;
            counterRect.anchorMax = Vector2.zero;
            counterRect.pivot = Vector2.zero;
            counterRect.anchoredPosition = new Vector2(24f, 12f);
            counterRect.sizeDelta = new Vector2(360f, 26f);

            TextMeshProUGUI counter = counterObject.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI existingText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            counter.font = existingText != null ? existingText.font : TMP_Settings.defaultFontAsset;
            counter.fontSize = 16f;
            counter.fontStyle = FontStyles.Bold;
            counter.color = Color.white;
            counter.alignment = TextAlignmentOptions.MidlineLeft;
            counter.enableWordWrapping = false;
            counter.raycastTarget = false;
            counter.outlineColor = new Color32(0, 0, 0, 220);
            counter.outlineWidth = 0.16f;
            _gatheringCounterText = counter;
        }

        private void EnsureSharedEnergyText()
        {
            if (_sharedFooter == null || _sharedEnergyText != null)
            {
                return;
            }

            Transform existing = _sharedFooter.Find("EstimatedEnergySummary");
            if (existing != null)
            {
                _sharedEnergyText = existing.GetComponent<TMP_Text>();
                return;
            }

            GameObject textObject = new GameObject("EstimatedEnergySummary", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.SetParent(_sharedFooter, false);
            textRect.anchorMin = new Vector2(0.42f, 0f);
            textRect.anchorMax = new Vector2(1f, 0f);
            textRect.pivot = new Vector2(1f, 0f);
            textRect.offsetMin = new Vector2(0f, 12f);
            textRect.offsetMax = new Vector2(-24f, 38f);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI existingText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            text.font = existingText != null ? existingText.font : TMP_Settings.defaultFontAsset;
            text.fontSize = 15f;
            text.color = new Color(0.87f, 0.92f, 0.92f, 1f);
            text.alignment = TextAlignmentOptions.MidlineRight;
            text.enableAutoSizing = true;
            text.fontSizeMin = 9f;
            text.fontSizeMax = 15f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            _sharedEnergyText = text;
        }

        private void BindObjectiveCounter()
        {
            if (_objectiveController != null)
            {
                return;
            }

            _objectiveController = FindFirstObjectByType<AutoShepherdTargetObjectiveController>();
            if (_objectiveController != null)
            {
                _objectiveController.ObjectiveCompleted += OnObjectiveCompleted;
                OnObjectiveCompleted(_objectiveController.CompletedObjectives);
            }
            else
            {
                OnObjectiveCompleted(0);
            }
        }

        private void BindEnergyTelemetry()
        {
            if (energyTelemetry == null)
            {
                energyTelemetry = FindFirstObjectByType<AutoShepherdPlatformEnergyTelemetry>();
            }
        }

        private void UpdateSharedEnergyText()
        {
            BindEnergyTelemetry();
            if (_sharedEnergyText == null)
            {
                EnsureSharedFooter();
                EnsureSharedEnergyText();
            }

            if (_sharedEnergyText == null || energyTelemetry == null)
            {
                return;
            }

            TimeSpan runtime = TimeSpan.FromSeconds(Math.Max(0d, energyTelemetry.SimulationRuntimeSeconds));
            string runtimeText = runtime.TotalHours >= 1d
                ? runtime.ToString(@"hh\:mm\:ss")
                : runtime.ToString(@"mm\:ss");
            _sharedEnergyText.text = $"Run time {runtimeText}   Robot energy (est.): {AutoShepherdPlatformEnergyTelemetry.FormatEnergy(energyTelemetry.GroundEnergyWh)}   Drone energy (est.): {AutoShepherdPlatformEnergyTelemetry.FormatEnergy(energyTelemetry.AerialEnergyWh)}";
        }

        private void OnObjectiveCompleted(int completedObjectives)
        {
            if (_gatheringCounterText != null)
            {
                _gatheringCounterText.text = $"Successful gatherings: {completedObjectives}";
            }
        }

        private void ApplyFillWidth()
        {
            if (_trackRect == null || _fillRect == null)
            {
                return;
            }

            float trackWidth = Mathf.Max(0f, _trackRect.rect.width);
            float targetWidth = trackWidth * _normalizedProgress;
            if (Mathf.Abs(_fillRect.rect.width - targetWidth) > 0.05f)
            {
                _fillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
                SetVerticesDirty();
            }
        }

        private static void AddQuad(VertexHelper vertexHelper, float left, float right, float bottom, float top, Color quadColor)
        {
            int start = vertexHelper.currentVertCount;
            Color32 vertexColor = quadColor;
            vertexHelper.AddVert(new Vector3(left, bottom), vertexColor, Vector2.zero);
            vertexHelper.AddVert(new Vector3(left, top), vertexColor, Vector2.zero);
            vertexHelper.AddVert(new Vector3(right, top), vertexColor, Vector2.zero);
            vertexHelper.AddVert(new Vector3(right, bottom), vertexColor, Vector2.zero);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }

        private void LogDiagnosticsWhenDue()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!logProgressDiagnostics || Time.unscaledTime < _nextDiagnosticTime)
            {
                return;
            }

            _nextDiagnosticTime = Time.unscaledTime + 5f;
            Debug.Log($"[PresentationProgress] mode='{_modeName}', elapsed={_elapsedSeconds:0.00}s, " +
                $"progress={_normalizedProgress:0.000}, trackWidth={TrackWidth:0.0}, fillWidth={FillWidth:0.0}, " +
                $"fillActive={FillActive}, transitioning={_isTransitioning}.", this);
#endif
        }
    }
}
