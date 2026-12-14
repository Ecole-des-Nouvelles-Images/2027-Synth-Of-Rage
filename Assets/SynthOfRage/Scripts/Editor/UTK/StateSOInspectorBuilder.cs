#if UNITY_EDITOR

using SynthOfRage.Scripts.Utilities.Attributes;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Editor.UTK
{
    /// <summary>
    /// Editor-only static helper that constructs the custom UI Toolkit inspector for <c>StateSO</c> assets:
    /// loads the UXML layout + USS stylesheet, then wires up the script field, the <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO.DatalessState">StateSO.DatalessState</see>
    /// toggle (with blank-state visibility), the remaining serialized properties, the phase dictionary (IMGUI),
    /// a phase timeline, and the autofill / cancellable-sync logic.
    /// </summary>
    /// <remarks>⚠️ Editor-only</remarks>
    public static class StateSOInspectorBuilder
    {
        /// <summary>Builds the inspector root for <paramref name="serializedObject"/> / <paramref name="target"/>.</summary>
        public static VisualElement Build(SerializedObject serializedObject, UnityEngine.Object target)
        {
            var root = new VisualElement { name = "state-so-editor" };

            VisualTreeAsset tree = UXMLEditor.LoadTree();
            if (tree != null)
                tree.CloneTree(root);
            else
                UnityEngine.Debug.LogWarning($"[StateSOInspectorBuilder] UXML not found at '{UXMLEditor.UxmlPath}'; building a bare fallback tree.");

            StyleSheet uss = UXMLEditor.LoadStyleSheet();
            if (uss != null)
                root.styleSheets.Add(uss);
            else
                UnityEngine.Debug.LogWarning($"[StateSOInspectorBuilder] USS not found at '{UXMLEditor.UssPath}'; inspector will render unstyled.");

            VisualElement container = root.Q<ScrollView>(UXMLEditor.RootName) ?? root;

            // --- Resolve the named elements (with bare fallbacks so the inspector works even if the UXML failed to load).
            PropertyField fieldScript = UXMLEditor.Get<PropertyField>(root, UXMLEditor.FieldScriptName)
                                        ?? AddFallback<PropertyField>(container, UXMLEditor.FieldScriptName);
            Toggle toggleDataless = UXMLEditor.Get<Toggle>(root, UXMLEditor.ToggleDatalessName)
                                    ?? AddFallback<Toggle>(container, UXMLEditor.ToggleDatalessName);
            HelpBox helpBlank = UXMLEditor.Get<HelpBox>(root, UXMLEditor.HelpBlankName)
                                ?? AddFallback<HelpBox>(container, UXMLEditor.HelpBlankName);
            VisualElement sectionCancellable = UXMLEditor.Get<VisualElement>(root, UXMLEditor.SectionCancellableName)
                                               ?? AddFallback<VisualElement>(container, UXMLEditor.SectionCancellableName);
            VisualElement mountDictionary = UXMLEditor.Get<VisualElement>(root, UXMLEditor.MountDictionaryName)
                                            ?? AddFallback<VisualElement>(container, UXMLEditor.MountDictionaryName);
            VisualElement mountTimeline = UXMLEditor.Get<VisualElement>(root, UXMLEditor.MountTimelineName)
                                          ?? AddFallback<VisualElement>(container, UXMLEditor.MountTimelineName);
            VisualElement sectionRest = UXMLEditor.Get<VisualElement>(root, UXMLEditor.SectionRestName)
                                        ?? AddFallback<VisualElement>(container, UXMLEditor.SectionRestName);

            // --- Disabled m_Script field.
            BindScriptField(serializedObject, fieldScript);

            // --- DatalessState toggle + blank-state visibility (manual binding, no bindingPath).
            WireDatalessToggle(root, serializedObject, toggleDataless, helpBlank, sectionCancellable, mountDictionary, mountTimeline, sectionRest);

            // --- CanBeCancellable field between the dataless toggle and the phase dictionary,
            // matching the field order in StateSO (its [Header("Behavior")] renders natively on the bound field).
            // Read-only when the phase rows drive cancellability, editable when the state is open-ended.
            BuildCancellableSection(sectionCancellable, serializedObject);

            // --- "Rest" properties: one bound PropertyField per remaining serialized property.
            // [ReadOnly]/[ShowIf] are applied via UXMLAttributes ([Header] labels are rendered
            // natively by the bound PropertyFields themselves).
            BuildRestSection(sectionRest, serializedObject, target);

            // --- Phase dictionary (default IMGUI rendering) + phase timeline sharing one autofill
            // row-count memory, plus the autofill + CanBeCancellable sync on a leaf watcher.
            MountPhases(root, serializedObject, mountDictionary, mountTimeline);

            RefreshCancellableEditability(root, serializedObject);

            return root;
        }

        /// <summary>Binds the disabled <c>m_Script</c> property field.</summary>
        private static void BindScriptField(SerializedObject serializedObject, PropertyField fieldScript)
        {
            SerializedProperty scriptProp = serializedObject.FindProperty("m_Script");
            if (scriptProp != null)
                fieldScript.BindProperty(scriptProp);
            fieldScript.SetEnabled(false);
        }

        /// <summary>
        /// Wires the <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO.DatalessState">DatalessState</see> toggle (manual binding, no <c>bindingPath</c>)
        /// and the blank-state visibility: when the flag is on,
        /// only the script field, the toggle and the warning <see cref="HelpBox"/> stay visible. The toggle is
        /// refreshed on external changes (undo/redo, multi-edit) through <c>TrackPropertyValue</c>.
        /// </summary>
        private static void WireDatalessToggle(VisualElement root, SerializedObject serializedObject, Toggle toggleDataless, HelpBox helpBlank, VisualElement sectionCancellable, VisualElement mountDictionary, VisualElement mountTimeline, VisualElement sectionRest)
        {
            void ApplyBlankVisibility()
            {
                SerializedProperty dataless = StatePhasePropertyHelper.ResolveDataless(serializedObject);
                bool blank = dataless is { boolValue: true };

                helpBlank.style.display = blank ? DisplayStyle.Flex : DisplayStyle.None;

                DisplayStyle rest = blank ? DisplayStyle.None : DisplayStyle.Flex;
                sectionCancellable.style.display = rest;
                mountDictionary.style.display = rest;
                mountTimeline.style.display = rest;
                sectionRest.style.display = rest;
            }

            SerializedProperty datalessProp = StatePhasePropertyHelper.ResolveDataless(serializedObject);
            if (datalessProp != null)
            {
                toggleDataless.label = "Dataless State";
                toggleDataless.SetValueWithoutNotify(datalessProp.boolValue);

                // ⚠️ On 6000.7.0b2 the INotifyValueChanged<T> extension is RegisterValueChangedCallback
                // (RegisterValueChangeCallback was renamed in this beta).
                toggleDataless.RegisterValueChangedCallback(evt =>
                {
                    SerializedProperty dataless = StatePhasePropertyHelper.ResolveDataless(serializedObject);
                    if (dataless == null)
                        return;

                    Undo.RecordObject(serializedObject.targetObject, "Toggle Dataless State");
                    dataless.boolValue = evt.newValue;
                    serializedObject.ApplyModifiedProperties();
                    ApplyBlankVisibility();
                    RefreshCancellableEditability(root, serializedObject);
                });

                // External changes (undo/redo, multi-edit): refresh the toggle + blank visibility.
                root.TrackPropertyValue(datalessProp, _ =>
                {
                    SerializedProperty dataless = StatePhasePropertyHelper.ResolveDataless(serializedObject);
                    if (dataless != null)
                        toggleDataless.SetValueWithoutNotify(dataless.boolValue);
                    ApplyBlankVisibility();
                    RefreshCancellableEditability(root, serializedObject);
                });
            }

            ApplyBlankVisibility();
        }

        /// <summary>
        /// Draws the <c>CanBeCancellable</c> field in its own section between the dataless toggle and the phase
        /// dictionary, matching the field order in <c>StateSO</c>: one bound <see cref="PropertyField"/> (the
        /// <c>[Header("Behavior")]</c> renders natively on it). Hidden for dataless states together with the other
        /// sections. Editability is NOT attribute-driven anymore (the field has no <c>[ReadOnly]</c>): it is
        /// refreshed by <see cref="RefreshCancellableEditability"/> — read-only when the phase rows drive
        /// cancellability, editable when the state is open-ended (dataless or no phase rows).
        /// </summary>
        private static void BuildCancellableSection(VisualElement section, SerializedObject serializedObject)
        {
            SerializedProperty cancellable = StatePhasePropertyHelper.ResolveCanBeCancellable(serializedObject);
            if (cancellable == null)
                return;

            var field = new PropertyField { name = cancellable.name, bindingPath = cancellable.propertyPath };
            section.Add(field);

            section.Bind(serializedObject);
        }

        /// <summary>
        /// Enables/disables the <c>CanBeCancellable</c> <see cref="PropertyField"/> under <paramref name="root"/>:
        /// greyed (read-only) when the state has phase rows and is not dataless — the flag is then auto-computed
        /// from the intervals (see <see cref="SyncCanBeCancellable"/>) and only displayed; editable when the state
        /// is open-ended (dataless or no phase rows), where the flag drives cancellability on every frame
        /// (<c>StateSO.IsCancellable</c> falls back to it). Called at build time and re-called whenever the dataless
        /// flag or the phase row count changes.
        /// </summary>
        internal static void RefreshCancellableEditability(VisualElement root, SerializedObject serializedObject)
        {
            PropertyField field = root?.Q<PropertyField>(StatePhasePropertyHelper.CanBeCancellableNames[0]);
            if (field == null)
                return;

            bool dataless = StatePhasePropertyHelper.ResolveDataless(serializedObject)?.boolValue ?? false;
            SerializedProperty sequence = StatePhasePropertyHelper.ResolveSequence(serializedObject);
            bool hasRows = sequence is { isArray: true, arraySize: > 0 };
            bool phasesDrive = hasRows && !dataless;

            field.SetEnabled(!phasesDrive);
            field.tooltip = phasesDrive
                ? "Auto-computed from the phase intervals: checked iff at least one phase row is Cancellable. Edit the Cancellable toggles of the phase rows below instead."
                : "State-level cancellability of this open-ended state (dataless or no phase rows): applies to every frame (see StateSO.IsCancellableAt).";
        }

        /// <summary>
        /// Mounts the phase dictionary and the phase timeline, fed with the same <c>_sequence</c> property so both
        /// views stay in sync.<br/>
        /// The DICTIONARY is drawn by Unity's native dictionary drawer inside an <see cref="IMGUIContainer"/>:
        /// this build's ListView add/remove chrome is unreliable (its controller mutates <c>itemsSource</c> itself
        /// and throws <c>ArgumentOutOfRangeException</c>), so no custom UTK ListView is used. The native drawer
        /// handles add/remove/reorder itself, and each value row is drawn by <c>FrameIntervalPropertyDrawer</c>
        /// (clamped Start/End, greyed Cancellable).<br/>
        /// The TIMELINE stays pure UTK (<see cref="StatePhaseTimelineElement"/>). Both sides refresh through
        /// <see cref="StatePhasePropertyHelper.SequenceLeafWatcher"/> leaf watchers (<c>TrackPropertyValue</c> on
        /// the array alone does not fire on child edits), and the autofill row-count memory is shared with the
        /// builder's autofill/sync watcher so a split-inserted row is not mistaken for a fresh "+" add.
        /// </summary>
        private static void MountPhases(VisualElement root, SerializedObject serializedObject, VisualElement mountDictionary, VisualElement mountTimeline)
        {
            SerializedProperty sequenceProp = StatePhasePropertyHelper.ResolveSequence(serializedObject);
            if (sequenceProp == null)
                return;

            // --- Dictionary: default IMGUI rendering inside an IMGUIContainer.
            var imgui = new IMGUIContainer
            {
                name = "imgui-dictionary",
                // Let the IMGUI content shrink below its min-content width (clipped) so the
                // inspector ScrollView never grows a horizontal scrollbar on narrow widths.
                style = { minWidth = 0f },
                onGUIHandler = () =>
                {
                    serializedObject.Update();
                    SerializedProperty phases = StatePhasePropertyHelper.ResolvePhases(serializedObject);
                    if (phases != null)
                        EditorGUILayout.PropertyField(phases, true);
                    serializedObject.ApplyModifiedProperties();
                }
            };
            mountDictionary.Add(imgui);

            // Repaint the IMGUI part whenever the sequence or any row leaf changes.
            StatePhasePropertyHelper.SequenceLeafWatcher imguiWatcher = null;
            imguiWatcher = new StatePhasePropertyHelper.SequenceLeafWatcher(mountDictionary, () =>
            {
                SerializedProperty sequence = StatePhasePropertyHelper.ResolveSequence(serializedObject);
                if (sequence != null)
                    imguiWatcher!.Watch(sequence); // track newly added row leaves (possible NRE - null-forgiving)
                imgui.MarkDirtyRepaint();
            });
            imguiWatcher.Watch(sequenceProp);

            // --- Timeline: pure UTK, same _sequence property.
            var rowCount = new StatePhasePropertyHelper.AutofillRowCount();

            var timeline = new StatePhaseTimelineElement();
            mountTimeline.Add(timeline);
            timeline.BindTimeline(serializedObject, sequenceProp, rowCount);

            WireAutofillAndSync(root, serializedObject, sequenceProp, rowCount);
        }

        /// <summary>
        /// Autofill + <c>CanBeCancellable</c> sync, driven by a leaf watcher over the sequence AND every row leaf
        /// (<c>TrackPropertyValue</c> on the array alone does not fire on child edits). The autofill itself is
        /// growth-gated through the shared row-count memory: only rows added via "+"/split are rewritten, a manual
        /// None/duplicate key stays as authored. The callback also runs once at build time so a stale
        /// <c>CanBeCancellable</c> flag self-corrects on selection.
        /// </summary>
        private static void WireAutofillAndSync(VisualElement root, SerializedObject serializedObject, SerializedProperty sequenceProp, StatePhasePropertyHelper.AutofillRowCount rowCount)
        {
            bool applying = false;
            StatePhasePropertyHelper.SequenceLeafWatcher watcher = null;

            void OnSequenceChanged()
            {
                if (applying)
                    return;

                applying = true;
                try
                {
                    SerializedProperty sequence = StatePhasePropertyHelper.ResolveSequence(serializedObject);
                    if (sequence == null)
                        return;

                    watcher!.Watch(sequence); // track newly added row leaves (possible NRE - null-forgiving)
                    StatePhasePropertyHelper.AutoFillNewRowsOnGrowth(serializedObject, sequence, rowCount);
                    SyncCanBeCancellable(serializedObject);
                    RefreshCancellableEditability(root, serializedObject);
                }
                finally
                {
                    applying = false;
                }
            }

            watcher = new StatePhasePropertyHelper.SequenceLeafWatcher(root, OnSequenceChanged);
            watcher.Watch(sequenceProp);
            OnSequenceChanged();
        }

        /// <summary>
        /// "Rest" section: iterates the serialized object's visible properties (skipping <c>m_Script</c> and the
        /// shell-drawn properties — dataless toggle, cancellable section and phases) and adds one <see cref="PropertyField"/> per
        /// remaining property to <paramref name="sectionRest"/>, using the canonical <c>bindingPath</c> +
        /// container <c>Bind</c> pattern (what Unity's default inspector does, so class-type properties like
        /// <c>_chain</c>/<c>_route</c> get the standard foldout arrow). The path comes from the iterator itself,
        /// so legacy serialized names stay safe — no hardcoded names. <c>[ReadOnly]</c>/<c>[ShowIf]</c> are read
        /// from the declaring field via reflection and applied through <see cref="UXMLAttributes"/>.
        /// </summary>
        private static void BuildRestSection(VisualElement sectionRest, SerializedObject serializedObject, UnityEngine.Object target)
        {
            SerializedProperty iterator = serializedObject.GetIterator();
            SerializedProperty property = iterator.Copy();
            bool enterChildren = true;

            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (property.name == "m_Script" || IsShellProperty(property.name))
                    continue;

                var field = new PropertyField { name = property.name, bindingPath = property.propertyPath };
                sectionRest.Add(field);

                ReadOnlyAttribute readOnly = UXMLAttributes.FindAttribute<ReadOnlyAttribute>(target, property.name);
                if (readOnly != null)
                    UXMLAttributes.ApplyReadOnly(field, readOnly);

                ShowIfAttribute showIf = UXMLAttributes.FindAttribute<ShowIfAttribute>(target, property.name);
                if (showIf != null)
                    UXMLAttributes.ApplyShowIf(sectionRest, serializedObject, property.name, showIf.ConditionField);
            }

            sectionRest.Bind(serializedObject);
        }

        /// <summary>True when <paramref name="propertyName"/> is drawn by the shell itself (dataless toggle, cancellable section or phases), not by the rest section.</summary>
        private static bool IsShellProperty(string propertyName)
        {
            return System.Array.Exists(StatePhasePropertyHelper.DatalessNames, name => name == propertyName)
                   || System.Array.Exists(StatePhasePropertyHelper.PhasesNames, name => name == propertyName)
                   || System.Array.Exists(StatePhasePropertyHelper.CanBeCancellableNames, name => name == propertyName);
        }

        /// <summary>
        /// Sets the serialized <c>CanBeCancellable</c> flag to true iff at least one <c>StatePhases._sequence</c>
        /// row is <see cref="Gameplay.Common.Phase.FrameInterval.Cancellable"/>. Skipped for open-ended states —
        /// blank (data-independent) states and states without any phase row — whose flag stays as authored and
        /// editable (there are no phases to derive it from; <c>StateSO.IsCancellable</c> falls back to it).
        /// Reads and writes go through <see cref="SerializedProperty"/> only.
        /// </summary>
        private static void SyncCanBeCancellable(SerializedObject serializedObject)
        {
            SerializedProperty dataless = StatePhasePropertyHelper.ResolveDataless(serializedObject);
            if (dataless is { boolValue: true })
                return;

            SerializedProperty canBeCancellable = StatePhasePropertyHelper.ResolveCanBeCancellable(serializedObject);
            SerializedProperty sequence = StatePhasePropertyHelper.ResolveSequence(serializedObject);

            if (canBeCancellable == null || sequence == null || !sequence.isArray)
                return;

            // No phase rows: nothing to derive the flag from — keep the authored (editable) value.
            if (sequence.arraySize == 0)
                return;

            // Rows the runtime dictionary ignores (None/duplicate key) don't count.
            bool anyCancellable = StatePhasePropertyHelper.AnyRowCancellable(sequence);

            if (canBeCancellable.boolValue == anyCancellable)
                return;

            Undo.RecordObject(serializedObject.targetObject, "Sync Can Be Cancellable");
            canBeCancellable.boolValue = anyCancellable;
            serializedObject.ApplyModifiedProperties();
        }

        private static T AddFallback<T>(VisualElement container, string name) where T : VisualElement, new()
        {
            var element = new T { name = name };
            container.Add(element);
            return element;
        }
    }
}

#endif
