using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.Serialization;

namespace _Old.Gameplay.Unit.Player
{
    public class PlayerCore : MonoBehaviour
    {
        public enum PlayerInputMap
        {
            Gameplay,
            UI
        }

        // ─────────────────────────────────────────────
        // Dev Settings
        // ─────────────────────────────────────────────

        [FormerlySerializedAs("debugEnabled")]
        [Header("Dev Settings")]
        [SerializeField] private bool _debugEnabled;

        // ─────────────────────────────────────────────
        // Local Multiplayer
        // ─────────────────────────────────────────────

        [FormerlySerializedAs("playerIndex")]
        [Header("Local Multiplayer")]
        [Tooltip("0 = Player 1 / First Gamepad. 1 = Player 2 / Second Gamepad.")]
        [SerializeField, Range(0, 4)] private int _playerIndex;

        public int PlayerIndex => _playerIndex;
        public Gamepad AssignedGamepad { get; private set; }
        public bool HasAssignedGamepad => AssignedGamepad != null;

        private InputActionAsset _runtimeActions;
        private InputUser _inputUser;
        private bool _inputUserInitialized;

        private InputActionReference[] _originalActionReferences;
        private readonly List<InputActionReference> _runtimeActionReferences = new();

        // ─────────────────────────────────────────────
        // Gameplay Input Actions
        // ─────────────────────────────────────────────

        [FormerlySerializedAs("moveAction")]
        [Header("Gameplay Input Actions")]
        [SerializeField] private InputActionReference _moveAction;
        [FormerlySerializedAs("jumpAction")] [SerializeField] private InputActionReference _jumpAction;
        [FormerlySerializedAs("dashAction")] [SerializeField] private InputActionReference _dashAction;
        [FormerlySerializedAs("atkLAction")] [SerializeField] private InputActionReference _atkLAction;
        [FormerlySerializedAs("atkHAction")] [SerializeField] private InputActionReference _atkHAction;
        [FormerlySerializedAs("guardAction")] [SerializeField] private InputActionReference _guardAction;
        [FormerlySerializedAs("atkSpAction")] [SerializeField] private InputActionReference _atkSpAction;
        [FormerlySerializedAs("pauseAction")] [SerializeField] private InputActionReference _pauseAction;

        // ─────────────────────────────────────────────
        // UI Input Actions
        // ─────────────────────────────────────────────

        [FormerlySerializedAs("uiMoveAction")]
        [Header("UI Input Actions")]
        [SerializeField] private InputActionReference _uiMoveAction;
        [FormerlySerializedAs("uiPauseAction")] [SerializeField] private InputActionReference _uiPauseAction;
        [FormerlySerializedAs("validateAction")] [SerializeField] private InputActionReference _validateAction;
        [FormerlySerializedAs("cancelAction")] [SerializeField] private InputActionReference _cancelAction;
        [FormerlySerializedAs("panelAction")] [SerializeField] private InputActionReference _panelAction;

        // ─────────────────────────────────────────────
        // Gameplay Events
        // ─────────────────────────────────────────────

        public event Action<Vector2> OnPlayerMove;
        public event Action OnPlayerJump;
        public event Action OnPlayerDash;
        public event Action OnPlayerAtkL;
        public event Action OnPlayerAtkH;
        public event Action<bool> OnPlayerGuard;
        public event Action OnPlayerAtkSp;
        public event Action OnPlayerPause;

        // ─────────────────────────────────────────────
        // UI Events
        // ─────────────────────────────────────────────

        public event Action<Vector2> OnUIMove;
        public event Action OnUIPause;
        public event Action OnUIValidate;
        public event Action OnUICancel;
        public event Action OnUIPanelPrevious;
        public event Action OnUIPanelNext;

        // ─────────────────────────────────────────────
        // Input Map Events
        // ─────────────────────────────────────────────

        public event Action<PlayerInputMap> OnInputMapChanged;

