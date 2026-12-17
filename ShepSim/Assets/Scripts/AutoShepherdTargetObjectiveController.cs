using System;
using System.Collections.Generic;
using UnityEngine;

namespace AutoShepherd
{
    [Serializable]
    public struct AutoShepherdTargetMetrics
    {
        public float targetRadius;
        public int sheepWithinPrimaryTarget;
        public float proportionWithinPrimaryTarget;
        public int sheepWithinOuterTolerance;
        public float proportionWithinOuterTolerance;
        public float completionProgress;
    }

    public sealed class AutoShepherdTargetObjectiveController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private FenceManager fenceManager;
        [SerializeField] private AutoShepherdFlockAnalysis flockAnalysis;
        [SerializeField] private AutoShepherdGoalVisual goalVisual;

        [Header("Completion conditions")]
        [Tooltip("The minimum proportion of active sheep that must be inside the primary target radius.")]
        [Range(0.5f, 1f)]
        [SerializeField] private float requiredProportionWithinTarget = 0.6f;
        [Tooltip("The minimum proportion of active sheep that must be inside targetRadius multiplied by this value.")]
        [Range(0.5f, 1f)]
        [SerializeField] private float requiredProportionWithinOuterTolerance = 0.8f;
        [Tooltip("Active sheep are measured against targetRadius multiplied by this value.")]
        [Min(1f)]
        [SerializeField] private float outerToleranceRadiusMultiplier = 1.5f;
        [Min(0f)]
        [SerializeField] private float completionConfirmationDuration;
        [Min(0f)]
        [SerializeField] private float relocationDelay = 0.5f;

        [Header("Target geometry")]
        [Tooltip("Explicit world-space radius of the yellow target circle. The initial exhibition value is 1.5 times the previous 5 metre radius.")]
        [Min(0.1f)]
        [SerializeField] private float targetRadius = 7.5f;
        [Min(0f)]
        [SerializeField] private float minimumTargetDisplacement = 10f;
        [Min(0f)]
        [SerializeField] private float fenceClearance = 1f;
        [Min(1)]
        [SerializeField] private int maximumRelocationSamples = 300;

        [Header("Continuous operation")]
        [SerializeField] private bool enableRecurringObjectives = true;

        private readonly List<Vector3> _boundary = new List<Vector3>();
        private readonly List<Vector3> _lastObservedSheepPositions = new List<Vector3>();
        private float _objectiveElapsedSeconds;
        private float _confirmationTimer;
        private float _relocationTimer;
        private float _relocationRetryTimer;
        private bool _completionLatched;
        private bool _relocationPending;
        private bool _loggedBoundaryFailure;

        public event Action<int> ObjectiveCompleted;
        public event Action<int> ObjectiveStarted;
        public int CompletedObjectives { get; private set; }
        public int ActiveObjectiveId => CompletedObjectives + 1;
        public bool IsCurrentObjectiveActive => target != null && !_completionLatched && !_relocationPending;
        public float CurrentObjectiveElapsedSeconds => _objectiveElapsedSeconds;
        public float TargetRadius => targetRadius;
        public Vector3 CurrentTargetCenter => target != null ? target.position : Vector3.zero;
        public bool RecurringObjectivesEnabled => enableRecurringObjectives;
        public float RequiredPrimaryProportion => requiredProportionWithinTarget;
        public float RequiredOuterProportion => requiredProportionWithinOuterTolerance;
        public float OuterToleranceRadiusMultiplier => outerToleranceRadiusMultiplier;

        public void ConfigureReferences(Transform targetReference, FenceManager fenceReference, AutoShepherdFlockAnalysis analysisReference)
        {
            target = targetReference;
            fenceManager = fenceReference;
            flockAnalysis = analysisReference;
            goalVisual = target != null ? target.GetComponent<AutoShepherdGoalVisual>() : null;
        }

