using System;
using System.Collections.Generic;
using Controller;
using UnityEngine;

namespace AutoShepherd
{
    [Serializable]
    public struct AutoShepherdObjectiveEnergyRecord
    {
        public int objectiveId;
        public double groundEnergyWh;
        public double droneEnergyWh;
    }

    public sealed class AutoShepherdPlatformEnergyTelemetry : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DogController groundRobot;
        [SerializeField] private Transform aerialCameraProxy;
        [SerializeField] private AutoShepherdTargetObjectiveController objectiveController;

        [Header("Ground platform model")]
        [SerializeField, Min(0f)] private float groundIdlePowerWatts = 40f;
        [SerializeField, Min(0f)] private float groundMovementPowerWatts = 200f;
        [SerializeField, Min(0.1f)] private float groundReferenceSpeedMetresPerSecond = 5f;
        [SerializeField, Min(0.1f)] private float groundSpeedCurveExponent = 0.8f;
        [SerializeField, Min(0f)] private float groundTurningPowerWatts = 12f;
        [SerializeField, Min(1f)] private float groundReferenceTurnRateDegreesPerSecond = 180f;
        [SerializeField, Min(0f)] private float groundMaximumPowerWatts = 250f;

        [Header("Aerial platform model")]
        [SerializeField, Min(0f)] private float aerialHoverPowerWatts = 100f;
        [SerializeField, Min(0f)] private float aerialAltitudePowerWattsPerMetre = 0.7f;
        [SerializeField, Min(0f)] private float aerialMaximumAltitudeContributionWatts = 60f;
        [SerializeField, Min(0f)] private float aerialHorizontalPowerWattsPerMetrePerSecond = 2f;
        [SerializeField, Min(0f)] private float aerialMaximumHorizontalContributionWatts = 40f;
        [SerializeField, Min(0f)] private float aerialClimbPowerWattsPerMetrePerSecond = 10f;
        [SerializeField, Min(0f)] private float aerialMaximumClimbContributionWatts = 40f;
        [SerializeField, Min(0f)] private float aerialMaximumPowerWatts = 220f;
        [SerializeField, Min(10f)] private float aerialGroundProbeDistanceMetres = 1000f;

        [Header("Sampling and recovery")]
        [SerializeField, Min(0.1f)] private float teleportSpeedThresholdMetresPerSecond = 12f;
        [SerializeField, Min(0.1f)] private float cameraTeleportSpeedThresholdMetresPerSecond = 35f;
        [SerializeField, Min(0)] private int maximumStoredObjectiveRecords = 1000;

        private readonly List<AutoShepherdObjectiveEnergyRecord> _completedObjectiveRecords = new List<AutoShepherdObjectiveEnergyRecord>();
        private Vector3 _previousGroundPosition;
        private Vector3 _previousAerialPosition;
        private Quaternion _previousGroundRotation;
        private bool _hasPreviousGroundPosition;
        private bool _hasPreviousAerialPosition;
        private bool _skipNextGroundMotionSample;
        private bool _skipNextAerialMotionSample;
        private float _previousAerialAltitudeMetres;
        private bool _objectiveActive;
        private int _currentObjectiveId;
        private int _successfulObjectiveCount;
        private int _interruptedObjectiveCount;
        private double _simulationElapsedSeconds;
        private double _groundEnergyWh;
        private double _aerialEnergyWh;
        private double _currentObjectiveStartedAtSeconds;
        private double _currentObjectiveGroundEnergyWh;
        private double _currentObjectiveAerialEnergyWh;
        private float _groundDistanceMetres;
        private float _aerialDistanceMetres;
        private float _currentObjectiveGroundDistanceMetres;
        private float _currentObjectiveAerialDistanceMetres;
        private float _groundSpeedMetresPerSecond;
        private float _aerialSpeedMetresPerSecond;
        private float _groundTurnRateDegreesPerSecond;
        private float _aerialAltitudeAboveGroundMetres;
        private float _aerialClimbRateMetresPerSecond;
        private float _groundPowerWatts;
        private float _aerialPowerWatts;
        private int _lastIntegratedFrame = -1;

