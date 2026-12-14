using SynthOfRage.Scripts.Gameplay.Unit.Movement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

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
        [FormerlySerializedAs("moveSpeed")]
        [Header("Movement")]
        [SerializeField, Min(0f)] private float _moveSpeed = 5f;
        [FormerlySerializedAs("sprintMultiplier")] [SerializeField, Min(0f)] private float _sprintMultiplier = 1.6f;

        [FormerlySerializedAs("jumpHeight")]
        [Header("Jump / Gravity")]
        [SerializeField, Min(0f)] private float _jumpHeight = 1.2f;
        [FormerlySerializedAs("gravity")] [SerializeField] private float _gravity = -25f;

        [FormerlySerializedAs("startingMovementSpace")]
        [Header("MovementSpace")]
        [Tooltip("MovementSpace assigned at spawn. If empty, the character will affiliate itself when entering a MovementSpace trigger.")]
        [SerializeField] private Gameplay.Unit.Movement.MovementSpace _startingMovementSpace;
        [FormerlySerializedAs("constrainToHardBoundaries")] [SerializeField] private bool _constrainToHardBoundaries = true;
        [FormerlySerializedAs("useMovementSpaceOrientation")] [SerializeField] private bool _useMovementSpaceOrientation = true;

        [FormerlySerializedAs("drawDebugGizmos")]
        [Header("Debug")]
        [SerializeField] private bool _drawDebugGizmos = true;
        [FormerlySerializedAs("gizmoColor")] [SerializeField] private Color _gizmoColor = Color.cyan;

        private CharacterController _characterController;
        [FormerlySerializedAs("currentMovementSpace")] [SerializeField] private Gameplay.Unit.Movement.MovementSpace _currentMovementSpace;
        private InputAction _moveAction;
        private InputAction _sprintAction;
        private InputAction _jumpAction;
        private float _verticalVelocity;
        private bool _jumpRequested;
        private float _stableBlendProgress;
        private bool _hasStableBlendProgress;

        public Gameplay.Unit.Movement.MovementSpace CurrentMovementSpace => _currentMovementSpace;
        public CharacterController Controller => _characterController;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            CreateInputActions();
            SetMovementSpace(_startingMovementSpace);
        }

        private void OnEnable()
        {
            if (_moveAction == null)
                CreateInputActions();

            _moveAction?.Enable();
            _sprintAction?.Enable();
            _jumpAction?.Enable();

            if (_currentMovementSpace == null && _startingMovementSpace != null)
                SetMovementSpace(_startingMovementSpace);
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _sprintAction?.Disable();
            _jumpAction?.Disable();
            _jumpRequested = false;
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
            _sprintAction?.Dispose();
            _jumpAction?.Dispose();
        }

        private void CreateInputActions()
        {
            if (_moveAction != null)
                return;

            _moveAction = new InputAction("Debug Move");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            _sprintAction = new InputAction("Debug Sprint", InputActionType.Button);
            _sprintAction.AddBinding("<Keyboard>/leftShift");

            _jumpAction = new InputAction("Debug Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.performed += OnJumpPerformed;
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            // Input callback only records the request. Physics consumes it in FixedUpdate.
            _jumpRequested = true;
        }

        private void FixedUpdate()
        {
            if (_characterController == null || !_characterController.enabled)
                return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            Vector2 input = _moveAction != null
                ? Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f)
                : Vector2.zero;

            bool sprinting = _sprintAction != null && _sprintAction.IsPressed();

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
            float speed = _moveSpeed * (sprinting ? _sprintMultiplier : 1f);
            Vector3 planarVelocity = planarDirection * speed;

            UpdateVerticalVelocity(deltaTime);

            Vector3 displacement =
                (planarVelocity + Vector3.up * _verticalVelocity) * deltaTime;

            _characterController.Move(displacement);

            ApplyMovementSpaceConstraints();
        }

        private void UpdateVerticalVelocity(float deltaTime)
        {
            if (_characterController.isGrounded)
            {
                if (_verticalVelocity < 0f)
                    _verticalVelocity = -2f;

                if (_jumpRequested)
                {
                    _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
                    _jumpRequested = false;
                }
            }

            _verticalVelocity += _gravity * deltaTime;
        }

        private void ApplyMovementSpaceConstraints()
        {
            if (!_constrainToHardBoundaries || _currentMovementSpace == null)
                return;

            Vector3 constrainedPosition =
                _currentMovementSpace.BoundaryConstraintCalculation(transform.position, gameObject);

            Vector3 correction = constrainedPosition - transform.position;

            if (correction.sqrMagnitude > 0.000001f)
                _characterController.Move(correction);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Trigger discovery is only a fallback for an unassigned pawn.
            if (_currentMovementSpace == null)
                TrySetMovementSpace(other);
        }

        private void OnTriggerStay(Collider other)
        {
            if (_currentMovementSpace == null)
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
            if (!_hasStableBlendProgress)
            {
                float totalAngle = Quaternion.Angle(sourceRotation, targetRotation);
                float currentAngle = Quaternion.Angle(sourceRotation, transform.rotation);
                float currentProgress = totalAngle <= 0.001f
                    ? 0f
                    : Mathf.Clamp01(currentAngle / totalAngle);

                _stableBlendProgress = Mathf.Min(blendProgress, currentProgress);
                _hasStableBlendProgress = true;
            }

            _stableBlendProgress = Mathf.MoveTowards(
                _stableBlendProgress,
                blendProgress,
                maxProgressSpeed * deltaTime);

            transform.rotation = Quaternion.Slerp(
                sourceRotation,
                targetRotation,
                Mathf.Clamp01(_stableBlendProgress));
        }

        public void SetMovementSpaceRotation(Quaternion rotation)
        {
            transform.rotation = rotation;
            _stableBlendProgress = 0f;
            _hasStableBlendProgress = false;
        }

        public void OnMovementSpaceChanged(Gameplay.Unit.Movement.MovementSpace newMovementSpace)
        {
            // Registration is already transferred by MovementSpaceManager.
            _currentMovementSpace = newMovementSpace;
        }

        public void SetMovementSpace(Gameplay.Unit.Movement.MovementSpace movementSpace)
        {
            if (_currentMovementSpace == movementSpace)
                return;

            bool isInitialAffiliation = _currentMovementSpace == null && movementSpace != null;

            if (_currentMovementSpace != null)
                _currentMovementSpace.UnregisterPlayer(gameObject);

            _currentMovementSpace = movementSpace;

            if (_currentMovementSpace != null)
            {
                _currentMovementSpace.RegisterPlayer(gameObject);

                if (isInitialAffiliation && _useMovementSpaceOrientation)
                    transform.rotation = _currentMovementSpace.transform.rotation;
            }
        }

        public void ResetDebugCharacter(Gameplay.Unit.Movement.MovementSpace movementSpace = null)
        {
            _verticalVelocity = 0f;
            _jumpRequested = false;

            if (movementSpace != null)
                SetMovementSpace(movementSpace);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_drawDebugGizmos)
                return;

            Gizmos.color = _gizmoColor;
            Gizmos.DrawWireSphere(transform.position, 0.15f);

            if (_currentMovementSpace != null)
                Gizmos.DrawLine(transform.position, _currentMovementSpace.transform.position);
        }
#endif
    }
}
