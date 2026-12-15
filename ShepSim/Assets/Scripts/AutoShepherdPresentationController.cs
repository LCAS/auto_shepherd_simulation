using System;
using UnityEngine;

namespace AutoShepherd
{
    public enum AutoShepherdPresentationMode
    {
        DualPerspective,
        AerialImmersive,
        GroundImmersive,
        AerialAnalysis,
        GroundAnalysis
    }

    [Serializable]
    public sealed class AutoShepherdPresentationModeDefinition
    {
        [SerializeField] private AutoShepherdPresentationMode mode;
        [SerializeField] private string displayName;
        [SerializeField] private CanvasGroup view;
        [SerializeField] private AutoShepherdModeView metricsView;
        [Min(1f)]
        [SerializeField] private float durationSeconds = 20f;
        [SerializeField] private bool enabled = true;

        public AutoShepherdPresentationMode Mode => mode;
        public string DisplayName => displayName;
        public CanvasGroup View => view;
        public AutoShepherdModeView MetricsView => metricsView;
        public float DurationSeconds => Mathf.Max(1f, durationSeconds);
        public bool Enabled => enabled;

        public void Configure(
            AutoShepherdPresentationMode presentationMode,
            string modeDisplayName,
            CanvasGroup modeView,
            AutoShepherdModeView modeMetricsView,
            float modeDurationSeconds,
            bool modeEnabled)
        {
            mode = presentationMode;
            displayName = modeDisplayName;
            view = modeView;
            metricsView = modeMetricsView;
            durationSeconds = Mathf.Max(1f, modeDurationSeconds);
            enabled = modeEnabled;
        }
    }

    public sealed class AutoShepherdPresentationController : MonoBehaviour
    {
        [Header("Presentation sequence")]
        [SerializeField] private AutoShepherdTelemetryProvider telemetryProvider;
        [SerializeField] private AutoShepherdPresentationModeDefinition[] modes = Array.Empty<AutoShepherdPresentationModeDefinition>();
        [Min(0.5f)]
        [SerializeField] private float transitionDurationSeconds = 0.75f;
        [Min(0.1f)]
        [SerializeField] private float telemetryUpdateInterval = 0.25f;
        [SerializeField] private bool startAutomatically = true;
        [SerializeField] private AutoShepherdPresentationProgress progressBar;

        private int _activeModeIndex = -1;
        private int _incomingModeIndex = -1;
        private float _modeElapsed;
        private float _transitionElapsed;
        private float _telemetryElapsed;
        private bool _isTransitioning;

        public AutoShepherdPresentationMode ActiveMode =>
            _activeModeIndex >= 0 && _activeModeIndex < modes.Length
                ? modes[_activeModeIndex].Mode
                : AutoShepherdPresentationMode.DualPerspective;

        public string ActiveModeName =>
            _activeModeIndex >= 0 && _activeModeIndex < modes.Length
                ? modes[_activeModeIndex].DisplayName
                : string.Empty;

        public float CurrentModeProgress { get; private set; }
        public float CurrentModeElapsedSeconds => Mathf.Max(0f, _modeElapsed);
        public float CurrentModeDurationSeconds => _activeModeIndex >= 0 && _activeModeIndex < modes.Length
            ? modes[_activeModeIndex].DurationSeconds
            : 0f;
        public int ConfiguredModeCount => modes != null ? modes.Length : 0;

        public static float CalculateModeProgress(float elapsedSeconds, float durationSeconds)
        {
            return Mathf.Clamp01(elapsedSeconds / Mathf.Max(0.0001f, durationSeconds));
        }

        public void Configure(AutoShepherdTelemetryProvider provider, AutoShepherdPresentationModeDefinition[] presentationModes)
        {
            telemetryProvider = provider;
            modes = presentationModes ?? Array.Empty<AutoShepherdPresentationModeDefinition>();
        }

        public void ConfigureProgress(AutoShepherdPresentationProgress presentationProgress)
        {
            progressBar = presentationProgress;
        }

        private void Awake()
        {
            PrepareViews();
        }

        private void OnValidate()
        {
            transitionDurationSeconds = Mathf.Max(0.5f, transitionDurationSeconds);
            telemetryUpdateInterval = Mathf.Max(0.1f, telemetryUpdateInterval);
        }

        private void Start()
        {
            if (telemetryProvider == null)
            {
                telemetryProvider = GetComponent<AutoShepherdTelemetryProvider>();
            }

            if (startAutomatically)
            {
                StartSequence();
            }
        }

