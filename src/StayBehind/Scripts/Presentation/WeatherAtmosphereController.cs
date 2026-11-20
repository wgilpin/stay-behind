using Godot;
using StayBehind.Camera;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Coordinates UK weather atmosphere across WorldEnvironment, DirectionalLight3D,
/// and camera-tracking GPUParticles3D emitters for Clear, Rain, Fog, and Snow,
/// clearing weather particles within a local radius around living player soldiers.
/// </summary>
public partial class WeatherAtmosphereController : Node3D
{
    public const int MaxClearedSoldiers = 4;
    public const float DefaultClearInnerRadius = 2.2f;
    public const float DefaultClearOuterRadius = 5.8f;
    public const string WeatherFogOverlayNodeName = "WeatherFogOverlay";
    public const string WeatherFogOverlayShaderPath = "res://Shaders/weather_fog_overlay.gdshader";
    public const string PlayerCountShaderParam = "player_count";
    public const string PlayerPositionsShaderParam = "player_positions";
    public const string ClearInnerRadiusShaderParam = "clear_inner_radius";
    public const string ClearOuterRadiusShaderParam = "clear_outer_radius";
    public const string FogColorShaderParam = "fog_color";
    public const string MaxFogAlphaShaderParam = "max_fog_alpha";

    [Export]
    public float ClearInnerRadius { get; set; } = DefaultClearInnerRadius;

    [Export]
    public float ClearOuterRadius { get; set; } = DefaultClearOuterRadius;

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
    private MeshInstance3D _fogOverlayMesh;
    private ShaderMaterial _fogOverlayMaterial;
    private readonly List<ShaderMaterial> _weatherMaterials = new(4);
    private readonly Vector3[] _playerPositionsBuffer = new Vector3[MaxClearedSoldiers];
    private WeatherCondition? _currentWeather;
    private float _currentDawnLightLevel = -1.0f;

    public WeatherCondition CurrentWeather => _currentWeather ?? WeatherCondition.Clear;
    public float CurrentDawnLightLevel => _currentDawnLightLevel < 0.0f ? 0.0f : _currentDawnLightLevel;