        public bool TryEvaluateCurrentTarget(IReadOnlyList<Vector3> sheepPositions, out AutoShepherdTargetMetrics metrics)
        {
            metrics = default;
            if (target == null || targetRadius <= 0f || sheepPositions == null || sheepPositions.Count == 0)
            {
                return false;
            }

            float outerRadius = targetRadius * Mathf.Max(1f, outerToleranceRadiusMultiplier);
            float primaryRadiusSquared = targetRadius * targetRadius;
            float outerRadiusSquared = outerRadius * outerRadius;
            int primaryCount = 0;
            int outerCount = 0;

            for (int i = 0; i < sheepPositions.Count; i++)
            {
                Vector3 delta = sheepPositions[i] - target.position;
                delta.y = 0f;
                float squaredDistance = delta.sqrMagnitude;
                if (squaredDistance <= primaryRadiusSquared)
                {
                    primaryCount++;
                }

                if (squaredDistance <= outerRadiusSquared)
                {
                    outerCount++;
                }
            }

            float primaryProportion = (float)primaryCount / sheepPositions.Count;
            float outerProportion = (float)outerCount / sheepPositions.Count;
            float primaryProgress = primaryProportion / Mathf.Max(0.01f, requiredProportionWithinTarget);
            float outerProgress = outerProportion / Mathf.Max(0.01f, requiredProportionWithinOuterTolerance);
            float completionProgress = Mathf.Clamp01(Mathf.Min(primaryProgress, outerProgress));
            metrics = new AutoShepherdTargetMetrics
            {
                targetRadius = targetRadius,
                sheepWithinPrimaryTarget = primaryCount,
                proportionWithinPrimaryTarget = primaryProportion,
                sheepWithinOuterTolerance = outerCount,
                proportionWithinOuterTolerance = outerProportion,
                completionProgress = completionProgress
            };
            return true;
        }

        private void OnValidate()
        {
            requiredProportionWithinTarget = Mathf.Clamp(requiredProportionWithinTarget, 0.5f, 1f);
            requiredProportionWithinOuterTolerance = Mathf.Clamp(requiredProportionWithinOuterTolerance, 0.5f, 1f);
            outerToleranceRadiusMultiplier = Mathf.Max(1f, outerToleranceRadiusMultiplier);
            completionConfirmationDuration = Mathf.Max(0f, completionConfirmationDuration);
            relocationDelay = Mathf.Max(0f, relocationDelay);
            targetRadius = Mathf.Max(0.1f, targetRadius);
            minimumTargetDisplacement = Mathf.Max(0f, minimumTargetDisplacement);
            fenceClearance = Mathf.Max(0f, fenceClearance);
            maximumRelocationSamples = Mathf.Max(1, maximumRelocationSamples);
        }