        // ─────────────────────────────────────────────
        // Properties
        // ─────────────────────────────────────────────

        public PlayerInputMap CurrentInputMap { get; private set; }

        private bool _inputMapInitialized;

        // ─────────────────────────────────────────────
        // Unity
        // ─────────────────────────────────────────────

        private void Awake()
        {
            CurrentInputMap = PlayerInputMap.Gameplay;
            _inputMapInitialized = false;
        }

        private void OnEnable()
        {
            InitializePlayerInput();

            RegisterGameplayCallbacks();
            RegisterUICallbacks();

            SwitchToGameplay();
        }

        private void OnDisable()
        {
            UnregisterGameplayCallbacks();
            UnregisterUICallbacks();

            DisableGameplayMap();
            DisableUIMap();

            CleanupPlayerInput();

            _inputMapInitialized = false;
        }

        // ─────────────────────────────────────────────
        // Local Multiplayer Initialization
        // ─────────────────────────────────────────────

        private void InitializePlayerInput()
        {
            InputActionReference[] originalReferences =
            {
                _moveAction,
                _jumpAction,
                _dashAction,
                _atkLAction,
                _atkHAction,
                _guardAction,
                _atkSpAction,
                _pauseAction,

                _uiMoveAction,
                _uiPauseAction,
                _validateAction,
                _cancelAction,
                _panelAction
            };

            InputActionReference firstReference = null;

            foreach (InputActionReference reference in originalReferences)
            {
                if (reference != null)
                {
                    firstReference = reference;
                    break;
                }
            }

            if (firstReference == null)
            {
                Debug.LogError(
                    "[PlayerCore] No Input Actions assigned.",
                    this
                );

                return;
            }

            InputActionAsset sourceAsset =
                firstReference.action.actionMap.asset;

            // Verify that every action belongs to the same asset.
            foreach (InputActionReference reference in originalReferences)
            {
                if (reference != null &&
                    reference.action.actionMap.asset != sourceAsset)
                {
                    Debug.LogError(
                        "[PlayerCore] All Input Actions must belong to the same Input Action Asset.",
                        this
                    );

                    return;
                }
            }

            _originalActionReferences = originalReferences;

            // Create an independent Input Action Asset for this player.
            _runtimeActions = Instantiate(sourceAsset);

            InputActionReference[] clonedReferences =
                new InputActionReference[originalReferences.Length];

            for (int i = 0; i < originalReferences.Length; i++)
            {
                if (originalReferences[i] == null)
                    continue;

                InputAction action = _runtimeActions.FindAction(
                    originalReferences[i].action.id.ToString()
                );

                if (action == null)
                {
                    Debug.LogError(
                        $"[PlayerCore] Could not find cloned action: {originalReferences[i].action.name}",
                        this
                    );

                    continue;
                }

                InputActionReference reference =
                    InputActionReference.Create(action);

                clonedReferences[i] = reference;
                _runtimeActionReferences.Add(reference);
            }

            // Replace serialized references with player-specific references.
            SetInputReferences(clonedReferences);

            // Create an independent Input User.
            _inputUser = InputUser.CreateUserWithoutPairedDevices();

            _inputUser.AssociateActionsWithUser(_runtimeActions);

            _inputUserInitialized = true;

            // Automatically assign the correct gamepad.
            TryAssignGamepad();

            // Listen for device connections and disconnections.
            InputSystem.onDeviceChange += HandleDeviceChange;

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] Player {_playerIndex + 1} initialized.",
                    this
                );
            }
        }

        private void SetInputReferences(
            InputActionReference[] references)
        {
            _moveAction = references[0];
            _jumpAction = references[1];
            _dashAction = references[2];
            _atkLAction = references[3];
            _atkHAction = references[4];
            _guardAction = references[5];
            _atkSpAction = references[6];
            _pauseAction = references[7];

            _uiMoveAction = references[8];
            _uiPauseAction = references[9];
            _validateAction = references[10];
            _cancelAction = references[11];
            _panelAction = references[12];
        }

        // ─────────────────────────────────────────────
        // Gamepad Assignment
        // ─────────────────────────────────────────────

        private void TryAssignGamepad()
        {
            if (!_inputUserInitialized)
                return;

            if (AssignedGamepad != null)
                return;

            if (Gamepad.all.Count <= _playerIndex)
                return;

            // Player 1 uses Gamepad 0.
            // Player 2 uses Gamepad 1.
            Gamepad gamepad = Gamepad.all[_playerIndex];

            if (gamepad == null || !gamepad.added)
                return;

            // Prevent assigning a gamepad already used by another Input User.
            InputUser? existingUser =
                InputUser.FindUserPairedToDevice(gamepad);

            if (existingUser.HasValue && existingUser.Value.valid)
            {
                // The gamepad is already assigned to another player.
                if (existingUser.Value.id != _inputUser.id)
                {
                    if (_debugEnabled)
                    {
                        Debug.LogWarning(
                            $"[PlayerCore] Gamepad {_playerIndex + 1} is already paired with another Input User.",
                            this
                        );
                    }

                    return;
                }
            }

            // Pair the gamepad with this player's Input User.
            _inputUser = InputUser.PerformPairingWithDevice(
                gamepad,
                _inputUser
            );

            AssignedGamepad = gamepad;

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] Player {_playerIndex + 1} assigned to {gamepad.displayName}.",
                    this
                );
            }
        }

        private void HandleDeviceChange(
            InputDevice device,
            InputDeviceChange change)
        {
            if (device is not Gamepad gamepad)
                return;

            // Handle disconnection.
            if (change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Disconnected)
            {
                if (AssignedGamepad == gamepad)
                {
                    if (_debugEnabled)
                    {
                        Debug.LogWarning(
                            $"[PlayerCore] Player {_playerIndex + 1} gamepad disconnected.",
                            this
                        );
                    }

                    if (_inputUserInitialized && _inputUser.valid)
                        _inputUser.UnpairDevices();

                    AssignedGamepad = null;
                }

                return;
            }

            // Handle connection or reconnection.
            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Reconnected)
            {
                TryAssignGamepad();
            }
        }

        // ─────────────────────────────────────────────
        // Cleanup
        // ─────────────────────────────────────────────

        private void CleanupPlayerInput()
        {
            InputSystem.onDeviceChange -= HandleDeviceChange;

            AssignedGamepad = null;

            if (_inputUserInitialized && _inputUser.valid)
            {
                _inputUser.UnpairDevicesAndRemoveUser();
            }

            _inputUserInitialized = false;

            // Restore original serialized references.
            if (_originalActionReferences != null)
            {
                SetInputReferences(_originalActionReferences);
                _originalActionReferences = null;
            }

            // Destroy temporary references.
            foreach (InputActionReference reference in _runtimeActionReferences)
            {
                if (reference != null)
                    Destroy(reference);
            }

            _runtimeActionReferences.Clear();

            // Destroy the player's private action asset.
            if (_runtimeActions != null)
            {
                Destroy(_runtimeActions);
                _runtimeActions = null;
            }
        }

        // ─────────────────────────────────────────────
        // Gameplay Registration
        // ─────────────────────────────────────────────

        private void RegisterGameplayCallbacks()
        {
            if (_moveAction != null)
            {
                _moveAction.action.performed += HandleMove;
                _moveAction.action.canceled += HandleMove;
            }

            if (_jumpAction != null)
                _jumpAction.action.performed += HandleJump;

            if (_dashAction != null)
                _dashAction.action.performed += HandleDash;

            if (_atkLAction != null)
                _atkLAction.action.performed += HandleAtkL;

            if (_atkHAction != null)
                _atkHAction.action.performed += HandleAtkH;

            if (_guardAction != null)
            {
                _guardAction.action.performed += HandleGuardStarted;
                _guardAction.action.canceled += HandleGuardCanceled;
            }

            if (_atkSpAction != null)
                _atkSpAction.action.performed += HandleAtkSp;

            if (_pauseAction != null)
                _pauseAction.action.performed += HandlePause;
        }

        private void UnregisterGameplayCallbacks()
        {
            if (_moveAction != null)
            {
                _moveAction.action.performed -= HandleMove;
                _moveAction.action.canceled -= HandleMove;
            }

            if (_jumpAction != null)
                _jumpAction.action.performed -= HandleJump;

            if (_dashAction != null)
                _dashAction.action.performed -= HandleDash;

            if (_atkLAction != null)
                _atkLAction.action.performed -= HandleAtkL;

            if (_atkHAction != null)
                _atkHAction.action.performed -= HandleAtkH;

            if (_guardAction != null)
            {
                _guardAction.action.performed -= HandleGuardStarted;
                _guardAction.action.canceled -= HandleGuardCanceled;
            }

            if (_atkSpAction != null)
                _atkSpAction.action.performed -= HandleAtkSp;

            if (_pauseAction != null)
                _pauseAction.action.performed -= HandlePause;
        }

        // ─────────────────────────────────────────────
        // UI Registration
        // ─────────────────────────────────────────────

        private void RegisterUICallbacks()
        {
            if (_uiMoveAction != null)
            {
                _uiMoveAction.action.performed += HandleUIMove;
                _uiMoveAction.action.canceled += HandleUIMove;
            }

            if (_uiPauseAction != null)
                _uiPauseAction.action.performed += HandleUIPause;

            if (_validateAction != null)
                _validateAction.action.performed += HandleUIValidate;

            if (_cancelAction != null)
                _cancelAction.action.performed += HandleUICancel;

            if (_panelAction != null)
                _panelAction.action.performed += HandleUIPanel;
        }

        private void UnregisterUICallbacks()
        {
            if (_uiMoveAction != null)
            {
                _uiMoveAction.action.performed -= HandleUIMove;
                _uiMoveAction.action.canceled -= HandleUIMove;
            }

            if (_uiPauseAction != null)
                _uiPauseAction.action.performed -= HandleUIPause;

            if (_validateAction != null)
                _validateAction.action.performed -= HandleUIValidate;

            if (_cancelAction != null)
                _cancelAction.action.performed -= HandleUICancel;

            if (_panelAction != null)
                _panelAction.action.performed -= HandleUIPanel;
        }

        // ─────────────────────────────────────────────
        // Gameplay Input Callbacks
        // ─────────────────────────────────────────────

        private void HandleMove(InputAction.CallbackContext context)
        {
            Vector2 direction = context.ReadValue<Vector2>();
            OnPlayerMove?.Invoke(direction);
        }

        private void HandleJump(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Jump");

            OnPlayerJump?.Invoke();
        }

        private void HandleDash(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Dash");

            OnPlayerDash?.Invoke();
        }

        private void HandleAtkL(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] AtkL");

            OnPlayerAtkL?.Invoke();
        }

        private void HandleAtkH(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] AtkH");

            OnPlayerAtkH?.Invoke();
        }

        private void HandleGuardStarted(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Guard : START");

            OnPlayerGuard?.Invoke(true);
        }

        private void HandleGuardCanceled(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Guard : STOP");

            OnPlayerGuard?.Invoke(false);
        }

        private void HandleAtkSp(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] AtkSp");

            OnPlayerAtkSp?.Invoke();
        }

        private void HandlePause(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Pause : Gameplay -> UI");

            OnPlayerPause?.Invoke();
            SwitchToUI();
        }

        // ─────────────────────────────────────────────
        // UI Input Callbacks
        // ─────────────────────────────────────────────

        private void HandleUIMove(InputAction.CallbackContext context)
        {
            Vector2 direction = context.ReadValue<Vector2>();

            if (_debugEnabled)
                Debug.Log($"[PlayerCore] UI Move : {direction}");

            OnUIMove?.Invoke(direction);
        }

        private void HandleUIPause(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] Pause : UI -> Gameplay");

            OnUIPause?.Invoke();
            SwitchToGameplay();
        }

        private void HandleUIValidate(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] UI Validate");

            OnUIValidate?.Invoke();
        }

        private void HandleUICancel(InputAction.CallbackContext context)
        {
            if (_debugEnabled)
                Debug.Log("[PlayerCore] UI Cancel");

            OnUICancel?.Invoke();
        }

        private void HandleUIPanel(InputAction.CallbackContext context)
        {
            float direction = context.ReadValue<float>();

            if (_debugEnabled)
                Debug.Log($"[PlayerCore] UI Panel : {direction}");

            if (direction < 0f)
            {
                OnUIPanelPrevious?.Invoke();
            }
            else if (direction > 0f)
            {
                OnUIPanelNext?.Invoke();
            }
        }

        // ─────────────────────────────────────────────
        // Input Map Switching
        // ─────────────────────────────────────────────

        public void SwitchToGameplay()
        {
            SwitchInputMap(PlayerInputMap.Gameplay);
        }

        public void SwitchToUI()
        {
            SwitchInputMap(PlayerInputMap.UI);
        }

        public void SwitchInputMap(PlayerInputMap targetMap)
        {
            if (_inputMapInitialized && CurrentInputMap == targetMap)
                return;

            DisableGameplayMap();
            DisableUIMap();

            CurrentInputMap = targetMap;

            switch (targetMap)
            {
                case PlayerInputMap.Gameplay:
                    EnableGameplayMap();
                    break;

                case PlayerInputMap.UI:
                    EnableUIMap();
                    break;
            }

            _inputMapInitialized = true;

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] Input Map Changed : {CurrentInputMap}"
                );
            }

            OnInputMapChanged?.Invoke(CurrentInputMap);
        }

        // ─────────────────────────────────────────────
        // Gameplay Action Map
        // ─────────────────────────────────────────────

        private void EnableGameplayMap()
        {
            if (_moveAction == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayerCore)}] Gameplay Move Action reference is missing.",
                    this
                );

                return;
            }

            InputActionMap actionMap = _moveAction.action.actionMap;

            if (actionMap == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayerCore)}] Gameplay Move Action does not belong to an Action Map.",
                    this
                );

                return;
            }

            actionMap.Enable();

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] Gameplay Action Map : ENABLED ({actionMap.name})"
                );
            }
        }

        private void DisableGameplayMap()
        {
            if (_moveAction == null)
                return;

            InputActionMap actionMap = _moveAction.action.actionMap;

            if (actionMap == null)
                return;

            actionMap.Disable();

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] Gameplay Action Map : DISABLED ({actionMap.name})"
                );
            }
        }

        // ─────────────────────────────────────────────
        // UI Action Map
        // ─────────────────────────────────────────────

        private void EnableUIMap()
        {
            if (_uiMoveAction == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayerCore)}] UI Move Action reference is missing.",
                    this
                );

                return;
            }

            InputActionMap actionMap = _uiMoveAction.action.actionMap;

            if (actionMap == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayerCore)}] UI Move Action does not belong to an Action Map.",
                    this
                );

                return;
            }

            actionMap.Enable();

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] UI Action Map : ENABLED ({actionMap.name})"
                );
            }
        }

        private void DisableUIMap()
        {
            if (_uiMoveAction == null)
                return;

            InputActionMap actionMap = _uiMoveAction.action.actionMap;

            if (actionMap == null)
                return;

            actionMap.Disable();

            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerCore] UI Action Map : DISABLED ({actionMap.name})"
                );
            }
        }
    }
}
