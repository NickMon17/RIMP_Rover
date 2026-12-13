using UnityEngine;

namespace DynamicWeatherSystem
{
    /// <summary>
    /// Module that controls the tint and exposure of the active scene skybox.
    ///
    /// Setup:
    ///   - Add this component as a child of the GameObject that holds WeatherManager.
    ///   - Make sure the scene has a skybox assigned in Lighting > Environment.
    ///   - Set skyboxTint and skyboxExposure values in each WeatherStateData.
    ///
    /// Compatibility:
    ///   - Unity Procedural Skybox  → _SkyTint / _Exposure properties
    ///   - 6-Sided / Panoramic      → _Tint / _Exposure properties
    ///   - Any custom shader that exposes _Tint or _SkyTint and _Exposure will work.
    ///
    /// Note: The module creates a runtime instance of the skybox material to avoid
    ///       modifying the original asset on disk. The original is restored on destroy.
    /// </summary>
    [AddComponentMenu("Dynamic Weather System/Modules/Sky Module")]
    public class SkyModule : WeatherModule
    {
        // Cached shader property IDs to avoid per-frame string lookups
        private static readonly int TintId     = Shader.PropertyToID("_Tint");
        private static readonly int SkyTintId  = Shader.PropertyToID("_SkyTint");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        private Material _originalSkybox;
        private Material _skyboxInstance;

        // Which tint property the current material exposes
        private int  _activeTintPropertyId;
        private bool _hasTint;
        private bool _hasExposure;
        private bool _isReady;

        // --- Lifecycle ---

        private void Awake()
        {
            var skybox = RenderSettings.skybox;

            if (skybox == null)
            {
                Debug.LogWarning("[SkyModule] No skybox is assigned in " +
                    "Lighting > Environment. The module will remain inactive.", this);
                return;
            }

            // Create an instance so the original asset is never modified
            _originalSkybox       = skybox;
            _skyboxInstance       = new Material(skybox) { name = skybox.name + "_Runtime" };
            RenderSettings.skybox = _skyboxInstance;

            DetectProperties();
            _isReady = true;
        }

        private void OnDestroy()
        {
            // Restore the original skybox when exiting Play Mode or destroying the GameObject
            if (_originalSkybox != null)
                RenderSettings.skybox = _originalSkybox;

            if (_skyboxInstance != null)
                Destroy(_skyboxInstance);
        }

        // --- WeatherModule ---

        // Last weather values (before multipliers)
        private Color _weatherTint = Color.white;
        private float _weatherExposure = 1f;
        private bool _hasWeatherValues;
        private float _exposureMultiplier = 1f;
        private Color _tintMultiplier = Color.white;

        /// <summary>Multiplies the weather skybox exposure (e.g. darker at night). Default 1. Applies immediately.</summary>
        public float ExposureMultiplier
        {
            get => _exposureMultiplier;
            set { _exposureMultiplier = Mathf.Max(0f, value); if (_hasWeatherValues) ApplySky(_weatherTint, _weatherExposure); }
        }

        /// <summary>Multiplies the weather skybox tint. Default white. Applies immediately.</summary>
        public Color TintMultiplier
        {
            get => _tintMultiplier;
            set { _tintMultiplier = value; if (_hasWeatherValues) ApplySky(_weatherTint, _weatherExposure); }
        }

        /// <summary>Weather skybox exposure before multipliers.</summary>
        public float WeatherExposure => _weatherExposure;

        /// <summary>Weather skybox tint before multipliers.</summary>
        public Color WeatherTint => _weatherTint;

        /// <summary>The runtime skybox material driven by this module (null if no skybox).</summary>
        public Material SkyboxInstance => _skyboxInstance;

        public override void Blend(WeatherStateData from, WeatherStateData to, float t)
        {
            if (!_isReady) return;

            _weatherTint      = Color.Lerp(from.skyboxTint,     to.skyboxTint,     t);
            _weatherExposure  = Mathf.Lerp(from.skyboxExposure, to.skyboxExposure, t);
            _hasWeatherValues = true;

            ApplySky(_weatherTint, _weatherExposure);
        }

        // --- Internal Logic ---

        private void ApplySky(Color tint, float exposure)
        {
            if (!_isReady || _skyboxInstance == null) return;

            if (_hasTint)
                _skyboxInstance.SetColor(_activeTintPropertyId, tint * _tintMultiplier);

            if (_hasExposure)
                _skyboxInstance.SetFloat(ExposureId, exposure * _exposureMultiplier);
        }

        /// <summary>
        /// Detects which properties are exposed by the current skybox material
        /// so we can control them without throwing console errors.
        /// </summary>
        private void DetectProperties()
        {
            // 6-Sided and Panoramic skyboxes use _Tint
            if (_skyboxInstance.HasProperty(TintId))
            {
                _hasTint = true;
                _activeTintPropertyId = TintId;
            }
            // Procedural Skybox uses _SkyTint
            else if (_skyboxInstance.HasProperty(SkyTintId))
            {
                _hasTint = true;
                _activeTintPropertyId = SkyTintId;
            }
            else
            {
                Debug.LogWarning("[SkyModule] The current skybox does not expose '_Tint' or '_SkyTint'. " +
                    "Tint blending will have no effect. Exposure control is still active.", this);
            }

            _hasExposure = _skyboxInstance.HasProperty(ExposureId);

            if (!_hasExposure)
            {
                Debug.LogWarning("[SkyModule] The current skybox does not expose '_Exposure'. " +
                    "Exposure blending will have no effect.", this);
            }
        }
    }
}
