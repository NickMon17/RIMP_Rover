using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicWeatherSystem
{
    /// <summary>
    /// Module that controls the main Directional Light and the scene ambient light.
    ///
    /// Setup:
    ///   - Add this component as a child of the GameObject that holds WeatherManager.
    ///   - Assign the scene's Directional Light in the Inspector.
    ///   - If left unassigned, the module will attempt to find it automatically.
    ///
    /// Ambient light:
    ///   - By default the module switches the scene ambient source to "Color" (Flat) and
    ///     drives it from each state's ambientColor.
    ///   - Disable "Control Ambient Light" if your scene uses Skybox or Gradient ambient
    ///     lighting (or baked lighting) and you don't want the module to change it.
    /// </summary>
    [AddComponentMenu("Dynamic Weather System/Modules/Light Module")]
    public class LightModule : WeatherModule
    {
        [Tooltip("The scene's Directional Light representing the sun or moon.")]
        [SerializeField] private Light directionalLight;

        [Tooltip("When enabled, the scene ambient source is set to Color (Flat) and driven by " +
                 "each state's Ambient Color. Disable it to keep your scene's own ambient settings.")]
        [SerializeField] private bool controlAmbientLight = true;

        private bool _warnedMissingLight;

        // Last weather values (before multipliers), re-applied when a multiplier changes.
        private Color _weatherColor = Color.white;
        private float _weatherIntensity = 1f;
        private Color _weatherAmbient = new Color(0.2f, 0.2f, 0.25f, 1f);
        private bool _hasWeatherValues;

        private Color _colorMultiplier = Color.white;
        private float _intensityMultiplier = 1f;
        private Color _ambientMultiplier = Color.white;

        /// <summary>
        /// Multiplies the weather light color (e.g. warm sunsets from a time-of-day system).
        /// Default white. Applies immediately.
        /// </summary>
        public Color LightColorMultiplier
        {
            get => _colorMultiplier;
            set { _colorMultiplier = value; ApplyCurrent(); }
        }

        /// <summary>Multiplies the weather light intensity (e.g. low at night). Default 1. Applies immediately.</summary>
        public float LightIntensityMultiplier
        {
            get => _intensityMultiplier;
            set { _intensityMultiplier = Mathf.Max(0f, value); ApplyCurrent(); }
        }

        /// <summary>Multiplies the weather ambient color. Default white. Applies immediately.</summary>
        public Color AmbientMultiplier
        {
            get => _ambientMultiplier;
            set { _ambientMultiplier = value; ApplyCurrent(); }
        }

        /// <summary>Weather light color before multipliers.</summary>
        public Color WeatherLightColor => _weatherColor;

        /// <summary>Weather light intensity before multipliers.</summary>
        public float WeatherLightIntensity => _weatherIntensity;

        /// <summary>Weather ambient color before multipliers.</summary>
        public Color WeatherAmbientColor => _weatherAmbient;

        /// <summary>Sets all three multipliers at once (one light update instead of three).</summary>
        public void SetMultipliers(Color lightColor, float intensity, Color ambient)
        {
            _colorMultiplier = lightColor;
            _intensityMultiplier = Mathf.Max(0f, intensity);
            _ambientMultiplier = ambient;
            ApplyCurrent();
        }

        /// <summary>The Directional Light driven by this module.</summary>
        public Light DirectionalLight
        {
            get => directionalLight;
            set { directionalLight = value; _warnedMissingLight = false; }
        }

        /// <summary>
        /// Attempts to auto-find the first Directional Light in the scene
        /// when the component is added or reset from the Inspector.
        /// </summary>
        private void Reset()
        {
            directionalLight = FindDirectionalLight();
        }

        private void Awake()
        {
            if (directionalLight == null)
                directionalLight = FindDirectionalLight();
        }

        public override void Blend(WeatherStateData from, WeatherStateData to, float t)
        {
            _weatherColor     = Color.Lerp(from.lightColor,     to.lightColor,     t);
            _weatherIntensity = Mathf.Lerp(from.lightIntensity, to.lightIntensity, t);
            _weatherAmbient   = Color.Lerp(from.ambientColor,   to.ambientColor,   t);
            _hasWeatherValues = true;
            ApplyCurrent();
        }

        private void ApplyCurrent()
        {
            if (!_hasWeatherValues) return;
            ApplyDirectionalLight();
            if (controlAmbientLight) ApplyAmbientLight();
        }

        private void ApplyDirectionalLight()
        {
            if (directionalLight == null)
            {
                // A light that existed but was destroyed (scene unload, Play Mode exit) is not an error.
                if (!ReferenceEquals(directionalLight, null)) return;

                // Warn once instead of every frame during transitions.
                if (!_warnedMissingLight)
                {
                    Debug.LogWarning("[LightModule] No Directional Light assigned. " +
                        "Assign one in the component Inspector.", this);
                    _warnedMissingLight = true;
                }
                return;
            }

            directionalLight.color     = _weatherColor * _colorMultiplier;
            directionalLight.intensity = _weatherIntensity * _intensityMultiplier;
        }

        private void ApplyAmbientLight()
        {
            RenderSettings.ambientMode  = AmbientMode.Flat;
            RenderSettings.ambientLight = _weatherAmbient * _ambientMultiplier;
        }

        /// <summary>Returns RenderSettings.sun if set, otherwise the first Directional Light found.</summary>
        public static Light FindDirectionalLight()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional
                && RenderSettings.sun.GetComponentInParent<LightningModule>() == null)
                return RenderSettings.sun;

            var allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in allLights)
            {
                // Skip the flash light created by the Lightning Module.
                if (l.type == LightType.Directional && l.GetComponentInParent<LightningModule>() == null)
                    return l;
            }
            return null;
        }
    }
}
