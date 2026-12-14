using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Old.Gameplay.Unit.Player
{
    public class PlayerObserver : MonoBehaviour
    {
        [FormerlySerializedAs("playerCore")]
        [Header("References")]
        [SerializeField] private PlayerCore _playerCore;

        [FormerlySerializedAs("debugEnabled")]
        [Header("Dev Settings")]
        [SerializeField] private bool _debugEnabled;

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

        public event Action<PlayerCore.PlayerInputMap> OnInputMapChanged;

        // ─────────────────────────────────────────────
        // Properties
        // ─────────────────────────────────────────────

        public PlayerCore.PlayerInputMap CurrentInputMap
        {
            get
            {
                if (_playerCore == null)
                    return PlayerCore.PlayerInputMap.Gameplay;

                return _playerCore.CurrentInputMap;
            }
        }

        // ─────────────────────────────────────────────
        // Unity
        // ─────────────────────────────────────────────

        private void OnEnable()
        {
            if (_playerCore == null)
            {
                Debug.LogError(
                    $"[{nameof(PlayerObserver)}] PlayerCore reference is missing.",
                    this
                );

                return;
            }

            // Gameplay
            _playerCore.OnPlayerMove += HandlePlayerMove;
            _playerCore.OnPlayerJump += HandlePlayerJump;
            _playerCore.OnPlayerDash += HandlePlayerDash;
            _playerCore.OnPlayerAtkL += HandlePlayerAtkL;
            _playerCore.OnPlayerAtkH += HandlePlayerAtkH;
            _playerCore.OnPlayerGuard += HandlePlayerGuard;
            _playerCore.OnPlayerAtkSp += HandlePlayerAtkSp;
            _playerCore.OnPlayerPause += HandlePlayerPause;

            // UI
            _playerCore.OnUIMove += HandleUIMove;
            _playerCore.OnUIPause += HandleUIPause;
            _playerCore.OnUIValidate += HandleUIValidate;
            _playerCore.OnUICancel += HandleUICancel;
            _playerCore.OnUIPanelPrevious += HandleUIPanelPrevious;
            _playerCore.OnUIPanelNext += HandleUIPanelNext;

            // Input Map
            _playerCore.OnInputMapChanged += HandleInputMapChanged;
        }

        private void OnDisable()
        {
            if (_playerCore == null)
                return;

            // Gameplay
            _playerCore.OnPlayerMove -= HandlePlayerMove;
            _playerCore.OnPlayerJump -= HandlePlayerJump;
            _playerCore.OnPlayerDash -= HandlePlayerDash;
            _playerCore.OnPlayerAtkL -= HandlePlayerAtkL;
            _playerCore.OnPlayerAtkH -= HandlePlayerAtkH;
            _playerCore.OnPlayerGuard -= HandlePlayerGuard;
            _playerCore.OnPlayerAtkSp -= HandlePlayerAtkSp;
            _playerCore.OnPlayerPause -= HandlePlayerPause;

            // UI
            _playerCore.OnUIMove -= HandleUIMove;
            _playerCore.OnUIPause -= HandleUIPause;
            _playerCore.OnUIValidate -= HandleUIValidate;
            _playerCore.OnUICancel -= HandleUICancel;
            _playerCore.OnUIPanelPrevious -= HandleUIPanelPrevious;
            _playerCore.OnUIPanelNext -= HandleUIPanelNext;

            // Input Map
            _playerCore.OnInputMapChanged -= HandleInputMapChanged;
        }

        // ─────────────────────────────────────────────
        // Gameplay Callbacks
        // ─────────────────────────────────────────────

        private void HandlePlayerMove(Vector2 direction)
        {
            if (_debugEnabled)
                Debug.Log(
                    $"[PlayerObserver] OnPlayerMove : {direction}"
                );

            OnPlayerMove?.Invoke(direction);
        }

        private void HandlePlayerJump()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerJump");

            OnPlayerJump?.Invoke();
        }

        private void HandlePlayerDash()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerDash");

            OnPlayerDash?.Invoke();
        }

        private void HandlePlayerAtkL()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerAtkL");

            OnPlayerAtkL?.Invoke();
        }

        private void HandlePlayerAtkH()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerAtkH");

            OnPlayerAtkH?.Invoke();
        }

        private void HandlePlayerGuard(bool isGuarding)
        {
            if (_debugEnabled)
                Debug.Log(
                    $"[PlayerObserver] OnPlayerGuard : {isGuarding}"
                );

            OnPlayerGuard?.Invoke(isGuarding);
        }

        private void HandlePlayerAtkSp()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerAtkSp");

            OnPlayerAtkSp?.Invoke();
        }

        private void HandlePlayerPause()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnPlayerPause");

            OnPlayerPause?.Invoke();
        }

        // ─────────────────────────────────────────────
        // UI Callbacks
        // ─────────────────────────────────────────────

        private void HandleUIMove(Vector2 direction)
        {
            if (_debugEnabled)
                Debug.Log(
                    $"[PlayerObserver] OnUIMove : {direction}"
                );

            OnUIMove?.Invoke(direction);
        }

        private void HandleUIPause()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnUIPause");

            OnUIPause?.Invoke();
        }

        private void HandleUIValidate()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnUIValidate");

            OnUIValidate?.Invoke();
        }

        private void HandleUICancel()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnUICancel");

            OnUICancel?.Invoke();
        }

        private void HandleUIPanelPrevious()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnUIPanelPrevious");

            OnUIPanelPrevious?.Invoke();
        }

        private void HandleUIPanelNext()
        {
            if (_debugEnabled)
                Debug.Log("[PlayerObserver] OnUIPanelNext");

            OnUIPanelNext?.Invoke();
        }

        // ─────────────────────────────────────────────
        // Input Map Callback
        // ─────────────────────────────────────────────

        private void HandleInputMapChanged(
            PlayerCore.PlayerInputMap inputMap
        )
        {
            if (_debugEnabled)
            {
                Debug.Log(
                    $"[PlayerObserver] OnInputMapChanged : {inputMap}"
                );
            }

            OnInputMapChanged?.Invoke(inputMap);
        }

        // ─────────────────────────────────────────────
        // Input Map Control
        // ─────────────────────────────────────────────

        public void SwitchToGameplay()
        {
            if (_playerCore == null)
                return;

            _playerCore.SwitchToGameplay();
        }

        public void SwitchToUI()
        {
            if (_playerCore == null)
                return;

            _playerCore.SwitchToUI();
        }

        public void SwitchInputMap(
            PlayerCore.PlayerInputMap inputMap
        )
        {
            if (_playerCore == null)
                return;

            _playerCore.SwitchInputMap(inputMap);
        }
    }
}
