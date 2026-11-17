using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class HideoutScreenController
{
    private readonly Button[] _primaryWeaponButtons = new Button[4];
    private readonly Button[] _sidearmButtons = new Button[4];
    private readonly Button[] _daggerButtons = new Button[4];
    private readonly Button[] _entryToolButtons = new Button[4];
    private readonly Button[] _ordnanceButtons = new Button[4];

    public OperationSnapshotDto CycleRosterPrimaryWeapon(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.CycleSlotPrimaryWeapon(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto ToggleRosterSidearm(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.ToggleSlotSidearm(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto ToggleRosterDagger(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.ToggleSlotDagger(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto CycleRosterEntryTool(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.CycleSlotEntryTool(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto CycleRosterOrdnance(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.CycleSlotOrdnance(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public static string FormatArmourySummaryText(ArmouryStock armoury)
    {
        return $"SUPP 5.56: {Math.Max(0, armoury.Suppressed556Rifles)} | "
            + $".22 LR: {Math.Max(0, armoury.Varmint22LrRifles)} ({Math.Max(0, armoury.Ammo22Lr)} RDS) | "
            + $"9MM: {Math.Max(0, armoury.Suppressed9mmPistols)} ({Math.Max(0, armoury.Ammo9mm)} RDS) | "
            + $"DAGGER: {Math.Max(0, armoury.FsDaggers)} | "
            + $"CUTTERS: {Math.Max(0, armoury.BoltCutters)} | PRY: {Math.Max(0, armoury.PryBars)}\n"
            + $"ORDNANCE POOL — SMOKE: {Math.Max(0, armoury.SmokeGrenades)} | "
            + $"PE8: {Math.Max(0, armoury.DelayPe8Charges)} | "
            + $"THERMITE: {Math.Max(0, armoury.ThermiteCharges)} | "
            + $"CLAYMORE: {Math.Max(0, armoury.ClaymoreMines)}";
    }

    public static string FormatPrimaryWeaponButtonText(PrimaryWeaponKind weapon)
    {
        return weapon switch
        {
            PrimaryWeaponKind.Suppressed556 => "SUPP 5.56",
            PrimaryWeaponKind.Suppressed22Lr => ".22 LR",
            PrimaryWeaponKind.Ru545 => "AK 5.45",
            _ => "M4 5.56"
        };
    }

    public static string FormatSidearmButtonText(bool hasSuppressed9mm)
    {
        return hasSuppressed9mm ? "9MM [ON]" : "9MM";
    }

    public static string FormatDaggerButtonText(bool hasFsDagger)
    {
        return hasFsDagger ? "DAGGER [ON]" : "DAGGER";
    }

    public static string FormatEntryToolButtonText(EntryToolKind tool)
    {
        return tool switch
        {
            EntryToolKind.BoltCutters => "CUTTERS",
            EntryToolKind.PryBar => "PRY BAR",
            _ => "NO TOOL"
        };
    }

    public static string FormatOrdnanceButtonText(SoldierLoadout loadout)
    {
        var parts = new List<string>();
        if (loadout.SmokeGrenades > 0)
        {
            parts.Add($"SMOKE x{loadout.SmokeGrenades}");
        }

        if (loadout.DelayPe8Charges > 0)
        {
            parts.Add($"PE8 x{loadout.DelayPe8Charges}");
        }

        if (loadout.ThermiteCharges > 0)
        {
            parts.Add($"THERM x{loadout.ThermiteCharges}");
        }

        if (loadout.ClaymoreMines > 0)
        {
            parts.Add($"CLAY x{loadout.ClaymoreMines}");
        }

        return parts.Count > 0 ? string.Join("+", parts) : "NO ORD";
    }

    public static bool CanCycleSoldierPrimaryWeapon(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (!IsLivingActiveSoldier(snapshot, soldier))
        {
            return false;
        }

        if (soldier.Loadout.PrimaryWeapon != PrimaryWeaponKind.Unsuppressed556)
        {
            return true;
        }

        return snapshot.Armoury.Suppressed556Rifles > 0
            || snapshot.Armoury.Varmint22LrRifles > 0
            || snapshot.AvailableRifles545 > 0;
    }

    public static bool CanToggleSoldierSidearm(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        return IsLivingActiveSoldier(snapshot, soldier)
            && (soldier.Loadout.HasSuppressed9mm || snapshot.Armoury.Suppressed9mmPistols > 0);
    }

    public static bool CanToggleSoldierDagger(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        return IsLivingActiveSoldier(snapshot, soldier)
            && (soldier.Loadout.HasFsDagger || snapshot.Armoury.FsDaggers > 0);
    }

    public static bool CanCycleSoldierEntryTool(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (!IsLivingActiveSoldier(snapshot, soldier))
        {
            return false;
        }

        return soldier.Loadout.EntryTool != EntryToolKind.None
            || snapshot.Armoury.BoltCutters > 0
            || snapshot.Armoury.PryBars > 0;
    }

    public static bool CanCycleSoldierOrdnance(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (!IsLivingActiveSoldier(snapshot, soldier))
        {
            return false;
        }

        if (Loadout.covertOrdnanceCount(soldier.Loadout) > 0)
        {
            return true;
        }

        return snapshot.Armoury.SmokeGrenades > 0
            || snapshot.Armoury.DelayPe8Charges > 0
            || snapshot.Armoury.ThermiteCharges > 0
            || snapshot.Armoury.ClaymoreMines > 0;
    }

    private static bool IsLivingActiveSoldier(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        return snapshot != null
            && snapshot.Outcome == OperationOutcomeKind.Active
            && !soldier.IsDead
            && soldier.Hp > 0;
    }

    private void BindLoadoutUiNodesAndSignals(Node rosterList)
    {
        for (int i = 0; i < 4; i++)
        {
            int slotIndex = i;
            _primaryWeaponButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/PrimaryWeaponButton{i}");
            if (_primaryWeaponButtons[i] != null)
            {
                _primaryWeaponButtons[i].Pressed += () => CycleRosterPrimaryWeapon(slotIndex);
            }

            _sidearmButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/SidearmButton{i}");
            if (_sidearmButtons[i] != null)
            {
                _sidearmButtons[i].Toggled += _ =>
                {
                    if (!_suppressToggleEvents)
                    {
                        ToggleRosterSidearm(slotIndex);
                    }
                };
            }

            _daggerButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/DaggerButton{i}");
            if (_daggerButtons[i] != null)
            {
                _daggerButtons[i].Toggled += _ =>
                {
                    if (!_suppressToggleEvents)
                    {
                        ToggleRosterDagger(slotIndex);
                    }
                };
            }

            _entryToolButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/EntryToolButton{i}");
            if (_entryToolButtons[i] != null)
            {
                _entryToolButtons[i].Pressed += () => CycleRosterEntryTool(slotIndex);
            }

            _ordnanceButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/OrdnanceButton{i}");
            if (_ordnanceButtons[i] != null)
            {
                _ordnanceButtons[i].Pressed += () => CycleRosterOrdnance(slotIndex);
            }
        }
    }

    private void ApplyLoadoutButtonStates(HideoutViewModel vm)
    {
        for (int i = 0; i < 4; i++)
        {
            ApplyCycleButtonState(_primaryWeaponButtons[i], i, vm.PrimaryWeaponButtonTexts, vm.PrimaryWeaponButtonEnabled);
            ApplyToggleButtonState(_sidearmButtons[i], i, vm.SidearmButtonTexts, vm.SidearmButtonChecked, vm.SidearmButtonEnabled);
            ApplyToggleButtonState(_daggerButtons[i], i, vm.DaggerButtonTexts, vm.DaggerButtonChecked, vm.DaggerButtonEnabled);
            ApplyCycleButtonState(_entryToolButtons[i], i, vm.EntryToolButtonTexts, vm.EntryToolButtonEnabled);
            ApplyCycleButtonState(_ordnanceButtons[i], i, vm.OrdnanceButtonTexts, vm.OrdnanceButtonEnabled);
        }
    }

    private static void ApplyCycleButtonState(Button btn, int index, string[] texts, bool[] enabled)
    {
        if (btn == null)
        {
            return;
        }

        if (index < texts.Length)
        {
            btn.Text = texts[index];
            btn.Disabled = index >= enabled.Length || !enabled[index];
            btn.Visible = true;
        }
        else
        {
            btn.Visible = false;
        }
    }

    private void ApplyToggleButtonState(Button btn, int index, string[] texts, bool[] checkedStates, bool[] enabled)
    {
        if (btn == null)
        {
            return;
        }

        if (index < texts.Length)
        {
            _suppressToggleEvents = true;
            try
            {
                btn.Text = texts[index];
                btn.ButtonPressed = index < checkedStates.Length && checkedStates[index];
                btn.Disabled = index >= enabled.Length || !enabled[index];
                btn.Visible = true;
            }
            finally
            {
                _suppressToggleEvents = false;
            }
        }
        else
        {
            btn.Visible = false;
        }
    }
}
