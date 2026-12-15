using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem

{
    [RequireComponent(typeof(CharacterController))]
    public class VDummyCharacter : MonoBehaviour
    {
        [FormerlySerializedAs("moveSpeed")]
        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 5f;

        [FormerlySerializedAs("minZ")]
        [Header("Movement Limits")]
        [SerializeField] private float _minZ = -3.5f;
        [FormerlySerializedAs("maxZ")] [SerializeField] private float _maxZ = 3.5f;

        [FormerlySerializedAs("jumpHeight")]
        [Header("Jump")]
        [SerializeField] private float _jumpHeight = 2f;
        [FormerlySerializedAs("gravity")] [SerializeField] private float _gravity = -20f;

        [FormerlySerializedAs("horizontalAction")]
        [Header("Input Actions")]
        [SerializeField] private InputActionReference _horizontalAction;
        [FormerlySerializedAs("verticalAction")] [SerializeField] private InputActionReference _verticalAction;
        [FormerlySerializedAs("jumpAction")] [SerializeField] private InputActionReference _jumpAction;

        private CharacterController _controller;
        private Vector3 _velocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            _horizontalAction.action.Enable();
            _verticalAction.action.Enable();
            _jumpAction.action.Enable();
        }

        private void OnDisable()
        {
            _horizontalAction.action.Disable();
            _verticalAction.action.Disable();
            _jumpAction.action.Disable();
        }

        private void Update()
        {
            Move();
            ApplyGravity();
            Jump();
        }
        
        private void Move()
        {
            float horizontal = _horizontalAction.action.ReadValue<float>();
            float vertical = _verticalAction.action.ReadValue<float>();

            GetComponent<SpriteRenderer>().flipX = horizontal switch
            {
                < 0f => true,
                > 0f => false,
                _ => GetComponent<SpriteRenderer>().flipX
            };
            Vector3 movement = new Vector3(horizontal, 0f, vertical);

            // Évite d'aller plus vite en diagonale
            movement = Vector3.ClampMagnitude(movement, 1f);

            movement *= _moveSpeed * Time.deltaTime;

            // Calcule la position finale souhaitée
            Vector3 targetPosition = transform.position + movement;

            // Clamp la position finale sur Z
            targetPosition.z = Mathf.Clamp(targetPosition.z, _minZ, _maxZ);

            // Recalcule le mouvement réel autorisé
            movement = targetPosition - transform.position;

            _controller.Move(movement);
        }
        
        private void Jump()
        {
            if (_jumpAction.action.WasPressedThisFrame() && _controller.isGrounded)
            {
                _velocity.y = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            }
        }

        private void ApplyGravity()
        {
            if (_controller.isGrounded && _velocity.y < 0f)
            {
                _velocity.y = -2f;
            }

            _velocity.y += _gravity * Time.deltaTime;

            _controller.Move(_velocity * Time.deltaTime);
        }
    }
}

