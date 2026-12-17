using UnityEngine;

namespace DynamicWeatherSystem
{
    /// <summary>
    /// Module that renders snowfall using a particle system.
    ///
    /// Quick setup:
    ///   1. Add this component as a child of the GameObject that holds WeatherManager.
    ///   2. A followTarget is auto-detected (Camera.main) if left empty.
    ///   3. In your WeatherStateData assets, set snowIntensity > 0 for snowy states.
    ///
    /// A ParticleSystem and a soft snowflake material are created automatically at runtime,
    /// so no textures or extra assets are required. Assign your own material for a custom look.
    /// Snowflakes drift with the state's wind settings.
    /// </summary>
    [AddComponentMenu("Dynamic Weather System/Modules/Snow Module")]
    public class SnowModule : WeatherModule
    {
        [Header("References")]
        [Tooltip("Particle system used to render snow. " +
                 "If left empty, one is created and configured automatically at runtime.")]
        [SerializeField] private ParticleSystem snowParticles;

        [Tooltip("Optional material for the snowflakes. If empty, a soft round flake " +
                 "material is generated at runtime.")]
        [SerializeField] private Material snowMaterial;

        [Tooltip("Optional flake texture (white shapes on black / with alpha) used when no Snow Material is set. " +
                 "Empty = soft round flakes generated at runtime.")]
        [SerializeField] private Texture2D flakeTexture;

        [Tooltip("Columns and rows of the flake texture when it is a sprite sheet (e.g. 2 x 2 = four flake shapes). " +
                 "Each flake picks a random shape.")]
        [SerializeField] private Vector2Int flakeTextureTiles = Vector2Int.one;

        [Header("Emission Area")]
        [Tooltip("Maximum number of particles per second at 100% intensity.")]
        [SerializeField, Min(10)] private int maxEmissionRate = 700;

        [Tooltip("Height above the follow target from which flakes spawn, in world units.")]
        [SerializeField, Min(2f)] private float spawnHeight = 12f;

        [Tooltip("Radius of the square emission area around the follow target.")]
        [SerializeField, Min(5f)] private float spawnRadius = 22f;

        [Header("Flakes")]
        [Tooltip("Minimum and maximum snowflake size in world units.")]
        [SerializeField] private Vector2 flakeSize = new Vector2(0.08f, 0.2f);

        [Tooltip("How much flakes flutter sideways while falling.")]
        [SerializeField, Range(0f, 2f)] private float flutter = 0.6f;

        [Header("Wind")]
        [Tooltip("Horizontal drift speed (m/s) at Wind Strength = 1.")]
        [SerializeField, Min(0f)] private float maxWindSpeed = 4f;

        [Header("Camera Follow")]
        [Tooltip("The module emits snow centred on this transform. " +
                 "Automatically set to Camera.main if left empty.")]
        [SerializeField] private Transform followTarget;

        private ParticleSystem.EmissionModule _emission;
        private ParticleSystem.MainModule _main;
        private ParticleSystem.VelocityOverLifetimeModule _velocity;

        private Material  _runtimeMaterial;
        private Texture2D _runtimeTexture;
        private Vector3   _windOffset;
        private bool      _isReady;

        private const int BaseMaxParticles = 6000;
        // --- Density / occlusion multipliers (used by quality profiles and Pro occlusion) ---
        private float _density = 1f;
        private float _emissionMultiplier = 1f;
        private float _lastIntensity;

        /// <summary>
        /// Multiplier for the number of particles (0..2). 1 = default.
        /// Lower it on mobile / VR to save performance. Applies immediately.
        /// </summary>
        public float DensityMultiplier
        {
            get => _density;
            set
            {
                _density = Mathf.Clamp(value, 0f, 2f);
                if (!_isReady) return;
                var main = snowParticles.main;
                main.maxParticles = Mathf.Max(100, Mathf.RoundToInt(BaseMaxParticles * Mathf.Max(0.05f, _density)));
                RefreshEmission();
            }
        }

        /// <summary>
        /// Extra emission multiplier (0..1) that does not change the particle budget.
        /// Used to fade precipitation out (for example indoors). 1 = default.
        /// </summary>
        public float EmissionMultiplier
        {
            get => _emissionMultiplier;
            set { _emissionMultiplier = Mathf.Clamp01(value); RefreshEmission(); }
        }

        /// <summary>Current blended snow intensity (0..1) as last applied by the WeatherManager.</summary>
        public float CurrentIntensity => _lastIntensity;

        /// <summary>The ParticleSystem used by this module (available after Awake).</summary>
        public ParticleSystem Particles => snowParticles;

        private int CurrentRate(float intensity) =>
            intensity > 0.001f ? Mathf.RoundToInt(intensity * maxEmissionRate * _density * _emissionMultiplier) : 0;

        private void RefreshEmission()
        {
            if (!_isReady) return;
            var emission = snowParticles.emission;
            emission.rateOverTime = CurrentRate(_lastIntensity);
        }

        /// <summary>Transform the snow follows (usually the main camera).</summary>
        public Transform FollowTarget
        {
            get => followTarget;
            set => followTarget = value;
        }

        // --- Lifecycle ---

