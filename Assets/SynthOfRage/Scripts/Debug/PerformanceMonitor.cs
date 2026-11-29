#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using UnityEngine;

namespace SynthOfRage.Scripts.Debug
{
    /// <summary>
    /// A small runtime overlay monitoring the frame rate and the <c>FixedUpdate</c> frequency.<br/>
    /// The game logic is built around a fixed timestep locked at 60 Hz
    /// (<c>Time.fixedDeltaTime == 1/60</c>), so the overlay flags any deviation from that rate.
    /// </summary>
    /// <remarks>⚠️ Only available inside development build (requires <c>UNITY_INCLUDE_INSTRUMENTATION</c>).</remarks>
    /// <seealso cref="DebugCommandLibrary"/>
    public class PerformanceMonitor : Utilities.SingletonMonoBehaviour<PerformanceMonitor>
    {
        private const float TargetFixedUpdateHz = 60f;
        private const float WindowDuration = 1f; // Real-time seconds per FixedUpdate measurement window

        private bool _isVisible;

        private float _fps;
        private int _fixedUpdatesInWindow;
        private float _windowStartTime;
        private float _fixedUpdateHz;
        private float _minFixedUpdateHz = float.MaxValue;

        /// <summary>
        /// Toggle the performance monitor overlay on/off.
        /// </summary>
        /// <param name="forceDisable">Request the method to bypass the standard toggle and force the overlay to hide.</param>
        public static void Toggle(bool forceDisable = false)
        {
            Instance.ToggleInstance(forceDisable);
        }

        private void ToggleInstance(bool forceDisable)
        {
            bool wasVisible = _isVisible;
            _isVisible = !forceDisable && !_isVisible;

            if (_isVisible && !wasVisible)
                ResetMeasurements();

            Log.Debug($"monitor is now {(_isVisible ? "ENABLED" : "DISABLED")}.", true);
        }

        private void ResetMeasurements()
        {
            _fps = 0f;
            _fixedUpdatesInWindow = 0;
            _windowStartTime = Time.unscaledTime;
            _fixedUpdateHz = 0f;
            _minFixedUpdateHz = float.MaxValue;
        }

        private void Update()
        {
            if (!_isVisible) return;

            float deltaTime = Time.unscaledDeltaTime;
            if (deltaTime > 0f)
                _fps = Mathf.Lerp(_fps, 1f / deltaTime, 0.1f);

            float now = Time.unscaledTime;
            if (now - _windowStartTime >= WindowDuration)
            {
                _fixedUpdateHz = _fixedUpdatesInWindow / (now - _windowStartTime);
                if (_fixedUpdateHz < _minFixedUpdateHz)
                    _minFixedUpdateHz = _fixedUpdateHz;

                _fixedUpdatesInWindow = 0;
                _windowStartTime = now;
            }
        }

        private void FixedUpdate()
        {
            if (_isVisible)
                _fixedUpdatesInWindow++;
        }

        private void OnGUI()
        {
            if (!_isVisible) return;

            const float width = 240f;
            const float height = 70f;
            Rect box = new Rect(Screen.width - width - 10f, 10f, width, height);

            // The fixed timestep is locked at 60 Hz in the project settings; any frame longer than
            // Time.maximumAllowedDeltaTime makes the fixed simulation fall behind real time.
            bool isFixedUpdateLocked = _fixedUpdateHz >= TargetFixedUpdateHz - 0.5f && Mathf.Approximately(Time.fixedDeltaTime, 1f / TargetFixedUpdateHz);

            Color previousColor = GUI.color;
            Color previousBackground = GUI.backgroundColor;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Box(box, "");
            GUI.backgroundColor = previousBackground;

            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 8f, box.y + 5f, width - 16f, 18f), $"FPS: {_fps:F1}");

            GUI.color = isFixedUpdateLocked ? Color.green : Color.red;
            GUI.Label(new Rect(box.x + 8f, box.y + 24f, width - 16f, 18f), $"FixedUpdate: {_fixedUpdateHz:F1} Hz (target {TargetFixedUpdateHz:F0})");

            GUI.color = Color.gray;
            float minHz = Mathf.Approximately(_minFixedUpdateHz, float.MaxValue) ? 0f : _minFixedUpdateHz;
            GUI.Label(new Rect(box.x + 8f, box.y + 43f, width - 16f, 18f), $"fixedDeltaTime: {Time.fixedDeltaTime * 1000f:F2} ms | min: {minHz:F1} Hz");

            GUI.color = previousColor;
        }
    }
}

#endif
