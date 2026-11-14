using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;

namespace StayBehind.Presentation;

/// <summary>
/// Presents the live airborne quadcopter SubViewport camera feed inside TacticalHud
/// and drives presentation-only range-, battery-, and weather-based static shader uniforms.
/// </summary>
public partial class DroneFeedPresenter : PanelContainer
{
    private const float BaselineStatic = 0.05f;
    private const float MaxRangeStaticContribution = 0.48f;
    private const float MaxBatteryStaticContribution = 0.36f;
    private const float MaxWeatherStaticContribution = 0.40f;

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../../SimulationHost");

    [Export]
    public NodePath SubViewportPath { get; set; } = new("MarginContainer/FeedStack/FeedFrame/DroneSubViewportContainer/DroneSubViewport");

    [Export]
    public NodePath DroneCameraPath { get; set; } = new("MarginContainer/FeedStack/FeedFrame/DroneSubViewportContainer/DroneSubViewport/DroneCamera3D");

    [Export]
    public NodePath StaticOverlayPath { get; set; } = new("MarginContainer/FeedStack/FeedFrame/StaticOverlay");

    [Export]
    public NodePath HeaderLabelPath { get; set; } = new("MarginContainer/FeedStack/FeedHeaderLabel");

    [Export]
    public NodePath TelemetryLabelPath { get; set; } = new("MarginContainer/FeedStack/FeedTelemetryLabel");

    private SimulationHost _simulationHost;
    private SubViewport _subViewport;
    private Camera3D _droneCamera;
    private ColorRect _staticOverlay;
    private ShaderMaterial _runtimeStaticMaterial;
    private Label _headerLabel;
    private Label _telemetryLabel;

    private float _currentStaticIntensity;
    private float _rangeRatio;
    private float _batteryLevel = 1.0f;
    private float _weatherFactor;
    private bool _isFeedActive;
    private bool _feedTextureBound;

    public float CurrentStaticIntensity => _currentStaticIntensity;
    public float RangeRatio => _rangeRatio;
    public float BatteryLevel => _batteryLevel;
    public float WeatherFactor => _weatherFactor;
    public bool IsFeedActive => _isFeedActive;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _subViewport = GetNodeOrNull<SubViewport>(SubViewportPath);
        _droneCamera = GetNodeOrNull<Camera3D>(DroneCameraPath);
        _staticOverlay = GetNodeOrNull<ColorRect>(StaticOverlayPath);
        _headerLabel = GetNodeOrNull<Label>(HeaderLabelPath);
        _telemetryLabel = GetNodeOrNull<Label>(TelemetryLabelPath);

        if (_staticOverlay?.Material is ShaderMaterial sharedMaterial)
        {
            _runtimeStaticMaterial = sharedMaterial.Duplicate() as ShaderMaterial;
            if (_runtimeStaticMaterial != null)
            {
                _staticOverlay.Material = _runtimeStaticMaterial;
            }
        }

