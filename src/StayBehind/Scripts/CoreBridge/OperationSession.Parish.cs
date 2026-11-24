using Godot;
using StayBehind.Core;

namespace StayBehind.CoreBridge;

public sealed partial class OperationSessionCoordinator
{
    public string[] ActiveFloodlightPois
    {
        get
        {
            var graph = Interop.GetSabotageGraphSnapshot(_operationState);
            return graph.ActiveFloodlightPois ?? System.Array.Empty<string>();
        }
    }

    public bool IsDieselLouvresOpen
    {
        get
        {
            var graph = Interop.GetSabotageGraphSnapshot(_operationState);
            var couplings = graph.ActiveCouplings;
            if (couplings == null)
            {
                return false;
            }

            for (int i = 0; i < couplings.Length; i++)
            {
                if (couplings[i] == SystemicCouplingKindDto.DieselLouvresOpen)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public SabotageGraphSnapshotDto GetSabotageGraphSnapshot()
    {
        return Interop.GetSabotageGraphSnapshot(_operationState);
    }

    public OperationSnapshotDto SetVhfLureArmed(bool armed)
    {
        return SetOperationState(Interop.SetVhfLureArmed(_operationState, armed));
    }
}

public partial class OperationSession
{
    public string[] ActiveFloodlightPois => _coordinator.ActiveFloodlightPois;
    public bool IsDieselLouvresOpen => _coordinator.IsDieselLouvresOpen;

    public SabotageGraphSnapshotDto GetSabotageGraphSnapshot() => _coordinator.GetSabotageGraphSnapshot();

    public OperationSnapshotDto SetVhfLureArmed(bool armed) => NotifySnapshot(_coordinator.SetVhfLureArmed(armed));

    public bool SetVhfLureArmedForTest(bool armed)
    {
        SetVhfLureArmed(armed);
        return _coordinator.GetSabotageGraphSnapshot().VhfLureArmedForNextSortie;
    }

    public Godot.Collections.Array<string> GetActiveFloodlightPoisForTest()
    {
        var result = new Godot.Collections.Array<string>();
        var pois = _coordinator.ActiveFloodlightPois;
        for (int i = 0; i < pois.Length; i++)
        {
            result.Add(pois[i]);
        }

        return result;
    }

    public bool IsDieselLouvresOpenForTest() => _coordinator.IsDieselLouvresOpen;

    public bool EquipArmouryThermiteForTest(string actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return false;
        }

        var snap = _coordinator.AdjustSoldierOrdnance(actorId, LoadoutOrdnanceKind.Thermite, 1);
        NotifyChanged();
        if (snap.Roster == null)
        {
            return false;
        }

        for (int i = 0; i < snap.Roster.Length; i++)
        {
            if (snap.Roster[i].Id == actorId)
            {
                return snap.Roster[i].Loadout.ThermiteCharges > 0;
            }
        }

        return false;
    }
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
        string feederPowerWorldId = "";
        string motorFuelWorldId = "";
        var accessWorldIds = new Godot.Collections.Array<string>();
        var openVectors = new Godot.Collections.Array<string>();
        var activeFloodlightPois = new Godot.Collections.Array<string>();

        if (graph.Nodes != null)
        {
            for (int i = 0; i < graph.Nodes.Length; i++)
            {
                var node = graph.Nodes[i];
                if (node.Id == "sys-heavy-fuel")
                {
                    heavyFuelWorldId = node.WorldNodeId ?? "";
                }
                else if (node.Id == "sys-feeder-power")
                {
                    feederPowerWorldId = node.WorldNodeId ?? "";
                }
                else if (node.Id == "sys-motor-fuel")
                {
                    motorFuelWorldId = node.WorldNodeId ?? "";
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

        if (graph.ActiveFloodlightPois != null)
        {
            for (int i = 0; i < graph.ActiveFloodlightPois.Length; i++)
            {
                activeFloodlightPois.Add(graph.ActiveFloodlightPois[i]);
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
            ["feeder_power_world_id"] = feederPowerWorldId,
            ["motor_fuel_world_id"] = motorFuelWorldId,
            ["access_world_ids"] = accessWorldIds,
            ["open_vector_ids"] = openVectors,
            ["active_floodlight_pois"] = activeFloodlightPois,
            ["is_diesel_louvres_open"] = _coordinator.IsDieselLouvresOpen,
            ["vhf_lure_available"] = graph.VhfLureAvailable,
            ["vhf_lure_armed"] = graph.VhfLureArmedForNextSortie,
            ["vhf_lure_consumed"] = graph.VhfLureConsumed,
        };
    }
}
