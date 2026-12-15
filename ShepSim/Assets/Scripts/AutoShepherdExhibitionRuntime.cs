using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AutoShepherd
{
    public sealed class AutoShepherdExhibitionRuntime : MonoBehaviour
    {
        [Header("Display cameras")]
        [SerializeField] private Camera dashboardPresentationCamera;
        [SerializeField] private Camera dogDisplayCamera;
        [SerializeField] private Camera droneDisplayCamera;
        [SerializeField] private Canvas dogDisplayCanvas;
        [SerializeField] private Canvas droneDisplayCanvas;

        [Header("Standalone behaviour")]
        [SerializeField] private bool activateAdditionalDisplays = true;
        [SerializeField] private bool launchFullscreen = true;
        [SerializeField] private bool runInBackground = true;
        [SerializeField] private bool logStartupDiagnostics = true;
        [SerializeField] private Color displayBackground = new Color(0.047058824f, 0.07450981f, 0.08627451f, 1f);

        public void ConfigureReferences(Camera dashboardCameraReference, Camera dogCameraReference, Camera droneCameraReference, Canvas dogCanvasReference, Canvas droneCanvasReference)
        {
            dashboardPresentationCamera = dashboardCameraReference;
            dogDisplayCamera = dogCameraReference;
            droneDisplayCamera = droneCameraReference;
            dogDisplayCanvas = dogCanvasReference;
            droneDisplayCanvas = droneCanvasReference;
        }

        private void Start()
        {
            Application.runInBackground = runInBackground;
            ConfigureCamera(dashboardPresentationCamera, 0);
            ConfigureCamera(dogDisplayCamera, 1);
            ConfigureCamera(droneDisplayCamera, 2);
            ConfigureCanvas(dogDisplayCanvas, 1);
            ConfigureCanvas(droneDisplayCanvas, 2);

            if (activateAdditionalDisplays && !Application.isEditor)
            {
                ActivateAdditionalDisplays();
            }

            if (launchFullscreen && !Application.isEditor)
            {
                ApplyFullscreen();
            }

            if (logStartupDiagnostics)
            {
                LogStartupDiagnostics();
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
            {
                Screen.fullScreen = !Screen.fullScreen;
            }
        }

        private void ConfigureCamera(Camera targetCamera, int targetDisplay)
        {
            if (targetCamera == null)
            {
                return;
            }

            targetCamera.enabled = true;
            targetCamera.targetTexture = null;
            targetCamera.targetDisplay = targetDisplay;
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = displayBackground;
            targetCamera.cullingMask = 0;
            targetCamera.depth = -100f;
            targetCamera.useOcclusionCulling = false;
            targetCamera.allowHDR = false;
            targetCamera.allowMSAA = false;
        }

        private static void ConfigureCanvas(Canvas canvas, int targetDisplay)
        {
            if (canvas == null)
            {
                return;
            }

            canvas.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.targetDisplay = targetDisplay;
            canvas.transform.localScale = Vector3.one;
        }

        private static void ActivateAdditionalDisplays()
        {
            for (int displayIndex = 1; displayIndex < Mathf.Min(3, Display.displays.Length); displayIndex++)
            {
                Display.displays[displayIndex].Activate();
            }
        }

        private static void ApplyFullscreen()
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Display mainDisplay = Display.main;
            if (mainDisplay != null && mainDisplay.systemWidth > 0 && mainDisplay.systemHeight > 0)
            {
                Screen.SetResolution(mainDisplay.systemWidth, mainDisplay.systemHeight, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.fullScreen = true;
            }
        }

        private void LogStartupDiagnostics()
        {
            AutoShepherdPresentationController presentation = FindFirstObjectByType<AutoShepherdPresentationController>(FindObjectsInactive.Include);
            AutoShepherdTelemetryProvider telemetry = FindFirstObjectByType<AutoShepherdTelemetryProvider>(FindObjectsInactive.Include);
            AutoShepherdFlockAnalysis analysis = FindFirstObjectByType<AutoShepherdFlockAnalysis>(FindObjectsInactive.Include);
            AutoShepherdDispersionGraph graph = FindFirstObjectByType<AutoShepherdDispersionGraph>(FindObjectsInactive.Include);
            AutoShepherdPresentationProgress progress = FindFirstObjectByType<AutoShepherdPresentationProgress>(FindObjectsInactive.Include);
            AutoShepherdTargetObjectiveController objective = FindFirstObjectByType<AutoShepherdTargetObjectiveController>(FindObjectsInactive.Include);

            Debug.Log($"[AutoShepherdRuntime] scene={SceneManager.GetActiveScene().name}, modes={(presentation != null ? presentation.ConfiguredModeCount : 0)}, " +
                $"dashboardCamera={(dashboardPresentationCamera != null ? dashboardPresentationCamera.name : "missing")}, " +
                $"dogFeedCamera={(dogDisplayCamera != null ? dogDisplayCamera.name : "missing")}, " +
                $"droneFeedCamera={(droneDisplayCamera != null ? droneDisplayCamera.name : "missing")}, " +
                $"telemetry={(telemetry != null ? "ok" : "missing")}, analysis={(analysis != null ? "ok" : "missing")}, " +
                $"graph={(graph != null ? "ok" : "missing")}, history={(analysis != null ? analysis.HistorySampleCount : 0)}, " +
                $"progress={(progress != null ? "ok" : "missing")}, " +
                $"goal={(objective != null ? $"ok R={objective.TargetRadius:0.0} primary={objective.RequiredPrimaryProportion:0.00} outer={objective.RequiredOuterProportion:0.00}" : "missing")}.", this);
        }
    }
}
