using System;
using System.Collections.Generic;
using Controller;
using Ursaanimation.CubicFarmAnimals;
using UnityEngine;

namespace AutoShepherd
{
    public enum AutoShepherdGraphMetric
    {
        Dispersion,
        CohesionRadius,
        NearestNeighbourSeparation,
        Alignment
    }

    [Serializable]
    public struct AutoShepherdDispersionSample
    {
        public float elapsedSeconds;
        public float dispersion;
        public float cohesionRadius;
        public float nearestNeighbourSeparation;
        public float alignment;
        public bool startsNewSegment;

        public AutoShepherdDispersionSample(
            float sampleTime,
            float sampleDispersion,
            bool beginsNewSegment = false,
            float sampleCohesionRadius = 0f,
            float sampleNearestNeighbourSeparation = 0f,
            float sampleAlignment = 0f)
        {
            elapsedSeconds = sampleTime;
            dispersion = sampleDispersion;
            cohesionRadius = sampleCohesionRadius;
            nearestNeighbourSeparation = sampleNearestNeighbourSeparation;
            alignment = sampleAlignment;
            startsNewSegment = beginsNewSegment;
        }
    }

    [Serializable]
    public struct AutoShepherdFlockSnapshot
    {
        public float elapsedSimulationSeconds;
        public int sheepCount;
        public int activeRobotDogCount;
        public int clusterCount;
        public int largestClusterSize;
        public float largestClusterProportion;
        public float flockDispersion;
        public float globalCohesionRadius;
        public float globalSeparationGap;
        public float globalAlignment;
        public float meanSheepVelocity;
        public float meanProximitySpeedMultiplier;
        public float robotVelocity;
        public float robotDistanceTravelled;
        public float robotToFlockDistance;
        public float robotToNearestSheepDistance;

        public float targetRadius;
        public int sheepWithinPrimaryTarget;
        public float proportionWithinPrimaryTarget;
        public float requiredPrimaryTargetProportion;
        public int sheepWithinOuterTolerance;
        public float proportionWithinOuterTolerance;
        public float requiredOuterToleranceProportion;
        public float targetCompletionProgress;
        public int completedObjectives;
        public float currentObjectiveElapsedSeconds;

        public bool hasFlock;
        public bool hasRobot;
        public bool hasTarget;
        public bool hasShepherdingActivity;
        public string shepherdingActivity;
    }

    public static class AutoShepherdFlockClustering
    {
        public static List<List<Vector3>> BuildClusters(IList<Vector3> sheepPositions, float joinDistance, int minimumCorePoints)
        {
            List<List<Vector3>> clusters = new List<List<Vector3>>();
            int count = sheepPositions != null ? sheepPositions.Count : 0;
            if (count == 0)
            {
                return clusters;
            }

            bool[] visited = new bool[count];
            int[] clusterIds = new int[count];
            for (int i = 0; i < count; i++)
            {
                clusterIds[i] = -1;
            }

            float joinDistanceSquared = Mathf.Max(0.1f, joinDistance);
            joinDistanceSquared *= joinDistanceSquared;
            int minimumCore = Mathf.Max(1, minimumCorePoints);
            List<int>[] neighbours = new List<int>[count];
            for (int i = 0; i < count; i++)
            {
                neighbours[i] = new List<int>();
                neighbours[i].Add(i);
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    Vector3 delta = sheepPositions[j] - sheepPositions[i];
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= joinDistanceSquared)
                    {
                        neighbours[i].Add(j);
                        neighbours[j].Add(i);
                    }
                }
            }

