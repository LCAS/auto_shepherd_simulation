using AutoShepherd;
using UnityEngine;

namespace Controller
{
    [RequireComponent(typeof(CreatureMover))]
    public class DogController : MonoBehaviour
    {
        [Header("Dog Movement")]
        [SerializeField] private float closeEnoughDistance = 1f;
        [SerializeField] private bool stopWhenArrived = true;
        [SerializeField] private float dogSpeedMultiplier = 2f;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;
        [SerializeField] private float debugLogInterval = 1f;

        private CreatureMover m_Mover;
        private Vector2 m_Axis;
        private bool m_IsRun;
        private bool m_IsJump;
        private Vector3 m_Target;
        private bool m_HasTarget;
        private bool m_StopAtCurrentTarget = true;
        private bool m_NavigationCommandPending;
        private float m_NavigationSpeedMultiplier = 1f;
        private float m_NextDebugLogTime;
        private bool m_LoggedMissingMover;
        private Control m_NavigationGuard;

        public Vector3 CurrentTarget => m_Target;
        public bool HasTarget => m_HasTarget;
        public float CloseEnoughDistance => closeEnoughDistance;

        private void Awake()
        {
            m_Mover = GetComponent<CreatureMover>();
            m_NavigationGuard = FindFirstObjectByType<Control>();

            if (m_Mover != null)
            {
                m_Mover.SetSpeedMultiplier(Mathf.Max(0.01f, dogSpeedMultiplier));
            }
            m_StopAtCurrentTarget = stopWhenArrived;

            if (enableDebugLogs)
            {
                if (m_Mover == null)
                {
                    Debug.LogWarning("[DogController] CreatureMover component is missing.", this);
                }
                else
                {
                    Debug.Log($"[DogController] Ready on '{name}'. closeEnoughDistance={closeEnoughDistance}, stopWhenArrived={stopWhenArrived}", this);
                }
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.DogController, startedAt);
            }
        }

        private void UpdateCore()
        {
            if (m_Mover == null && !m_LoggedMissingMover)
            {
                m_LoggedMissingMover = true;
                if (enableDebugLogs)
                {
                    Debug.LogWarning("[DogController] Cannot drive dog because CreatureMover is null.", this);
                }
            }

            if (m_HasTarget)
            {
                DriveTowardsTarget(m_Target);

                if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
                {
                    float distance = Vector3.Distance(transform.position, m_Target);
                    Debug.Log($"[DogController] Moving to target {m_Target}. distance={distance:F2}", this);
                    m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
                }

                if (Vector3.Distance(transform.position, m_Target) <= closeEnoughDistance && m_StopAtCurrentTarget)
                {
                    ClearTarget();
                }

                return;
            }

            HandleManualInput();
        }

        public void SetTarget(Vector3 target)
        {
            SetNavigationTarget(target, stopWhenArrived);
        }

        public bool SetNavigationTarget(Vector3 target, bool stopAtTarget)
        {
            if (m_HasTarget && (m_Target - target).sqrMagnitude <= 0.04f)
            {
                m_Target = target;
                m_StopAtCurrentTarget = stopAtTarget;
            return true;
            }

            if (m_NavigationGuard == null)
            {
                m_NavigationGuard = FindFirstObjectByType<Control>();
            }

            string rejectionReason = "navigation guard unavailable";
            if (m_NavigationGuard == null || !m_NavigationGuard.TryValidateMovementTarget(transform.position, target, out rejectionReason))
            {
                if (!m_HasTarget)
                {
                    ClearTarget();
                }
                m_NavigationGuard?.NotifyMovementRejected(transform.position, target, rejectionReason ?? "navigation guard unavailable");
                return false;
            }

            m_Target = target;
            m_HasTarget = true;
            m_StopAtCurrentTarget = stopAtTarget;
            m_NavigationCommandPending = true;

            if (enableDebugLogs)
            {
                Debug.Log($"[DogController] New target set to {target}", this);
            }
            return true;
        }

        public void ClearTarget()
        {
            m_HasTarget = false;
            m_NavigationCommandPending = false;
            m_StopAtCurrentTarget = stopWhenArrived;
            m_NavigationSpeedMultiplier = 1f;
            m_Mover?.SetSpeedMultiplier(Mathf.Max(0.01f, dogSpeedMultiplier));
            SetIdleInput();

            if (enableDebugLogs)
            {
                Debug.Log("[DogController] Target cleared.", this);
            }
        }

        public void ResetAt(Vector3 position)
        {
            CharacterController characterController = GetComponent<CharacterController>();
            bool wasEnabled = characterController != null && characterController.enabled;
            if (wasEnabled)
            {
                characterController.enabled = false;
            }

            transform.position = position;

            if (wasEnabled)
            {
                characterController.enabled = true;
            }

            ClearTarget();
        }

        private void DriveTowardsTarget(Vector3 destination)
        {
            m_Axis = new Vector2(0f, 1f);
            m_IsRun = true;
            m_IsJump = false;

            if (m_Mover != null)
            {
                m_Mover.SetInput(in m_Axis, in destination, in m_IsRun, m_IsJump);
                if (m_NavigationCommandPending)
                {
                    m_NavigationGuard?.RecordMovementCommandIssued(destination);
                    m_NavigationCommandPending = false;
                }
            }
        }

        public void SetFlockTraversalMode(bool enabled, float speedMultiplier = 0.75f)
        {
            float multiplier = enabled ? Mathf.Clamp(speedMultiplier, 0.1f, 1f) : 1f;
            if (Mathf.Approximately(multiplier, m_NavigationSpeedMultiplier)) return;
            m_NavigationSpeedMultiplier = multiplier;
            m_Mover?.SetSpeedMultiplier(Mathf.Max(0.01f, dogSpeedMultiplier * m_NavigationSpeedMultiplier));
        }

        private void HandleManualInput()
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            if (Mathf.Abs(horizontal) < 0.01f && Mathf.Abs(vertical) < 0.01f)
            {
                SetIdleInput();
                return;
            }

            m_Axis = new Vector2(horizontal, vertical);
            if (m_Axis.sqrMagnitude > 1f)
            {
                m_Axis.Normalize();
            }

            m_Target = transform.position + transform.forward;
            m_IsRun = Input.GetKey(KeyCode.LeftShift) || vertical > 0.5f;
            m_IsJump = false;

            if (enableDebugLogs && Time.time >= m_NextDebugLogTime)
            {
                Debug.Log($"[DogController] Manual input axis=({m_Axis.x:F2},{m_Axis.y:F2}), run={m_IsRun}", this);
                m_NextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);
            }

            if (m_Mover != null)
            {
                m_Mover.SetInput(in m_Axis, in m_Target, in m_IsRun, m_IsJump);
            }
        }

        private void SetIdleInput()
        {
            m_Axis = Vector2.zero;
            m_IsRun = false;
            m_IsJump = false;
            Vector3 idleTarget = transform.position;

            if (m_Mover != null)
            {
                m_Mover.SetInput(in m_Axis, in idleTarget, in m_IsRun, m_IsJump);
            }
        }

    }
}

