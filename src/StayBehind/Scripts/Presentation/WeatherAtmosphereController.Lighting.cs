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
                fogLightColor: new Color(0.11f, 0.15f, 0.23f),
                fogSkyAffect: 0.45f,
                ambientLightColor: new Color(0.14f, 0.19f, 0.29f),
                ambientLightEnergy: 0.26f,
                skyTopColor: new Color(0.02f, 0.04f, 0.09f),
                skyHorizonColor: new Color(0.08f, 0.12f, 0.20f),
                groundHorizonColor: new Color(0.06f, 0.09f, 0.15f),
                lightColor: new Color(0.36f, 0.48f, 0.68f),
                lightEnergy: 0.24f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.18f, 0.23f, 0.31f),
                fogSkyAffect: 0.85f,
                ambientLightColor: new Color(0.17f, 0.22f, 0.32f),
                ambientLightEnergy: 0.30f,
                skyTopColor: new Color(0.06f, 0.09f, 0.15f),
                skyHorizonColor: new Color(0.15f, 0.20f, 0.28f),
                groundHorizonColor: new Color(0.11f, 0.15f, 0.22f),
                lightColor: new Color(0.40f, 0.51f, 0.68f),
                lightEnergy: 0.22f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.22f, 0.29f, 0.41f),
                fogSkyAffect: 0.40f,
                ambientLightColor: new Color(0.22f, 0.30f, 0.45f),
                ambientLightEnergy: 0.40f,
                skyTopColor: new Color(0.06f, 0.10f, 0.20f),
                skyHorizonColor: new Color(0.18f, 0.25f, 0.38f),
                groundHorizonColor: new Color(0.14f, 0.20f, 0.30f),
                lightColor: new Color(0.52f, 0.66f, 0.90f),
                lightEnergy: 0.36f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.14f, 0.20f, 0.30f),
                fogSkyAffect: 0.0f,
                ambientLightColor: new Color(0.18f, 0.25f, 0.38f),
                ambientLightEnergy: 0.36f,
                skyTopColor: new Color(0.03f, 0.06f, 0.13f),
                skyHorizonColor: new Color(0.10f, 0.16f, 0.27f),
                groundHorizonColor: new Color(0.07f, 0.11f, 0.18f),
                lightColor: new Color(0.48f, 0.62f, 0.88f),
                lightEnergy: 0.38f),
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
                ambientLightEnergy: 0.46f,
                skyTopColor: new Color(0.11f, 0.14f, 0.21f),
                skyHorizonColor: new Color(0.24f, 0.28f, 0.35f),
                groundHorizonColor: new Color(0.19f, 0.23f, 0.28f),
                lightColor: new Color(0.48f, 0.56f, 0.72f),
                lightEnergy: 0.38f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.45f, 0.49f, 0.54f),
                fogSkyAffect: 0.85f,
                ambientLightColor: new Color(0.42f, 0.47f, 0.54f),
                ambientLightEnergy: 0.56f,
                skyTopColor: new Color(0.30f, 0.35f, 0.40f),
                skyHorizonColor: new Color(0.46f, 0.49f, 0.54f),
                groundHorizonColor: new Color(0.36f, 0.40f, 0.44f),
                lightColor: new Color(0.58f, 0.64f, 0.74f),
                lightEnergy: 0.34f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.53f, 0.58f, 0.68f),
                fogSkyAffect: 0.40f,
                ambientLightColor: new Color(0.50f, 0.58f, 0.72f),
                ambientLightEnergy: 0.74f,
                skyTopColor: new Color(0.32f, 0.39f, 0.52f),
                skyHorizonColor: new Color(0.56f, 0.59f, 0.68f),
                groundHorizonColor: new Color(0.42f, 0.47f, 0.54f),
                lightColor: new Color(0.72f, 0.79f, 0.94f),
                lightEnergy: 0.62f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.42f, 0.44f, 0.50f),
                fogSkyAffect: 0.0f,
                ambientLightColor: new Color(0.44f, 0.49f, 0.59f),
                ambientLightEnergy: 0.68f,
                skyTopColor: new Color(0.20f, 0.26f, 0.38f),
                skyHorizonColor: new Color(0.52f, 0.46f, 0.50f),
                groundHorizonColor: new Color(0.30f, 0.32f, 0.34f),
                lightColor: new Color(0.76f, 0.74f, 0.84f),
                lightEnergy: 0.74f),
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
                ambientLightEnergy: 0.70f,
                skyTopColor: new Color(0.21f, 0.26f, 0.33f),
                skyHorizonColor: new Color(0.37f, 0.42f, 0.48f),
                groundHorizonColor: new Color(0.33f, 0.38f, 0.40f),
                lightColor: new Color(0.58f, 0.67f, 0.79f),
                lightEnergy: 0.54f),

            WeatherCondition.Fog => new AtmospherePreset(
                emitRain: false,
                emitFog: true,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.73f, 0.77f, 0.79f),
                fogSkyAffect: 0.85f,
                ambientLightColor: new Color(0.69f, 0.73f, 0.75f),
                ambientLightEnergy: 0.88f,
                skyTopColor: new Color(0.58f, 0.62f, 0.65f),
                skyHorizonColor: new Color(0.75f, 0.78f, 0.80f),
                groundHorizonColor: new Color(0.62f, 0.66f, 0.66f),
                lightColor: new Color(0.76f, 0.80f, 0.82f),
                lightEnergy: 0.48f),

            WeatherCondition.Snow => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: true,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.83f, 0.88f, 0.94f),
                fogSkyAffect: 0.40f,
                ambientLightColor: new Color(0.80f, 0.86f, 0.95f),
                ambientLightEnergy: 1.12f,
                skyTopColor: new Color(0.62f, 0.70f, 0.80f),
                skyHorizonColor: new Color(0.84f, 0.88f, 0.93f),
                groundHorizonColor: new Color(0.70f, 0.75f, 0.78f),
                lightColor: new Color(0.89f, 0.94f, 1.00f),
                lightEnergy: 0.92f),

            _ => new AtmospherePreset(
                emitRain: false,
                emitFog: false,
                emitSnow: false,
                fogEnabled: false,
                fogDensity: 0.0f,
                fogLightColor: new Color(0.68f, 0.72f, 0.75f),
                fogSkyAffect: 0.0f,
                ambientLightColor: new Color(0.76f, 0.81f, 0.85f),
                ambientLightEnergy: 1.05f,
                skyTopColor: new Color(0.46f, 0.52f, 0.58f),
                skyHorizonColor: new Color(0.68f, 0.72f, 0.75f),
                groundHorizonColor: new Color(0.52f, 0.56f, 0.53f),
                lightColor: new Color(0.92f, 0.94f, 0.98f),
                lightEnergy: 1.15f),
        };
    }
}
