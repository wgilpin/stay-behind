using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

/// <summary>Two-click Claymore targeting: click 1 locks the position, click 2 aims the facing and dispatches.</summary>
public partial class CommandController
{
    public enum ClaymoreClickOutcome
    {
        Ignored = 0,
        PositionLocked = 1,
        Dispatched = 2,
    }

    private bool _hasClaymoreAimLock;
    private Vec3 _claymoreLockedPosition;
    private ImageTexture _claymoreAimCursorTexture;

    public bool HasClaymoreAimLock => _hasClaymoreAimLock;

    public Vec3 ClaymoreLockedPosition => _claymoreLockedPosition;

    private void ClearClaymoreAimLock()
    {
        _hasClaymoreAimLock = false;
        _claymoreLockedPosition = default;
    }

    /// <summary>Normalised XZ facing from the locked mine toward the aim click; falls back to away-from-soldier.</summary>
    public static Vec3 ResolveClaymoreAimFacing(Vec3 lockedPosition, Vec3 aimPoint, Vec3 soldierPosition)
    {
        if (TryNormaliseXz(aimPoint.X - lockedPosition.X, aimPoint.Z - lockedPosition.Z, out var facing) ||
            TryNormaliseXz(lockedPosition.X - soldierPosition.X, lockedPosition.Z - soldierPosition.Z, out facing))
        {
            return facing;
        }

        return new Vec3(0.0f, 0.0f, 1.0f);
    }

    private static bool TryNormaliseXz(float dx, float dz, out Vec3 unit)
    {
        float length = System.MathF.Sqrt(dx * dx + dz * dz);
        if (length < 1e-4f)
        {
            unit = default;
            return false;
        }

        unit = new Vec3(dx / length, 0.0f, dz / length);
        return true;
    }

    /// <summary>
    /// Pure two-click transition. Without a lock, an in-range click locks the position (no command);
    /// with a lock, any click dispatches emplacement with the locked position and aimed facing.
    /// </summary>
    public static ClaymoreClickOutcome ResolveClaymoreClick(
        OrdnanceTargetKind kind,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasLock,
        Vec3 lockedPosition,
        Vec3 clickPoint,
        out Vec3 nextLockedPosition,
        out PlayerCommandDto command)
    {
        nextLockedPosition = lockedPosition;
        command = default;
        if (!IsClaymoreTargetKind(kind))
        {
            return ClaymoreClickOutcome.Ignored;
        }

        if (!hasLock)
        {
            if (!TryResolveOrdnanceThrowCommand(kind, snapshot, selectedSoldierId, clickPoint, out _))
            {
                return ClaymoreClickOutcome.Ignored;
            }

            nextLockedPosition = new Vec3(clickPoint.X, 0.0f, clickPoint.Z);
            return ClaymoreClickOutcome.PositionLocked;
        }

        if (!TryResolveOrdnanceThrowCommand(kind, snapshot, selectedSoldierId, lockedPosition, out _))
        {
            return ClaymoreClickOutcome.Ignored;
        }

        var soldierPosition = default(Vec3);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == selectedSoldierId)
            {
                soldierPosition = snapshot.Soldiers[i].Position;
                break;
            }
        }

        var facing = ResolveClaymoreAimFacing(lockedPosition, clickPoint, soldierPosition);
        command = PlayerCommandDto.UseKitItemAt(
            selectedSoldierId,
            ClaymoreAim.encodeAimedKitKey(ResolveOrdnanceKitKey(kind), facing),
            new Vec3(lockedPosition.X, 0.0f, lockedPosition.Z));
        return ClaymoreClickOutcome.Dispatched;
    }

    /// <summary>Placement cursor for the position step; the aim cursor once a position is locked.</summary>
    public static GrenadeCursorState ResolveClaymoreStepCursorState(
        OrdnanceTargetKind kind,
        bool isTargetingMode,
        bool hasLock,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasHoverTarget,
        Vec3 hoverPoint)
    {
        if (hasLock && isTargetingMode && IsClaymoreTargetKind(kind) && HasAvailableOrdnance(kind, snapshot, selectedSoldierId))
        {
            return GrenadeCursorState.Aim;
        }

        return ResolveOrdnanceCursorState(kind, isTargetingMode, snapshot, selectedSoldierId, hasHoverTarget, hoverPoint);
    }

    private bool TryHandleClaymoreClick(SimulationSnapshotDto snapshot, Vec3 clickPoint)
    {
        var outcome = ResolveClaymoreClick(
            _ordnanceTargetKind,
            snapshot,
            _selectedSoldierId,
            _hasClaymoreAimLock,
            _claymoreLockedPosition,
            clickPoint,
            out var nextLocked,
            out var command);
        switch (outcome)
        {
            case ClaymoreClickOutcome.PositionLocked:
                _hasClaymoreAimLock = true;
                _claymoreLockedPosition = nextLocked;
                UpdateGrenadeCursor();
                EmitSignal(SignalName.GrenadeTargetingModeChanged, true);
                return true;
            case ClaymoreClickOutcome.Dispatched:
                _simulationHost.EnqueueCommand(command);
                SetGrenadeTargetingMode(false);
                return true;
            default:
                return false;
        }
    }

    public static byte[] BuildClaymoreAimCursorRgba32(out int size)
    {
        size = GrenadeCursorSize;
        var rgba = new byte[size * size * 4];
        const float centre = 15.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - centre;
                float dy = y - centre;
                float radius = System.MathF.Sqrt(dx * dx + dy * dy);
                bool ring = radius >= 9.0f && radius <= 11.0f;
                bool cross = (System.MathF.Abs(dx) <= 1.0f && radius <= 14.0f) || (System.MathF.Abs(dy) <= 1.0f && radius <= 14.0f);
                if (!ring && !cross)
                {
                    continue;
                }

                int idx = (y * size + x) * 4;
                rgba[idx] = 232;
                rgba[idx + 1] = 72;
                rgba[idx + 2] = 48;
                rgba[idx + 3] = 255;
            }
        }

        return rgba;
    }

    private ImageTexture GetOrCreateClaymoreAimCursorTexture()
    {
        if (_claymoreAimCursorTexture != null)
        {
            return _claymoreAimCursorTexture;
        }

        byte[] rgba = BuildClaymoreAimCursorRgba32(out int size);
        var image = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgba8, rgba);
        _claymoreAimCursorTexture = ImageTexture.CreateFromImage(image);
        return _claymoreAimCursorTexture;
    }
}
