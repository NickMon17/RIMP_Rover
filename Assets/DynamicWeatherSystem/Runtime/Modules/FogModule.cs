using UnityEngine;

namespace DynamicWeatherSystem
{
    /// <summary>
    /// Module that controls global scene fog via RenderSettings.
    /// Compatible with URP and the Built-in renderer without any additional dependencies.
    ///
    /// Fog-during-transition behaviour:
    ///   - If the source state has fog and the target does not (or vice versa),
    ///     fog remains active throughout the entire transition and is disabled
    ///     only when the target state is fully reached. Density fades on its own.
    ///
    /// Note: This module can be extended in the future to control a URP Volume
    ///       Override for volumetric fog.
    /// </summary>
    [AddComponentMenu("Dynamic Weather System/Modules/Fog Module")]
    public class FogModule : WeatherModule
    {
        private Color _weatherFogColor = Color.gray;
        private bool _hasWeatherValues;
        private Color _colorMultiplier = Color.white;

        /// <summary>Multiplies the weather fog color (e.g. darker fog at night). Default white. Applies immediately.</summary>
        public Color FogColorMultiplier
        {
            get => _colorMultiplier;
            set
            {
                _colorMultiplier = value;
                if (_hasWeatherValues) RenderSettings.fogColor = _weatherFogColor * _colorMultiplier;
            }
        }

        /// <summary>Weather fog color before multipliers.</summary>
        public Color WeatherFogColor => _weatherFogColor;

        public override void Blend(WeatherStateData from, WeatherStateData to, float t)
        {
            // Keep fog active while transitioning if either state has fog enabled,
            // so density can fade smoothly without a sudden pop.
            // At t = 1, Apply() calls Blend(to, to, 1) and writes the correct
            // fogEnabled value from the target state.
            bool fogActive = t < 1f
                ? (from.fogEnabled || to.fogEnabled)
                : to.fogEnabled;

            RenderSettings.fog        = fogActive;
            RenderSettings.fogMode    = FogMode.ExponentialSquared;
            _weatherFogColor          = Color.Lerp(from.fogColor,   to.fogColor,   t);
            _hasWeatherValues         = true;
            RenderSettings.fogColor   = _weatherFogColor * _colorMultiplier;
            RenderSettings.fogDensity = Mathf.Lerp(from.fogDensity, to.fogDensity, t);
        }
    }
}
