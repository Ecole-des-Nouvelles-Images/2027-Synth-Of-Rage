using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Utilities;
using UnityEngine;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player.States
{
    /// <summary>
    /// Move owns its physical simulation: directional movement,
    /// gravity, MovementSpace processing and hard-boundary correction.
    /// Direction is received from the Context payload of buffered Move commands.
    /// </summary>
    [Preserve]
    public class AvatarStateMove : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("Move");
        
        private readonly Avatar _avatar;
        private readonly CharacterController _controller;
        private readonly SpriteRenderer _spriteRenderer;

        private Vector2 _moveInput;

        public AvatarStateMove(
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
        /// Receives the payload of a buffered Move command. AvatarController samples
        /// the InputAction value; Avatar forwards the command context here.
        /// </summary>
        public void SetMoveInput(Vector2 value)
        {
            _moveInput = Vector2.ClampMagnitude(value, 1f);

            // Keep the last horizontal facing direction when input returns to zero.
            if (_spriteRenderer != null)
            {
                if (_moveInput.x < -0.01f)
                    _spriteRenderer.flipX = true;
                else if (_moveInput.x > 0.01f)
                    _spriteRenderer.flipX = false;
            }
        }

        public override void EnterState()
        {
            // Do not clear moveInput here: Avatar.ProcessCommand has already copied
            // the payload of the command that caused this transition.
            FSM.Context.Animator.Play(_animatorActiveState);
        }

        public override void UpdateState()
        {
            base.UpdateState();

            if (_avatar == null || _controller == null || !_controller.enabled)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            MoveStateSO data = StateData as MoveStateSO;
            float moveSpeed = data != null ? data.MoveSpeed : 5f;
            Vector3 direction =
                _avatar.transform.right * _moveInput.x +
                _avatar.transform.forward * _moveInput.y;

            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            _avatar.VerticalVelocity = SimPhysics.ApplyGravity(
                _avatar.VerticalVelocity,
                _controller.isGrounded,
                deltaTime);

            Vector3 displacement =
                (direction * moveSpeed + Vector3.up * _avatar.VerticalVelocity) * deltaTime;

            Vector3 previousPosition = _avatar.transform.position;
            _controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = _avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            _avatar.HorizontalVelocity = actualHorizontalDisplacement / deltaTime;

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
                movementSpace.BoundaryConstraintCalculation(
                    _avatar.transform.position,
                    _avatar.gameObject);
            Vector3 correction = constrainedPosition - _avatar.transform.position;

            if (correction.sqrMagnitude > 0.000001f && _controller.enabled)
                _controller.Move(correction);
        }

        public override void ExitState()
        {
            _moveInput = Vector2.zero;
        }
    }
}