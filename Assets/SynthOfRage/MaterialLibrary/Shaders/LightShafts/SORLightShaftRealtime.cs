
using UnityEngine;

namespace SynthOfRage.MaterialLibrary.Shaders.LightShafts
{
    [ExecuteAlways]
    [RequireComponent(typeof(Light))]
    public class SORLightShaftRealtime : MonoBehaviour
    {
        // =========================================================
        // REALTIME LIGHT
        // =========================================================

        [Header("Realtime Light")]

        [SerializeField]
        private bool enableRealtimeLight = false;

        [SerializeField]
        private LightType lightType = LightType.Spot;

        [ColorUsage(true, true)]
        [SerializeField]
        private Color lightColor = Color.white;

        [Min(0)]
        [SerializeField]
        private float lightIntensity = 5f;

        [Min(0.01f)]
        [SerializeField]
        private float lightRange = 20f;

        [Range(1f, 179f)]
        [SerializeField]
        private float spotAngle = 60f;

        // =========================================================
        // SHADOWS
        // =========================================================

        [Header("Realtime Shadows")]

        [SerializeField]
        private bool enableShadows = false;

        [Range(0, 1)]
        [SerializeField]
        private float shadowStrength = 0.8f;

        // =========================================================
        // ADVANCED
        // =========================================================

        [Header("Advanced")]

        [SerializeField]
        private LightShadows shadowType = LightShadows.Soft;

        [SerializeField]
        private float bounceIntensity = 1f;

        private Light realtimeLight;

        // =========================================================
        // INITIALIZATION
        // =========================================================

        private void OnEnable()
        {
            Initialize();
            UpdateLight();
        }

        private void Awake()
        {
            Initialize();
            UpdateLight();
        }

        private void OnValidate()
        {
            Initialize();
            UpdateLight();
        }

        private void OnDisable()
        {
            if (realtimeLight != null)
                realtimeLight.enabled = false;
        }

        // =========================================================
        // INITIALIZE
        // =========================================================

        private void Initialize()
        {
            if (realtimeLight == null)
                realtimeLight = GetComponent<Light>();
        }

        // =========================================================
        // UPDATE LIGHT
        // =========================================================

        public void UpdateLight()
        {
            Initialize();

            if (realtimeLight == null)
                return;

            realtimeLight.type = lightType;

            realtimeLight.color = lightColor;
            realtimeLight.intensity = lightIntensity;
            realtimeLight.range = lightRange;

            realtimeLight.spotAngle = spotAngle;

            realtimeLight.bounceIntensity = bounceIntensity;

            realtimeLight.shadows = enableShadows
                ? shadowType
                : LightShadows.None;

            realtimeLight.shadowStrength = shadowStrength;

            realtimeLight.enabled = enableRealtimeLight;
        }

        // =========================================================
        // PUBLIC API
        // =========================================================

        public void SetRealtimeLightEnabled(bool enabled)
        {
            enableRealtimeLight = enabled;
            UpdateLight();
        }

        public void SetIntensity(float intensity)
        {
            lightIntensity = Mathf.Max(0, intensity);
            UpdateLight();
        }

        public void SetColor(Color color)
        {
            lightColor = color;
            UpdateLight();
        }

        public void SetRange(float range)
        {
            lightRange = Mathf.Max(0.01f, range);
            UpdateLight();
        }
    }
}
