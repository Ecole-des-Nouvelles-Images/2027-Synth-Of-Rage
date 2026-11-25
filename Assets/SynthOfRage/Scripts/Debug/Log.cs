using System.Diagnostics;
using System.Runtime.CompilerServices;

using Debug = UnityEngine.Debug;

namespace SynthOfRage.Scripts.Debug
{
    public enum ELogLevel
    {
        Info,
        Warning,
        Error
    }

    /// <summary>
    /// A custom logging class that interpret and format log messages before forwarding them to standard
    /// <see cref="Debug.Log(object)"/> calls.
    /// </summary>
    public static class Log
    {
        /// <summary>
        /// One of the log method variant that replace a <see cref="Debug.Log(object)"/> call and
        /// inject the responsible class and calling method name before the actual log message.
        /// </summary>
        /// <param name="message">The desired log message to display.</param>
        /// <param name="member">(optional) The method name of the parent function calling the log.<br/>
        /// The <c>[CallerMemberName]</c> attribute allows the compiler to pick up and inject the caller name automatically.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Info(string message, [CallerMemberName] string member = "")
        {
            Emit(ELogLevel.Info, message, member);
        }

        /// <inheritdoc cref="Info"/>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Warn(string message, [CallerMemberName] string member = "")
        {
            Emit(ELogLevel.Warning, message, member);
        }

        /// <inheritdoc cref="Info"/>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Error(string message, [CallerMemberName] string member = "")
        {
            Emit(ELogLevel.Error, message, member);
        }

        /// <summary>
        /// A statically-typed variant that strip some details but is useful for hot loops
        /// and heavy functions.
        /// </summary>
        /// <param name="message">The message to log.</param>
        /// <param name="level">The gravity of the error.</param>
        /// <param name="member">(optional) The method name of the parent function calling the log.<br/>
        /// The <c>[CallerMemberName]</c> attribute allows the compiler to pick up and inject the caller name automatically.</param>
        /// <typeparam name="T">The parent class that calls the log</typeparam>
        public static void Static<T>(string message,
            ELogLevel level = ELogLevel.Info,
            [CallerMemberName] string member = "")
        {
            Emit(level, message, member, typeof(T).Name);
        }

        /// <summary>
        /// This method tries to collect information for the log by generating a <see cref="StackTrace"/>, if not already provided.<br/>
        /// It then formats the message before calling the appropriate <see cref="Debug.Log(object)"/> variant.
        /// </summary>
        /// <param name="level">The gravity of the error.</param>
        /// <param name="message">The message to log.</param>
        /// <param name="member">The caller name, often injected by <see cref="CallerMemberNameAttribute">[CallerMemberName]</see> attribute</param>
        /// <param name="className"><b>(optional)</b> If not provided, the method generate a <see cref="StackTrace"/> do determine it.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Emit(ELogLevel level, string message, string member, string className = null)
        {
            if (className == null)
            {
                var frame = new StackTrace(2, false).GetFrame(0);
                className = frame?.GetMethod()?.DeclaringType?.Name ?? "Unknown";
            }

            string formatted = $"[{className}:{member}] {Emoji(level)} {message}";
            switch (level)
            {
                case ELogLevel.Warning:
                    UnityEngine.Debug.LogWarning(formatted);
                    break;
                case ELogLevel.Error:
                    UnityEngine.Debug.LogError(formatted);
                    break;
                default:
                    UnityEngine.Debug.Log(formatted);
                    break;
            }
        }

        private static string Emoji(ELogLevel level)
        {
            switch (level)
            {
                case ELogLevel.Warning: return "⚠️";
                case ELogLevel.Error: return "🛑";
                default: return "ℹ️";
            }
        }
    }
}
