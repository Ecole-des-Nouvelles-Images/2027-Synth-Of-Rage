using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    [RequireComponent(typeof(Avatar), typeof(PlayerInput))]
    public partial class AvatarController : MonoBehaviour
    {
        #region Static Input Debug Events

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION

        /// <summary>Controls whenever <c>PlayerControllers</c> should log the input events for debugging.</summary>
        /// <seealso cref="T:SynthOfRage.Scripts.Debug.Console.DebugController"/>
        [AutoStaticsCleanup] private static bool _debugInputEvent;

        /// <summary>
        /// Leverage Unity's InputSystem event bus to debug <i><b>any</b></i> InputAction performed, depending on the state of <see cref="_debugInputEvent"/>.
        /// </summary>
        /// <param name="forceDisable">Request the method to bypass the standard toggle and force to unsubscribe from the InputSystem event bus.</param>
        public static void ToggleInputEventsDebug(bool forceDisable = false)
        {
            bool wasEnabled = _debugInputEvent;
            _debugInputEvent = !forceDisable && !_debugInputEvent;

            if (_debugInputEvent && !wasEnabled)
                InputSystem.onActionChange += OnGlobalActionChange;
            else if (!_debugInputEvent && wasEnabled)
                InputSystem.onActionChange -= OnGlobalActionChange;

            UnityEngine.Debug.Log($"[AvatarController] Input debugging is now {(_debugInputEvent ? "ENABLED" : "DISABLED")}.");
        }

        private static void OnGlobalActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed) return;

            InputAction action = (InputAction)obj;

            UnityEngine.Debug.Log($"[AvatarController] Input {action.name} was performed.");
        }

