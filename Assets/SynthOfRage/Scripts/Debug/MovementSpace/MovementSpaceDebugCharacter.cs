using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SynthOfRage.Scripts.Debug.MovementSpace
{
    /// <summary>
    /// Standalone CharacterController pawn for testing MovementSpace volumes,
    /// hard boundaries and computed rotation transitions without PlayerMovement.
    ///
    /// Input System actions collect input; all gameplay movement, gravity
    /// and boundary checks run from FixedUpdate. MovementSpace owns rotation.
    /// No Update or LateUpdate method is used.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class MovementSpaceDebugCharacter : MonoBehaviour, IMovementSpaceParticipant, IMovementSpaceRotationReceiver
    {
        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 5f;
        [SerializeField, Min(0f)] private float sprintMultiplier = 1.6f;

        [Header("Jump / Gravity")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -25f;

        [Header("MovementSpace")]
        [Tooltip("MovementSpace assigned at spawn. If empty, the character will affiliate itself when entering a MovementSpace trigger.")]
        [SerializeField] private Gameplay.Unit.Movement.MovementSpace startingMovementSpace;
        [SerializeField] private bool constrainToHardBoundaries = true;
        [SerializeField] private bool useMovementSpaceOrientation = true;

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private Color gizmoColor = Color.cyan;

        private CharacterController characterController;
        [SerializeField] private Gameplay.Unit.Movement.MovementSpace currentMovementSpace;
        private InputAction moveAction;
        private InputAction sprintAction;
        private InputAction jumpAction;
        private float verticalVelocity;
        private bool jumpRequested;
        private float stableBlendProgress;
        private bool hasStableBlendProgress;

        public Gameplay.Unit.Movement.MovementSpace CurrentMovementSpace => currentMovementSpace;
        public CharacterController Controller => characterController;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            CreateInputActions();
            SetMovementSpace(startingMovementSpace);
        }

        private void OnEnable()
        {
            if (moveAction == null)
                CreateInputActions();

            moveAction?.Enable();
            sprintAction?.Enable();
            jumpAction?.Enable();

            if (currentMovementSpace == null && startingMovementSpace != null)
                SetMovementSpace(startingMovementSpace);
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            sprintAction?.Disable();
            jumpAction?.Disable();
            jumpRequested = false;
        }

        private void OnDestroy()
        {
            moveAction?.Dispose();
            sprintAction?.Dispose();
            jumpAction?.Dispose();
        }

        private void CreateInputActions()
        {
            if (moveAction != null)
                return;

            moveAction = new InputAction("Debug Move");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            sprintAction = new InputAction("Debug Sprint", InputActionType.Button);
            sprintAction.AddBinding("<Keyboard>/leftShift");

            jumpAction = new InputAction("Debug Jump", InputActionType.Button);
            jumpAction.AddBinding("<Keyboard>/space");
            jumpAction.performed += OnJumpPerformed;
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            // Input callback only records the request. Physics consumes it in FixedUpdate.
            jumpRequested = true;
        }

        private void FixedUpdate()
        {
            if (characterController == null || !characterController.enabled)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            Vector2 input = moveAction != null
                ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f)
                : Vector2.zero;

            bool sprinting = sprintAction != null && sprintAction.IsPressed();

            // Input follows the character's current heading, as in the legacy
            // PlayerMovement. MovementSpace progressively rotates this Transform,
            // so holding Right/Left naturally curves movement through a connection.
            Vector3 planarDirection =
                transform.right * input.x +
                transform.forward * input.y;

            if (planarDirection.sqrMagnitude > 1f)
                planarDirection.Normalize();

            // Movement remains ordinary character-relative movement.
            // The transition controller changes only the heading through computed Slerp;
            // no centreline/tangent steering is applied to the pawn.
            float speed = moveSpeed * (sprinting ? sprintMultiplier : 1f);
            Vector3 planarVelocity = planarDirection * speed;

            UpdateVerticalVelocity(deltaTime);

            Vector3 displacement =
                (planarVelocity + Vector3.up * verticalVelocity) * deltaTime;

            characterController.Move(displacement);

            ApplyMovementSpaceConstraints();
        }

        private void UpdateVerticalVelocity(float deltaTime)
        {
            if (characterController.isGrounded)
            {
                if (verticalVelocity < 0f)
                    verticalVelocity = -2f;

                if (jumpRequested)
                {
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    jumpRequested = false;
                }
            }

            verticalVelocity += gravity * deltaTime;
        }

        private void ApplyMovementSpaceConstraints()
        {
            if (!constrainToHardBoundaries || currentMovementSpace == null)
                return;

            Vector3 constrainedPosition =
                currentMovementSpace.BoundaryConstraintCalculation(transform.position, gameObject);

            Vector3 correction = constrainedPosition - transform.position;

            if (correction.sqrMagnitude > 0.000001f)
                characterController.Move(correction);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Trigger discovery is only a fallback for an unassigned pawn.
            if (currentMovementSpace == null)
                TrySetMovementSpace(other);
        }

        private void OnTriggerStay(Collider other)
        {
            if (currentMovementSpace == null)
                TrySetMovementSpace(other);
        }

        private void TrySetMovementSpace(Collider other)
        {
            if (other == null)
                return;

            Gameplay.Unit.Movement.MovementSpace enteredSpace = other.GetComponent<Gameplay.Unit.Movement.MovementSpace>();
            if (enteredSpace == null)
                enteredSpace = other.GetComponentInParent<Gameplay.Unit.Movement.MovementSpace>();

            if (enteredSpace != null)
                SetMovementSpace(enteredSpace);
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
                float currentAngle = Quaternion.Angle(sourceRotation, transform.rotation);
                float currentProgress = totalAngle <= 0.001f
                    ? 0f
                    : Mathf.Clamp01(currentAngle / totalAngle);

                stableBlendProgress = Mathf.Min(blendProgress, currentProgress);
                hasStableBlendProgress = true;
            }

            stableBlendProgress = Mathf.MoveTowards(
                stableBlendProgress,
                blendProgress,
                maxProgressSpeed * deltaTime);

            transform.rotation = Quaternion.Slerp(
                sourceRotation,
                targetRotation,
                Mathf.Clamp01(stableBlendProgress));
        }

        public void SetMovementSpaceRotation(Quaternion rotation)
        {
            transform.rotation = rotation;
            stableBlendProgress = 0f;
            hasStableBlendProgress = false;
        }

        public void OnMovementSpaceChanged(Gameplay.Unit.Movement.MovementSpace newMovementSpace)
        {
            // Registration is already transferred by MovementSpaceManager.
            currentMovementSpace = newMovementSpace;
        }

        public void SetMovementSpace(Gameplay.Unit.Movement.MovementSpace movementSpace)
        {
            if (currentMovementSpace == movementSpace)
                return;

            bool isInitialAffiliation = currentMovementSpace == null && movementSpace != null;

            if (currentMovementSpace != null)
                currentMovementSpace.UnregisterPlayer(gameObject);

            currentMovementSpace = movementSpace;

            if (currentMovementSpace != null)
            {
                currentMovementSpace.RegisterPlayer(gameObject);

                if (isInitialAffiliation && useMovementSpaceOrientation)
                    transform.rotation = currentMovementSpace.transform.rotation;
            }
        }

        public void ResetDebugCharacter(Gameplay.Unit.Movement.MovementSpace movementSpace = null)
        {
            verticalVelocity = 0f;
            jumpRequested = false;

            if (movementSpace != null)
                SetMovementSpace(movementSpace);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!drawDebugGizmos)
                return;

            Gizmos.color = gizmoColor;
            Gizmos.DrawWireSphere(transform.position, 0.15f);

            if (currentMovementSpace != null)
                Gizmos.DrawLine(transform.position, currentMovementSpace.transform.position);
        }
#endif
    }
}
