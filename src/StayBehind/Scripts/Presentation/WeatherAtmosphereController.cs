using Godot;
using StayBehind.Camera;
using StayBehind.Core;
using StayBehind.CoreBridge;

namespace StayBehind.Presentation;

/// <summary>
/// Coordinates UK weather atmosphere across WorldEnvironment, DirectionalLight3D,
/// and camera-tracking GPUParticles3D emitters for Clear, Rain, Fog, and Snow.
/// </summary>
public partial class WeatherAtmosphereController : Node3D
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath CameraRigPath { get; set; } = new("../IsometricCameraRig");

    [Export]
    public NodePath WorldEnvironmentPath { get; set; } = new("../WorldEnvironment");

    [Export]
    public NodePath DirectionalLightPath { get; set; } = new("../DirectionalLight3D");

    [Export]
    public NodePath RainParticlesPath { get; set; } = new("RainParticles");

    [Export]
    public NodePath FogParticlesPath { get; set; } = new("FogParticles");

    [Export]
    public NodePath SnowParticlesPath { get; set; } = new("SnowParticles");

    private readonly struct AtmospherePreset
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

    private SimulationHost _simulationHost;
    private IsometricCameraRig _cameraRig;
    private WorldEnvironment _worldEnvironment;
    private Godot.Environment _runtimeEnvironment;
    private Sky _runtimeSky;
    private ProceduralSkyMaterial _runtimeSkyMaterial;
    private DirectionalLight3D _directionalLight;
    private GpuParticles3D _rainParticles;
    private GpuParticles3D _fogParticles;
    private GpuParticles3D _snowParticles;
    private WeatherCondition? _currentWeather;

    public WeatherCondition CurrentWeather => _currentWeather ?? WeatherCondition.Clear;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _cameraRig = GetNodeOrNull<IsometricCameraRig>(CameraRigPath);
        _worldEnvironment = GetNodeOrNull<WorldEnvironment>(WorldEnvironmentPath);
        _directionalLight = GetNodeOrNull<DirectionalLight3D>(DirectionalLightPath);
        _rainParticles = GetNodeOrNull<GpuParticles3D>(RainParticlesPath);
        _fogParticles = GetNodeOrNull<GpuParticles3D>(FogParticlesPath);
        _snowParticles = GetNodeOrNull<GpuParticles3D>(SnowParticlesPath);

        DuplicateRuntimeEnvironment();

        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
        }

        SyncCameraPositionXZ();

        var initialWeather = _simulationHost != null
            ? _simulationHost.CurrentSnapshot.Weather
            : WeatherCondition.Clear;
        ApplyWeather(initialWeather);
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
        }
    }

    public override void _Process(double delta)
    {
        SyncCameraPositionXZ();
    }

    public void ApplyWeather(WeatherCondition weather)
    {
        if (_currentWeather == weather)
        {
            return;
        }

        _currentWeather = weather;
        var preset = GetPreset(weather);

        SetEmitterActive(_rainParticles, preset.EmitRain);
        SetEmitterActive(_fogParticles, preset.EmitFog);
        SetEmitterActive(_snowParticles, preset.EmitSnow);

        if (_runtimeEnvironment != null)
        {
            _runtimeEnvironment.FogEnabled = preset.FogEnabled;
            _runtimeEnvironment.FogDensity = preset.FogDensity;
            _runtimeEnvironment.FogLightColor = preset.FogLightColor;
            _runtimeEnvironment.FogSkyAffect = preset.FogSkyAffect;
            _runtimeEnvironment.AmbientLightColor = preset.AmbientLightColor;
            _runtimeEnvironment.AmbientLightEnergy = preset.AmbientLightEnergy;
        }

        if (_runtimeSkyMaterial != null)
        {
            _runtimeSkyMaterial.SkyTopColor = preset.SkyTopColor;
            _runtimeSkyMaterial.SkyHorizonColor = preset.SkyHorizonColor;
            _runtimeSkyMaterial.GroundHorizonColor = preset.GroundHorizonColor;
        }

        if (_directionalLight != null)
        {
            _directionalLight.LightColor = preset.LightColor;
            _directionalLight.LightEnergy = preset.LightEnergy;
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost == null)
        {
            return;
        }

        ApplyWeather(_simulationHost.CurrentSnapshot.Weather);
    }

    private void SyncCameraPositionXZ()
    {
        if (_cameraRig == null)
        {
            return;
        }

        var camPos = _cameraRig.GlobalPosition;
        GlobalPosition = new Vector3(camPos.X, 0.0f, camPos.Z);
    }

    private void DuplicateRuntimeEnvironment()
    {
        if (_worldEnvironment?.Environment == null)
        {
            return;
        }

        _runtimeEnvironment = _worldEnvironment.Environment.Duplicate() as Godot.Environment;
        if (_runtimeEnvironment == null)
        {
            return;
        }

        if (_runtimeEnvironment.Sky != null)
        {
            _runtimeSky = _runtimeEnvironment.Sky.Duplicate() as Sky;
            if (_runtimeSky != null)
            {
                _runtimeEnvironment.Sky = _runtimeSky;
                if (_runtimeSky.SkyMaterial is ProceduralSkyMaterial procSky)
                {
                    _runtimeSkyMaterial = procSky.Duplicate() as ProceduralSkyMaterial;
                    if (_runtimeSkyMaterial != null)
                    {
                        _runtimeSky.SkyMaterial = _runtimeSkyMaterial;
                    }
                }
            }
        }

        _worldEnvironment.Environment = _runtimeEnvironment;
    }

    private static void SetEmitterActive(GpuParticles3D emitter, bool active)
    {
        if (emitter == null)
        {
            return;
        }

        if (active)
        {
            if (!emitter.Emitting)
            {
                emitter.Restart();
                emitter.Emitting = true;
            }
        }
        else
        {
            emitter.Emitting = false;
        }
    }

    private static AtmospherePreset GetPreset(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => new AtmospherePreset(
                emitRain: true,
                emitFog: false,
                emitSnow: false,
                fogEnabled: true,
                fogDensity: 0.0065f,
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
                fogEnabled: true,
                fogDensity: 0.0135f,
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
                fogEnabled: true,
                fogDensity: 0.0040f,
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
