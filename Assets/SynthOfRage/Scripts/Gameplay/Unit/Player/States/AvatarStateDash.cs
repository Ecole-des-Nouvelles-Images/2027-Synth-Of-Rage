using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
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
        
        private readonly Avatar _avatar;
        private readonly CharacterController _controller;
        private readonly SpriteRenderer _spriteRenderer;

        private Vector3 _dashDirection;
        private float _previousProgress;
        private float _nextDashAvailableTime;
        private bool _dashStarted;

        public AvatarStateDash(
            FSM context,
            Avatar avatar,
            CharacterController controller,
            SpriteRenderer spriteRenderer) : base(context)
        {
            this._avatar = avatar;
            this._controller = controller;
            this._spriteRenderer = spriteRenderer;
        }

        /// <summary>
        /// Called by Avatar before resolving a Dash command, so a cooldown input
        /// cannot interrupt the current state and replace it with an inactive dash.
        /// </summary>
        public bool CanStartDash()
        {
            return _avatar != null
                   && _controller != null
                   && _controller.enabled
                   && Time.time >= _nextDashAvailableTime;
        }

        public override void EnterState()
        {
            if (!CanStartDash())
            {
                _dashStarted = false;
                return;
            }

            DashStateSO data = StateData as DashStateSO;
            if (data == null)
            {
                _dashStarted = false;
                return;
            }

            Vector2 moveInput = _avatar.LastMoveInput;
            _dashDirection =
                _avatar.transform.right * moveInput.x +
                _avatar.transform.forward * moveInput.y;

            _dashDirection.y = 0f;

            if (_dashDirection.sqrMagnitude <= 0.0001f)
            {
                _dashDirection = _spriteRenderer != null && _spriteRenderer.flipX
                    ? -_avatar.transform.right
                    : _avatar.transform.right;

                _dashDirection.y = 0f;
            }

            _dashDirection = _dashDirection.sqrMagnitude > 0.0001f
                ? _dashDirection.normalized
                : Vector3.right;

            _previousProgress = 0f;
            _dashStarted = true;
            FSM.Context.Animator.Play(_animatorActiveState);

            // Dash replaces any active vertical motion, as in the previous movement implementation.
            _avatar.VerticalVelocity = 0f;

            // Cooldown is expressed in simulation frames and converted once to fixed-time seconds.
            _nextDashAvailableTime = Time.time + data.Cooldown * Time.fixedDeltaTime;
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows

            if (!_dashStarted || _avatar == null || _controller == null || !_controller.enabled)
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
            float previousCurveValue = curve != null ? curve.Evaluate(_previousProgress) : _previousProgress;
            float currentCurveValue = curve != null ? curve.Evaluate(currentProgress) : currentProgress;
            float curveDelta = currentCurveValue - previousCurveValue;

            Vector3 displacement = _dashDirection * (data.DashDistance * curveDelta);
            Vector3 previousPosition = _avatar.transform.position;
            if (displacement.sqrMagnitude > 0f)
                _controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = _avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            _avatar.HorizontalVelocity = actualHorizontalDisplacement / Time.fixedDeltaTime;

            _previousProgress = currentProgress;

            ProcessMovementSpace();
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
            if (_dashStarted && _avatar != null)
                _avatar.VerticalVelocity = SimPhysics.GroundedVerticalSpeed;

            _dashStarted = false;
            _dashDirection = Vector3.zero;
            _previousProgress = 0f;
        }
    }
}