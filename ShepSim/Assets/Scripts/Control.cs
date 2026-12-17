using System.Collections;
using System.Collections.Generic;
using AutoShepherd;
using UnityEngine;

namespace Controller
{
    public class Control : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DogController dogController;
        [SerializeField] private Transform goal;

        [Header("Debug Visuals")]
        [SerializeField] private bool enableDebugVisuals;
        [SerializeField] private GameObject boundaryPrefab;
        [SerializeField] private GameObject candidatePositionPrefab;
        [SerializeField] private GameObject chosenPositionPrefab;
        [Tooltip("Show the small orange marker at the original controller target before boundary correction. The large red marker shows the accepted DogController destination.")]
        [SerializeField] private bool showOriginalDesiredTargetMarker = true;
        [SerializeField] private Transform debugVisualsRoot;
        [SerializeField] private int boundaryRingPointCount = 24;
        [SerializeField] private float debugVerticalOffset = 0.05f;
        [SerializeField] private bool projectDebugVisualsToGround = true;
        [SerializeField] private LayerMask debugGroundLayerMask = ~0;
        [SerializeField] private float debugGroundProbeStartHeight = 200f;
        [SerializeField] private float debugGroundProbeDistance = 500f;

        [Header("Debug Logs")]
        [SerializeField] private bool enableDebugLogs = true;
        [SerializeField] private float debugLogInterval = 1f;

        [Header("Timing")]
        [SerializeField] private float controlInterval = 0.1f;

        [Header("Herding")]
        [SerializeField] private float dogRadius = 1.4f;
        [SerializeField] private int candidateCount = 15;
        [SerializeField] private float arcWidthDegrees = 90f;
        [SerializeField] private float goalArrivalDistance = 12f;
        [SerializeField] private float goalApproachDogRadiusMultiplier = 1.85f;
        [SerializeField] private float clusterJoinDistance = 4f;
        [SerializeField] private int clusterMinCorePoints = 3;
        [SerializeField] private int minClusterSize = 1;
        [SerializeField] private float boundaryPadding = 1f;
        [SerializeField] private float dogBoundaryInset = 1.2f;
        [SerializeField] private float dogFenceProbeHeight = 0.6f;
        [SerializeField] private float fencePolygonErosion = 0.5f;
        [SerializeField, Min(0.1f)] private float robotFootprintRadius = 0.6f;
        [SerializeField, Min(0f)] private float additionalFenceClearance = 1f;

        [Header("Navigation")]
        [SerializeField, Min(0.25f)] private float navigationCellSize = 1f;
        [SerializeField, Min(0.1f)] private float minimumReplanInterval = 0.35f;
        [SerializeField, Min(0.1f)] private float replanGoalMovementThreshold = 1.5f;
        [SerializeField, Min(0.1f)] private float waypointArrivalTolerance = 1.25f;
        [SerializeField, Min(1f)] private float maximumPathAge = 8f;
        [SerializeField, Min(0f)] private float sheepAvoidanceClearance = 2f;
        [SerializeField, Min(0f)] private float repositioningClusterCost = 12f;
        [SerializeField, Min(0f)] private float shepherdingClusterCost = 3f;
        [SerializeField, Min(0f)] private float reducedFlockTraversalCost = 2f;
        [SerializeField, Min(1f)] private float maximumFlockAvoidanceDetour = 1.65f;
        [SerializeField] private bool allowDirectFlockTraversalFallback = true;
        [SerializeField, Range(0.1f, 1f)] private float flockTraversalSpeedMultiplier = 0.75f;
        [SerializeField, Min(0f)] private float navigationLookaheadDistance = 2f;
        [SerializeField, Range(2, 12)] private int pathSmoothingSamplesPerSegment = 4;
        [SerializeField, Range(0f, 1f)] private float pathSmoothingMaximumDeviationCells = 0.5f;
        [SerializeField] private Color plannedPathColor = new Color(0.7098f, 0.5451f, 0.2078f, 0.94f);
        [SerializeField, Min(0.01f)] private float plannedPathWidth = 0.08f;
        [SerializeField, Min(0f)] private float plannedPathSurfaceOffset = 0.05f;
        [SerializeField, Min(100)] private int maximumExpandedNavigationNodes = 12000;
        [SerializeField] private bool showPlannedPath = true;
        [SerializeField, Min(1f)] private float boundaryFollowLookaheadDistance = 5f;
        [SerializeField, Min(0.25f)] private float minimumBoundaryProgressBeforeRejoin = 2f;

        [Header("Navigation Timing Diagnostics")]
        [SerializeField] private bool enableNavigationTimingDiagnostics;
        [SerializeField, Min(0.1f)] private float navigationTimingLogInterval = 1f;

        [Header("Performance Diagnostics")]
        [SerializeField] private bool enablePerformanceDiagnostics;
        [SerializeField, Min(1f)] private float performanceDiagnosticsInterval = 5f;

        [Header("Fence Geometry Debug")]
        [SerializeField] private bool showYamlBoundaryGeometry;
        [SerializeField] private bool showPaddedBoundaryGeometry;
        [SerializeField] private bool showPhysicalFenceFootprints;
        [SerializeField] private bool showFenceClearanceFootprints;
        [SerializeField] private bool showEffectiveNavigableSamples;
        [SerializeField] private bool showRejectedMovementSegments;
        [SerializeField, Min(0.05f)] private float fenceDebugSampleSize = 0.18f;

        [Header("Robot Stop Diagnostics")]
        [SerializeField] private float stoppedMoveDistanceThreshold = 0.03f;
        [SerializeField] private float stoppedTargetDistanceThreshold = 1.5f;
        [SerializeField] private float stoppedDurationBeforeLog = 1f;
        [SerializeField, Min(1f)] private float noProgressDiagnosticInterval = 5f;

        [Header("Boundary-aware recovery")]
        [Min(0.1f)]
        [SerializeField] private float stuckSampleInterval = 0.5f;
        [Min(0.5f)]
        [SerializeField] private float stuckRecoveryDuration = 2f;
        [Min(0.5f)]
        [SerializeField] private float recoveryDistance = 5f;
        [Min(0.5f)]
        [SerializeField] private float recoveryCooldown = 3f;

        [Header("Final Simulation Recovery")]
        [SerializeField] private bool enableFinalRecoveryWatchdog = true;
        [SerializeField, Min(5f)] private float finalRecoveryNoProgressDuration = 45f;
        [SerializeField, Min(0.1f)] private float finalRecoverySampleInterval = 0.5f;
        [SerializeField, Min(1f)] private float finalRecoveryCooldown = 30f;

        [Header("Cluster Switch Transition")]
        [SerializeField] private float clusterSwitchDetectionDistance = 5f;
        [SerializeField] private float retreatDistance = 8f;
        [SerializeField] private float arcRadius = 10f;
        [SerializeField] private int arcSteps = 6;
        [SerializeField] private float transitionWaypointReachedRadius = 1.5f;
        [SerializeField] private string sheepTag = "Sheep";
        [SerializeField] private string dogTag = "Dog";
        [SerializeField] private string goalTag = "Goal";

        private enum TransitionPhase { Idle, Retreating, Arcing }

        private struct TargetSafetyInfo
        {
            public bool hadFieldBounds;
            public bool hadFencePolygon;
            public bool rawInsideErodedPolygon;
            public bool clampedInsideErodedPolygon;
            public bool adjustedForPolygon;
            public bool fenceBlockedPath;
            public float distanceToFenceEdge;
            public string correctionReason;
        }

        private struct PerformanceTiming
        {
            public double totalMilliseconds;
            public double maximumMilliseconds;
            public int sampleCount;

            public void Add(double milliseconds)
            {
                totalMilliseconds += milliseconds;
                maximumMilliseconds = System.Math.Max(maximumMilliseconds, milliseconds);
                sampleCount++;
            }

            public string Summary => sampleCount == 0
                ? "avg=0.0,max=0.0,n=0"
                : $"avg={totalMilliseconds / sampleCount:F2},max={maximumMilliseconds:F2},n={sampleCount}";
        }

        private float m_Timer;
        private double m_NextPerformanceDiagnosticTime;
        private PerformanceTiming m_PerformanceFrameTiming;
        private PerformanceTiming m_PerformanceStepTiming;
        private PerformanceTiming m_PerformanceGeometryTiming;
        private PerformanceTiming m_PerformanceSheepGatherTiming;
        private PerformanceTiming m_PerformanceClusterTiming;
        private PerformanceTiming m_PerformanceTargetTiming;
        private PerformanceTiming m_PerformanceRouteTiming;
        private PerformanceTiming m_PerformanceVisualTiming;
        private PerformanceTiming m_PerformancePlanningTiming;
        private PerformanceTiming m_PerformanceSmoothingTiming;
        private PerformanceTiming m_PerformanceRetreatTargetTiming;
        private PerformanceTiming m_PerformanceArcTargetTiming;
        private PerformanceTiming m_PerformanceTransitionSetupTiming;
        private PerformanceTiming m_PerformanceTransitionPlanningTiming;
        private PerformanceTiming m_PerformanceTransitionSmoothingTiming;
        private PerformanceTiming m_PerformanceBoundarySearchTiming;
        private int m_PerformanceTransitionStarts;
        private int m_PerformanceTransitionReversals;
        private int m_PerformanceRetreatSteps;
        private int m_PerformanceArcSteps;
        private int m_PerformancePlannerAttempts;
        private int m_PerformancePlannerFailures;
        private int m_PerformanceTransitionPlannerAttempts;
        private int m_PerformanceTransitionPlannerFailures;
        private int m_PerformanceSmoothingRejections;
        private int m_PerformanceBoundarySearches;
        private int m_PerformanceBoundarySearchFailures;
        private int m_PerformanceBoundaryCandidateChecks;
        private int m_PerformanceNoPathEvents;
        private Bounds m_FieldBounds;
        private bool m_HasFieldBounds;
        private readonly List<Vector2> m_FieldPolygon = new List<Vector2>();
        private readonly List<Vector3> m_WorldBoundary = new List<Vector3>();
        private readonly List<Vector3> m_ValidInteriorSamples = new List<Vector3>();
        private readonly List<Collider> m_PhysicalFenceColliders = new List<Collider>();
        private readonly List<List<Vector2>> m_FenceObstacleFootprints = new List<List<Vector2>>();
        private readonly List<Vector3> m_NavigationPath = new List<Vector3>();
        private int m_FenceColliderLayerMask;
        private bool m_FenceColliderMaskInitialized;
        private bool m_NavigationWaypointIsFinal = true;
        private int m_PathFlockAvoidanceLevel;
        private float m_LastPathPlanningDurationMs;
        private float m_NavigationAttemptRealtime;
        private float m_NavigationPathAcceptedRealtime;
        private float m_MovementCommandRealtime;
        private Vector3 m_LastTimingCommandTarget;
        private float m_NextNavigationTimingLogRealtime;
        private Vector3 m_LastTimingAttemptTarget;
        private bool m_HasTimingAttemptTarget;
        private bool m_MovementStartPending;
        private bool m_HasFieldPolygon;
        private FenceManager m_FenceManager;
        private bool m_FenceGeometryReady;
        private readonly List<Transform> m_BoundaryVisuals = new List<Transform>();
        private readonly List<Transform> m_CandidateVisuals = new List<Transform>();
        private readonly RaycastHit[] m_GroundRayHits = new RaycastHit[64];
        private readonly RaycastHit[] m_RobotCapsuleHits = new RaycastHit[256];
        private readonly Collider[] m_RobotCapsuleOverlaps = new Collider[256];
        private Transform m_ChosenVisual;
        private Transform m_OriginalDesiredTargetVisual;
        private MaterialPropertyBlock m_OriginalDesiredTargetProperties;
        private float m_NextDebugLogTime;
        private bool m_LoggedMissingDogController;
        private bool m_LoggedMissingBoundary;
        private Vector3 m_LastDogPosition;
        private bool m_HasLastDogPosition;
        private float m_RobotStoppedTimer;
        private float m_LastDiagnosticTime;
        private string m_LastRobotDiagnosticState = string.Empty;
        private float m_NextNoProgressDiagnosticTime;
        private float m_NextNoPathDiagnosticTime;
        private float m_NextPathRejectedDiagnosticTime;
        private float m_LastSuccessfulMovementTime;
        private float m_LastMeasuredMovementSpeed;
        private Vector3 m_LastRawShepherdTarget;
        private Vector3 m_LastChosenSafeTarget;
        private Vector3 m_LastMovementCommandTarget;
        private bool m_LastMovementTargetAccepted;
        private bool m_LastMovementCommandIssued;
        private bool m_LastMovementTargetStopsAtArrival;
        private bool m_NavigationPlanningPending;
        private bool m_LastPlannerAttemptSucceeded;
        private string m_LastPlanningFailureReason = "not attempted";
        private string m_LastNavigationPlanStatus = "not attempted";
        private int m_LastBoundaryCandidateChecks;
        private int m_LastBoundaryInsetPointRejects;
        private int m_LastBoundaryOutsidePolygonRejects;
        private int m_LastBoundaryTooCloseRejects;
        private int m_LastBoundaryBlockedSegmentRejects;
        private int m_LastBoundaryObstacleClearanceRejects;
        private int m_LastPhysicalBoundaryCandidateChecks;
        private int m_LastPhysicalBoundaryInsetPointRejects;
        private int m_LastPhysicalBoundaryOutsidePolygonRejects;
        private int m_LastPhysicalBoundaryObstacleClearanceRejects;
        private int m_LastPhysicalBoundaryTooCloseRejects;
        private int m_LastPhysicalBoundaryBlockedSegmentRejects;
        private string m_LastPhysicalBoundarySearchResult = "not_run";
        private int m_NavigationDiagnosticStep;
        private string m_LastBoundarySearchResult = "not_run";
        private int m_LastRawWaypointCount;
        private int m_LastSmoothedWaypointCount;
        private bool m_LastSmoothingSucceeded;
        private float m_StuckSampleTimer;
        private float m_StuckTimer;
        private float m_RecoveryCooldownTimer;
        private bool m_RecoveryTargetActive;
        private Vector3 m_RecoveryTarget;
        private float m_FinalRecoverySampleTimer;
        private float m_FinalRecoveryNoProgressTimer;
        private float m_FinalRecoveryCooldownTimer;
        private Vector3 m_FinalRecoveryLastDogPosition;
        private bool m_HasFinalRecoveryPositionSample;
        private bool m_FinalRecoveryInProgress;
        private SheepManager m_SheepManager;
        private AutoShepherdFlockAnalysis m_FlockAnalysis;
        private AutoShepherdPlatformEnergyTelemetry m_EnergyTelemetry;
        private int m_BoundaryFollowDirection;
        private int m_BoundaryFollowEdgeIndex = -1;
        private int m_BoundaryFollowPhysicalObstacleIndex = -1;
        private bool m_BoundaryFollowOnPhysicalObstacle;
        private float m_BoundaryFollowEdgeT;
        private float m_BoundaryFollowWaypointIssuedAt;
        private int m_BoundaryFollowWaypointDirection;
        private bool m_BoundaryFollowCanRejoinGoal;
        private Vector3 m_BoundaryFollowGoal;
        private Vector3 m_BoundaryFollowWaypoint;
        private Vector3 m_BoundaryFollowWaypointGoal;
        private Vector3 m_BoundaryObstructingPoint;
        private Vector3 m_BoundaryObstructingSegmentStart;
        private Vector3 m_BoundaryObstructingSegmentEnd;
        private bool m_HasBoundaryFollowWaypoint;
        private bool m_HasBoundaryFollowGoal;
        private bool m_BoundaryFollowActive;
        private Vector3 m_BoundaryFollowStartPosition;
        private Vector3 m_BoundaryFollowLastProgressPosition;
        private float m_BoundaryFollowProgressMetres;
        private int m_BoundaryFallbackAttempts;
        private float m_NextMovementRejectLogTime;
        private float m_NextMovementRejectSampleTime;
        private string m_LastMovementRejectReason = string.Empty;
        private Vector3 m_LastRejectedMovementTarget;
        private Vector3 m_LastRejectedMovementStart;
        private bool m_HasRejectedMovementSegment;
        private Vector3 m_LastProgressPosition;
        private bool m_HasProgressSample;
        private float m_LastPathPlanTime = float.NegativeInfinity;
        private float m_PathCreatedTime;
        private Vector3 m_LastPathGoal;
        private Vector3 m_LastPathClusterCenter;
        private int m_NavigationWaypointIndex;
        private bool m_HasNavigationPath;
        private LineRenderer m_PlannedPathRenderer;
        private Material m_PlannedPathMaterial;
        private float m_LastPathSmoothingDurationMs;

        public bool TryValidateMovementTarget(Vector3 start, Vector3 target, out string rejectionReason)
        {
            rejectionReason = string.Empty;
            if (!m_HasFieldPolygon)
            {
                rejectionReason = "YAML field boundary is unavailable";
                return false;
            }

            bool startClearOfObstacles = AutoShepherdPathPlanner.IsClearOfObstacles(start, m_FenceObstacleFootprints, EffectiveBoundaryPadding);
            bool targetClear = IsInsideErodedFencePolygon(target);
            bool escapingFence = !startClearOfObstacles && IsInsideErodedYamlPolygon(start) && targetClear &&
                AutoShepherdPathPlanner.IsMonotonicObstacleEscape(start, target, m_FenceObstacleFootprints, EffectiveBoundaryPadding);
            if (!IsInsideErodedYamlPolygon(start) || !targetClear || (!startClearOfObstacles && !escapingFence))
            {
                rejectionReason = "movement endpoint is outside the padded field boundary";
                return false;
            }

            m_WorldBoundary.Clear();
            for (int i = 0; i < m_FieldPolygon.Count; i++)
            {
                m_WorldBoundary.Add(new Vector3(m_FieldPolygon[i].x, start.y, m_FieldPolygon[i].y));
            }

            if (!AutoShepherdPathPlanner.IsSegmentNavigable(
                start, target, m_WorldBoundary, EffectiveBoundaryPadding,
                escapingFence ? null : m_FenceObstacleFootprints, escapingFence ? 0f : EffectiveBoundaryPadding))
            {
                rejectionReason = "movement segment violates padded field boundary";
                return false;
            }

            bool hasCachedFenceColliders = m_FenceColliderMaskInitialized && m_PhysicalFenceColliders.Count > 0;
            if (!escapingFence && !hasCachedFenceColliders && TryGetFencePathHit(start, target, out _))
            {
                rejectionReason = "movement segment intersects fence collider";
                return false;
            }

            if (!IsRobotCapsulePathClear(start, target))
            {
                rejectionReason = "movement segment fails dog capsule clearance";
                return false;
            }

            return true;
        }

        public bool TryValidateMovementStep(Vector3 start, Vector3 displacement, out string rejectionReason)
        {
            return TryValidateMovementTarget(start, start + displacement, out rejectionReason);
        }

        public bool IsNavigationMovementTimingPending => enableNavigationTimingDiagnostics && m_MovementStartPending;

        public void NotifyMovementRejected(Vector3 from, Vector3 attemptedTarget, string reason)
        {
            m_LastMovementRejectReason = string.IsNullOrEmpty(reason) ? "movement validation failed" : reason;
            m_LastRejectedMovementTarget = attemptedTarget;
            m_LastRejectedMovementStart = from;
            m_HasRejectedMovementSegment = true;
            if (!m_BoundaryFollowActive)
            {
                m_BoundaryFollowActive = true;
                m_BoundaryFollowStartPosition = from;
                m_BoundaryFollowLastProgressPosition = from;
                m_BoundaryFollowProgressMetres = 0f;
                m_BoundaryFallbackAttempts = 0;
            }

            if (Time.time >= m_NextMovementRejectSampleTime)
            {
                m_BoundaryFallbackAttempts++;
                m_NextMovementRejectSampleTime = Time.time + 0.3f;
            }

            if (enableDebugLogs && Time.time >= m_NextMovementRejectLogTime)
            {
                string context = BuildNavigationDiagnosticContext(from, attemptedTarget);
                Debug.LogWarning(
                    $"[AutoShepherd][Navigation][MovementRejected] reason={m_LastMovementRejectReason}, {context}", this);
                m_NextMovementRejectLogTime = Time.time + 1f;
            }

            m_HasNavigationPath = false;
            m_NavigationPath.Clear();
            RenderPlannedPath();
            if (enableNavigationTimingDiagnostics && Time.realtimeSinceStartup >= m_NextNavigationTimingLogRealtime)
            {
                Debug.LogWarning(
                    $"[NavigationTiming] movement_rejected plan_ms={m_LastPathPlanningDurationMs:F1}, " +
                    $"smoothing_ms={m_LastPathSmoothingDurationMs:F1}, flock_level={m_PathFlockAvoidanceLevel}, " +
                    $"reason='{m_LastMovementRejectReason}'.", this);
                m_NextNavigationTimingLogRealtime = Time.realtimeSinceStartup + Mathf.Max(0.1f, navigationTimingLogInterval);
            }
        }

