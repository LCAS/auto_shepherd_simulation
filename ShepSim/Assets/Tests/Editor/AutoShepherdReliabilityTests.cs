using System.Collections.Generic;
using System.Reflection;
using Type = System.Type;
using AutoShepherd;
using Controller;
using UnityEditor;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AutoShepherdTests
{
    public sealed class AutoShepherdReliabilityTests
    {
        [Test]
        public void TargetCompletionUsesSixtyAndEightyPercentThresholds()
        {
            GameObject targetObject = new GameObject("TestGoal");
            AutoShepherdTargetObjectiveController objective = targetObject.AddComponent<AutoShepherdTargetObjectiveController>();
            objective.ConfigureReferences(targetObject.transform, null, null);
            List<Vector3> sheepPositions = new List<Vector3>();
            for (int i = 0; i < 30; i++) sheepPositions.Add(new Vector3(0f, 20f, 0f));
            for (int i = 0; i < 10; i++) sheepPositions.Add(new Vector3(10f, -20f, 0f));
            for (int i = 0; i < 10; i++) sheepPositions.Add(new Vector3(20f, 0f, 0f));

            Assert.That(objective.TryEvaluateCurrentTarget(sheepPositions, out AutoShepherdTargetMetrics metrics), Is.True);
            Assert.That(metrics.sheepWithinPrimaryTarget, Is.EqualTo(30));
            Assert.That(metrics.sheepWithinOuterTolerance, Is.EqualTo(40));
            Assert.That(metrics.proportionWithinPrimaryTarget, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(metrics.proportionWithinOuterTolerance, Is.EqualTo(0.8f).Within(0.001f));

            Object.DestroyImmediate(targetObject);
        }

        [Test]
        public void TargetMetricsUseHorizontalDistanceOnly()
        {
            GameObject targetObject = new GameObject("TestGoal");
            AutoShepherdTargetObjectiveController objective = targetObject.AddComponent<AutoShepherdTargetObjectiveController>();
            objective.ConfigureReferences(targetObject.transform, null, null);
            List<Vector3> sheepPositions = new List<Vector3> { new Vector3(0f, 1000f, 0f) };

            Assert.That(objective.TryEvaluateCurrentTarget(sheepPositions, out AutoShepherdTargetMetrics metrics), Is.True);
            Assert.That(metrics.sheepWithinPrimaryTarget, Is.EqualTo(1));
            Assert.That(metrics.sheepWithinOuterTolerance, Is.EqualTo(1));

            Object.DestroyImmediate(targetObject);
        }

        [Test]
        public void ClusterAnalysisCreatesConnectedComponentsAndSingletons()
        {
            List<Vector3> positions = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(20f, 0f, 0f)
            };

            List<List<Vector3>> clusters = AutoShepherdFlockClustering.BuildClusters(positions, 2f, 2);

            Assert.That(clusters.Count, Is.EqualTo(2));
            Assert.That(clusters[0].Count, Is.EqualTo(2));
            Assert.That(clusters[1].Count, Is.EqualTo(1));
        }

        [Test]
        public void PresentationProgressIsClampedAndNormalized()
        {
            Assert.That(AutoShepherdPresentationController.CalculateModeProgress(0f, 20f), Is.EqualTo(0f));
            Assert.That(AutoShepherdPresentationController.CalculateModeProgress(5f, 20f), Is.EqualTo(0.25f));
            Assert.That(AutoShepherdPresentationController.CalculateModeProgress(10f, 20f), Is.EqualTo(0.5f));
            Assert.That(AutoShepherdPresentationController.CalculateModeProgress(15f, 20f), Is.EqualTo(0.75f));
            Assert.That(AutoShepherdPresentationController.CalculateModeProgress(20f, 20f), Is.EqualTo(1f));
        }

        [Test]
        public void DispersionGraphBuildsFiniteMeshFromHistory()
        {
            GameObject analysisObject = new GameObject("TestFlockAnalysis");
            AutoShepherdFlockAnalysis analysis = analysisObject.AddComponent<AutoShepherdFlockAnalysis>();
            List<AutoShepherdDispersionSample> history = (List<AutoShepherdDispersionSample>)typeof(AutoShepherdFlockAnalysis)
                .GetField("_dispersionHistory", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(analysis);
            history.Add(new AutoShepherdDispersionSample(1f, 2.5f, false, 1f, 0.5f, 0.2f));
            history.Add(new AutoShepherdDispersionSample(4f, 3.75f, false, 2f, 0.8f, 0.6f));
            history.Add(new AutoShepherdDispersionSample(8f, 2.8f, false, 3f, 1.1f, 0.9f));

            GameObject graphObject = new GameObject("TestDispersionGraph", typeof(RectTransform), typeof(CanvasRenderer));
            graphObject.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 240f);
            AutoShepherdDispersionGraph graph = graphObject.AddComponent<AutoShepherdDispersionGraph>();
            graph.Configure(analysis, null, null);

            VertexHelper vertexHelper = new VertexHelper();
            Mesh mesh = new Mesh();
            try
            {
                MethodInfo populateMesh = null;
                MethodInfo[] graphMethods = typeof(AutoShepherdDispersionGraph).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < graphMethods.Length; i++)
                {
                    ParameterInfo[] parameters = graphMethods[i].GetParameters();
                    if (graphMethods[i].Name == "OnPopulateMesh" && parameters.Length == 1 && parameters[0].ParameterType == typeof(VertexHelper))
                    {
                        populateMesh = graphMethods[i];
                        break;
                    }
                }

                Assert.That(populateMesh, Is.Not.Null);
                populateMesh.Invoke(graph, new object[] { vertexHelper });
                vertexHelper.FillMesh(mesh);

                Assert.That(graph.HistorySampleCount, Is.EqualTo(3));
                Assert.That(graph.PlottedSampleCount, Is.EqualTo(3));
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                Assert.That(graph.GeneratedVertexCount, Is.EqualTo(mesh.vertexCount));
                Assert.That(graph.PlotSize.x, Is.EqualTo(640f));
                Assert.That(graph.PlotSize.y, Is.EqualTo(240f));
                Assert.That(mesh.triangles.Length, Is.GreaterThan(0));
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Assert.That(float.IsNaN(vertex.x) || float.IsInfinity(vertex.x), Is.False);
                    Assert.That(float.IsNaN(vertex.y) || float.IsInfinity(vertex.y), Is.False);
                }

                AutoShepherdGraphMetric[] metrics =
                {
                    AutoShepherdGraphMetric.CohesionRadius,
                    AutoShepherdGraphMetric.NearestNeighbourSeparation,
                    AutoShepherdGraphMetric.Alignment
                };
                for (int i = 0; i < metrics.Length; i++)
                {
                    graph.Configure(analysis, null, null, metrics[i]);
                    mesh.Clear();
                    populateMesh.Invoke(graph, new object[] { vertexHelper });
                    vertexHelper.FillMesh(mesh);
                    Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                    Assert.That(graph.PlottedSampleCount, Is.EqualTo(3));
                    Assert.That(graph.DisplayMaximum, Is.GreaterThan(graph.DisplayMinimum));
                    if (metrics[i] == AutoShepherdGraphMetric.Alignment)
                    {
                        Assert.That(graph.DisplayMinimum, Is.EqualTo(0f));
                        Assert.That(graph.DisplayMaximum, Is.EqualTo(1f));
                    }
                }

                int continuousMeshVertexCount = mesh.vertexCount;
                graph.Configure(analysis, null, null, AutoShepherdGraphMetric.Dispersion);
                history[1] = new AutoShepherdDispersionSample(4f, 3.75f, true);
                mesh.Clear();
                populateMesh.Invoke(graph, new object[] { vertexHelper });
                vertexHelper.FillMesh(mesh);
                Assert.That(graph.HistorySampleCount, Is.EqualTo(3));
                Assert.That(mesh.vertexCount, Is.LessThan(continuousMeshVertexCount));
            }
            finally
            {
                vertexHelper.Dispose();
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(graphObject);
                Object.DestroyImmediate(analysisObject);
            }
        }

        [Test]
        public void DualPerspectiveSceneBuildsThreeMetricGraphsFromSharedHistory()
        {
            Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Field Simulation.unity");
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Field Simulation.unity", OpenSceneMode.Single);
            }

            GameObject dualPerspective = GameObject.Find("DualPerspective");
            Assert.That(dualPerspective, Is.Not.Null);
            AutoShepherdDualPerspectiveGraphDashboard dashboard = dualPerspective.GetComponent<AutoShepherdDualPerspectiveGraphDashboard>();
            Assert.That(dashboard, Is.Not.Null);
            dashboard.BuildDashboard();
            dashboard.SetVerticalBounds(0.05f, 0.25f);
            Assert.That(dashboard.Graphs.Count, Is.EqualTo(3));
            RectTransform summaryRect = dualPerspective.transform.Find("Summary") as RectTransform;
            Assert.That(summaryRect, Is.Not.Null);
            Assert.That(summaryRect.anchorMin.y, Is.EqualTo(0.27f).Within(0.0001f));
            Assert.That(summaryRect.anchorMax.y, Is.EqualTo(0.33f).Within(0.0001f));
            Assert.That(summaryRect.anchorMin.y, Is.GreaterThanOrEqualTo(0.25f));

            AutoShepherdGraphMetric[] expectedMetrics =
            {
                AutoShepherdGraphMetric.CohesionRadius,
                AutoShepherdGraphMetric.NearestNeighbourSeparation,
                AutoShepherdGraphMetric.Alignment
            };
            for (int i = 0; i < expectedMetrics.Length; i++)
            {
                Assert.That(dashboard.Graphs[i].Metric, Is.EqualTo(expectedMetrics[i]));
                Assert.That(dashboard.Graphs[i].HistorySampleCount, Is.EqualTo(dashboard.Graphs[0].HistorySampleCount));
                Assert.That(dashboard.Graphs[i].transform.parent.parent, Is.SameAs(dashboard.transform.Find("DispersionGraph")));
            }
        }

        [Test]
        public void GroundAndAerialAnalysisCameraAccentRulesShareGreenColor()
        {
            Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Field Simulation.unity");
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Field Simulation.unity", OpenSceneMode.Single);
            }

            Transform groundRoot = FindSceneTransform(scene, "GroundAnalysis");
            Transform aerialRoot = FindSceneTransform(scene, "AerialAnalysis");
            Assert.That(groundRoot, Is.Not.Null);
            Assert.That(aerialRoot, Is.Not.Null);
            Transform groundRule = groundRoot.Find("CameraPanel_UGVGroundanalysis/AccentRule");
            Transform aerialRule = aerialRoot.Find("CameraPanel_UAVAerialanalysis/AccentRule");
            Transform groundDivider = groundRoot.Find("InformationColumn/Rule");
            Transform aerialDivider = aerialRoot.Find("InformationColumn/Rule");
            Assert.That(groundRule, Is.Not.Null);
            Assert.That(aerialRule, Is.Not.Null);
            Assert.That(groundDivider, Is.Not.Null);
            Assert.That(aerialDivider, Is.Not.Null);
            AssertGraphicsMatch(groundRule, aerialRule);
            AssertGraphicsMatch(groundDivider, aerialDivider);
        }

        [Test]
        public void AnalyticalHeadersCenterTitlesAndMoveTheSharedDividerDown()
        {
            Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Field Simulation.unity");
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Field Simulation.unity", OpenSceneMode.Single);
            }

            MethodInfo polish = typeof(AutoShepherdPresentationController)
                .GetMethod("PolishDashboardHierarchy", BindingFlags.Static | BindingFlags.NonPublic);
            string[] rootNames = { "AerialAnalysis", "GroundAnalysis", "DualPerspective" };
            for (int i = 0; i < rootNames.Length; i++)
            {
                Transform root = FindSceneTransform(scene, rootNames[i]);
                Assert.That(root, Is.Not.Null);
                polish.Invoke(null, new object[] { root, rootNames[i] == "DualPerspective" });

                RectTransform title = root.Find("SharedBranding/ModeTitle") as RectTransform;
                Assert.That(title, Is.Not.Null);
                Assert.That(title.anchorMin.x, Is.EqualTo(0.31f).Within(0.0001f));
                Assert.That(title.anchorMax.x, Is.EqualTo(0.98f).Within(0.0001f));
                Assert.That(title.anchorMin.y, Is.EqualTo(0.2f).Within(0.0001f));
                Assert.That(title.anchorMax.y, Is.EqualTo(0.8f).Within(0.0001f));

                RectTransform divider = root.Find("SharedBranding/Rule") as RectTransform;
                Assert.That(divider, Is.Not.Null);
                Assert.That(divider.anchoredPosition.y, Is.EqualTo(-2f).Within(0.0001f));
            }
        }

        [Test]
        public void EnergyIntegrationIsFrameRateIndependentAndUsesWattHours()
        {
            double coarse = AutoShepherdPlatformEnergyTelemetry.IntegrateEnergyWattHours(170d, 600d);
            double fine = 0d;
            for (int i = 0; i < 6000; i++)
            {
                fine += AutoShepherdPlatformEnergyTelemetry.IntegrateEnergyWattHours(170d, 0.1d);
            }

            Assert.That(coarse, Is.EqualTo(28.3333333333d).Within(0.000001d));
            Assert.That(fine, Is.EqualTo(coarse).Within(0.000001d));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.FormatEnergy(1240d), Is.EqualTo("1.24 kWh"));
        }

        [Test]
        public void EnergyModelsUseGroundLocomotionAndAerialAltitudeActivity()
        {
            float idle = AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(0f, 0f);
            float slow = AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(0.5f, 0f);
            float typical = AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(2.5f, 0f);
            float fast = AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(5f, 0f);
            float turning = AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(0f, 90f);
            Assert.That(idle, Is.EqualTo(40f));
            Assert.That(slow, Is.InRange(70f, 75f));
            Assert.That(typical, Is.InRange(150f, 160f));
            Assert.That(fast, Is.EqualTo(240f));
            Assert.That(turning, Is.GreaterThan(idle).And.LessThan(idle + 12f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateGroundPowerWatts(20f, 360f), Is.EqualTo(250f));

            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(10f, 0f, 0f), Is.EqualTo(107f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(30f, 0f, 0f), Is.EqualTo(121f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(60f, 0f, 0f), Is.EqualTo(142f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(10f, 5f, 0f), Is.EqualTo(117f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(10f, 0f, 2f), Is.EqualTo(127f));
            Assert.That(AutoShepherdPlatformEnergyTelemetry.EstimateAerialPowerWatts(1000f, 50f, 20f), Is.EqualTo(220f));
        }

        [Test]
        public void EnergyTelemetryUsesPhysicalActivityInsteadOfCommandsOrCameraZoom()
        {
            GameObject dogObject = new GameObject("TestDog");
            DogController dog = dogObject.AddComponent<DogController>();
            dogObject.transform.position = new Vector3(10000f, 0f, 10000f);
            GameObject aerialObject = new GameObject("TestAerialCamera");
            aerialObject.transform.position = new Vector3(10000f, 10f, 10000f);
            Camera aerialCamera = aerialObject.AddComponent<Camera>();
            GameObject telemetryObject = new GameObject("TestEnergyTelemetry");
            AutoShepherdPlatformEnergyTelemetry telemetry = telemetryObject.AddComponent<AutoShepherdPlatformEnergyTelemetry>();
            telemetry.ConfigureReferences(dog, aerialObject.transform, null);
            telemetry.ResetSession();

            try
            {
                telemetry.AccumulateSimulationEnergy(1f, 1);
                Assert.That(telemetry.GroundPowerWatts, Is.EqualTo(40f));
                Assert.That(telemetry.AerialPowerWatts, Is.EqualTo(107f));

                CreatureMover mover = dog.GetComponent<CreatureMover>();
                Vector2 movementAxis = new Vector2(0f, 1f);
                Vector3 movementCommand = dogObject.transform.position + Vector3.forward * 20f;
                bool run = true;
                bool jump = false;
                mover.SetInput(in movementAxis, in movementCommand, in run, in jump);
                telemetry.AccumulateSimulationEnergy(1f, 2);
                Assert.That(telemetry.GroundPowerWatts, Is.EqualTo(40f));

                dogObject.transform.position += Vector3.forward * 0.5f;
                dogObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                telemetry.AccumulateSimulationEnergy(1f, 3);
                Assert.That(telemetry.GroundSpeedMetresPerSecond, Is.EqualTo(0.5f));
                Assert.That(telemetry.GroundPowerWatts, Is.GreaterThan(70f));

                dogObject.transform.position += Vector3.forward * 4.5f;
                dogObject.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                aerialObject.transform.position += new Vector3(5f, 20f, 0f);
                telemetry.AccumulateSimulationEnergy(1f, 4);
                Assert.That(telemetry.GroundSpeedMetresPerSecond, Is.EqualTo(4.5f));
                Assert.That(telemetry.GroundPowerWatts, Is.GreaterThan(200f));
                Assert.That(telemetry.AerialAltitudeAboveGroundMetres, Is.EqualTo(30f).Within(0.1f));
                Assert.That(telemetry.AerialSpeedMetresPerSecond, Is.EqualTo(5f));
                Assert.That(telemetry.AerialClimbRateMetresPerSecond, Is.EqualTo(20f));
                Assert.That(telemetry.AerialPowerWatts, Is.EqualTo(171f));

                aerialCamera.fieldOfView = 90f;
                telemetry.AccumulateSimulationEnergy(1f, 5);
                float powerBeforeZoomChange = telemetry.AerialPowerWatts;
                aerialCamera.fieldOfView = 30f;
                telemetry.AccumulateSimulationEnergy(1f, 6);
                Assert.That(telemetry.AerialPowerWatts, Is.EqualTo(powerBeforeZoomChange));

                dogObject.transform.position += Vector3.right * 100f;
                telemetry.ResetMovementBaselines();
                telemetry.AccumulateSimulationEnergy(0.1f, 7);
                Assert.That(telemetry.GroundSpeedMetresPerSecond, Is.EqualTo(0f));
                Assert.That(telemetry.GroundPowerWatts, Is.EqualTo(40f));
                Assert.That(telemetry.GroundEnergyWh, Is.GreaterThan(0d));
            }
            finally
            {
                Object.DestroyImmediate(telemetryObject);
                Object.DestroyImmediate(dogObject);
                Object.DestroyImmediate(aerialObject);
            }
        }

        [Test]
        public void ObjectiveEnergyCompletionIsOnceOnlyAndPreservesCumulativeEnergy()
        {
            GameObject objectiveObject = new GameObject("TestObjective");
            AutoShepherdTargetObjectiveController objective = objectiveObject.AddComponent<AutoShepherdTargetObjectiveController>();
            GameObject dogObject = new GameObject("TestDog");
            DogController dog = dogObject.AddComponent<DogController>();
            dogObject.transform.position = new Vector3(10000f, 0f, 10000f);
            GameObject aerialObject = new GameObject("TestAerialCamera");
            aerialObject.transform.position = new Vector3(10000f, 10f, 10000f);
            GameObject telemetryObject = new GameObject("TestEnergyTelemetry");
            AutoShepherdPlatformEnergyTelemetry telemetry = telemetryObject.AddComponent<AutoShepherdPlatformEnergyTelemetry>();
            telemetry.ConfigureReferences(dog, aerialObject.transform, objective);
            telemetry.ResetSession();
            telemetry.BeginObjective(1);
            telemetry.AccumulateSimulationEnergy(600f, Time.frameCount);

            dog.SetTarget(dogObject.transform.position + Vector3.forward * 20f);
            telemetry.AccumulateSimulationEnergy(1f, Time.frameCount + 1);

            MethodInfo latch = typeof(AutoShepherdTargetObjectiveController).GetMethod("LatchObjectiveCompletion", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(latch, Is.Not.Null);
            latch.Invoke(objective, null);
            latch.Invoke(objective, null);

            Assert.That(telemetry.SuccessfulGatherings, Is.EqualTo(1));
            Assert.That(telemetry.CompletedObjectiveRecords.Count, Is.EqualTo(1));
            Assert.That(telemetry.CompletedObjectiveRecords[0].groundEnergyWh, Is.EqualTo(6.6777777778d).Within(0.001d));
            Assert.That(telemetry.CompletedObjectiveRecords[0].droneEnergyWh, Is.EqualTo(17.8630555556d).Within(0.001d));
            double groundEnergy = telemetry.GroundEnergyWh;
            double aerialEnergy = telemetry.AerialEnergyWh;

            telemetry.BeginObjective(2);
            Assert.That(telemetry.CurrentObjectiveGroundEnergyWh, Is.EqualTo(0d));
            Assert.That(telemetry.CurrentObjectiveAerialEnergyWh, Is.EqualTo(0d));
            Assert.That(telemetry.GroundEnergyWh, Is.EqualTo(groundEnergy));
            Assert.That(telemetry.AerialEnergyWh, Is.EqualTo(aerialEnergy));
            telemetry.BeginObjective(3);
            Assert.That(telemetry.InterruptedObjectives, Is.EqualTo(1));
            Assert.That(telemetry.SuccessfulGatherings, Is.EqualTo(1));

            Object.DestroyImmediate(telemetryObject);
            Object.DestroyImmediate(dogObject);
            Object.DestroyImmediate(aerialObject);
            Object.DestroyImmediate(objectiveObject);
        }

        [Test]
        public void EnergyTelemetryExcludesExplicitRobotAndCameraTeleports()
        {
            GameObject dogObject = new GameObject("TestDog");
            DogController dog = dogObject.AddComponent<DogController>();
            GameObject aerialObject = new GameObject("TestAerialCamera");
            GameObject telemetryObject = new GameObject("TestEnergyTelemetry");
            AutoShepherdPlatformEnergyTelemetry telemetry = telemetryObject.AddComponent<AutoShepherdPlatformEnergyTelemetry>();
            telemetry.ConfigureReferences(dog, aerialObject.transform, null);
            telemetry.ResetSession();
            telemetry.AccumulateSimulationEnergy(0.1f, 200);
            double groundEnergyBeforeRecovery = telemetry.GroundEnergyWh;
            double aerialEnergyBeforeRecovery = telemetry.AerialEnergyWh;

            dogObject.transform.position = new Vector3(100f, 0f, 0f);
            aerialObject.transform.position = new Vector3(1000f, 500f, 0f);
            telemetry.ResetMovementBaselines();
            telemetry.AccumulateSimulationEnergy(0.1f, 201);

            Assert.That(telemetry.GroundDistanceMetres, Is.EqualTo(0f));
            Assert.That(telemetry.AerialDistanceMetres, Is.EqualTo(0f));
            Assert.That(telemetry.GroundSpeedMetresPerSecond, Is.EqualTo(0f));
            Assert.That(telemetry.AerialSpeedMetresPerSecond, Is.EqualTo(0f));
            Assert.That(telemetry.GroundTurnRateDegreesPerSecond, Is.EqualTo(0f));
            Assert.That(telemetry.AerialClimbRateMetresPerSecond, Is.EqualTo(0f));
            Assert.That(telemetry.GroundPowerWatts, Is.EqualTo(40f));
            Assert.That(telemetry.AerialPowerWatts, Is.EqualTo(160f));
            Assert.That(telemetry.GroundEnergyWh, Is.GreaterThan(groundEnergyBeforeRecovery));
            Assert.That(telemetry.AerialEnergyWh, Is.GreaterThan(aerialEnergyBeforeRecovery));

            Object.DestroyImmediate(telemetryObject);
            Object.DestroyImmediate(dogObject);
            Object.DestroyImmediate(aerialObject);
        }

        private static void AssertGraphicsMatch(Transform first, Transform second)
        {
            Color groundColor = first.GetComponent<Image>().color;
            Color aerialColor = second.GetComponent<Image>().color;
            Assert.That(groundColor.r, Is.EqualTo(aerialColor.r).Within(0.0001f));
            Assert.That(groundColor.g, Is.EqualTo(aerialColor.g).Within(0.0001f));
            Assert.That(groundColor.b, Is.EqualTo(aerialColor.b).Within(0.0001f));
        }

        private static Transform FindSceneTransform(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] descendants = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < descendants.Length; j++)
                {
                    if (descendants[j].name == objectName)
                    {
                        return descendants[j];
                    }
                }
            }

            return null;
        }

        [Test]
        public void TargetOccupancyBindingRendersNormalizedFill()
        {
            GameObject row = new GameObject("TargetMetric", typeof(RectTransform));
            AutoShepherdMetricBinding binding = new AutoShepherdMetricBinding();
            binding.Configure(row, null);

            try
            {
                binding.SetOccupancy(0.6f, 0.6f);
                Image fill = row.transform.Find("TargetOccupancyTrack/Fill").GetComponent<Image>();
                RectTransform threshold = row.transform.Find("TargetOccupancyTrack/Threshold") as RectTransform;
                Assert.That(fill.type, Is.EqualTo(Image.Type.Filled));
                Assert.That(fill.fillMethod, Is.EqualTo(Image.FillMethod.Horizontal));
                Assert.That(fill.fillAmount, Is.EqualTo(0.6f).Within(0.0001f));
                Assert.That(threshold.anchorMin.x, Is.EqualTo(0.6f).Within(0.0001f));

                binding.SetOccupancy(0.4f, 0.8f);
                Assert.That(fill.fillAmount, Is.EqualTo(0.4f).Within(0.0001f));
                Assert.That(threshold.anchorMin.x, Is.EqualTo(0.8f).Within(0.0001f));
                Assert.That(fill.color, Is.Not.EqualTo(new Color(0.34f, 0.76f, 0.49f, 1f)));
            }
            finally
            {
                Object.DestroyImmediate(row);
            }
        }

        [Test]
        public void EmptyClusterRefreshDisablesPreviousBoundaryMarkers()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            GameObject markerObject = new GameObject("PreviousBoundaryMarker");
            List<Transform> markers = (List<Transform>)typeof(Control)
                .GetField("m_BoundaryVisuals", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            markers.Add(markerObject.transform);

            try
            {
                typeof(Control).GetMethod("RenderBoundaryRings", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(control, new object[] { new List<List<Vector3>>() });
                Assert.That(markerObject.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
                Object.DestroyImmediate(markerObject);
            }
        }

        [Test]
        public void GoalDiskWindingFacesPositiveY()
        {
            Vector3 firstEdge = new Vector3(1f, 0f, 0f);
            Vector3 secondEdge = new Vector3(0f, 0f, 1f);
            Vector3 normal = Vector3.Cross(secondEdge, firstEdge).normalized;

            Assert.That(normal.y, Is.GreaterThan(0.99f));
        }

        [Test]
        public void FenceManagerExposesOrderedYamlBoundaryBeforeFenceInstancesExist()
        {
            GameObject managerObject = new GameObject("TestFenceManager");
            FenceManager manager = managerObject.AddComponent<FenceManager>();
            string yaml = "boundary:\n  - latitude: 40.0\n    longitude: -70.0\n  - latitude: 40.0\n    longitude: -69.9999\n  - latitude: 39.9999\n    longitude: -69.9999\n  - latitude: 39.9999\n    longitude: -70.0\n";
            typeof(FenceManager).GetField("fenceMapYaml", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SetValue(manager, new TextAsset(yaml));

            Assert.That(manager.TryGetBoundaryWorldPoints(out List<Vector3> boundary), Is.True);
            Assert.That(boundary, Has.Count.EqualTo(4));
            Assert.That(manager.fencePoses, Is.Empty);

            Object.DestroyImmediate(managerObject);
        }

        [Test]
        public void PlannerKeepsOpenGroundRouteDirectAndRejectsPaddingViolations()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 20f, 20f);
            Vector3 start = new Vector3(2f, 0f, 10f);
            Vector3 goal = new Vector3(18f, 0f, 10f);

            Assert.That(AutoShepherdPathPlanner.IsNavigable(new Vector3(0.5f, 0f, 10f), boundary, 1f), Is.False);
            Assert.That(AutoShepherdPathPlanner.IsNavigable(new Vector3(-1f, 0f, 10f), boundary, 1f), Is.False);
            Assert.That(AutoShepherdPathPlanner.TryPlan(boundary, start, goal, null, 1f, 1f, 2f, 12f, Vector3.zero, false, 12000, out List<Vector3> path), Is.True);
            Assert.That(path, Has.Count.EqualTo(2));
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f), Is.True);
        }

        [Test]
        public void PlannerRoutesAroundPhysicalFenceFootprintInsideYamlField()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 20f, 20f);
            List<List<Vector2>> fenceFootprints = new List<List<Vector2>>
            {
                new List<Vector2>
                {
                    new Vector2(9f, 6f), new Vector2(11f, 6f),
                    new Vector2(11f, 14f), new Vector2(9f, 14f)
                }
            };
            Vector3 start = new Vector3(3f, 0f, 10f);
            Vector3 goal = new Vector3(17f, 0f, 10f);

            Assert.That(AutoShepherdPathPlanner.IsNavigable(new Vector3(10f, 0f, 10f), boundary, 1f, fenceFootprints, 1f), Is.False);
            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, fenceFootprints, 1f, start, goal, null, 1f, 0.5f, 2f, 12f,
                Vector3.zero, false, 12000, out List<Vector3> path), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f, fenceFootprints, 1f), Is.True);
            Assert.That(path.Exists(point => point.z <= 5.05f || point.z >= 14.95f), Is.True);
        }

        [Test]
        public void PlannerRebuildsWalkabilityGridWhenFenceFootprintChanges()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 20f, 20f);
            List<List<Vector2>> fenceFootprints = new List<List<Vector2>>
            {
                new List<Vector2>
                {
                    new Vector2(9f, 0f), new Vector2(11f, 0f),
                    new Vector2(11f, 20f), new Vector2(9f, 20f)
                }
            };
            Vector3 start = new Vector3(3f, 0f, 10f);
            Vector3 goal = new Vector3(17f, 0f, 10f);

            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, fenceFootprints, 1f, start, goal, null, 1f, 1f, 1f, 0f,
                Vector3.zero, false, 12000, out _), Is.False);

            fenceFootprints.Clear();

            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, fenceFootprints, 1f, start, goal, null, 1f, 1f, 1f, 0f,
                Vector3.zero, false, 12000, out List<Vector3> path), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f, fenceFootprints, 1f), Is.True);
        }

        [Test]
        public void PlannerRelaxesFlockCostWhenAvoidanceDetourIsDisproportionate()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 30f, 20f);
            List<List<Vector3>> clusters = new List<List<Vector3>>
            {
                new List<Vector3>
                {
                    new Vector3(13f, 0f, 10f), new Vector3(14f, 0f, 10f),
                    new Vector3(15f, 0f, 10f), new Vector3(16f, 0f, 10f),
                    new Vector3(17f, 0f, 10f)
                }
            };
            Vector3 start = new Vector3(2f, 0f, 10f);
            Vector3 goal = new Vector3(28f, 0f, 10f);

            Assert.That(AutoShepherdPathPlanner.TryPlanWithFlockFallback(
                boundary, null, 0f, start, goal, clusters, 1f, 0.5f, 2f, 40f, 0.1f, 1.05f,
                Vector3.zero, false, true, 12000, out List<Vector3> path, out int avoidanceLevel), Is.True);
            Assert.That(avoidanceLevel, Is.EqualTo(1));
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f), Is.True);
        }

        [Test]
        public void PlannerUsesDirectPathWhenSegmentIsClearAndHasNoFlockCost()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 20f, 20f);
            Vector3 start = new Vector3(2f, 0f, 2f);
            Vector3 goal = new Vector3(18f, 0f, 18f);

            Assert.That(AutoShepherdPathPlanner.TryPlanWithFlockFallback(
                boundary, null, 0f, start, goal, null, 1f, 0.5f, 2f, 12f, 2f, 1.65f,
                Vector3.zero, false, true, 12000, out List<Vector3> path, out int avoidanceLevel), Is.True);
            Assert.That(path, Is.EqualTo(new[] { start, goal }));
            Assert.That(avoidanceLevel, Is.EqualTo(0));
        }

        [Test]
        public void UnreadableMeshFenceFootprintFallsBackToColliderBounds()
        {
            GameObject fenceObject = new GameObject("UnreadableFenceCollider");
            fenceObject.transform.position = new Vector3(3f, 0f, 5f);
            Mesh mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-2f, 0f, -0.5f), new Vector3(2f, 0f, -0.5f),
                    new Vector3(2f, 0f, 0.5f), new Vector3(-2f, 0f, 0.5f)
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            MeshCollider collider = fenceObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            mesh.UploadMeshData(true);

            try
            {
                Assert.That(mesh.isReadable, Is.False);
                List<Vector2> footprint = new List<Vector2>();
                Assert.That(AutoShepherdFenceGeometry.TryBuildWorldFootprint(collider, footprint), Is.True);
                Assert.That(footprint.Count, Is.EqualTo(4));
                Assert.That(footprint.Exists(point => Mathf.Abs(point.x - 3f) <= 2f && Mathf.Abs(point.y - 5f) <= 0.5f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(fenceObject);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void VegetationFenceClearanceSupportsNonConvexMeshColliders()
        {
            GameObject generatorObject = new GameObject("VegetationClearanceGenerator");
            AutoShepherdProceduralVegetation generator = generatorObject.AddComponent<AutoShepherdProceduralVegetation>();
            GameObject fenceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh mesh = fenceObject.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(fenceObject.GetComponent<BoxCollider>());
            MeshCollider collider = fenceObject.AddComponent<MeshCollider>();
            collider.convex = false;
            collider.sharedMesh = mesh;
            List<Collider> fenceColliders = (List<Collider>)typeof(AutoShepherdProceduralVegetation)
                .GetField("_fenceColliders", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(generator);
            fenceColliders.Add(collider);
            MethodInfo isTooClose = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("IsTooCloseToFence", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                Assert.That(collider.convex, Is.False);
                Assert.That((bool)isTooClose.Invoke(generator, new object[] { new Vector2(10f, 0f), 1f }), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(generatorObject);
                Object.DestroyImmediate(fenceObject);
            }
        }

        [Test]
        public void RotatedMeshFenceFootprintFeedsTheNavigationPlanner()
        {
            GameObject fenceObject = new GameObject("RotatedFenceCollider");
            fenceObject.transform.position = new Vector3(0f, 0f, 0f);
            fenceObject.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Mesh mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-5f, 0f, -0.1f), new Vector3(5f, 0f, -0.1f),
                    new Vector3(5f, 1f, -0.1f), new Vector3(-5f, 1f, -0.1f),
                    new Vector3(-5f, 0f, 0.1f), new Vector3(5f, 0f, 0.1f),
                    new Vector3(5f, 1f, 0.1f), new Vector3(-5f, 1f, 0.1f)
                },
                triangles = new[]
                {
                    0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7,
                    0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5,
                    2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7
                }
            };
            mesh.RecalculateBounds();
            MeshCollider collider = fenceObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            List<Vector2> footprint = new List<Vector2>();

            Assert.That(AutoShepherdFenceGeometry.TryBuildWorldFootprint(collider, footprint), Is.True);
            List<List<Vector2>> obstacles = new List<List<Vector2>> { footprint };
            Assert.That(AutoShepherdPathPlanner.IsClearOfObstacles(Vector3.zero, obstacles, 0.75f), Is.False);
            Assert.That(AutoShepherdPathPlanner.IsClearOfObstacles(new Vector3(3f, 0f, 3f), obstacles, 0.75f), Is.True);

            List<Vector3> boundary = Rectangle(-15f, -15f, 15f, 15f);
            Vector3 start = new Vector3(-10f, 0f, 0f);
            Vector3 goal = new Vector3(10f, 0f, 0f);
            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, obstacles, 0.75f, start, goal, null,
                1f, 0.5f, 2f, 12f, Vector3.zero, false, 12000, out List<Vector3> path), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f, obstacles, 0.75f), Is.True);
            Assert.That(path.Exists(point => Mathf.Abs(point.z) > 1.5f), Is.True);

            fenceObject.tag = "Fence";
            GameObject controlObject = new GameObject("TestPhysicalFenceControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> fieldPolygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
            for (int i = 0; i < boundary.Count; i++) fieldPolygon.Add(new Vector2(boundary[i].x, boundary[i].z));
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            List<List<Vector2>> controlObstacles = (List<List<Vector2>>)typeof(Control)
                .GetField("m_FenceObstacleFootprints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
            controlObstacles.Add(footprint);

            Assert.That(control.TryValidateMovementTarget(start, goal, out _), Is.False);
            MethodInfo routeMethod = typeof(Control).GetMethod("TryGetNavigationWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
            object[] routeArguments = { start, goal, null, Vector3.zero, Vector3.zero };
            Assert.That((bool)routeMethod.Invoke(control, routeArguments), Is.True);
            List<Vector3> controlPath = (List<Vector3>)typeof(Control)
                .GetField("m_NavigationPath", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
            Assert.That(controlPath.Exists(point => Mathf.Abs(point.z) > 1.5f), Is.True);

            Object.DestroyImmediate(controlObject);
            Object.DestroyImmediate(fenceObject);
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void PhysicalFenceEscapeMustIncreaseClearanceMonotonically()
        {
            List<List<Vector2>> obstacles = new List<List<Vector2>>
            {
                new List<Vector2>
                {
                    new Vector2(9f, 6f), new Vector2(11f, 6f),
                    new Vector2(11f, 14f), new Vector2(9f, 14f)
                }
            };

            Assert.That(AutoShepherdPathPlanner.IsMonotonicObstacleEscape(
                new Vector3(10f, 0f, 10f), new Vector3(12.5f, 0f, 10f), obstacles, 1f), Is.True);
            Assert.That(AutoShepherdPathPlanner.IsMonotonicObstacleEscape(
                new Vector3(10f, 0f, 10f), new Vector3(10.5f, 0f, 10f), obstacles, 1f), Is.False);
        }

        [Test]
        public void PlannerRoutesAroundFlockClusterDuringRepositioning()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 24f, 24f);
            List<List<Vector3>> clusters = new List<List<Vector3>>
            {
                new List<Vector3>
                {
                    new Vector3(11f, 0f, 11f), new Vector3(13f, 0f, 11f),
                    new Vector3(11f, 0f, 13f), new Vector3(13f, 0f, 13f)
                }
            };

            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, new Vector3(2f, 0f, 12f), new Vector3(22f, 0f, 12f), clusters,
                1f, 1f, 2f, 12f, new Vector3(12f, 0f, 12f), false, 12000, out List<Vector3> path), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f), Is.True);
            Assert.That(path.Exists(point => Mathf.Abs(point.z - 12f) > 3.5f), Is.True);
        }

        [Test]
        public void PlannerRoutesThroughConcaveFieldWithoutLeavingPaddedInterior()
        {
            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f),
                new Vector3(20f, 0f, 8f), new Vector3(8f, 0f, 8f),
                new Vector3(8f, 0f, 20f), new Vector3(0f, 0f, 20f)
            };

            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, new Vector3(4f, 0f, 15f), new Vector3(15f, 0f, 4f), null,
                1f, 1f, 2f, 12f, Vector3.zero, false, 12000, out List<Vector3> path), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(path, boundary, 1f), Is.True);
            Assert.That(path.Exists(point => point.x > 8f && point.z > 8f), Is.False);
        }

        [Test]
        public void InvalidTargetCorrectionSelectsOnlyValidatedPaddedSamples()
        {
            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f),
                new Vector3(20f, 0f, 8f), new Vector3(8f, 0f, 8f),
                new Vector3(8f, 0f, 20f), new Vector3(0f, 0f, 20f)
            };
            List<Vector3> safeSamples = new List<Vector3>
            {
                new Vector3(7f, 0f, 12f), new Vector3(12f, 0f, 7f)
            };
            Vector3 rawTarget = new Vector3(12f, 4f, 12f);

            Assert.That(AutoShepherdPathPlanner.IsNavigable(rawTarget, boundary, 1f), Is.False);
            Assert.That(AutoShepherdPathPlanner.TrySelectNearestValidSample(rawTarget, safeSamples, out Vector3 corrected), Is.True);
            Assert.That(AutoShepherdPathPlanner.IsNavigable(corrected, boundary, 1f), Is.True);
            Assert.That(corrected.y, Is.EqualTo(rawTarget.y));
            Assert.That(AutoShepherdPathPlanner.TrySelectNearestValidSample(rawTarget, null, out _), Is.False);
        }

        [Test]
        public void ValidConcaveGoalIsNotReplacedByBlockedDirectRay()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(new[]
            {
                new Vector2(0f, 0f), new Vector2(20f, 0f), new Vector2(20f, 8f),
                new Vector2(8f, 8f), new Vector2(8f, 20f), new Vector2(0f, 20f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            typeof(Control).GetField("m_HasFieldBounds", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            typeof(Control).GetField("m_FieldBounds", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, new Bounds(new Vector3(10f, 0f, 10f), new Vector3(20f, 0f, 20f)));

            GameObject fenceObject = new GameObject("ConcaveFenceRayBlocker");
            fenceObject.tag = "Fence";
            BoxCollider fenceCollider = fenceObject.AddComponent<BoxCollider>();
            fenceObject.transform.position = new Vector3(8f, 0.5f, 11f);
            fenceCollider.size = new Vector3(0.25f, 2f, 0.25f);

            Vector3 start = new Vector3(4f, 0f, 15f);
            Vector3 desiredGoal = new Vector3(15f, 0f, 4f);
            try
            {
                MethodInfo makeReachable = null;
                MethodInfo[] methods = typeof(Control).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    ParameterInfo[] parameters = methods[i].GetParameters();
                    if (methods[i].Name == "MakeReachableDogTarget" && parameters.Length == 3)
                    {
                        makeReachable = methods[i];
                        break;
                    }
                }

                Assert.That(makeReachable, Is.Not.Null);
                object[] arguments = { start, desiredGoal, null };
                Vector3 corrected = (Vector3)makeReachable.Invoke(control, arguments);
                Assert.That(corrected, Is.EqualTo(desiredGoal));
                Assert.That(AutoShepherdPathPlanner.IsNavigable(corrected, ToWorldBoundary(polygon), 1.2f), Is.True);
                Assert.That(AutoShepherdPathPlanner.TryPlan(
                    ToWorldBoundary(polygon), start, corrected, null, 1.2f, 1f, 2f, 12f,
                    Vector3.zero, false, 12000, out List<Vector3> route), Is.True);
                Assert.That(AutoShepherdPathPlanner.ValidatePath(route, ToWorldBoundary(polygon), 1.2f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(fenceObject);
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void BoundaryAlternativeSearchChecksBothSidesAndPrefersPreviousDirectionFirst()
        {
            MethodInfo getDirection = typeof(Control).GetMethod("GetBoundarySearchDirection", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(getDirection, Is.Not.Null);
            Assert.That((int)getDirection.Invoke(null, new object[] { 0, 0 }), Is.EqualTo(-1));
            Assert.That((int)getDirection.Invoke(null, new object[] { 0, 1 }), Is.EqualTo(1));
            Assert.That((int)getDirection.Invoke(null, new object[] { 1, 0 }), Is.EqualTo(1));
            Assert.That((int)getDirection.Invoke(null, new object[] { 1, 1 }), Is.EqualTo(-1));
        }

        [Test]
        public void BoundaryAlternativeUsesNearbyPhysicalFenceWithoutDirectRayHit()
        {
            GameObject controlObject = new GameObject("NearbyPhysicalFenceControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
            polygon.AddRange(new[]
            {
                new Vector2(0f, 0f), new Vector2(30f, 0f),
                new Vector2(30f, 30f), new Vector2(0f, 30f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, true);
            List<List<Vector2>> obstacles = (List<List<Vector2>>)typeof(Control)
                .GetField("m_FenceObstacleFootprints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
            obstacles.Add(new List<Vector2>
            {
                new Vector2(10f, 9f), new Vector2(12f, 9f),
                new Vector2(12f, 11f), new Vector2(10f, 11f)
            });

            MethodInfo findAlternative = typeof(Control).GetMethod("TryFindBoundaryAlternative", BindingFlags.Instance | BindingFlags.NonPublic);
            Vector3 dogPosition = new Vector3(8f, 0f, 10f);
            Vector3 goal = new Vector3(8f, 0f, 20f);
            object[] arguments = { dogPosition, goal, goal, new Vector3(15f, 0f, 20f), null };

            try
            {
                Assert.That((bool)findAlternative.Invoke(control, arguments), Is.True);
                Assert.That((string)typeof(Control).GetField("m_LastBoundarySearchResult", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(control), Is.EqualTo("nearby_physical_obstacle_detour_selected"));
                Assert.That((Vector3)arguments[4], Is.Not.EqualTo(dogPosition));
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void BoundaryFollowWaypointDoesNotStopAtArrivalRadius()
        {
            GameObject controlObject = new GameObject("BoundaryFollowArrivalPolicyControl");
            Control control = controlObject.AddComponent<Control>();
            FieldInfo boundaryFollowActive = typeof(Control).GetField("m_BoundaryFollowActive", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo waypointIsFinal = typeof(Control).GetField("m_NavigationWaypointIsFinal", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo shouldStop = typeof(Control).GetMethod("ShouldStopAtNavigationWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                boundaryFollowActive.SetValue(control, true);
                waypointIsFinal.SetValue(control, true);
                Assert.That((bool)shouldStop.Invoke(control, null), Is.False);

                boundaryFollowActive.SetValue(control, false);
                Assert.That((bool)shouldStop.Invoke(control, null), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void DogTargetAndBoundaryFallbackRejectCapsuleOnlyFenceIntersection()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(new[]
            {
                new Vector2(0f, 0f), new Vector2(30f, 0f),
                new Vector2(30f, 30f), new Vector2(0f, 30f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            typeof(Control).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);

            GameObject dogObject = new GameObject("TestDog");
            dogObject.AddComponent<CharacterController>();
            DogController dog = dogObject.AddComponent<DogController>();
            dogObject.transform.position = new Vector3(10f, 0f, 10f);
            typeof(Control).GetField("dogController", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, dog);
            typeof(DogController).GetField("m_NavigationGuard", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dog, control);
            typeof(DogController).GetField("m_Mover", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(dog, dogObject.GetComponent<CreatureMover>());

            GameObject fenceObject = new GameObject("CapsuleOnlyFence");
            fenceObject.tag = "Fence";
            BoxCollider fenceCollider = fenceObject.AddComponent<BoxCollider>();
            fenceObject.transform.position = new Vector3(11.55f, 0.6f, 10f);
            fenceCollider.size = new Vector3(0.1f, 2f, 2f);
            Physics.SyncTransforms();

            try
            {
                dog.SetTarget(new Vector3(11f, 0f, 10f));
                Assert.That(dog.HasTarget, Is.False);
                Assert.That(typeof(Control).GetField("m_LastMovementRejectReason", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(control).ToString(), Does.Contain("capsule"));

                MethodInfo findAlternative = typeof(Control).GetMethod("TryFindBoundaryAlternative", BindingFlags.Instance | BindingFlags.NonPublic);
                object[] arguments =
                {
                    dogObject.transform.position, new Vector3(11f, 0f, 10f), new Vector3(11f, 0f, 10f),
                    new Vector3(15f, 0f, 10f), null
                };
                Assert.That((bool)findAlternative.Invoke(control, arguments), Is.True);
                dog.SetTarget((Vector3)arguments[4]);
                Assert.That(dog.HasTarget, Is.True);
                Assert.That(control.TryValidateMovementStep(dogObject.transform.position,
                    ((Vector3)arguments[4] - dogObject.transform.position).normalized * 0.25f, out _), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(fenceObject);
                Object.DestroyImmediate(dogObject);
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void BoundaryFollowerTraversesInsetPolygonTowardTheTargetClusterOnEitherSide()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(new[]
            {
                new Vector2(10000f, 10000f), new Vector2(10020f, 10000f),
                new Vector2(10020f, 10020f), new Vector2(10000f, 10020f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            typeof(Control).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);

            GameObject fenceObject = new GameObject("BoundaryFollowerFence");
            fenceObject.tag = "Fence";
            BoxCollider fenceCollider = fenceObject.AddComponent<BoxCollider>();
            fenceObject.transform.position = new Vector3(10019.5f, 0.6f, 10010f);
            fenceCollider.size = new Vector3(0.5f, 2f, 2f);
            Physics.SyncTransforms();

            Vector3 dogPosition = new Vector3(10010f, 0f, 10010f);
            Vector3 validatedGoal = new Vector3(10022f, 0f, 10010f);
            MethodInfo findAlternative = typeof(Control).GetMethod("TryFindBoundaryAlternative", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(findAlternative, Is.Not.Null);

            try
            {
                object[] upperArguments = { dogPosition, validatedGoal, validatedGoal, new Vector3(10018f, 0f, 10018f), null };
                Assert.That((bool)findAlternative.Invoke(control, upperArguments), Is.True);
                Vector3 upperWaypoint = (Vector3)upperArguments[4];
                Assert.That(upperWaypoint.z, Is.GreaterThan(dogPosition.z));
                Assert.That(AutoShepherdPathPlanner.IsNavigable(upperWaypoint, ToWorldBoundary(polygon), 1.6f), Is.True);
                Assert.That(AutoShepherdPathPlanner.IsSegmentNavigable(dogPosition, upperWaypoint, ToWorldBoundary(polygon), 1.6f), Is.True);

                object[] lowerArguments = { dogPosition, validatedGoal, validatedGoal, new Vector3(10018f, 0f, 10002f), null };
                Assert.That((bool)findAlternative.Invoke(control, lowerArguments), Is.True);
                Vector3 lowerWaypoint = (Vector3)lowerArguments[4];
                Assert.That(lowerWaypoint.z, Is.LessThan(dogPosition.z));
                Assert.That(AutoShepherdPathPlanner.IsNavigable(lowerWaypoint, ToWorldBoundary(polygon), 1.6f), Is.True);
                Assert.That(AutoShepherdPathPlanner.IsSegmentNavigable(dogPosition, lowerWaypoint, ToWorldBoundary(polygon), 1.6f), Is.True);

                typeof(Control).GetField("m_BoundaryFollowDirection", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, 1);
                typeof(Control).GetField("m_BoundaryFollowGoal", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(control, new Vector3(10018f, 0f, 10010f));
                typeof(Control).GetField("m_HasBoundaryFollowGoal", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
                typeof(Control).GetField("m_BoundaryFollowActive", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
                typeof(Control).GetField("m_BoundaryFollowOnPhysicalObstacle", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);
                typeof(Control).GetField("m_BoundaryFollowEdgeIndex", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, 1);
                typeof(Control).GetField("m_BoundaryFollowEdgeT", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, 0.5f);
                typeof(Control).GetField("m_HasBoundaryFollowWaypoint", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);
                object[] repeatedTargetArguments = { dogPosition, validatedGoal, validatedGoal, new Vector3(10018f, 0f, 10010f), null };
                Assert.That((bool)findAlternative.Invoke(control, repeatedTargetArguments), Is.True);
                Vector3 repeatedWaypoint = (Vector3)repeatedTargetArguments[4];
                Assert.That(repeatedWaypoint.z, Is.GreaterThan(dogPosition.z));

                fenceObject.transform.position = new Vector3(10019.5f, 0.6f, 10019.25f);
                Physics.SyncTransforms();
                Vector3 cornerGoal = new Vector3(10022f, 0f, 10022f);
                object[] cornerArguments = { dogPosition, cornerGoal, cornerGoal, new Vector3(10002f, 0f, 10022f), null };
                Assert.That((bool)findAlternative.Invoke(control, cornerArguments), Is.True);
                Vector3 cornerWaypoint = (Vector3)cornerArguments[4];
                Assert.That(cornerWaypoint.x, Is.LessThan(10017f));
                Assert.That(AutoShepherdPathPlanner.IsNavigable(cornerWaypoint, ToWorldBoundary(polygon), 1.6f), Is.True);

                polygon.Clear();
                polygon.AddRange(new[]
                {
                    new Vector2(10000f, 10000f), new Vector2(10003f, 10000f),
                    new Vector2(10003f, 10020f), new Vector2(10000f, 10020f)
                });
                fenceObject.transform.position = new Vector3(10002.5f, 0.6f, 10010f);
                Physics.SyncTransforms();
                object[] inaccessibleArguments =
                {
                    new Vector3(10001.5f, 0f, 10010f), new Vector3(10005f, 0f, 10010f),
                    new Vector3(10005f, 0f, 10010f), new Vector3(10002f, 0f, 10018f), null
                };
                Assert.That((bool)findAlternative.Invoke(control, inaccessibleArguments), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(fenceObject);
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void NavigationFollowerRejectsOffPathShortcutAcrossConcaveBoundary()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(new[]
            {
                new Vector2(0f, 0f), new Vector2(12f, 0f), new Vector2(12f, 12f), new Vector2(8f, 12f),
                new Vector2(8f, 4f), new Vector2(4f, 4f), new Vector2(4f, 12f), new Vector2(0f, 12f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);

            List<Vector3> worldBoundary = new List<Vector3>();
            for (int i = 0; i < polygon.Count; i++) worldBoundary.Add(new Vector3(polygon[i].x, 0f, polygon[i].y));
            Vector3 routeStart = new Vector3(2f, 0f, 8f);
            Vector3 routeGoal = new Vector3(10f, 0f, 8f);
            Assert.That(AutoShepherdPathPlanner.TryPlan(
                worldBoundary, routeStart, routeGoal, null, 1.6f, 1f, 1f, 0f,
                Vector3.zero, false, 12000, out List<Vector3> plannedPath), Is.True);
            Assert.That(AutoShepherdPathPlanner.ValidatePath(plannedPath, worldBoundary, 1.6f), Is.True);

            List<Vector3> activePath = (List<Vector3>)typeof(Control)
                .GetField("m_NavigationPath", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            activePath.AddRange(plannedPath);
            typeof(Control).GetField("m_HasNavigationPath", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, true);
            typeof(Control).GetField("m_NavigationWaypointIndex", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, activePath.Count - 1);
            typeof(Control).GetField("m_LastPathGoal", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, routeGoal);
            typeof(Control).GetField("m_LastPathClusterCenter", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, Vector3.zero);
            typeof(Control).GetField("m_PathCreatedTime", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, Time.time);

            try
            {
                MethodInfo getWaypoint = typeof(Control).GetMethod("TryGetNavigationWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
                object[] arguments = { routeStart, routeGoal, null, Vector3.zero, null };
                bool accepted = (bool)getWaypoint.Invoke(control, arguments);
                Assert.That(accepted, Is.True);
                Assert.That(AutoShepherdPathPlanner.IsSegmentNavigable(routeStart, routeGoal, worldBoundary, 1.6f), Is.False);
                List<Vector3> replannedPath = (List<Vector3>)typeof(Control)
                    .GetField("m_NavigationPath", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
                Assert.That((bool)typeof(Control).GetField("m_HasNavigationPath", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control), Is.True);
                Assert.That(AutoShepherdPathPlanner.ValidatePath(replannedPath, worldBoundary, 1.6f), Is.True);
                Assert.That(replannedPath.Exists(point => point.z < 4f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void SmoothedNavigationPathIsDensifiedAndRemainsNavigable()
        {
            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f),
                new Vector3(20f, 0f, 20f), new Vector3(0f, 0f, 20f)
            };
            List<Vector3> route = new List<Vector3>
            {
                new Vector3(3f, 0f, 3f), new Vector3(10f, 0f, 10f), new Vector3(17f, 0f, 3f)
            };

            Assert.That(AutoShepherdPathPlanner.TrySmoothPath(
                route, boundary, 1f, null, 0f, 2f, 4, out List<Vector3> smoothedPath, out string rejectionReason), Is.True);
            Assert.That(rejectionReason, Is.Empty);
            Assert.That(smoothedPath.Count, Is.GreaterThan(route.Count));
            Assert.That(AutoShepherdPathPlanner.ValidatePath(smoothedPath, boundary, 1f), Is.True);

            Assert.That(AutoShepherdPathPlanner.TrySmoothPath(
                route, boundary, 1f, null, 0f, 0.001f, 4, out _, out rejectionReason), Is.False);
            Assert.That(rejectionReason, Does.StartWith("deviation_limit_exceeded"));
        }

        [Test]
        public void VegetationCandidatesAreDeterministicAndOutsideTheFieldClearance()
        {
            GameObject firstObject = new GameObject("FirstVegetationGenerator");
            GameObject secondObject = new GameObject("SecondVegetationGenerator");
            AutoShepherdProceduralVegetation firstGenerator = firstObject.AddComponent<AutoShepherdProceduralVegetation>();
            AutoShepherdProceduralVegetation secondGenerator = secondObject.AddComponent<AutoShepherdProceduralVegetation>();
            typeof(AutoShepherdProceduralVegetation).GetField("outerDistance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(firstGenerator, 15f);
            typeof(AutoShepherdProceduralVegetation).GetField("outerDistance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(secondGenerator, 15f);
            List<Vector3> boundary = Rectangle(0f, 0f, 10f, 10f);
            List<Vector3> firstCandidates = new List<Vector3>();
            List<Vector3> secondCandidates = new List<Vector3>();
            MethodInfo buildCandidates = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("BuildCandidates", BindingFlags.Instance | BindingFlags.NonPublic);
            object[] firstArguments = { boundary, firstCandidates, 100, 2f, 0.3f, 0.8f, 0.08f, 2f, 1f, null, 0f, 1234, float.PositiveInfinity, false, float.PositiveInfinity, true };
            object[] secondArguments = { boundary, secondCandidates, 100, 2f, 0.3f, 0.8f, 0.08f, 2f, 1f, null, 0f, 1234, float.PositiveInfinity, false, float.PositiveInfinity, true };

            try
            {
                buildCandidates.Invoke(firstGenerator, firstArguments);
                buildCandidates.Invoke(secondGenerator, secondArguments);

                Assert.That(firstCandidates.Count, Is.GreaterThan(0));
                Assert.That(secondCandidates, Is.EqualTo(firstCandidates));
                MethodInfo distanceToPolygon = typeof(AutoShepherdProceduralVegetation)
                    .GetMethod("DistanceToPolygon", BindingFlags.Static | BindingFlags.NonPublic);
                for (int i = 0; i < firstCandidates.Count; i++)
                {
                    Vector3 candidate = firstCandidates[i];
                    float distance = (float)distanceToPolygon.Invoke(null, new object[] { new Vector2(candidate.x, candidate.z), boundary });
                    Assert.That(distance, Is.GreaterThanOrEqualTo(2.99f));
                    Assert.That(distance, Is.LessThanOrEqualTo(15f));
                }
            }
            finally
            {
                Object.DestroyImmediate(firstObject);
                Object.DestroyImmediate(secondObject);
            }
        }

        [Test]
        public void VegetationCandidatesCoverTerrainBoundsWhenTreeLimitIsApplied()
        {
            GameObject generatorObject = new GameObject("TerrainVegetationGenerator");
            GameObject terrainObject = new GameObject("VegetationTerrainBounds");
            AutoShepherdProceduralVegetation generator = generatorObject.AddComponent<AutoShepherdProceduralVegetation>();
            BoxCollider terrainCollider = terrainObject.AddComponent<BoxCollider>();
            terrainCollider.size = new Vector3(100f, 1f, 100f);
            typeof(AutoShepherdProceduralVegetation).GetField("terrainColliderReference", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(generator, terrainCollider);
            typeof(AutoShepherdProceduralVegetation).GetField("outerDistance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(generator, 15f);

            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(-10f, 0f, -10f), new Vector3(10f, 0f, -10f),
                new Vector3(10f, 0f, 10f), new Vector3(-10f, 0f, 10f)
            };
            List<Vector3> candidates = new List<Vector3>();
            MethodInfo buildCandidates = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("BuildCandidates", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                buildCandidates.Invoke(generator, new object[]
                {
                    boundary, candidates, 5000, 2f, 1f, 1f, 0.08f, 2f, 1f, null, 0f, 1234,
                    float.PositiveInfinity, false, float.PositiveInfinity, true
                });

                Assert.That(candidates.Count, Is.GreaterThan(1000));
                Assert.That(candidates.Exists(point => point.x < -35f), Is.True);
                Assert.That(candidates.Exists(point => point.x > 35f), Is.True);
                Assert.That(candidates.Exists(point => point.z < -35f), Is.True);
                Assert.That(candidates.Exists(point => point.z > 35f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(generatorObject);
                Object.DestroyImmediate(terrainObject);
            }
        }

        [Test]
        public void VegetationCandidatesAreOrderedOutwardFromPolygonCentroid()
        {
            GameObject generatorObject = new GameObject("RadialVegetationGenerator");
            GameObject terrainObject = new GameObject("RadialVegetationTerrain");
            AutoShepherdProceduralVegetation generator = generatorObject.AddComponent<AutoShepherdProceduralVegetation>();
            BoxCollider terrainCollider = terrainObject.AddComponent<BoxCollider>();
            terrainCollider.size = new Vector3(100f, 1f, 100f);
            typeof(AutoShepherdProceduralVegetation).GetField("terrainColliderReference", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(generator, terrainCollider);

            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(-10f, 0f, -10f), new Vector3(10f, 0f, -10f),
                new Vector3(10f, 0f, 10f), new Vector3(-10f, 0f, 10f)
            };
            List<Vector3> candidates = new List<Vector3>();
            MethodInfo buildCandidates = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("BuildCandidates", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                buildCandidates.Invoke(generator, new object[]
                {
                    boundary, candidates, 100, 2f, 1f, 1f, 0.08f, 2f, 1f, null, 0f, 5678,
                    20f, false, float.PositiveInfinity, true
                });

                Assert.That(candidates.Count, Is.GreaterThan(50));
                float previousDistanceSquared = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Vector3 candidate = candidates[i];
                    float distanceSquared = candidate.x * candidate.x + candidate.z * candidate.z;
                    Assert.That(distanceSquared, Is.GreaterThanOrEqualTo(previousDistanceSquared));
                    Assert.That(distanceSquared, Is.LessThanOrEqualTo(400f));
                    float outsideX = Mathf.Max(0f, Mathf.Abs(candidate.x) - 10f);
                    float outsideZ = Mathf.Max(0f, Mathf.Abs(candidate.z) - 10f);
                    float fieldClearance = Mathf.Sqrt(outsideX * outsideX + outsideZ * outsideZ);
                    Assert.That(fieldClearance, Is.GreaterThanOrEqualTo(2.99f));
                    previousDistanceSquared = distanceSquared;
                }
            }
            finally
            {
                Object.DestroyImmediate(generatorObject);
                Object.DestroyImmediate(terrainObject);
            }
        }

        [Test]
        public void VegetationGroundDetailsCoverFieldAndImmediateSurroundings()
        {
            GameObject generatorObject = new GameObject("GroundDetailGenerator");
            GameObject terrainObject = new GameObject("GroundDetailTerrain");
            AutoShepherdProceduralVegetation generator = generatorObject.AddComponent<AutoShepherdProceduralVegetation>();
            BoxCollider terrainCollider = terrainObject.AddComponent<BoxCollider>();
            terrainCollider.size = new Vector3(100f, 1f, 100f);
            typeof(AutoShepherdProceduralVegetation).GetField("terrainColliderReference", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(generator, terrainCollider);

            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(-10f, 0f, -10f), new Vector3(10f, 0f, -10f),
                new Vector3(10f, 0f, 10f), new Vector3(-10f, 0f, 10f)
            };
            List<Vector3> candidates = new List<Vector3>();
            MethodInfo buildCandidates = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("BuildCandidates", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo pointInPolygon = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("PointInPolygon", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo distanceToPolygon = typeof(AutoShepherdProceduralVegetation)
                .GetMethod("DistanceToPolygon", BindingFlags.Static | BindingFlags.NonPublic);

            try
            {
                buildCandidates.Invoke(generator, new object[]
                {
                    boundary, candidates, 5000, 2f, 1f, 1f, 0.08f, 0f, 0f, null, 0f, 5678,
                    float.PositiveInfinity, true, 12f, false
                });

                bool foundInside = false;
                bool foundOutside = false;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Vector3 candidate = candidates[i];
                    Vector2 planar = new Vector2(candidate.x, candidate.z);
                    bool inside = (bool)pointInPolygon.Invoke(null, new object[] { planar, boundary });
                    float distance = (float)distanceToPolygon.Invoke(null, new object[] { planar, boundary });
                    foundInside |= inside;
                    foundOutside |= !inside;
                    if (!inside)
                    {
                        Assert.That(distance, Is.LessThanOrEqualTo(12.001f));
                    }
                }

                Assert.That(foundInside, Is.True);
                Assert.That(foundOutside, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(generatorObject);
                Object.DestroyImmediate(terrainObject);
            }
        }

        [Test]
        public void VegetationCatalogueContainsRequestedPrefabCategories()
        {
            AutoShepherdVegetationCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AutoShepherdVegetationCatalogue>(
                "Assets/Settings/AutoShepherdVegetationCatalogue.asset");

            Assert.That(catalogue, Is.Not.Null);
            Assert.That(catalogue.TreePrefabs.Length, Is.EqualTo(32));
            Assert.That(catalogue.BushPrefabs.Length, Is.EqualTo(2));
            Assert.That(catalogue.GrassPrefabs.Length, Is.EqualTo(3));
            Assert.That(catalogue.RockPrefabs.Length, Is.EqualTo(4));
            Assert.That(catalogue.LitterPrefabs.Length, Is.EqualTo(7));
            Assert.That(System.Array.Exists(catalogue.RockPrefabs, prefab => prefab.name == "Rock_013"), Is.True);
            Assert.That(System.Array.Exists(catalogue.LitterPrefabs, prefab => prefab.name == "SpruceClutter_009"), Is.True);
        }

        [Test]
        public void NavigationDiagnosticContextIncludesRequestedRouteAndRecoveryState()
        {
            GameObject controlObject = new GameObject("NavigationDiagnosticControl");
            Control control = controlObject.AddComponent<Control>();
            MethodInfo buildContext = typeof(Control)
                .GetMethod("BuildNavigationDiagnosticContext", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                string context = (string)buildContext.Invoke(control, new object[]
                {
                    new Vector3(1f, 0f, 2f),
                    new Vector3(4f, 0f, 6f)
                });

                Assert.That(context, Does.Contain("requestedFrom="));
                Assert.That(context, Does.Contain("requestedTarget="));
                Assert.That(context, Does.Contain("waypointIndex="));
                Assert.That(context, Does.Contain("fenceCollider="));
                Assert.That(context, Does.Contain("recoveryActive=False"));
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void FailedNavigationPlansRespectTheConfiguredRetryInterval()
        {
            GameObject controlObject = new GameObject("NavigationPlanRetryControl");
            Control control = controlObject.AddComponent<Control>();
            FieldInfo lastPlanTime = typeof(Control).GetField("m_LastPathPlanTime", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo canAttemptPlan = typeof(Control).GetMethod("CanAttemptNavigationPlan", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                lastPlanTime.SetValue(control, Time.time);
                Assert.That((bool)canAttemptPlan.Invoke(control, null), Is.False);

                lastPlanTime.SetValue(control, float.NegativeInfinity);
                Assert.That((bool)canAttemptPlan.Invoke(control, null), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void FinalRecoveryWatchdogIgnoresIdleDogButTracksDistantTarget()
        {
            GameObject controlObject = new GameObject("FinalRecoveryWatchdogControl");
            Control control = controlObject.AddComponent<Control>();
            GameObject dogObject = new GameObject("FinalRecoveryWatchdogDog");
            DogController dog = dogObject.AddComponent<DogController>();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Control).GetField("dogController", flags).SetValue(control, dog);
            typeof(Control).GetField("m_HasFieldBounds", flags).SetValue(control, true);
            typeof(Control).GetField("m_HasFieldPolygon", flags).SetValue(control, true);
            typeof(Control).GetField("m_FieldBounds", flags).SetValue(control, new Bounds(Vector3.zero, new Vector3(100f, 10f, 100f)));
            typeof(Control).GetField("m_HasFinalRecoveryPositionSample", flags).SetValue(control, true);
            typeof(Control).GetField("m_FinalRecoveryLastDogPosition", flags).SetValue(control, dog.transform.position);
            typeof(Control).GetField("m_FinalRecoverySampleTimer", flags).SetValue(control, 0.5f);
            typeof(Control).GetField("m_FinalRecoveryNoProgressTimer", flags).SetValue(control, 44f);
            MethodInfo updateWatchdog = typeof(Control).GetMethod("UpdateFinalRecoveryWatchdog", flags);

            try
            {
                updateWatchdog.Invoke(control, null);
                Assert.That((float)typeof(Control).GetField("m_FinalRecoveryNoProgressTimer", flags).GetValue(control), Is.EqualTo(0f));

                typeof(DogController).GetField("m_HasTarget", flags).SetValue(dog, true);
                typeof(DogController).GetField("m_Target", flags).SetValue(dog, dog.transform.position + Vector3.forward * 5f);
                typeof(Control).GetField("m_FinalRecoverySampleTimer", flags).SetValue(control, 0.5f);
                typeof(Control).GetField("m_FinalRecoveryNoProgressTimer", flags).SetValue(control, 44f);

                updateWatchdog.Invoke(control, null);
                float noProgressDuration = (float)typeof(Control).GetField("m_FinalRecoveryNoProgressTimer", flags).GetValue(control);
                Assert.That(noProgressDuration, Is.GreaterThanOrEqualTo(44.5f).And.LessThan(45f));
            }
            finally
            {
                Object.DestroyImmediate(dogObject);
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void DeferredReplanContinuesOnClearValidatedDirectSegment()
        {
            GameObject controlObject = new GameObject("DeferredReplanControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(Rectangle(0f, 0f, 20f, 20f).ConvertAll(point => new Vector2(point.x, point.z)));
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, true);
            typeof(Control).GetField("m_LastPathPlanTime", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, Time.time);

            try
            {
                MethodInfo getWaypoint = typeof(Control).GetMethod("TryGetNavigationWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
                object[] arguments =
                {
                    new Vector3(5f, 0f, 5f), new Vector3(6f, 0f, 5f), null,
                    Vector3.zero, Vector3.zero
                };

                Assert.That((bool)getWaypoint.Invoke(control, arguments), Is.True);
                Assert.That((Vector3)arguments[4], Is.EqualTo(new Vector3(6f, 0f, 5f)));
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void DeferredReplanDoesNotContinueAcrossBlockedFenceSegment()
        {
            GameObject controlObject = new GameObject("BlockedDeferredReplanControl");
            Control control = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            polygon.AddRange(Rectangle(0f, 0f, 20f, 20f).ConvertAll(point => new Vector2(point.x, point.z)));
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, true);
            typeof(Control).GetField("m_LastPathPlanTime", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(control, Time.time);
            List<List<Vector2>> obstacles = (List<List<Vector2>>)typeof(Control)
                .GetField("m_FenceObstacleFootprints", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(control);
            obstacles.Add(new List<Vector2>
            {
                new Vector2(6f, 4f), new Vector2(7f, 4f),
                new Vector2(7f, 6f), new Vector2(6f, 6f)
            });

            try
            {
                MethodInfo getWaypoint = typeof(Control).GetMethod("TryGetNavigationWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
                object[] arguments =
                {
                    new Vector3(5f, 0f, 5f), new Vector3(8f, 0f, 5f), null,
                    Vector3.zero, Vector3.zero
                };

                Assert.That((bool)getWaypoint.Invoke(control, arguments), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(controlObject);
            }
        }

        [Test]
        public void SmoothedNavigationPathRejectsCurvesOutsideFieldBoundary()
        {
            List<Vector3> boundary = new List<Vector3>
            {
                new Vector3(0f, 0f, -1f), new Vector3(11f, 0f, -1f),
                new Vector3(11f, 0f, 1.05f), new Vector3(0f, 0f, 1.05f)
            };
            List<Vector3> route = new List<Vector3>
            {
                new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 1f),
                new Vector3(3f, 0f, 1f), new Vector3(4f, 0f, 0f)
            };

            Assert.That(AutoShepherdPathPlanner.ValidatePath(route, boundary, 0f), Is.True);
            Assert.That(AutoShepherdPathPlanner.TrySmoothPath(
                route, boundary, 0f, null, 0f, 2f, 8, out List<Vector3> smoothedPath), Is.False);
            Assert.That(smoothedPath, Is.Null);
        }

        [Test]
        public void PlannerAllowsControlledApproachAndRejectsUnreachableObjective()
        {
            List<Vector3> boundary = Rectangle(0f, 0f, 20f, 20f);
            List<List<Vector3>> clusters = new List<List<Vector3>>
            {
                new List<Vector3>
                {
                    new Vector3(11f, 0f, 9f), new Vector3(13f, 0f, 9f),
                    new Vector3(11f, 0f, 11f), new Vector3(13f, 0f, 11f)
                }
            };

            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, new Vector3(2f, 0f, 10f), new Vector3(8f, 0f, 10f), clusters,
                1f, 1f, 2f, 3f, new Vector3(12f, 0f, 10f), true, 12000, out List<Vector3> approachPath), Is.True);
            Assert.That(approachPath[approachPath.Count - 1], Is.EqualTo(new Vector3(8f, 0f, 10f)));
            Assert.That(AutoShepherdPathPlanner.TryPlan(
                boundary, new Vector3(2f, 0f, 10f), new Vector3(22f, 0f, 10f), null,
                1f, 1f, 2f, 3f, Vector3.zero, true, 12000, out _), Is.False);
        }

        [Test]
        public void GoalMeshConformsToUnevenGroundAndRebuildsOnRelocation()
        {
            GameObject ground = CreateSlopedGround();
            GameObject goalObject = new GameObject("TestTerrainGoal");
            goalObject.SetActive(false);
            goalObject.AddComponent<MeshFilter>();
            goalObject.AddComponent<MeshRenderer>();
            AutoShepherdGoalVisual goal = goalObject.AddComponent<AutoShepherdGoalVisual>();
            typeof(AutoShepherdGoalVisual).GetField("groundCollider", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(goal, ground.GetComponent<MeshCollider>());
            goalObject.SetActive(true);
            goal.SetRadius(5f);

            Mesh generated = goal.GeneratedMesh;
            Assert.That(generated, Is.Not.Null);
            Assert.That(generated.vertexCount, Is.GreaterThan(1000));
            Assert.That(goalObject.GetComponent<Collider>(), Is.Null);
            Vector3[] vertices = generated.vertices;
            Vector3[] normals = generated.normals;
            float maximumRadius = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 worldVertex = goal.transform.TransformPoint(vertices[i]);
                float radius = new Vector2(vertices[i].x, vertices[i].z).magnitude;
                maximumRadius = Mathf.Max(maximumRadius, radius);
                Assert.That(worldVertex.y, Is.EqualTo(0.2f * worldVertex.x + 0.1f * worldVertex.z + 0.03f).Within(0.03f));
                Assert.That(normals[i].y, Is.GreaterThan(0.9f));
            }
            Assert.That(maximumRadius, Is.EqualTo(5f).Within(0.001f));

            goalObject.transform.position = new Vector3(2f, 0f, 2f);
            typeof(AutoShepherdGoalVisual).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(goal, null);
            Assert.That(goal.GeneratedMesh, Is.Not.SameAs(generated));
            Assert.That(generated == null, Is.True);

            Object.DestroyImmediate(goalObject);
            Object.DestroyImmediate(ground);
        }

        [Test]
        public void ActiveSceneProgressBarTracksPresentationTimeAndRendersGeometry()
        {
            const string scenePath = "Assets/Scenes/Field Simulation.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedForTest = !scene.IsValid() || !scene.isLoaded;
            if (openedForTest)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }

            AutoShepherdPresentationProgress progress = null;
            AutoShepherdPresentationController controller = null;
            RectTransform trackRect = null;
            RectTransform fillRect = null;
            Image trackImage = null;
            Image fillImage = null;
            bool trackImageEnabled = false;
            bool fillImageEnabled = false;
            Vector2 originalTrackSize = Vector2.zero;
            Vector2 originalFillAnchorMin = Vector2.zero;
            Vector2 originalFillAnchorMax = Vector2.zero;
            Vector2 originalFillPivot = Vector2.zero;
            Vector2 originalFillSize = Vector2.zero;
            Vector2 originalFillPosition = Vector2.zero;
            int originalTrackSiblingIndex = 0;

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    progress ??= roots[i].GetComponentInChildren<AutoShepherdPresentationProgress>(true);
                    controller ??= roots[i].GetComponentInChildren<AutoShepherdPresentationController>(true);
                }

                Assert.That(progress, Is.Not.Null);
                Assert.That(controller, Is.Not.Null);
                Assert.That(progress.transform.parent.name, Is.EqualTo("SharedFooter"));
                TMP_Text gatheringCounter = progress.transform.parent
                    .Find("SuccessfulGatheringsCounter")
                    .GetComponent<TMP_Text>();
                Assert.That(gatheringCounter, Is.Not.Null);
                Assert.That(gatheringCounter.gameObject.activeInHierarchy, Is.True);
                Assert.That(gatheringCounter.text, Is.EqualTo("Successful gatherings: 0"));
                FieldInfo modesField = typeof(AutoShepherdPresentationController)
                    .GetField("modes", BindingFlags.Instance | BindingFlags.NonPublic);
                AutoShepherdPresentationModeDefinition[] modes = (AutoShepherdPresentationModeDefinition[])modesField.GetValue(controller);
                AutoShepherdPresentationMode[] expectedModes =
                {
                    AutoShepherdPresentationMode.DualPerspective,
                    AutoShepherdPresentationMode.AerialImmersive,
                    AutoShepherdPresentationMode.GroundImmersive,
                    AutoShepherdPresentationMode.AerialAnalysis,
                    AutoShepherdPresentationMode.GroundAnalysis
                };
                Assert.That(modes.Length, Is.EqualTo(expectedModes.Length));
                for (int i = 0; i < modes.Length; i++)
                {
                    Assert.That(modes[i].Mode, Is.EqualTo(expectedModes[i]));
                    Assert.That(modes[i].DurationSeconds, Is.EqualTo(20f));
                }
                trackRect = progress.GetComponent<RectTransform>();
                fillImage = typeof(AutoShepherdPresentationProgress)
                    .GetField("fillImage", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(progress) as Image;
                Assert.That(fillImage, Is.Not.Null);
                fillRect = fillImage.rectTransform;
                trackImage = progress.GetComponent<Image>();
                trackImageEnabled = trackImage.enabled;
                fillImageEnabled = fillImage.enabled;
                originalTrackSize = trackRect.sizeDelta;
                originalFillAnchorMin = fillRect.anchorMin;
                originalFillAnchorMax = fillRect.anchorMax;
                originalFillPivot = fillRect.pivot;
                originalFillSize = fillRect.sizeDelta;
                originalFillPosition = fillRect.anchoredPosition;
                originalTrackSiblingIndex = trackRect.GetSiblingIndex();

                typeof(AutoShepherdPresentationController)
                    .GetMethod("StartSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(controller, null);
                typeof(AutoShepherdPresentationController)
                    .GetField("_modeElapsed", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(controller, 0f);

                trackRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1920f);
                Canvas.ForceUpdateCanvases();
                float actualTrackWidth = trackRect.rect.width;
                Assert.That(actualTrackWidth, Is.EqualTo(1920f).Within(0.1f));

                float[] times = { 0f, 5f, 10f, 15f, 20f };
                float[] expectedWidths = { 0f, 480f, 960f, 1440f, 1920f };
                MethodInfo updateProgress = typeof(AutoShepherdPresentationController)
                    .GetMethod("UpdatePresentationProgress", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateProgress, Is.Not.Null);

                for (int i = 0; i < times.Length; i++)
                {
                    typeof(AutoShepherdPresentationController)
                        .GetField("_modeElapsed", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(controller, times[i]);
                    updateProgress.Invoke(controller, null);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(controller.CurrentModeProgress, Is.EqualTo(times[i] / 20f).Within(0.0001f));
                    Assert.That(progress.TrackWidth, Is.EqualTo(actualTrackWidth).Within(0.1f));
                    Assert.That(progress.FillWidth, Is.EqualTo(expectedWidths[i]).Within(0.1f));
                    Assert.That(progress.FillActive, Is.True);
                }

                VertexHelper vertexHelper = new VertexHelper();
                try
                {
                    typeof(AutoShepherdPresentationProgress)
                        .GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null)
                        .Invoke(progress, new object[] { vertexHelper });
                    Assert.That(vertexHelper.currentVertCount, Is.EqualTo(8));
                }
                finally
                {
                    vertexHelper.Dispose();
                }

                typeof(AutoShepherdPresentationController)
                    .GetMethod("StartSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(controller, null);
                Assert.That(controller.CurrentModeProgress, Is.EqualTo(0f));
                Assert.That(progress.FillWidth, Is.EqualTo(0f).Within(0.1f));
            }
            finally
            {
                if (trackRect != null)
                {
                    trackRect.sizeDelta = originalTrackSize;
                    trackRect.SetSiblingIndex(originalTrackSiblingIndex);
                }
                if (fillRect != null)
                {
                    fillRect.anchorMin = originalFillAnchorMin;
                    fillRect.anchorMax = originalFillAnchorMax;
                    fillRect.pivot = originalFillPivot;
                    fillRect.sizeDelta = originalFillSize;
                    fillRect.anchoredPosition = originalFillPosition;
                }
                if (trackImage != null) trackImage.enabled = trackImageEnabled;
                if (fillImage != null) fillImage.enabled = fillImageEnabled;
                if (openedForTest && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void ObjectiveCompletionLatchPublishesExactlyOneGathering()
        {
            GameObject objectiveObject = new GameObject("TestObjective");
            AutoShepherdTargetObjectiveController objective = objectiveObject.AddComponent<AutoShepherdTargetObjectiveController>();
            int eventCount = 0;
            int reportedTotal = 0;
            objective.ObjectiveCompleted += total =>
            {
                eventCount++;
                reportedTotal = total;
            };

            MethodInfo latchCompletion = typeof(AutoShepherdTargetObjectiveController)
                .GetMethod("LatchObjectiveCompletion", BindingFlags.Instance | BindingFlags.NonPublic);
            latchCompletion.Invoke(objective, null);
            latchCompletion.Invoke(objective, null);

            Assert.That(objective.CompletedObjectives, Is.EqualTo(1));
            Assert.That(eventCount, Is.EqualTo(1));
            Assert.That(reportedTotal, Is.EqualTo(1));
            Object.DestroyImmediate(objectiveObject);
        }

        [Test]
        public void DogLocomotionKeepsRunningThroughBriefWaypointGaps()
        {
            GameObject dogObject = new GameObject("TestDog");
            DogController dog = dogObject.AddComponent<DogController>();
            CreatureMover mover = dogObject.GetComponent<CreatureMover>();
            typeof(DogController).GetField("m_Mover", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dog, mover);
            typeof(DogController).GetMethod("DriveTowardsTarget", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(dog, new object[] { Vector3.forward });
            Assert.That(mover.Axis.y, Is.EqualTo(1f));

            dog.SetTarget(Vector3.forward);
            dog.ClearTarget();
            Assert.That(mover.Axis, Is.EqualTo(Vector2.zero));

            Type animationHandlerType = typeof(CreatureMover).GetNestedType("AnimationHandler", BindingFlags.NonPublic);
            object animationHandler = animationHandlerType.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(Animator), typeof(string), typeof(string), typeof(float) }, null)
                .Invoke(new object[] { dogObject.GetComponent<Animator>(), "Vert", "State", 0.35f });
            MethodInfo animate = animationHandlerType.GetMethod("Animate", BindingFlags.Instance | BindingFlags.Public);
            animate.Invoke(animationHandler, new object[] { Vector2.up, 1f, 0.1f });
            animate.Invoke(animationHandler, new object[] { Vector2.zero, 0f, 0.2f });
            Vector2 heldAnimationAxis = (Vector2)animationHandlerType.GetField("m_FlowAxis", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(animationHandler);
            Assert.That(heldAnimationAxis.y, Is.GreaterThan(0f));

            animate.Invoke(animationHandler, new object[] { Vector2.zero, 0f, 0.4f });
            Vector2 idleAnimationAxis = (Vector2)animationHandlerType.GetField("m_FlowAxis", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(animationHandler);
            Assert.That(idleAnimationAxis, Is.EqualTo(Vector2.zero));

            Object.DestroyImmediate(dogObject);
        }

        [Test]
        public void DogMovesAndFacesTowardCardinalTargetsFromMultipleSpawnRotations()
        {
            Vector3 previousGravity = Physics.gravity;
            Physics.gravity = Vector3.zero;
            float[] spawnYawAngles = { 0f, 90f, 180f, 270f };
            Vector3[] localDirections = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

            try
            {
                for (int yawIndex = 0; yawIndex < spawnYawAngles.Length; yawIndex++)
                {
                    Quaternion spawnRotation = Quaternion.Euler(0f, spawnYawAngles[yawIndex], 0f);
                    for (int directionIndex = 0; directionIndex < localDirections.Length; directionIndex++)
                    {
                        using (DogMovementHarness harness = CreateDogMovementHarness(new Vector3(10000f, 0f, 10000f), spawnRotation))
                        {
                            Vector3 direction = spawnRotation * localDirections[directionIndex];
                            Vector3 target = harness.Dog.transform.position + direction * 4f;
                            harness.Dog.SetTarget(target);
                            Assert.That(harness.Dog.HasTarget, Is.True, $"Target rejected at yaw {spawnYawAngles[yawIndex]} for direction {localDirections[directionIndex]}.");
                            harness.DriveTowardsTarget(target);

                            float startingDistance = Vector3.Distance(harness.Dog.transform.position, target);
                            int movingSteps = 0;
                            for (int frame = 0; frame < 140 && Vector3.Distance(harness.Dog.transform.position, target) > 0.12f; frame++)
                            {
                                Vector3 before = harness.Dog.transform.position;
                                harness.Advance(0.01f);
                                Vector3 displacement = harness.Dog.transform.position - before;
                                displacement.y = 0f;
                                if (displacement.sqrMagnitude > 0.000001f)
                                {
                                    movingSteps++;
                                    Assert.That(Vector3.Dot(direction, displacement.normalized), Is.GreaterThan(0.99f),
                                        $"Physical displacement opposed target at yaw {spawnYawAngles[yawIndex]} for direction {localDirections[directionIndex]}.");
                                }
                            }

                            float endingDistance = Vector3.Distance(harness.Dog.transform.position, target);
                            Assert.That(movingSteps, Is.GreaterThan(0));
                            Assert.That(endingDistance, Is.LessThan(startingDistance - 3.5f));

                            harness.Dog.ClearTarget();
                            for (int frame = 0; frame < 100; frame++)
                            {
                                harness.Advance(0.01f);
                            }
                            Assert.That(Vector3.Dot(harness.Dog.transform.forward, direction), Is.GreaterThan(0.98f),
                                $"Dog failed to face the target after turning at yaw {spawnYawAngles[yawIndex]}.");
                        }
                    }
                }
            }
            finally
            {
                Physics.gravity = previousGravity;
            }
        }

        [Test]
        public void DogBeginsMovingTowardTargetWhileStillTurning()
        {
            Vector3 previousGravity = Physics.gravity;
            Physics.gravity = Vector3.zero;
            Vector3 origin = new Vector3(10000f, 0f, 10000f);

            try
            {
                using (DogMovementHarness harness = CreateDogMovementHarness(origin, Quaternion.identity))
                {
                    typeof(CreatureMover).GetField("m_RotateSpeed", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(harness.Dog.GetComponent<CreatureMover>(), 90f);
                    Vector3 target = origin + Vector3.right * 4f;
                    harness.Dog.SetTarget(target);
                    harness.DriveTowardsTarget(target);

                    harness.Advance(0.01f);
                    Vector3 displacement = harness.Dog.transform.position - origin;
                    displacement.y = 0f;
                    Assert.That(displacement.x, Is.GreaterThan(0.01f));
                    Assert.That(Mathf.Abs(displacement.z), Is.LessThan(0.001f));
                }
            }
            finally
            {
                Physics.gravity = previousGravity;
            }
        }

        [Test]
        public void DogHandsOverTargetsWithoutStoppingOrDroppingValidMovement()
        {
            Vector3 previousGravity = Physics.gravity;
            Physics.gravity = Vector3.zero;
            Vector3 origin = new Vector3(10000f, 0f, 10000f);

            try
            {
                using (DogMovementHarness harness = CreateDogMovementHarness(origin, Quaternion.identity))
                {
                    Vector3 firstTarget = origin + Vector3.forward * 4f;
                    harness.Dog.SetNavigationTarget(firstTarget, false);
                    harness.DriveTowardsTarget(firstTarget);
                    harness.Advance(0.01f);

                    Vector3 replacement = firstTarget + Vector3.right * 3f;
                    harness.Dog.SetNavigationTarget(replacement, false);
                    Assert.That(harness.Dog.CurrentTarget, Is.EqualTo(replacement));

                    harness.Dog.SetNavigationTarget(new Vector3(10050f, 0f, 10050f), false);
                    Assert.That(harness.Dog.HasTarget, Is.True);
                    Assert.That(harness.Dog.CurrentTarget, Is.EqualTo(replacement));

                    Vector3 intermediate = harness.Dog.transform.position + Vector3.forward * 0.5f;
                    harness.Dog.SetNavigationTarget(intermediate, false);
                    typeof(DogController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(harness.Dog, null);
                    Assert.That(harness.Dog.HasTarget, Is.True);
                }
            }
            finally
            {
                Physics.gravity = previousGravity;
            }
        }

        [Test]
        public void DogTraversesSequentialValidatedWaypointsAcrossTurns()
        {
            Vector3 previousGravity = Physics.gravity;
            Physics.gravity = Vector3.zero;
            Vector3 origin = new Vector3(10000f, 0f, 10000f);
            Vector3[] waypoints =
            {
                origin + Vector3.forward * 4f,
                origin + Vector3.forward * 4f + Vector3.right * 4f,
                origin + Vector3.right * 4f,
                origin
            };

            try
            {
                using (DogMovementHarness harness = CreateDogMovementHarness(origin, Quaternion.Euler(0f, 180f, 0f)))
                {
                    for (int waypointIndex = 0; waypointIndex < waypoints.Length; waypointIndex++)
                    {
                        Vector3 target = waypoints[waypointIndex];
                        harness.Dog.SetTarget(target);
                        Assert.That(harness.Dog.HasTarget, Is.True, $"Waypoint {waypointIndex} was rejected.");
                        harness.DriveTowardsTarget(target);

                        int movingSteps = 0;
                        for (int frame = 0; frame < 140 && Vector3.Distance(harness.Dog.transform.position, target) > 0.2f; frame++)
                        {
                            Vector3 before = harness.Dog.transform.position;
                            harness.Advance(0.01f);
                            Vector3 displacement = harness.Dog.transform.position - before;
                            displacement.y = 0f;
                            if (displacement.sqrMagnitude > 0.000001f)
                            {
                                movingSteps++;
                                Vector3 desired = target - before;
                                desired.y = 0f;
                                Assert.That(Vector3.Dot(desired.normalized, displacement.normalized), Is.GreaterThan(0.99f),
                                    $"Movement did not follow waypoint {waypointIndex}.");
                            }
                        }

                        Assert.That(movingSteps, Is.GreaterThan(0), $"Dog did not advance to waypoint {waypointIndex}.");
                        Assert.That(Vector3.Distance(harness.Dog.transform.position, target), Is.LessThanOrEqualTo(0.2f),
                            $"Dog did not reach waypoint {waypointIndex}.");
                    }
                }
            }
            finally
            {
                Physics.gravity = previousGravity;
            }
        }

        [Test]
        public void DogWorldSpaceConfigurationStillMovesTowardValidatedWaypoint()
        {
            Vector3 previousGravity = Physics.gravity;
            Physics.gravity = Vector3.zero;
            Vector3 start = new Vector3(10000f, 0f, 10000f);
            Vector3 target = start + Vector3.back * 4f;

            try
            {
                using (DogMovementHarness harness = CreateDogMovementHarness(start, Quaternion.identity, Space.World))
                {
                    harness.Dog.SetTarget(target);
                    Assert.That(harness.Dog.HasTarget, Is.True);
                    harness.DriveTowardsTarget(target);

                    for (int frame = 0; frame < 140 && Vector3.Distance(harness.Dog.transform.position, target) > 0.12f; frame++)
                    {
                        Vector3 before = harness.Dog.transform.position;
                        harness.Advance(0.01f);
                        Vector3 displacement = harness.Dog.transform.position - before;
                        displacement.y = 0f;
                        if (displacement.sqrMagnitude > 0.000001f)
                        {
                            Assert.That(Vector3.Dot(Vector3.back, displacement.normalized), Is.GreaterThan(0.99f));
                        }
                    }

                    Assert.That(Vector3.Distance(harness.Dog.transform.position, target), Is.LessThan(0.12f));
                    Assert.That(Vector3.Dot(harness.Dog.transform.forward, Vector3.back), Is.GreaterThan(0.98f));
                }
            }
            finally
            {
                Physics.gravity = previousGravity;
            }
        }

        private sealed class DogMovementHarness : System.IDisposable
        {
            private readonly GameObject _controlObject;
            private readonly GameObject _dogObject;
            private readonly Control _navigation;
            private readonly CreatureMover _mover;
            private readonly object _movementHandler;
            private readonly MethodInfo _movementStep;
            private readonly FieldInfo _isMovingField;

            public DogController Dog { get; }

            public DogMovementHarness(GameObject controlObject, GameObject dogObject, Control navigation, DogController dog, CreatureMover mover)
            {
                _controlObject = controlObject;
                _dogObject = dogObject;
                _navigation = navigation;
                Dog = dog;
                _mover = mover;
                _movementHandler = typeof(CreatureMover).GetField("m_Movement", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(mover);
                Type movementType = typeof(CreatureMover).GetNestedType("MovementHandler", BindingFlags.NonPublic);
                _movementStep = movementType.GetMethod("Move", BindingFlags.Instance | BindingFlags.Public);
                _isMovingField = typeof(CreatureMover).GetField("m_IsMoving", BindingFlags.Instance | BindingFlags.NonPublic);
            }

            public void DriveTowardsTarget(Vector3 target)
            {
                typeof(DogController).GetMethod("DriveTowardsTarget", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(Dog, new object[] { target });
            }

            public void Advance(float deltaTime)
            {
                object[] arguments =
                {
                    deltaTime,
                    _mover.Axis,
                    _mover.Target,
                    _mover.IsRun,
                    (bool)_isMovingField.GetValue(_mover),
                    Dog.HasTarget,
                    _navigation,
                    Vector2.zero,
                    false
                };
                _movementStep.Invoke(_movementHandler, arguments);
            }

            public void Dispose()
            {
                Object.DestroyImmediate(_dogObject);
                Object.DestroyImmediate(_controlObject);
            }
        }

        private static DogMovementHarness CreateDogMovementHarness(Vector3 position, Quaternion rotation, Space movementSpace = Space.Self)
        {
            GameObject controlObject = new GameObject("TestMovementControl");
            Control navigation = controlObject.AddComponent<Control>();
            List<Vector2> polygon = (List<Vector2>)typeof(Control)
                .GetField("m_FieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(navigation);
            polygon.AddRange(new[]
            {
                new Vector2(9990f, 9990f), new Vector2(10020f, 9990f),
                new Vector2(10020f, 10020f), new Vector2(9990f, 10020f)
            });
            typeof(Control).GetField("m_HasFieldPolygon", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(navigation, true);
            typeof(Control).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(navigation, false);

            GameObject dogObject = new GameObject("TestMovementDog");
            dogObject.transform.SetPositionAndRotation(position, rotation);
            CreatureMover mover = dogObject.AddComponent<CreatureMover>();
            typeof(CreatureMover).GetField("m_RotateSpeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mover, 245f);
            typeof(CreatureMover).GetField("m_Space", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mover, movementSpace);
            DogController dog = dogObject.AddComponent<DogController>();
            typeof(Control).GetField("dogController", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(navigation, dog);
            typeof(DogController).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dog, false);
            typeof(CreatureMover).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mover, null);
            typeof(DogController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dog, null);
            typeof(CreatureMover).GetField("m_NavigationGuard", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mover, navigation);
            typeof(DogController).GetField("m_NavigationGuard", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dog, navigation);
            Physics.SyncTransforms();
            return new DogMovementHarness(controlObject, dogObject, navigation, dog, mover);
        }

        [Test]
        public void DogPrefabUsesTargetRelativeMovementSpace()
        {
            GameObject dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Sheepdog yellow.prefab");
            Assert.That(dogPrefab, Is.Not.Null);
            CreatureMover mover = dogPrefab.GetComponent<CreatureMover>();
            Assert.That(mover, Is.Not.Null);

            SerializedObject serializedMover = new SerializedObject(mover);
            SerializedProperty movementSpace = serializedMover.FindProperty("m_Space");
            Assert.That(movementSpace, Is.Not.Null);
            Assert.That(movementSpace.enumValueIndex, Is.EqualTo((int)Space.Self));

            Transform dogModel = dogPrefab.transform.Find("Dog_001");
            Transform dogRig = dogPrefab.transform.Find("Dog_001_rig");
            Animator animator = dogPrefab.GetComponent<Animator>();
            Assert.That(dogPrefab.transform.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(dogModel, Is.Not.Null);
            Assert.That(dogRig, Is.Not.Null);
            Assert.That(dogModel.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(dogRig.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.applyRootMotion, Is.False);
        }

        [Test]
        public void OriginalDesiredMarkerShowsUnclampedTargetWhenLowLevelRequestIsRejected()
        {
            GameObject controlObject = new GameObject("TestControl");
            Control control = controlObject.AddComponent<Control>();
            GameObject visualsRoot = new GameObject("TestDebugVisuals");
            GameObject dogObject = new GameObject("TestDog");
            DogController dog = dogObject.AddComponent<DogController>();
            GameObject chosenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Chosen Position.prefab");
            Assert.That(chosenPrefab, Is.Not.Null);

            typeof(Control).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);
            typeof(Control).GetField("chosenPositionPrefab", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, chosenPrefab);
            typeof(Control).GetField("debugVisualsRoot", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, visualsRoot.transform);
            typeof(Control).GetField("projectDebugVisualsToGround", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, false);
            typeof(DogController).GetField("enableDebugLogs", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dog, false);

            Vector3 rawDesiredTarget = new Vector3(10000f, 3f, 10000f);
            Vector3 acceptedLowLevelTarget = new Vector3(10f, 2f, 10f);
            MethodInfo renderAccepted = typeof(Control).GetMethod("RenderChosenVisual", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo renderOriginal = typeof(Control).GetMethod("RenderOriginalDesiredTargetVisual", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(renderAccepted, Is.Not.Null);
            Assert.That(renderOriginal, Is.Not.Null);

            try
            {
                renderAccepted.Invoke(control, new object[] { acceptedLowLevelTarget });
                renderOriginal.Invoke(control, new object[] { rawDesiredTarget });

                Transform largeMarker = (Transform)typeof(Control).GetField("m_ChosenVisual", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
                Transform smallMarker = (Transform)typeof(Control).GetField("m_OriginalDesiredTargetVisual", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(control);
                Assert.That(largeMarker, Is.Not.Null);
                Assert.That(smallMarker, Is.Not.Null);
                Assert.That(largeMarker.gameObject.activeSelf, Is.True);
                Assert.That(smallMarker.gameObject.activeSelf, Is.True);
                Assert.That(largeMarker.position, Is.EqualTo(new Vector3(acceptedLowLevelTarget.x, acceptedLowLevelTarget.y + 0.05f, acceptedLowLevelTarget.z)));
                Assert.That(smallMarker.position, Is.EqualTo(new Vector3(rawDesiredTarget.x, rawDesiredTarget.y + 0.05f, rawDesiredTarget.z)));
                Assert.That(smallMarker.localScale.x / largeMarker.localScale.x, Is.EqualTo(1f / 3f).Within(0.0001f));
                Assert.That(smallMarker.localScale.z / largeMarker.localScale.z, Is.EqualTo(1f / 3f).Within(0.0001f));

                Renderer smallRenderer = smallMarker.GetComponent<Renderer>();
                MaterialPropertyBlock properties = new MaterialPropertyBlock();
                smallRenderer.GetPropertyBlock(properties);
                Color markerColor = properties.GetColor("_BaseColor");
                Assert.That(markerColor.r, Is.EqualTo(1f).Within(0.001f));
                Assert.That(markerColor.g, Is.EqualTo(0.45f).Within(0.001f));
                Assert.That(markerColor.b, Is.EqualTo(0.05f).Within(0.001f));
                Assert.That(markerColor.a, Is.EqualTo(1f).Within(0.001f));

                Vector3 nextRawDesiredTarget = rawDesiredTarget + Vector3.right * 2f;
                renderOriginal.Invoke(control, new object[] { nextRawDesiredTarget });
                Assert.That(typeof(Control).GetField("m_OriginalDesiredTargetVisual", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(control), Is.SameAs(smallMarker));
                Assert.That(smallMarker.position, Is.EqualTo(new Vector3(nextRawDesiredTarget.x, nextRawDesiredTarget.y + 0.05f, nextRawDesiredTarget.z)));

                dog.SetTarget(nextRawDesiredTarget);
                Assert.That(dog.HasTarget, Is.False);
                Assert.That(smallMarker.gameObject.activeSelf, Is.True);
                Assert.That(smallMarker.position, Is.EqualTo(new Vector3(nextRawDesiredTarget.x, nextRawDesiredTarget.y + 0.05f, nextRawDesiredTarget.z)));
            }
            finally
            {
                Object.DestroyImmediate(dogObject);
                Object.DestroyImmediate(controlObject);
                Object.DestroyImmediate(visualsRoot);
            }
        }

        private static GameObject CreateSlopedGround()
        {
            GameObject ground = new GameObject("UnevenTestGround", typeof(MeshFilter), typeof(MeshCollider));
            const int resolution = 20;
            Vector3[] vertices = new Vector3[(resolution + 1) * (resolution + 1)];
            int[] triangles = new int[resolution * resolution * 6];
            for (int z = 0; z <= resolution; z++)
            {
                for (int x = 0; x <= resolution; x++)
                {
                    float worldX = x - resolution * 0.5f;
                    float worldZ = z - resolution * 0.5f;
                    vertices[z * (resolution + 1) + x] = new Vector3(worldX, 0.2f * worldX + 0.1f * worldZ, worldZ);
                }
            }

            int triangle = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int a = z * (resolution + 1) + x;
                    int b = a + 1;
                    int c = a + resolution + 1;
                    int d = c + 1;
                    triangles[triangle++] = a;
                    triangles[triangle++] = c;
                    triangles[triangle++] = b;
                    triangles[triangle++] = b;
                    triangles[triangle++] = c;
                    triangles[triangle++] = d;
                }
            }

            Mesh groundMesh = new Mesh { name = "UnevenTestGroundMesh" };
            groundMesh.vertices = vertices;
            groundMesh.triangles = triangles;
            groundMesh.RecalculateNormals();
            ground.GetComponent<MeshFilter>().sharedMesh = groundMesh;
            ground.GetComponent<MeshCollider>().sharedMesh = groundMesh;
            Physics.SyncTransforms();
            return ground;
        }

        private static List<Vector3> Rectangle(float minX, float minZ, float maxX, float maxZ)
        {
            return new List<Vector3>
            {
                new Vector3(minX, 0f, minZ), new Vector3(maxX, 0f, minZ),
                new Vector3(maxX, 0f, maxZ), new Vector3(minX, 0f, maxZ)
            };
        }

        private static List<Vector3> ToWorldBoundary(IList<Vector2> polygon)
        {
            List<Vector3> boundary = new List<Vector3>(polygon.Count);
            for (int i = 0; i < polygon.Count; i++)
            {
                boundary.Add(new Vector3(polygon[i].x, 0f, polygon[i].y));
            }
            return boundary;
        }
    }
}
