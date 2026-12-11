#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using System;
using System.Collections.Generic;

using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UIElements;
using Unity.Scripting.LifecycleManagement;

using Object = UnityEngine.Object;

namespace SynthOfRage.Scripts.Debug.UI
{
    /// <summary>
    /// Bootstrap and façade for the runtime debug UI built with UI Toolkit (UTK).<br/>
    /// It requires an <see cref="EventSystem"/> + <see cref="InputSystemUIInputModule"/> to already exist in the loaded scenes
    /// (throws otherwise — required since the project uses the Input System only), and creates at runtime:
    /// <list type="bullet">
    /// <item><term>a <see cref="UIDocument"/> GameObject</term><description>the component that instantiates a <see cref="VisualTreeAsset"/> (UXML) into a renderable panel.</description></item>
    /// <item><term>a runtime <see cref="PanelSettings"/></term><description>decides how the panel renders: screen-space overlay (targetTexture = null), scaling mode and sorting order so the debug UI draws above the game.</description></item>
    /// </list>
    /// The UXML/USS/TSS assets are loaded through <b>Addressables</b> from <c>Assets/SynthOfRage/UTK/Debug/</c>,
    /// so no serialized reference and no Resources folder is needed.
    /// </summary>
    /// <remarks>⚠️ Only available inside development build (requires <c>UNITY_INCLUDE_INSTRUMENTATION</c>).</remarks>
    public static partial class DebugUI
    {
        public const string ConsolePanel = "panel-console";
        public const string PerfPanel = "panel-perf";
        public const string FsmPanel = "panel-fsm";

        /// <summary>Preferred Addressables addresses of the debug UI assets. Fallback: the full asset paths (the default address when an asset is dragged into a group).</summary>
        public const string UxmlAddress = "utk/debug-ui.uxml";
        public const string UssAddress = "utk/debug-ui.uss";
        public const string ThemeAddress = "utk/debug-theme.tss";
        private const string UxmlPathAddress = "Assets/SynthOfRage/UTK/Debug/DebugUI.uxml";
        private const string UssPathAddress = "Assets/SynthOfRage/UTK/Debug/DebugUI.uss";
        private const string ThemePathAddress = "Assets/SynthOfRage/UTK/Debug/DebugTheme.tss";

        private const int PanelSortingOrder = 9999;

        [AutoStaticsCleanup] private static UIDocument _document;
        [AutoStaticsCleanup] private static VisualElement _root;
        [AutoStaticsCleanup] private static readonly Dictionary<string, VisualElement> _panels = new();

        public static bool IsInitialized => _root != null;

        /// <summary>The root <see cref="VisualElement"/> of the debug UI tree. Lazily initializes the UI on first access.</summary>
        public static VisualElement Root
        {
            get
            {
                Initialize();
                return _root;
            }
        }

        /// <summary>Require a valid EventSystem, create the UIDocument and load the UXML/USS through Addressables. No-op if already initialized.</summary>
        /// <exception cref="InvalidOperationException">No EventSystem with an <see cref="InputSystemUIInputModule"/> exists in the loaded scenes.</exception>
        public static void Initialize()
        {
            if (_root != null) return;

            RequireEventSystem();

            VisualTreeAsset uxml = LoadAddressable<VisualTreeAsset>(UxmlAddress, UxmlPathAddress);
            if (!uxml) return;

            // Create inactive so UIDocument.OnEnable does not run before panelSettings/visualTreeAsset are assigned.
            var uiGameObject = new GameObject("DebugUIRoot");
            uiGameObject.SetActive(false);
            Object.DontDestroyOnLoad(uiGameObject);

            _document = uiGameObject.AddComponent<UIDocument>();
            _document.panelSettings = CreatePanelSettings();
            _document.visualTreeAsset = uxml;
            uiGameObject.AddComponent<DebugUIUpdater>();
            uiGameObject.SetActive(true);

            _root = _document.rootVisualElement.Q("debug-root");
            if (_root == null)
            {
                Log.Error("UXML root element 'debug-root' not found");
                return;
            }

            // Pointer pass-through: the root ignores pointer events so gameplay input goes through,
            // while each registered panel re-enables picking (done in RegisterPanel).
            _root.pickingMode = PickingMode.Ignore;

            StyleSheet uss = LoadAddressable<StyleSheet>(UssAddress, UssPathAddress);
            if (uss) _root.styleSheets.Add(uss);
            else Log.Warn("Debug UI stylesheet not loaded; panels will render unstyled");

            RegisterPanel(ConsolePanel);
            RegisterPanel(PerfPanel);
            RegisterPanel(FsmPanel);
        }

        /// <summary>Find a descendant element of the debug UI tree by name.</summary>
        public static T Get<T>(string name) where T : VisualElement
        {
            Initialize();
            return _root?.Q<T>(name);
        }

