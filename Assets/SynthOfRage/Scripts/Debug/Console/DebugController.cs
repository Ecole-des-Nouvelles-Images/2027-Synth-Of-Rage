#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

using SynthOfRage.Scripts.Debug.UI;

namespace SynthOfRage.Scripts.Debug.Console
{
    /// <summary>
    /// A runtime debug console directly available withing the game.<br/>
    /// The commands and cheats are available through a <see cref="DebugCommandLibrary"/>.<br/>
    /// The console UI is drawn with UI Toolkit: the visual tree is declared in <c>Assets/SynthOfRage/UTK/Debug/DebugUI.uxml</c>
    /// (loaded through Addressables), styled by <c>DebugUI.uss</c>, and hosted by the <see cref="UIDocument"/> created at runtime by <see cref="DebugUI"/>.
    /// This class only handles input (hotkeys + text field) and command dispatch; showing/hiding the
    /// console is done by toggling the visibility of the <c>panel-console</c> element.
    /// </summary>
    /// <remarks>⚠️ Only available inside development build (requires <c>UNITY_INCLUDE_INSTRUMENTATION</c>).</remarks>
    /// <seealso cref="DebugCommandLibrary"/>
    public class DebugController : Utilities.SingletonMonoBehaviour<DebugController>
    {
        [SerializeField] private InputAction _triggerKey;
        [SerializeField] private InputAction _returnKey;
        [SerializeField] private InputAction _rewindKeys;

        [Header("Debug UI layout (applied at startup)")]
        [Tooltip("Width of the floating FSM monitor panel, in px at the 1920x1080 reference resolution")]
        [SerializeField] private float _fsmPanelWidth = 520f;
        [Tooltip("Width of the floating performance panel, in px at the 1920x1080 reference resolution")]
        [SerializeField] private float _perfPanelWidth = 400f;
        [Tooltip("Font size of panel body text, in px at the 1920x1080 reference resolution")]
        [SerializeField] private int _fontSize = 15;
        [Tooltip("Font size of panel titles — kept slightly larger than the body text")]
        [SerializeField] private int _titleFontSize = 18;

        private bool _showConsole;
        private bool _showHelp;

        private string _input;

        private TextField _consoleInput;
        private ScrollView _helpScroll;
        private VisualElement _helpList;

        private readonly List<string> _rewindHistory = new();
        private int _rewindIndex;

        protected override void Awake()
        {
            base.Awake();

            DebugCommandLibrary.CmdList.Insert(0, new DebugCommand(
                "help",
                "Shows the list of available commands",
                "help",
                _ => ShowHelp()
            ));

            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            _triggerKey.Enable();
            _returnKey.Enable();
            _rewindKeys.Enable();

            _triggerKey.performed += OnToggleConsole;
            _returnKey.performed += OnCommandReturned;
            _rewindKeys.performed += OnRewindCommand;

            InitUI();
        }

        protected override void OnDestroy()
        {
            if (DebugUI.IsInitialized && DebugUI.Root != null)
                DebugUI.Root.UnregisterCallback<KeyDownEvent>(OnDebugUIKeyDown, TrickleDown.TrickleDown);

            _triggerKey.performed -= OnToggleConsole;
            _returnKey.performed -= OnCommandReturned;
            _rewindKeys.performed -= OnRewindCommand;

            _triggerKey.Dispose();
            _returnKey.Dispose();
            _rewindKeys.Dispose();

            base.OnDestroy();
        }

        /// <summary>Bind the console elements of the UTK visual tree to this controller.</summary>
        private void InitUI()
        {
            DebugUI.Initialize();

            _consoleInput = DebugUI.Get<TextField>("console-input");
            _helpScroll = DebugUI.Get<ScrollView>("help-scroll");
            _helpList = DebugUI.Get<VisualElement>("help-list");

            if (_consoleInput != null)
                _consoleInput.RegisterValueChangedCallback(evt => _input = evt.newValue);

            // Swallow the console toggle key before it reaches any debug-UI text field, so pressing it only
            // toggles the console instead of also typing the character into the input. The toggle itself is
            // done by the InputAction, which listens on the Input System directly and is unaffected.
            if (DebugUI.Root != null)
                DebugUI.Root.RegisterCallback<KeyDownEvent>(OnDebugUIKeyDown, TrickleDown.TrickleDown);

            ApplyPanelLayout();
            SyncVisibility();
        }

