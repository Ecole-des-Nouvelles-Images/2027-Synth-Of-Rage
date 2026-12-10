using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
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
    public class AvatarStateMove : BaseState, IMovementSpaceRotationReceiver
    {
        private const float Gravity = -25f;
        private const float GroundedVerticalSpeed = -2f;

        private readonly Avatar avatar;
        private readonly CharacterController controller;
        private readonly SpriteRenderer spriteRenderer;

        private Vector2 moveInput;

        private float verticalVelocity;
        private float stableBlendProgress;
        private bool hasStableBlendProgress;

        public AvatarStateMove(FSM context) : base(context)
        {
            avatar = context.Context as Avatar;
            controller = avatar != null ? avatar.GetComponent<CharacterController>() : null;
            spriteRenderer = avatar != null ? avatar.GetComponentInChildren<SpriteRenderer>() : null;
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
        }

        public override void UpdateState()
        {
            base.UpdateState();

            if (controller == null || !controller.enabled)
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

            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = GroundedVerticalSpeed;

            verticalVelocity += Gravity * deltaTime;

            Vector3 displacement =
                (direction * moveSpeed + Vector3.up * verticalVelocity) * deltaTime;

            controller.Move(displacement);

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

        public void ApplyMovementSpaceRotation(
            Quaternion sourceRotation,
            Quaternion targetRotation,
            float blendProgress,
            float maxProgressSpeed,
            float deltaTime)
        {
            if (!hasStableBlendProgress)
            {
                float totalAngle = Quaternion.Angle(sourceRotation, targetRotation);
                float currentAngle = Quaternion.Angle(sourceRotation, avatar.transform.rotation);
                stableBlendProgress = totalAngle <= 0.001f
                    ? 0f
                    : Mathf.Min(blendProgress, Mathf.Clamp01(currentAngle / totalAngle));
                hasStableBlendProgress = true;
            }

            stableBlendProgress = Mathf.MoveTowards(
                stableBlendProgress,
                blendProgress,
                maxProgressSpeed * deltaTime);

            avatar.transform.rotation = Quaternion.Slerp(
                sourceRotation,
                targetRotation,
                Mathf.Clamp01(stableBlendProgress));
        }

        public void SetMovementSpaceRotation(Quaternion rotation)
        {
            avatar.transform.rotation = rotation;
            stableBlendProgress = 0f;
            hasStableBlendProgress = false;
        }

        public override void ExitState()
        {
            moveInput = Vector2.zero;
        }
    }
}