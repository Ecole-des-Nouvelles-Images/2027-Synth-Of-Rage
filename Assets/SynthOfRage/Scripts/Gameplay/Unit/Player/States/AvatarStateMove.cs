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
    /// Move owns its physical simulation: directional movement,
    /// gravity, MovementSpace processing and hard-boundary correction.
    /// Direction is received from the Context payload of buffered Move commands.
    /// </summary>
    [Preserve]
    public class AvatarStateMove : BaseState
    {
        private static readonly int _animatorActiveState = Animator.StringToHash("Move");
        
        private readonly Avatar avatar;
        private readonly CharacterController controller;
        private readonly SpriteRenderer spriteRenderer;

        private Vector2 moveInput;

        public AvatarStateMove(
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
        /// Receives the payload of a buffered Move command. AvatarController samples
        /// the InputAction value; Avatar forwards the command context here.
        /// </summary>
        public void SetMoveInput(Vector2 value)
        {
            moveInput = Vector2.ClampMagnitude(value, 1f);

            // Keep the last horizontal facing direction when input returns to zero.
            if (spriteRenderer != null)
            {
                if (moveInput.x < -0.01f)
                    spriteRenderer.flipX = true;
                else if (moveInput.x > 0.01f)
                    spriteRenderer.flipX = false;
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

            if (avatar == null || controller == null || !controller.enabled)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            MoveStateSO data = StateData as MoveStateSO;
            float moveSpeed = data != null ? data.MoveSpeed : 5f;
            Vector3 direction =
                avatar.transform.right * moveInput.x +
                avatar.transform.forward * moveInput.y;

            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            avatar.VerticalVelocity = SimPhysics.ApplyGravity(
                avatar.VerticalVelocity,
                controller.isGrounded,
                deltaTime);

            Vector3 displacement =
                (direction * moveSpeed + Vector3.up * avatar.VerticalVelocity) * deltaTime;

            Vector3 previousPosition = avatar.transform.position;
            controller.Move(displacement);

            Vector3 actualHorizontalDisplacement = avatar.transform.position - previousPosition;
            actualHorizontalDisplacement.y = 0f;
            avatar.HorizontalVelocity = actualHorizontalDisplacement / deltaTime;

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
                movementSpace.BoundaryConstraintCalculation(
                    avatar.transform.position,
                    avatar.gameObject);
            Vector3 correction = constrainedPosition - avatar.transform.position;

            if (correction.sqrMagnitude > 0.000001f && controller.enabled)
                controller.Move(correction);
        }

        public override void ExitState()
        {
            moveInput = Vector2.zero;
        }
    }
}