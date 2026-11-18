using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public enum GrenadeCursorState
    {
        Default = 0,
        InRange = 1,
        OutOfRange = 2,
        Aim = 3,
    }

    public enum OrdnanceTargetKind
    {
        Frag = 0,
        Smoke = 1,
        ClaymoreTripwire = 2,
        ClaymoreCommand = 3,
        Pe8 = 4,
        Thermite = 5,
    }

    private OrdnanceTargetKind _ordnanceTargetKind = OrdnanceTargetKind.Frag;

    private const int GrenadeCursorSize = 32;
    private GrenadeCursorState _appliedGrenadeCursorState = GrenadeCursorState.Default;
    private ImageTexture _grenadeCursorTexture;
    private ImageTexture _grenadeOutOfRangeCursorTexture;

    public bool IsGrenadeTargetingMode => _isGrenadeTargetingMode;
    public OrdnanceTargetKind ActiveOrdnanceTargetKind => _ordnanceTargetKind;
    public bool IsSmokeTargetingMode => _isGrenadeTargetingMode && _ordnanceTargetKind == OrdnanceTargetKind.Smoke;
    public GrenadeCursorState AppliedGrenadeCursorState => _appliedGrenadeCursorState;

    public override void _ExitTree()
    {
        ResetGrenadeCursor();
    }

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

    public static bool HasAvailableOrdnance(OrdnanceTargetKind kind, SimulationSnapshotDto snapshot, string actorId)
    {
        if (kind == OrdnanceTargetKind.Frag)
        {
            return HasAvailableGrenades(snapshot, actorId);
        }

        if (snapshot?.Soldiers == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == actorId)
            {
                return soldier.Hp > 0 && ResolveOrdnanceCarriedCount(kind, soldier) > 0;
            }
        }

        return false;
    }

    public static float ResolveOrdnanceThrowRangeMeters(OrdnanceTargetKind kind)
    {
        if (IsClaymoreTargetKind(kind))
        {
            return AmbushClaymores.EmplaceRangeMeters;
        }

        if (IsSabotageTargetKind(kind))
        {
            return Sabotage.PlantRangeMeters;
        }

        return kind == OrdnanceTargetKind.Smoke
            ? AmbushOrdnance.SmokeMaxThrowRangeMeters
            : Grenades.MaxThrowRangeMeters;
    }

    public static bool TryResolveOrdnanceThrowCommand(
        OrdnanceTargetKind kind,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        Vec3 targetPoint,
        out PlayerCommandDto command)
    {
        if (kind == OrdnanceTargetKind.Frag)
        {
            return TryResolveGrenadeThrowCommand(snapshot, selectedSoldierId, targetPoint, out command);
        }

        command = default;
        if (!HasAvailableOrdnance(kind, snapshot, selectedSoldierId))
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

            float dx = targetPoint.X - soldier.Position.X;
            float dz = targetPoint.Z - soldier.Position.Z;
            float range = ResolveOrdnanceThrowRangeMeters(kind);
            if (dx * dx + dz * dz > range * range + 1e-3f)
            {
                return false;
            }

            command = PlayerCommandDto.UseKitItemAt(
                selectedSoldierId,
                ResolveOrdnanceKitKey(kind),
                new Vec3(targetPoint.X, 0.0f, targetPoint.Z));
            return true;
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

    public bool HandleToggleGrenadeTargeting() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.Frag);

    public bool HandleUseKitSmoke() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.Smoke);

    private bool HandleToggleOrdnanceTargeting(OrdnanceTargetKind kind)
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (_isGrenadeTargetingMode && _ordnanceTargetKind == kind)
        {
            SetGrenadeTargetingMode(false);
            return true;
        }

        if (string.IsNullOrEmpty(_selectedSoldierId) || !IsSoldierAlive(_selectedSoldierId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!HasAvailableOrdnance(kind, snapshot, _selectedSoldierId))
        {
            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        bool wasTargeting = _isGrenadeTargetingMode;
        _ordnanceTargetKind = kind;
        ClearClaymoreAimLock();
        if (wasTargeting)
        {
            // Switching ordnance kind while aiming: stay in targeting mode, refresh cursor and HUD.
            UpdateGrenadeCursor();
            EmitSignal(SignalName.GrenadeTargetingModeChanged, true);
        }
        else
        {
            SetGrenadeTargetingMode(true);
        }

        return true;
    }

    private bool TryHandleGrenadeClick(Vector2 screenPosition, SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !HasAvailableOrdnance(_ordnanceTargetKind, snapshot, _selectedSoldierId))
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
        if (IsClaymoreTargetKind(_ordnanceTargetKind))
        {
            return TryHandleClaymoreClick(snapshot, targetPoint);
        }

        if (!TryResolveOrdnanceThrowCommand(_ordnanceTargetKind, snapshot, _selectedSoldierId, targetPoint, out var command))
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
        ClearClaymoreAimLock();
        if (!enabled)
        {
            _ordnanceTargetKind = OrdnanceTargetKind.Frag;
        }

        UpdateGrenadeCursor();
        EmitSignal(SignalName.GrenadeTargetingModeChanged, _isGrenadeTargetingMode);
    }

    private void SyncGrenadeTargetingState()
    {
        if (!_isGrenadeTargetingMode)
        {
            ResetGrenadeCursor();
            return;
        }

        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress ||
            string.IsNullOrEmpty(_selectedSoldierId) ||
            !HasAvailableOrdnance(_ordnanceTargetKind, _simulationHost.CurrentSnapshot, _selectedSoldierId))
        {
            SetGrenadeTargetingMode(false);
            return;
        }

        UpdateGrenadeCursor();
    }

    private void UpdateGrenadeCursor()
    {
        if (!_isGrenadeTargetingMode || _simulationHost == null)
        {
            ResetGrenadeCursor();
            return;
        }

        var viewport = GetViewport();
        bool hasHover = false;
        Vec3 hoverPoint = default;
        if (viewport != null && viewport.GetCamera3D() != null)
        {
            var hit = RaycastFromScreen(
                viewport.GetMousePosition(),
                TerrainCollisionLayer | ObstacleCollisionLayer | PatrolCollisionLayer,
                allowCutawayBuildingInteriorEntry: true);
            if (hit.Count > 0)
            {
                hasHover = true;
                var hitPos = hit["position"].AsVector3();
                hoverPoint = new Vec3(hitPos.X, 0.0f, hitPos.Z);
            }
        }

        var desired = ResolveClaymoreStepCursorState(
            _ordnanceTargetKind,
            _isGrenadeTargetingMode,
            _hasClaymoreAimLock,
            _simulationHost.CurrentSnapshot,
            _selectedSoldierId,
            hasHover,
            hoverPoint);

        if (desired == GrenadeCursorState.Default)
        {
            ResetGrenadeCursor();
            return;
        }

        if (desired == _appliedGrenadeCursorState)
        {
            return;
        }

        _appliedGrenadeCursorState = desired;
        var tex = desired == GrenadeCursorState.Aim
            ? GetOrCreateClaymoreAimCursorTexture()
            : GetOrCreateGrenadeCursorTexture(outOfRange: desired != GrenadeCursorState.InRange);
        Input.SetCustomMouseCursor(tex, Input.CursorShape.Arrow, new Vector2(GrenadeCursorSize * 0.5f, GrenadeCursorSize * 0.5f));
    }

}