        /// <summary>
        /// Apply the inspector layout fields to the UTK panels: floating panel widths, then body/title font
        /// sizes on every existing label (row heights follow the font so larger text is not clipped).
        /// </summary>
        private void ApplyPanelLayout()
        {
            if (!DebugUI.IsInitialized) return;

            ApplyPanelSize(DebugUI.FsmPanel, _fsmPanelWidth);
            ApplyPanelSize(DebugUI.PerfPanel, _perfPanelWidth);

            DebugUI.Root.Query<Label>().ForEach(label =>
            {
                float size = label.ClassListContains("panel-title") ? _titleFontSize : _fontSize;
                label.style.fontSize = size;
                label.style.height = size + 6f;
            });

            DebugUI.Root.Query(className: "panel-header").ForEach(header => header.style.height = _titleFontSize + 10f);

            if (DebugUI.Get<TextField>("console-input") is { } input)
                input.style.fontSize = _fontSize + 1;
        }

        private void ApplyPanelSize(string panelName, float width)
        {
            if (DebugUI.GetPanel(panelName) is { } panel)
                panel.style.width = width;
        }

        /// <summary>Push the current visibility flags to the UTK panels.</summary>
        private void SyncVisibility()
        {
            if (!DebugUI.IsInitialized) return;

            DebugUI.SetPanelVisible(DebugUI.ConsolePanel, _showConsole);

            if (_helpScroll != null)
                _helpScroll.style.display = _showHelp ? DisplayStyle.Flex : DisplayStyle.None;

            if (_showConsole && _consoleInput != null)
                _consoleInput.Focus();
        }

        private void ShowHelp()
        {
            _showHelp = true;
            _showConsole = true;

            if (_helpList != null)
            {
                _helpList.Clear();
                foreach (DebugCommandBase cmd in DebugCommandLibrary.CmdList)
                {
                    // Labels created after startup don't get ApplyPanelLayout — style them here so they follow the font field.
                    var label = new Label($"{cmd.Format} - {cmd.Description}");
                    label.style.fontSize = _fontSize;
                    label.style.height = _fontSize + 6f;
                    _helpList.Add(label);
                }
            }

            SyncVisibility();
        }

        /// <summary>
        /// Trickle-down key handler on the debug UI root: when the console toggle key is pressed, stop the
        /// event so a focused text field does not insert it as a character. The key is matched against the
        /// action's actual bound controls, so rebinding <see cref="_triggerKey"/> keeps this working.
        /// </summary>
        private void OnDebugUIKeyDown(KeyDownEvent evt)
        {
            if (_triggerKey == null || Keyboard.current == null)
                return;

            foreach (InputControl control in _triggerKey.controls)
            {
                if (control is KeyControl keyControl && Keyboard.current[keyControl.keyCode].wasPressedThisFrame)
                {
                    evt.StopPropagation();
                    return;
                }
            }
        }

        private void OnToggleConsole(InputAction.CallbackContext ctx)
        {
            _showConsole = !_showConsole;
            _input = "";
            if (_consoleInput != null) _consoleInput.SetValueWithoutNotify("");
            SyncVisibility();
        }

        private void OnCommandReturned(InputAction.CallbackContext ctx)
        {
            if (!_showConsole) return;

            if (string.IsNullOrWhiteSpace(_input))
            {
                _showConsole = false;
                _showHelp = false;
            }

            HandleInput();
            _input = "";
            if (_consoleInput != null) _consoleInput.SetValueWithoutNotify("");
            SyncVisibility();
        }

        private void OnRewindCommand(InputAction.CallbackContext obj)
        {
            bool isRewindUp = obj.ReadValue<float>() > 1;

            if (_rewindHistory.Count == 0) return;

            if (isRewindUp)
            {
                _rewindIndex = Mathf.Clamp(_rewindIndex--, 0, _rewindHistory.Count - 1);
                _input = _rewindHistory[_rewindIndex];
            }
            else
            {
                _rewindIndex = Mathf.Clamp(_rewindIndex++, 0, _rewindHistory.Count);
                _input = _rewindIndex < _rewindHistory.Count ? _rewindHistory[_rewindIndex] : "";
            }

            if (_consoleInput != null) _consoleInput.SetValueWithoutNotify(_input);
        }

        /// <summary>
        /// Parse the input submitted to the console.
        /// </summary>
        private void HandleInput()
        {
            string[] tokens = _input.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return;

            string commandId = tokens[0];
            string[] args = new string[tokens.Length - 1];
            Array.Copy(tokens, 1, args, 0, tokens.Length - 1);

            foreach (var cmd in DebugCommandLibrary.CmdList)
            {
                if (!cmd.ID.Equals(commandId, StringComparison.OrdinalIgnoreCase)) continue;

                if (!cmd.ID.Equals("help", StringComparison.OrdinalIgnoreCase)) { _showHelp = false; }

                cmd.Invoke(args);
                _rewindHistory.Add(_input);
                _rewindIndex = _rewindHistory.Count;

                if (!cmd.ID.Equals("help", StringComparison.OrdinalIgnoreCase)) { _showConsole = false; }

                return;
            }

            UnityEngine.Debug.LogWarning($"[DebugController] Unknown command: {commandId}");
        }
    }
}

#endif
