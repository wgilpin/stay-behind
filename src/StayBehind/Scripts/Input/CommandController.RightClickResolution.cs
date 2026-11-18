using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public enum RightClickStepOutcome
    {
        Reject = 0,
        IssueCommand = 1,
        FallThrough = 2
    }

    public readonly struct RightClickHitCandidate
    {
        public RightClickHitCandidate(
            uint collisionLayer,
            bool hasBergenCache,
            bool hasLootNodeId,
            string lootNodeId,
            string actorId,
            Vec3 groundPoint)
            : this(collisionLayer, hasBergenCache, hasLootNodeId, lootNodeId, actorId, groundPoint, hasBaseEntrance: false)
        {
        }

        public RightClickHitCandidate(
            uint collisionLayer,
            bool hasBergenCache,
            bool hasLootNodeId,
            string lootNodeId,
            string actorId,
            Vec3 groundPoint,
            bool hasBaseEntrance)
        {
            CollisionLayer = collisionLayer;
            HasBergenCache = hasBergenCache;
            HasLootNodeId = hasLootNodeId;
            LootNodeId = lootNodeId;
            ActorId = actorId;
            GroundPoint = groundPoint;
            HasBaseEntrance = hasBaseEntrance;
        }

        public uint CollisionLayer { get; }
        public bool HasBergenCache { get; }
        public bool HasLootNodeId { get; }
        public string LootNodeId { get; }
        public string ActorId { get; }
        public Vec3 GroundPoint { get; }
        public bool HasBaseEntrance { get; }
    }

    private bool TryHandleDroneRightClick(Vector2 screenPosition, SimulationSnapshotDto snapshot)
    {
        if (!snapshot.HasDrone ||
            snapshot.Drone.OperatorId != _selectedSoldierId ||
            snapshot.Drone.Battery <= 0.0f)
        {
            SetDroneControlMode(false);
            return false;
        }

        var droneHit = RaycastFromScreen(
            screenPosition,
            TerrainCollisionLayer | ObstacleCollisionLayer);
        if (droneHit.Count == 0)
        {
            return false;
        }

        var targetPos = droneHit["position"].AsVector3();
        _simulationHost.EnqueueCommand(
            PlayerCommandDto.PilotDrone(
                _selectedSoldierId,
                new Vec3(targetPos.X, 0.0f, targetPos.Z)));
        return true;
    }

    public static RightClickStepOutcome ResolveRightClickHit(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate hit,
        out PlayerCommandDto command)
    {
        bool occludedByObstacle = false;
        return ResolveRightClickStep(
            snapshot,
            selectedSoldierId,
            hit,
            allowObstacleFallthrough: false,
            ref occludedByObstacle,
            out command);
    }

    private static RightClickStepOutcome ResolveRightClickStep(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate hit,
        bool allowObstacleFallthrough,
        ref bool occludedByObstacle,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot == null || string.IsNullOrEmpty(selectedSoldierId))
        {
            return RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & InteractablesCollisionLayer) != 0)
        {
            if (hit.HasBaseEntrance)
            {
                return TryResolveBaseEntranceRightClick(snapshot, selectedSoldierId, out command)
                    ? RightClickStepOutcome.IssueCommand
                    : RightClickStepOutcome.Reject;
            }

            if (hit.HasBergenCache)
            {
                if (snapshot.HasBaseEntrance)
                {
                    return TryResolveBergenCacheRightClick(snapshot, selectedSoldierId, out command)
                        ? RightClickStepOutcome.IssueCommand
                        : RightClickStepOutcome.Reject;
                }

                if (snapshot.CanExtract)
                {
                    command = PlayerCommandDto.Extract(selectedSoldierId);
                    return RightClickStepOutcome.IssueCommand;
                }

                return RightClickStepOutcome.Reject;
            }

            if (hit.HasLootNodeId)
            {
                return TryResolveLootNodeRightClick(snapshot, selectedSoldierId, hit.LootNodeId, out command)
                    ? RightClickStepOutcome.IssueCommand
                    : RightClickStepOutcome.FallThrough;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & SoldierCollisionLayer) != 0)
        {
            if (!string.IsNullOrEmpty(hit.ActorId) &&
                hit.ActorId != selectedSoldierId &&
                IsSoldierDowned(snapshot, hit.ActorId) &&
                snapshot.FirstAidKits > 0)
            {
                command = PlayerCommandDto.Revive(selectedSoldierId, hit.ActorId);
                return RightClickStepOutcome.IssueCommand;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & PatrolCollisionLayer) != 0)
        {
            if (!string.IsNullOrEmpty(hit.ActorId) &&
                IsSpottedLivingPatrol(snapshot, hit.ActorId))
            {
                command = PlayerCommandDto.Attack(selectedSoldierId, hit.ActorId);
                return RightClickStepOutcome.IssueCommand;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & ObstacleCollisionLayer) != 0)
        {
            if (!allowObstacleFallthrough)
            {
                return RightClickStepOutcome.Reject;
            }

            occludedByObstacle = true;
            return RightClickStepOutcome.FallThrough;
        }

        if (occludedByObstacle || (hit.CollisionLayer & TerrainCollisionLayer) == 0)
        {
            return RightClickStepOutcome.Reject;
        }

        command = PlayerCommandDto.Move(
            selectedSoldierId,
            new Vec3(hit.GroundPoint.X, 0.0f, hit.GroundPoint.Z));
        return RightClickStepOutcome.IssueCommand;
    }

    public static bool TryResolveRightClickCommand(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate[] hitsAlongRay,
        out PlayerCommandDto command)
    {
        command = default;
        if (hitsAlongRay == null || string.IsNullOrEmpty(selectedSoldierId))
        {
            return false;
        }

        bool occludedByObstacle = false;
        for (int i = 0; i < hitsAlongRay.Length; i++)
        {
            var outcome = ResolveRightClickStep(
                snapshot,
                selectedSoldierId,
                hitsAlongRay[i],
                allowObstacleFallthrough: true,
                ref occludedByObstacle,
                out command);
            if (outcome == RightClickStepOutcome.IssueCommand)
            {
                return true;
            }

            if (outcome == RightClickStepOutcome.Reject)
            {
                return false;
            }
        }

        return false;
    }

    public static bool CanInteractWithLootNode(SimulationSnapshotDto snapshot, string lootNodeId)
    {
        if (snapshot == null || string.IsNullOrEmpty(lootNodeId))
        {
            return false;
        }

        var nodes = snapshot.LootNodes;
        if (nodes == null)
        {
            return false;
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id == lootNodeId)
            {
                if (nodes[i].Kind == LootNodeKind.CommsRelay)
                {
                    return false; // PE8/thermite kit items plant sabotage; Interact no longer rigs the relay.
                }

                return nodes[i].Contents != null && nodes[i].Contents.Length > 0;
            }
        }

        return false;
    }

    public static bool CanSoldierInteractWithNode(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        string nodeId)
    {
        if (snapshot == null || string.IsNullOrEmpty(nodeId))
        {
            return false;
        }

        if (CanInteractWithLootNode(snapshot, nodeId))
        {
            return true;
        }

        if (string.IsNullOrEmpty(selectedSoldierId) || snapshot.TacticalFixtures == null || snapshot.Soldiers == null)
        {
            return false;
        }

        TacticalFixtureSnapshotDto? matchedFixture = null;
        for (int i = 0; i < snapshot.TacticalFixtures.Length; i++)
        {
            if (snapshot.TacticalFixtures[i].Id == nodeId)
            {
                matchedFixture = snapshot.TacticalFixtures[i];
                break;
            }
        }

        if (!matchedFixture.HasValue ||
            !matchedFixture.Value.IsLocked ||
            matchedFixture.Value.State != TacticalFixtureStateKind.Locked ||
            matchedFixture.Value.RequiredTool == EntryToolKind.None)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == selectedSoldierId)
            {
                return soldier.Hp > 0 &&
                       !soldier.IsPinned &&
                       soldier.EntryTool == matchedFixture.Value.RequiredTool;
            }
        }

        return false;
    }
}