    public static float ResolveAtmosphereFogOverlayAlpha(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => 0.06f,
            WeatherCondition.Fog => 0.14f,
            WeatherCondition.Snow => 0.04f,
            WeatherCondition.Clear => 0.0f,
            _ => 0.0f,
        };
    }

    public static Vec3[] ExtractLivingSoldierClearingPositions(
        SimulationSnapshotDto snapshot,
        int maxCount = MaxClearedSoldiers)
    {
        if (snapshot?.Soldiers == null || maxCount <= 0)
        {
            return Array.Empty<Vec3>();
        }

        int cap = Math.Min(maxCount, MaxClearedSoldiers);
        var positions = new List<Vec3>(cap);
        var soldiers = snapshot.Soldiers;
        for (int i = 0; i < soldiers.Length && positions.Count < cap; i++)
        {
            if (soldiers[i].Hp > 0)
            {
                positions.Add(soldiers[i].Position);
            }
        }

        return positions.ToArray();
    }

    public static void ResolveClearingRadii(
        float innerRadius,
        float outerRadius,
        out float clampedInner,
        out float clampedOuter)
    {
        clampedInner = MathF.Max(0.1f, innerRadius);
        clampedOuter = MathF.Max(clampedInner + 0.25f, outerRadius);
    }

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
        ConfigureMoonlightAndEnvironment();
        BindRuntimeWeatherMaterials();

        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
        }

        SyncCameraPositionXZ();

        var initialWeather = _simulationHost != null
            ? _simulationHost.CurrentSnapshot.Weather
            : WeatherCondition.Clear;
        float initialLight = _simulationHost != null
            ? _simulationHost.CurrentSnapshot.DawnLightLevel
            : 0.0f;
        ApplyAtmosphere(initialWeather, initialLight);
        SyncPlayerClearingUniforms();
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
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            SyncCameraPositionXZ();
            SyncPlayerClearingUniforms();
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("WeatherAtmosphereController._Process", t0);
        }
    }

    public void ApplyWeather(WeatherCondition weather)
    {
        ApplyAtmosphere(weather, CurrentDawnLightLevel);
    }

    public void ApplyAtmosphere(WeatherCondition weather, float dawnLightLevel)
    {
        float clampedLight = Math.Clamp(float.IsNaN(dawnLightLevel) ? 0.0f : dawnLightLevel, 0.0f, 1.0f);
        if (_currentWeather == weather && MathF.Abs(_currentDawnLightLevel - clampedLight) < 0.0005f)
        {
            return;
        }

        _currentWeather = weather;
        _currentDawnLightLevel = clampedLight;
        var preset = ResolveAtmosphereForLight(weather, clampedLight);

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

        float overlayAlpha = ResolveAtmosphereFogOverlayAlpha(weather);
        if (_fogOverlayMesh != null && _fogOverlayMaterial != null)
        {
            _fogOverlayMesh.Visible = overlayAlpha > 0.001f;
            _fogOverlayMaterial.SetShaderParameter(FogColorShaderParam, preset.FogLightColor);
            _fogOverlayMaterial.SetShaderParameter(MaxFogAlphaShaderParam, overlayAlpha);
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost == null)
        {
            return;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        ApplyAtmosphere(snapshot.Weather, snapshot.DawnLightLevel);
        SyncPlayerClearingUniforms();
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

    private void BindRuntimeWeatherMaterials()
    {
        _weatherMaterials.Clear();
        RegisterEmitterMaterial(_rainParticles);
        RegisterEmitterMaterial(_fogParticles);
        RegisterEmitterMaterial(_snowParticles);
        EnsureWeatherFogOverlay();
    }

    private void EnsureWeatherFogOverlay()
    {
        _fogOverlayMesh = GetNodeOrNull<MeshInstance3D>(WeatherFogOverlayNodeName);
        if (_fogOverlayMesh == null)
        {
            var shader = ResourceLoader.Load<Shader>(WeatherFogOverlayShaderPath);
            if (shader == null)
            {
                return;
            }

            _fogOverlayMaterial = new ShaderMaterial
            {
                Shader = shader,
                RenderPriority = -5,
            };

            _fogOverlayMesh = new MeshInstance3D
            {
                Name = WeatherFogOverlayNodeName,
                Mesh = new QuadMesh { Size = new Vector2(2.0f, 2.0f) },
                ExtraCullMargin = 16384.0f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = _fogOverlayMaterial,
                Visible = false,
            };
            AddChild(_fogOverlayMesh);
        }
        else
        {
            _fogOverlayMaterial = _fogOverlayMesh.MaterialOverride as ShaderMaterial;
        }

        if (_fogOverlayMaterial != null && !_weatherMaterials.Contains(_fogOverlayMaterial))
        {
            _weatherMaterials.Add(_fogOverlayMaterial);
        }
    }

    private void RegisterEmitterMaterial(GpuParticles3D emitter)
    {
        if (emitter == null)
        {
            return;
        }

        ShaderMaterial sourceMat = emitter.MaterialOverride as ShaderMaterial
            ?? (emitter.DrawPass1 as PrimitiveMesh)?.Material as ShaderMaterial;
        if (sourceMat == null)
        {
            return;
        }

        if (sourceMat.Duplicate() is ShaderMaterial runtimeMat)
        {
            emitter.MaterialOverride = runtimeMat;
            _weatherMaterials.Add(runtimeMat);
        }
        else
        {
            _weatherMaterials.Add(sourceMat);
        }
    }

    private void SyncPlayerClearingUniforms()
    {
        if (_weatherMaterials.Count == 0)
        {
            return;
        }

        var positions = ExtractLivingSoldierClearingPositions(_simulationHost?.CurrentSnapshot, MaxClearedSoldiers);
        int count = positions.Length;
        for (int i = 0; i < MaxClearedSoldiers; i++)
        {
            if (i < count)
            {
                var p = positions[i];
                _playerPositionsBuffer[i] = new Vector3(p.X, p.Y, p.Z);
            }
            else
            {
                _playerPositionsBuffer[i] = Vector3.Zero;
            }
        }

        ResolveClearingRadii(ClearInnerRadius, ClearOuterRadius, out float innerR, out float outerR);

        for (int i = 0; i < _weatherMaterials.Count; i++)
        {
            var mat = _weatherMaterials[i];
            mat.SetShaderParameter(PlayerCountShaderParam, count);
            mat.SetShaderParameter(PlayerPositionsShaderParam, _playerPositionsBuffer);
            mat.SetShaderParameter(ClearInnerRadiusShaderParam, innerR);
            mat.SetShaderParameter(ClearOuterRadiusShaderParam, outerR);
        }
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
}
