using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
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

        private readonly Avatar _avatar;
        private readonly CharacterController _controller;

        private float _jumpDuration;
        private float _jumpTimer;
        private float _previousJumpHeight;
        private float _moveSpeed;
        private Vector3 _horizontalVelocity;
        private bool _jumpStarted;

        public AvatarStateJump(
            FSM context,
            Avatar avatar,
            CharacterController controller) : base(context)
        {
            this._avatar = avatar;
            this._controller = controller;
        }

        /// <summary>
        /// Called by Avatar before resolving a Jump command, so an invalid jump
        /// cannot interrupt the current state and replace it with an inactive Jump.
        /// </summary>
        public bool CanStartJump()
        {
            if (_avatar == null || _controller == null || !_controller.enabled)
                return false;

            JumpStateSO data = StateData as JumpStateSO;
            if (data == null || data.JumpHeight <= 0f)
                return false;

            return _controller.isGrounded;
        }

        public override void EnterState()
        {
            _jumpStarted = false;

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

            _jumpDuration = Mathf.Max(
                physicalJumpDuration * data.JumpDurationMultiplier,
                Time.fixedDeltaTime);

            // A timed Jump state is a hard upper bound; an open-ended state uses
            // the physical duration calculated from height, gravity and multiplier.
            if (StateData.Duration > 0)
            {
                float stateDuration = StateData.Duration * Time.fixedDeltaTime;
                _jumpDuration = Mathf.Min(_jumpDuration, stateDuration);
            }

            _moveSpeed = 5f;
            if (FSM.States.TryGet(ECommandType.Move, out BaseState moveState) &&
                moveState.StateData is MoveStateSO moveData)
            {
                _moveSpeed = moveData.MoveSpeed;
            }

            _jumpTimer = 0f;
            _previousJumpHeight = 0f;

            // Preserve part of the actual Move/Dash velocity at takeoff, with a
            // speed cap so a full dash cannot turn into an equally strong air dash.
            _horizontalVelocity = _avatar.HorizontalVelocity * data.TakeoffMomentum;
            float maxTakeoffSpeed = _moveSpeed * data.MaxTakeoffSpeedMultiplier;
            if (_horizontalVelocity.sqrMagnitude > maxTakeoffSpeed * maxTakeoffSpeed)
                _horizontalVelocity = _horizontalVelocity.normalized * maxTakeoffSpeed;

            _avatar.HorizontalVelocity = _horizontalVelocity;
            _avatar.VerticalVelocity = 0f;
            _jumpStarted = true;
            FSM.Context.Animator.Play(_animatorActiveState);
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows

            if (!_jumpStarted || _avatar == null || _controller == null || !_controller.enabled)
                return;

            JumpStateSO data = StateData as JumpStateSO;
            if (data == null)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            float progress = Mathf.Clamp01((_jumpTimer + deltaTime) / _jumpDuration);
            AnimationCurve curve = data.JumpCurve;
            float currentHeight = (curve != null ? curve.Evaluate(progress) : progress) * data.JumpHeight;
            float deltaHeight = currentHeight - _previousJumpHeight;

            Vector2 moveInput = Vector2.ClampMagnitude(_avatar.LastMoveInput, 1f);
            Vector3 horizontalDirection =
                _avatar.transform.right * moveInput.x +
                _avatar.transform.forward * moveInput.y;

            horizontalDirection.y = 0f;
            if (horizontalDirection.sqrMagnitude > 1f)
                horizontalDirection.Normalize();

            // Air speed can exceed ground MoveSpeed. AirControl scales steering
            // acceleration, while AirAcceleration determines how quickly input changes velocity.
            // With no directional input, preserve momentum instead of braking toward zero.
            if (horizontalDirection.sqrMagnitude > 0.0001f && data.AirControl > 0f)
            {
                float maxAirSpeed = _moveSpeed * data.AirSpeedMultiplier;
                Vector3 targetAirVelocity = horizontalDirection * maxAirSpeed;

                _horizontalVelocity = Vector3.MoveTowards(
                    _horizontalVelocity,
                    targetAirVelocity,
                    data.AirAcceleration * data.AirControl * deltaTime);

                if (_horizontalVelocity.sqrMagnitude > maxAirSpeed * maxAirSpeed)
                    _horizontalVelocity = _horizontalVelocity.normalized * maxAirSpeed;
            }

            Vector3 displacement =
                _horizontalVelocity * deltaTime +
                Vector3.up * deltaHeight;

            Vector3 previousPosition = _avatar.transform.position;
            _controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = _avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            _horizontalVelocity = actualHorizontalDisplacement / deltaTime;
            _avatar.HorizontalVelocity = _horizontalVelocity;

            ProcessMovementSpace();

            float actualDeltaHeight = _avatar.transform.position.y - previousPosition.y;
            _avatar.VerticalVelocity = actualDeltaHeight / deltaTime;

            _previousJumpHeight = currentHeight;
            _jumpTimer += deltaTime;

            if (_jumpTimer < _jumpDuration)
                return;

            _avatar.VerticalVelocity = SimPhysics.GroundedVerticalSpeed;
            _jumpStarted = false;

            // Jump is open-ended in the FSM by default, so it returns to Idle
            // when its curve has completed. A finite state duration is also honored.
            FSM.ReturnToDefaultState();
        }

        private void ProcessMovementSpace()
        {
            MovementSpace movementSpace = _avatar.CurrentMovementSpace;
            if (movementSpace == null)
                return;

            movementSpace.ProcessPlayer(_avatar.gameObject);

            // ProcessPlayer can transfer ownership to the target MovementSpace.
            movementSpace = _avatar.CurrentMovementSpace;
            if (movementSpace == null)
                return;

            Vector3 constrainedPosition =
                movementSpace.BoundaryConstraintCalculation(_avatar.transform.position);
            Vector3 correction = constrainedPosition - _avatar.transform.position;

            if (correction.sqrMagnitude > 0.000001f && _controller.enabled)
                _controller.Move(correction);
        }

        public override void ExitState()
        {
            _jumpStarted = false;
            _jumpDuration = 0f;
            _jumpTimer = 0f;
            _previousJumpHeight = 0f;
            _horizontalVelocity = Vector3.zero;
        }
    }
}
