#if UNITY_EDITOR

using System.Collections.Generic;
using System.Linq;
using SynthOfRage.Scripts.Debug;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.Tools.BulkRename
{
    /// <summary>
    /// Editor window behind <c>Custom/SynthOfRage/Bulk Rename Assets</c>.<br/>
    /// Two modes, switched with the top buttons:<br/>
    /// • <b>Assets</b> — select assets in the Project window; files are renamed through
    ///   <see cref="AssetDatabase.RenameAsset"/> (GUID-safe, files only — scene objects keeping the old name are listed as warnings in the preview).<br/>
    /// • <b>Scene Objects</b> — select GameObjects in the Hierarchy window; their <c>name</c> is renamed directly
    ///   inside one undo group, with a warning when the old name is referenced from code (<c>GameObject.Find("…")</c> etc.).<br/>
    /// Both modes share the same <see cref="RenamePattern"/>, preview list and safety gate: Apply stays disabled
    /// while any row has an error.
    /// </summary>
    /// <remarks>⚠️ Editor-only<br/>
    /// Compiles into <c>Assembly-CSharp-Editor</c> (no asmdefs in this project). The layout lives in
    /// <c>Assets/SynthOfRage/UTK/Editor/BulkAssetRenamer.uxml</c> (one-off styles inline in the UXML — no .uss
    /// needed); this class only loads it, wires events by element name and fills the preview list.</remarks>
    [NoAutoStaticsCleanup]
    public sealed class BulkAssetRenamerWindow : EditorWindow
    {
        private const string MenuPath = DebugUtils.MenuRoot + "Utils/Bulk Rename Assets...";
        private const string WindowTitle = "Bulk Rename Assets";
        private const string UxmlPath = "Assets/SynthOfRage/UTK/Editor/BulkAssetRenamer.uxml";
        private const string OkColorHex = "#7ee787";
        private const string WarningColorHex = "#B8860B"; // darkgoldenrod

        private const string AssetsHelpText =
            "Assets mode: select assets in the Project window. Describe the new names below, press \"Build Preview\", then Apply — nothing changes until you apply an error-free preview. Files are renamed via AssetDatabase.RenameAsset (GUID-safe, files only); scene objects keeping the old name are flagged in the preview.";

        private const string SceneObjectsHelpText =
            "Scene Objects mode: select GameObjects in the Hierarchy window (optionally with their children). Describe the new names below, press \"Build Preview\", then Apply — nothing changes until you apply an error-free preview. Old names still referenced from code are flagged with a warning.";

        private enum Mode
        {
            Assets,
            SceneObjects
        }

        [NoAutoStaticsCleanup] private static readonly Color _errorColor = new(1f, 0.45f, 0.45f);
        [NoAutoStaticsCleanup] private static readonly Color _unchangedColor = new(0.62f, 0.62f, 0.62f);
        [NoAutoStaticsCleanup] private static readonly Color _warningColor = new(0.96f, 0.77f, 0.1f);
        [NoAutoStaticsCleanup] private static readonly Color _activeModeColor = new(0.25f, 0.5f, 0.9f, 0.35f);
        [NoAutoStaticsCleanup] private static readonly Color _confirmColor = new(184f / 255f, 134f / 255f, 11f / 255f); // darkgoldenrod #B8860B
        [NoAutoStaticsCleanup] private static readonly Color _doneColor = new(0.2f, 0.65f, 0.3f); // green

        private readonly RenamePattern _pattern = new();
        private Mode _mode = Mode.Assets;

        private List<string> _selectedPaths = new();
        private List<GameObject> _selectedObjects = new();
        private List<RenamePlanItem> _assetPlan;
        private List<SceneObjectPlanItem> _scenePlan;

        private Button _assetsModeButton;
        private Button _sceneModeButton;
        private HelpBox _helpBox;
        private Label _selectionLabel;
        private Toggle _includeChildrenToggle;
        private TextField _prefixField;
        private TextField _suffixField;
        private TextField _findField;
        private TextField _replaceField;
        private Toggle _matchCaseToggle;
        private Toggle _useRegexToggle;
        private Toggle _numberingToggle;
        private IntegerField _numberingStartField;
        private ScrollView _previewList;
        private Label _statusLabel;
        private Button _applyButton;
        private bool _awaitingConfirm;
        private bool _doneShowing;
        private IVisualElementScheduledItem _confirmReset;

        /// <summary>Menu entry point: opens (or focuses) the window.</summary>
        [MenuItem(MenuPath)]
        public static void Open()
        {
            BulkAssetRenamerWindow window = GetWindow<BulkAssetRenamerWindow>();
            window.titleContent = new GUIContent(WindowTitle);
            window.minSize = new Vector2(520, 460);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshSelection();
        }

        private void OnSelectionChange()
        {
            RefreshSelection();
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;

            VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            if (uxml == null)
            {
                root.Add(new HelpBox($"Bulk rename layout asset is missing: {UxmlPath}", HelpBoxMessageType.Error));
                return;
            }

            uxml.CloneTree(root);

            _assetsModeButton = root.Q<Button>("assets-mode-button");
            _sceneModeButton = root.Q<Button>("scene-mode-button");
            _helpBox = root.Q<HelpBox>("help-box");
            _selectionLabel = root.Q<Label>("selection-label");
            _includeChildrenToggle = root.Q<Toggle>("include-children-toggle");
            _prefixField = root.Q<TextField>("prefix-field");
            _suffixField = root.Q<TextField>("suffix-field");
            _findField = root.Q<TextField>("find-field");
            _replaceField = root.Q<TextField>("replace-field");
            _matchCaseToggle = root.Q<Toggle>("match-case-toggle");
            _useRegexToggle = root.Q<Toggle>("use-regex-toggle");
            _numberingToggle = root.Q<Toggle>("numbering-toggle");
            _numberingStartField = root.Q<IntegerField>("numbering-start-field");
            _previewList = root.Q<ScrollView>("preview-list");
            _statusLabel = root.Q<Label>("status-label");
            _applyButton = root.Q<Button>("apply-button");

            _assetsModeButton.clicked += () => SetMode(Mode.Assets);
            _sceneModeButton.clicked += () => SetMode(Mode.SceneObjects);
            root.Q<Button>("refresh-button").clicked += RefreshSelection;
            root.Q<Button>("build-preview-button").clicked += RebuildPreview;
            _applyButton.clicked += OnApplyClicked;

            _includeChildrenToggle.RegisterValueChangedCallback(_ => RefreshSelection());
            _prefixField.RegisterValueChangedCallback(_ => ClearPreview());
            _suffixField.RegisterValueChangedCallback(_ => ClearPreview());
            _findField.RegisterValueChangedCallback(_ => ClearPreview());
            _replaceField.RegisterValueChangedCallback(_ => ClearPreview());
            _matchCaseToggle.RegisterValueChangedCallback(_ => ClearPreview());
            _useRegexToggle.RegisterValueChangedCallback(_ => ClearPreview());
            _numberingToggle.RegisterValueChangedCallback(_ => ClearPreview());
            _numberingStartField.RegisterValueChangedCallback(_ => ClearPreview());


            SetMode(_mode);
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;

            if (_helpBox != null)
                _helpBox.text = mode == Mode.Assets ? AssetsHelpText : SceneObjectsHelpText;

            if (_assetsModeButton != null)
            {
                _assetsModeButton.style.backgroundColor = mode == Mode.Assets ? new StyleColor(_activeModeColor) : new StyleColor(StyleKeyword.Null);
                _sceneModeButton.style.backgroundColor = mode == Mode.SceneObjects ? new StyleColor(_activeModeColor) : new StyleColor(StyleKeyword.Null);
            }

            if (_includeChildrenToggle != null)
                _includeChildrenToggle.style.display = mode == Mode.SceneObjects ? DisplayStyle.Flex : DisplayStyle.None;

            RefreshSelection();
        }

        private void BindPreviewRow(VisualElement element, int index)
        {
            var label = (Label)element;

            if (_mode == Mode.Assets)
            {
                RenamePlanItem item = _assetPlan[index];

                if (item.HasError)
                {
                    label.text = $"✗ {item.OldFileName}  →  {item.NewFileName}   ({item.Error})";
                    label.style.color = _errorColor;
                }
                else if (item.Unchanged)
                {
                    label.text = $"= {item.OldFileName}   (unchanged)";
                    label.style.color = _unchangedColor;
                }
                else
                {
                    label.text = $"<color={OkColorHex}>✓</color> {item.OldFileName}  →  <color={OkColorHex}>{item.NewFileName}</color>" +
                                 (item.SceneObjectsWithOldName.Count > 0
                                     ? $"   <color={WarningColorHex}>⚠ {item.SceneObjectsWithOldName.Count} scene object(s) keep the old name after apply</color>"
                                     : "");
                    label.style.color = new StyleColor(StyleKeyword.Null);
                }
            }
            else
            {
                SceneObjectPlanItem item = _scenePlan[index];
                string oldPath = item.ParentPath + item.OldName;
                string newPath = item.ParentPath + item.NewName;

                if (item.HasError)
                {
                    label.text = $"✗ {oldPath}  →  {newPath}   ({item.Error})";
                    label.style.color = _errorColor;
                }
                else if (item.Unchanged)
                {
                    label.text = $"= {oldPath}   (unchanged)";
                    label.style.color = _unchangedColor;
                }
                else
                {
                    label.text = $"<color={OkColorHex}>✓</color> {oldPath}  →  <color={OkColorHex}>{newPath}</color>" +
                                 (item.CodeUsageCount > 0 ? $"   ⚠ referenced in {item.CodeUsageCount} code file(s)" : "");
                    label.style.color = item.CodeUsageCount > 0 ? new StyleColor(_warningColor) : new StyleColor(StyleKeyword.Null);
                }
            }
        }

        private void RefreshSelection()
        {
            if (_mode == Mode.Assets)
            {
                _selectedPaths = AssetRenameService.CollectSelectedAssetPaths();
                if (_selectionLabel != null)
                    _selectionLabel.text = _selectedPaths.Count == 0
                        ? "No asset selected in the Project window."
                        : $"{_selectedPaths.Count} asset(s) selected.";
            }
            else
            {
                bool includeChildren = _includeChildrenToggle?.value ?? true;
                _selectedObjects = AssetRenameService.CollectSelectedSceneObjects(includeChildren);
                if (_selectionLabel != null)
                    _selectionLabel.text = _selectedObjects.Count == 0
                        ? "No GameObject selected in the Hierarchy window."
                        : $"{_selectedObjects.Count} GameObject(s) selected.";
            }

            ClearPreview();
        }

        private void ClearPreview()
        {
            _assetPlan = null;
            _scenePlan = null;

            ResetApplyButton();

            if (_previewList != null)
            {
                _previewList.Clear();
            }

            UpdateStatus();
        }

        private void RebuildPreview()
        {
            SyncPatternFromFields();

            _previewList.Clear();

            if (_mode == Mode.Assets)
            {
                _assetPlan = AssetRenameService.BuildPlan(_selectedPaths, _pattern);
                AddPreviewRows(_assetPlan.Count);
            }
            else
            {
                _scenePlan = AssetRenameService.BuildScenePlan(_selectedObjects, _pattern);
                AddPreviewRows(_scenePlan.Count);
            }

            UpdateStatus();
        }

        private void AddPreviewRows(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var row = new Label { enableRichText = true };
                row.style.flexShrink = 0;
                row.style.whiteSpace = WhiteSpace.Normal;
                BindPreviewRow(row, i);
                _previewList.Add(row);
            }
        }

        private void SyncPatternFromFields()
        {
            _pattern.Prefix = _prefixField.value;
            _pattern.Suffix = _suffixField.value;
            _pattern.Find = _findField.value;
            _pattern.Replace = _replaceField.value;
            _pattern.MatchCase = _matchCaseToggle.value;
            _pattern.UseRegex = _useRegexToggle.value;
            _pattern.UseNumbering = _numberingToggle.value;
            _pattern.NumberingStart = _numberingStartField.value;
        }

        private void UpdateStatus()
        {
            if (_statusLabel == null)
                return;

            int total = 0, errors = 0, unchanged = 0;

            if (_mode == Mode.Assets && _assetPlan != null)
            {
                total = _assetPlan.Count;
                errors = _assetPlan.Count(item => item.HasError);
                unchanged = _assetPlan.Count(item => item.Unchanged && !item.HasError);
            }
            else if (_mode == Mode.SceneObjects && _scenePlan != null)
            {
                total = _scenePlan.Count;
                errors = _scenePlan.Count(item => item.HasError);
                unchanged = _scenePlan.Count(item => item.Unchanged && !item.HasError);
            }

            if ((_mode == Mode.Assets && _assetPlan == null) || (_mode == Mode.SceneObjects && _scenePlan == null))
            {
                _statusLabel.text = "No preview yet — press \"Build Preview\".";
                _applyButton.SetEnabled(false);
                return;
            }

            int toRename = total - errors - unchanged;
            string kind = _mode == Mode.Assets ? "asset(s)" : "GameObject(s)";
            _statusLabel.text = $"{total} {kind}: {toRename} to rename, {unchanged} unchanged, {errors} with error(s).";
            _applyButton.SetEnabled(errors == 0 && toRename > 0);
        }

        private void OnApplyClicked()
        {
            if (!_awaitingConfirm)
            {
                _awaitingConfirm = true;
                _applyButton.text = "Press again to confirm renaming";
                _applyButton.style.backgroundColor = new StyleColor(_confirmColor);
                _applyButton.style.color = new StyleColor(Color.white);
                _confirmReset?.Pause();
                _confirmReset = rootVisualElement.schedule.Execute(ResetApplyButton).StartingIn(3000);
                return;
            }

            _confirmReset?.Pause();
            ResetApplyButton();
            OnApply();
        }

        private void ResetApplyButton()
        {
            _awaitingConfirm = false;

            if (_doneShowing)
                return; // a "Done" flash is in progress — do not clobber it

            if (_applyButton == null)
                return;

            _applyButton.text = "Apply Rename";
            _applyButton.style.backgroundColor = new StyleColor(StyleKeyword.Null);
            _applyButton.style.color = new StyleColor(StyleKeyword.Null);
            _applyButton.style.opacity = 1f;
        }

        private void OnApply()
        {
            RenameResult result;

            if (_mode == Mode.Assets)
            {
                if (_assetPlan == null)
                    return;
                result = AssetRenameService.Apply(_assetPlan);
            }
            else
            {
                if (_scenePlan == null)
                    return;
                result = AssetRenameService.ApplySceneObjects(_scenePlan);
            }

            bool applied = result.Success && result.RenamedAssets + result.RenamedGameObjects > 0;
            if (applied)
                ClearPatternFields();

            RefreshSelection();
            RebuildPreview();

            if (applied)
                ShowDoneState();
        }

        /// <summary>Resets every pattern field to its default after a successful apply. Selection-scope options (e.g. include children) are kept.</summary>
        private void ClearPatternFields()
        {
            _prefixField.value = string.Empty;
            _suffixField.value = string.Empty;
            _findField.value = string.Empty;
            _replaceField.value = string.Empty;
            _matchCaseToggle.value = true;
            _useRegexToggle.value = false;
            _numberingToggle.value = false;
            _numberingStartField.value = 1;
        }

        /// <summary>Flashes the Apply button green with a "Done" label for a few seconds after a successful apply.</summary>
        private void ShowDoneState()
        {
            _doneShowing = true;
            _applyButton.text = "Done";
            _applyButton.style.backgroundColor = new StyleColor(_doneColor);
            _applyButton.style.color = new StyleColor(Color.white);
            _applyButton.style.opacity = 1f;
            _confirmReset?.Pause();
            _confirmReset = rootVisualElement.schedule.Execute(() =>
            {
                _doneShowing = false;
                ResetApplyButton();
            }).StartingIn(3000);
        }
    }
}

#endif
