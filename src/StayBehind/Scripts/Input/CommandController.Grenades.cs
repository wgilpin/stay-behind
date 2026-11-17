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
    }

    public enum OrdnanceTargetKind
    {
        Frag = 0,
        Smoke = 1,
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
                return soldier.Hp > 0 && soldier.SmokeGrenades > 0;
            }
        }

        return false;
    }

    public static float ResolveOrdnanceThrowRangeMeters(OrdnanceTargetKind kind)
    {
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
                "smoke",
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
        if (!TryResolveOrdnanceThrowCommand(_ordnanceTargetKind, snapshot, _selectedSoldierId, targetPoint, out var command))
        {
            return false;
        }

        _simulationHost.EnqueueCommand(command);
        SetGrenadeTargetingMode(false);
        return true;
    }

    public static GrenadeCursorState ResolveGrenadeCursorState(
        bool isGrenadeTargetingMode,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasHoverTarget,
        Vec3 hoverPoint)
    {
        return ResolveOrdnanceCursorState(
            OrdnanceTargetKind.Frag,
            isGrenadeTargetingMode,
            snapshot,
            selectedSoldierId,
            hasHoverTarget,
            hoverPoint);
    }

    public static GrenadeCursorState ResolveOrdnanceCursorState(
        OrdnanceTargetKind kind,
        bool isGrenadeTargetingMode,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasHoverTarget,
        Vec3 hoverPoint)
    {
        if (!isGrenadeTargetingMode || !HasAvailableOrdnance(kind, snapshot, selectedSoldierId))
        {
            return GrenadeCursorState.Default;
        }

        return hasHoverTarget && TryResolveOrdnanceThrowCommand(kind, snapshot, selectedSoldierId, hoverPoint, out _)
            ? GrenadeCursorState.InRange
            : GrenadeCursorState.OutOfRange;
    }

    public static byte[] BuildGrenadeCursorRgba32(bool outOfRange, out int size)
    {
        size = GrenadeCursorSize;
        var rgba = new byte[size * size * 4];

        void SetPixel(int x, int y, byte r, byte g, byte b, byte a)
        {
            if ((uint)x >= (uint)GrenadeCursorSize || (uint)y >= (uint)GrenadeCursorSize)
            {
                return;
            }

            int idx = (y * GrenadeCursorSize + x) * 4;
            rgba[idx] = r;
            rgba[idx + 1] = g;
            rgba[idx + 2] = b;
            rgba[idx + 3] = a;
        }

        // Crisp 32x32 pineapple frag grenade silhouette centered around (15, 17).
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 15.0f) / 6.2f;
                float dy = (y - 17.5f) / 7.8f;
                float bodyDistSq = dx * dx + dy * dy;

                bool isBody = bodyDistSq <= 1.0f;
                bool isNeck = x >= 13 && x <= 17 && y >= 7 && y <= 10;
                bool isLever = x >= 17 && x <= 22 && y >= 7 && y <= 13 && (x - 17) <= (y - 6);
                bool isRing = (x - 12) * (x - 12) + (y - 6) * (y - 6) <= 9 &&
                              (x - 12) * (x - 12) + (y - 6) * (y - 6) >= 3;

                if (isBody || isNeck || isLever || isRing)
                {
                    bool isRim = (isBody && bodyDistSq > 0.72f) ||
                                 (isNeck && (x == 13 || x == 17 || y == 7)) ||
                                 isLever || isRing;
                    if (isRing)
                    {
                        SetPixel(x, y, 210, 214, 216, 255);
                    }
                    else if (isLever)
                    {
                        SetPixel(x, y, 64, 72, 56, 255);
                    }
                    else if (isNeck)
                    {
                        SetPixel(x, y, 92, 98, 76, 255);
                    }
                    else if (isRim)
                    {
                        SetPixel(x, y, 36, 46, 26, 255);
                    }
                    else
                    {
                        bool gridLine = (x % 3 == 0) || (y % 3 == 0);
                        bool highlight = dx < -0.15f && dy < -0.1f;
                        if (gridLine)
                        {
                            SetPixel(x, y, 52, 68, 36, 255);
                        }
                        else if (highlight)
                        {
                            SetPixel(x, y, 126, 152, 84, 255);
                        }
                        else
                        {
                            SetPixel(x, y, 86, 110, 56, 255);
                        }
                    }
                }
            }
        }

        if (outOfRange)
        {
            // Bold diagonal slash from (4, 4) to (27, 27) with dark contrast border.
            for (int y = 3; y <= 28; y++)
            {
                for (int x = 3; x <= 28; x++)
                {
                    int diff = System.Math.Abs(x - y);
                    if (diff <= 1)
                    {
                        SetPixel(x, y, 232, 48, 42, 255);
                    }
                    else if (diff == 2)
                    {
                        SetPixel(x, y, 40, 10, 10, 255);
                    }
                }
            }
        }

        return rgba;
    }

    private void SetGrenadeTargetingMode(bool enabled)
    {
        if (_isGrenadeTargetingMode == enabled)
        {
            return;
        }

        _isGrenadeTargetingMode = enabled;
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

        var desired = ResolveOrdnanceCursorState(
            _ordnanceTargetKind,
            _isGrenadeTargetingMode,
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
        var tex = desired == GrenadeCursorState.InRange
            ? GetOrCreateGrenadeCursorTexture(outOfRange: false)
            : GetOrCreateGrenadeCursorTexture(outOfRange: true);
        Input.SetCustomMouseCursor(tex, Input.CursorShape.Arrow, new Vector2(GrenadeCursorSize * 0.5f, GrenadeCursorSize * 0.5f));
    }

    private void ResetGrenadeCursor()
    {
        if (_appliedGrenadeCursorState == GrenadeCursorState.Default)
        {
            return;
        }

        _appliedGrenadeCursorState = GrenadeCursorState.Default;
        Input.SetCustomMouseCursor(null, Input.CursorShape.Arrow);
    }

    private ImageTexture GetOrCreateGrenadeCursorTexture(bool outOfRange)
    {
        ref ImageTexture slot = ref (outOfRange ? ref _grenadeOutOfRangeCursorTexture : ref _grenadeCursorTexture);
        if (slot != null)
        {
            return slot;
        }

        byte[] rgba = BuildGrenadeCursorRgba32(outOfRange, out int size);
        var image = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgba8, rgba);
        slot = ImageTexture.CreateFromImage(image);
        return slot;
    }
}