            int clusterId = 0;
            for (int i = 0; i < count; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                visited[i] = true;
                if (neighbours[i].Count < minimumCore)
                {
                    continue;
                }

                List<Vector3> cluster = new List<Vector3>();
                Queue<int> seeds = new Queue<int>();
                seeds.Enqueue(i);

                while (seeds.Count > 0)
                {
                    int index = seeds.Dequeue();
                    if (clusterIds[index] == clusterId)
                    {
                        continue;
                    }

                    if (clusterIds[index] == -1)
                    {
                        clusterIds[index] = clusterId;
                        cluster.Add(sheepPositions[index]);
                    }

                    if (neighbours[index].Count < minimumCore)
                    {
                        continue;
                    }

                    for (int neighbourIndex = 0; neighbourIndex < neighbours[index].Count; neighbourIndex++)
                    {
                        int neighbour = neighbours[index][neighbourIndex];
                        if (!visited[neighbour])
                        {
                            visited[neighbour] = true;
                            if (neighbours[neighbour].Count >= minimumCore)
                            {
                                seeds.Enqueue(neighbour);
                            }
                        }

                        if (clusterIds[neighbour] == -1)
                        {
                            clusterIds[neighbour] = clusterId;
                            cluster.Add(sheepPositions[neighbour]);
                        }
                    }
                }

                if (cluster.Count > 0)
                {
                    clusters.Add(cluster);
                    clusterId++;
                }
            }

            if (clusters.Count == 0)
            {
                for (int i = 0; i < count; i++)
                {
                    clusters.Add(new List<Vector3> { sheepPositions[i] });
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    if (clusterIds[i] == -1)
                    {
                        clusters.Add(new List<Vector3> { sheepPositions[i] });
                    }
                }
            }