        private void Start()
        {
            ResolveReferences();
            if (target != null)
            {
                targetRadius = Mathf.Max(0.1f, targetRadius);
                if (goalVisual != null)
                {
                    goalVisual.SetRadius(targetRadius);
                }

                if (fenceManager != null && fenceManager.TryProjectWorldPointToSurface(target.position, out Vector3 projectedTarget))
                {
                    target.position = projectedTarget;
                }

                ObjectiveStarted?.Invoke(ActiveObjectiveId);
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.ObjectiveController, startedAt);
            }
        }

        private void UpdateCore()
        {
            _objectiveElapsedSeconds += Time.deltaTime;
            if (!enableRecurringObjectives)
            {
                return;
            }

            if (_relocationPending)
            {
                _relocationTimer += Time.deltaTime;
                if (_relocationTimer >= relocationDelay)
                {
                    TryRelocateTarget();
                }
                return;
            }

            if (_completionLatched)
            {
                _relocationRetryTimer -= Time.deltaTime;
                if (_relocationRetryTimer <= 0f)
                {
                    _relocationPending = true;
                    _relocationTimer = 0f;
                }
                return;
            }

            if (flockAnalysis == null)
            {
                return;
            }

            if (!flockAnalysis.TryGetSheepPositions(_lastObservedSheepPositions) ||
                !TryEvaluateCurrentTarget(_lastObservedSheepPositions, out AutoShepherdTargetMetrics metrics))
            {
                _confirmationTimer = 0f;
                return;
            }

            int requiredPrimaryCount = Mathf.CeilToInt(requiredProportionWithinTarget * _lastObservedSheepPositions.Count);
            int requiredOuterCount = Mathf.CeilToInt(requiredProportionWithinOuterTolerance * _lastObservedSheepPositions.Count);
            bool primarySatisfied = metrics.sheepWithinPrimaryTarget >= requiredPrimaryCount;
            bool outerSatisfied = metrics.sheepWithinOuterTolerance >= requiredOuterCount;
            if (!primarySatisfied || !outerSatisfied)
            {
                _confirmationTimer = 0f;
                return;
            }

            _confirmationTimer += Time.deltaTime;
            if (_confirmationTimer < completionConfirmationDuration)
            {
                return;
            }

            LatchObjectiveCompletion();

            if (relocationDelay <= 0f)
            {
                TryRelocateTarget();
            }
        }

        private void LatchObjectiveCompletion()
        {
            if (_completionLatched)
            {
                return;
            }

            _completionLatched = true;
            _relocationPending = true;
            _relocationTimer = 0f;
            _relocationRetryTimer = 0f;
            _confirmationTimer = 0f;
            CompletedObjectives++;
            ObjectiveCompleted?.Invoke(CompletedObjectives);
        }

        private void ResolveReferences()
        {
            if (target == null)
            {
                Goal goal = FindFirstObjectByType<Goal>();
                if (goal != null)
                {
                    target = goal.transform;
                }
            }

            if (fenceManager == null)
            {
                fenceManager = FindFirstObjectByType<FenceManager>();
            }

            if (flockAnalysis == null)
            {
                flockAnalysis = FindFirstObjectByType<AutoShepherdFlockAnalysis>();
            }

            if (goalVisual == null && target != null)
            {
                goalVisual = target.GetComponent<AutoShepherdGoalVisual>();
            }
        }

        private bool TryRelocateTarget()
        {
            if (target == null || fenceManager == null || !_relocationPending)
            {
                return false;
            }

            if (!TryGetBoundaryWorldPoints(out List<Vector3> worldBoundary) || worldBoundary.Count < 3)
            {
                if (!_loggedBoundaryFailure)
                {
                    _loggedBoundaryFailure = true;
                    Debug.LogWarning("[AutoShepherdTarget] Could not relocate the target because no valid fence boundary was available.", this);
                }
                _relocationPending = false;
                _relocationRetryTimer = 5f;
                return false;
            }

            _loggedBoundaryFailure = false;
            GetPlanarBounds(worldBoundary, out float minX, out float maxX, out float minZ, out float maxZ);
            float requiredClearance = targetRadius + fenceClearance;
            Vector3 previousPosition = target.position;

            for (int sample = 0; sample < maximumRelocationSamples; sample++)
            {
                Vector3 candidate = new Vector3(UnityEngine.Random.Range(minX, maxX), previousPosition.y, UnityEngine.Random.Range(minZ, maxZ));
                if (!IsPointInsidePolygon(candidate, worldBoundary) || DistanceToPolygonEdges(candidate, worldBoundary) < requiredClearance)
                {
                    continue;
                }

                if (PlanarDistance(candidate, previousPosition) < minimumTargetDisplacement)
                {
                    continue;
                }

                if (fenceManager.TryProjectWorldPointToSurface(candidate, out Vector3 projected))
                {
                    candidate = projected;
                }
                else
                {
                    continue;
                }

                if (_lastObservedSheepPositions.Count > 0 && IsImmediatelySatisfied(candidate, _lastObservedSheepPositions))
                {
                    continue;
                }

                target.position = candidate;
                Physics.SyncTransforms();
                _objectiveElapsedSeconds = 0f;
                _relocationPending = false;
                _completionLatched = false;
                _relocationTimer = 0f;
                _relocationRetryTimer = 0f;
                ObjectiveStarted?.Invoke(ActiveObjectiveId);
                return true;
            }

            Debug.LogWarning("[AutoShepherdTarget] No valid separated target location was found within the relocation sample limit. The current target was retained.", this);
            _relocationPending = false;
            _completionLatched = true;
            _relocationRetryTimer = 5f;
            _relocationTimer = 0f;
            return false;
        }

        private bool IsImmediatelySatisfied(Vector3 candidate, IReadOnlyList<Vector3> sheepPositions)
        {
            float outerRadiusSquared = targetRadius * targetRadius * outerToleranceRadiusMultiplier * outerToleranceRadiusMultiplier;
            int primaryCount = 0;
            int outerCount = 0;
            int requiredPrimary = Mathf.CeilToInt(requiredProportionWithinTarget * sheepPositions.Count);
            int requiredOuter = Mathf.CeilToInt(requiredProportionWithinOuterTolerance * sheepPositions.Count);
            float primaryRadiusSquared = targetRadius * targetRadius;

            for (int i = 0; i < sheepPositions.Count; i++)
            {
                Vector3 delta = sheepPositions[i] - candidate;
                delta.y = 0f;
                if (delta.sqrMagnitude <= primaryRadiusSquared)
                {
                    primaryCount++;
                }

                if (delta.sqrMagnitude > outerRadiusSquared)
                {
                    continue;
                }

                outerCount++;
            }

            return primaryCount >= requiredPrimary && outerCount >= requiredOuter;
        }

        private bool TryGetBoundaryWorldPoints(out List<Vector3> worldBoundary)
        {
            if (fenceManager != null && fenceManager.TryGetBoundaryWorldPoints(out worldBoundary) && worldBoundary.Count >= 3)
            {
                return true;
            }

            worldBoundary = new List<Vector3>();
            GameObject[] fenceObjects = GameObject.FindGameObjectsWithTag("Fence");
            if (fenceObjects == null || fenceObjects.Length < 3)
            {
                return false;
            }

            Vector3 center = Vector3.zero;
            for (int i = 0; i < fenceObjects.Length; i++)
            {
                center += fenceObjects[i].transform.position;
            }
            center /= fenceObjects.Length;

            List<Vector3> sorted = new List<Vector3>(fenceObjects.Length);
            for (int i = 0; i < fenceObjects.Length; i++)
            {
                sorted.Add(fenceObjects[i].transform.position);
            }
            sorted.Sort((first, second) =>
            {
                float firstAngle = Mathf.Atan2(first.z - center.z, first.x - center.x);
                float secondAngle = Mathf.Atan2(second.z - center.z, second.x - center.x);
                return firstAngle.CompareTo(secondAngle);
            });
            worldBoundary.AddRange(sorted);
            return worldBoundary.Count >= 3;
        }

        private static void GetPlanarBounds(IReadOnlyList<Vector3> points, out float minX, out float maxX, out float minZ, out float maxZ)
        {
            minX = maxX = points[0].x;
            minZ = maxZ = points[0].z;
            for (int i = 1; i < points.Count; i++)
            {
                minX = Mathf.Min(minX, points[i].x);
                maxX = Mathf.Max(maxX, points[i].x);
                minZ = Mathf.Min(minZ, points[i].z);
                maxZ = Mathf.Max(maxZ, points[i].z);
            }
        }

        private static bool IsPointInsidePolygon(Vector3 point, IReadOnlyList<Vector3> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                bool crosses = (polygon[i].z > point.z) != (polygon[j].z > point.z);
                float denominator = polygon[j].z - polygon[i].z;
                if (crosses && Mathf.Abs(denominator) > 0.000001f && point.x < (polygon[j].x - polygon[i].x) * (point.z - polygon[i].z) / denominator + polygon[i].x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static float DistanceToPolygonEdges(Vector3 point, IReadOnlyList<Vector3> polygon)
        {
            float closest = float.PositiveInfinity;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 a = polygon[i];
                Vector3 b = polygon[(i + 1) % polygon.Count];
                closest = Mathf.Min(closest, DistanceToSegment(point, a, b));
            }

            return closest;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 segment = end - start;
            segment.y = 0f;
            Vector3 fromStart = point - start;
            fromStart.y = 0f;
            float denominator = segment.sqrMagnitude;
            float t = denominator > 0.000001f ? Mathf.Clamp01(Vector3.Dot(fromStart, segment) / denominator) : 0f;
            Vector3 closest = start + segment * t;
            return PlanarDistance(point, closest);
        }

        private static float PlanarDistance(Vector3 first, Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }
    }
}
