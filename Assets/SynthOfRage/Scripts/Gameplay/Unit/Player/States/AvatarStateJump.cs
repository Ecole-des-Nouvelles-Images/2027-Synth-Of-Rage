using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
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
    /// Jump owns its complete airborne simulation:
    /// curve-driven vertical displacement, air control, gravity-derived duration
    /// and MovementSpace boundary handling.
    /// </summary>
    [Preserve]
    public class AvatarStateJump : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("JumpUp");
        
        private readonly Avatar avatar;
        private readonly CharacterController controller;

        private float jumpDuration;
        private float jumpTimer;
        private float previousJumpHeight;
        private float moveSpeed;
        private Vector3 horizontalVelocity;
        private bool jumpStarted;

        public AvatarStateJump(
            FSM context,
            Avatar avatar,
            CharacterController controller) : base(context)
        {
            this.avatar = avatar;
            this.controller = controller;
        }

        /// <summary>
        /// Called by Avatar before resolving a Jump command, so an invalid jump
        /// cannot interrupt the current state and replace it with an inactive Jump.
        /// </summary>
        public bool CanStartJump()
        {
            if (avatar == null || controller == null || !controller.enabled)
                return false;

            JumpStateSO data = StateData as JumpStateSO;
            if (data == null || data.JumpHeight <= 0f)
                return false;

            return controller.isGrounded;
        }

        public override void EnterState()
        {
            jumpStarted = false;

            if (!CanStartJump())
                return;

            JumpStateSO data = StateData as JumpStateSO;
            if (data == null)
                return;

            float gravity = SimPhysics.GlobalGravityForce;
            if (gravity >= 0f)
                return;

            float jumpVelocity = Mathf.Sqrt(data.JumpHeight * -2f * gravity);
            float physicalJumpDuration = -2f * jumpVelocity / gravity;

            jumpDuration = Mathf.Max(
                physicalJumpDuration * data.JumpDurationMultiplier,
                Time.fixedDeltaTime);

            // A timed Jump state is a hard upper bound; an open-ended state uses
            // the physical duration calculated from height, gravity and multiplier.
            if (StateData.Duration > 0)
            {
                float stateDuration = StateData.Duration * Time.fixedDeltaTime;
                jumpDuration = Mathf.Min(jumpDuration, stateDuration);
            }

            moveSpeed = 5f;
            if (FSM.States.TryGet(ECommandType.Move, out BaseState moveState) &&
                moveState.StateData is MoveStateSO moveData)
            {
                moveSpeed = moveData.MoveSpeed;
            }

            jumpTimer = 0f;
            previousJumpHeight = 0f;

            // Preserve part of the actual Move/Dash velocity at takeoff, with a
            // speed cap so a full dash cannot turn into an equally strong air dash.
            horizontalVelocity = avatar.HorizontalVelocity * data.TakeoffMomentum;
            float maxTakeoffSpeed = moveSpeed * data.MaxTakeoffSpeedMultiplier;
            if (horizontalVelocity.sqrMagnitude > maxTakeoffSpeed * maxTakeoffSpeed)
                horizontalVelocity = horizontalVelocity.normalized * maxTakeoffSpeed;

            avatar.HorizontalVelocity = horizontalVelocity;
            avatar.VerticalVelocity = 0f;
            jumpStarted = true;
            FSM.Context.Animator.Play(_animatorActiveState);
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows

            if (!jumpStarted || avatar == null || controller == null || !controller.enabled)
                return;

            JumpStateSO data = StateData as JumpStateSO;
            if (data == null)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            float progress = Mathf.Clamp01((jumpTimer + deltaTime) / jumpDuration);
            AnimationCurve curve = data.JumpCurve;
            float currentHeight = (curve != null ? curve.Evaluate(progress) : progress) * data.JumpHeight;
            float deltaHeight = currentHeight - previousJumpHeight;

            Vector2 moveInput = Vector2.ClampMagnitude(avatar.LastMoveInput, 1f);
            Vector3 horizontalDirection =
                avatar.transform.right * moveInput.x +
                avatar.transform.forward * moveInput.y;

            horizontalDirection.y = 0f;
            if (horizontalDirection.sqrMagnitude > 1f)
                horizontalDirection.Normalize();

            // Air speed can exceed ground MoveSpeed. AirControl scales steering
            // acceleration, while AirAcceleration determines how quickly input changes velocity.
            // With no directional input, preserve momentum instead of braking toward zero.
            if (horizontalDirection.sqrMagnitude > 0.0001f && data.AirControl > 0f)
            {
                float maxAirSpeed = moveSpeed * data.AirSpeedMultiplier;
                Vector3 targetAirVelocity = horizontalDirection * maxAirSpeed;

                horizontalVelocity = Vector3.MoveTowards(
                    horizontalVelocity,
                    targetAirVelocity,
                    data.AirAcceleration * data.AirControl * deltaTime);

                if (horizontalVelocity.sqrMagnitude > maxAirSpeed * maxAirSpeed)
                    horizontalVelocity = horizontalVelocity.normalized * maxAirSpeed;
            }

            Vector3 displacement =
                horizontalVelocity * deltaTime +
                Vector3.up * deltaHeight;

            Vector3 previousPosition = avatar.transform.position;
            controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            horizontalVelocity = actualHorizontalDisplacement / deltaTime;
            avatar.HorizontalVelocity = horizontalVelocity;

            ProcessMovementSpace();

            float actualDeltaHeight = avatar.transform.position.y - previousPosition.y;
            avatar.VerticalVelocity = actualDeltaHeight / deltaTime;

            previousJumpHeight = currentHeight;
            jumpTimer += deltaTime;

            if (jumpTimer < jumpDuration)
                return;

            avatar.VerticalVelocity = SimPhysics.GroundedVerticalSpeed;
            jumpStarted = false;

            // Jump is open-ended in the FSM by default, so it returns to Idle
            // when its curve has completed. A finite state duration is also honored.
            FSM.ReturnToDefaultState();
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
            jumpStarted = false;
            jumpDuration = 0f;
            jumpTimer = 0f;
            previousJumpHeight = 0f;
            horizontalVelocity = Vector3.zero;
        }
    }
}