            return clusters;
        }
    }

    public sealed class AutoShepherdFlockAnalysis : MonoBehaviour
    {
        [Header("Simulation references")]
        [SerializeField] private Transform sheepRoot;
        [SerializeField] private DogController primaryDog;
        [SerializeField] private DogController[] dogControllers = Array.Empty<DogController>();
        [SerializeField] private AutoShepherdTargetObjectiveController targetObjective;

        [Header("Flock analysis")]
        [Min(0.1f)]
        [SerializeField] private float sampleInterval = 0.5f;
        [Min(0.5f)]
        [SerializeField] private float objectRefreshInterval = 1f;
        [Min(0.1f)]
        [SerializeField] private float clusterJoinDistance = 4f;
        [Min(1)]
        [SerializeField] private int clusterMinimumCorePoints = 3;
        [Min(1f)]
        [SerializeField] private float historySeconds = 120f;

        private readonly List<SheepController> _sheepControllers = new List<SheepController>();
        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly List<Vector3> _velocities = new List<Vector3>();
        private readonly Dictionary<int, Vector3> _lastPositions = new Dictionary<int, Vector3>();
        private readonly HashSet<int> _activeSheepIds = new HashSet<int>();
        private readonly List<int> _stalePositionIds = new List<int>();
        private readonly List<AutoShepherdDispersionSample> _dispersionHistory = new List<AutoShepherdDispersionSample>();
        private readonly List<List<Vector3>> _clusters = new List<List<Vector3>>();
        private readonly List<DogController> _activeDogs = new List<DogController>();

        private AutoShepherdFlockSnapshot _snapshot;
        private float _sampleTimer;
        private float _objectRefreshTimer;
        private float _lastSampleTime;
        private float _elapsedSimulationSeconds;
        private float _robotDistanceTravelled;
        private bool _hasSampled;
        private bool _markNextSampleAsNewSegment;

        public AutoShepherdFlockSnapshot Snapshot => _snapshot;
        public IReadOnlyList<AutoShepherdDispersionSample> DispersionHistory => _dispersionHistory;
        public IReadOnlyList<List<Vector3>> Clusters => _clusters;
        public float SampleInterval => sampleInterval;
        public float HistorySeconds => historySeconds;
        public int HistorySampleCount => _dispersionHistory.Count;

        public void MarkNextSampleAsNewSegment()
        {
            _markNextSampleAsNewSegment = true;
            _lastPositions.Clear();
            _lastDogPosition = primaryDog != null ? primaryDog.transform.position : (Vector3?)null;
        }

        public void ConfigureReferences(
            Transform flockRoot,
            DogController primaryDogController,
            DogController[] activeDogControllers,
            AutoShepherdTargetObjectiveController objectiveController)
        {
            sheepRoot = flockRoot;
            primaryDog = primaryDogController;
            dogControllers = activeDogControllers ?? Array.Empty<DogController>();
            targetObjective = objectiveController;
        }

        public bool TryGetSheepPositions(List<Vector3> destination)
        {
            if (destination == null)
            {
                return false;
            }

            destination.Clear();
            for (int i = 0; i < _sheepControllers.Count; i++)
            {
                SheepController sheep = _sheepControllers[i];
                if (sheep != null && sheep.gameObject.activeInHierarchy)
                {
                    destination.Add(sheep.transform.position);
                }
            }

            return destination.Count > 0;
        }

        private void OnValidate()
        {
            sampleInterval = Mathf.Max(0.1f, sampleInterval);
            objectRefreshInterval = Mathf.Max(0.5f, objectRefreshInterval);
            clusterJoinDistance = Mathf.Max(0.1f, clusterJoinDistance);
            clusterMinimumCorePoints = Mathf.Max(1, clusterMinimumCorePoints);
            historySeconds = Mathf.Max(1f, historySeconds);
        }

        private void Start()
        {
            ResolveReferences();
            RefreshTrackedObjects();
            _lastSampleTime = Time.unscaledTime;
            CaptureSample(0f);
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.FlockAnalysis, startedAt);
            }
        }

        private void UpdateCore()
        {
            _elapsedSimulationSeconds += Time.deltaTime;
            _sampleTimer += Time.unscaledDeltaTime;
            _objectRefreshTimer -= Time.unscaledDeltaTime;

            if (_sampleTimer < sampleInterval)
            {
                return;
            }

            float now = Time.unscaledTime;
            float deltaTime = Mathf.Max(0.0001f, now - _lastSampleTime);
            _lastSampleTime = now;
            _sampleTimer = 0f;

            if (_objectRefreshTimer <= 0f)
            {
                RefreshTrackedObjects();
                _objectRefreshTimer = objectRefreshInterval;
            }

            CaptureSample(deltaTime);
        }

        private void ResolveReferences()
        {
            if (sheepRoot == null)
            {
                GameObject sheepObject = GameObject.Find("SHEEP");
                if (sheepObject != null)
                {
                    sheepRoot = sheepObject.transform;
                }
            }

            if (primaryDog == null)
            {
                primaryDog = FindFirstObjectByType<DogController>();
            }

            if (dogControllers == null || dogControllers.Length == 0)
            {
                dogControllers = FindObjectsByType<DogController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }

            if (targetObjective == null)
            {
                targetObjective = FindFirstObjectByType<AutoShepherdTargetObjectiveController>();
            }
        }

        private void RefreshTrackedObjects()
        {
            _sheepControllers.Clear();
            _activeDogs.Clear();

            if (sheepRoot != null)
            {
                _sheepControllers.AddRange(sheepRoot.GetComponentsInChildren<SheepController>(true));
            }
            else
            {
                _sheepControllers.AddRange(FindObjectsByType<SheepController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            }

            if (dogControllers != null)
            {
                for (int i = 0; i < dogControllers.Length; i++)
                {
                    DogController dog = dogControllers[i];
                    if (dog != null && dog.gameObject.activeInHierarchy && !_activeDogs.Contains(dog))
                    {
                        _activeDogs.Add(dog);
                    }
                }
            }

            if (primaryDog == null && _activeDogs.Count > 0)
            {
                primaryDog = _activeDogs[0];
            }
        }

        private void CaptureSample(float deltaTime)
        {
            _positions.Clear();
            _velocities.Clear();
            _activeSheepIds.Clear();
            Vector3 centroid = Vector3.zero;
            float speedSum = 0f;
            int velocityCount = 0;
            float proximityMultiplierSum = 0f;
            int proximityCount = 0;

            for (int i = 0; i < _sheepControllers.Count; i++)
            {
                SheepController sheep = _sheepControllers[i];
                if (sheep == null || !sheep.gameObject.activeInHierarchy)
                {
                    continue;
                }

                int id = sheep.GetInstanceID();
                Vector3 position = sheep.transform.position;
                _activeSheepIds.Add(id);
                _positions.Add(position);
                centroid += position;
                proximityMultiplierSum += sheep.CurrentProximitySpeedMultiplier;
                proximityCount++;

                if (_hasSampled && deltaTime > 0f && _lastPositions.TryGetValue(id, out Vector3 previousPosition))
                {
                    Vector3 velocity = position - previousPosition;
                    velocity.y = 0f;
                    velocity /= deltaTime;
                    _velocities.Add(velocity);
                    speedSum += velocity.magnitude;
                    velocityCount++;
                }

                _lastPositions[id] = position;
            }

            RemoveStalePositions();
            _snapshot = new AutoShepherdFlockSnapshot
            {
                elapsedSimulationSeconds = _elapsedSimulationSeconds,
                sheepCount = _positions.Count,
                activeRobotDogCount = _activeDogs.Count,
                hasFlock = _positions.Count > 0,
                hasShepherdingActivity = primaryDog != null && primaryDog.gameObject.activeInHierarchy,
                shepherdingActivity = GetShepherdingActivity(),
                meanSheepVelocity = velocityCount > 0 ? speedSum / velocityCount : 0f,
                meanProximitySpeedMultiplier = proximityCount > 0 ? proximityMultiplierSum / proximityCount : 1f
            };

            if (_positions.Count > 0)
            {
                centroid /= _positions.Count;
                CalculateSpatialMetrics(centroid, velocityCount);
                _clusters.Clear();
                _clusters.AddRange(AutoShepherdFlockClustering.BuildClusters(_positions, clusterJoinDistance, clusterMinimumCorePoints));
                _snapshot.clusterCount = _clusters.Count;
                for (int i = 0; i < _clusters.Count; i++)
                {
                    _snapshot.largestClusterSize = Mathf.Max(_snapshot.largestClusterSize, _clusters[i].Count);
                }
                _snapshot.largestClusterProportion = (float)_snapshot.largestClusterSize / _positions.Count;

                AutoShepherdDispersionSample sample = new AutoShepherdDispersionSample(
                    _elapsedSimulationSeconds,
                    _snapshot.flockDispersion,
                    _markNextSampleAsNewSegment,
                    _snapshot.globalCohesionRadius,
                    _snapshot.globalSeparationGap,
                    _snapshot.globalAlignment);
                _dispersionHistory.Add(sample);
                _markNextSampleAsNewSegment = false;
                TrimHistory();
            }

            UpdateRobotMetrics(centroid, deltaTime);
            UpdateTargetMetrics();
            _hasSampled = true;
        }

        private void CalculateSpatialMetrics(Vector3 centroid, int velocityCount)
        {
            float squaredDistanceSum = 0f;
            float distanceSum = 0f;
            float nearestNeighbourSum = 0f;
            int nearestNeighbourCount = 0;

            for (int i = 0; i < _positions.Count; i++)
            {
                Vector3 fromCentroid = _positions[i] - centroid;
                fromCentroid.y = 0f;
                float distance = fromCentroid.magnitude;
                squaredDistanceSum += distance * distance;
                distanceSum += distance;

                float nearest = float.PositiveInfinity;
                for (int j = 0; j < _positions.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    Vector3 delta = _positions[j] - _positions[i];
                    delta.y = 0f;
                    nearest = Mathf.Min(nearest, delta.magnitude);
                }

                if (!float.IsInfinity(nearest))
                {
                    nearestNeighbourSum += nearest;
                    nearestNeighbourCount++;
                }
            }

            _snapshot.flockDispersion = Mathf.Sqrt(squaredDistanceSum / _positions.Count);
            _snapshot.globalCohesionRadius = distanceSum / _positions.Count;
            _snapshot.globalSeparationGap = nearestNeighbourCount > 0 ? nearestNeighbourSum / nearestNeighbourCount : 0f;

            if (velocityCount > 0)
            {
                Vector3 directionSum = Vector3.zero;
                for (int i = 0; i < _velocities.Count; i++)
                {
                    if (_velocities[i].sqrMagnitude > 0.0001f)
                    {
                        directionSum += _velocities[i].normalized;
                    }
                }

                _snapshot.globalAlignment = Mathf.Clamp01(directionSum.magnitude / velocityCount);
            }
        }

        private void UpdateRobotMetrics(Vector3 centroid, float deltaTime)
        {
            _snapshot.hasRobot = primaryDog != null && primaryDog.gameObject.activeInHierarchy;
            if (!_snapshot.hasRobot)
            {
                return;
            }

            Vector3 dogPosition = primaryDog.transform.position;
            if (_hasSampled && deltaTime > 0f)
            {
                Vector3 previous = dogPosition;
                if (_lastDogPosition.HasValue)
                {
                    Vector3 delta = dogPosition - _lastDogPosition.Value;
                    delta.y = 0f;
                    float moved = delta.magnitude;
                    _snapshot.robotVelocity = moved / deltaTime;
                    _robotDistanceTravelled += moved;
                }
            }

            _lastDogPosition = dogPosition;
            _snapshot.robotDistanceTravelled = _robotDistanceTravelled;
            if (_positions.Count > 0)
            {
                _snapshot.robotToFlockDistance = PlanarDistance(dogPosition, centroid);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < _positions.Count; i++)
                {
                    nearest = Mathf.Min(nearest, PlanarDistance(dogPosition, _positions[i]));
                }
                _snapshot.robotToNearestSheepDistance = nearest;
            }
        }

        private void UpdateTargetMetrics()
        {
            if (targetObjective == null || !_snapshot.hasFlock)
            {
                return;
            }

            _snapshot.hasTarget = targetObjective.TryEvaluateCurrentTarget(_positions, out AutoShepherdTargetMetrics targetMetrics);
            if (!_snapshot.hasTarget)
            {
                return;
            }

            _snapshot.targetRadius = targetMetrics.targetRadius;
            _snapshot.sheepWithinPrimaryTarget = targetMetrics.sheepWithinPrimaryTarget;
            _snapshot.proportionWithinPrimaryTarget = targetMetrics.proportionWithinPrimaryTarget;
            _snapshot.requiredPrimaryTargetProportion = targetObjective.RequiredPrimaryProportion;
            _snapshot.sheepWithinOuterTolerance = targetMetrics.sheepWithinOuterTolerance;
            _snapshot.proportionWithinOuterTolerance = targetMetrics.proportionWithinOuterTolerance;
            _snapshot.requiredOuterToleranceProportion = targetObjective.RequiredOuterProportion;
            _snapshot.targetCompletionProgress = targetMetrics.completionProgress;
            _snapshot.completedObjectives = targetObjective.CompletedObjectives;
            _snapshot.currentObjectiveElapsedSeconds = targetObjective.CurrentObjectiveElapsedSeconds;
        }

        private string GetShepherdingActivity()
        {
            if (primaryDog == null || !primaryDog.gameObject.activeInHierarchy)
            {
                return string.Empty;
            }

            return primaryDog.HasTarget ? "Guiding the flock" : "Monitoring the flock";
        }

        private void TrimHistory()
        {
            float cutoff = _elapsedSimulationSeconds - historySeconds;
            int removeCount = 0;
            while (removeCount < _dispersionHistory.Count && _dispersionHistory[removeCount].elapsedSeconds < cutoff)
            {
                removeCount++;
            }

            if (removeCount > 0)
            {
                _dispersionHistory.RemoveRange(0, removeCount);
            }
        }

        private void RemoveStalePositions()
        {
            _stalePositionIds.Clear();
            foreach (KeyValuePair<int, Vector3> pair in _lastPositions)
            {
                if (!_activeSheepIds.Contains(pair.Key))
                {
                    _stalePositionIds.Add(pair.Key);
                }
            }

            for (int i = 0; i < _stalePositionIds.Count; i++)
            {
                _lastPositions.Remove(_stalePositionIds[i]);
            }
        }

        private Vector3? _lastDogPosition;

        private static float PlanarDistance(Vector3 first, Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }
    }
}
