using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

public enum ChunkAnchorKind
{
    Socket = 0,
    BaseEntranceZone = 1,
    SquadSpawn = 2,
    BivouacPatrolSpawn = 3,
    SweepPatrolSpawn = 4,
    ReinforcementSpawn = 5,
    Campfire = 6,
    QrfEntryAnchor = 7,
    RetreatExit = 8,
    LootAnchor = 9,
    CommsRelay = 10,
    PatrolWaypoint = 11,
    WireFenceBreach = 12,
    LockedDoorBreach = 13,
    ExteriorPe8Target = 14,
    InteriorThermiteTarget = 15,
}

/// <summary>
/// Marker3D anchor placed inside modular chunk scenes to declare sockets, spawns, zones, and tactical anchors.
/// </summary>
public partial class ChunkAnchorNode : Marker3D
{
    [Export]
    public ChunkAnchorKind Kind { get; set; } = ChunkAnchorKind.Socket;

    [Export]
    public string AnchorId { get; set; } = string.Empty;

    [Export]
    public Vector3 OutwardNormal { get; set; } = new Vector3(0.0f, 0.0f, -1.0f);

    [Export]
    public string SocketProfile { get; set; } = "flat_60m";

    [Export]
    public float ZoneRadius { get; set; } = 4.5f;

    [Export]
    public bool IsWoodland { get; set; }

    [Export]
    public string FixtureLabel { get; set; } = string.Empty;

    public static ChunkDescriptor ExtractChunkDescriptor(Node3D chunkRoot, string scenePath = "")
    {
        if (chunkRoot == null)
        {
            throw new ArgumentNullException(nameof(chunkRoot));
        }

        string chunkId = chunkRoot.HasMeta("chunk_id")
            ? chunkRoot.GetMeta("chunk_id").AsString()
            : chunkRoot.Name.ToString();

        Vector2 minXZ = chunkRoot.HasMeta("bounds_min")
            ? chunkRoot.GetMeta("bounds_min").AsVector2()
            : new Vector2(-30.0f, -30.0f);
        Vector2 maxXZ = chunkRoot.HasMeta("bounds_max")
            ? chunkRoot.GetMeta("bounds_max").AsVector2()
            : new Vector2(30.0f, 30.0f);

        var localBounds = new MapBounds(minXZ.X, maxXZ.X, minXZ.Y, maxXZ.Y);

        var sockets = new List<ChunkSocketDescriptor>();
        ChunkBaseEntranceDescriptor baseEntrance = null;
        var squadSpawns = new List<ChunkSoldierSpawnDescriptor>();
        var bivouacPatrols = new List<ChunkPatrolSpawnDescriptor>();
        var sweepPatrols = new List<ChunkPatrolSpawnDescriptor>();
        var reinforcementPatrols = new List<ChunkPatrolSpawnDescriptor>();
        Vec3? campfirePos = null;
        var qrfAnchors = new List<Vec3>();
        var retreatExits = new List<Vec3>();
        var lootAnchors = new List<ChunkLootAnchorDescriptor>();
        Vec3? commsRelayPos = null;
        var tacticalFixtures = new List<ChunkTacticalFixtureDescriptor>();

        var anchors = new List<ChunkAnchorNode>();
        CollectAnchorsRecursive(chunkRoot, anchors);

        Transform3D rootInv = chunkRoot.Transform.AffineInverse();
        if (chunkRoot.IsInsideTree())
        {
            rootInv = chunkRoot.GlobalTransform.AffineInverse();
        }

        foreach (ChunkAnchorNode anchor in anchors)
        {
            Vec3 localPos = GetChunkLocalPosition(chunkRoot, rootInv, anchor);
            string id = string.IsNullOrWhiteSpace(anchor.AnchorId) ? anchor.Name.ToString() : anchor.AnchorId;

            switch (anchor.Kind)
            {
                case ChunkAnchorKind.Socket:
                    Vector3 n = anchor.OutwardNormal;
                    sockets.Add(new ChunkSocketDescriptor(id, localPos, new Vec3(n.X, n.Y, n.Z), anchor.SocketProfile));
                    break;
                case ChunkAnchorKind.BaseEntranceZone:
                    baseEntrance = new ChunkBaseEntranceDescriptor(localPos, anchor.ZoneRadius, anchor.IsWoodland);
                    break;
                case ChunkAnchorKind.SquadSpawn:
                    squadSpawns.Add(new ChunkSoldierSpawnDescriptor(id, localPos));
                    break;
                case ChunkAnchorKind.BivouacPatrolSpawn:
                    bivouacPatrols.Add(new ChunkPatrolSpawnDescriptor(id, localPos, CollectWaypoints(chunkRoot, rootInv, anchor, localPos)));
                    break;
                case ChunkAnchorKind.SweepPatrolSpawn:
                    sweepPatrols.Add(new ChunkPatrolSpawnDescriptor(id, localPos, CollectWaypoints(chunkRoot, rootInv, anchor, localPos)));
                    break;
                case ChunkAnchorKind.ReinforcementSpawn:
                    reinforcementPatrols.Add(new ChunkPatrolSpawnDescriptor(id, localPos, CollectWaypoints(chunkRoot, rootInv, anchor, localPos)));
                    break;
                case ChunkAnchorKind.Campfire:
                    campfirePos = localPos;
                    break;
                case ChunkAnchorKind.QrfEntryAnchor:
                    qrfAnchors.Add(localPos);
                    break;
                case ChunkAnchorKind.RetreatExit:
                    retreatExits.Add(localPos);
                    break;
                case ChunkAnchorKind.LootAnchor:
                    lootAnchors.Add(new ChunkLootAnchorDescriptor(id, localPos));
                    break;
                case ChunkAnchorKind.CommsRelay:
                    commsRelayPos = localPos;
                    break;
                case ChunkAnchorKind.WireFenceBreach:
                    tacticalFixtures.Add(new ChunkTacticalFixtureDescriptor(
                        id,
                        TacticalFixtureKind.WireFenceBreach,
                        localPos,
                        anchor.FixtureLabel));
                    break;
                case ChunkAnchorKind.LockedDoorBreach:
                    tacticalFixtures.Add(new ChunkTacticalFixtureDescriptor(
                        id,
                        TacticalFixtureKind.LockedDoorBreach,
                        localPos,
                        anchor.FixtureLabel));
                    break;
                case ChunkAnchorKind.ExteriorPe8Target:
                    tacticalFixtures.Add(new ChunkTacticalFixtureDescriptor(
                        id,
                        TacticalFixtureKind.ExteriorPe8Target,
                        localPos,
                        anchor.FixtureLabel));
                    break;
                case ChunkAnchorKind.InteriorThermiteTarget:
                    tacticalFixtures.Add(new ChunkTacticalFixtureDescriptor(
                        id,
                        TacticalFixtureKind.InteriorThermiteTarget,
                        localPos,
                        anchor.FixtureLabel));
                    break;
            }
        }

        return new ChunkDescriptor(
            chunkId,
            localBounds,
            sockets,
            baseEntrance,
            squadSpawns,
            bivouacPatrols,
            sweepPatrols,
            reinforcementPatrols,
            campfirePos,
            qrfAnchors,
            retreatExits,
            lootAnchors,
            commsRelayPos,
            scenePath,
            tacticalFixtures);
    }

