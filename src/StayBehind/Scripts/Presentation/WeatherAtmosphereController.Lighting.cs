using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

public partial class WeatherAtmosphereController
{
    public readonly struct AtmospherePreset
    {
        public readonly bool EmitRain;
        public readonly bool EmitFog;
        public readonly bool EmitSnow;
        public readonly bool FogEnabled;
        public readonly float FogDensity;
        public readonly Color FogLightColor;
        public readonly float FogSkyAffect;
        public readonly Color AmbientLightColor;
        public readonly float AmbientLightEnergy;
        public readonly Color SkyTopColor;
        public readonly Color SkyHorizonColor;
        public readonly Color GroundHorizonColor;
        public readonly Color LightColor;
        public readonly float LightEnergy;

        public AtmospherePreset(
            bool emitRain,
            bool emitFog,
            bool emitSnow,
            bool fogEnabled,
            float fogDensity,
            Color fogLightColor,
            float fogSkyAffect,
            Color ambientLightColor,
            float ambientLightEnergy,
            Color skyTopColor,
            Color skyHorizonColor,
            Color groundHorizonColor,
            Color lightColor,
            float lightEnergy)
        {
            EmitRain = emitRain;
            EmitFog = emitFog;
            EmitSnow = emitSnow;
            FogEnabled = fogEnabled;
            FogDensity = fogDensity;
            FogLightColor = fogLightColor;
            FogSkyAffect = fogSkyAffect;
            AmbientLightColor = ambientLightColor;
            AmbientLightEnergy = ambientLightEnergy;
            SkyTopColor = skyTopColor;
            SkyHorizonColor = skyHorizonColor;
            GroundHorizonColor = groundHorizonColor;
            LightColor = lightColor;
            LightEnergy = lightEnergy;
        }
    }

    public static AtmospherePreset ResolveAtmosphereForLight(WeatherCondition weather, float dawnLightLevel)
    {
        float clamped = Math.Clamp(float.IsNaN(dawnLightLevel) ? 0.0f : dawnLightLevel, 0.0f, 1.0f);
        var night = GetFullMoonNightPreset(weather);
        var twilight = GetPreDawnTwilightPreset(weather);
        var morning = GetMorningPreset(weather);

        if (clamped <= 0.0f)
        {
            return night;
        }

        if (clamped < 0.5f)
        {
            return LerpPreset(night, twilight, clamped * 2.0f);
        }

        if (clamped < 1.0f)
        {
            return LerpPreset(twilight, morning, (clamped - 0.5f) * 2.0f);
        }

        return morning;
    }

    private static AtmospherePreset LerpPreset(in AtmospherePreset a, in AtmospherePreset b, float t)
    {
        return new AtmospherePreset(
            emitRain: a.EmitRain,
            emitFog: a.EmitFog,
            emitSnow: a.EmitSnow,
            fogEnabled: a.FogEnabled,
            fogDensity: Mathf.Lerp(a.FogDensity, b.FogDensity, t),
            fogLightColor: a.FogLightColor.Lerp(b.FogLightColor, t),
            fogSkyAffect: Mathf.Lerp(a.FogSkyAffect, b.FogSkyAffect, t),
            ambientLightColor: a.AmbientLightColor.Lerp(b.AmbientLightColor, t),
            ambientLightEnergy: Mathf.Lerp(a.AmbientLightEnergy, b.AmbientLightEnergy, t),
            skyTopColor: a.SkyTopColor.Lerp(b.SkyTopColor, t),
            skyHorizonColor: a.SkyHorizonColor.Lerp(b.SkyHorizonColor, t),
            groundHorizonColor: a.GroundHorizonColor.Lerp(b.GroundHorizonColor, t),
            lightColor: a.LightColor.Lerp(b.LightColor, t),
            lightEnergy: Mathf.Lerp(a.LightEnergy, b.LightEnergy, t));
    }

    public const float MoonlightPitchDegrees = -34.0f;
    public const float MoonlightYawDegrees = 110.0f; // 65 deg across the 45 deg isometric camera axis
    public const float MoonlightShadowBlur = 1.6f;
    public const float MoonlightShadowOpacity = 0.88f;
    public const float MoonlightShadowNormalBias = 1.5f;
    public const float MoonlightShadowMaxDistance = 80.0f;
    public const float NightTonemapExposure = 0.82f;
    public const float NightSsaoRadius = 1.2f;
    public const float NightSsaoIntensity = 2.5f;
    public const float NightAdjustmentContrast = 1.16f;
    public const float NightAdjustmentSaturation = 1.12f;
    public const float NightAdjustmentBrightness = 0.98f;