#endif

        #endregion

        [FormerlySerializedAs("inputActionAsset")] [SerializeField] private InputActionAsset _inputActionAsset;

        [Header("Held input")]
        [Tooltip("Seconds the Move input is still considered held after release — bridges analog-stick dead-zone pass-through so the FSM doesn't dip into Idle mid-flick")]
        [SerializeField] private float _moveHoldGrace = 0.1f;

        private PlayerInput _playerInputs;
        private InputBuffer _inputBuffer;
        private float _moveHeldUntil;

        private InputActionMap _gameplayMap;
        private InputActionMap _uiMap; // TODO: Add methods to swap Gameplay and UI action maps

        private InputAction _move;
        private InputAction _jump;
        private InputAction _dash;
        private InputAction _attackLight;
        private InputAction _attackHeavy;
        private InputAction _special;
        private InputAction _interaction;

        /// <summary>An <see cref="InputAction"/> wrapper that also hold callbacks for the event subscription process</summary>
        private struct InputActionSubscription
        {
            public InputAction Action;
            public Action<InputAction.CallbackContext> Started;
            public Action<InputAction.CallbackContext> Performed;
            public Action<InputAction.CallbackContext> Canceled;
        }
        private List<InputActionSubscription> _subscriptions;

        private bool _subscribed;

        private void Start()
        {
            _inputBuffer = GetComponent<Avatar>().InputBuffer;
            RegisterInputActionFields();

            SetInputActionSubscription(true);
        }

        private void OnDestroy()
        {
            SetInputActionSubscription(false);
        }

        /// <summary>
        /// Held move input: while the Move action is pressed — plus a short grace after release
        /// (<see cref="_moveHoldGrace"/>, so a quick analog-stick flick through the deadline doesn't drop the input) —
        /// keep a Move command in the buffer so the FSM stays
        /// in Move (or re-enters it as soon as the current state is over). Only stack when the top of the buffer
        /// isn't already a Move command — the buffer's strict priority check would drop the duplicate anyway,
        /// and this avoids a log line per frame.
        /// </summary>
        private void Update()
        {
            if (_move == null)
            {
                Log.Error($"InputAction \"Move\" is not set. Please check the {_inputActionAsset.name}.asset.");
                throw new NullReferenceException();
            }

            if (_move.IsPressed())
                _moveHeldUntil = Time.time + _moveHoldGrace;

            if (Time.time < _moveHeldUntil && !MoveOnTop())
                _inputBuffer.Stack(InputCommandFactory.CreateMoveCommand(_move.ReadValue<Vector2>()));
        }

        private bool MoveOnTop()
            => _inputBuffer.Commands.Count > 0 && _inputBuffer.Commands.Last.Value.Type == ECommandType.Move;

        public void TogglesActionMaps()
        {
            _playerInputs.SwitchCurrentActionMap(_playerInputs.currentActionMap.name == "Gameplay" ? "UI" : "Gameplay");
        }

        private void RegisterInputActionFields()
        {
            if (!_inputActionAsset)
                _inputActionAsset = InputSystem.actions;

            _gameplayMap = _inputActionAsset.FindActionMap("Gameplay", true);
            _uiMap = _inputActionAsset.FindActionMap("UI", true);

            _move = _gameplayMap.FindAction("Move", true);
            _jump = _gameplayMap.FindAction("Jump", true);
            _dash = _gameplayMap.FindAction("Dash", true);
            _attackLight = _gameplayMap.FindAction("AttackLight", true);
            _attackHeavy = _gameplayMap.FindAction("AttackHeavy", true);
            _special = _gameplayMap.FindAction("Special", true);
            _interaction = _gameplayMap.FindAction("Interact", true);
        }

        /// <summary>
        /// Process the subscription of the <see cref="InputAction"/>'s events to their callbacks.
        /// </summary>
        /// <param name="subscribe">Should the method subscribe events to their callbacks or rather unsubscribe them.</param>
        public void SetInputActionSubscription(bool subscribe)
        {
            if (subscribe)
            {
                _move.started += OnMoveInputCallback;
                _move.canceled += OnMoveEndInputCallback;
                _jump.performed += OnJumpInputCallback;
                _dash.performed += OnDashInputCallback;
                _attackLight.performed += OnAttackLightInputCallback;
                _attackHeavy.performed += OnAttackHeavyInputCallback;
                _special.performed += OnSpecialInputCallback;
                _interaction.performed += OnInteractionInputCallback;
            }
            else
            {
                _move.started -= OnMoveInputCallback;
                _move.canceled -= OnMoveEndInputCallback;
                _jump.performed -= OnJumpInputCallback;
                _dash.performed -= OnDashInputCallback;
                _attackLight.performed -= OnAttackLightInputCallback;
                _attackHeavy.performed -= OnAttackHeavyInputCallback;
                _special.performed -= OnSpecialInputCallback;
                _interaction.performed -= OnInteractionInputCallback;
            }
        }

        #region Input Event Callbacks

        private void OnMoveInputCallback(InputAction.CallbackContext ctx)
        {
            // CallbackContext is sampled here; only its Vector2 value is stored in the buffered command.
            _inputBuffer.Stack(InputCommandFactory.CreateMoveCommand(ctx.ReadValue<Vector2>()));
        }
        private void OnMoveEndInputCallback(InputAction.CallbackContext ctx)
        {
            // Release: nothing to do here. Update()'s hold-grace keeps the Move command flowing for _moveHoldGrace
            // seconds (bridging deadline flickers), then stops; the next FixedUpdate then consumes an Empty command,
            // which resolves to FSM.DefaultState (Idle). Move is cancellable at equal priority (0 >= 0), so it exits then.
        }
        private void OnJumpInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.Stack(InputCommandFactory.CreateJumpCommand());
        }
        private void OnDashInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.Stack(InputCommandFactory.CreateDashCommand());
        }
        private void OnAttackLightInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.Stack(InputCommandFactory.CreateLightAttackCommand());
        }
        private void OnAttackHeavyInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.Stack(InputCommandFactory.CreateHeavyAttackCommand());
        }
        private void OnSpecialInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.Stack(InputCommandFactory.CreateSpecialCommand());
        }
        private void OnInteractionInputCallback(InputAction.CallbackContext ctx)
        {
        }

        #endregion
    }
}