        private void RecordNavigationTargetGenerated(Vector3 target)
        {
            if (!enableNavigationTimingDiagnostics ||
                (m_HasTimingAttemptTarget && (Planar(target) - Planar(m_LastTimingAttemptTarget)).sqrMagnitude <= 0.04f)) return;
            m_LastTimingAttemptTarget = target;
            m_HasTimingAttemptTarget = true;
            m_NavigationAttemptRealtime = Time.realtimeSinceStartup;
            m_NavigationPathAcceptedRealtime = 0f;
            m_LastPathPlanningDurationMs = 0f;
            m_LastPathSmoothingDurationMs = 0f;
        }

        public void RecordMovementCommandIssued(Vector3 target)
        {
            m_LastMovementCommandIssued = true;
            m_LastMovementCommandTarget = target;
            if (!enableNavigationTimingDiagnostics) return;
            m_MovementCommandRealtime = Time.realtimeSinceStartup;
            m_LastTimingCommandTarget = target;
            m_MovementStartPending = true;
        }

        public void NotifyNavigationMovementStarted(Vector3 displacement)
        {
            if (!enableNavigationTimingDiagnostics || !m_MovementStartPending || displacement.sqrMagnitude < 0.000001f) return;
            float now = Time.realtimeSinceStartup;
            m_MovementStartPending = false;
            if (now < m_NextNavigationTimingLogRealtime) return;
            float attemptToAcceptMs = m_NavigationPathAcceptedRealtime > 0f
                ? (m_NavigationPathAcceptedRealtime - m_NavigationAttemptRealtime) * 1000f
                : -1f;
            float acceptToCommandMs = m_NavigationPathAcceptedRealtime > 0f
                ? (m_MovementCommandRealtime - m_NavigationPathAcceptedRealtime) * 1000f
                : -1f;
            float commandToMovementMs = (now - m_MovementCommandRealtime) * 1000f;
            Debug.Log(
                $"[NavigationTiming] attempt_at={m_NavigationAttemptRealtime:F3}, path_accept_at={m_NavigationPathAcceptedRealtime:F3}, " +
                $"command_at={m_MovementCommandRealtime:F3}, motion_at={now:F3}, target={m_LastTimingCommandTarget}, " +
                $"attempt_to_path_ms={attemptToAcceptMs:F1}, path_plan_ms={m_LastPathPlanningDurationMs:F1}, " +
                $"path_smoothing_ms={m_LastPathSmoothingDurationMs:F1}, " +
                $"path_to_command_ms={acceptToCommandMs:F1}, command_to_motion_ms={commandToMovementMs:F1}, " +
                $"flock_level={m_PathFlockAvoidanceLevel}, reject='{m_LastMovementRejectReason}'.", this);
            m_NextNavigationTimingLogRealtime = now + Mathf.Max(0.1f, navigationTimingLogInterval);
        }

        // Cluster switch transition
        private TransitionPhase m_TransitionPhase = TransitionPhase.Idle;
        private Vector3 m_LastClusterCentroid = Vector3.positiveInfinity;
        private Vector3 m_TransitionTarget;
        private readonly Queue<Vector3> m_ArcWaypoints = new Queue<Vector3>();

        private bool TryGetGroundProjectedPoint(Vector3 worldPoint, out Vector3 projected)
        {
            projected = worldPoint;

            if (!projectDebugVisualsToGround)
            {
                projected.y = worldPoint.y + debugVerticalOffset;
                return true;
            }

            float startHeight = Mathf.Max(1f, debugGroundProbeStartHeight);
            float maxDistance = Mathf.Max(startHeight + 1f, debugGroundProbeDistance);
            Vector3 rayOrigin = worldPoint + Vector3.up * startHeight;
            int hitCount = Physics.RaycastNonAlloc(new Ray(rayOrigin, Vector3.down), m_GroundRayHits, maxDistance, debugGroundLayerMask, QueryTriggerInteraction.Ignore);
            int closestHitIndex = -1;
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = m_GroundRayHits[i];
                if (!IsValidGroundProjectionHit(hit) || hit.distance >= closestDistance)
                {
                    continue;
                }

                closestDistance = hit.distance;
                closestHitIndex = i;
            }

            if (closestHitIndex >= 0)
            {
                projected = m_GroundRayHits[closestHitIndex].point + Vector3.up * debugVerticalOffset;
                return true;
            }