    public static readonly Color NightBackgroundColor = new(0.039215688f, 0.08235294f, 0.15686275f, 1.0f); // #0a1528
    public static readonly Color NightFogColor = new(0.039215688f, 0.08235294f, 0.15686275f, 1.0f);        // #0a1528
    public static readonly Color NightAmbientColor = new(0.07450981f, 0.15686275f, 0.29803923f, 1.0f);     // #13284c
    public static readonly Color MoonlightColor = new(0.7607843f, 0.85490197f, 1.0f, 1.0f);                // #c2daff

    /// <summary>
    /// Enforces low-horizon isometric moonlight shadow geometry, AgX tonemapping, deep indigo ambient
    /// shadow fill, grounded SSAO, and S-curve color grading in code without requiring manual editor tweaks.
    /// </summary>
    private void ConfigureMoonlightAndEnvironment()
    {
        if (_directionalLight != null)
        {
            _directionalLight.RotationDegrees = new Vector3(MoonlightPitchDegrees, MoonlightYawDegrees, 0.0f);
            _directionalLight.ShadowEnabled = true;
            _directionalLight.ShadowBlur = MoonlightShadowBlur;
            _directionalLight.ShadowOpacity = MoonlightShadowOpacity;
            _directionalLight.ShadowNormalBias = MoonlightShadowNormalBias;
            _directionalLight.DirectionalShadowMaxDistance = MoonlightShadowMaxDistance;
        }

        if (_runtimeEnvironment != null)
        {
            _runtimeEnvironment.BackgroundColor = NightBackgroundColor;
            _runtimeEnvironment.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            _runtimeEnvironment.FogEnabled = false;
            _runtimeEnvironment.VolumetricFogEnabled = false;
            _runtimeEnvironment.FogLightColor = NightFogColor;
            _runtimeEnvironment.TonemapMode = Godot.Environment.ToneMapper.Agx;
            _runtimeEnvironment.TonemapExposure = NightTonemapExposure;
            _runtimeEnvironment.SsaoEnabled = true;
            _runtimeEnvironment.SsaoRadius = NightSsaoRadius;
            _runtimeEnvironment.SsaoIntensity = NightSsaoIntensity;
            _runtimeEnvironment.AdjustmentEnabled = true;
            _runtimeEnvironment.AdjustmentContrast = NightAdjustmentContrast;
            _runtimeEnvironment.AdjustmentSaturation = NightAdjustmentSaturation;
            _runtimeEnvironment.AdjustmentBrightness = NightAdjustmentBrightness;
        }

        if (_runtimeSkyMaterial != null)
        {
            _runtimeSkyMaterial.GroundBottomColor = NightBackgroundColor;
        }
    }

