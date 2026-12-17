using System.Text;
using UnityEngine;

namespace AutoShepherd
{
    public enum AutoShepherdLoopComponent
    {
        Control,
        DogController,
        CreatureMover,
        SheepController,
        FlockAnalysis,
        ObjectiveController,
        EnergyTelemetry,
        DispersionGraph,
        GraphMeshBuild,
        PresentationController,
        PresentationProgress,
        ProgressMeshBuild
    }

    public static class AutoShepherdLoopDiagnostics
    {
        private struct Timing
        {
            public double totalMilliseconds;
            public double maximumMilliseconds;
            public int calls;
        }

        private static readonly Timing[] Timings = new Timing[(int)AutoShepherdLoopComponent.ProgressMeshBuild + 1];

        public static bool Enabled { get; private set; }

        public static void Configure(bool enabled)
        {
            Enabled = enabled;
            Reset();
        }

        public static void Record(AutoShepherdLoopComponent component, double startedAt)
        {
            if (!Enabled)
            {
                return;
            }

            double elapsedMilliseconds = (Time.realtimeSinceStartupAsDouble - startedAt) * 1000.0;
            int index = (int)component;
            Timing timing = Timings[index];
            timing.totalMilliseconds += elapsedMilliseconds;
            timing.maximumMilliseconds = System.Math.Max(timing.maximumMilliseconds, elapsedMilliseconds);
            timing.calls++;
            Timings[index] = timing;
        }

        public static string ConsumeSummary()
        {
            if (!Enabled)
            {
                return string.Empty;
            }

            StringBuilder summary = new StringBuilder(256);
            for (int i = 0; i < Timings.Length; i++)
            {
                Timing timing = Timings[i];
                if (timing.calls == 0)
                {
                    continue;
                }

                if (summary.Length > 0)
                {
                    summary.Append(';');
                }

                summary.Append((AutoShepherdLoopComponent)i)
                    .Append("_ms[avg=")
                    .Append((timing.totalMilliseconds / timing.calls).ToString("F3"))
                    .Append(",total=")
                    .Append(timing.totalMilliseconds.ToString("F2"))
                    .Append(",max=")
                    .Append(timing.maximumMilliseconds.ToString("F3"))
                    .Append(",calls=")
                    .Append(timing.calls)
                    .Append(']');
                Timings[i] = default;
            }

            return summary.ToString();
        }

        private static void Reset()
        {
            for (int i = 0; i < Timings.Length; i++)
            {
                Timings[i] = default;
            }
        }
    }
}