using System;
using AutoShepherd;
using UnityEditor;
using UnityEngine;

namespace Controller
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Animator))]
    [DisallowMultipleComponent]
    public class CreatureMover : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField]
        private float m_WalkSpeed = 1f;
        [SerializeField]
        private float m_RunSpeed = 4f;
        [SerializeField, Range(0f, 360f)]
        private float m_RotateSpeed = 90f;
        [SerializeField, Range(0.1f, 1f)]
        private float m_MinimumMovementWhileTurning = 0.25f;
        [SerializeField]
        private Space m_Space = Space.Self;
        [SerializeField]
        private float m_JumpHeight = 5f;

        [Header("Animator")]
        [SerializeField]
        private string m_VerticalID = "Vert";
        [SerializeField]
        private string m_StateID = "State";
        [SerializeField, Min(0f)]
        private float m_AnimationIdleGracePeriod = 0.35f;
        [SerializeField]
        private LookWeight m_LookWeight = new(1f, 0.3f, 0.7f, 1f);

    #if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Header("Development Movement Diagnostics")]
        [SerializeField] private bool m_ShowMovementDiagnostics;
        [SerializeField, Min(0.1f)] private float m_DiagnosticArrowLength = 2f;
        [SerializeField, Min(0.1f)] private float m_ReverseAlignmentDuration = 0.6f;
        [SerializeField, Range(-1f, 0f)] private float m_ReverseAlignmentDotThreshold = -0.5f;
        [SerializeField, Min(0.1f)] private float m_DiagnosticLogInterval = 2f;
        private Vector3 m_LastActualHorizontalDisplacement;
        private Vector3 m_AlignmentSampleTarget;
        private float m_NegativeAlignmentDuration;
        private float m_NextMovementDiagnosticLogTime;
        private bool m_HasAlignmentSampleTarget;
    #endif

        private Transform m_Transform;
        private CharacterController m_Controller;
        private Animator m_Animator;

        private MovementHandler m_Movement;
        private AnimationHandler m_Animation;

        private Vector2 m_Axis;
        private Vector3 m_Target;
        private bool m_IsRun;
        private DogController m_DogController;

        private bool m_IsMoving;
        private float m_SpeedMultiplier = 1f;
        private Control m_NavigationGuard;

        public Vector2 Axis => m_Axis;
        public Vector3 Target => m_Target;
        public bool IsRun => m_IsRun;

        public float SpeedMultiplier => m_SpeedMultiplier;

        private void OnValidate()
        {
            m_WalkSpeed = Mathf.Max(m_WalkSpeed, 0f);
            m_RunSpeed = Mathf.Max(m_RunSpeed, m_WalkSpeed);
            m_MinimumMovementWhileTurning = Mathf.Clamp(m_MinimumMovementWhileTurning, 0.1f, 1f);

            m_Movement?.SetStats(m_WalkSpeed / 3.6f, m_RunSpeed / 3.6f, m_RotateSpeed, m_JumpHeight, m_Space);
        }

        private void Awake()
        {
            m_Transform = transform;
            m_Controller = GetComponent<CharacterController>();
            m_Animator = GetComponent<Animator>();
            m_DogController = GetComponent<DogController>();
            m_NavigationGuard = FindFirstObjectByType<Control>();

            m_Movement = new MovementHandler(m_Controller, m_Transform, m_WalkSpeed, m_RunSpeed, m_RotateSpeed, m_JumpHeight, m_Space, m_MinimumMovementWhileTurning);
            m_Animation = new AnimationHandler(m_Animator, m_VerticalID, m_StateID, m_AnimationIdleGracePeriod);
            m_Movement.SetSpeedMultiplier(m_SpeedMultiplier);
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
                AutoShepherdLoopDiagnostics.Record(AutoShepherdLoopComponent.CreatureMover, startedAt);
            }
        }

        private void UpdateCore()
        {
            if (m_NavigationGuard == null)
            {
                m_NavigationGuard = FindFirstObjectByType<Control>();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Vector3 positionBeforeMove = m_ShowMovementDiagnostics ? m_Transform.position : Vector3.zero;
            Vector3 moverTargetBeforeMove = m_Target;
            Vector3 controllerTargetBeforeMove = m_DogController != null ? m_DogController.CurrentTarget : m_Target;
#endif
            bool hasNavigationTarget = m_DogController != null && m_DogController.HasTarget;
            m_Movement.Move(Time.deltaTime, in m_Axis, in m_Target, m_IsRun, m_IsMoving,
                hasNavigationTarget, m_NavigationGuard, out var animAxis, out var isAir);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (m_ShowMovementDiagnostics)
            {
                m_LastActualHorizontalDisplacement = m_Transform.position - positionBeforeMove;
                m_LastActualHorizontalDisplacement.y = 0f;
                UpdateMovementAlignmentDiagnostic(
                    Time.deltaTime, positionBeforeMove, moverTargetBeforeMove, controllerTargetBeforeMove);
            }
#endif
            m_Animation.Animate(in animAxis, m_IsRun ? 1f : 0f, Time.deltaTime);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void UpdateMovementAlignmentDiagnostic(
            float deltaTime, Vector3 positionBeforeMove, Vector3 moverTarget, Vector3 controllerTarget)
        {
            if (m_DogController == null || !m_DogController.HasTarget)
            {
                m_NegativeAlignmentDuration = 0f;
                m_HasAlignmentSampleTarget = false;
                return;
            }

            Vector3 desiredDirection = moverTarget - positionBeforeMove;
            desiredDirection.y = 0f;
            if (desiredDirection.sqrMagnitude < 0.0001f)
            {
                m_NegativeAlignmentDuration = 0f;
                m_HasAlignmentSampleTarget = false;
                return;
            }

            if (m_LastActualHorizontalDisplacement.sqrMagnitude < 0.0004f)
            {
                m_NegativeAlignmentDuration = 0f;
                m_HasAlignmentSampleTarget = false;
                if (Time.time >= m_NextMovementDiagnosticLogTime)
                {
                    string controllerState = m_Controller == null
                        ? "missing"
                        : $"enabled={m_Controller.enabled}, grounded={m_Controller.isGrounded}, " +
                            $"collisionFlags={m_Controller.collisionFlags}, velocity={m_Controller.velocity}";
                    Debug.LogWarning(
                        $"[CreatureMover][NoProgress] frame={Time.frameCount}, simTime={Time.time:F2}s, " +
                        $"position={m_Transform.position}, axis={m_Axis}, run={m_IsRun}, speedMultiplier={m_SpeedMultiplier:F2}, " +
                        $"movementSpace={m_Movement.MovementSpace}, moverTarget={moverTarget}, controllerTarget={controllerTarget}, " +
                        $"targetDistance={desiredDirection.magnitude:F2}m, targetDelta={Vector3.Distance(moverTarget, controllerTarget):F2}m, " +
                        $"characterController[{controllerState}]", this);
                    m_NextMovementDiagnosticLogTime = Time.time + Mathf.Max(0.1f, m_DiagnosticLogInterval);
                }
                return;
            }

            if (m_Axis.y <= 0.5f || Mathf.Abs(m_Axis.x) > 0.1f)
            {
                m_NegativeAlignmentDuration = 0f;
                m_HasAlignmentSampleTarget = false;
                return;
            }

            if (!m_HasAlignmentSampleTarget ||
                (moverTarget - m_AlignmentSampleTarget).sqrMagnitude > 0.25f)
            {
                m_AlignmentSampleTarget = moverTarget;
                m_HasAlignmentSampleTarget = true;
                m_NegativeAlignmentDuration = 0f;
            }

            float alignment = Vector3.Dot(desiredDirection.normalized, m_LastActualHorizontalDisplacement.normalized);
            Vector3 controllerDesiredDirection = controllerTarget - positionBeforeMove;
            controllerDesiredDirection.y = 0f;
            float controllerAlignment = controllerDesiredDirection.sqrMagnitude > 0.0001f
                ? Vector3.Dot(controllerDesiredDirection.normalized, m_LastActualHorizontalDisplacement.normalized)
                : 0f;
            Vector3 rootForward = m_Transform.forward;
            rootForward.y = 0f;
            float facingAlignment = rootForward.sqrMagnitude > 0.0001f
                ? Vector3.Dot(desiredDirection.normalized, rootForward.normalized)
                : 0f;
            bool negativeAlignment = alignment <= m_ReverseAlignmentDotThreshold;
            if (negativeAlignment)
            {
                m_NegativeAlignmentDuration += Mathf.Max(0f, deltaTime);
            }
            else
            {
                m_NegativeAlignmentDuration = 0f;
            }

            if (Time.time >= m_NextMovementDiagnosticLogTime)
            {
                float actualSpeed = m_LastActualHorizontalDisplacement.magnitude / Mathf.Max(0.0001f, deltaTime);
                string message =
                    $"[CreatureMover][Direction] movementDot={alignment:F2}, controllerMovementDot={controllerAlignment:F2}, facingDot={facingAlignment:F2}, " +
                    $"desired={desiredDirection.normalized}, actual={m_LastActualHorizontalDisplacement.normalized}, rootForward={rootForward.normalized}, " +
                    $"axis={m_Axis}, space={m_Movement.MovementSpace}, speed={actualSpeed:F2}m/s, " +
                    $"moverTarget={moverTarget}, controllerTarget={controllerTarget}, " +
                    $"targetDistanceBefore={Vector3.Distance(positionBeforeMove, moverTarget):F2}m, " +
                    $"targetDistanceAfter={Vector3.Distance(m_Transform.position, moverTarget):F2}m, " +
                    $"targetDelta={Vector3.Distance(moverTarget, controllerTarget):F2}m";
                if (negativeAlignment && m_NegativeAlignmentDuration >= m_ReverseAlignmentDuration)
                {
                    Debug.LogWarning($"{message}, negativeFor={m_NegativeAlignmentDuration:F2}s.", this);
                }
                else
                {
                    Debug.Log(message, this);
                }

                m_NextMovementDiagnosticLogTime = Time.time + Mathf.Max(0.1f, m_DiagnosticLogInterval);
            }
        }

        private void OnDrawGizmos()
        {
            if (!m_ShowMovementDiagnostics)
            {
                return;
            }

            DogController dogController = m_DogController != null ? m_DogController : GetComponent<DogController>();
            Vector3 origin = transform.position + Vector3.up * 0.7f;
            Vector3 rootForward = transform.forward;
            rootForward.y = 0f;
            DrawMovementArrow(origin, rootForward, Color.blue);

            if (dogController == null || !dogController.HasTarget)
            {
                return;
            }

            Vector3 target = dogController.CurrentTarget;
            Vector3 desiredDirection = target - transform.position;
            desiredDirection.y = 0f;
            DrawMovementArrow(origin, desiredDirection, Color.green);
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(target + Vector3.up * 0.15f, 0.18f);

            if (m_LastActualHorizontalDisplacement.sqrMagnitude > 0.0001f)
            {
                DrawMovementArrow(origin, m_LastActualHorizontalDisplacement, new Color(1f, 0.5f, 0f, 1f));
            }
        }

        private void DrawMovementArrow(Vector3 origin, Vector3 direction, Color color)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 forward = direction.normalized;
            Vector3 tip = origin + forward * Mathf.Max(0.1f, m_DiagnosticArrowLength);
            Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
            Gizmos.color = color;
            Gizmos.DrawLine(origin, tip);
            Gizmos.DrawLine(tip, tip - forward * 0.3f + side * 0.16f);
            Gizmos.DrawLine(tip, tip - forward * 0.3f - side * 0.16f);
        }
#endif

        private void OnAnimatorIK()
        {
            m_Animation.AnimateIK(in m_Target, m_LookWeight);
        }

        public void SetInput(in Vector2 axis, in Vector3 target, in bool isRun, in bool isJump)
        {
            m_Axis = axis;
            m_Target = target;
            m_IsRun = isRun;

            if (m_Axis.sqrMagnitude < Mathf.Epsilon)
            {
                m_Axis = Vector2.zero;
                m_IsMoving = false;
            }
            else
            {
                m_Axis = Vector3.ClampMagnitude(m_Axis, 1f);
                m_IsMoving = true;
            }
        }

        public void SetSpeedMultiplier(float speedMultiplier)
        {
            m_SpeedMultiplier = Mathf.Max(0.01f, speedMultiplier);
            m_Movement?.SetSpeedMultiplier(m_SpeedMultiplier);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if(hit.normal.y > m_Controller.stepOffset)
            {
                m_Movement.SetSurface(hit.normal);
            }
        }

        [Serializable]
        private struct LookWeight
        {
            public float weight;
            public float body;
            public float head;
            public float eyes;

            public LookWeight(float weight, float body, float head, float eyes)
            {
                this.weight = weight;
                this.body = body;
                this.head = head;
                this.eyes = eyes;
            }
        }

        #region Handlers
        private class MovementHandler
        {
            private readonly CharacterController m_Controller;
            private readonly Transform m_Transform;

            private float m_WalkSpeed;
            private float m_RunSpeed;
            private float m_RotateSpeed;
            private float m_MinimumMovementWhileTurning;
            private float m_SpeedMultiplier = 1f;

            private Space m_Space;

            private readonly float m_Luft = 75f;

            private float m_TargetAngle;
            private bool m_IsRotating = false;

            private Vector3 m_Normal;
            private Vector3 m_GravityAcelleration = Physics.gravity;

            private float m_jumpTimer;
            private Vector3 m_LastForward;

            public MovementHandler(CharacterController controller, Transform transform, float walkSpeed, float runSpeed, float rotateSpeed, float jumpHeight, Space space, float minimumMovementWhileTurning)
            {
                m_Controller = controller;
                m_Transform = transform;

                m_WalkSpeed = walkSpeed;
                m_RunSpeed = runSpeed;
                m_RotateSpeed = rotateSpeed;

                m_Space = space;
                m_MinimumMovementWhileTurning = Mathf.Clamp(minimumMovementWhileTurning, 0.1f, 1f);
            }

            public void SetStats(float walkSpeed, float runSpeed, float rotateSpeed, float jumpHeight, Space space)
            {
                m_WalkSpeed = walkSpeed;
                m_RunSpeed = runSpeed;
                m_RotateSpeed = rotateSpeed;

                m_Space = space;
            }

            public void SetSpeedMultiplier(float speedMultiplier)
            {
                m_SpeedMultiplier = Mathf.Max(0.01f, speedMultiplier);
            }

            public void SetSurface(in Vector3 normal)
            {
                m_Normal = normal;
            }

            public Space MovementSpace => m_Space;

            public void Move(
                float deltaTime, in Vector2 axis, in Vector3 target, bool isRun, bool isMoving,
                bool hasNavigationTarget, Control navigationGuard,
                out Vector2 animAxis, out bool isAir)
            {
                var cameraLook = Vector3.Normalize(target - m_Transform.position);
                bool forwardTargetCommand = axis.y > 0.5f && Mathf.Abs(axis.x) < 0.1f;
                Vector3 movement;
                if (forwardTargetCommand)
                {
                    Vector3 targetDirection = Vector3.ProjectOnPlane(cameraLook, Vector3.up).normalized;
                    movement = Vector3.ProjectOnPlane(targetDirection * axis.y, m_Normal);
                }
                else
                {
                    ConvertMovement(in axis, in cameraLook, out movement);
                }

                var targetForward = m_LastForward;
                if (movement.sqrMagnitude > 0.5f) {
                    m_LastForward = Vector3.Normalize(movement);
                    targetForward = m_LastForward;
                }

                CaculateGravity(deltaTime, out isAir);
                Turn(in targetForward, isMoving);
                UpdateRotation(deltaTime);

                Vector3 movementToExecute = movement;
                if (forwardTargetCommand && movement.sqrMagnitude > 0.0001f)
                {
                    float alignment = Vector3.Dot(m_Transform.forward, movement.normalized);
                    float movementScale = Mathf.Lerp(m_MinimumMovementWhileTurning, 1f, Mathf.InverseLerp(-1f, 0.5f, alignment));
                    movementToExecute *= movementScale;
                }
                Displace(deltaTime, in movementToExecute, isRun, hasNavigationTarget, target, navigationGuard);
                GenAnimationAxis(in movementToExecute, out animAxis);
            }

            private void ConvertMovement(in Vector2 axis, in Vector3 targetForward, out Vector3 movement)
            {
                Vector3 forward;
                Vector3 right;

                if (m_Space == Space.Self)
                {
                    forward = new Vector3(targetForward.x, 0f, targetForward.z).normalized;
                    right = Vector3.Cross(Vector3.up, forward).normalized;
                }
                else
                {
                    forward = Vector3.forward;
                    right = Vector3.right;
                }

                movement = axis.x * right + axis.y * forward;
                movement = Vector3.ProjectOnPlane(movement, m_Normal);
            }

            private void Displace(
                float deltaTime, in Vector3 movement, bool isRun, bool hasNavigationTarget,
                in Vector3 target, Control navigationGuard)
            {
                float baseSpeed = isRun ? m_RunSpeed : m_WalkSpeed;
                Vector3 horizontalDisplacement = (baseSpeed * m_SpeedMultiplier) * movement * deltaTime;
                if (hasNavigationTarget)
                {
                    Vector3 targetOffset = target - m_Transform.position;
                    targetOffset.y = 0f;
                    float maximumTravelDistance = targetOffset.magnitude;
                    float horizontalDistance = new Vector2(horizontalDisplacement.x, horizontalDisplacement.z).magnitude;
                    if (horizontalDistance > maximumTravelDistance && horizontalDistance > 0.0001f)
                    {
                        horizontalDisplacement *= maximumTravelDistance / horizontalDistance;
                    }
                }

                if (horizontalDisplacement.sqrMagnitude > 0.0000001f)
                {
                    string rejectionReason = "navigation guard unavailable";
                    if (navigationGuard == null || !navigationGuard.TryValidateMovementStep(m_Transform.position, horizontalDisplacement, out rejectionReason))
                    {
                        navigationGuard?.NotifyMovementRejected(
                            m_Transform.position,
                            m_Transform.position + horizontalDisplacement,
                            rejectionReason ?? "navigation guard unavailable");
                        horizontalDisplacement = Vector3.zero;
                    }
                }

                Vector3 displacement = horizontalDisplacement + m_GravityAcelleration * deltaTime;

                Vector3 positionBeforeMove = m_Transform.position;
                m_Controller.Move(displacement);
                if (navigationGuard != null && navigationGuard.IsNavigationMovementTimingPending)
                {
                    Vector3 actualDisplacement = m_Transform.position - positionBeforeMove;
                    actualDisplacement.y = 0f;
                    if (actualDisplacement.sqrMagnitude > 0.000001f)
                    {
                        navigationGuard.NotifyNavigationMovementStarted(actualDisplacement);
                    }
                }
            }

            private void CaculateGravity(float deltaTime, out bool isAir)
            {
                m_jumpTimer = Mathf.Max(m_jumpTimer - deltaTime, 0f);

                if (m_Controller.isGrounded)
                {
                    m_GravityAcelleration = Physics.gravity;
                    isAir = false;

                    return;
                }

                isAir = true;

                m_GravityAcelleration += Physics.gravity * deltaTime;
                return;
            }

            private void GenAnimationAxis(in Vector3 movement, out Vector2 animAxis)
            {
                if(m_Space == Space.Self)
                {
                    animAxis = new Vector2(Vector3.Dot(movement, m_Transform.right), Vector3.Dot(movement, m_Transform.forward));
                }
                else
                {
                    animAxis = new Vector2(Vector3.Dot(movement, Vector3.right), Vector3.Dot(movement, Vector3.forward));
                }
            }

            private void Turn(in Vector3 targetForward, bool isMoving)
            {
                var angle = Vector3.SignedAngle(m_Transform.forward, Vector3.ProjectOnPlane(targetForward, Vector3.up), Vector3.up);

                if (!m_IsRotating)
                {
                    if (!isMoving && Mathf.Abs(angle) < m_Luft)
                    {
                        m_IsRotating = false;
                        return;
                    }

                    m_IsRotating = true;
                }

                m_TargetAngle = angle;
            }

            private void UpdateRotation(float deltaTime)
            {
                if(!m_IsRotating)
                {
                    return;
                }

                var rotDelta = m_RotateSpeed * deltaTime;
                if (rotDelta + Mathf.PI * 2f + Mathf.Epsilon >= Mathf.Abs(m_TargetAngle))
                {
                    rotDelta = m_TargetAngle;
                    m_IsRotating = false;
                }
                else
                {
                    rotDelta *= Mathf.Sign(m_TargetAngle);
                }

                m_Transform.Rotate(Vector3.up, rotDelta);
            }
        }

        private class AnimationHandler
        {
            private readonly Animator m_Animator;
            private readonly string m_VerticalID;
            private readonly string m_StateID;
            private readonly float m_IdleGracePeriod;

            private readonly float k_InputFlow = 4.5f;

            private float m_FlowState;
            private Vector2 m_FlowAxis;
            private Vector2 m_LastMovingAxis;
            private float m_LastMovingState;
            private float m_StationaryDuration;

            public AnimationHandler(Animator animator, string verticalID, string stateID, float idleGracePeriod)
            {
                m_Animator = animator;
                m_VerticalID = verticalID;
                m_StateID = stateID;
                m_IdleGracePeriod = Mathf.Max(0f, idleGracePeriod);
            }

            public void Animate(in Vector2 axis, float state, float deltaTime)
            {
                Vector2 targetAxis = axis;
                float targetState = state;
                if (axis.sqrMagnitude > 0.0001f)
                {
                    m_StationaryDuration = 0f;
                    m_LastMovingAxis = axis;
                    m_LastMovingState = state;
                }
                else
                {
                    m_StationaryDuration += Mathf.Max(0f, deltaTime);
                    if (m_StationaryDuration < m_IdleGracePeriod)
                    {
                        targetAxis = m_LastMovingAxis;
                        targetState = m_LastMovingState;
                    }
                }

                m_FlowAxis = Vector2.MoveTowards(m_FlowAxis, targetAxis, k_InputFlow * deltaTime);
                m_FlowState = Mathf.MoveTowards(m_FlowState, Mathf.Clamp01(targetState), k_InputFlow * deltaTime);
                m_Animator.SetFloat(m_VerticalID, m_FlowAxis.magnitude);
                m_Animator.SetFloat(m_StateID, Mathf.Clamp01(m_FlowState));
            }

            public void AnimateIK(in Vector3 target, in LookWeight lookWeight)
            {
                m_Animator.SetLookAtPosition(target);
                m_Animator.SetLookAtWeight(lookWeight.weight, lookWeight.body, lookWeight.head, lookWeight.eyes);
            }
        }
        #endregion
    }
}