    private static AtmospherePreset GetFullMoonNightPreset(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => new AtmospherePreset(
                emitRain: true,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: NightFogColor,
                fogSkyAffect: 0.12f,
                ambientLightColor: NightAmbientColor,
                ambientLightEnergy: 0.23f,
                skyTopColor: new Color(0.031f, 0.063f, 0.125f),
                skyHorizonColor: new Color(0.047f, 0.094f, 0.180f),
                groundHorizonColor: NightBackgroundColor,
                lightColor: new Color(0.680f, 0.790f, 0.960f),
                lightEnergy: 0.95f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: NightFogColor,
                fogSkyAffect: 0.18f,
                ambientLightColor: NightAmbientColor,
                ambientLightEnergy: 0.24f,
                skyTopColor: new Color(0.039f, 0.082f, 0.157f),
                skyHorizonColor: new Color(0.055f, 0.106f, 0.200f),
                groundHorizonColor: NightBackgroundColor,
                lightColor: new Color(0.690f, 0.800f, 0.950f),
                lightEnergy: 0.90f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: NightFogColor,
                fogSkyAffect: 0.12f,
                ambientLightColor: new Color(0.098f, 0.192f, 0.345f),
                ambientLightEnergy: 0.28f,
                skyTopColor: new Color(0.043f, 0.090f, 0.176f),
                skyHorizonColor: new Color(0.067f, 0.125f, 0.235f),
                groundHorizonColor: NightBackgroundColor,
                lightColor: MoonlightColor,
                lightEnergy: 1.18f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: NightFogColor,
                fogSkyAffect: 0.0f,
                ambientLightColor: NightAmbientColor,
                ambientLightEnergy: 0.25f,
                skyTopColor: NightBackgroundColor,
                skyHorizonColor: new Color(0.055f, 0.106f, 0.204f),
                groundHorizonColor: NightBackgroundColor,
                lightColor: MoonlightColor,
                lightEnergy: 1.15f),
        };
    }

    private static AtmospherePreset GetPreDawnTwilightPreset(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => new AtmospherePreset(
                emitRain: true,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.25f, 0.30f, 0.38f),
                fogSkyAffect: 0.45f,
                ambientLightColor: new Color(0.29f, 0.35f, 0.46f),
                ambientLightEnergy: 0.44f,
                skyTopColor: new Color(0.11f, 0.14f, 0.21f),
                skyHorizonColor: new Color(0.24f, 0.28f, 0.35f),
                groundHorizonColor: new Color(0.19f, 0.23f, 0.28f),
                lightColor: new Color(0.62f, 0.70f, 0.86f),
                lightEnergy: 1.35f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.45f, 0.49f, 0.54f),
                fogSkyAffect: 0.85f,
                ambientLightColor: new Color(0.42f, 0.47f, 0.54f),
                ambientLightEnergy: 0.50f,
                skyTopColor: new Color(0.30f, 0.35f, 0.40f),
                skyHorizonColor: new Color(0.46f, 0.49f, 0.54f),
                groundHorizonColor: new Color(0.36f, 0.40f, 0.44f),
                lightColor: new Color(0.66f, 0.72f, 0.82f),
                lightEnergy: 1.25f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.53f, 0.58f, 0.68f),
                fogSkyAffect: 0.40f,
                ambientLightColor: new Color(0.50f, 0.58f, 0.72f),
                ambientLightEnergy: 0.62f,
                skyTopColor: new Color(0.32f, 0.39f, 0.52f),
                skyHorizonColor: new Color(0.56f, 0.59f, 0.68f),
                groundHorizonColor: new Color(0.42f, 0.47f, 0.54f),
                lightColor: new Color(0.80f, 0.86f, 0.98f),
                lightEnergy: 1.80f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.42f, 0.44f, 0.50f),
                fogSkyAffect: 0.0f,
                ambientLightColor: new Color(0.44f, 0.49f, 0.59f),
                ambientLightEnergy: 0.56f,
                skyTopColor: new Color(0.20f, 0.26f, 0.38f),
                skyHorizonColor: new Color(0.52f, 0.46f, 0.50f),
                groundHorizonColor: new Color(0.30f, 0.32f, 0.34f),
                lightColor: new Color(0.82f, 0.82f, 0.92f),
                lightEnergy: 1.75f),
        };
    }

    private static AtmospherePreset GetMorningPreset(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => new AtmospherePreset(
                emitRain: true,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.38f, 0.45f, 0.53f),
                fogSkyAffect: 0.45f,
                ambientLightColor: new Color(0.46f, 0.53f, 0.62f),
                ambientLightEnergy: 0.66f,
                skyTopColor: new Color(0.21f, 0.26f, 0.33f),
                skyHorizonColor: new Color(0.37f, 0.42f, 0.48f),
                groundHorizonColor: new Color(0.33f, 0.38f, 0.40f),
                lightColor: new Color(0.68f, 0.76f, 0.86f),
                lightEnergy: 1.60f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.73f, 0.77f, 0.79f),
                fogSkyAffect: 0.85f,
                ambientLightColor: new Color(0.69f, 0.73f, 0.75f),
                ambientLightEnergy: 0.78f,
                skyTopColor: new Color(0.58f, 0.62f, 0.65f),
                skyHorizonColor: new Color(0.75f, 0.78f, 0.80f),
                groundHorizonColor: new Color(0.62f, 0.66f, 0.66f),
                lightColor: new Color(0.78f, 0.82f, 0.85f),
                lightEnergy: 1.50f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.83f, 0.88f, 0.94f),
                fogSkyAffect: 0.40f,
                ambientLightColor: new Color(0.80f, 0.86f, 0.95f),
                ambientLightEnergy: 0.96f,
                skyTopColor: new Color(0.62f, 0.70f, 0.80f),
                skyHorizonColor: new Color(0.84f, 0.88f, 0.93f),
                groundHorizonColor: new Color(0.70f, 0.75f, 0.78f),
                lightColor: new Color(0.89f, 0.94f, 1.00f),
                lightEnergy: 2.10f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.68f, 0.72f, 0.75f),
                fogSkyAffect: 0.0f,
                ambientLightColor: new Color(0.76f, 0.81f, 0.85f),
                ambientLightEnergy: 0.92f,
                skyTopColor: new Color(0.46f, 0.52f, 0.58f),
                skyHorizonColor: new Color(0.68f, 0.72f, 0.75f),
                groundHorizonColor: new Color(0.52f, 0.56f, 0.53f),
                lightColor: new Color(0.94f, 0.96f, 0.99f),
                lightEnergy: 2.15f),
        };
    }
}
