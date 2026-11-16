using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public bool IsGrenadeTargetingMode => _isGrenadeTargetingMode;

    public static bool HasAvailableGrenades(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot?.Soldiers == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == actorId)
            {
                return soldier.Hp > 0 && soldier.Grenades > 0;
            }
        }

        return false;
    }

    public static bool TryResolveGrenadeThrowCommand(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        Vec3 targetPoint,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot?.Soldiers == null || string.IsNullOrEmpty(selectedSoldierId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id != selectedSoldierId)
            {
                continue;
            }

            if (soldier.Hp <= 0 || soldier.Grenades <= 0)
            {
                return false;
            }

            float dx = targetPoint.X - soldier.Position.X;
            float dz = targetPoint.Z - soldier.Position.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq > Grenades.MaxThrowRangeMeters * Grenades.MaxThrowRangeMeters + 1e-3f)
            {
                return false;
            }

            command = PlayerCommandDto.ThrowGrenade(
                selectedSoldierId,
                new Vec3(targetPoint.X, 0.0f, targetPoint.Z));
            return true;
        }

        return false;
    }

    public bool HandleToggleGrenadeTargeting()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (_isGrenadeTargetingMode)
        {
            SetGrenadeTargetingMode(false);
            return true;
        }

        if (string.IsNullOrEmpty(_selectedSoldierId) || !IsSoldierAlive(_selectedSoldierId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!HasAvailableGrenades(snapshot, _selectedSoldierId))
        {
            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        SetGrenadeTargetingMode(true);
        return true;
    }

    private bool TryHandleGrenadeRightClick(Vector2 screenPosition, SimulationSnapshotDto snapshot)
    {
        if (!HasAvailableGrenades(snapshot, _selectedSoldierId))
        {
            SetGrenadeTargetingMode(false);
            return false;
        }

        var hit = RaycastFromScreen(
            screenPosition,
            TerrainCollisionLayer | ObstacleCollisionLayer | PatrolCollisionLayer,
            allowCutawayBuildingInteriorEntry: true);
        if (hit.Count == 0)
        {
            return false;
        }

        var hitPos = hit["position"].AsVector3();
        var targetPoint = new Vec3(hitPos.X, 0.0f, hitPos.Z);
        if (!TryResolveGrenadeThrowCommand(snapshot, _selectedSoldierId, targetPoint, out var command))
        {
            return false;
        }

        _simulationHost.EnqueueCommand(command);
        SetGrenadeTargetingMode(false);
        return true;
    }

    private void SetGrenadeTargetingMode(bool enabled)
    {
        if (_isGrenadeTargetingMode == enabled)
        {
            return;
        }

        _isGrenadeTargetingMode = enabled;
        EmitSignal(SignalName.GrenadeTargetingModeChanged, _isGrenadeTargetingMode);
    }

    private void SyncGrenadeTargetingState()
    {
        if (!_isGrenadeTargetingMode)
        {
            return;
        }

        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress ||
            string.IsNullOrEmpty(_selectedSoldierId) ||
            !HasAvailableGrenades(_simulationHost.CurrentSnapshot, _selectedSoldierId))
        {
            SetGrenadeTargetingMode(false);
        }
    }
}
