using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SynthOfRage.Scripts.Debug;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SynthOfRage.Scripts.Editor
{
    /// <summary>
    /// Captures the console output of each player build into a dedicated log file under
    /// <see cref="LogDirectory"/> (flushed in <see cref="OnPostprocessBuild"/>).
    /// File names embed the project version and a date-time stamp.
    /// </summary>
    /// <remarks>Because of <c>[NoAutoStaticsCleanup]</c>, check <see cref="OnPlayModeStateChanged"/> callback doc-tag</remarks>
    [InitializeOnLoad] [NoAutoStaticsCleanup]
    public class BuildLogger : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string LogDirectory = "Logs/Build";
        private const string LogFilePrefix = "Build";
        private const string MenuPath = DebugUtils.MenuRoot + "Build Logs/";

        private static readonly object _bufferLock = new object();
        private static readonly List<string> _consoleBuffer = new List<string>();

        static BuildLogger()
        {
            Application.logMessageReceivedThreaded += OnLogMessageReceived;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>Player-build callbacks: scope the buffer to a single build.</summary>
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => ClearBuffers();

        public void OnPostprocessBuild(BuildReport report) => FlushBuildLog();

        /// <summary>Capture every console entry: shader warnings and special notices are logged as plain Log entries.</summary>
        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            lock (_bufferLock)
            {
                var entry = new StringBuilder();
                entry.Append("- [").Append(type).Append("] ");
                entry.AppendLine(Indent(condition, "  "));
                if (!string.IsNullOrEmpty(stackTrace))
                    entry.Append(Indent(stackTrace.TrimEnd(), "  "));
                _consoleBuffer.Add(entry.ToString().TrimEnd());
            }
        }

        private static string Indent(string text, string indent) =>
            text.Replace("\r\n", "\n").Replace("\n", "\n" + indent);

        private static void FlushBuildLog()
        {
            List<string> consoleEntries;
            lock (_bufferLock)
            {
                consoleEntries = new List<string>(_consoleBuffer);
            }
            ClearBuffers();

            string path = NextLogFilePath();
            var sb = new StringBuilder();
            sb.AppendLine($"# Build log {Path.GetFileName(path)}");
            sb.AppendLine($"# Date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"# Project version: {Application.version}");
            sb.AppendLine($"# Editor: {Application.unityVersion}");
            sb.AppendLine();
            sb.AppendLine(new string('-', 72));
            sb.AppendLine();

            WriteSection(sb, $"## Console ({consoleEntries.Count} entries since previous build)", consoleEntries);

            File.WriteAllText(path, sb.ToString());

            EditorApplication.delayCall += () => Log.Debug($"Build log written to {path}", important: true);
        }

        /// <summary>
        /// Because of <c>[NoAutoStaticsCleanup]</c>: statics survive play-mode transitions when domain
        /// reload is disabled, so drop entries left over from the previous session.
        /// </summary>
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state is PlayModeStateChange.EnteredPlayMode or PlayModeStateChange.ExitingPlayMode)
                ClearBuffers();
        }

        internal static void ClearBuffers()
        {
            lock (_bufferLock)
            {
                _consoleBuffer.Clear();
            }
        }

        private static void WriteSection(StringBuilder sb, string title, List<string> entries)
        {
            sb.AppendLine(title);
            sb.AppendLine();
            if (entries.Count == 0)
                sb.AppendLine("(none)");
            else
                foreach (string entry in entries)
                {
                    sb.AppendLine(entry);
                    sb.AppendLine();
                }
        }

        private static string LogDirectoryFull =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", LogDirectory));

        [MenuItem(MenuPath + "Open Log Directory", false, 100)]
        private static void OpenLogDirectory()
        {
            Directory.CreateDirectory(LogDirectoryFull);
            EditorUtility.RevealInFinder(LogDirectoryFull);
        }

        [MenuItem(MenuPath + "Open Latest Log", true, 110)]
        private static bool ValidateOpenLatestLog() => GetLatestLogPath() != null;

        [MenuItem(MenuPath + "Open Latest Log", false, 110)]
        private static void OpenLatestLog()
        {
            string path = GetLatestLogPath();
            if (path == null)
            {
                Log.Debug("No build log found in " + LogDirectoryFull, important: true);
                return;
            }
            Application.OpenURL("file:///" + path.Replace('\\', '/'));
        }

        [MenuItem(MenuPath + "Copy Latest Log Path", true, 120)]
        private static bool ValidateCopyLatestLogPath() => GetLatestLogPath() != null;

        [MenuItem(MenuPath + "Copy Latest Log Path", false, 120)]
        private static void CopyLatestLogPath()
        {
            string path = GetLatestLogPath();
            if (path == null)
            {
                Log.Debug("No build log found in " + LogDirectoryFull, important: true);
                return;
            }
            EditorGUIUtility.systemCopyBuffer = path;
            Log.Debug($"Copied to clipboard: {path}", important: true);
        }

        private static string[] GetLogFiles() =>
            Directory.Exists(LogDirectoryFull)
                ? Directory.GetFiles(LogDirectoryFull, LogFilePrefix + "_v*.log")
                : Array.Empty<string>();

        private static string GetLatestLogPath() =>
            GetLogFiles().OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();

        [MenuItem(MenuPath + "Clear Log Folder", true, 130)]
        private static bool ValidateClearLogFolder() => GetLogFiles().Length > 0;

        [MenuItem(MenuPath + "Clear Log Folder", false, 130)]
        private static void ClearLogFolder()
        {
            string[] logs = GetLogFiles();
            if (logs.Length == 0 || !EditorUtility.DisplayDialog(
                    "Clear build logs",
                    $"Delete {logs.Length} build log file(s) in:\n{LogDirectoryFull}",
                    "Delete", "Cancel"))
                return;
            DeleteLogs(logs);
        }

        private static void DeleteLogs(string[] logs)
        {
            foreach (string log in logs)
                File.Delete(log);
            Log.Debug($"Deleted {logs.Length} build log(s) from {LogDirectoryFull}", important: true);
        }

        private static string NextLogFilePath()
        {
            string directory = LogDirectoryFull;
            Directory.CreateDirectory(directory);

            string version = Application.version;
            if (string.IsNullOrEmpty(version))
                version = "0.0.0";
            version = version.Replace('/', '-').Replace('\\', '-');

            string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string baseName = $"{LogFilePrefix}_v{version}_{stamp}";
            string path = Path.Combine(directory, baseName + ".log");
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(directory, $"{baseName}_{i}.log");
            return path;
        }
    }
}