        EnsureSubViewportWorld();

        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
        else
        {
            ApplySnapshot(null);
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
        }
    }

    public static bool IsDroneFeedAirborne(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasDrone || snapshot.Drone.Battery <= 0.0f)
        {
            return false;
        }

        var mode = snapshot.Drone.FlightMode;
        return mode == DroneFlightMode.Piloted || mode == DroneFlightMode.HoverLocked;
    }

    public static float ComputeHorizontalDistance(DroneSnapshotDto drone)
    {
        float dx = drone.Position.X - drone.OperatorPosition.X;
        float dz = drone.Position.Z - drone.OperatorPosition.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public static float ComputeRangeRatio(DroneSnapshotDto drone)
    {
        if (!drone.HasDrone || drone.MaxRange <= 0.001f)
        {
            return 0.0f;
        }

        float horizontalDistance = ComputeHorizontalDistance(drone);
        return Math.Clamp(horizontalDistance / drone.MaxRange, 0.0f, 1.0f);
    }

    public static float ComputeWeatherFactor(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Snow => 0.35f,
            WeatherCondition.Rain => 0.55f,
            WeatherCondition.Fog => 0.65f,
            _ => 0.0f
        };
    }

    public static float ComputeStaticIntensity(float rangeRatio, float batteryLevel, float weatherFactor)
    {
        float r = Math.Clamp(rangeRatio, 0.0f, 1.0f);
        float b = Math.Clamp(batteryLevel, 0.0f, 1.0f);
        float w = Math.Clamp(weatherFactor, 0.0f, 1.0f);

        float rangeTerm = MaxRangeStaticContribution * (0.65f * r * r + 0.35f * r);
        float lowBattery = 1.0f - b;
        float batteryTerm = MaxBatteryStaticContribution * (0.70f * lowBattery * lowBattery + 0.30f * lowBattery);
        float weatherTerm = MaxWeatherStaticContribution * w;

        return Math.Clamp(BaselineStatic + rangeTerm + batteryTerm + weatherTerm, 0.0f, 1.0f);
    }

    public void ApplySnapshot(SimulationSnapshotDto snapshot)
    {
        bool airborne = IsDroneFeedAirborne(snapshot);
        _isFeedActive = airborne;

        if (!airborne)
        {
            _rangeRatio = 0.0f;
            _batteryLevel = snapshot != null && snapshot.HasDrone
                ? Math.Clamp(snapshot.Drone.Battery, 0.0f, 1.0f)
                : 0.0f;
            _weatherFactor = snapshot != null
                ? ComputeWeatherFactor(snapshot.Weather)
                : 0.0f;
            _currentStaticIntensity = 0.0f;

            Visible = false;
            if (_subViewport != null)
            {
                _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            }

            UpdateShaderParameters();
            return;
        }

        var drone = snapshot.Drone;
        _rangeRatio = ComputeRangeRatio(drone);
        _batteryLevel = Math.Clamp(drone.Battery, 0.0f, 1.0f);
        _weatherFactor = ComputeWeatherFactor(snapshot.Weather);
        _currentStaticIntensity = ComputeStaticIntensity(_rangeRatio, _batteryLevel, _weatherFactor);

        EnsureSubViewportWorld();

        if (_droneCamera != null)
        {
            _droneCamera.GlobalPosition = new Vector3(
                drone.Position.X,
                SpatialSensorService.DroneAltitude,
                drone.Position.Z);
            _droneCamera.Current = true;
        }

        if (_subViewport != null)
        {
            _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible;
        }

        Visible = true;
        UpdateShaderParameters();
        UpdateLabels(drone, snapshot.Weather);
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    private void EnsureSubViewportWorld()
    {
        if (_subViewport != null && _subViewport.World3D == null)
        {
            _subViewport.World3D = GetViewport()?.FindWorld3D();
        }

        if (!_feedTextureBound && _runtimeStaticMaterial != null && _subViewport != null)
        {
            var feedTexture = _subViewport.GetTexture();
            if (feedTexture != null)
            {
                _runtimeStaticMaterial.SetShaderParameter("feed_texture", feedTexture);
                _feedTextureBound = true;
            }
        }

        if (_droneCamera != null && !_droneCamera.Current)
        {
            _droneCamera.Current = true;
        }
    }

    private void UpdateShaderParameters()
    {
        if (_runtimeStaticMaterial == null)
        {
            return;
        }

        _runtimeStaticMaterial.SetShaderParameter("static_intensity", _currentStaticIntensity);
        _runtimeStaticMaterial.SetShaderParameter("range_ratio", _rangeRatio);
        _runtimeStaticMaterial.SetShaderParameter("battery_level", _batteryLevel);
        _runtimeStaticMaterial.SetShaderParameter("weather_degradation", _weatherFactor);
    }

    private void UpdateLabels(DroneSnapshotDto drone, WeatherCondition weather)
    {
        if (_headerLabel != null)
        {
            string modeTag = drone.FlightMode == DroneFlightMode.HoverLocked ? "HOVER" : "PILOT";
            string weatherTag = weather == WeatherCondition.Snow ? " [SNOW]" : "";
            _headerLabel.Text = $"DRONE FEED [{modeTag}]{weatherTag}";
        }

        if (_telemetryLabel != null)
        {
            float distMeters = ComputeHorizontalDistance(drone);
            int batteryPct = Mathf.RoundToInt(_batteryLevel * 100.0f);
            int staticPct = Mathf.RoundToInt(_currentStaticIntensity * 100.0f);
            _telemetryLabel.Text = $"RNG {distMeters:0}m | BAT {batteryPct}% | STAT {staticPct}%";
        }
    }
}
