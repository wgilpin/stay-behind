using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public static PlayerCommandDto[] ResolveGroupRightClickCommands(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds,
        RightClickHitCandidate[] hitsAlongRay)
    {
        if (snapshot == null || hitsAlongRay == null || hitsAlongRay.Length == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var livingSelected = FilterSelectedLivingSoldiers(snapshot, selectedSoldierIds);
        if (livingSelected.Length == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        if (livingSelected.Length == 1)
        {
            return TryResolveRightClickCommand(snapshot, livingSelected[0].ActorId, hitsAlongRay, out var singleCmd)
                ? new[] { singleCmd }
                : Array.Empty<PlayerCommandDto>();
        }

        bool occludedByObstacle = false;
        for (int i = 0; i < hitsAlongRay.Length; i++)
        {
            var hit = hitsAlongRay[i];
            if ((hit.CollisionLayer & InteractablesCollisionLayer) != 0)
            {
                if (hit.HasBaseEntrance)
                {
                    if (!snapshot.HasBaseEntrance || !snapshot.CanExtract)
                    {
                        return Array.Empty<PlayerCommandDto>();
                    }

                    var ext = new PlayerCommandDto[livingSelected.Length];
                    for (int s = 0; s < livingSelected.Length; s++)
                    {
                        ext[s] = PlayerCommandDto.Extract(livingSelected[s].ActorId);
                    }

                    return ext;
                }

                if (hit.HasBergenCache)
                {
                    if (snapshot.HasBaseEntrance && snapshot.HasBergenCache)
                    {
                        string nearestId = FindNearestSelectedMember(livingSelected, snapshot.BergenCachePosition, out float distSq);
                        if (distSq <= Simulation.DefaultExtractionRadius * Simulation.DefaultExtractionRadius)
                        {
                            return new[] { PlayerCommandDto.RetrieveBergens(nearestId) };
                        }

                        return BuildGroupMoveCommands(livingSelected, snapshot.BergenCachePosition, snapshot.MapBounds);
                    }

                    if (!snapshot.HasBaseEntrance && snapshot.CanExtract)
                    {
                        var ext = new PlayerCommandDto[livingSelected.Length];
                        for (int s = 0; s < livingSelected.Length; s++)
                        {
                            ext[s] = PlayerCommandDto.Extract(livingSelected[s].ActorId);
                        }

                        return ext;
                    }

                    return Array.Empty<PlayerCommandDto>();
                }

                if (hit.HasLootNodeId)
                {
                    var nodePos = ResolveInteractNodePosition(snapshot, hit.LootNodeId, hit.GroundPoint);
                    string bestId = FindNearestEligibleInteractor(snapshot, livingSelected, hit.LootNodeId, nodePos);
                    if (!string.IsNullOrEmpty(bestId))
                    {
                        return new[] { PlayerCommandDto.Interact(bestId, hit.LootNodeId) };
                    }

                    continue;
                }

                if (occludedByObstacle)
                {
                    continue;
                }

                return Array.Empty<PlayerCommandDto>();
            }

            if ((hit.CollisionLayer & SoldierCollisionLayer) != 0)
            {
                if (!string.IsNullOrEmpty(hit.ActorId) &&
                    IsSoldierDowned(snapshot, hit.ActorId) &&
                    snapshot.FirstAidKits > 0)
                {
                    var downedPos = ResolveSoldierPosition(snapshot, hit.ActorId, hit.GroundPoint);
                    string rescuerId = FindNearestSelectedRescuer(livingSelected, hit.ActorId, downedPos);
                    if (!string.IsNullOrEmpty(rescuerId))
                    {
                        return new[] { PlayerCommandDto.Revive(rescuerId, hit.ActorId) };
                    }
                }

                if (occludedByObstacle)
                {
                    continue;
                }

                return Array.Empty<PlayerCommandDto>();
            }

            if ((hit.CollisionLayer & PatrolCollisionLayer) != 0)
            {
                if (!string.IsNullOrEmpty(hit.ActorId) && IsSpottedLivingPatrol(snapshot, hit.ActorId))
                {
                    var attacks = new PlayerCommandDto[livingSelected.Length];
                    for (int s = 0; s < livingSelected.Length; s++)
                    {
                        attacks[s] = PlayerCommandDto.Attack(livingSelected[s].ActorId, hit.ActorId);
                    }

                    return attacks;
                }

                if (occludedByObstacle)
                {
                    continue;
                }

                return Array.Empty<PlayerCommandDto>();
            }

            if ((hit.CollisionLayer & ObstacleCollisionLayer) != 0)
            {
                occludedByObstacle = true;
                continue;
            }

            if (occludedByObstacle || (hit.CollisionLayer & TerrainCollisionLayer) == 0)
            {
                return Array.Empty<PlayerCommandDto>();
            }

            return BuildGroupMoveCommands(
                livingSelected,
                new Vec3(hit.GroundPoint.X, 0.0f, hit.GroundPoint.Z),
                snapshot.MapBounds);
        }

        return Array.Empty<PlayerCommandDto>();
    }

    private bool HandleGroupRightClickWorld(Vector2 screenPosition, SimulationSnapshotDto snapshot)
    {
        var exclude = new Godot.Collections.Array<Rid>();
        var candidates = new List<RightClickHitCandidate>(MaxClickRaycastPasses);
        bool occludedByObstacle = false;
        for (int pass = 0; pass < MaxClickRaycastPasses; pass++)
        {
            var hit = RaycastFromScreen(
                screenPosition,
                RightClickCollisionMask,
                allowCutawayBuildingInteriorEntry: !occludedByObstacle,
                additionalExclude: exclude);

            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                colliderVariant.AsGodotObject() is not CollisionObject3D collider)
            {
                break;
            }

            var hitPos = hit["position"].AsVector3();
            var destination = (collider.CollisionLayer & TerrainCollisionLayer) != 0
                ? ProjectOntoNavMesh(hitPos)
                : hitPos;
            bool hasBergenCache =
                (collider.CollisionLayer & InteractablesCollisionLayer) != 0 &&
                collider.HasMeta("bergen_cache") &&
                collider.GetMeta("bergen_cache").AsBool();
            bool hasBaseEntrance =
                (collider.CollisionLayer & InteractablesCollisionLayer) != 0 &&
                collider.HasMeta("base_entrance") &&
                collider.GetMeta("base_entrance").AsBool();
            bool hasLootNodeId = collider.HasMeta("loot_node_id");
            string lootNodeId = hasLootNodeId ? collider.GetMeta("loot_node_id").AsString() : null;
            string actorId = (collider.CollisionLayer & (SoldierCollisionLayer | PatrolCollisionLayer)) != 0
                ? ExtractActorId(collider)
                : null;

            candidates.Add(new RightClickHitCandidate(
                collider.CollisionLayer,
                hasBergenCache: hasBergenCache,
                hasLootNodeId: hasLootNodeId,
                lootNodeId: lootNodeId,
                actorId: actorId,
                groundPoint: new Vec3(destination.X, 0.0f, destination.Z),
                hasBaseEntrance: hasBaseEntrance));

            if ((collider.CollisionLayer & ObstacleCollisionLayer) != 0)
            {
                occludedByObstacle = true;
            }
            else if ((collider.CollisionLayer & TerrainCollisionLayer) != 0)
            {
                break;
            }

            exclude.Add(collider.GetRid());
        }

        var commands = ResolveGroupRightClickCommands(snapshot, _selectedSoldierIds, candidates.ToArray());
        if (commands.Length == 0)
        {
            return false;
        }

        if (IsBaseEntranceExtractBatch(snapshot, commands) && ShouldPromptScrubSortie(snapshot))
        {
            SetScrubSortiePromptOpen(true);
            return true;
        }

        for (int i = 0; i < commands.Length; i++)
        {
            var cmd = commands[i];
            if (cmd.Kind == PlayerCommandKind.MoveSoldier)
            {
                var projected = ProjectOntoNavMesh(new Vector3(cmd.Destination.X, 0.0f, cmd.Destination.Z));
                cmd = PlayerCommandDto.Move(cmd.ActorId, new Vec3(projected.X, 0.0f, projected.Z));
            }

            _simulationHost.EnqueueCommand(cmd);
        }

        return true;
    }

    private static PlayerCommandDto[] BuildGroupMoveCommands(
        GroupMemberOrigin[] livingSelected,
        Vec3 groundPoint,
        MapBounds bounds)
    {
        var slots = SquadFormation.computeGroupMoveDestinations(livingSelected, groundPoint, bounds);
        var commands = new PlayerCommandDto[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            commands[i] = PlayerCommandDto.Move(slots[i].ActorId, slots[i].Destination);
        }

        return commands;
    }

    private static string FindNearestSelectedMember(GroupMemberOrigin[] members, Vec3 target, out float bestDistSq)
    {
        bestDistSq = float.MaxValue;
        string bestId = null;
        for (int i = 0; i < members.Length; i++)
        {
            float dx = members[i].Position.X - target.X;
            float dz = members[i].Position.Z - target.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestId = members[i].ActorId;
            }
        }

        return bestId;
    }

    private static string FindNearestSelectedRescuer(GroupMemberOrigin[] members, string downedId, Vec3 downedPos)
    {
        float bestDistSq = float.MaxValue;
        string bestId = null;
        for (int i = 0; i < members.Length; i++)
        {
            if (string.Equals(members[i].ActorId, downedId, StringComparison.Ordinal))
            {
                continue;
            }

            float dx = members[i].Position.X - downedPos.X;
            float dz = members[i].Position.Z - downedPos.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestId = members[i].ActorId;
            }
        }

        return bestId;
    }

    private static string FindNearestEligibleInteractor(
        SimulationSnapshotDto snapshot,
        GroupMemberOrigin[] members,
        string nodeId,
        Vec3 nodePos)
    {
        float bestDistSq = float.MaxValue;
        string bestId = null;
        for (int i = 0; i < members.Length; i++)
        {
            if (!CanSoldierInteractWithNode(snapshot, members[i].ActorId, nodeId))
            {
                continue;
            }

            float dx = members[i].Position.X - nodePos.X;
            float dz = members[i].Position.Z - nodePos.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestId = members[i].ActorId;
            }
        }

        return bestId;
    }

    private static Vec3 ResolveSoldierPosition(SimulationSnapshotDto snapshot, string actorId, Vec3 fallback)
    {
        if (snapshot?.Soldiers != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                if (snapshot.Soldiers[i].Id == actorId)
                {
                    return snapshot.Soldiers[i].Position;
                }
            }
        }

        return fallback;
    }

    private static Vec3 ResolveInteractNodePosition(SimulationSnapshotDto snapshot, string nodeId, Vec3 fallback)
    {
        if (snapshot?.LootNodes != null)
        {
            for (int i = 0; i < snapshot.LootNodes.Length; i++)
            {
                if (snapshot.LootNodes[i].Id == nodeId)
                {
                    return snapshot.LootNodes[i].Position;
                }
            }
        }

        if (snapshot?.TacticalFixtures != null)
        {
            for (int i = 0; i < snapshot.TacticalFixtures.Length; i++)
            {
                if (snapshot.TacticalFixtures[i].Id == nodeId)
                {
                    return snapshot.TacticalFixtures[i].Position;
                }
            }
        }

        return fallback;
    }
}