        private void Update()
        {
            RenderTelemetryWhenDue();

            if (!startAutomatically || _activeModeIndex < 0)
            {
                return;
            }

            if (_isTransitioning)
            {
                SetProgress(1f);
                UpdateTransition();
                return;
            }

            _modeElapsed += Time.unscaledDeltaTime;
            UpdatePresentationProgress();
            AutoShepherdPresentationModeDefinition activeMode = modes[_activeModeIndex];
            if (_modeElapsed >= activeMode.DurationSeconds)
            {
                BeginTransitionToNextMode();
            }
        }

        private void PrepareViews()
        {
            for (int i = 0; i < modes.Length; i++)
            {
                CanvasGroup view = modes[i]?.View;
                if (view == null)
                {
                    continue;
                }

                view.alpha = 0f;
                view.interactable = false;
                view.blocksRaycasts = false;
                view.gameObject.SetActive(false);
            }
        }

        private void StartSequence()
        {
            _activeModeIndex = FindNextEnabledMode(-1);
            if (_activeModeIndex < 0)
            {
                Debug.LogWarning("[AutoShepherdPresentation] No enabled presentation modes are configured.", this);
                return;
            }

            CanvasGroup activeView = modes[_activeModeIndex].View;
            if (activeView != null)
            {
                activeView.gameObject.SetActive(true);
                activeView.alpha = 1f;
            }

            _modeElapsed = 0f;
            SetProgress(0f);
            RenderTelemetry();
        }

        private void BeginTransitionToNextMode()
        {
            _incomingModeIndex = FindNextEnabledMode(_activeModeIndex);
            if (_incomingModeIndex < 0 || _incomingModeIndex == _activeModeIndex)
            {
                _modeElapsed = 0f;
                return;
            }

            CanvasGroup incomingView = modes[_incomingModeIndex].View;
            if (incomingView == null)
            {
                _activeModeIndex = _incomingModeIndex;
                _modeElapsed = 0f;
                return;
            }

            incomingView.gameObject.SetActive(true);
            incomingView.alpha = 0f;
            incomingView.interactable = false;
            incomingView.blocksRaycasts = false;
            _transitionElapsed = 0f;
            _isTransitioning = true;
            SetProgress(1f);
        }

        private void UpdateTransition()
        {
            _transitionElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(_transitionElapsed / Mathf.Max(0.01f, transitionDurationSeconds));
            CanvasGroup outgoingView = modes[_activeModeIndex].View;
            CanvasGroup incomingView = modes[_incomingModeIndex].View;

            if (outgoingView != null)
            {
                outgoingView.alpha = 1f - progress;
            }

            if (incomingView != null)
            {
                incomingView.alpha = progress;
            }

            if (progress < 1f)
            {
                return;
            }

            if (outgoingView != null)
            {
                outgoingView.gameObject.SetActive(false);
                outgoingView.alpha = 0f;
            }

            if (incomingView != null)
            {
                incomingView.alpha = 1f;
            }

            _activeModeIndex = _incomingModeIndex;
            _incomingModeIndex = -1;
            _modeElapsed = 0f;
            _isTransitioning = false;
            SetProgress(0f);
        }

        private int FindNextEnabledMode(int currentIndex)
        {
            if (modes == null || modes.Length == 0)
            {
                return -1;
            }

            for (int offset = 1; offset <= modes.Length; offset++)
            {
                int candidateIndex = (currentIndex + offset) % modes.Length;
                AutoShepherdPresentationModeDefinition candidate = modes[candidateIndex];
                if (candidate != null && candidate.Enabled && candidate.View != null)
                {
                    return candidateIndex;
                }
            }

            return -1;
        }

        private void RenderTelemetryWhenDue()
        {
            _telemetryElapsed += Time.unscaledDeltaTime;
            if (_telemetryElapsed < telemetryUpdateInterval)
            {
                return;
            }

            _telemetryElapsed = 0f;
            RenderTelemetry();
        }

        private void RenderTelemetry()
        {
            if (telemetryProvider == null || modes == null)
            {
                return;
            }

            AutoShepherdFlockSnapshot snapshot = telemetryProvider.Snapshot;
            for (int i = 0; i < modes.Length; i++)
            {
                if (modes[i]?.MetricsView != null)
                {
                    modes[i].MetricsView.Render(snapshot);
                }
            }
        }

        private void SetProgress(float progress)
        {
            CurrentModeProgress = Mathf.Clamp01(progress);
            if (progressBar != null)
            {
                progressBar.SetPresentationState(
                    ActiveModeName,
                    CurrentModeElapsedSeconds,
                    CurrentModeDurationSeconds,
                    CurrentModeProgress,
                    _isTransitioning);
            }
        }

        private void UpdatePresentationProgress()
        {
            if (_activeModeIndex >= 0 && _activeModeIndex < modes.Length)
            {
                AutoShepherdPresentationModeDefinition activeMode = modes[_activeModeIndex];
                SetProgress(CalculateModeProgress(_modeElapsed, activeMode.DurationSeconds));
            }
        }
    }
}