    private static Vec3[] CollectWaypoints(Node3D chunkRoot, Transform3D rootInv, ChunkAnchorNode patrolAnchor, Vec3 spawnPos)
    {
        var list = new List<Vec3>();
        foreach (Node child in patrolAnchor.GetChildren())
        {
            if (child is Marker3D marker)
            {
                list.Add(GetChunkLocalPosition(chunkRoot, rootInv, marker));
            }
        }

        if (list.Count == 0)
        {
            list.Add(spawnPos);
        }

        return list.ToArray();
    }

    private static Vec3 GetChunkLocalPosition(Node3D chunkRoot, Transform3D rootInv, Node3D node)
    {
        if (chunkRoot.IsInsideTree() && node.IsInsideTree())
        {
            Vector3 p = rootInv * node.GlobalPosition;
            return new Vec3(p.X, p.Y, p.Z);
        }

        Vector3 accum = node.Position;
        Node cur = node.GetParent();
        while (cur != null && cur != chunkRoot)
        {
            if (cur is Node3D n3)
            {
                accum = n3.Transform * accum;
            }
            cur = cur.GetParent();
        }

        return new Vec3(accum.X, accum.Y, accum.Z);
    }

    private static void CollectAnchorsRecursive(Node node, List<ChunkAnchorNode> results)
    {
        if (node is ChunkAnchorNode anchor && anchor.Kind != ChunkAnchorKind.PatrolWaypoint)
        {
            results.Add(anchor);
        }

        foreach (Node child in node.GetChildren())
        {
            CollectAnchorsRecursive(child, results);
        }
    }
}