        /// <summary>Get a registered top-level panel by its UXML name.</summary>
        public static VisualElement GetPanel(string panelName)
        {
            Initialize();
            return _panels != null && _panels.TryGetValue(panelName, out VisualElement panel) ? panel : null;
        }

        /// <summary>Show or hide a panel (USS <c>display</c> switch).</summary>
        public static void SetPanelVisible(string panelName, bool visible)
        {
            VisualElement panel = GetPanel(panelName);
            if (panel != null)
                panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Set the text of a <see cref="Label"/> in the debug UI tree.</summary>
        public static void SetText(string elementName, string text)
        {
            if (Get<Label>(elementName) is { } label)
                label.text = text;
        }

        /// <summary>Enable or disable a USS class on an element (e.g. "ok"/"bad" color states).</summary>
        public static void SetElementClass(string elementName, string className, bool enabled)
        {
            if (Get<VisualElement>(elementName) is { } element)
                element.EnableInClassList(className, enabled);
        }

        /// <summary>
        /// Load an asset through Addressables, trying each given address in order.<br/>
        /// The UI is initialized once at startup, so blocking on <see cref="AsyncOperationHandle{TResult}.WaitForCompletion"/> is acceptable here.
        /// </summary>
        private static T LoadAddressable<T>(params string[] addresses) where T : Object
        {
            foreach (string address in addresses)
            {
                AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
                handle.WaitForCompletion();

                if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result)
                    return handle.Result;

                Addressables.Release(handle);
            }

            Log.Error($"Could not load {typeof(T).Name} at any of: {string.Join(", ", addresses)}.\n" +
                      "Add the asset to an Addressables group (Window > Asset Management > Addressables > Groups) with one of these addresses.");
            return null;
        }

        /// <summary>
        /// Create a screen-space-overlay <see cref="PanelSettings"/> at runtime.<br/>
        /// <see cref="PanelSettings.targetTexture"/> stays <c>null</c>, which is what makes the panel render as a screen-space overlay
        /// (the other modes are Screen Space - Camera and Render Texture).
        /// </summary>
        private static PanelSettings CreatePanelSettings()
        {
            PanelSettings settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "DebugPanelSettings";
            settings.sortingOrder = PanelSortingOrder;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;

            // PanelSettings requires a Theme Style Sheet at runtime, otherwise Unity warns
            // "No Theme Style Sheet set to PanelSettings … UI will not render properly".
            // Ours is minimal on purpose: DebugUI.uss styles every debug element explicitly.
            ThemeStyleSheet theme = LoadAddressable<ThemeStyleSheet>(ThemeAddress, ThemePathAddress);
            if (theme) settings.themeStyleSheet = theme;
            else Log.Warn("Debug UI theme (DebugTheme.tss) not loaded; add it to an Addressables group — the Unity panel warning will appear");

            return settings;
        }

        /// <summary>
        /// Require an <see cref="EventSystem"/> with an <see cref="InputSystemUIInputModule"/> to already exist in the loaded scenes,
        /// so UTK elements (e.g. the console's <see cref="TextField"/>) receive keyboard/pointer input.<br/>
        /// The project uses the Input System only (<c>activeInputHandler: 1</c>), so a legacy <see cref="StandaloneInputModule"/> won't do.
        /// </summary>
        /// <exception cref="InvalidOperationException">No EventSystem found, or it lacks an <see cref="InputSystemUIInputModule"/>.</exception>
        private static void RequireEventSystem()
        {
            EventSystem eventSystem = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);

            if (!eventSystem)
                throw new InvalidOperationException(
                    "[DebugUI] No EventSystem found in the loaded scenes. " +
                    "Add a GameObject with an EventSystem + InputSystemUIInputModule (the project uses the Input System only).");

            if (!eventSystem.GetComponent<InputSystemUIInputModule>())
                throw new InvalidOperationException(
                    $"[DebugUI] The EventSystem on '{eventSystem.gameObject.name}' has no InputSystemUIInputModule. " +
                    "Add one — with activeInputHandler: 1 (Input System only), a StandaloneInputModule cannot feed UTK elements.");
        }

        /// <summary>Register a panel element and attach a drag manipulator to its header so it can be moved with the mouse.</summary>
        private static void RegisterPanel(string panelName)
        {
            VisualElement panel = _root.Q(panelName);
            if (panel == null)
            {
                Log.Error($"Panel '{panelName}' not found in UXML");
                return;
            }

            _panels[panelName] = panel;
            panel.pickingMode = PickingMode.Position; // panels stay interactive even though the root ignores pointers

            VisualElement header = panel.Q(className: "panel-header");
            if (header != null)
                header.AddManipulator(new PanelDragManipulator(panel));
        }
    }
}

#endif
