using StayBehind.Core;

namespace StayBehind.CoreBridge;

public sealed partial class OperationSessionCoordinator
{
    public OperationSnapshotDto ToggleSoldierCalibre(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierCalibre(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        if (slotIndex >= 0 && slotIndex < roster.Length)
        {
            _operationState = Interop.ToggleSoldierCalibre(roster[slotIndex].Id, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierPrimaryWeapon(string actorId, PrimaryWeaponKind weapon)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierPrimaryWeapon(actorId, weapon, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierPrimaryWeapon(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierPrimaryWeapon(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotPrimaryWeapon(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierPrimaryWeapon(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierSidearm(string actorId, bool equip)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierSidearm(actorId, equip, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierSidearm(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierSidearm(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSlotSidearm(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? ToggleSoldierSidearm(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierDagger(string actorId, bool equip)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierDagger(actorId, equip, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierDagger(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierDagger(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSlotDagger(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? ToggleSoldierDagger(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierEntryTool(string actorId, EntryToolKind tool)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierEntryTool(actorId, tool, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierEntryTool(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierEntryTool(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotEntryTool(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierEntryTool(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AdjustSoldierOrdnance(string actorId, LoadoutOrdnanceKind kind, int delta)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AdjustSoldierOrdnance(actorId, kind, delta, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierOrdnance(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierOrdnance(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotOrdnance(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierOrdnance(roster[slotIndex].Id)
            : CurrentSnapshot;
    }
}

public partial class OperationSession
{
    public OperationSnapshotDto ToggleSoldierCalibre(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierCalibre(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSoldierCalibre(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierPrimaryWeapon(string actorId, PrimaryWeaponKind weapon)
    {
        var snapshot = _coordinator.AssignSoldierPrimaryWeapon(actorId, weapon);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierPrimaryWeapon(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierPrimaryWeapon(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotPrimaryWeapon(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotPrimaryWeapon(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierSidearm(string actorId, bool equip)
    {
        var snapshot = _coordinator.AssignSoldierSidearm(actorId, equip);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierSidearm(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierSidearm(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSlotSidearm(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSlotSidearm(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierDagger(string actorId, bool equip)
    {
        var snapshot = _coordinator.AssignSoldierDagger(actorId, equip);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierDagger(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierDagger(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSlotDagger(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSlotDagger(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierEntryTool(string actorId, EntryToolKind tool)
    {
        var snapshot = _coordinator.AssignSoldierEntryTool(actorId, tool);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierEntryTool(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierEntryTool(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotEntryTool(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotEntryTool(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AdjustSoldierOrdnance(string actorId, LoadoutOrdnanceKind kind, int delta)
    {
        var snapshot = _coordinator.AdjustSoldierOrdnance(actorId, kind, delta);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierOrdnance(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierOrdnance(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotOrdnance(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotOrdnance(slotIndex);
        NotifyChanged();
        return snapshot;
    }
}
