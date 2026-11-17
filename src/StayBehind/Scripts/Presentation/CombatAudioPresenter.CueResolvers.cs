using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

public partial class CombatAudioPresenter
{
    private static string ResolveBreachCueKey(string nodeId)
    {
        if (!string.IsNullOrEmpty(nodeId) &&
            (nodeId.Contains("door", StringComparison.OrdinalIgnoreCase) ||
             nodeId.Contains("pry", StringComparison.OrdinalIgnoreCase)))
        {
            return "sfx_breach_pry";
        }

        return "sfx_breach_wire";
    }

    public static Vec3 ResolveAllyRevivedSimPosition(SimulationSnapshotDto snapshot, SimEventDto ev)
    {
        if (snapshot?.Soldiers != null)
        {
            if (!string.IsNullOrEmpty(ev.TargetId) && TryFindSoldierPosition(snapshot.Soldiers, ev.TargetId, out Vec3 targetPos))
            {
                return targetPos;
            }

            if (!string.IsNullOrEmpty(ev.ActorId) && TryFindSoldierPosition(snapshot.Soldiers, ev.ActorId, out Vec3 actorPos))
            {
                return actorPos;
            }
        }

        return ev.Position;
    }

    private static bool HasActorDownedInTick(SimEventDto[] tickEvents, string actorId)
    {
        if (tickEvents == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < tickEvents.Length; i++)
        {
            if (tickEvents[i].Kind == SimEventKind.ActorDowned &&
                string.Equals(tickEvents[i].ActorId, actorId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindSoldier(SoldierSnapshotDto[] soldiers, string soldierId, out SoldierSnapshotDto soldier)
    {
        for (int i = 0; i < soldiers.Length; i++)
        {
            if (string.Equals(soldiers[i].Id, soldierId, StringComparison.Ordinal))
            {
                soldier = soldiers[i];
                return true;
            }
        }

        soldier = default;
        return false;
    }

    private static bool TryFindSoldierPosition(SoldierSnapshotDto[] soldiers, string soldierId, out Vec3 position)
    {
        if (TryFindSoldier(soldiers, soldierId, out var soldier))
        {
            position = soldier.Position;
            return true;
        }

        position = default;
        return false;
    }

    private static bool IsPatrolSpotted(SimulationSnapshotDto snapshot, string patrolId)
    {
        if (snapshot?.Patrol == null || string.IsNullOrEmpty(patrolId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (string.Equals(snapshot.Patrol[i].Id, patrolId, StringComparison.Ordinal))
            {
                return snapshot.Patrol[i].IsSpotted;
            }
        }

        return false;
    }

    private static string PickVocalVariant(string baseCueKey)
    {
        if (string.Equals(baseCueKey, "sfx_hit_grunt", StringComparison.Ordinal))
        {
            return GruntCueVariants[Rng.RandiRange(0, GruntCueVariants.Length - 1)];
        }

        if (string.Equals(baseCueKey, "sfx_downed_uk", StringComparison.Ordinal))
        {
            return DownedCueVariants[Rng.RandiRange(0, DownedCueVariants.Length - 1)];
        }

        return baseCueKey;
    }
}
