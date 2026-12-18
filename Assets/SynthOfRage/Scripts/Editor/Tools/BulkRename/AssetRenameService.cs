#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SynthOfRage.Scripts.Debug;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SynthOfRage.Scripts.Editor.Tools.BulkRename
{
    /// <summary>One row of a rename plan: an asset path, its computed new file name, and a possible error.</summary>
    public sealed class RenamePlanItem
    {
        /// <summary>Project-relative asset path, e.g. <c>Assets/SynthOfRage/Prefabs/SM_Rock_A.prefab</c>.
        /// Updated to the new path once the rename succeeds.</summary>
        public string AssetPath { get; set; }

        /// <summary>Current file name, extension included.</summary>
        public string OldFileName { get; set; }

        /// <summary>Computed new file name, extension included (same extension as <see cref="OldFileName"/>).</summary>
        public string NewFileName { get; set; }

        /// <summary>Validation, collision or apply-time error. Null/empty when the item can be renamed.</summary>
        public string Error { get; set; }

        /// <summary>True when the pattern produces the same name (nothing to do — not an error).</summary>
        public bool Unchanged { get; set; }

        /// <summary>Hierarchy paths of GameObjects in the open scenes that still carry the old asset name
        /// (instances of the asset's prefab, or objects named like it). Informational only: the apply renames files, not scene objects.</summary>
        public List<string> SceneObjectsWithOldName { get; } = new();

        /// <summary>True when <see cref="Error"/> is set.</summary>
        public bool HasError => !string.IsNullOrEmpty(Error);
    }

    /// <summary>Outcome of <see cref="AssetRenameService.Apply"/>.</summary>
    public sealed class RenameResult
    {
        /// <summary>Number of asset files successfully renamed.</summary>
        public int RenamedAssets { get; set; }

        /// <summary>Number of GameObjects renamed in the open scenes.</summary>
        public int RenamedGameObjects { get; set; }

        /// <summary>Per-asset error messages (empty when everything succeeded).</summary>
        public List<string> Errors { get; } = new();

        /// <summary>True when no error occurred.</summary>
        public bool Success => Errors.Count == 0;
    }

    /// <summary>One row of a scene-object rename plan: a GameObject plus its computed new name and a possible error.</summary>
    public sealed class SceneObjectPlanItem
    {
        /// <summary>The GameObject to rename.</summary>
        public GameObject Target { get; set; }

        /// <summary>Hierarchy path of the parent, trailing slash included ("" for root objects). Displayed as <see cref="ParentPath"/> + name.</summary>
        public string ParentPath { get; set; }

        /// <summary>Current GameObject name.</summary>
        public string OldName { get; set; }

        /// <summary>Computed new name.</summary>
        public string NewName { get; set; }

        /// <summary>Validation or collision error. Null/empty when the item can be renamed.</summary>
        public string Error { get; set; }

        /// <summary>True when the pattern produces the same name (nothing to do — not an error).</summary>
        public bool Unchanged { get; set; }

        /// <summary>Number of C# files under <c>Assets</c> referencing <see cref="OldName"/> as a string literal (e.g. <c>GameObject.Find("Name")</c>). Warning only — never blocks a rename.</summary>
        public int CodeUsageCount { get; set; }

        /// <summary>True when <see cref="Error"/> is set.</summary>
        public bool HasError => !string.IsNullOrEmpty(Error);
    }

    /// <summary>
    /// Editor-side pipeline of the bulk asset renamer: collects the Project-window selection, builds a
    /// validated rename plan, and applies it.<br/>
    /// Renaming goes through <see cref="AssetDatabase.RenameAsset"/> so the <c>.meta</c> GUID — and therefore
    /// every serialized reference to the asset from scenes, prefabs and ScriptableObjects — is preserved
    /// automatically. GameObject names in the open scenes are synced separately, because a GameObject's
    /// <c>name</c> is plain text and does not follow the asset file name, so the apply is file-only; the preview
    /// lists the scene objects that still carry the old name (<see cref="RenamePlanItem.SceneObjectsWithOldName"/>).
    /// </summary>
    /// <remarks>⚠️ Editor-only<br/>
    /// Compiles into <c>Assembly-CSharp-Editor</c> (no asmdefs in this project).<br/>
    /// Still open: scanning <i>all</i> project scenes (not just open ones) and auditing Addressables
    /// string addresses that embed the old asset name.</remarks>
    public static class AssetRenameService
    {
        /// <summary>Returns the distinct project-relative paths of the currently selected assets (folders included), in selection order.</summary>
        public static List<string> CollectSelectedAssetPaths()
        {
            var paths = new List<string>();
            foreach (Object obj in Selection.GetFiltered<Object>(SelectionMode.Assets))
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(path) && !paths.Contains(path))
                    paths.Add(path);
            }

            return paths;
        }

        /// <summary>
        /// Builds the rename plan for <paramref name="assetPaths"/> without touching anything on disk.<br/>
        /// Each item is validated (<see cref="RenamePattern.IsValidAssetName"/>), checked for collisions with an
        /// existing asset in the same folder, and checked for duplicates inside the plan itself.
        /// </summary>
        /// <param name="assetPaths">Project-relative asset paths, e.g. from <see cref="CollectSelectedAssetPaths"/>.</param>
        /// <param name="pattern">Naming rule applied to each file name.</param>
        public static List<RenamePlanItem> BuildPlan(IReadOnlyList<string> assetPaths, RenamePattern pattern)
        {
            var plan = new List<RenamePlanItem>(assetPaths.Count);
            var candidateCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < assetPaths.Count; i++)
            {
                string path = assetPaths[i];
                string directory = GetDirectory(path);
                string oldFileName = path.Substring(directory.Length);
                string extension = Path.GetExtension(oldFileName);
                string oldBase = oldFileName.Substring(0, oldFileName.Length - extension.Length);

                string newBase;
                string patternError = null;
                try
                {
                    newBase = pattern.ApplyToFileName(oldBase, i);
                }
                catch (ArgumentException ex)
                {
                    newBase = oldBase;
                    patternError = $"Invalid regex in Find: {ex.Message}";
                }

                var item = new RenamePlanItem
                {
                    AssetPath = path,
                    OldFileName = oldFileName,
                    NewFileName = newBase + extension,
                };

                if (patternError != null)
                    item.Error = patternError;
                else if (!RenamePattern.IsValidAssetName(newBase, out string error))
                {
                    item.Error = $"Invalid name: {error}.";
                }
                else if (string.Equals(newBase, oldBase, StringComparison.Ordinal))
                {
                    item.Unchanged = true;
                }
                else
                {
                    string candidate = directory + item.NewFileName;
                    if (!string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase)
                        && AssetDatabase.LoadAssetAtPath<Object>(candidate) != null)
                    {
                        item.Error = $"An asset already exists at '{candidate}'.";
                    }
                    else
                    {
                        candidateCounts.TryGetValue(candidate, out int count);
                        candidateCounts[candidate] = count + 1;
                    }
                }

                plan.Add(item);
            }

            // Second pass: several selected assets mapping to the same target file would overwrite each other.
            foreach (RenamePlanItem item in plan)
            {
                if (item.HasError || item.Unchanged)
                    continue;

                string candidate = GetDirectory(item.AssetPath) + item.NewFileName;
                if (candidateCounts.TryGetValue(candidate, out int count) && count > 1)
                    item.Error = $"Several selected assets would be renamed to '{candidate}'.";
            }

            // Informational: scene objects in the open scenes that still carry each old asset name after the file-only rename.
            foreach (RenamePlanItem item in plan)
            {
                if (item.HasError || item.Unchanged)
                    continue;

                string oldBase = Path.GetFileNameWithoutExtension(item.OldFileName);
                item.SceneObjectsWithOldName.AddRange(FindSceneObjectsWithOldName(item.AssetPath, oldBase));
            }

            return plan;
        }

        /// <summary>
        /// Applies a plan built by <see cref="BuildPlan"/>: renames every valid row through
        /// <see cref="AssetDatabase.RenameAsset"/> inside a single
        /// <see cref="AssetDatabase.StartAssetEditing"/> batch and one undo group, then optionally syncs the
        /// <see cref="AssetDatabase.StartAssetEditing"/> batch and one undo group, and finishes with
        /// <see cref="AssetDatabase.SaveAssets"/> / <see cref="AssetDatabase.Refresh()"/>.<br/>
        /// Rows with <see cref="RenamePlanItem.HasError"/> or <see cref="RenamePlanItem.Unchanged"/> are skipped.
        /// A failing row does not abort the batch; it is reported in <see cref="RenameResult.Errors"/>.
        /// The whole operation can be reverted with a single Edit → Undo.
        /// File-only: GameObject names in scenes are never touched here (see <see cref="ApplySceneObjects"/> for that).
        /// </summary>
        /// <param name="plan">Plan to apply.</param>
        public static RenameResult Apply(IReadOnlyList<RenamePlanItem> plan)
        {
            var result = new RenameResult();

            if (plan == null || plan.Count == 0)
            {
                Log.Warn("Bulk rename: empty plan, nothing to do.");
                return result;
            }

            List<RenamePlanItem> renameable = plan.Where(item => !item.HasError && !item.Unchanged).ToList();
            if (renameable.Count == 0)
            {
                Log.Warn("Bulk rename: nothing to rename (every row is unchanged or in error).");
                return result;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Bulk Rename Assets");

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (RenamePlanItem item in renameable)
                {
                    string newBase = Path.GetFileNameWithoutExtension(item.NewFileName);
                    string error = AssetDatabase.RenameAsset(item.AssetPath, newBase);

                    if (string.IsNullOrEmpty(error))
                    {
                        item.AssetPath = GetDirectory(item.AssetPath) + item.NewFileName;
                        result.RenamedAssets++;
                    }
                    else
                    {
                        item.Error = error;
                        result.Errors.Add($"{item.OldFileName}: {error}");
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            Undo.CollapseUndoOperations(group);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (result.Success)
            {
                Log.Info($"Bulk rename: {result.RenamedAssets} asset(s) renamed (files only — scene objects are not touched).", true);
            }
            else
            {
                foreach (string error in result.Errors)
                    Log.Error($"Bulk rename error: {error}");
                Log.Error($"Bulk rename finished with {result.Errors.Count} error(s): {result.RenamedAssets} asset(s) renamed.", true);
            }

            return result;
        }

        /// <summary>
        /// Read-only scan of the open scenes: hierarchy paths of the GameObjects that are instances of the prefab at
        /// <paramref name="assetPath"/> or named <paramref name="oldBaseName"/> — i.e. the scene objects that still carry
        /// the asset's old name after a file-only rename.
        /// </summary>
        private static List<string> FindSceneObjectsWithOldName(string assetPath, string oldBaseName)
        {
            var matches = new List<string>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                foreach (GameObject rootGo in scene.GetRootGameObjects())
                {
                    foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
                    {
                        GameObject go = t.gameObject;
                        Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);

                        if (prefab != null && source is GameObject sourceGo && sourceGo == prefab)
                            matches.Add(GetHierarchyPath(go));
                        else if (go.name == oldBaseName)
                            matches.Add(GetHierarchyPath(go));
                    }
                }
            }

            return matches;
        }

        /// <summary>Collects the GameObjects selected in the Hierarchy window — optionally including all their children — ordered by hierarchy path so numbering is stable.</summary>
        public static List<GameObject> CollectSelectedSceneObjects(bool includeChildren)
        {
            SelectionMode mode = includeChildren ? SelectionMode.Deep : SelectionMode.TopLevel;
            return Selection.GetFiltered<GameObject>(mode)
                .Where(go => go != null)
                .OrderBy(GetHierarchyPath, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Builds a rename plan for scene GameObjects. Names are validated (non-empty, no '/'), checked against existing
        /// siblings and against duplicates inside the plan. Code references to each old name (e.g. <c>GameObject.Find("Name")</c>)
        /// are counted in <see cref="SceneObjectPlanItem.CodeUsageCount"/> as a non-blocking warning.
        /// </summary>
        public static List<SceneObjectPlanItem> BuildScenePlan(IReadOnlyList<GameObject> objects, RenamePattern pattern)
        {
            var plan = new List<SceneObjectPlanItem>(objects.Count);
            Dictionary<string, int> codeUsage = FindCodeUsages(objects.Where(o => o != null).Select(o => o.name).Distinct().ToList());
            var targetCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var plannedTargets = new HashSet<GameObject>(objects.Where(o => o != null));
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject go = objects[i];
                if (go == null)
                    continue;
                string oldName = go.name;
                string newName;
                string patternError = null;
                try
                {
                    newName = pattern.ApplyToFileName(oldName, i);
                }
                catch (ArgumentException ex)
                {
                    newName = oldName;
                    patternError = $"Invalid regex in Find: {ex.Message}";
                }

                var item = new SceneObjectPlanItem
                {
                    Target = go,
                    ParentPath = GetParentPath(go),
                    OldName = oldName,
                    NewName = newName,
                    CodeUsageCount = codeUsage.TryGetValue(oldName, out int uses) ? uses : 0,
                };
                if (patternError != null)
                    item.Error = patternError;
                else if (string.IsNullOrEmpty(newName))
                    item.Error = "Invalid name: the name is empty.";
                else if (newName.IndexOf('/') >= 0)
                    item.Error = "Invalid name: '/' is not allowed in a GameObject name.";
                else if (string.Equals(newName, oldName, StringComparison.Ordinal))
                    item.Unchanged = true;
                else
                {
                    string key = item.ParentPath + newName;
                    targetCounts.TryGetValue(key, out int count);
                    targetCounts[key] = count + 1;
                }

                plan.Add(item);
            }

            // Second pass: collisions with an existing sibling, or several planned objects landing on the same name.
            foreach (SceneObjectPlanItem item in plan)
            {
                if (item.HasError || item.Unchanged || item.Target == null)
                    continue;
                string key = item.ParentPath + item.NewName;
                bool siblingExists;
                Transform parent = item.Target.transform.parent;
                if (parent != null)
                    siblingExists = parent.Cast<Transform>().Any(t => t.name == item.NewName && !plannedTargets.Contains(t.gameObject));
                else
                    siblingExists = item.Target.scene.GetRootGameObjects().Any(r => r.name == item.NewName && !plannedTargets.Contains(r));
                if (siblingExists)
                    item.Error = $"A sibling named '{item.NewName}' already exists.";
                else if (targetCounts.TryGetValue(key, out int count) && count > 1)
                    item.Error = $"Several selected objects would be renamed to '{item.NewName}' under the same parent.";
            }

            return plan;
        }

        /// <summary>
        /// Applies a scene-object plan: renames each valid row's GameObject inside one undo group
        /// (<see cref="Undo.RecordObject"/>, plus <see cref="PrefabUtility.RecordPrefabInstancePropertyModifications"/>
        /// for prefab instances) and marks the affected scenes dirty. Scenes are not saved automatically — Ctrl+S.
        /// </summary>
        public static RenameResult ApplySceneObjects(IReadOnlyList<SceneObjectPlanItem> plan)
        {
            var result = new RenameResult();
            if (plan == null || plan.Count == 0)
            {
                Log.Warn("Bulk rename (scene objects): empty plan, nothing to do.");
                return result;
            }

            List<SceneObjectPlanItem> renameable = plan.Where(item => !item.HasError && !item.Unchanged).ToList();
            if (renameable.Count == 0)
            {
                Log.Warn("Bulk rename (scene objects): nothing to rename (every row is unchanged or in error).");
                return result;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Bulk Rename Scene Objects");
            var dirtyScenes = new HashSet<Scene>();
            foreach (SceneObjectPlanItem item in renameable)
            {
                GameObject go = item.Target;
                if (go == null)
                {
                    result.Errors.Add($"{item.ParentPath}{item.OldName}: the GameObject no longer exists.");
                    continue;
                }

                Undo.RecordObject(go, "Bulk Rename GameObject");
                go.name = item.NewName;
                if (PrefabUtility.IsPartOfPrefabInstance(go))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                dirtyScenes.Add(go.scene);
                result.RenamedGameObjects++;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            foreach (Scene scene in dirtyScenes)
            {
                if (!scene.IsValid())
                    continue;
                if (stage != null && scene == stage.scene)
                    continue; // prefab-stage content is saved with the prefab itself
                EditorSceneManager.MarkSceneDirty(scene);
            }

            Undo.CollapseUndoOperations(group);
            if (result.Success)
                Log.Info($"Bulk rename (scene objects): {result.RenamedGameObjects} GameObject(s) renamed. Affected scenes are marked dirty — save them with Ctrl+S.", true);
            else
            {
                foreach (string error in result.Errors)
                    Log.Error($"Bulk rename error: {error}");
                Log.Error($"Bulk rename (scene objects) finished with {result.Errors.Count} error(s): {result.RenamedGameObjects} GameObject(s) renamed.", true);
            }

            return result;
        }

        /// <summary>"Root/…/Parent/Name" path of a GameObject, used for display and stable ordering.</summary>
        public static string GetHierarchyPath(GameObject go)
        {
            var sb = new StringBuilder(go.name);
            Transform parent = go.transform.parent;
            while (parent != null)
            {
                sb.Insert(0, parent.name + "/");
                parent = parent.parent;
            }

            return sb.ToString();
        }

        /// <summary>Counts, per name, in how many C# files under <c>Assets</c> the name appears as a string literal (e.g. <c>GameObject.Find("Name")</c>). Warning only — never blocks a rename.</summary>
        private static Dictionary<string, int> FindCodeUsages(IReadOnlyList<string> names)
        {
            var usage = new Dictionary<string, int>(StringComparer.Ordinal);
            if (names.Count == 0)
                return usage;
            var nameSet = new HashSet<string>(names, StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
            {
                string content;
                try
                {
                    content = File.ReadAllText(file);
                }
                catch
                {
                    continue;
                }

                foreach (string name in nameSet)
                {
                    if (content.Contains("\"" + name + "\""))
                        usage[name] = usage.TryGetValue(name, out int count) ? count + 1 : 1;
                }
            }

            return usage;
        }

        /// <summary>Hierarchy path of a GameObject's parent, trailing slash included ("" for root objects).</summary>
        private static string GetParentPath(GameObject go)
        {
            Transform parent = go.transform.parent;
            return parent == null ? string.Empty : GetHierarchyPath(parent.gameObject) + "/";
        }

        /// <summary>Returns the directory part of an asset path, trailing slash included ("" for root-level paths).</summary>
        private static string GetDirectory(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(0, slash + 1) : string.Empty;
        }
    }
}

#endif
