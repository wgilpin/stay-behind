using Godot;
using StayBehind.Core;

namespace StayBehind.CoreBridge;

public partial class OperationSession
{
    public bool StartParishOperationForTest(int seed)
    {
        _coordinator.StartNewParishOperationWithSeed((uint)System.Math.Max(1, seed));
        NotifyChanged();
        return IsParishOperation;
    }

    public int SetHideoutCompromiseForTest(int compromise)
    {
        var snap = _coordinator.SetHideoutCompromiseForTest(compromise);
        NotifyChanged();
        return snap.HideoutCompromise;
    }

    public Godot.Collections.Dictionary GetParishStateForTest()
    {
        var snap = CurrentSnapshot;
        int living = 0;
        if (snap.Roster != null)
        {
            for (int i = 0; i < snap.Roster.Length; i++)
            {
                if (!snap.Roster[i].IsDead && snap.Roster[i].Hp > 0)
                {
                    living++;
                }
            }
        }

        int totalStockpiles =
            snap.Rations +
            snap.Fuel +
            snap.Meds +
            snap.DroneBatteries +
            snap.Ammo556 +
            snap.Ammo545 +
            snap.Rifles545 +
            snap.Grenades;
        int armouryCharges =
            snap.Armoury.DelayPe8Charges +
            snap.Armoury.ThermiteCharges +
            snap.Armoury.SmokeGrenades +
            snap.Armoury.ClaymoreMines;

        return new Godot.Collections.Dictionary
        {
            ["day"] = snap.Day,
            ["max_days"] = snap.MaxDays,
            ["is_parish"] = snap.IsParishOperation,
            ["is_active"] = IsOperationActive,
            ["outcome"] = (int)snap.Outcome,
            ["hideout_compromise"] = snap.HideoutCompromise,
            ["expected_qrf_seconds"] = snap.ExpectedQrfSeconds,
            ["garrison_reserve"] = snap.ParishStatus.GarrisonReserve,
            ["is_relay_sabotaged"] = snap.ParishStatus.IsRelaySabotaged,
            ["is_fuel_sabotaged"] = snap.ParishStatus.IsFuelSabotaged,
            ["is_hq_sabotaged"] = snap.ParishStatus.IsGarrisonHqSabotaged,
            ["is_ob_destroyed"] = snap.ParishStatus.IsObDestroyed,
            ["did_squad_escape_ob"] = snap.ParishStatus.DidSquadEscapeObDestruction,
            ["living_soldiers"] = living,
            ["total_stockpiles"] = totalStockpiles,
            ["armoury_charges"] = armouryCharges,
        };
    }
}
