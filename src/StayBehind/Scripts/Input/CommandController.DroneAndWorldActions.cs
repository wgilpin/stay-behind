using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public bool HandleToggleDroneControl()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
            return true;
        }

        if (string.IsNullOrEmpty(_selectedSoldierId) || !IsSoldierAlive(_selectedSoldierId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!snapshot.HasDrone ||
            snapshot.Drone.OperatorId != _selectedSoldierId ||
            snapshot.Drone.Battery <= 0.0f ||
            snapshot.Weather == WeatherCondition.Rain ||
            snapshot.Weather == WeatherCondition.Fog)
        {
            return false;
        }

        if (_isGrenadeTargetingMode)
        {
            SetGrenadeTargetingMode(false);
        }

        SetDroneControlMode(true);
        if (snapshot.Drone.FlightMode != DroneFlightMode.Piloted)
        {
            var initialTarget = new Vec3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            _simulationHost.EnqueueCommand(PlayerCommandDto.PilotDrone(_selectedSoldierId, initialTarget));
        }

        return true;
    }

    public bool HandleCycleWeather()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var current = _simulationHost.CurrentSnapshot.Weather;
        var next = current switch
        {
            WeatherCondition.Clear => WeatherCondition.Rain,
            WeatherCondition.Rain => WeatherCondition.Fog,
            WeatherCondition.Fog => WeatherCondition.Snow,
            _ => WeatherCondition.Clear
        };

        if ((next == WeatherCondition.Rain || next == WeatherCondition.Fog) && _isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.SetWeather(next));
        return true;
    }

    public bool HandleGroundDrone()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!snapshot.HasDrone || snapshot.Drone.FlightMode == DroneFlightMode.Grounded)
        {
            if (_isDroneControlMode)
            {
                SetDroneControlMode(false);
            }

            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.GroundDrone());
        return true;
    }

    private void SetDroneControlMode(bool enabled)
    {
        if (_isDroneControlMode == enabled)
        {
            return;
        }

        _isDroneControlMode = enabled;
        EmitSignal(SignalName.DroneControlModeChanged, _isDroneControlMode);
    }
}