        public double GroundEnergyWh => _groundEnergyWh;
        public double AerialEnergyWh => _aerialEnergyWh;
        public float GroundPowerWatts => _groundPowerWatts;
        public float AerialPowerWatts => _aerialPowerWatts;
        public float GroundSpeedMetresPerSecond => _groundSpeedMetresPerSecond;
        public float AerialSpeedMetresPerSecond => _aerialSpeedMetresPerSecond;
        public float GroundTurnRateDegreesPerSecond => _groundTurnRateDegreesPerSecond;
        public float AerialAltitudeAboveGroundMetres => _aerialAltitudeAboveGroundMetres;
        public float AerialClimbRateMetresPerSecond => _aerialClimbRateMetresPerSecond;
        public float GroundDistanceMetres => _groundDistanceMetres;
        public float AerialDistanceMetres => _aerialDistanceMetres;
        public double SimulationRuntimeSeconds => _simulationElapsedSeconds;
        public int SuccessfulGatherings => _successfulObjectiveCount;
        public int InterruptedObjectives => _interruptedObjectiveCount;
        public bool HasActiveObjective => _objectiveActive;
        public int CurrentObjectiveId => _currentObjectiveId;
        public double CurrentObjectiveGroundEnergyWh => _currentObjectiveGroundEnergyWh;
        public double CurrentObjectiveAerialEnergyWh => _currentObjectiveAerialEnergyWh;
        public float CurrentObjectiveGroundDistanceMetres => _currentObjectiveGroundDistanceMetres;
        public float CurrentObjectiveAerialDistanceMetres => _currentObjectiveAerialDistanceMetres;
        public IReadOnlyList<AutoShepherdObjectiveEnergyRecord> CompletedObjectiveRecords => _completedObjectiveRecords;

        private void OnValidate()
        {
            groundIdlePowerWatts = Mathf.Max(0f, groundIdlePowerWatts);
            groundMovementPowerWatts = Mathf.Max(0f, groundMovementPowerWatts);
            groundReferenceSpeedMetresPerSecond = Mathf.Max(0.1f, groundReferenceSpeedMetresPerSecond);
            groundSpeedCurveExponent = Mathf.Max(0.1f, groundSpeedCurveExponent);
            groundTurningPowerWatts = Mathf.Max(0f, groundTurningPowerWatts);
            groundReferenceTurnRateDegreesPerSecond = Mathf.Max(1f, groundReferenceTurnRateDegreesPerSecond);
            groundMaximumPowerWatts = Mathf.Max(groundIdlePowerWatts, groundMaximumPowerWatts);
            aerialHoverPowerWatts = Mathf.Max(0f, aerialHoverPowerWatts);
            aerialAltitudePowerWattsPerMetre = Mathf.Max(0f, aerialAltitudePowerWattsPerMetre);
            aerialMaximumAltitudeContributionWatts = Mathf.Max(0f, aerialMaximumAltitudeContributionWatts);
            aerialHorizontalPowerWattsPerMetrePerSecond = Mathf.Max(0f, aerialHorizontalPowerWattsPerMetrePerSecond);
            aerialMaximumHorizontalContributionWatts = Mathf.Max(0f, aerialMaximumHorizontalContributionWatts);
            aerialClimbPowerWattsPerMetrePerSecond = Mathf.Max(0f, aerialClimbPowerWattsPerMetrePerSecond);
            aerialMaximumClimbContributionWatts = Mathf.Max(0f, aerialMaximumClimbContributionWatts);
            aerialMaximumPowerWatts = Mathf.Max(aerialHoverPowerWatts, aerialMaximumPowerWatts);
            aerialGroundProbeDistanceMetres = Mathf.Max(10f, aerialGroundProbeDistanceMetres);
            teleportSpeedThresholdMetresPerSecond = Mathf.Max(0.1f, teleportSpeedThresholdMetresPerSecond);
            cameraTeleportSpeedThresholdMetresPerSecond = Mathf.Max(0.1f, cameraTeleportSpeedThresholdMetresPerSecond);
            maximumStoredObjectiveRecords = Mathf.Max(0, maximumStoredObjectiveRecords);
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeToObjective();
        }

