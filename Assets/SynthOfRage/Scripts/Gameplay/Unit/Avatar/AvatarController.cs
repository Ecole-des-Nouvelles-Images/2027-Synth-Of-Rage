using System;
using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SynthOfRage.Scripts.Gameplay.Unit.Avatar
{
    [RequireComponent(typeof(Avatar), typeof(PlayerInput))]
    public partial class AvatarController : MonoBehaviour
    {
        #region Static Input Debug Events

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION

        /// <summary>Controls whenever <c>PlayerControllers</c> should log the input events for debugging.</summary>
        /// <seealso cref="DebugController"/>
        [AutoStaticsCleanup] private static bool _debugInputEvent = false;

        /// <summary>
        /// Leverage Unity's InputSystem event bus to debug <i><b>any</b></i> InputAction performed, depending on the state of <see cref="_debugInputEvent"/>.
        /// </summary>
        /// <param name="forceDisable">Request the method to bypass the standard toggle and force to unsubscribe from the InputSystem event bus.</param>
        public static void ToggleInputEventsDebug(bool forceDisable = false)
        {
            bool wasEnabled = _debugInputEvent;
            _debugInputEvent = forceDisable ? false : !_debugInputEvent;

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

        [SerializeField] private InputActionAsset inputActionAsset;

        private PlayerInput _playerInputs;
        private InputBuffer _inputBuffer;

        private InputActionMap _gameplayMap;
        private InputActionMap _uiMap;

        private InputAction _move;
        private InputAction _jump;
        private InputAction _dash;
        private InputAction _attackLight;
        private InputAction _attackHeavy;
        private InputAction _special;
        private InputAction _interaction;

        /// <summary>An <c>InputAction</c> wrapper that also hold callbacks for the event subscription process</summary>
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

        public void TogglesActionMaps()
        {
            if (_playerInputs.currentActionMap.name == "Gameplay")
                _playerInputs.SwitchCurrentActionMap("UI");
            else
                _playerInputs.SwitchCurrentActionMap("Gameplay");
        }

        private void RegisterInputActionFields()
        {
            if (!inputActionAsset)
                inputActionAsset = InputSystem.actions;

            _gameplayMap = inputActionAsset.FindActionMap("Gameplay", false);
            _uiMap = inputActionAsset.FindActionMap("UI", false);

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
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateMoveCommand());
        }
        private void OnMoveEndInputCallback(InputAction.CallbackContext ctx)
        {
        }
        private void OnJumpInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateJumpCommand());
        }
        private void OnDashInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateDashCommand());
        }
        private void OnAttackLightInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateLightAttackCommand());
        }
        private void OnAttackHeavyInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateHeavyAttackCommand());
        }
        private void OnSpecialInputCallback(InputAction.CallbackContext ctx)
        {
            _inputBuffer.StackInputCommand(InputCommandFactory.CreateSpecialCommand());
        }
        private void OnInteractionInputCallback(InputAction.CallbackContext ctx)
        {
        }

        #endregion
    }
}
