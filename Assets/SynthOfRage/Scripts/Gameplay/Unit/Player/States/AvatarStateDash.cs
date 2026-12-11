using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
using SynthOfRage.Scripts.Utilities;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    /// <summary>
    /// Dash owns its complete displacement simulation:
    /// direction, curve progression and MovementSpace boundary handling.
    /// Gravity is suspended for the duration of the dash.
    /// </summary>
    [Preserve]
    public class AvatarStateDash : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("Dash");
        
        private readonly Avatar avatar;
        private readonly CharacterController controller;
        private readonly SpriteRenderer spriteRenderer;

        private Vector3 dashDirection;
        private float previousProgress;
        private float nextDashAvailableTime;
        private bool dashStarted;

        public AvatarStateDash(
            FSM context,
            Avatar avatar,
            CharacterController controller,
            SpriteRenderer spriteRenderer) : base(context)
        {
            this.avatar = avatar;
            this.controller = controller;
            this.spriteRenderer = spriteRenderer;
        }

        /// <summary>
        /// Called by Avatar before resolving a Dash command, so a cooldown input
        /// cannot interrupt the current state and replace it with an inactive dash.
        /// </summary>
        public bool CanStartDash()
        {
            return avatar != null
                   && controller != null
                   && controller.enabled
                   && Time.time >= nextDashAvailableTime;
        }

        public override void EnterState()
        {
            if (!CanStartDash())
            {
                dashStarted = false;
                return;
            }

            DashStateSO data = StateData as DashStateSO;
            if (data == null)
            {
                dashStarted = false;
                return;
            }

            Vector2 moveInput = avatar.LastMoveInput;
            dashDirection =
                avatar.transform.right * moveInput.x +
                avatar.transform.forward * moveInput.y;

            dashDirection.y = 0f;

            if (dashDirection.sqrMagnitude <= 0.0001f)
            {
                dashDirection = spriteRenderer != null && spriteRenderer.flipX
                    ? -avatar.transform.right
                    : avatar.transform.right;

                dashDirection.y = 0f;
            }

            dashDirection = dashDirection.sqrMagnitude > 0.0001f
                ? dashDirection.normalized
                : Vector3.right;

            previousProgress = 0f;
            dashStarted = true;
            FSM.Context.Animator.Play(_animatorActiveState);

            // Dash replaces any active vertical motion, as in the previous movement implementation.
            avatar.VerticalVelocity = 0f;

            // Cooldown is expressed in simulation frames and converted once to fixed-time seconds.
            nextDashAvailableTime = Time.time + data.Cooldown * Time.fixedDeltaTime;
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows

            if (!dashStarted || avatar == null || controller == null || !controller.enabled)
                return;

            DashStateSO data = StateData as DashStateSO;
            if (data == null)
                return;

            // StateData.Duration is the FSM's actual lifetime for this state.
            // Sampling against it makes the curve reach 100% on the exact frame the state ends.
            int stateDuration = StateData.Duration;
            if (stateDuration <= 0)
                return;

            float currentProgress = Mathf.Clamp01(
                ExecDuration / (float)stateDuration);

            AnimationCurve curve = data.DashCurve;
            float previousCurveValue = curve != null ? curve.Evaluate(previousProgress) : previousProgress;
            float currentCurveValue = curve != null ? curve.Evaluate(currentProgress) : currentProgress;
            float curveDelta = currentCurveValue - previousCurveValue;

            Vector3 displacement = dashDirection * (data.DashDistance * curveDelta);
            Vector3 previousPosition = avatar.transform.position;
            if (displacement.sqrMagnitude > 0f)
                controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            avatar.HorizontalVelocity = actualHorizontalDisplacement / Time.fixedDeltaTime;

            previousProgress = currentProgress;

            ProcessMovementSpace();
        }

        private void ProcessMovementSpace()
        {
            MovementSpace movementSpace = avatar.CurrentMovementSpace;
            if (movementSpace == null)
                return;

            movementSpace.ProcessPlayer(avatar.gameObject);

            // ProcessPlayer can transfer ownership to the target MovementSpace.
            movementSpace = avatar.CurrentMovementSpace;
            if (movementSpace == null)
                return;

            Vector3 constrainedPosition =
                movementSpace.BoundaryConstraintCalculation(avatar.transform.position);
            Vector3 correction = constrainedPosition - avatar.transform.position;

            if (correction.sqrMagnitude > 0.000001f && controller.enabled)
                controller.Move(correction);
        }

        public override void ExitState()
        {
            if (dashStarted && avatar != null)
                avatar.VerticalVelocity = SimPhysics.GroundedVerticalSpeed;

            dashStarted = false;
            dashDirection = Vector3.zero;
            previousProgress = 0f;
        }
    }
}