            return false;
        }

        private bool IsValidGroundProjectionHit(RaycastHit hit)
        {
            Collider collider = hit.collider;
            if (collider == null || collider.CompareTag("Sheep") || collider.CompareTag("Dog") || collider.CompareTag("Fence") || collider.CompareTag("Goal"))
            {
                return false;
            }

            if (debugVisualsRoot != null && (collider.transform == debugVisualsRoot || collider.transform.IsChildOf(debugVisualsRoot)))
            {
                return false;
            }

            Transform parent = collider.transform.parent;
            while (parent != null)
            {
                if (parent.CompareTag("Sheep") || parent.CompareTag("Dog") || parent.CompareTag("Fence") || parent.CompareTag("Goal"))
                {
                    return false;
                }

                if (debugVisualsRoot != null && parent == debugVisualsRoot)
                {
                    return false;
                }

                parent = parent.parent;
            }

            return true;
        }

        private void Awake()
        {
            enablePerformanceDiagnostics = true;
            AutoShepherdLoopDiagnostics.Configure(true);
        }

        private void Start()
        {
            Debug.Log(
                $"[AutoShepherd][Performance] diagnostics={(enablePerformanceDiagnostics ? "enabled" : "disabled")}, interval={Mathf.Max(1f, performanceDiagnosticsInterval):F1}s.",
                this);
            RefreshFieldBounds();

            if (dogController == null)
            {
                GameObject dog = GameObject.FindGameObjectWithTag(dogTag);
                if (dog != null)
                {
                    dogController = dog.GetComponent<DogController>();
                }
            }

            if (enableDebugLogs)
            {
                if (dogController == null)
                {
                    Debug.LogWarning($"[Control] DogController not found. Expected dog with tag '{dogTag}'.", this);
                }
                else
                {
                    Debug.Log($"[Control] DogController found on '{dogController.name}'.", this);
                }
            }

            if (goal == null)
            {
                Goal goalComponent = FindFirstObjectByType<Goal>();
                if (goalComponent != null)
                {
                    goal = goalComponent.transform;
                }
            }

            if (goal == null)
            {
                GameObject goalObject = GameObject.FindGameObjectWithTag(goalTag);
                if (goalObject != null)
                {
                    goal = goalObject.transform;
                }
            }

            if (goal == null)
            {
                GameObject goalObject = GameObject.Find("Goal");
                if (goalObject != null)
                {
                    goal = goalObject.transform;
                }
            }

            if (enableDebugLogs)
            {
                if (goal == null)
                {
                    Debug.LogWarning($"[Control] Goal not found. Searched Goal component/tag/name using '{goalTag}'.", this);
                }
                else
                {
                    Debug.Log($"[Control] Goal set to '{goal.name}' at {goal.position}.", this);
                }
            }

            if (enableDebugVisuals)
            {
                if (debugVisualsRoot == null)
                {
                    GameObject debugRootObject = GameObject.Find("DEBUG_VISUALS");
                    if (debugRootObject != null)
                    {
                        debugVisualsRoot = debugRootObject.transform;
                    }
                    else
                    {
                        GameObject createdRoot = new GameObject("DEBUG_VISUALS");
                        debugVisualsRoot = createdRoot.transform;
                    }
                }

                if (enableDebugLogs)
                {
                    Debug.Log($"[Control] Debug visuals root: '{debugVisualsRoot.name}'. boundaryPrefab={(boundaryPrefab != null)}, candidatePrefab={(candidatePositionPrefab != null)}, chosenPrefab={(chosenPositionPrefab != null)}", this);
                }

                EnsureVisualPool(m_BoundaryVisuals, Mathf.Max(3, boundaryRingPointCount), boundaryPrefab, "Boundary");
                EnsureVisualPool(m_CandidateVisuals, Mathf.Max(2, candidateCount), candidatePositionPrefab, "Candidate Position");
                EnsureChosenVisual();
            }

            if (showPlannedPath && debugVisualsRoot != null)
            {
                EnsurePlannedPathRenderer();
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[Control] Started. interval={controlInterval:F2}, candidateCount={candidateCount}, arcWidth={arcWidthDegrees:F1}", this);
            }
        }

        private void Update()
        {
            if (!enablePerformanceDiagnostics)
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.Control, startedAt);
                EmitPerformanceDiagnosticsIfDue();
            }
        }

        private void UpdateCore()
        {
            if (enablePerformanceDiagnostics)
            {
                m_PerformanceFrameTiming.Add(Time.unscaledDeltaTime * 1000.0);
                if (m_NextPerformanceDiagnosticTime <= 0d)
                {
                    m_NextPerformanceDiagnosticTime = Time.realtimeSinceStartupAsDouble + Mathf.Max(1f, performanceDiagnosticsInterval);
                }
            }

            UpdateFinalRecoveryWatchdog();
            if (m_FinalRecoveryInProgress)
            {
                return;
            }

            UpdateRobotStuckRecovery();
            m_Timer += Time.deltaTime;
            if (m_Timer < controlInterval)
            {
                return;
            }

            m_Timer = 0f;
            StepControl();
        }

        private void UpdateFinalRecoveryWatchdog()
        {
            if (!enableFinalRecoveryWatchdog || dogController == null || !dogController.gameObject.activeInHierarchy)
            {
                return;
            }

            m_FinalRecoveryCooldownTimer = Mathf.Max(0f, m_FinalRecoveryCooldownTimer - Time.deltaTime);
            m_FinalRecoverySampleTimer += Time.deltaTime;
            if (m_FinalRecoverySampleTimer < Mathf.Max(0.1f, finalRecoverySampleInterval))
            {
                return;
            }

            float sampleDelta = m_FinalRecoverySampleTimer;
            m_FinalRecoverySampleTimer = 0f;
            if (!m_HasFieldBounds || !m_HasFieldPolygon)
            {
                RefreshFieldBounds();
            }

            if (!m_HasFieldBounds || !m_HasFieldPolygon)
            {
                m_FinalRecoveryNoProgressTimer = 0f;
                m_HasFinalRecoveryPositionSample = false;
                return;
            }

            Vector3 dogPosition = dogController.transform.position;
            if (!m_HasFinalRecoveryPositionSample)
            {
                m_FinalRecoveryLastDogPosition = dogPosition;
                m_HasFinalRecoveryPositionSample = true;
                return;
            }

            float movedDistance = Vector3.Distance(Planar(dogPosition), Planar(m_FinalRecoveryLastDogPosition));
            m_FinalRecoveryLastDogPosition = dogPosition;
            bool hasMeaningfulTarget = dogController.HasTarget &&
                Vector3.Distance(Planar(dogPosition), Planar(dogController.CurrentTarget)) > Mathf.Max(0.5f, stoppedTargetDistanceThreshold);
            if (!hasMeaningfulTarget)
            {
                m_FinalRecoveryNoProgressTimer = 0f;
                return;
            }

            if (movedDistance > Mathf.Max(0.01f, stoppedMoveDistanceThreshold))
            {
                m_FinalRecoveryNoProgressTimer = 0f;
                return;
            }

            m_FinalRecoveryNoProgressTimer += sampleDelta;
            if (m_FinalRecoveryNoProgressTimer >= Mathf.Max(5f, finalRecoveryNoProgressDuration) && m_FinalRecoveryCooldownTimer <= 0f)
            {
                LogNavigationRecovery(
                    $"event=watchdog_started, position={dogPosition}, noProgressFor={m_FinalRecoveryNoProgressTimer:F1}s, " +
                    BuildNavigationDiagnosticContext(dogPosition, dogController.HasTarget ? dogController.CurrentTarget : dogPosition));
                StartCoroutine(ReinitializeSimulationEntities());
            }
        }

        private IEnumerator ReinitializeSimulationEntities()
        {
            m_FinalRecoveryInProgress = true;
            if (m_SheepManager == null)
            {
                m_SheepManager = FindFirstObjectByType<SheepManager>();
            }

            if (m_SheepManager == null || !m_HasFieldPolygon || !m_HasFieldBounds)
            {
                Debug.LogError("[Control] Final recovery could not start: SheepManager or validated field boundary is unavailable.", this);
                FinishFinalRecovery(false);
                yield break;
            }

            Vector3 recoveryPosition = GetFencePolygonCenter();
            recoveryPosition.y = dogController.transform.position.y;
            if (TryGetGroundProjectedPoint(recoveryPosition, out Vector3 projectedPosition))
            {
                recoveryPosition = projectedPosition;
            }

            recoveryPosition = MakeReachableDogTarget(dogController.transform.position, recoveryPosition);
            if (!IsExecutableNavigationSegment(recoveryPosition, recoveryPosition))
            {
                Debug.LogError("[Control] Final recovery aborted: no padded-field reset point clears the dog capsule and fence.", this);
                FinishFinalRecovery(false);
                yield break;
            }

            dogController.ResetAt(recoveryPosition);
            m_HasNavigationPath = false;
            m_NavigationPath.Clear();
            m_LastPathPlanTime = float.NegativeInfinity;
            m_RecoveryTargetActive = false;
            m_TransitionPhase = TransitionPhase.Idle;
            m_ArcWaypoints.Clear();
            m_LastClusterCentroid = Vector3.positiveInfinity;
            RenderPlannedPath();
            ClearBoundaryVisuals();
            ClearCandidateAndChosenVisuals();

            m_SheepManager.ReinitializeFlock();
            if (m_FlockAnalysis == null)
            {
                m_FlockAnalysis = FindFirstObjectByType<AutoShepherdFlockAnalysis>();
            }
            if (m_FlockAnalysis != null)
            {
                m_FlockAnalysis.MarkNextSampleAsNewSegment();
            }

            yield return null;
            yield return new WaitForEndOfFrame();

            if (m_EnergyTelemetry == null)
            {
                m_EnergyTelemetry = FindFirstObjectByType<AutoShepherdPlatformEnergyTelemetry>();
            }
            m_EnergyTelemetry?.ResetMovementBaselines();

            bool populationRestored = GatherSheepPositions().Count >= Mathf.Max(1, m_SheepManager.total_sheep);
            FinishFinalRecovery(populationRestored);
            if (populationRestored)
            {
                LogNavigationRecovery($"event=watchdog_completed, dogAndSheepRestored={m_SheepManager.total_sheep}, objectiveAndPresentationPreserved=true");
            }
            else
            {
                Debug.LogError("[Control] Final recovery finished without restoring the configured sheep population.", this);
            }
        }

        private void FinishFinalRecovery(bool succeeded)
        {
            m_FinalRecoveryInProgress = false;
            m_FinalRecoveryCooldownTimer = Mathf.Max(1f, finalRecoveryCooldown);
            m_FinalRecoveryNoProgressTimer = 0f;
            m_HasFinalRecoveryPositionSample = false;
            m_StuckTimer = 0f;
            if (!succeeded)
            {
                m_FinalRecoveryCooldownTimer = Mathf.Min(m_FinalRecoveryCooldownTimer, 5f);
            }
        }

        private void StepControl()
        {
            if (!enablePerformanceDiagnostics)
            {
                StepControlCore();
                return;
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                StepControlCore();
            }
            finally
            {
                m_PerformanceStepTiming.Add((Time.realtimeSinceStartupAsDouble - startedAt) * 1000.0);
            }
        }

        private void StepControlCore()
        {
            m_NavigationDiagnosticStep++;
            m_LastBoundarySearchResult = "not_run";
            m_LastBoundaryCandidateChecks = 0;
            m_LastBoundaryInsetPointRejects = 0;
            m_LastBoundaryOutsidePolygonRejects = 0;
            m_LastBoundaryTooCloseRejects = 0;
            m_LastBoundaryBlockedSegmentRejects = 0;
            m_LastBoundaryObstacleClearanceRejects = 0;
            double visualStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            if (enableDebugVisuals)
            {
                ClearCandidateAndChosenVisuals();
            }
            RecordPerformanceTiming(ref m_PerformanceVisualTiming, visualStartedAt);

            if (dogController == null)
            {
                ClearBoundaryVisuals();
                if (enableDebugLogs && !m_LoggedMissingDogController)
                {
                    m_LoggedMissingDogController = true;
                    Debug.LogWarning("[Control] Step skipped: dogController is null.", this);
                }
                return;
            }

            double geometryStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            bool geometryReady = EnsurePhysicalFenceGeometryCurrent();
            RecordPerformanceTiming(ref m_PerformanceGeometryTiming, geometryStartedAt);
            if (!geometryReady)
            {
                dogController.ClearTarget();
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                return;
            }

            double sheepGatherStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            List<Vector3> sheepPositions = GatherSheepPositions();
            RecordPerformanceTiming(ref m_PerformanceSheepGatherTiming, sheepGatherStartedAt);
            if (sheepPositions.Count == 0)
            {
                ClearBoundaryVisuals();
                dogController.ClearTarget();
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
                {
                    Debug.LogWarning($"[Control] Step skipped: no sheep found with tag '{sheepTag}'.", this);
                    m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
                }
                return;
            }

            if (!m_HasFieldBounds || !m_HasFieldPolygon)
            {
                RefreshFieldBounds();
            }

            if (!m_HasFieldBounds || !m_HasFieldPolygon)
            {
                ClearBoundaryVisuals();
                dogController.ClearTarget();
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                if (enableDebugLogs && !m_LoggedMissingBoundary)
                {
                    m_LoggedMissingBoundary = true;
                    Debug.LogWarning("[Control] Authoritative YAML field boundary unavailable; robot navigation is paused.", this);
                }
                return;
            }

            m_LoggedMissingBoundary = false;

            Vector3 dogPosition = dogController.transform.position;
            UpdateBoundaryFollowProgress(dogPosition);
            Vector3 goalPosition = GetGoalPosition();
            double clusterStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            List<List<Vector3>> clusters = BuildClusters(sheepPositions);
            RecordPerformanceTiming(ref m_PerformanceClusterTiming, clusterStartedAt);
            visualStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            if (enableDebugVisuals)
            {
                RenderBoundaryRings(clusters);
            }
            RecordPerformanceTiming(ref m_PerformanceVisualTiming, visualStartedAt);

            List<Vector3> prioritizedCluster = SelectPriorityCluster(clusters, sheepPositions, goalPosition);
            Vector3 newClusterCentroid = ComputeCentroid(prioritizedCluster);

            // Detect cluster switch and begin transition if needed
            bool clusterSwitched = m_TransitionPhase == TransitionPhase.Idle &&
                !float.IsInfinity(m_LastClusterCentroid.x) &&
                Vector3.Distance(newClusterCentroid, m_LastClusterCentroid) > clusterSwitchDetectionDistance;

            Vector3 target;
            Vector3 centroid;
            float flockRadius;
            float desiredDogDistance;
            List<Vector3> candidatePositions;

            if (clusterSwitched)
            {
                double transitionSetupStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
                BeginClusterTransition(dogPosition, m_LastClusterCentroid, newClusterCentroid, goalPosition);
                RecordPerformanceTiming(ref m_PerformanceTransitionSetupTiming, transitionSetupStartedAt);
            }

            double targetStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
            if (m_TransitionPhase != TransitionPhase.Idle)
            {
                TransitionPhase activePhase = m_TransitionPhase;
                double transitionTargetStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
                target = TickTransition(dogPosition, newClusterCentroid, goalPosition, out centroid, out flockRadius, out desiredDogDistance, out candidatePositions);
                if (enablePerformanceDiagnostics)
                {
                    PerformanceTiming transitionTiming = activePhase == TransitionPhase.Retreating
                        ? m_PerformanceRetreatTargetTiming
                        : m_PerformanceArcTargetTiming;
                    transitionTiming.Add((Time.realtimeSinceStartupAsDouble - transitionTargetStartedAt) * 1000.0);
                    if (activePhase == TransitionPhase.Retreating)
                    {
                        m_PerformanceRetreatTargetTiming = transitionTiming;
                        m_PerformanceRetreatSteps++;
                    }
                    else
                    {
                        m_PerformanceArcTargetTiming = transitionTiming;
                        m_PerformanceArcSteps++;
                    }
                }
            }
            else
            {
                m_LastClusterCentroid = newClusterCentroid;
                target = FindBestDogPosition(prioritizedCluster, dogPosition, goalPosition, out centroid, out flockRadius, out desiredDogDistance, out candidatePositions);
            }
            RecordPerformanceTiming(ref m_PerformanceTargetTiming, targetStartedAt);

            if (m_RecoveryTargetActive)
            {
                if (Vector3.Distance(Planar(dogPosition), Planar(m_RecoveryTarget)) <= Mathf.Max(0.1f, waypointArrivalTolerance))
                {
                    m_RecoveryTargetActive = false;
                    m_HasNavigationPath = false;
                }
                else
                {
                    target = m_RecoveryTarget;
                }
            }

            if (enableDebugVisuals && showOriginalDesiredTargetMarker)
            {
                visualStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
                RenderOriginalDesiredTargetVisual(target);
                RecordPerformanceTiming(ref m_PerformanceVisualTiming, visualStartedAt);
            }
            RecordNavigationTargetGenerated(target);

            TargetSafetyInfo safetyInfo;
            Vector3 safeTarget = MakeReachableDogTarget(dogPosition, target, out safetyInfo);
            if (!safetyInfo.clampedInsideErodedPolygon || !IsInsideErodedFencePolygon(safeTarget))
            {
                m_LastRawShepherdTarget = target;
                m_LastChosenSafeTarget = safeTarget;
                dogController.ClearTarget();
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                LogNoPathDiagnostic(dogPosition, target, "no validated shepherding target");
                return;
            }
            m_LastRawShepherdTarget = target;
            m_LastChosenSafeTarget = safeTarget;

            List<List<Vector3>> routeClusters = m_RecoveryTargetActive ? null : clusters;
            bool routeExecutable = TryGetNavigationWaypoint(dogPosition, safeTarget, routeClusters, newClusterCentroid, out Vector3 navigationWaypoint);
            bool mayRejoinNormalRoute = !m_BoundaryFollowActive ||
                (m_BoundaryFollowProgressMetres >= Mathf.Max(0.5f, minimumBoundaryProgressBeforeRejoin) && routeExecutable);
            if (!routeExecutable || !mayRejoinNormalRoute)
            {
                if (!TryFindBoundaryAlternative(
                        dogPosition,
                        safeTarget,
                        target,
                        newClusterCentroid,
                        out Vector3 boundaryFollowTarget) ||
                    !TryGetNavigationWaypoint(dogPosition, boundaryFollowTarget, routeClusters, newClusterCentroid, out navigationWaypoint))
                {
                    dogController.ClearTarget();
                    LogNoPathDiagnostic(dogPosition, safeTarget,
                        $"no executable direct or boundary-follow route; boundaryActive={m_BoundaryFollowActive}, " +
                        $"boundaryProgress={m_BoundaryFollowProgressMetres:F1}m, rejects={m_BoundaryFallbackAttempts}");
                    return;
                }

                safeTarget = boundaryFollowTarget;
                safetyInfo.correctionReason = $"weighted_boundary_follow(edge={m_BoundaryFollowEdgeIndex},direction={(m_BoundaryFollowDirection < 0 ? "previous" : "next")},rejoinVisible={m_BoundaryFollowCanRejoinGoal})";
                safetyInfo.adjustedForPolygon = true;
                safetyInfo.clampedInsideErodedPolygon = IsInsideErodedFencePolygon(boundaryFollowTarget);
                safetyInfo.distanceToFenceEdge = GetDistanceToFencePolygonEdge(boundaryFollowTarget);
            }
            else
            {
                m_BoundaryFollowActive = false;
                m_BoundaryFollowDirection = 0;
                m_BoundaryFollowEdgeIndex = -1;
                m_BoundaryFollowPhysicalObstacleIndex = -1;
                m_BoundaryFollowOnPhysicalObstacle = false;
                m_HasBoundaryFollowGoal = false;
                m_BoundaryFallbackAttempts = 0;
            }

            if (enableDebugVisuals)
            {
                visualStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
                RenderCandidateVisuals(candidatePositions);
                RecordPerformanceTiming(ref m_PerformanceVisualTiming, visualStartedAt);
            }

            bool commandTargetChanged = !dogController.HasTarget ||
                (Planar(dogController.CurrentTarget) - Planar(navigationWaypoint)).sqrMagnitude > 0.04f;
            if (commandTargetChanged)
            {
                m_LastMovementCommandIssued = false;
            }
            m_LastMovementTargetStopsAtArrival = ShouldStopAtNavigationWaypoint();
            m_LastMovementTargetAccepted = dogController.SetNavigationTarget(
                navigationWaypoint, m_LastMovementTargetStopsAtArrival);
            if (m_LastMovementTargetAccepted)
            {
                m_LastMovementCommandTarget = navigationWaypoint;
                m_NavigationPathAcceptedRealtime = Time.realtimeSinceStartup;
            }
            if (enableDebugVisuals)
            {
                visualStartedAt = enablePerformanceDiagnostics ? Time.realtimeSinceStartupAsDouble : 0d;
                if (dogController.HasTarget)
                {
                    RenderChosenVisual(dogController.CurrentTarget);
                }
                else if (m_ChosenVisual != null)
                {
                    m_ChosenVisual.gameObject.SetActive(false);
                }
                RecordPerformanceTiming(ref m_PerformanceVisualTiming, visualStartedAt);
            }

            if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
            {
                LogRobotTargetDiagnostic(dogPosition, target, safeTarget, safetyInfo);
                m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
            }
        }

        private bool ShouldStopAtNavigationWaypoint()
        {
            return m_NavigationWaypointIsFinal && !m_BoundaryFollowActive;
        }

        private void ClearBoundaryVisuals()
        {
            for (int i = 0; i < m_BoundaryVisuals.Count; i++)
            {
                if (m_BoundaryVisuals[i] != null)
                {
                    m_BoundaryVisuals[i].gameObject.SetActive(false);
                }
            }
        }

        private void ClearCandidateAndChosenVisuals()
        {
            for (int i = 0; i < m_CandidateVisuals.Count; i++)
            {
                if (m_CandidateVisuals[i] != null)
                {
                    m_CandidateVisuals[i].gameObject.SetActive(false);
                }
            }

            if (m_ChosenVisual != null)
            {
                m_ChosenVisual.gameObject.SetActive(false);
            }

            if (m_OriginalDesiredTargetVisual != null)
            {
                m_OriginalDesiredTargetVisual.gameObject.SetActive(false);
            }
        }

        private bool TryGetNavigationWaypoint(Vector3 dogPosition, Vector3 validatedGoal, List<List<Vector3>> clusters, Vector3 intendedClusterCenter, out Vector3 waypoint)
        {
            if (!enablePerformanceDiagnostics)
            {
                return TryGetNavigationWaypointCore(dogPosition, validatedGoal, clusters, intendedClusterCenter, out waypoint);
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                return TryGetNavigationWaypointCore(dogPosition, validatedGoal, clusters, intendedClusterCenter, out waypoint);
            }
            finally
            {
                m_PerformanceRouteTiming.Add((Time.realtimeSinceStartupAsDouble - startedAt) * 1000.0);
            }
        }

        private bool TryGetNavigationWaypointCore(Vector3 dogPosition, Vector3 validatedGoal, List<List<Vector3>> clusters, Vector3 intendedClusterCenter, out Vector3 waypoint)
        {
            m_LastNavigationPlanStatus = "not_evaluated";
            waypoint = dogPosition;
            if (!m_HasFieldPolygon || !IsInsideErodedYamlPolygon(dogPosition) || !IsInsideErodedFencePolygon(validatedGoal))
            {
                m_LastNavigationPlanStatus = "precheck_blocked";
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                return false;
            }

            if (!AutoShepherdPathPlanner.IsClearOfObstacles(dogPosition, m_FenceObstacleFootprints, EffectiveBoundaryPadding))
            {
                if (TryGetFenceEscapeWaypoint(dogPosition, out waypoint))
                {
                    m_LastNavigationPlanStatus = "fence_escape_target";
                    return true;
                }

                m_LastNavigationPlanStatus = "dog_inside_expanded_fence_no_escape";
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                RenderPlannedPath();
                return false;
            }

            if (m_HasNavigationPath &&
                (m_NavigationWaypointIndex >= m_NavigationPath.Count ||
                 !IsCachedRouteSegmentNavigable(dogPosition, m_NavigationPath[Mathf.Clamp(m_NavigationWaypointIndex, 0, m_NavigationPath.Count - 1)])))
            {
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                m_LastNavigationPlanStatus = "cached_path_invalidated";
                m_LastPathPlanTime = float.NegativeInfinity;
                dogController?.SetFlockTraversalMode(false);
                RenderPlannedPath();
            }

            bool allowApproach = clusters != null && m_TransitionPhase == TransitionPhase.Idle &&
                Vector3.Distance(Planar(dogPosition), Planar(validatedGoal)) <= Mathf.Max(4f, sheepAvoidanceClearance * 2f);
            bool goalChanged = !m_HasNavigationPath || Vector3.Distance(Planar(validatedGoal), Planar(m_LastPathGoal)) >= Mathf.Max(0.1f, replanGoalMovementThreshold);
            bool pathExpired = m_HasNavigationPath && Time.time - m_PathCreatedTime >= Mathf.Max(1f, maximumPathAge);
            bool reachedEnd = m_HasNavigationPath && m_NavigationWaypointIndex >= m_NavigationPath.Count;
            bool needsPlan = !m_HasNavigationPath || goalChanged || pathExpired || reachedEnd;

            if (!needsPlan)
            {
                m_LastNavigationPlanStatus = "cached_path_reused";
            }
            else if (!CanAttemptNavigationPlan())
            {
                m_LastNavigationPlanStatus =
                    $"replan_deferred_for_{Mathf.Max(0f, minimumReplanInterval - (Time.time - m_LastPathPlanTime)):F2}s";
                if (IsCachedRouteSegmentNavigable(dogPosition, validatedGoal))
                {
                    waypoint = validatedGoal;
                    waypoint.y = dogPosition.y;
                    m_NavigationWaypointIsFinal = true;
                    m_LastNavigationPlanStatus = "replan_deferred_direct_continuation";
                    return true;
                }
            }
            else
            {
                m_LastNavigationPlanStatus = "planner_attempted";
                m_WorldBoundary.Clear();
                for (int i = 0; i < m_FieldPolygon.Count; i++)
                {
                    m_WorldBoundary.Add(new Vector3(m_FieldPolygon[i].x, dogPosition.y, m_FieldPolygon[i].y));
                }

                float planStartedAt = Time.realtimeSinceStartup;
                float normalTraversalCost = allowApproach ? shepherdingClusterCost : repositioningClusterCost;
                m_NavigationPlanningPending = true;
                bool planned = AutoShepherdPathPlanner.TryPlanWithFlockFallback(
                    m_WorldBoundary,
                    m_FenceObstacleFootprints,
                    EffectiveBoundaryPadding,
                    dogPosition,
                    validatedGoal,
                    clusters,
                    EffectiveBoundaryPadding,
                    navigationCellSize,
                    sheepAvoidanceClearance,
                    normalTraversalCost,
                    reducedFlockTraversalCost,
                    maximumFlockAvoidanceDetour,
                    intendedClusterCenter,
                    allowApproach,
                    allowDirectFlockTraversalFallback,
                    maximumExpandedNavigationNodes,
                    out List<Vector3> plannedPath,
                    out int avoidanceLevel);
                m_NavigationPlanningPending = false;
                bool routeExecutable = planned && plannedPath != null && plannedPath.Count > 0;
                m_LastPlannerAttemptSucceeded = routeExecutable;
                m_LastPlanningFailureReason = routeExecutable
                    ? string.Empty
                    : planned ? "planner returned an empty path" : "weighted planner and fallback returned no route";
                m_LastRawWaypointCount = plannedPath != null ? plannedPath.Count : 0;
                m_LastSmoothedWaypointCount = 0;
                m_LastSmoothingSucceeded = false;
                m_LastPathPlanningDurationMs = (Time.realtimeSinceStartup - planStartedAt) * 1000f;
                if (enablePerformanceDiagnostics)
                {
                    m_PerformancePlanningTiming.Add(m_LastPathPlanningDurationMs);
                    m_PerformancePlannerAttempts++;
                    if (!routeExecutable)
                    {
                        m_PerformancePlannerFailures++;
                    }
                    if (m_TransitionPhase != TransitionPhase.Idle)
                    {
                        m_PerformanceTransitionPlanningTiming.Add(m_LastPathPlanningDurationMs);
                        m_PerformanceTransitionPlannerAttempts++;
                        if (!routeExecutable)
                        {
                            m_PerformanceTransitionPlannerFailures++;
                        }
                    }
                }
                m_LastPathPlanTime = Time.time;
                m_LastNavigationPlanStatus = routeExecutable ? "planner_succeeded" : "planner_failed";
                if (routeExecutable)
                {
                    m_NavigationPath.Clear();
                    bool smoothingRequired = plannedPath.Count >= 3;
                    bool smoothingSucceeded = !smoothingRequired;
                    List<Vector3> smoothedPath = null;
                    string smoothingRejectionReason = string.Empty;
                    if (smoothingRequired)
                    {
                        float smoothingStartedAt = Time.realtimeSinceStartup;
                        smoothingSucceeded = AutoShepherdPathPlanner.TrySmoothPath(
                            plannedPath,
                            m_WorldBoundary,
                            EffectiveBoundaryPadding,
                            m_FenceObstacleFootprints,
                            EffectiveBoundaryPadding,
                            Mathf.Max(0.1f, navigationCellSize * pathSmoothingMaximumDeviationCells),
                            pathSmoothingSamplesPerSegment,
                            out smoothedPath,
                            out smoothingRejectionReason);
                        m_LastPathSmoothingDurationMs = (Time.realtimeSinceStartup - smoothingStartedAt) * 1000f;
                        if (enablePerformanceDiagnostics)
                        {
                            m_PerformanceSmoothingTiming.Add(m_LastPathSmoothingDurationMs);
                            if (m_TransitionPhase != TransitionPhase.Idle)
                            {
                                m_PerformanceTransitionSmoothingTiming.Add(m_LastPathSmoothingDurationMs);
                            }
                        }
                    }
                    m_LastSmoothingSucceeded = smoothingSucceeded;
                    m_LastSmoothedWaypointCount = smoothingRequired && smoothingSucceeded ? smoothedPath.Count : plannedPath.Count;
                    if (smoothingRequired && smoothingSucceeded)
                    {
                        m_NavigationPath.AddRange(smoothedPath);
                    }
                    else
                    {
                        m_NavigationPath.AddRange(plannedPath);
                        if (smoothingRequired && enablePerformanceDiagnostics)
                        {
                            m_PerformanceSmoothingRejections++;
                        }
                        if (smoothingRequired && enableDebugLogs && Time.time >= m_NextPathRejectedDiagnosticTime)
                        {
                            Debug.LogWarning(
                                $"[AutoShepherd][Navigation][PathRejected] reason={smoothingRejectionReason}; retaining valid raw route " +
                                $"(rawWaypoints={m_LastRawWaypointCount}, fallbackWaypoints={m_LastSmoothedWaypointCount}).", this);
                            m_NextPathRejectedDiagnosticTime = Time.time + Mathf.Max(1f, debugLogInterval);
                        }
                    }
                    m_NavigationWaypointIndex = Mathf.Min(1, m_NavigationPath.Count - 1);
                    m_LastPathGoal = validatedGoal;
                    m_PathCreatedTime = Time.time;
                    m_PathFlockAvoidanceLevel = avoidanceLevel;
                    m_HasNavigationPath = m_NavigationPath.Count > 0;
                    dogController?.SetFlockTraversalMode(
                        avoidanceLevel >= 2 && PathTraversesFlock(plannedPath, clusters), flockTraversalSpeedMultiplier);
                    RenderPlannedPath();
                }
            }

            if (!m_HasNavigationPath || m_NavigationPath.Count == 0)
            {
                return false;
            }

            float arrivalTolerance = Mathf.Max(
                Mathf.Max(0.1f, waypointArrivalTolerance),
                dogController != null ? dogController.CloseEnoughDistance + 0.1f : 0f);
            if (m_NavigationWaypointIndex < m_NavigationPath.Count &&
                Vector3.Distance(Planar(dogPosition), Planar(m_NavigationPath[m_NavigationWaypointIndex])) <= arrivalTolerance)
            {
                m_NavigationWaypointIndex++;
            }

            if (m_NavigationWaypointIndex >= m_NavigationPath.Count)
            {
                waypoint = validatedGoal;
                m_NavigationWaypointIsFinal = true;
                m_NavigationPath.Clear();
                m_HasNavigationPath = false;
                RenderPlannedPath();
                return IsCachedRouteSegmentNavigable(dogPosition, waypoint);
            }

            if (navigationLookaheadDistance > 0f)
            {
                while (m_NavigationWaypointIndex + 1 < m_NavigationPath.Count &&
                    Vector3.Distance(Planar(dogPosition), Planar(m_NavigationPath[m_NavigationWaypointIndex + 1])) <= navigationLookaheadDistance &&
                    IsCachedRouteSegmentNavigable(dogPosition, m_NavigationPath[m_NavigationWaypointIndex + 1]))
                {
                    m_NavigationWaypointIndex++;
                }
            }

            waypoint = m_NavigationPath[m_NavigationWaypointIndex];
            waypoint.y = dogPosition.y;
            m_NavigationWaypointIsFinal = m_NavigationWaypointIndex >= m_NavigationPath.Count - 1;
            bool waypointValid = IsCachedRouteSegmentNavigable(dogPosition, waypoint);
            if (!waypointValid)
            {
                m_HasNavigationPath = false;
                m_NavigationPath.Clear();
                dogController?.SetFlockTraversalMode(false);
            }
            RenderPlannedPath();
            return waypointValid;
        }

        private bool TryGetFenceEscapeWaypoint(Vector3 dogPosition, out Vector3 escapeWaypoint)
        {
            escapeWaypoint = dogPosition;
            if (!AutoShepherdPathPlanner.TrySelectNearestValidSample(dogPosition, m_ValidInteriorSamples, out escapeWaypoint))
            {
                return false;
            }

            escapeWaypoint.y = dogPosition.y;
            return Vector3.Distance(Planar(dogPosition), Planar(escapeWaypoint)) > 0.1f &&
                TryValidateMovementTarget(dogPosition, escapeWaypoint, out _);
        }

        private bool CanAttemptNavigationPlan()
        {
            return Time.time - m_LastPathPlanTime >= Mathf.Max(0.1f, minimumReplanInterval);
        }

        private bool IsCachedRouteSegmentNavigable(Vector3 start, Vector3 end)
        {
            if (!IsInsideErodedYamlPolygon(start) || !IsInsideErodedFencePolygon(end)) return false;
            m_WorldBoundary.Clear();
            for (int i = 0; i < m_FieldPolygon.Count; i++)
            {
                m_WorldBoundary.Add(new Vector3(m_FieldPolygon[i].x, start.y, m_FieldPolygon[i].y));
            }
            return AutoShepherdPathPlanner.IsSegmentNavigable(
                start, end, m_WorldBoundary, EffectiveBoundaryPadding, m_FenceObstacleFootprints, EffectiveBoundaryPadding);
        }

        private bool PathTraversesFlock(IList<Vector3> path, IList<List<Vector3>> clusters)
        {
            if (path == null || path.Count == 0 || clusters == null) return false;
            for (int clusterIndex = 0; clusterIndex < clusters.Count; clusterIndex++)
            {
                List<Vector3> cluster = clusters[clusterIndex];
                if (cluster == null || cluster.Count == 0) continue;
                Vector2 center = Vector2.zero;
                for (int i = 0; i < cluster.Count; i++) center += new Vector2(cluster[i].x, cluster[i].z);
                center /= cluster.Count;
                float radius = 0f;
                for (int i = 0; i < cluster.Count; i++)
                {
                    radius = Mathf.Max(radius, Vector2.Distance(center, new Vector2(cluster[i].x, cluster[i].z)));
                }

                float influence = radius + Mathf.Max(0f, sheepAvoidanceClearance);
                for (int pathIndex = 0; pathIndex < path.Count; pathIndex++)
                {
                    Vector2 point = new Vector2(path[pathIndex].x, path[pathIndex].z);
                    if (Vector2.Distance(point, center) <= influence) return true;
                    if (pathIndex > 0)
                    {
                        Vector2 start = new Vector2(path[pathIndex - 1].x, path[pathIndex - 1].z);
                        if (DistancePointToSegment(center, start, point) <= influence) return true;
                    }
                }
            }
            return false;
        }

        private void UpdateBoundaryFollowProgress(Vector3 dogPosition)
        {
            if (!m_BoundaryFollowActive)
            {
                return;
            }

            float movedDistance = Vector3.Distance(Planar(dogPosition), Planar(m_BoundaryFollowLastProgressPosition));
            if (movedDistance >= Mathf.Max(0.1f, stoppedMoveDistanceThreshold))
            {
                m_BoundaryFollowProgressMetres += movedDistance;
                m_BoundaryFollowLastProgressPosition = dogPosition;
                m_BoundaryFallbackAttempts = 0;
            }
        }

        private bool IsExecutableNavigationSegment(Vector3 start, Vector3 end)
        {
            if (!IsInsideErodedYamlPolygon(start) || !IsInsideErodedFencePolygon(end))
            {
                return false;
            }

            if (!AutoShepherdPathPlanner.IsClearOfObstacles(start, m_FenceObstacleFootprints, EffectiveBoundaryPadding))
            {
                return TryValidateMovementTarget(start, end, out _);
            }

            m_WorldBoundary.Clear();
            for (int i = 0; i < m_FieldPolygon.Count; i++)
            {
                m_WorldBoundary.Add(new Vector3(m_FieldPolygon[i].x, start.y, m_FieldPolygon[i].y));
            }

            bool hasCachedFenceColliders = m_FenceColliderMaskInitialized && m_PhysicalFenceColliders.Count > 0;
            return AutoShepherdPathPlanner.IsSegmentNavigable(
                start, end, m_WorldBoundary, EffectiveBoundaryPadding, m_FenceObstacleFootprints, EffectiveBoundaryPadding) &&
                (hasCachedFenceColliders || !TryGetFencePathHit(start, end, out _)) && IsRobotCapsulePathClear(start, end);
        }

        private bool IsRobotCapsulePathClear(Vector3 start, Vector3 end)
        {
            if (dogController == null)
            {
                return true;
            }

            CharacterController characterController = dogController.GetComponent<CharacterController>();
            if (characterController == null || !characterController.enabled)
            {
                return false;
            }

            if (m_FenceColliderMaskInitialized && m_PhysicalFenceColliders.Count > 0)
            {
                int dogLayer = dogController.gameObject.layer;
                for (int i = 0; i < m_PhysicalFenceColliders.Count; i++)
                {
                    Collider fenceCollider = m_PhysicalFenceColliders[i];
                    if (fenceCollider == null || !fenceCollider.enabled || !fenceCollider.gameObject.activeInHierarchy || fenceCollider.isTrigger)
                    {
                        continue;
                    }
                    if (fenceCollider.gameObject.layer == 2 || Physics.GetIgnoreLayerCollision(dogLayer, fenceCollider.gameObject.layer))
                    {
                        continue;
                    }
                    if (Physics.ComputePenetration(
                        characterController, end, characterController.transform.rotation,
                        fenceCollider, fenceCollider.transform.position, fenceCollider.transform.rotation,
                        out _, out _))
                    {
                        return false;
                    }
                }
                return true;
            }

            Vector3 scale = characterController.transform.lossyScale;
            float horizontalScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float verticalScale = Mathf.Abs(scale.y);
            float radius = (characterController.radius + characterController.skinWidth) * horizontalScale;
            float height = Mathf.Max(characterController.height * verticalScale, radius * 2f);
            Vector3 scaledCenter = Vector3.Scale(characterController.center, scale);
            Vector3 startCenter = start + characterController.transform.rotation * scaledCenter;
            Vector3 endCenter = end + characterController.transform.rotation * scaledCenter;
            float capsuleHalfSegment = Mathf.Max(0f, height * 0.5f - radius);
            Vector3 startBottom = startCenter - Vector3.up * capsuleHalfSegment;
            Vector3 startTop = startCenter + Vector3.up * capsuleHalfSegment;
            Vector3 endBottom = endCenter - Vector3.up * capsuleHalfSegment;
            Vector3 endTop = endCenter + Vector3.up * capsuleHalfSegment;

            int startOverlapCount = Physics.OverlapCapsuleNonAlloc(
                startBottom, startTop, radius, m_RobotCapsuleOverlaps, GetFenceColliderLayerMask(), QueryTriggerInteraction.Ignore);
            if (startOverlapCount >= m_RobotCapsuleOverlaps.Length) return false;
            bool startsOverlappingFence = false;
            for (int i = 0; i < startOverlapCount; i++)
            {
                if (IsFenceCollider(m_RobotCapsuleOverlaps[i]))
                {
                    startsOverlappingFence = true;
                    break;
                }
            }

            int overlapCount = Physics.OverlapCapsuleNonAlloc(
                endBottom, endTop, radius, m_RobotCapsuleOverlaps, GetFenceColliderLayerMask(), QueryTriggerInteraction.Ignore);
            if (overlapCount >= m_RobotCapsuleOverlaps.Length) return false;
            for (int i = 0; i < overlapCount; i++)
            {
                if (IsFenceCollider(m_RobotCapsuleOverlaps[i]))
                {
                    return false;
                }
            }

            Vector3 displacement = end - start;
            float distance = displacement.magnitude;
            if (distance <= 0.0001f)
            {
                return true;
            }

            int hitCount = Physics.CapsuleCastNonAlloc(
                startBottom, startTop, radius, displacement / distance, m_RobotCapsuleHits,
                distance, GetFenceColliderLayerMask(), QueryTriggerInteraction.Ignore);
            if (hitCount >= m_RobotCapsuleHits.Length) return false;
            for (int i = 0; i < hitCount; i++)
            {
                if (IsFenceCollider(m_RobotCapsuleHits[i].collider))
                {
                    if (startsOverlappingFence && m_RobotCapsuleHits[i].distance <= 0.001f)
                    {
                        continue;
                    }
                    return false;
                }
            }

            return true;
        }

        private int GetFenceColliderLayerMask()
        {
            if (m_FenceColliderMaskInitialized)
            {
                return m_FenceColliderLayerMask;
            }

            return BuildFenceColliderLayerMask(true);
        }

        private int BuildFenceColliderLayerMask(bool allowFallback)
        {
            int mask = 0;
            int dogLayer = dogController != null ? dogController.gameObject.layer : 0;
            for (int i = 0; i < m_PhysicalFenceColliders.Count; i++)
            {
                Collider collider = m_PhysicalFenceColliders[i];
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                int layer = collider.gameObject.layer;
                if (layer != 2 && !Physics.GetIgnoreLayerCollision(dogLayer, layer)) mask |= 1 << layer;
            }
            if (mask == 0 && allowFallback)
            {
                mask = Physics.DefaultRaycastLayers;
                for (int layer = 0; layer < 32; layer++)
                {
                    if (Physics.GetIgnoreLayerCollision(dogLayer, layer)) mask &= ~(1 << layer);
                }
            }
            return mask;
        }

        private void UpdateRobotStuckRecovery()
        {
            if (dogController == null || !dogController.gameObject.activeInHierarchy)
            {
                return;
            }

            m_RecoveryCooldownTimer = Mathf.Max(0f, m_RecoveryCooldownTimer - Time.deltaTime);
            m_StuckSampleTimer += Time.deltaTime;
            if (m_StuckSampleTimer < Mathf.Max(0.1f, stuckSampleInterval))
            {
                return;
            }

            float sampleDelta = m_StuckSampleTimer;
            m_StuckSampleTimer = 0f;
            Vector3 position = dogController.transform.position;
            if (!m_HasProgressSample)
            {
                m_LastProgressPosition = position;
                m_HasProgressSample = true;
                m_LastSuccessfulMovementTime = Time.time;
                return;
            }

            float movedDistance = Vector3.Distance(Planar(position), Planar(m_LastProgressPosition));
            m_LastProgressPosition = position;
            m_LastMeasuredMovementSpeed = movedDistance / Mathf.Max(0.0001f, sampleDelta);
            if (movedDistance > Mathf.Max(0.01f, stoppedMoveDistanceThreshold))
            {
                m_LastSuccessfulMovementTime = Time.time;
            }
            bool stillHasMeaningfulTarget = dogController.HasTarget &&
                Vector3.Distance(Planar(position), Planar(dogController.CurrentTarget)) > Mathf.Max(0.5f, stoppedTargetDistanceThreshold);

            if (!stillHasMeaningfulTarget || movedDistance > Mathf.Max(0.001f, stoppedMoveDistanceThreshold))
            {
                m_StuckTimer = 0f;
                return;
            }

            m_StuckTimer += sampleDelta;
            if (m_StuckTimer >= Mathf.Max(0.5f, stuckRecoveryDuration) && m_RecoveryCooldownTimer <= 0f)
            {
                if (TryFindRecoveryTarget(position, out Vector3 recoveryTarget))
                {
                    Vector3 validatedRecoveryTarget = MakeReachableDogTarget(position, recoveryTarget);
                    if (!IsInsideErodedFencePolygon(validatedRecoveryTarget))
                    {
                        dogController.ClearTarget();
                        LogNavigationRecovery(
                            $"event=stuck_recovery_rejected, reason=no padded-interior target, " +
                            BuildNavigationDiagnosticContext(position, recoveryTarget));
                        return;
                    }

                    m_RecoveryTarget = validatedRecoveryTarget;
                    m_RecoveryTargetActive = true;
                    m_HasNavigationPath = false;
                    m_NavigationPath.Clear();
                    RenderPlannedPath();
                    m_LastPathPlanTime = float.NegativeInfinity;
                    m_RecoveryCooldownTimer = Mathf.Max(0.5f, recoveryCooldown);
                    m_StuckTimer = 0f;
                    LogNavigationRecovery(
                        $"event=stuck_recovery_selected, requestedTarget={recoveryTarget}, " +
                        BuildNavigationDiagnosticContext(position, recoveryTarget));
                }
                else
                {
                    LogNavigationRecovery(
                        $"event=stuck_recovery_no_target, position={position}, stuckFor={m_StuckTimer:F1}s, " +
                        BuildNavigationDiagnosticContext(position, dogController.CurrentTarget));
                    m_RecoveryCooldownTimer = Mathf.Max(0.5f, recoveryCooldown);
                }
            }
        }

        private bool TryFindRecoveryTarget(Vector3 dogPosition, out Vector3 recoveryTarget)
        {
            recoveryTarget = dogPosition;
            if (!m_HasFieldPolygon || !m_HasFieldBounds)
            {
                return false;
            }

            Vector3 center = m_HasFieldPolygon ? GetFencePolygonCenter() : (m_HasFieldBounds ? m_FieldBounds.center : dogPosition);
            Vector3 towardCenter = center - dogPosition;
            towardCenter.y = 0f;
            if (towardCenter.sqrMagnitude < 0.0001f)
            {
                towardCenter = Vector3.forward;
            }
            towardCenter.Normalize();

            Vector3[] directions =
            {
                towardCenter,
                Quaternion.Euler(0f, 45f, 0f) * towardCenter,
                Quaternion.Euler(0f, -45f, 0f) * towardCenter,
                Quaternion.Euler(0f, 90f, 0f) * towardCenter,
                Quaternion.Euler(0f, -90f, 0f) * towardCenter
            };

            for (int i = 0; i < directions.Length; i++)
            {
                Vector3 candidate = dogPosition + directions[i] * Mathf.Max(0.5f, recoveryDistance);
                candidate.y = dogPosition.y;
                candidate = MoveTargetInsideErodedFencePolygon(dogPosition, ClampToField(candidate));
                candidate.y = dogPosition.y;
                if (!IsInsideErodedFencePolygon(candidate) || TryGetFencePathHit(dogPosition, candidate, out _))
                {
                    continue;
                }

                if (Vector3.Distance(Planar(dogPosition), Planar(candidate)) >= 0.5f)
                {
                    recoveryTarget = candidate;
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Planar(Vector3 point)
        {
            point.y = 0f;
            return point;
        }

        private void BeginClusterTransition(Vector3 dogPos, Vector3 oldCentroid, Vector3 newCentroid, Vector3 goalPosition)
        {
            Vector3 previousTarget = dogController != null && dogController.HasTarget
                ? dogController.CurrentTarget
                : dogPos;
            Vector3 previousDirection = Planar(previousTarget - dogPos).normalized;
            m_ArcWaypoints.Clear();

            // Retreat point: behind the old cluster away from the new cluster
            Vector3 awayFromNew = (oldCentroid - newCentroid);
            awayFromNew.y = 0f;
            if (awayFromNew.sqrMagnitude < 0.0001f) awayFromNew = Vector3.forward;
            awayFromNew.Normalize();

            Vector3 retreatPoint = MakeReachableDogTarget(dogPos, oldCentroid + awayFromNew * retreatDistance);
            retreatPoint.y = 0f;
            m_TransitionTarget = retreatPoint;
            m_TransitionPhase = TransitionPhase.Retreating;
            Vector3 retreatDirection = Planar(retreatPoint - dogPos).normalized;
            float directionDot = previousDirection.sqrMagnitude > 0.0001f && retreatDirection.sqrMagnitude > 0.0001f
                ? Vector3.Dot(previousDirection, retreatDirection)
                : 0f;
            if (enablePerformanceDiagnostics)
            {
                m_PerformanceTransitionStarts++;
                if (directionDot < -0.5f)
                {
                    m_PerformanceTransitionReversals++;
                }
            }

            // Build arc waypoints from retreat point around to behind the new cluster
            Vector3 toNewFromDog = (newCentroid - retreatPoint);
            toNewFromDog.y = 0f;
            if (toNewFromDog.sqrMagnitude < 0.0001f) toNewFromDog = Vector3.forward;
            toNewFromDog.Normalize();

            Vector3 goalDir = (goalPosition - newCentroid);
            goalDir.y = 0f;
            if (goalDir.sqrMagnitude < 0.0001f) goalDir = -toNewFromDog;
            goalDir.Normalize();

            float startAngle = Mathf.Atan2((retreatPoint - newCentroid).z, (retreatPoint - newCentroid).x);
            float endAngle = Mathf.Atan2(-goalDir.z, -goalDir.x);

            // Choose shortest arc direction
            float delta = Mathf.DeltaAngle(startAngle * Mathf.Rad2Deg, endAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            int steps = Mathf.Max(2, arcSteps);
            Vector3 waypointOrigin = retreatPoint;

            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                float angle = startAngle + delta * t;
                Vector3 arcPoint = newCentroid + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * arcRadius;
                arcPoint = MakeReachableDogTarget(waypointOrigin, arcPoint);
                arcPoint.y = 0f;
                m_ArcWaypoints.Enqueue(arcPoint);
                waypointOrigin = arcPoint;
            }

            LogRobotEvent(
                $"Cluster switch transition started. phase={m_TransitionPhase}, oldCentroid={oldCentroid}, newCentroid={newCentroid}, " +
                $"previousTarget={previousTarget}, target={m_TransitionTarget}, " +
                $"targetDistance={Vector3.Distance(Planar(dogPos), Planar(m_TransitionTarget)):F2}m, directionDot={directionDot:F2}, " +
                $"arcWaypoints={m_ArcWaypoints.Count}");
        }

        private Vector3 TickTransition(Vector3 dogPos, Vector3 newCentroid, Vector3 goalPosition, out Vector3 centroid, out float flockRadius, out float desiredDogDistance, out List<Vector3> candidatePositions)
        {
            centroid = newCentroid;
            flockRadius = arcRadius;
            desiredDogDistance = dogRadius;
            candidatePositions = new List<Vector3>();

            float reached = Mathf.Max(0.1f, transitionWaypointReachedRadius);

            if (m_TransitionPhase == TransitionPhase.Retreating)
            {
                if (Vector3.Distance(dogPos, m_TransitionTarget) <= reached)
                {
                    if (m_ArcWaypoints.Count > 0)
                    {
                        m_TransitionTarget = m_ArcWaypoints.Dequeue();
                        m_TransitionPhase = TransitionPhase.Arcing;
                    }
                    else
                    {
                        m_TransitionPhase = TransitionPhase.Idle;
                        m_LastClusterCentroid = newCentroid;
                    }
                }
            }
            else if (m_TransitionPhase == TransitionPhase.Arcing)
            {
                if (Vector3.Distance(dogPos, m_TransitionTarget) <= reached)
                {
                    if (m_ArcWaypoints.Count > 0)
                    {
                        m_TransitionTarget = m_ArcWaypoints.Dequeue();
                    }
                    else
                    {
                        m_TransitionPhase = TransitionPhase.Idle;
                        m_LastClusterCentroid = newCentroid;
                    }
                }
            }

            return m_TransitionTarget;
        }

        private void LogRobotTargetDiagnostic(Vector3 dogPosition, Vector3 rawTarget, Vector3 safeTarget, TargetSafetyInfo safetyInfo)
        {
            if (!enableDebugLogs)
            {
                return;
            }

            bool hasMovementTarget = dogController != null && dogController.HasTarget;
            Vector3 movementTarget = hasMovementTarget ? dogController.CurrentTarget : safeTarget;
            float targetDistance = Vector3.Distance(Planar(dogPosition), Planar(movementTarget));
            float movedDistance = 0f;
            float elapsed = m_LastDiagnosticTime > 0f ? Mathf.Max(0.0001f, Time.time - m_LastDiagnosticTime) : 0f;

            if (m_HasLastDogPosition)
            {
                movedDistance = Vector3.Distance(Planar(m_LastDogPosition), Planar(dogPosition));
            }

            bool nearTarget = targetDistance <= Mathf.Max(0.1f, stoppedTargetDistanceThreshold);
            bool barelyMoved = m_HasLastDogPosition && movedDistance <= Mathf.Max(0.001f, stoppedMoveDistanceThreshold);

            if (hasMovementTarget && !nearTarget && barelyMoved)
            {
                m_RobotStoppedTimer += elapsed > 0f ? elapsed : Mathf.Max(0.1f, debugLogInterval);
            }
            else
            {
                m_RobotStoppedTimer = 0f;
            }

            bool likelyStopped = hasMovementTarget && m_RobotStoppedTimer >= Mathf.Max(0.1f, stoppedDurationBeforeLog);
            string state = !hasMovementTarget ? "NO_ACTIVE_COMMAND" : likelyStopped ? "STOPPED_SUSPECTED" : nearTarget ? "NEAR_WAYPOINT" : "MOVING";
            bool stateChanged = !string.Equals(state, m_LastRobotDiagnosticState, System.StringComparison.Ordinal);
            bool persistentNoProgressDue = likelyStopped && Time.time >= m_NextNoProgressDiagnosticTime;
            string boundsState = safetyInfo.hadFieldBounds ? "bounds=ok" : "bounds=unavailable";
            string polygonState = !safetyInfo.hadFencePolygon
                ? "polygon=unavailable"
                : $"vertices={m_FieldPolygon.Count}, padding={EffectiveBoundaryPadding:F2}m, polygonRaw={(safetyInfo.rawInsideErodedPolygon ? "ok" : "reject")}, polygonSafe={(safetyInfo.clampedInsideErodedPolygon ? "ok" : "reject")}, edgeDist={safetyInfo.distanceToFenceEdge:F2}m, waypoints={m_NavigationPath.Count}";
            bool targetChanged = Vector3.Distance(rawTarget, safeTarget) > 0.05f;
            string correction = targetChanged || safetyInfo.fenceBlockedPath || safetyInfo.adjustedForPolygon
                ? $"correction={safetyInfo.correctionReason}, raw={rawTarget}, safe={safeTarget}"
                : "correction=none";
            string movementRejectReason = "no active movement target";
            bool movementSegmentValidated = false;
            if (hasMovementTarget)
            {
                movementSegmentValidated = TryValidateMovementTarget(dogPosition, dogController.CurrentTarget, out movementRejectReason);
            }
            string boundaryState = m_BoundaryFollowActive
                ? $"boundary=active, physicalFollow={m_BoundaryFollowOnPhysicalObstacle}, obstacleIndex={m_BoundaryFollowPhysicalObstacleIndex}, side={GetBoundarySideLabel(dogPosition)}, cluster={m_BoundaryFollowGoal}, edge={m_BoundaryFollowEdgeIndex}, edgeT={m_BoundaryFollowEdgeT:F2}, obstacleHit={m_BoundaryObstructingPoint}, obstacleSegment={m_BoundaryObstructingSegmentStart}->{m_BoundaryObstructingSegmentEnd}, waypoint={(dogController != null && dogController.HasTarget ? dogController.CurrentTarget : m_BoundaryFollowWaypoint)}, fenceDistance={GetDistanceToFencePolygonEdge(dogPosition):F2}m, advanced={m_BoundaryFollowProgressMetres:F2}m, routeRemaining={Mathf.Max(0, m_NavigationPath.Count - m_NavigationWaypointIndex)}, segmentValidated={movementSegmentValidated}, rejected={(movementSegmentValidated ? "none" : movementRejectReason)}"
                : $"boundary=inactive, movementTarget={(dogController != null && dogController.HasTarget ? dogController.CurrentTarget.ToString() : "none")}, segmentValidated={movementSegmentValidated}";

            if (stateChanged || persistentNoProgressDue)
            {
                string prefix = likelyStopped
                    ? "[AutoShepherd][Navigation][NoProgress]"
                    : "[AutoShepherd][Navigation][State]";
                Debug.Log(
                    $"{prefix} step={m_NavigationDiagnosticStep}, frame={Time.frameCount}, simTime={Time.time:F2}s, " +
                    $"state={state}, position={dogPosition}, heading={dogController.transform.forward}, " +
                    $"measuredSpeed={m_LastMeasuredMovementSpeed:F3}m/s, statePhase={m_TransitionPhase}, " +
                    $"originalDesired={rawTarget}, safeTarget={safeTarget}, markerPosition=" +
                    $"{(m_OriginalDesiredTargetVisual != null ? m_OriginalDesiredTargetVisual.position.ToString() : "none")}, " +
                    $"targetDistance={targetDistance:F2}m, lastMovementAge={Mathf.Max(0f, Time.time - m_LastSuccessfulMovementTime):F2}s, " +
                    $"{boundsState}, {polygonState}, pathFenceHit={safetyInfo.fenceBlockedPath}, {boundaryState}, " +
                    $"plannerPending={m_NavigationPlanningPending}(synchronous), plannerSucceeded={m_LastPlannerAttemptSucceeded}, " +
                    $"planFailure='{m_LastPlanningFailureReason}', rawWaypoints={m_LastRawWaypointCount}, " +
                    $"smoothedWaypoints={m_LastSmoothedWaypointCount}, smoothingSucceeded={m_LastSmoothingSucceeded}, " +
                    $"activeWaypoint={GetActiveWaypoint()}, waypointDistance={GetActiveWaypointDistance(dogPosition):F2}m, " +
                    $"targetValid={movementSegmentValidated}, movementCommandAccepted={m_LastMovementTargetAccepted}, " +
                    $"stopAtTarget={m_LastMovementTargetStopsAtArrival}, " +
                    $"movementCommandIssuedForActiveTarget={(hasMovementTarget && m_LastMovementCommandIssued)}, commandTarget={m_LastMovementCommandTarget}, " +
                    $"lastReject={movementRejectReason}, boundaryFollow={m_BoundaryFollowActive}, " +
                    $"recoveryActive={m_RecoveryTargetActive}, recoveryTarget={m_RecoveryTarget}, " +
                    $"recoveryStuckFor={m_StuckTimer:F2}s, recoveryCooldown={m_RecoveryCooldownTimer:F2}s, " +
                    $"{BuildDogMovementDiagnosticContext()}, " +
                    $"{BuildNearestFenceDiagnostic(dogPosition)}, {correction}.", this);
                m_LastRobotDiagnosticState = state;
            }
            if (likelyStopped)
            {
                m_NextNoProgressDiagnosticTime = Time.time + Mathf.Max(1f, noProgressDiagnosticInterval);
            }

            m_LastDogPosition = dogPosition;
            m_HasLastDogPosition = true;
            m_LastDiagnosticTime = Time.time;
        }

        private string GetBoundarySideLabel(Vector3 dogPosition)
        {
            IList<Vector2> followPolygon = m_BoundaryFollowOnPhysicalObstacle &&
                m_BoundaryFollowPhysicalObstacleIndex >= 0 && m_BoundaryFollowPhysicalObstacleIndex < m_FenceObstacleFootprints.Count
                ? m_FenceObstacleFootprints[m_BoundaryFollowPhysicalObstacleIndex]
                : m_FieldPolygon;
            if (m_BoundaryFollowEdgeIndex < 0 || m_BoundaryFollowEdgeIndex >= followPolygon.Count)
            {
                return m_BoundaryFollowDirection < 0 ? "previous" : "next";
            }

            Vector2 first = followPolygon[m_BoundaryFollowEdgeIndex];
            Vector2 second = followPolygon[(m_BoundaryFollowEdgeIndex + 1) % followPolygon.Count];
            Vector2 edge = (second - first).normalized * m_BoundaryFollowDirection;
            Vector3 tangent = new Vector3(edge.x, 0f, edge.y);
            Vector3 toCluster = Planar(m_BoundaryFollowGoal - dogPosition);
            if (toCluster.sqrMagnitude < 0.0001f || tangent.sqrMagnitude < 0.0001f)
            {
                return m_BoundaryFollowDirection < 0 ? "previous" : "next";
            }

            return Vector3.SignedAngle(toCluster, tangent, Vector3.up) >= 0f ? "right" : "left";
        }

        private void LogRobotEvent(string message)
        {
            if (enableDebugLogs)
            {
                Debug.Log($"[AutoShepherd][Navigation][Event] {message}", this);
            }
        }

        private void LogNavigationRecovery(string message)
        {
            if (enableDebugLogs)
            {
                Debug.Log($"[AutoShepherd][Navigation][Recovery] {message}", this);
            }
        }

        private void RecordPerformanceTiming(ref PerformanceTiming timing, double startedAt)
        {
            if (enablePerformanceDiagnostics)
            {
                timing.Add((Time.realtimeSinceStartupAsDouble - startedAt) * 1000.0);
            }
        }

        private void EmitPerformanceDiagnosticsIfDue()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < m_NextPerformanceDiagnosticTime)
            {
                return;
            }

            float interval = Mathf.Max(1f, performanceDiagnosticsInterval);
            Debug.Log(
                $"[AutoShepherd][Performance] window={interval:F1}s, " +
                $"frame_ms[{m_PerformanceFrameTiming.Summary}], step_ms[{m_PerformanceStepTiming.Summary}], " +
                $"geometry_ms[{m_PerformanceGeometryTiming.Summary}], sheep_gather_ms[{m_PerformanceSheepGatherTiming.Summary}], " +
                $"clusters_ms[{m_PerformanceClusterTiming.Summary}], target_ms[{m_PerformanceTargetTiming.Summary}], " +
                $"route_ms[{m_PerformanceRouteTiming.Summary}], visuals_ms[{m_PerformanceVisualTiming.Summary}], " +
                $"planner_ms[{m_PerformancePlanningTiming.Summary}], smoothing_ms[{m_PerformanceSmoothingTiming.Summary}], " +
                $"retreat_target_ms[{m_PerformanceRetreatTargetTiming.Summary}], arc_target_ms[{m_PerformanceArcTargetTiming.Summary}], " +
                $"transition_setup_ms[{m_PerformanceTransitionSetupTiming.Summary}], " +
                $"transition_planner_ms[{m_PerformanceTransitionPlanningTiming.Summary}], " +
                $"transition_smoothing_ms[{m_PerformanceTransitionSmoothingTiming.Summary}], " +
                $"boundary_search_ms[{m_PerformanceBoundarySearchTiming.Summary}], " +
                $"transitionStarts={m_PerformanceTransitionStarts},directionReversals={m_PerformanceTransitionReversals}, " +
                $"retreatSteps={m_PerformanceRetreatSteps},arcSteps={m_PerformanceArcSteps}, " +
                $"plannerAttempts={m_PerformancePlannerAttempts},plannerFailures={m_PerformancePlannerFailures}, " +
                $"transitionPlannerAttempts={m_PerformanceTransitionPlannerAttempts}, " +
                $"transitionPlannerFailures={m_PerformanceTransitionPlannerFailures},smoothingRejections={m_PerformanceSmoothingRejections}, " +
                $"boundarySearches={m_PerformanceBoundarySearches},boundarySearchFailures={m_PerformanceBoundarySearchFailures}, " +
                $"boundaryCandidateChecks={m_PerformanceBoundaryCandidateChecks},noPathEvents={m_PerformanceNoPathEvents}, " +
                $"components[{AutoShepherdLoopDiagnostics.ConsumeSummary()}].", this);

            m_PerformanceFrameTiming = default;
            m_PerformanceStepTiming = default;
            m_PerformanceGeometryTiming = default;
            m_PerformanceSheepGatherTiming = default;
            m_PerformanceClusterTiming = default;
            m_PerformanceTargetTiming = default;
            m_PerformanceRouteTiming = default;
            m_PerformanceVisualTiming = default;
            m_PerformancePlanningTiming = default;
            m_PerformanceSmoothingTiming = default;
            m_PerformanceRetreatTargetTiming = default;
            m_PerformanceArcTargetTiming = default;
            m_PerformanceTransitionSetupTiming = default;
            m_PerformanceTransitionPlanningTiming = default;
            m_PerformanceTransitionSmoothingTiming = default;
            m_PerformanceBoundarySearchTiming = default;
            m_PerformanceTransitionStarts = 0;
            m_PerformanceTransitionReversals = 0;
            m_PerformanceRetreatSteps = 0;
            m_PerformanceArcSteps = 0;
            m_PerformancePlannerAttempts = 0;
            m_PerformancePlannerFailures = 0;
            m_PerformanceTransitionPlannerAttempts = 0;
            m_PerformanceTransitionPlannerFailures = 0;
            m_PerformanceSmoothingRejections = 0;
            m_PerformanceBoundarySearches = 0;
            m_PerformanceBoundarySearchFailures = 0;
            m_PerformanceBoundaryCandidateChecks = 0;
            m_PerformanceNoPathEvents = 0;
            m_NextPerformanceDiagnosticTime = now + interval;
        }

        private string BuildNavigationDiagnosticContext(Vector3 requestedStart, Vector3 requestedTarget)
        {
            string activeTarget = dogController != null && dogController.HasTarget
                ? dogController.CurrentTarget.ToString()
                : "none";
            string activeWaypoint = m_NavigationWaypointIndex >= 0 && m_NavigationWaypointIndex < m_NavigationPath.Count
                ? m_NavigationPath[m_NavigationWaypointIndex].ToString()
                : "none";
            string collider = "none";
            if (TryGetFencePathHit(requestedStart, requestedTarget, out RaycastHit hit) && hit.collider != null)
            {
                collider = $"{hit.collider.name}(tag={hit.collider.tag},distance={hit.distance:F2}m,point={hit.point})";
            }

            return $"step={m_NavigationDiagnosticStep}, frame={Time.frameCount}, simTime={Time.time:F2}s, " +
                $"requestedFrom={requestedStart}, requestedTarget={requestedTarget}, activeTarget={activeTarget}, " +
                $"waypoint={activeWaypoint}, waypointIndex={m_NavigationWaypointIndex}, pathCount={m_NavigationPath.Count}, " +
                $"plannerPending={m_NavigationPlanningPending}(synchronous), plannerSucceeded={m_LastPlannerAttemptSucceeded}, " +
                $"planStatus='{m_LastNavigationPlanStatus}', planFailure='{m_LastPlanningFailureReason}', " +
                $"boundarySearch={m_LastBoundarySearchResult}, boundaryCandidates={m_LastBoundaryCandidateChecks}, " +
                $"boundaryRejects[inset={m_LastBoundaryInsetPointRejects},outside={m_LastBoundaryOutsidePolygonRejects}, " +
                $"obstacleClearance={m_LastBoundaryObstacleClearanceRejects},tooClose={m_LastBoundaryTooCloseRejects}, " +
                $"blockedSegment={m_LastBoundaryBlockedSegmentRejects}], " +
                $"physicalBoundarySearch={m_LastPhysicalBoundarySearchResult}, physicalCandidates={m_LastPhysicalBoundaryCandidateChecks}, " +
                $"physicalRejects[inset={m_LastPhysicalBoundaryInsetPointRejects},outside={m_LastPhysicalBoundaryOutsidePolygonRejects}, " +
                $"obstacleClearance={m_LastPhysicalBoundaryObstacleClearanceRejects},tooClose={m_LastPhysicalBoundaryTooCloseRejects}, " +
                $"blockedSegment={m_LastPhysicalBoundaryBlockedSegmentRejects}], " +
                $"lastMovementReject='{m_LastMovementRejectReason}', " +
                $"lastRejectedSegment={m_LastRejectedMovementStart}->{m_LastRejectedMovementTarget}, " +
                $"phase={m_TransitionPhase}, rawWaypoints={m_LastRawWaypointCount}, " +
                $"smoothedWaypoints={m_LastSmoothedWaypointCount}, fenceCollider={collider}, recoveryActive={m_RecoveryTargetActive}, recoveryTarget=" +
                $"{(m_RecoveryTargetActive ? m_RecoveryTarget.ToString() : "none")}, {BuildDogMovementDiagnosticContext()}";
        }

        private string BuildDogMovementDiagnosticContext()
        {
            if (dogController == null)
            {
                return "dogController=missing";
            }

            CreatureMover mover = dogController.GetComponent<CreatureMover>();
            CharacterController characterController = dogController.GetComponent<CharacterController>();
            string moverState = mover == null
                ? "missing"
                : $"axis={mover.Axis}, target={mover.Target}, run={mover.IsRun}, speedMultiplier={mover.SpeedMultiplier:F2}";
            string collisionState = characterController == null
                ? "missing"
                : $"enabled={characterController.enabled}, grounded={characterController.isGrounded}, " +
                    $"collisionFlags={characterController.collisionFlags}, velocity={characterController.velocity}";
            return $"dogHasTarget={dogController.HasTarget}, dogTarget={(dogController.HasTarget ? dogController.CurrentTarget.ToString() : "none")}, " +
                $"mover[{moverState}], characterController[{collisionState}]";
        }

        private void LogNoPathDiagnostic(Vector3 requestedStart, Vector3 requestedTarget, string reason)
        {
            if (enablePerformanceDiagnostics)
            {
                m_PerformanceNoPathEvents++;
            }
            if (!enableDebugLogs || Time.time < m_NextNoPathDiagnosticTime)
            {
                return;
            }

            m_NextNoPathDiagnosticTime = Time.time + Mathf.Max(1f, minimumReplanInterval);
            Debug.LogWarning(
                $"[AutoShepherd][Navigation][NoPath] reason={reason}, {BuildNavigationDiagnosticContext(requestedStart, requestedTarget)}", this);
        }

        private Vector3 GetActiveWaypoint()
        {
            return m_NavigationWaypointIndex >= 0 && m_NavigationWaypointIndex < m_NavigationPath.Count
                ? m_NavigationPath[m_NavigationWaypointIndex]
                : Vector3.zero;
        }

        private float GetActiveWaypointDistance(Vector3 position)
        {
            return m_NavigationWaypointIndex >= 0 && m_NavigationWaypointIndex < m_NavigationPath.Count
                ? Vector3.Distance(Planar(position), Planar(m_NavigationPath[m_NavigationWaypointIndex]))
                : -1f;
        }

        private string BuildNearestFenceDiagnostic(Vector3 position)
        {
            Collider nearest = null;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < m_PhysicalFenceColliders.Count; i++)
            {
                Collider collider = m_PhysicalFenceColliders[i];
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                float distance = Vector3.Distance(position, collider.bounds.ClosestPoint(position));
                if (distance < nearestDistance)
                {
                    nearest = collider;
                    nearestDistance = distance;
                }
            }

            return nearest != null
                ? $"nearestFenceCollider={nearest.name}, nearestFenceBoundsDistance={nearestDistance:F2}m"
                : "nearestFenceCollider=none, nearestFenceBoundsDistance=-1m";
        }

        private List<Vector3> SelectPriorityCluster(List<List<Vector3>> clusters, List<Vector3> fallbackSheepPositions, Vector3 goalPosition)
        {
            if (clusters.Count == 0)
            {
                return fallbackSheepPositions;
            }

            List<Vector3> bestCluster = clusters[0];
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < clusters.Count; i++)
            {
                List<Vector3> cluster = clusters[i];
                if (cluster == null || cluster.Count < Mathf.Max(1, minClusterSize))
                {
                    continue;
                }

                Vector3 centroid = ComputeCentroid(cluster);
                float distToGoal = Vector3.Distance(centroid, goalPosition);

                // Furthest from goal is highest priority; slight size bonus to avoid chasing tiny outliers forever.
                float score = distToGoal + (cluster.Count * 0.05f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCluster = cluster;
                }
            }

            return bestCluster;
        }

        private List<List<Vector3>> BuildClusters(List<Vector3> sheepPositions)
        {
            List<List<Vector3>> clusters = new List<List<Vector3>>();
            int count = sheepPositions.Count;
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

            float joinDistance = Mathf.Max(0.1f, clusterJoinDistance);
            float joinDistanceSqr = joinDistance * joinDistance;
            int minCorePoints = Mathf.Max(1, clusterMinCorePoints);

            List<int>[] neighbourIndices = new List<int>[count];
            for (int i = 0; i < count; i++)
            {
                neighbourIndices[i] = new List<int>();
            }

            // Precompute neighbourhood graph in XZ plane.
            for (int i = 0; i < count; i++)
            {
                neighbourIndices[i].Add(i);
                for (int j = i + 1; j < count; j++)
                {
                    Vector3 delta = sheepPositions[j] - sheepPositions[i];
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= joinDistanceSqr)
                    {
                        neighbourIndices[i].Add(j);
                        neighbourIndices[j].Add(i);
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

                // Not a dense-enough seed; leave as noise/border candidate for now.
                if (neighbourIndices[i].Count < minCorePoints)
                {
                    continue;
                }

                List<Vector3> cluster = new List<Vector3>();
                Queue<int> seeds = new Queue<int>();
                seeds.Enqueue(i);

                while (seeds.Count > 0)
                {
                    int idx = seeds.Dequeue();
                    if (clusterIds[idx] == clusterId)
                    {
                        continue;
                    }

                    if (clusterIds[idx] == -1)
                    {
                        clusterIds[idx] = clusterId;
                        cluster.Add(sheepPositions[idx]);
                    }

                    bool isCore = neighbourIndices[idx].Count >= minCorePoints;
                    if (!isCore)
                    {
                        continue;
                    }

                    List<int> neighbours = neighbourIndices[idx];
                    for (int n = 0; n < neighbours.Count; n++)
                    {
                        int neighbourIndex = neighbours[n];

                        if (!visited[neighbourIndex])
                        {
                            visited[neighbourIndex] = true;
                            if (neighbourIndices[neighbourIndex].Count >= minCorePoints)
                            {
                                seeds.Enqueue(neighbourIndex);
                            }
                        }

                        if (clusterIds[neighbourIndex] == -1)
                        {
                            clusterIds[neighbourIndex] = clusterId;
                            cluster.Add(sheepPositions[neighbourIndex]);
                        }
                    }
                }

                if (cluster.Count > 0)
                {
                    clusters.Add(cluster);
                    clusterId++;
                }
            }

            // If no dense clusters were found, keep sheep separated into tight singleton clusters.
            if (clusters.Count == 0)
            {
                for (int i = 0; i < count; i++)
                {
                    List<Vector3> singleton = new List<Vector3>(1) { sheepPositions[i] };
                    clusters.Add(singleton);
                }
            }

            return clusters;
        }

        private Vector3 ComputeCentroid(List<Vector3> points)
        {
            if (points == null || points.Count == 0)
            {
                return Vector3.zero;
            }

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
            {
                centroid += points[i];
            }

            return centroid / points.Count;
        }

        private List<Vector3> GatherSheepPositions()
        {
            GameObject[] sheepObjects = GameObject.FindGameObjectsWithTag(sheepTag);
            List<Vector3> positions = new List<Vector3>(sheepObjects.Length);

            for (int i = 0; i < sheepObjects.Length; i++)
            {
                positions.Add(sheepObjects[i].transform.position);
            }

            return positions;
        }

        private Vector3 GetGoalPosition()
        {
            if (goal != null)
            {
                return goal.position;
            }

            return Vector3.zero;
        }

        private bool EnsurePhysicalFenceGeometryCurrent()
        {
            if (m_FenceGeometryReady)
            {
                if (m_FenceManager == null || !m_FenceManager.IsGeneratingFences)
                {
                    return true;
                }

                m_FenceGeometryReady = false;
            }

            FenceManager fenceManager = FindFirstObjectByType<FenceManager>();
            if (fenceManager != null && fenceManager.IsGeneratingFences)
            {
                m_FenceGeometryReady = false;
                return false;
            }

            m_PhysicalFenceColliders.Clear();
            if (fenceManager != null)
            {
                fenceManager.GetPhysicalFenceColliders(m_PhysicalFenceColliders, dogController != null ? dogController.gameObject.layer : 0);
            }

            m_FenceColliderLayerMask = BuildFenceColliderLayerMask(false);
            m_FenceColliderMaskInitialized = m_PhysicalFenceColliders.Count > 0;
            Physics.SyncTransforms();
            m_FenceObstacleFootprints.Clear();
            for (int i = 0; i < m_PhysicalFenceColliders.Count; i++)
            {
                List<Vector2> footprint = new List<Vector2>();
                if (AutoShepherdFenceGeometry.TryBuildWorldFootprint(m_PhysicalFenceColliders[i], footprint))
                {
                    m_FenceObstacleFootprints.Add(footprint);
                }
            }

            m_FenceManager = fenceManager;
            m_FenceGeometryReady = true;
            m_HasNavigationPath = false;
            m_NavigationPath.Clear();
            m_BoundaryFollowOnPhysicalObstacle = false;
            m_BoundaryFollowPhysicalObstacleIndex = -1;
            m_BoundaryFollowActive = false;
            RefreshFieldBounds();
            return true;
        }

        private void RefreshFieldBounds()
        {
            RefreshFencePolygon();

            if (!m_HasFieldPolygon)
            {
                m_HasFieldBounds = false;
                return;
            }

            Vector2 first = m_FieldPolygon[0];
            Vector2 min = first;
            Vector2 max = first;
            for (int i = 1; i < m_FieldPolygon.Count; i++)
            {
                min = Vector2.Min(min, m_FieldPolygon[i]);
                max = Vector2.Max(max, m_FieldPolygon[i]);
            }

            m_FieldBounds = new Bounds(
                new Vector3((min.x + max.x) * 0.5f, 0f, (min.y + max.y) * 0.5f),
                new Vector3(max.x - min.x, 1000f, max.y - min.y));
            m_HasFieldBounds = true;
            if (m_FenceGeometryReady)
            {
                RebuildValidInteriorSamples();
            }
        }

        private void RefreshFencePolygon()
        {
            m_FieldPolygon.Clear();
            m_ValidInteriorSamples.Clear();
            m_HasFieldPolygon = false;

            FenceManager fenceManager = FindFirstObjectByType<FenceManager>();
            if (fenceManager == null || !fenceManager.TryGetBoundaryWorldPoints(out List<Vector3> worldBoundary) || worldBoundary.Count < 3)
            {
                return;
            }

            for (int i = 0; i < worldBoundary.Count; i++)
            {
                Vector3 point = worldBoundary[i];
                Vector2 xz = new Vector2(point.x, point.z);

                if (m_FieldPolygon.Count > 0 && (m_FieldPolygon[m_FieldPolygon.Count - 1] - xz).sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                m_FieldPolygon.Add(xz);
            }

            if (m_FieldPolygon.Count > 2 && (m_FieldPolygon[0] - m_FieldPolygon[m_FieldPolygon.Count - 1]).sqrMagnitude < 0.0001f)
            {
                m_FieldPolygon.RemoveAt(m_FieldPolygon.Count - 1);
            }

            m_HasFieldPolygon = m_FieldPolygon.Count >= 3;
        }

        private float EffectiveBoundaryPadding
        {
            get
            {
                float footprintRadius = robotFootprintRadius;
                if (dogController != null)
                {
                    CharacterController characterController = dogController.GetComponent<CharacterController>();
                    if (characterController != null)
                    {
                        Vector3 scale = characterController.transform.lossyScale;
                        float horizontalScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                        footprintRadius = (characterController.radius + characterController.skinWidth) * horizontalScale;
                    }
                }

                return Mathf.Max(
                    boundaryPadding,
                    dogBoundaryInset,
                    fencePolygonErosion,
                    footprintRadius + Mathf.Max(0f, additionalFenceClearance));
            }
        }

        private void RebuildValidInteriorSamples()
        {
            m_ValidInteriorSamples.Clear();
            if (!m_HasFieldPolygon || !m_HasFieldBounds)
            {
                return;
            }

            float spacing = Mathf.Max(0.5f, navigationCellSize * 0.5f);
            float area = m_FieldBounds.size.x * m_FieldBounds.size.z;
            spacing = Mathf.Max(spacing, Mathf.Sqrt(Mathf.Max(1f, area) / 80000f));
            for (float x = m_FieldBounds.min.x; x <= m_FieldBounds.max.x; x += spacing)
            {
                for (float z = m_FieldBounds.min.z; z <= m_FieldBounds.max.z; z += spacing)
                {
                    Vector3 sample = new Vector3(x, 0f, z);
                    if (IsInsideErodedFencePolygon(sample))
                    {
                        m_ValidInteriorSamples.Add(sample);
                    }
                }
            }
        }

        private Vector3 FindBestDogPosition(List<Vector3> sheepPositions, Vector3 dogPosition, Vector3 goalPosition, out Vector3 centroid, out float flockRadius, out float desiredDogDistance, out List<Vector3> candidatePositions)
        {
            centroid = Vector3.zero;
            for (int i = 0; i < sheepPositions.Count; i++)
            {
                centroid += sheepPositions[i];
            }
            centroid /= sheepPositions.Count;

            flockRadius = GetFlockRadius(sheepPositions, centroid);
            float distanceToFlock = Vector3.Distance(dogPosition, centroid);
            desiredDogDistance = GetDesiredDogDistance(Vector3.Distance(centroid, goalPosition));
            candidatePositions = new List<Vector3>();

            Vector3 flockToGoal = goalPosition - centroid;
            flockToGoal.y = 0f;
            if (flockToGoal.sqrMagnitude < 0.0001f)
            {
                flockToGoal = Vector3.forward;
            }
            flockToGoal.Normalize();

            if (distanceToFlock > flockRadius + desiredDogDistance)
            {
                Vector3 approach = (centroid - dogPosition).normalized;
                return ClampToField(dogPosition + approach * desiredDogDistance);
            }

            if (distanceToFlock < Mathf.Abs(desiredDogDistance - flockRadius))
            {
                Vector3 fallback = centroid - flockToGoal * Mathf.Max(5f, flockRadius + desiredDogDistance * 2f);
                return ClampToField(fallback);
            }

            return ChooseHerderPosition(centroid, flockRadius, desiredDogDistance, flockToGoal, dogPosition, goalPosition, candidatePositions);
        }

        private float GetDesiredDogDistance(float distanceToGoal)
        {
            float arrivalFactor = 1f - Mathf.Clamp01(distanceToGoal / Mathf.Max(0.01f, goalArrivalDistance));
            return Mathf.Lerp(dogRadius, dogRadius * goalApproachDogRadiusMultiplier, arrivalFactor);
        }

        private float GetFlockRadius(List<Vector3> sheepPositions, Vector3 centroid)
        {
            float radius = 1f;
            for (int i = 0; i < sheepPositions.Count; i++)
            {
                float distance = Vector3.Distance(sheepPositions[i], centroid);
                if (distance > radius)
                {
                    radius = distance;
                }
            }

            return radius;
        }

        private Vector3 ChooseHerderPosition(Vector3 centroid, float flockRadius, float desiredDogDistance, Vector3 flockToGoal, Vector3 dogPosition, Vector3 goalPosition, List<Vector3> candidatePositions)
        {
            float startAngle = Mathf.Atan2(-flockToGoal.z, -flockToGoal.x);
            float arcWidth = Mathf.Deg2Rad * arcWidthDegrees;
            float halfArc = arcWidth * 0.5f;

            Vector3 bestPoint = dogPosition;
            float bestCost = float.PositiveInfinity;

            int samples = Mathf.Max(2, candidateCount);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / (samples - 1);
                float angle = startAngle - halfArc + t * arcWidth;

                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 candidate = centroid + direction * (flockRadius + desiredDogDistance);

                candidate = MakeReachableDogTarget(dogPosition, candidate);
                candidatePositions.Add(candidate);

                Vector3 candidateDir = candidate - centroid;
                candidateDir.y = 0f;
                if (candidateDir.sqrMagnitude < 0.0001f)
                {
                    continue;
                }
                candidateDir.Normalize();

                float angleCost = Vector3.Angle(candidateDir, -flockToGoal);
                float dogDistancePenalty = Vector3.Distance(candidate, dogPosition) * 0.02f;
                float goalDistancePenalty = Vector3.Distance(candidate, goalPosition) * 0.02f;
                float cost = angleCost + dogDistancePenalty + goalDistancePenalty;

                if (cost < bestCost)
                {
                    bestCost = cost;
                    bestPoint = candidate;
                }
            }

            return ClampToField(bestPoint);
        }

        private bool IsWithinField(Vector3 point)
        {
            if (!m_HasFieldBounds)
            {
                return true;
            }

            float inset = Mathf.Max(0f, dogBoundaryInset);
            float minX = m_FieldBounds.min.x + inset;
            float maxX = m_FieldBounds.max.x - inset;
            float minZ = m_FieldBounds.min.z + inset;
            float maxZ = m_FieldBounds.max.z - inset;

            if (minX > maxX)
            {
                float mid = (m_FieldBounds.min.x + m_FieldBounds.max.x) * 0.5f;
                minX = mid;
                maxX = mid;
            }

            if (minZ > maxZ)
            {
                float mid = (m_FieldBounds.min.z + m_FieldBounds.max.z) * 0.5f;
                minZ = mid;
                maxZ = mid;
            }

            return point.x >= minX && point.x <= maxX && point.z >= minZ && point.z <= maxZ;
        }

        private Vector3 ClampToField(Vector3 point)
        {
            if (!m_HasFieldBounds)
            {
                return point;
            }

            float inset = Mathf.Max(0f, dogBoundaryInset);
            float minX = m_FieldBounds.min.x + inset;
            float maxX = m_FieldBounds.max.x - inset;
            float minZ = m_FieldBounds.min.z + inset;
            float maxZ = m_FieldBounds.max.z - inset;

            if (minX > maxX)
            {
                float mid = (m_FieldBounds.min.x + m_FieldBounds.max.x) * 0.5f;
                minX = mid;
                maxX = mid;
            }

            if (minZ > maxZ)
            {
                float mid = (m_FieldBounds.min.z + m_FieldBounds.max.z) * 0.5f;
                minZ = mid;
                maxZ = mid;
            }

            point.x = Mathf.Clamp(point.x, minX, maxX);
            point.z = Mathf.Clamp(point.z, minZ, maxZ);
            return point;
        }

        private Vector3 MakeReachableDogTarget(Vector3 dogPosition, Vector3 desiredTarget)
        {
            TargetSafetyInfo safetyInfo;
            return MakeReachableDogTarget(dogPosition, desiredTarget, out safetyInfo);
        }

        private Vector3 MakeReachableDogTarget(Vector3 dogPosition, Vector3 desiredTarget, out TargetSafetyInfo safetyInfo)
        {
            Vector3 clamped = ClampToField(desiredTarget);
            safetyInfo = new TargetSafetyInfo
            {
                hadFieldBounds = m_HasFieldBounds,
                hadFencePolygon = m_HasFieldPolygon,
                rawInsideErodedPolygon = IsInsideErodedFencePolygon(desiredTarget),
                clampedInsideErodedPolygon = IsInsideErodedFencePolygon(clamped),
                distanceToFenceEdge = GetDistanceToFencePolygonEdge(clamped),
                correctionReason = "none"
            };

            if (m_HasFieldPolygon && !safetyInfo.clampedInsideErodedPolygon)
            {
                Vector3 polygonSafe = MoveTargetInsideErodedFencePolygon(dogPosition, clamped);
                safetyInfo.adjustedForPolygon = true;
                safetyInfo.correctionReason = safetyInfo.rawInsideErodedPolygon ? "rect_clamp_near_fence" : "outside_or_too_close_to_fence_polygon";
                clamped = polygonSafe;
                safetyInfo.clampedInsideErodedPolygon = IsInsideErodedFencePolygon(clamped);
                safetyInfo.distanceToFenceEdge = GetDistanceToFencePolygonEdge(clamped);
            }

            clamped.y = dogPosition.y;
            return clamped;
        }

        private bool TryFindBoundaryAlternative(
            Vector3 dogPosition,
            Vector3 validatedGoal,
            Vector3 intendedTarget,
            Vector3 intendedClusterCenter,
            out Vector3 alternative)
        {
            if (!enablePerformanceDiagnostics)
            {
                return TryFindBoundaryAlternativeCore(
                    dogPosition, validatedGoal, intendedTarget, intendedClusterCenter, out alternative);
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            bool found = TryFindBoundaryAlternativeCore(
                dogPosition, validatedGoal, intendedTarget, intendedClusterCenter, out alternative);
            m_PerformanceBoundarySearchTiming.Add((Time.realtimeSinceStartupAsDouble - startedAt) * 1000.0);
            m_PerformanceBoundarySearches++;
            m_PerformanceBoundaryCandidateChecks += m_LastBoundaryCandidateChecks;
            if (!found)
            {
                m_PerformanceBoundarySearchFailures++;
            }
            return found;
        }

        private bool TryFindBoundaryAlternativeCore(
            Vector3 dogPosition,
            Vector3 validatedGoal,
            Vector3 intendedTarget,
            Vector3 intendedClusterCenter,
            out Vector3 alternative)
        {
            m_LastBoundaryCandidateChecks = 0;
            m_LastBoundaryInsetPointRejects = 0;
            m_LastBoundaryOutsidePolygonRejects = 0;
            m_LastBoundaryTooCloseRejects = 0;
            m_LastBoundaryBlockedSegmentRejects = 0;
            m_LastBoundaryObstacleClearanceRejects = 0;
            m_LastBoundarySearchResult = "searching";
            alternative = dogPosition;
            Vector3 rayOrigin = dogPosition + Vector3.up * Mathf.Max(0.05f, dogFenceProbeHeight);
            Vector3 rayDestination = validatedGoal + Vector3.up * Mathf.Max(0.05f, dogFenceProbeHeight);
            Vector3 ray = rayDestination - rayOrigin;
            float rayDistance = ray.magnitude;
            bool sameBoundaryGoal = m_HasBoundaryFollowGoal &&
                Vector3.Distance(Planar(intendedClusterCenter), Planar(m_BoundaryFollowGoal)) <= Mathf.Max(3f, sheepAvoidanceClearance * 2f);
            bool continueBoundaryFollow = m_BoundaryFollowActive && sameBoundaryGoal && m_BoundaryFollowEdgeIndex >= 0;
            bool physicalBoundaryDetourAttempted = false;
            if (!continueBoundaryFollow && rayDistance >= 0.1f &&
                TryGetNearestFenceHit(rayOrigin, ray / rayDistance, rayDistance, out RaycastHit physicalFenceHit) &&
                TryGetNearestPhysicalFootprintEdge(physicalFenceHit.point, out int obstacleIndex, out int obstacleEdgeIndex, out float obstacleEdgeT))
            {
                physicalBoundaryDetourAttempted = true;
                m_BoundaryObstructingPoint = physicalFenceHit.point;
                List<Vector2> footprint = m_FenceObstacleFootprints[obstacleIndex];
                Vector2 edgeStart = footprint[obstacleEdgeIndex];
                Vector2 edgeEnd = footprint[(obstacleEdgeIndex + 1) % footprint.Count];
                m_BoundaryObstructingSegmentStart = new Vector3(edgeStart.x, dogPosition.y, edgeStart.y);
                m_BoundaryObstructingSegmentEnd = new Vector3(edgeEnd.x, dogPosition.y, edgeEnd.y);
                if (TryFindPhysicalBoundaryAlternative(
                    dogPosition, validatedGoal, intendedTarget, intendedClusterCenter,
                    obstacleIndex, obstacleEdgeIndex, obstacleEdgeT, 0, false, out alternative))
                {
                    m_LastBoundarySearchResult = "physical_obstacle_detour_selected";
                    return true;
                }
            }

            if (!continueBoundaryFollow && !physicalBoundaryDetourAttempted &&
                TryGetNearestPhysicalFootprintEdge(dogPosition, out int nearbyObstacleIndex, out int nearbyObstacleEdgeIndex, out float nearbyObstacleEdgeT))
            {
                List<Vector2> footprint = m_FenceObstacleFootprints[nearbyObstacleIndex];
                Vector2 edgeStart = footprint[nearbyObstacleEdgeIndex];
                Vector2 edgeEnd = footprint[(nearbyObstacleEdgeIndex + 1) % footprint.Count];
                m_BoundaryObstructingSegmentStart = new Vector3(edgeStart.x, dogPosition.y, edgeStart.y);
                m_BoundaryObstructingSegmentEnd = new Vector3(edgeEnd.x, dogPosition.y, edgeEnd.y);
                m_BoundaryObstructingPoint = new Vector3(
                    Mathf.Lerp(edgeStart.x, edgeEnd.x, nearbyObstacleEdgeT), dogPosition.y,
                    Mathf.Lerp(edgeStart.y, edgeEnd.y, nearbyObstacleEdgeT));
                if (TryFindPhysicalBoundaryAlternative(
                    dogPosition, validatedGoal, intendedTarget, intendedClusterCenter,
                    nearbyObstacleIndex, nearbyObstacleEdgeIndex, nearbyObstacleEdgeT, 0, false, out alternative))
                {
                    m_LastBoundarySearchResult = "nearby_physical_obstacle_detour_selected";
                    return true;
                }
            }

            if (continueBoundaryFollow && m_HasBoundaryFollowWaypoint &&
                m_BoundaryFollowWaypointDirection == m_BoundaryFollowDirection &&
                Vector3.Distance(Planar(m_BoundaryFollowWaypointGoal), Planar(intendedClusterCenter)) <= Mathf.Max(3f, sheepAvoidanceClearance * 2f) &&
                Vector3.Distance(Planar(dogPosition), Planar(m_BoundaryFollowWaypoint)) > Mathf.Max(1f, waypointArrivalTolerance) &&
                m_BoundaryFallbackAttempts < 3 && Time.time - m_BoundaryFollowWaypointIssuedAt < 1.2f &&
                IsExecutableNavigationSegment(dogPosition, m_BoundaryFollowWaypoint))
            {
                alternative = m_BoundaryFollowWaypoint;
                m_BoundaryFollowCanRejoinGoal = IsExecutableNavigationSegment(alternative, validatedGoal);
                m_LastBoundarySearchResult = "existing_boundary_waypoint_reused";
                return true;
            }

            if (continueBoundaryFollow && m_HasBoundaryFollowWaypoint &&
                Time.time - m_BoundaryFollowWaypointIssuedAt >= 1.2f && m_BoundaryFallbackAttempts < 3)
            {
                m_BoundaryFallbackAttempts++;
            }

            if (continueBoundaryFollow && m_BoundaryFollowOnPhysicalObstacle)
            {
                int physicalEdgeIndex = m_BoundaryFollowEdgeIndex;
                float physicalEdgeT = m_BoundaryFollowEdgeT;
                if (TryGetNearestPhysicalFootprintEdge(
                        dogPosition, out int nearestObstacleIndex, out int nearestEdgeIndex, out float nearestEdgeT) &&
                    nearestObstacleIndex == m_BoundaryFollowPhysicalObstacleIndex)
                {
                    physicalEdgeIndex = nearestEdgeIndex;
                    physicalEdgeT = nearestEdgeT;
                }

                bool foundPhysicalAlternative = TryFindPhysicalBoundaryAlternative(
                    dogPosition, validatedGoal, intendedTarget, intendedClusterCenter,
                    m_BoundaryFollowPhysicalObstacleIndex, physicalEdgeIndex, physicalEdgeT,
                    m_BoundaryFollowDirection, true, out alternative);
                m_LastBoundarySearchResult = foundPhysicalAlternative
                    ? "continued_physical_obstacle_detour"
                    : "physical_obstacle_detour_failed";
                return foundPhysicalAlternative;
            }

            int startEdgeIndex;
            float boundaryT;
            if (continueBoundaryFollow)
            {
                startEdgeIndex = m_BoundaryFollowEdgeIndex;
                boundaryT = m_BoundaryFollowEdgeT;
            }
            else
            {
                RaycastHit fenceHit;
                if (rayDistance >= 0.1f && TryGetNearestFenceHit(rayOrigin, ray / rayDistance, rayDistance, out fenceHit) &&
                    TryGetNearestBoundaryEdge(fenceHit.point, out startEdgeIndex, out _, out boundaryT))
                {
                    m_BoundaryObstructingPoint = fenceHit.point;
                    Vector2 edgeStart = m_FieldPolygon[startEdgeIndex];
                    Vector2 edgeEnd = m_FieldPolygon[(startEdgeIndex + 1) % m_FieldPolygon.Count];
                    m_BoundaryObstructingSegmentStart = new Vector3(edgeStart.x, dogPosition.y, edgeStart.y);
                    m_BoundaryObstructingSegmentEnd = new Vector3(edgeEnd.x, dogPosition.y, edgeEnd.y);
                }
                else if ((m_LastMovementRejectReason.Contains("capsule") ||
                    m_LastMovementRejectReason.Contains("padded field boundary") ||
                    GetDistanceToFencePolygonEdge(dogPosition) <= Mathf.Max(8f, boundaryFollowLookaheadDistance + EffectiveBoundaryPadding)) &&
                    TryGetNearestBoundaryEdge(dogPosition, out startEdgeIndex, out Vector2 nearestBoundaryPoint, out boundaryT))
                {
                    m_BoundaryObstructingPoint = new Vector3(nearestBoundaryPoint.x, dogPosition.y, nearestBoundaryPoint.y);
                    Vector2 edgeStart = m_FieldPolygon[startEdgeIndex];
                    Vector2 edgeEnd = m_FieldPolygon[(startEdgeIndex + 1) % m_FieldPolygon.Count];
                    m_BoundaryObstructingSegmentStart = new Vector3(edgeStart.x, dogPosition.y, edgeStart.y);
                    m_BoundaryObstructingSegmentEnd = new Vector3(edgeEnd.x, dogPosition.y, edgeEnd.y);
                }
                else
                {
                    m_LastBoundarySearchResult = "no_fence_hit_or_near_edge_trigger";
                    return false;
                }
            }

            int preferredDirection = sameBoundaryGoal ? m_BoundaryFollowDirection : 0;
            float step = Mathf.Max(1.25f, EffectiveBoundaryPadding * 0.8f);
            float lookahead = Mathf.Max(boundaryFollowLookaheadDistance, step * 2f) +
                Mathf.Clamp(m_BoundaryFallbackAttempts, 0, 6) * step;
            float[] offsets = { lookahead, lookahead + step, lookahead + step * 2f, lookahead + step * 3.5f, lookahead + step * 5f };
            float bestScore = float.PositiveInfinity;
            int bestDirection = 0;
            int bestEdgeIndex = -1;
            float bestEdgeT = 0f;
            bool bestCanRejoinGoal = false;

            for (int pass = 0; pass < 2; pass++)
            {
                int direction = GetBoundarySearchDirection(preferredDirection, pass);
                for (int i = 0; i < offsets.Length; i++)
                {
                    m_LastBoundaryCandidateChecks++;
                    if (!TryGetInsetBoundaryPoint(startEdgeIndex, boundaryT, direction, offsets[i], dogPosition.y,
                        out Vector3 candidate, out int candidateEdgeIndex, out float candidateT))
                    {
                        m_LastBoundaryInsetPointRejects++;
                        continue;
                    }

                    if (!IsInsideErodedYamlPolygon(candidate))
                    {
                        m_LastBoundaryOutsidePolygonRejects++;
                        continue;
                    }

                    if (!AutoShepherdPathPlanner.IsClearOfObstacles(
                        candidate, m_FenceObstacleFootprints, EffectiveBoundaryPadding))
                    {
                        m_LastBoundaryObstacleClearanceRejects++;
                        continue;
                    }

                    if (Vector3.Distance(Planar(candidate), Planar(dogPosition)) < 0.75f)
                    {
                        m_LastBoundaryTooCloseRejects++;
                        continue;
                    }

                    if (!IsExecutableNavigationSegment(dogPosition, candidate))
                    {
                        m_LastBoundaryBlockedSegmentRejects++;
                        continue;
                    }

                    float clusterDistance = Vector3.Distance(Planar(candidate), Planar(intendedClusterCenter));
                    float targetDistance = Vector3.Distance(Planar(candidate), Planar(intendedTarget));
                    float score = clusterDistance + targetDistance * 0.35f +
                        Vector3.Distance(Planar(dogPosition), Planar(candidate)) * 0.2f;
                    bool canRejoinGoal = IsExecutableNavigationSegment(candidate, validatedGoal);
                    if (canRejoinGoal)
                    {
                        score -= step * 1.5f;
                    }

                    if (sameBoundaryGoal && direction != preferredDirection)
                    {
                        score += Mathf.Max(1.5f, step * 0.75f);
                    }

                    if (score >= bestScore)
                    {
                        continue;
                    }

                    bestScore = score;
                    alternative = candidate;
                    bestDirection = direction;
                    bestEdgeIndex = candidateEdgeIndex;
                    bestEdgeT = candidateT;
                    bestCanRejoinGoal = canRejoinGoal;
                }
                if (preferredDirection != 0 && bestDirection != 0) break;
            }

            if (bestDirection == 0)
            {
                m_LastBoundarySearchResult = "all_boundary_candidates_rejected";
                return false;
            }

            if (!continueBoundaryFollow)
            {
                m_BoundaryFollowStartPosition = dogPosition;
                m_BoundaryFollowLastProgressPosition = dogPosition;
                m_BoundaryFollowProgressMetres = 0f;
                m_BoundaryFallbackAttempts = 0;
            }

            m_BoundaryFollowActive = true;
            m_BoundaryFollowOnPhysicalObstacle = false;
            m_BoundaryFollowPhysicalObstacleIndex = -1;
            m_BoundaryFollowDirection = bestDirection;
            m_BoundaryFollowEdgeIndex = bestEdgeIndex;
            m_BoundaryFollowEdgeT = bestEdgeT;
            m_BoundaryFollowCanRejoinGoal = bestCanRejoinGoal;
            m_BoundaryFollowGoal = intendedClusterCenter;
            m_BoundaryFollowWaypoint = alternative;
            m_BoundaryFollowWaypointGoal = intendedClusterCenter;
            m_BoundaryFollowWaypointIssuedAt = Time.time;
            m_BoundaryFollowWaypointDirection = bestDirection;
            m_HasBoundaryFollowWaypoint = true;
            m_HasBoundaryFollowGoal = true;
            m_LastBoundarySearchResult = "boundary_waypoint_selected";
            return true;
        }

        private bool TryGetNearestPhysicalFootprintEdge(Vector3 point, out int obstacleIndex, out int edgeIndex, out float edgeT)
        {
            obstacleIndex = -1;
            edgeIndex = -1;
            edgeT = 0f;
            float bestDistance = float.PositiveInfinity;
            Vector2 planarPoint = new Vector2(point.x, point.z);
            for (int obstacle = 0; obstacle < m_FenceObstacleFootprints.Count; obstacle++)
            {
                List<Vector2> footprint = m_FenceObstacleFootprints[obstacle];
                for (int edge = 0; edge < footprint.Count; edge++)
                {
                    Vector2 first = footprint[edge];
                    Vector2 segment = footprint[(edge + 1) % footprint.Count] - first;
                    float t = segment.sqrMagnitude > 0.000001f
                        ? Mathf.Clamp01(Vector2.Dot(planarPoint - first, segment) / segment.sqrMagnitude)
                        : 0f;
                    float distance = (first + segment * t - planarPoint).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    obstacleIndex = obstacle;
                    edgeIndex = edge;
                    edgeT = t;
                }
            }

            return obstacleIndex >= 0 && bestDistance <= Mathf.Pow(Mathf.Max(2f, EffectiveBoundaryPadding * 2f), 2f);
        }

        private bool TryFindPhysicalBoundaryAlternative(
            Vector3 dogPosition,
            Vector3 validatedGoal,
            Vector3 intendedTarget,
            Vector3 intendedClusterCenter,
            int obstacleIndex,
            int startEdgeIndex,
            float startEdgeT,
            int preferredDirection,
            bool continuing,
            out Vector3 alternative)
        {
            m_LastPhysicalBoundaryCandidateChecks = 0;
            m_LastPhysicalBoundaryInsetPointRejects = 0;
            m_LastPhysicalBoundaryOutsidePolygonRejects = 0;
            m_LastPhysicalBoundaryObstacleClearanceRejects = 0;
            m_LastPhysicalBoundaryTooCloseRejects = 0;
            m_LastPhysicalBoundaryBlockedSegmentRejects = 0;
            m_LastPhysicalBoundarySearchResult = "searching";
            alternative = dogPosition;
            if (obstacleIndex < 0 || obstacleIndex >= m_FenceObstacleFootprints.Count)
            {
                m_LastPhysicalBoundarySearchResult = "invalid_obstacle_index";
                return false;
            }
            float step = Mathf.Max(1.25f, EffectiveBoundaryPadding * 0.8f);
            float lookahead = Mathf.Max(boundaryFollowLookaheadDistance, step * 2f) +
                Mathf.Clamp(m_BoundaryFallbackAttempts, 0, 6) * step;
            List<Vector2> footprint = m_FenceObstacleFootprints[obstacleIndex];
            float perimeter = 0f;
            for (int edge = 0; edge < footprint.Count; edge++)
            {
                perimeter += Vector2.Distance(footprint[edge], footprint[(edge + 1) % footprint.Count]);
            }
            float searchDistance = Mathf.Min(Mathf.Max(0f, perimeter - 0.01f), Mathf.Max(lookahead + step * 2f, step * 4f));
            float sampleSpacing = Mathf.Max(0.35f, navigationCellSize * 0.5f);
            int sampleCount = Mathf.Clamp(Mathf.CeilToInt(searchDistance / sampleSpacing), 1, 16);
            List<float> offsets = new List<float>(sampleCount + 1);
            for (int sample = 0; sample <= sampleCount; sample++)
            {
                offsets.Add(searchDistance * sample / sampleCount);
            }
            float bestScore = float.PositiveInfinity;
            int bestDirection = 0;
            int bestEdge = -1;
            float bestT = 0f;
            bool canRejoin = false;

            for (int pass = 0; pass < 2; pass++)
            {
                int direction = GetBoundarySearchDirection(preferredDirection, pass);
                for (int i = 0; i < offsets.Count; i++)
                {
                    m_LastPhysicalBoundaryCandidateChecks++;
                    if (!TryGetInsetPhysicalBoundaryPoint(obstacleIndex, startEdgeIndex, startEdgeT, direction, offsets[i], dogPosition.y,
                        out Vector3 candidate, out int candidateEdge, out float candidateT))
                    {
                        m_LastPhysicalBoundaryInsetPointRejects++;
                        continue;
                    }
                    if (!IsInsideErodedYamlPolygon(candidate))
                    {
                        m_LastPhysicalBoundaryOutsidePolygonRejects++;
                        continue;
                    }
                    if (!AutoShepherdPathPlanner.IsClearOfObstacles(
                        candidate, m_FenceObstacleFootprints, EffectiveBoundaryPadding))
                    {
                        m_LastPhysicalBoundaryObstacleClearanceRejects++;
                        continue;
                    }
                    if (Vector3.Distance(Planar(candidate), Planar(dogPosition)) < 0.75f)
                    {
                        m_LastPhysicalBoundaryTooCloseRejects++;
                        continue;
                    }
                    if (!IsExecutableNavigationSegment(dogPosition, candidate))
                    {
                        m_LastPhysicalBoundaryBlockedSegmentRejects++;
                        continue;
                    }

                    float score = Vector3.Distance(Planar(candidate), Planar(intendedClusterCenter)) +
                        Vector3.Distance(Planar(candidate), Planar(intendedTarget)) * 0.35f +
                        Vector3.Distance(Planar(dogPosition), Planar(candidate)) * 0.2f;
                    bool candidateCanRejoin = IsExecutableNavigationSegment(candidate, validatedGoal);
                    if (candidateCanRejoin) score -= step * 1.5f;
                    if (preferredDirection != 0 && direction != preferredDirection) score += Mathf.Max(1.5f, step * 0.75f);
                    if (score >= bestScore) continue;

                    bestScore = score;
                    alternative = candidate;
                    bestDirection = direction;
                    bestEdge = candidateEdge;
                    bestT = candidateT;
                    canRejoin = candidateCanRejoin;
                }
                if (preferredDirection != 0 && bestDirection != 0) break;
            }

            if (bestDirection == 0)
            {
                m_LastPhysicalBoundarySearchResult = "all_physical_candidates_rejected";
                return false;
            }
            if (!continuing)
            {
                m_BoundaryFollowStartPosition = dogPosition;
                m_BoundaryFollowLastProgressPosition = dogPosition;
                m_BoundaryFollowProgressMetres = 0f;
                m_BoundaryFallbackAttempts = 0;
            }
            m_BoundaryFollowActive = true;
            m_BoundaryFollowOnPhysicalObstacle = true;
            m_BoundaryFollowPhysicalObstacleIndex = obstacleIndex;
            m_BoundaryFollowDirection = bestDirection;
            m_BoundaryFollowEdgeIndex = bestEdge;
            m_BoundaryFollowEdgeT = bestT;
            m_BoundaryFollowCanRejoinGoal = canRejoin;
            m_BoundaryFollowGoal = intendedClusterCenter;
            m_BoundaryFollowWaypoint = alternative;
            m_BoundaryFollowWaypointGoal = intendedClusterCenter;
            m_BoundaryFollowWaypointIssuedAt = Time.time;
            m_BoundaryFollowWaypointDirection = bestDirection;
            m_HasBoundaryFollowWaypoint = true;
            m_HasBoundaryFollowGoal = true;
            m_LastPhysicalBoundarySearchResult = "physical_waypoint_selected";
            return true;
        }

        private bool TryGetInsetPhysicalBoundaryPoint(
            int obstacleIndex,
            int startEdgeIndex,
            float startT,
            int direction,
            float distanceAlongBoundary,
            float y,
            out Vector3 candidate,
            out int candidateEdge,
            out float candidateT)
        {
            candidate = Vector3.zero;
            candidateEdge = -1;
            candidateT = 0f;
            List<Vector2> footprint = m_FenceObstacleFootprints[obstacleIndex];
            int edgeIndex = startEdgeIndex;
            float t = startT;
            float remaining = distanceAlongBoundary;
            for (int traversed = 0; traversed <= footprint.Count; traversed++)
            {
                Vector2 first = footprint[edgeIndex];
                Vector2 second = footprint[(edgeIndex + 1) % footprint.Count];
                Vector2 edge = second - first;
                float edgeLength = edge.magnitude;
                if (edgeLength < 0.0001f) return false;
                float available = edgeLength * (direction > 0 ? 1f - t : t);
                if (remaining <= available)
                {
                    float pointT = Mathf.Clamp01(t + direction * remaining / edgeLength);
                    Vector2 edgePoint = Vector2.Lerp(first, second, pointT);
                    Vector2 outward = new Vector2(edge.y, -edge.x).normalized;
                    Vector2 safePoint = edgePoint + outward * (EffectiveBoundaryPadding + Mathf.Max(0.35f, navigationCellSize * 0.5f));
                    candidate = new Vector3(safePoint.x, y, safePoint.y);
                    candidateEdge = edgeIndex;
                    candidateT = pointT;
                    return true;
                }

                remaining -= available;
                edgeIndex = (edgeIndex + direction + footprint.Count) % footprint.Count;
                t = direction > 0 ? 0f : 1f;
            }
            return false;
        }

        private static int GetBoundarySearchDirection(int preferredDirection, int pass)
        {
            if (preferredDirection != 0)
            {
                return pass == 0 ? preferredDirection : -preferredDirection;
            }

            return pass == 0 ? -1 : 1;
        }

        private bool TryGetNearestBoundaryEdge(Vector3 point, out int bestEdgeIndex, out Vector2 bestPoint, out float bestT)
        {
            Vector2 planarPoint = new Vector2(point.x, point.z);
            float bestDistance = float.PositiveInfinity;
            bestEdgeIndex = -1;
            bestPoint = Vector2.zero;
            bestT = 0f;

            for (int i = 0; i < m_FieldPolygon.Count; i++)
            {
                Vector2 first = m_FieldPolygon[i];
                Vector2 second = m_FieldPolygon[(i + 1) % m_FieldPolygon.Count];
                Vector2 edge = second - first;
                if (edge.sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                float t = Mathf.Clamp01(Vector2.Dot(planarPoint - first, edge) / edge.sqrMagnitude);
                Vector2 nearest = first + edge * t;
                float distance = (nearest - planarPoint).sqrMagnitude;
                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                bestEdgeIndex = i;
                bestPoint = nearest;
                bestT = t;
            }

            return bestEdgeIndex >= 0;
        }

        private bool TryGetInsetBoundaryPoint(
            int startEdgeIndex,
            float startT,
            int direction,
            float distanceAlongBoundary,
            float y,
            out Vector3 candidate,
            out int candidateEdgeIndex,
            out float candidateT)
        {
            candidate = Vector3.zero;
            candidateEdgeIndex = -1;
            candidateT = 0f;
            int edgeIndex = startEdgeIndex;
            float t = startT;
            float remaining = distanceAlongBoundary;

            for (int traversed = 0; traversed <= m_FieldPolygon.Count; traversed++)
            {
                Vector2 first = m_FieldPolygon[edgeIndex];
                Vector2 second = m_FieldPolygon[(edgeIndex + 1) % m_FieldPolygon.Count];
                float edgeLength = Vector2.Distance(first, second);
                if (edgeLength < 0.0001f)
                {
                    edgeIndex = (edgeIndex + direction + m_FieldPolygon.Count) % m_FieldPolygon.Count;
                    t = direction > 0 ? 0f : 1f;
                    continue;
                }

                float available = edgeLength * (direction > 0 ? 1f - t : t);
                if (remaining <= available)
                {
                    float pointT = Mathf.Clamp01(t + direction * remaining / edgeLength);
                    Vector2 edgePoint = Vector2.Lerp(first, second, pointT);
                    Vector2 inwardNormal = GetPolygonEdgeInwardNormal(edgeIndex, first, second);
                    Vector2 insetPoint = edgePoint + inwardNormal * (EffectiveBoundaryPadding + Mathf.Max(0.35f, navigationCellSize * 0.5f));
                    candidate = new Vector3(insetPoint.x, y, insetPoint.y);
                    candidateEdgeIndex = edgeIndex;
                    candidateT = pointT;
                    return true;
                }

                remaining -= available;
                edgeIndex = (edgeIndex + direction + m_FieldPolygon.Count) % m_FieldPolygon.Count;
                t = direction > 0 ? 0f : 1f;
            }

            return false;
        }

        private Vector2 GetPolygonEdgeInwardNormal(int edgeIndex, Vector2 first, Vector2 second)
        {
            Vector2 edge = second - first;
            Vector2 normal = new Vector2(-edge.y, edge.x).normalized;
            Vector2 midpoint = (first + second) * 0.5f;
            if (!IsPointInPolygon(midpoint + normal * 0.1f, m_FieldPolygon))
            {
                normal = -normal;
            }

            return normal;
        }

        private bool TryGetFencePathHit(Vector3 fromPosition, Vector3 toPosition, out RaycastHit hit)
        {
            Vector3 from = fromPosition + Vector3.up * Mathf.Max(0.05f, dogFenceProbeHeight);
            Vector3 to = toPosition + Vector3.up * Mathf.Max(0.05f, dogFenceProbeHeight);
            Vector3 ray = to - from;
            float distance = ray.magnitude;
            if (distance < 0.0001f)
            {
                hit = default;
                return false;
            }

            return TryGetNearestFenceHit(from, ray / distance, distance, out hit);
        }

        private bool IsInsideErodedFencePolygon(Vector3 point)
        {
            return IsInsideErodedYamlPolygon(point) &&
                AutoShepherdPathPlanner.IsClearOfObstacles(point, m_FenceObstacleFootprints, EffectiveBoundaryPadding);
        }

        private bool IsInsideErodedYamlPolygon(Vector3 point)
        {
            if (!m_HasFieldPolygon)
            {
                return true;
            }

            Vector2 xz = new Vector2(point.x, point.z);
            if (!IsPointInPolygon(xz, m_FieldPolygon))
            {
                return false;
            }

            float erosion = EffectiveBoundaryPadding;
            if (erosion > 0f && GetDistanceToPolygonEdges(xz, m_FieldPolygon) < erosion)
            {
                return false;
            }

            return true;
        }

        private Vector3 MoveTargetInsideErodedFencePolygon(Vector3 origin, Vector3 target)
        {
            if (!m_HasFieldPolygon || IsInsideErodedFencePolygon(target))
            {
                return target;
            }

            if (!AutoShepherdPathPlanner.TrySelectNearestValidSample(target, m_ValidInteriorSamples, out Vector3 best))
            {
                return origin;
            }

            best.y = target.y;
            return best;
        }

        private Vector3 GetFencePolygonCenter()
        {
            if (!m_HasFieldPolygon)
            {
                return m_FieldBounds.center;
            }

            Vector2 center = Vector2.zero;
            for (int i = 0; i < m_FieldPolygon.Count; i++)
            {
                center += m_FieldPolygon[i];
            }

            center /= m_FieldPolygon.Count;
            return new Vector3(center.x, m_FieldBounds.center.y, center.y);
        }

        private float GetDistanceToFencePolygonEdge(Vector3 point)
        {
            if (!m_HasFieldPolygon)
            {
                return -1f;
            }

            return GetDistanceToPolygonEdges(new Vector2(point.x, point.z), m_FieldPolygon);
        }

        private static bool IsPointInPolygon(Vector2 point, List<Vector2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                float denom = b.y - a.y;
                if (Mathf.Abs(denom) < 0.000001f)
                {
                    denom = denom < 0f ? -0.000001f : 0.000001f;
                }

                bool crosses = ((a.y > point.y) != (b.y > point.y)) &&
                    (point.x < (b.x - a.x) * (point.y - a.y) / denom + a.x);

                if (crosses)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static float GetDistanceToPolygonEdges(Vector2 point, List<Vector2> polygon)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                float distance = DistancePointToSegment(point, a, b);
                if (distance < best)
                {
                    best = distance;
                }
            }

            return best;
        }

        private static Vector2 GetClosestPointOnPolygonEdges(Vector2 point, List<Vector2> polygon)
        {
            Vector2 closest = polygon[0];
            float best = float.PositiveInfinity;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                Vector2 candidate = ClosestPointOnSegment(point, a, b);
                float distance = (candidate - point).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    closest = candidate;
                }
            }

            return closest;
        }

        private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            return Vector2.Distance(point, ClosestPointOnSegment(point, a, b));
        }

        private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float denom = ab.sqrMagnitude;
            if (denom < 0.000001f)
            {
                return a;
            }

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / denom);
            return a + ab * t;
        }

        private bool TryGetNearestFenceHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearestFenceHit)
        {
            nearestFenceHit = new RaycastHit();

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, GetFenceColliderLayerMask(), QueryTriggerInteraction.Ignore);
            bool foundFence = false;
            float nearestDistance = float.PositiveInfinity;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || !IsFenceCollider(hit.collider))
                {
                    continue;
                }

                if (hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearestFenceHit = hit;
                    foundFence = true;
                }
            }

            return foundFence;
        }

        private static bool IsFenceCollider(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            if (collider.CompareTag("Fence"))
            {
                return true;
            }

            Transform parent = collider.transform.parent;
            while (parent != null)
            {
                if (parent.CompareTag("Fence"))
                {
                    return true;
                }
                parent = parent.parent;
            }

            return false;
        }

        private void EnsureVisualPool(List<Transform> pool, int count, GameObject prefab, string baseName)
        {
            if (prefab == null || debugVisualsRoot == null)
            {
                if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
                {
                    Debug.LogWarning($"[Control] Visual pool '{baseName}' not created. prefab={(prefab != null)}, root={(debugVisualsRoot != null)}", this);
                    m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
                }
                return;
            }

            while (pool.Count < count)
            {
                GameObject instance = Instantiate(prefab, debugVisualsRoot);
                instance.name = $"{baseName}_{pool.Count:D2}";
                pool.Add(instance.transform);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] == null)
                {
                    GameObject instance = Instantiate(prefab, debugVisualsRoot);
                    instance.name = $"{baseName}_{i:D2}";
                    pool[i] = instance.transform;
                }
            }
        }

        private void EnsureChosenVisual()
        {
            if (chosenPositionPrefab == null || debugVisualsRoot == null)
            {
                if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
                {
                    Debug.LogWarning($"[Control] Chosen visual not created. prefab={(chosenPositionPrefab != null)}, root={(debugVisualsRoot != null)}", this);
                    m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
                }
                return;
            }

            if (m_ChosenVisual == null)
            {
                GameObject chosen = Instantiate(chosenPositionPrefab, debugVisualsRoot);
                chosen.name = "ChosenPosition";
                m_ChosenVisual = chosen.transform;
            }

            if (showOriginalDesiredTargetMarker && m_OriginalDesiredTargetVisual == null)
            {
                GameObject originalDesired = Instantiate(chosenPositionPrefab, debugVisualsRoot);
                originalDesired.name = "OriginalDesiredTargetPosition";
                m_OriginalDesiredTargetVisual = originalDesired.transform;
                if (m_ChosenVisual != null)
                {
                    Vector3 redScale = m_ChosenVisual.localScale;
                    m_OriginalDesiredTargetVisual.localScale = new Vector3(redScale.x / 3f, redScale.y, redScale.z / 3f);
                }

                Renderer[] renderers = originalDesired.GetComponentsInChildren<Renderer>(true);
                m_OriginalDesiredTargetProperties = new MaterialPropertyBlock();
                Color orange = new Color(1f, 0.45f, 0.05f, 1f);
                m_OriginalDesiredTargetProperties.SetColor("_BaseColor", orange);
                m_OriginalDesiredTargetProperties.SetColor("_Color", orange);
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].SetPropertyBlock(m_OriginalDesiredTargetProperties);
                }
            }
        }

        private void EnsurePlannedPathRenderer()
        {
            if (m_PlannedPathRenderer != null || debugVisualsRoot == null) return;
            GameObject pathObject = new GameObject("PlannedNavigationPath");
            pathObject.transform.SetParent(debugVisualsRoot, false);
            m_PlannedPathRenderer = pathObject.AddComponent<LineRenderer>();
            m_PlannedPathRenderer.useWorldSpace = true;
            m_PlannedPathRenderer.loop = false;
            m_PlannedPathRenderer.widthMultiplier = Mathf.Max(0.01f, plannedPathWidth);
            m_PlannedPathRenderer.numCapVertices = 2;
            m_PlannedPathRenderer.numCornerVertices = 2;
            m_PlannedPathRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_PlannedPathRenderer.receiveShadows = false;
            Color pathColor = plannedPathColor;
            m_PlannedPathRenderer.startColor = pathColor;
            m_PlannedPathRenderer.endColor = pathColor;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                m_PlannedPathMaterial = new Material(shader) { name = "AutoShepherdPathDebugMaterial", color = pathColor };
                m_PlannedPathRenderer.sharedMaterial = m_PlannedPathMaterial;
            }
        }

        private void RenderPlannedPath()
        {
            if (m_PlannedPathRenderer == null) return;
            if (!showPlannedPath || m_NavigationPath.Count < 2)
            {
                m_PlannedPathRenderer.positionCount = 0;
                return;
            }

            m_PlannedPathRenderer.positionCount = m_NavigationPath.Count;
            for (int i = 0; i < m_NavigationPath.Count; i++)
            {
                Vector3 point = m_NavigationPath[i];
                if (TryGetGroundProjectedPoint(point, out Vector3 projected))
                {
                    projected.y += plannedPathSurfaceOffset - debugVerticalOffset;
                    point = projected;
                }
                m_PlannedPathRenderer.SetPosition(i, point);
            }
        }

        private void OnDestroy()
        {
            if (m_PlannedPathMaterial != null)
            {
                if (Application.isPlaying) Destroy(m_PlannedPathMaterial);
                else DestroyImmediate(m_PlannedPathMaterial);
            }
        }

        private void OnDrawGizmos()
        {
            if (showYamlBoundaryGeometry && m_FieldPolygon.Count >= 3)
            {
                Gizmos.color = new Color(0.15f, 0.9f, 0.25f, 0.95f);
                DrawPlanarPolygon(m_FieldPolygon, transform.position.y + 0.1f);
            }

            if (showPaddedBoundaryGeometry && m_FieldPolygon.Count >= 3)
            {
                Gizmos.color = new Color(0.1f, 0.75f, 1f, 0.95f);
                for (int i = 0; i < m_FieldPolygon.Count; i++)
                {
                    Vector2 first = m_FieldPolygon[i];
                    Vector2 second = m_FieldPolygon[(i + 1) % m_FieldPolygon.Count];
                    Vector2 inward = GetPolygonEdgeInwardNormal(i, first, second) * EffectiveBoundaryPadding;
                    Vector3 paddedStart = new Vector3(first.x + inward.x, transform.position.y + 0.12f, first.y + inward.y);
                    Vector3 paddedEnd = new Vector3(second.x + inward.x, transform.position.y + 0.12f, second.y + inward.y);
                    Gizmos.DrawLine(paddedStart, paddedEnd);
                }
            }

            for (int i = 0; i < m_FenceObstacleFootprints.Count; i++)
            {
                List<Vector2> footprint = m_FenceObstacleFootprints[i];
                if (footprint == null || footprint.Count < 3) continue;
                if (showPhysicalFenceFootprints)
                {
                    Gizmos.color = new Color(1f, 0.15f, 0.12f, 0.95f);
                    DrawPlanarPolygon(footprint, transform.position.y + 0.16f);
                }
                if (showFenceClearanceFootprints)
                {
                    Gizmos.color = new Color(1f, 0.55f, 0.05f, 0.85f);
                    for (int edgeIndex = 0; edgeIndex < footprint.Count; edgeIndex++)
                    {
                        Vector2 first = footprint[edgeIndex];
                        Vector2 second = footprint[(edgeIndex + 1) % footprint.Count];
                        Vector2 edge = (second - first).normalized;
                        Vector2 outward = new Vector2(edge.y, -edge.x) * EffectiveBoundaryPadding;
                        Gizmos.DrawLine(
                            new Vector3(first.x + outward.x, transform.position.y + 0.18f, first.y + outward.y),
                            new Vector3(second.x + outward.x, transform.position.y + 0.18f, second.y + outward.y));
                        DrawPlanarCircle(first, EffectiveBoundaryPadding, transform.position.y + 0.18f);
                    }
                }
            }

            if (showEffectiveNavigableSamples && m_HasFieldBounds && m_HasFieldPolygon)
            {
                float area = m_FieldBounds.size.x * m_FieldBounds.size.z;
                float spacing = Mathf.Max(0.5f, navigationCellSize);
                spacing = Mathf.Max(spacing, Mathf.Sqrt(Mathf.Max(1f, area) / 5000f));
                Gizmos.color = new Color(0.1f, 0.9f, 0.85f, 0.55f);
                for (float x = m_FieldBounds.min.x; x <= m_FieldBounds.max.x; x += spacing)
                {
                    for (float z = m_FieldBounds.min.z; z <= m_FieldBounds.max.z; z += spacing)
                    {
                        Vector3 point = new Vector3(x, transform.position.y + 0.2f, z);
                        if (IsInsideErodedFencePolygon(point))
                        {
                            Gizmos.DrawCube(point, Vector3.one * Mathf.Min(fenceDebugSampleSize, spacing * 0.6f));
                        }
                    }
                }
            }

            if (showRejectedMovementSegments && m_HasRejectedMovementSegment)
            {
                Gizmos.color = new Color(1f, 0f, 0.8f, 1f);
                Gizmos.DrawLine(m_LastRejectedMovementStart, m_LastRejectedMovementTarget);
                Gizmos.DrawSphere(m_LastRejectedMovementStart, 0.16f);
                Gizmos.DrawSphere(m_LastRejectedMovementTarget, 0.16f);
            }
        }

        private static void DrawPlanarPolygon(IList<Vector2> polygon, float y)
        {
            if (polygon == null || polygon.Count < 2) return;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 first = polygon[i];
                Vector2 second = polygon[(i + 1) % polygon.Count];
                Gizmos.DrawLine(new Vector3(first.x, y, first.y), new Vector3(second.x, y, second.y));
            }
        }

        private static void DrawPlanarCircle(Vector2 center, float radius, float y)
        {
            const int segments = 20;
            Vector3 previous = new Vector3(center.x + radius, y, center.y);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 next = new Vector3(center.x + Mathf.Cos(angle) * radius, y, center.y + Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }

        private void RenderBoundaryRings(List<List<Vector3>> clusters)
        {
            int pointCount = Mathf.Max(3, boundaryRingPointCount);
            int ringCount = clusters != null ? clusters.Count : 0;

            int neededMarkers = 0;
            if (clusters != null)
            {
                for (int i = 0; i < clusters.Count; i++)
                {
                    List<Vector3> cluster = clusters[i];
                    if (cluster == null || cluster.Count == 0)
                    {
                        continue;
                    }

                    List<Vector3> hull = ComputeClusterHull(cluster);
                    neededMarkers += Mathf.Max(hull.Count, pointCount);
                }
            }

            neededMarkers = Mathf.Max(pointCount, neededMarkers);
            EnsureVisualPool(m_BoundaryVisuals, neededMarkers, boundaryPrefab, "Boundary");

            int markerIndex = 0;
            for (int clusterIndex = 0; clusterIndex < ringCount; clusterIndex++)
            {
                List<Vector3> cluster = clusters[clusterIndex];
                if (cluster == null || cluster.Count == 0)
                {
                    continue;
                }

                List<Vector3> hull = ComputeClusterHull(cluster);
                if (hull.Count < 2)
                {
                    continue;
                }

                int clusterMarkerCount = Mathf.Max(pointCount, hull.Count);

                for (int i = 0; i < clusterMarkerCount && markerIndex < m_BoundaryVisuals.Count; i++, markerIndex++)
                {
                    Transform marker = m_BoundaryVisuals[markerIndex];
                    if (marker == null)
                    {
                        continue;
                    }

                    float t = (float)i / clusterMarkerCount;
                    Vector3 markerPosition = SampleHullPerimeter(hull, t);
                    if (TryGetGroundProjectedPoint(markerPosition, out markerPosition))
                    {
                        marker.position = markerPosition;
                        marker.gameObject.SetActive(true);
                    }
                    else
                    {
                        marker.gameObject.SetActive(false);
                    }
                }
            }

            for (int i = markerIndex; i < m_BoundaryVisuals.Count; i++)
            {
                Transform marker = m_BoundaryVisuals[i];
                if (marker == null)
                {
                    continue;
                }
                marker.gameObject.SetActive(false);
            }
        }

        private List<Vector3> ComputeClusterHull(List<Vector3> points)
        {
            List<Vector2> uniquePoints = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = new Vector2(points[i].x, points[i].z);
                bool exists = false;
                for (int j = 0; j < uniquePoints.Count; j++)
                {
                    if ((uniquePoints[j] - p).sqrMagnitude < 0.0001f)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    uniquePoints.Add(p);
                }
            }

            if (uniquePoints.Count == 0)
            {
                return new List<Vector3>();
            }

            if (uniquePoints.Count <= 2)
            {
                List<Vector3> simple = new List<Vector3>(uniquePoints.Count);
                for (int i = 0; i < uniquePoints.Count; i++)
                {
                    simple.Add(new Vector3(uniquePoints[i].x, 0f, uniquePoints[i].y));
                }
                return simple;
            }

            // Monotonic chain convex hull in XZ plane
            uniquePoints.Sort((a, b) =>
            {
                int xComp = a.x.CompareTo(b.x);
                return xComp != 0 ? xComp : a.y.CompareTo(b.y);
            });

            List<Vector2> lower = new List<Vector2>();
            for (int i = 0; i < uniquePoints.Count; i++)
            {
                Vector2 p = uniquePoints[i];
                while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], p) <= 0f)
                {
                    lower.RemoveAt(lower.Count - 1);
                }
                lower.Add(p);
            }

            List<Vector2> upper = new List<Vector2>();
            for (int i = uniquePoints.Count - 1; i >= 0; i--)
            {
                Vector2 p = uniquePoints[i];
                while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], p) <= 0f)
                {
                    upper.RemoveAt(upper.Count - 1);
                }
                upper.Add(p);
            }

            if (lower.Count > 0) lower.RemoveAt(lower.Count - 1);
            if (upper.Count > 0) upper.RemoveAt(upper.Count - 1);

            List<Vector3> hull = new List<Vector3>(lower.Count + upper.Count);
            for (int i = 0; i < lower.Count; i++)
            {
                hull.Add(new Vector3(lower[i].x, 0f, lower[i].y));
            }
            for (int i = 0; i < upper.Count; i++)
            {
                hull.Add(new Vector3(upper[i].x, 0f, upper[i].y));
            }

            return hull;
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 ab = b - a;
            Vector2 ac = c - a;
            return ab.x * ac.y - ab.y * ac.x;
        }

        private Vector3 SampleHullPerimeter(List<Vector3> hull, float t)
        {
            if (hull == null || hull.Count == 0)
            {
                return Vector3.zero;
            }

            if (hull.Count == 1)
            {
                return hull[0];
            }

            float perimeter = 0f;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector3 a = hull[i];
                Vector3 b = hull[(i + 1) % hull.Count];
                perimeter += Vector3.Distance(a, b);
            }

            if (perimeter < 0.0001f)
            {
                return hull[0];
            }

            float distanceAlong = Mathf.Clamp01(t) * perimeter;
            float traveled = 0f;

            for (int i = 0; i < hull.Count; i++)
            {
                Vector3 a = hull[i];
                Vector3 b = hull[(i + 1) % hull.Count];
                float edgeLen = Vector3.Distance(a, b);
                if (traveled + edgeLen >= distanceAlong)
                {
                    float edgeT = (distanceAlong - traveled) / Mathf.Max(0.0001f, edgeLen);
                    return Vector3.Lerp(a, b, edgeT);
                }

                traveled += edgeLen;
            }

            return hull[hull.Count - 1];
        }

        private void RenderCandidateVisuals(List<Vector3> candidatePositions)
        {
            int needed = candidatePositions != null ? candidatePositions.Count : 0;
            EnsureVisualPool(m_CandidateVisuals, Mathf.Max(2, candidateCount), candidatePositionPrefab, "Candidate Position");

            for (int i = 0; i < m_CandidateVisuals.Count; i++)
            {
                Transform marker = m_CandidateVisuals[i];
                if (marker == null)
                {
                    continue;
                }

                if (i < needed)
                {
                    Vector3 markerPosition = candidatePositions[i];
                    if (TryGetGroundProjectedPoint(markerPosition, out markerPosition))
                    {
                        marker.position = markerPosition;
                        marker.gameObject.SetActive(true);
                    }
                    else
                    {
                        marker.gameObject.SetActive(false);
                    }
                }
                else
                {
                    marker.gameObject.SetActive(false);
                }
            }
        }

        private void RenderChosenVisual(Vector3 chosenPosition)
        {
            EnsureChosenVisual();
            if (m_ChosenVisual == null)
            {
                return;
            }

            Vector3 markerPosition = chosenPosition;
            if (TryGetGroundProjectedPoint(markerPosition, out markerPosition))
            {
                m_ChosenVisual.position = markerPosition;
                m_ChosenVisual.gameObject.SetActive(true);
            }
            else
            {
                m_ChosenVisual.gameObject.SetActive(false);
            }
        }

        private void RenderOriginalDesiredTargetVisual(Vector3 desiredTarget)
        {
            if (!showOriginalDesiredTargetMarker)
            {
                if (m_OriginalDesiredTargetVisual != null)
                {
                    m_OriginalDesiredTargetVisual.gameObject.SetActive(false);
                }
                return;
            }

            EnsureChosenVisual();
            if (m_OriginalDesiredTargetVisual == null)
            {
                return;
            }

            if (TryGetGroundProjectedPoint(desiredTarget, out Vector3 projectedDesiredTarget))
            {
                m_OriginalDesiredTargetVisual.position = projectedDesiredTarget;
                m_OriginalDesiredTargetVisual.gameObject.SetActive(true);
            }
            else
            {
                m_OriginalDesiredTargetVisual.gameObject.SetActive(false);
            }
        }
    }
}
