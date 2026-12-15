using UnityEngine;

namespace AutoShepherd
{
    public sealed class AutoShepherdTelemetryProvider : MonoBehaviour
    {
        [SerializeField] private AutoShepherdFlockAnalysis analysis;

        public AutoShepherdFlockAnalysis Analysis => analysis;
        public AutoShepherdFlockSnapshot Snapshot => analysis != null ? analysis.Snapshot : default;

        public void ConfigureAnalysis(AutoShepherdFlockAnalysis flockAnalysis)
        {
            analysis = flockAnalysis;
        }

        private void Awake()
        {
            if (analysis == null)
            {
                analysis = GetComponent<AutoShepherdFlockAnalysis>();
            }

        }
    }
}