        private void Awake()
        {
            if (snowParticles == null)
                snowParticles = GetComponentInChildren<ParticleSystem>(includeInactive: true);

            if (snowParticles == null)
                snowParticles = CreateParticleSystemObject();

            ConfigureParticleSystem();

            _emission = snowParticles.emission;
            _main     = snowParticles.main;
            _velocity = snowParticles.velocityOverLifetime;
            _isReady  = true;

            if (followTarget == null && Camera.main != null)
                followTarget = Camera.main.transform;
        }

        private void LateUpdate()
        {
            if (!_isReady) return;

            if (followTarget == null && Camera.main != null)
                followTarget = Camera.main.transform;

            if (followTarget == null) return;

            var pos = followTarget.position + _windOffset;
            pos.y  += spawnHeight;
            transform.position = pos;
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
            if (_runtimeTexture  != null) Destroy(_runtimeTexture);
        }

        // --- WeatherModule ---

        public override void Blend(WeatherStateData from, WeatherStateData to, float t)
        {
            if (!_isReady) return;

            float intensity = Mathf.Lerp(from.snowIntensity, to.snowIntensity, t);
            _lastIntensity  = intensity;

            if (intensity <= 0.001f)
            {
                // Existing flakes finish falling naturally.
                _emission.rateOverTime = 0;
                return;
            }

            float speed   = Mathf.Max(0.1f, Mathf.Lerp(from.snowSpeed, to.snowSpeed, t));
            float windStr = Mathf.Lerp(from.windStrength, to.windStrength, t);
            float windDir = Mathf.LerpAngle(from.windDirection, to.windDirection, t);
            var   wind    = WeatherParticleUtility.WindVector(windDir, windStr * maxWindSpeed);

            float lifetime = spawnHeight / speed;

            _velocity.x = new ParticleSystem.MinMaxCurve(wind.x);
            _velocity.y = new ParticleSystem.MinMaxCurve(-speed);
            _velocity.z = new ParticleSystem.MinMaxCurve(wind.z);
            _windOffset = -wind * lifetime * 0.5f;

            _main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime, lifetime * 1.25f);
            _main.startColor    = Color.Lerp(from.snowColor, to.snowColor, t);
            _emission.rateOverTime = CurrentRate(intensity);

            if (!snowParticles.isPlaying)
                snowParticles.Play();
        }

        // --- Particle System Configuration ---

        private ParticleSystem CreateParticleSystemObject()
        {
            var go = new GameObject("SnowParticles");
            go.transform.SetParent(transform, false);
            return go.AddComponent<ParticleSystem>();
        }

        private void ConfigureParticleSystem()
        {
            // A ParticleSystem added at runtime may start playing immediately.
            snowParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = snowParticles.main;
            main.loop            = true;
            main.playOnAwake     = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed      = 0f;
            main.startSize       = new ParticleSystem.MinMaxCurve(
                Mathf.Max(0.001f, flakeSize.x), Mathf.Max(flakeSize.x, flakeSize.y));
            main.startRotation   = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor      = new Color(1f, 1f, 1f, 0.85f);
            main.gravityModifier = 0f;
            main.maxParticles    = BaseMaxParticles;
            main.startLifetime   = spawnHeight / 1.2f;

            var emission = snowParticles.emission;
            emission.rateOverTime = 0;

            var shape = snowParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale     = new Vector3(spawnRadius * 2f, 0.5f, spawnRadius * 2f);

            var vel     = snowParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space   = ParticleSystemSimulationSpace.World;
            vel.x       = 0f;
            vel.y       = new ParticleSystem.MinMaxCurve(-1.2f);
            vel.z       = 0f;

            // Gentle turbulence makes flakes flutter instead of falling in straight lines.
            var noise = snowParticles.noise;
            noise.enabled     = flutter > 0f;
            noise.strength    = flutter;
            noise.frequency   = 0.35f;
            noise.scrollSpeed = 0.2f;
            noise.damping     = true;
            noise.quality     = ParticleSystemNoiseQuality.Low;

            var rend        = snowParticles.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows    = false;

            AssignMaterial(rend);
        }

        // Random flake shape per particle + slow tumbling when a sprite sheet is used.
        private void ConfigureSpriteSheet()
        {
            int tx = Mathf.Max(1, flakeTextureTiles.x), ty = Mathf.Max(1, flakeTextureTiles.y);
            int frames = tx * ty;

            var sheet = snowParticles.textureSheetAnimation;
            sheet.enabled = frames > 1;
            if (frames > 1)
            {
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = tx;
                sheet.numTilesY = ty;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, frames - 0.001f);
                sheet.cycleCount = 1;
            }

            var rot = snowParticles.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);   // radians per second
        }

        private void AssignMaterial(ParticleSystemRenderer rend)
        {
            if (snowMaterial != null)
            {
                rend.sharedMaterial = snowMaterial;
                return;
            }

            _runtimeMaterial = WeatherParticleUtility.CreateTransparentMaterial(rend, "Snow_Runtime");

            if (_runtimeMaterial == null)
            {
                Debug.LogWarning("[SnowModule] Particle shader not found. " +
                    "The default particle material will be used.", this);
                return;
            }

            if (flakeTexture != null)
            {
                WeatherParticleUtility.SetTexture(_runtimeMaterial, flakeTexture);
                ConfigureSpriteSheet();
            }
            else
            {
                _runtimeTexture = WeatherParticleUtility.CreateSoftDotTexture();
                WeatherParticleUtility.SetTexture(_runtimeMaterial, _runtimeTexture);
            }
            rend.sharedMaterial = _runtimeMaterial;
        }
    }
}
