using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Utilities;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    /// <summary>
    /// Idle owns the Avatar's stationary physical simulation:
    /// gravity, MovementSpace processing and hard-boundary correction.
    /// Horizontal movement is deliberately zero while this state is active.
    /// </summary>
    [Preserve]
    public class AvatarStateIdle : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("Idle");
        
        private readonly Avatar _avatar;
        private readonly CharacterController _controller;

        public AvatarStateIdle(
            FSM context,
            Avatar avatar,
            CharacterController controller) : base(context)
        {
            this._avatar = avatar;
            this._controller = controller;
        }

        public override void EnterState()
        {
            // Idle is stationary: do not let an old Move/Dash velocity leak into a later jump.
            _avatar.HorizontalVelocity = Vector3.zero;
            FSM.Context.Animator.Play(_animatorActiveState);
        }

        public override void UpdateState()
        {
            base.UpdateState(); // increments ExecDuration — required for FSM.IsOver/auto-end and chain windows

            if (_avatar == null || _controller == null || !_controller.enabled)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            _avatar.VerticalVelocity = SimPhysics.ApplyGravity(
                _avatar.VerticalVelocity,
                _controller.isGrounded,
                deltaTime);

            // Idle applies gravity only; it never carries horizontal input into movement.
            _controller.Move(Vector3.up * (_avatar.VerticalVelocity * deltaTime));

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
        }
    }
}