        private void Start()
        {
            ResetSession();
            if (objectiveController != null && objectiveController.IsCurrentObjectiveActive)
            {
                BeginObjective(objectiveController.ActiveObjectiveId);
            }
        }

        private void OnDisable()
        {
            if (objectiveController != null)
            {
                objectiveController.ObjectiveStarted -= OnObjectiveStarted;
                objectiveController.ObjectiveCompleted -= OnObjectiveCompleted;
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.EnergyTelemetry, startedAt);
            }
        }

        private void UpdateCore()
        {
            AccumulateSimulationEnergy(Time.deltaTime, Time.frameCount);
        }

        public void ConfigureReferences(DogController dog, Transform aerialProxy, AutoShepherdTargetObjectiveController objective)
        {
            if (objectiveController != null)
            {
                objectiveController.ObjectiveStarted -= OnObjectiveStarted;
                objectiveController.ObjectiveCompleted -= OnObjectiveCompleted;
            }

            groundRobot = dog;
            aerialCameraProxy = aerialProxy;
            objectiveController = objective;
            SubscribeToObjective();
        }

        public void ResetSession()
        {
            _simulationElapsedSeconds = 0d;
            _groundEnergyWh = 0d;
            _aerialEnergyWh = 0d;
            _groundDistanceMetres = 0f;
            _aerialDistanceMetres = 0f;
            _groundSpeedMetresPerSecond = 0f;
            _aerialSpeedMetresPerSecond = 0f;
            _groundTurnRateDegreesPerSecond = 0f;
            _aerialAltitudeAboveGroundMetres = 0f;
            _aerialClimbRateMetresPerSecond = 0f;
            _groundPowerWatts = 0f;
            _aerialPowerWatts = 0f;
            _successfulObjectiveCount = 0;
            _interruptedObjectiveCount = 0;
            _completedObjectiveRecords.Clear();
            _objectiveActive = false;
            _currentObjectiveId = 0;
            _currentObjectiveGroundEnergyWh = 0d;
            _currentObjectiveAerialEnergyWh = 0d;
            _currentObjectiveGroundDistanceMetres = 0f;
            _currentObjectiveAerialDistanceMetres = 0f;
            _currentObjectiveStartedAtSeconds = 0d;
            _lastIntegratedFrame = -1;
            ResetMovementBaselines(false);
        }

        public void ResetMovementBaselines()
        {
            ResetMovementBaselines(true);
        }

        public void BeginObjective(int objectiveId)
        {
            if (objectiveId <= 0 || (_objectiveActive && _currentObjectiveId == objectiveId))
            {
                return;
            }

            if (_objectiveActive)
            {
                _interruptedObjectiveCount++;
            }

            _currentObjectiveId = objectiveId;
            _currentObjectiveStartedAtSeconds = _simulationElapsedSeconds;
            _currentObjectiveGroundEnergyWh = 0d;
            _currentObjectiveAerialEnergyWh = 0d;
            _currentObjectiveGroundDistanceMetres = 0f;
            _currentObjectiveAerialDistanceMetres = 0f;
            _objectiveActive = true;
        }

        public static float EstimateGroundPowerWatts(
            float speed,
            float turnRateDegreesPerSecond,
            float idleWatts = 40f,
            float movementWatts = 200f,
            float referenceSpeed = 5f,
            float speedExponent = 0.8f,
            float turningWatts = 12f,
            float referenceTurnRate = 180f,
            float maximumPowerWatts = 250f)
        {
            float normalizedSpeed = Mathf.Clamp01(speed / Mathf.Max(0.1f, referenceSpeed));
            float movement = Mathf.Max(0f, movementWatts) * Mathf.Pow(normalizedSpeed, Mathf.Max(0.1f, speedExponent));
            float turning = Mathf.Max(0f, turningWatts) * Mathf.Clamp01(turnRateDegreesPerSecond / Mathf.Max(1f, referenceTurnRate));
            return Mathf.Min(Mathf.Max(0f, maximumPowerWatts), Mathf.Max(0f, idleWatts) + movement + turning);
        }

        public static float EstimateAerialPowerWatts(
            float altitudeAboveGroundMetres,
            float horizontalSpeed,
            float climbRate,
            float hoverWatts = 100f,
            float altitudeWattsPerMetre = 0.7f,
            float maximumAltitudeContributionWatts = 60f,
            float horizontalWattsPerMetrePerSecond = 2f,
            float maximumHorizontalContributionWatts = 40f,
            float climbWattsPerMetrePerSecond = 10f,
            float maximumClimbContributionWatts = 40f,
            float maximumPowerWatts = 220f)
        {
            float altitudeContribution = Mathf.Clamp(altitudeAboveGroundMetres, 0f, 1000f) * Mathf.Max(0f, altitudeWattsPerMetre);
            float horizontalContribution = Mathf.Max(0f, horizontalSpeed) * Mathf.Max(0f, horizontalWattsPerMetrePerSecond);
            float climbContribution = Mathf.Max(0f, climbRate) * Mathf.Max(0f, climbWattsPerMetrePerSecond);
            float power = Mathf.Max(0f, hoverWatts) +
                Mathf.Min(Mathf.Max(0f, maximumAltitudeContributionWatts), altitudeContribution) +
                Mathf.Min(Mathf.Max(0f, maximumHorizontalContributionWatts), horizontalContribution) +
                Mathf.Min(Mathf.Max(0f, maximumClimbContributionWatts), climbContribution);
            return Mathf.Min(Mathf.Max(0f, maximumPowerWatts), power);
        }

        public static double IntegrateEnergyWattHours(double powerWatts, double elapsedSimulationSeconds)
        {
            return Math.Max(0d, powerWatts) * Math.Max(0d, elapsedSimulationSeconds) / 3600d;
        }

        public static string FormatEnergy(double wattHours)
        {
            wattHours = Math.Max(0d, wattHours);
            return wattHours >= 1000d ? $"{wattHours / 1000d:0.00} kWh" : $"{wattHours:0.0} Wh";
        }

        public static string FormatPower(float watts)
        {
            return $"{Mathf.Max(0f, watts):0} W";
        }

        public void AccumulateSimulationEnergy(float deltaTime, int frame)
        {
            if (deltaTime <= 0f || frame == _lastIntegratedFrame)
            {
                return;
            }

            _lastIntegratedFrame = frame;
            _simulationElapsedSeconds += deltaTime;
            SampleGroundMotion(deltaTime);
            SampleAerialMotion(deltaTime);

            _groundPowerWatts = groundRobot != null && groundRobot.gameObject.activeInHierarchy
                ? EstimateGroundPowerWatts(_groundSpeedMetresPerSecond, _groundTurnRateDegreesPerSecond,
                    groundIdlePowerWatts, groundMovementPowerWatts, groundReferenceSpeedMetresPerSecond,
                    groundSpeedCurveExponent, groundTurningPowerWatts, groundReferenceTurnRateDegreesPerSecond,
                    groundMaximumPowerWatts)
                : 0f;
            _aerialPowerWatts = aerialCameraProxy != null && aerialCameraProxy.gameObject.activeInHierarchy
                ? EstimateAerialPowerWatts(_aerialAltitudeAboveGroundMetres, _aerialSpeedMetresPerSecond,
                    _aerialClimbRateMetresPerSecond, aerialHoverPowerWatts, aerialAltitudePowerWattsPerMetre,
                    aerialMaximumAltitudeContributionWatts, aerialHorizontalPowerWattsPerMetrePerSecond,
                    aerialMaximumHorizontalContributionWatts, aerialClimbPowerWattsPerMetrePerSecond,
                    aerialMaximumClimbContributionWatts, aerialMaximumPowerWatts)
                : 0f;

            double groundIncrement = IntegrateEnergyWattHours(_groundPowerWatts, deltaTime);
            double aerialIncrement = IntegrateEnergyWattHours(_aerialPowerWatts, deltaTime);
            _groundEnergyWh += groundIncrement;
            _aerialEnergyWh += aerialIncrement;
            if (_objectiveActive)
            {
                _currentObjectiveGroundEnergyWh += groundIncrement;
                _currentObjectiveAerialEnergyWh += aerialIncrement;
            }
        }

        private void SampleGroundMotion(float deltaTime)
        {
            _groundSpeedMetresPerSecond = 0f;
            _groundTurnRateDegreesPerSecond = 0f;
            if (groundRobot == null || !groundRobot.gameObject.activeInHierarchy)
            {
                _hasPreviousGroundPosition = false;
                return;
            }

            Vector3 position = groundRobot.transform.position;
            Quaternion rotation = groundRobot.transform.rotation;
            if (!_hasPreviousGroundPosition || _skipNextGroundMotionSample)
            {
                _previousGroundPosition = position;
                _previousGroundRotation = rotation;
                _hasPreviousGroundPosition = true;
                _skipNextGroundMotionSample = false;
                return;
            }

            float distance = PlanarDistance(position, _previousGroundPosition);
            float turnRate = Quaternion.Angle(_previousGroundRotation, rotation) / Mathf.Max(0.0001f, deltaTime);
            _previousGroundPosition = position;
            _previousGroundRotation = rotation;
            float speed = distance / Mathf.Max(0.0001f, deltaTime);
            if (speed > teleportSpeedThresholdMetresPerSecond)
            {
                return;
            }

            _groundDistanceMetres += distance;
            _groundSpeedMetresPerSecond = speed;
            _groundTurnRateDegreesPerSecond = turnRate;
            if (_objectiveActive)
            {
                _currentObjectiveGroundDistanceMetres += distance;
            }
        }

        private void SampleAerialMotion(float deltaTime)
        {
            _aerialSpeedMetresPerSecond = 0f;
            if (aerialCameraProxy == null || !aerialCameraProxy.gameObject.activeInHierarchy)
            {
                _hasPreviousAerialPosition = false;
                return;
            }

            Vector3 position = aerialCameraProxy.position;
            float terrainHeight = SampleTerrainHeight(position);
            float altitude = Mathf.Max(0f, position.y - terrainHeight);
            if (!_hasPreviousAerialPosition || _skipNextAerialMotionSample)
            {
                _previousAerialPosition = position;
                _previousAerialAltitudeMetres = altitude;
                _aerialAltitudeAboveGroundMetres = altitude;
                _hasPreviousAerialPosition = true;
                _skipNextAerialMotionSample = false;
                return;
            }

            float distance = PlanarDistance(position, _previousAerialPosition);
            float altitudeDelta = altitude - _previousAerialAltitudeMetres;
            _previousAerialPosition = position;
            _previousAerialAltitudeMetres = altitude;
            _aerialAltitudeAboveGroundMetres = altitude;
            float speed = distance / Mathf.Max(0.0001f, deltaTime);
            float climbRate = altitudeDelta / Mathf.Max(0.0001f, deltaTime);
            float totalSpeed = Mathf.Sqrt(speed * speed + climbRate * climbRate);
            if (totalSpeed > cameraTeleportSpeedThresholdMetresPerSecond)
            {
                _aerialClimbRateMetresPerSecond = 0f;
                return;
            }

            _aerialDistanceMetres += distance;
            _aerialSpeedMetresPerSecond = speed;
            _aerialClimbRateMetresPerSecond = climbRate;
            if (_objectiveActive)
            {
                _currentObjectiveAerialDistanceMetres += distance;
            }
        }

        private void OnObjectiveStarted(int objectiveId)
        {
            BeginObjective(objectiveId);
        }

        private void OnObjectiveCompleted(int completedObjectiveId)
        {
            AccumulateSimulationEnergy(Time.deltaTime, Time.frameCount);
            if (!_objectiveActive || _currentObjectiveId != completedObjectiveId || completedObjectiveId <= _successfulObjectiveCount)
            {
                return;
            }

            AutoShepherdObjectiveEnergyRecord record = new AutoShepherdObjectiveEnergyRecord
            {
                objectiveId = completedObjectiveId,
                groundEnergyWh = _currentObjectiveGroundEnergyWh,
                droneEnergyWh = _currentObjectiveAerialEnergyWh
            };

            _successfulObjectiveCount++;
            if (maximumStoredObjectiveRecords > 0)
            {
                _completedObjectiveRecords.Add(record);
                if (_completedObjectiveRecords.Count > maximumStoredObjectiveRecords)
                {
                    _completedObjectiveRecords.RemoveAt(0);
                }
            }

            _objectiveActive = false;
        }

        private void ResolveReferences()
        {
            if (groundRobot == null)
            {
                groundRobot = FindFirstObjectByType<DogController>(FindObjectsInactive.Exclude);
            }

            if (aerialCameraProxy == null)
            {
                GameObject aerialCamera = GameObject.Find("Camera-Drone");
                if (aerialCamera != null)
                {
                    aerialCameraProxy = aerialCamera.transform;
                }
            }

            if (objectiveController == null)
            {
                objectiveController = FindFirstObjectByType<AutoShepherdTargetObjectiveController>(FindObjectsInactive.Exclude);
            }
        }

        private void SubscribeToObjective()
        {
            if (objectiveController == null)
            {
                return;
            }

            objectiveController.ObjectiveStarted -= OnObjectiveStarted;
            objectiveController.ObjectiveCompleted -= OnObjectiveCompleted;
            objectiveController.ObjectiveStarted += OnObjectiveStarted;
            objectiveController.ObjectiveCompleted += OnObjectiveCompleted;
        }

        private void ResetMovementBaselines(bool skipNextSample)
        {
            _hasPreviousGroundPosition = groundRobot != null && groundRobot.gameObject.activeInHierarchy;
            if (_hasPreviousGroundPosition)
            {
                _previousGroundPosition = groundRobot.transform.position;
                _previousGroundRotation = groundRobot.transform.rotation;
            }

            _hasPreviousAerialPosition = aerialCameraProxy != null && aerialCameraProxy.gameObject.activeInHierarchy;
            if (_hasPreviousAerialPosition)
            {
                _previousAerialPosition = aerialCameraProxy.position;
                _previousAerialAltitudeMetres = Mathf.Max(0f, aerialCameraProxy.position.y - SampleTerrainHeight(aerialCameraProxy.position));
                _aerialAltitudeAboveGroundMetres = _previousAerialAltitudeMetres;
            }

            _skipNextGroundMotionSample = skipNextSample;
            _skipNextAerialMotionSample = skipNextSample;
            _groundSpeedMetresPerSecond = 0f;
            _aerialSpeedMetresPerSecond = 0f;
            _groundTurnRateDegreesPerSecond = 0f;
            _aerialClimbRateMetresPerSecond = 0f;
        }

        private float SampleTerrainHeight(Vector3 position)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                return terrain.SampleHeight(position) + terrain.transform.position.y;
            }

            Vector3 origin = position + Vector3.up * 2f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, aerialGroundProbeDistanceMetres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearestDistance = float.PositiveInfinity;
            float groundHeight = 0f;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider collider = hits[i].collider;
                if (collider == null || IsNonGroundSurface(collider) || hits[i].distance >= nearestDistance)
                {
                    continue;
                }

                nearestDistance = hits[i].distance;
                groundHeight = hits[i].point.y;
            }

            return groundHeight;
        }

        private bool IsNonGroundSurface(Collider collider)
        {
            if (collider.isTrigger || (groundRobot != null && collider.transform.IsChildOf(groundRobot.transform)))
            {
                return true;
            }

            Transform root = collider.transform;
            while (root != null)
            {
                if (root.CompareTag("Fence") || root.CompareTag("Sheep") || root.CompareTag("Dog") || root.CompareTag("Goal"))
                {
                    return true;
                }
                root = root.parent;
            }

            return false;
        }

        private static float PlanarDistance(Vector3 first, Vector3 second)
        {
            first.y = 0f;
            second.y = 0f;
            return Vector3.Distance(first, second);
        }
    }
}