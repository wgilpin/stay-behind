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

    public Godot.Collections.Dictionary GetSabotageGraphStateForTest()
    {
        var graph = Interop.GetSabotageGraphSnapshot(CurrentOperation);
        string heavyFuelWorldId = "";
        var accessWorldIds = new Godot.Collections.Array<string>();
        var openVectors = new Godot.Collections.Array<string>();

        if (graph.Nodes != null)
        {
            for (int i = 0; i < graph.Nodes.Length; i++)
            {
                var node = graph.Nodes[i];
                if (node.Id == "sys-heavy-fuel")
                {
                    heavyFuelWorldId = node.WorldNodeId ?? "";
                }
                else if (node.Kind == SabotageNodeKindDto.PhysicalAccess && !string.IsNullOrEmpty(node.WorldNodeId))
                {
                    accessWorldIds.Add(node.WorldNodeId);
                }
            }
        }

        if (graph.OpenVectorIds != null)
        {
            for (int i = 0; i < graph.OpenVectorIds.Length; i++)
            {
                openVectors.Add(graph.OpenVectorIds[i]);
            }
        }

        return new Godot.Collections.Dictionary
        {
            ["is_parish"] = graph.IsParishOperation,
            ["nights_elapsed"] = graph.NightsElapsed,
            ["nights_remaining"] = graph.NightsRemaining,
            ["is_headworks_vulnerable"] = graph.IsHeadworksVulnerable,
            ["is_headworks_destroyed"] = graph.IsHeadworksDestroyed,
            ["heavy_fuel_world_id"] = heavyFuelWorldId,
            ["access_world_ids"] = accessWorldIds,
            ["open_vector_ids"] = openVectors,
        };
    }
}
