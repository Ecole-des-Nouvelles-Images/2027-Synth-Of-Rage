#if UNITY_EDITOR

using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SynthOfRage.Scripts.Editor.Tools.BulkRename
{
    /// <summary>
    /// Pure (Unity-free) naming rule used by the bulk asset renamer: given an asset's file name
    /// without extension, computes the new name from a find/replace pair plus an optional prefix,
    /// an optional suffix, and optional numbering.<br/>
    /// Kept free of any Unity API on purpose, so it can be exercised by plain C# checks
    /// without touching the AssetDatabase.
    /// </summary>
    /// <remarks>⚠️ Editor-only<br/>
    /// Compiles into <c>Assembly-CSharp-Editor</c> (no asmdefs in this project).</remarks>
    public sealed class RenamePattern
    {
        /// <summary>Token replaced by the running number when <see cref="UseNumbering"/> is on. Allowed in <see cref="Prefix"/> and <see cref="Suffix"/>.</summary>
        public const string IndexToken = "{n}";

        /// <summary>Characters forbidden in a Unity asset file name (Windows + Unity restrictions).</summary>
        private const string InvalidChars = "<>:\"/\\|?*";

        /// <summary>Windows-reserved device names, unusable as a file base name.</summary>
        private static readonly string[] _reservedNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>Text prepended to the (already replaced) name.</summary>
        public string Prefix { get; set; } = string.Empty;

        /// <summary>Text appended to the (already replaced) name.</summary>
        public string Suffix { get; set; } = string.Empty;

        /// <summary>Text searched inside the current name. Empty disables the replacement.</summary>
        public string Find { get; set; } = string.Empty;

        /// <summary>Replacement text for <see cref="Find"/>. Empty deletes the found text.</summary>
        public string Replace { get; set; } = string.Empty;

        /// <summary>Whether <see cref="Find"/> matching is case-sensitive.</summary>
        public bool MatchCase { get; set; } = true;

        /// <summary>When on, <see cref="Find"/> is treated as a regex pattern and <see cref="Replace"/> may use
        /// $ substitution tokens (e.g. <c>$1</c>). An invalid pattern makes <see cref="ApplyToFileName"/> throw <see cref="ArgumentException"/>.</summary>
        public bool UseRegex { get; set; }

        /// <summary>When on, <see cref="IndexToken"/> in <see cref="Prefix"/>/<see cref="Suffix"/> is replaced by a running number.</summary>
        public bool UseNumbering { get; set; }

        /// <summary>Running-number value for the first asset of a plan (index 0).</summary>
        public int NumberingStart { get; set; } = 1;

        /// <summary>
        /// Computes the new file name (without extension) for the asset at <paramref name="index"/> of a plan.<br/>
        /// Order of operations: find/replace on the current name first, then prefix/suffix wrap the result.
        /// </summary>
        /// <param name="fileNameWithoutExtension">Current asset file name, extension stripped.</param>
        /// <param name="index">Zero-based position of the asset in the plan; combined with <see cref="NumberingStart"/> when numbering.</param>
        /// <returns>The new file name without extension (never null). Validate it with <see cref="IsValidAssetName"/>.</returns>
        public string ApplyToFileName(string fileNameWithoutExtension, int index)
        {
            string name = fileNameWithoutExtension ?? string.Empty;

            if (!string.IsNullOrEmpty(Find))
            {
                if (UseRegex)
                {
                    RegexOptions options = RegexOptions.CultureInvariant | (MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
                    name = Regex.Replace(name, Find, Replace ?? string.Empty, options);
                }
                else
                {
                    StringComparison comparison = MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
                    name = name.Replace(Find, Replace ?? string.Empty, comparison);
                }
            }

            string prefix = Prefix ?? string.Empty;
            string suffix = Suffix ?? string.Empty;

            if (UseNumbering)
            {
                string number = (NumberingStart + index).ToString(CultureInfo.InvariantCulture);
                prefix = prefix.Replace(IndexToken, number);
                suffix = suffix.Replace(IndexToken, number);
            }

            return prefix + name + suffix;
        }

        /// <summary>
        /// Validates a candidate asset base name (no extension) against Unity/Windows file-name rules:
        /// non-empty, no <c>&lt; &gt; : " / \\ | ? *</c> or control characters, no trailing dot or space,
        /// not a reserved device name.
        /// </summary>
        /// <param name="name">Candidate base name.</param>
        /// <param name="error">Human-readable reason when invalid; null when valid.</param>
        /// <returns><c>true</c> when <paramref name="name"/> can be used as an asset file name.</returns>
        public static bool IsValidAssetName(string name, out string error)
        {
            if (string.IsNullOrEmpty(name))
            {
                error = "the name is empty";
                return false;
            }

            if (name == "." || name == "..")
            {
                error = $"'{name}' is not a valid file name";
                return false;
            }

            foreach (char c in name)
            {
                if (c < ' ' || InvalidChars.IndexOf(c) >= 0)
                {
                    error = $"the name contains the invalid character '{c}'";
                    return false;
                }
            }

            if (name.EndsWith(".") || name.EndsWith(" "))
            {
                error = "the name cannot end with a dot or a space";
                return false;
            }

            string baseName = name.Split('.')[0];
            foreach (string reserved in _reservedNames)
            {
                if (string.Equals(baseName, reserved, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"'{reserved}' is a reserved system name";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}

#endif
