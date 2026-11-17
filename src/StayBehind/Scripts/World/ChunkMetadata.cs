using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.World;

public enum ChunkSocketDirection
{
    North = 0,
    East = 1,
    South = 2,
    West = 3,
}

/// <summary>
/// Describes a flat-collar connection socket on a chunk boundary.
/// </summary>
public sealed class ChunkSocketDescriptor
{
    public ChunkSocketDescriptor(
        string name,
        Vec3 localPosition,
        Vec3 localOutwardNormal,
        string profile = "default")
    {
        Name = name ?? string.Empty;
        LocalPosition = localPosition;
        LocalOutwardNormal = localOutwardNormal;
        Profile = string.IsNullOrWhiteSpace(profile) ? "default" : profile;
    }

    public string Name { get; }
    public Vec3 LocalPosition { get; }
    public Vec3 LocalOutwardNormal { get; }
    public string Profile { get; }
}

/// <summary>
/// Chunk-local descriptor for a base entrance extraction zone.
/// </summary>
public sealed class ChunkBaseEntranceDescriptor
{
    public ChunkBaseEntranceDescriptor(Vec3 localCenter, float radius, bool isWoodland)
    {
        LocalCenter = localCenter;
        Radius = radius;
        IsWoodland = isWoodland;
    }

    public Vec3 LocalCenter { get; }
    public float Radius { get; }
    public bool IsWoodland { get; }
}

public sealed class ChunkSoldierSpawnDescriptor
{
    public ChunkSoldierSpawnDescriptor(string id, Vec3 localPosition)
    {
        Id = id ?? string.Empty;
        LocalPosition = localPosition;
    }

    public string Id { get; }
    public Vec3 LocalPosition { get; }
}

public sealed class ChunkPatrolSpawnDescriptor
{
    public ChunkPatrolSpawnDescriptor(string id, Vec3 localPosition, IReadOnlyList<Vec3> localWaypoints = null)
    {
        Id = id ?? string.Empty;
        LocalPosition = localPosition;
        LocalWaypoints = localWaypoints ?? Array.Empty<Vec3>();
    }

    public string Id { get; }
    public Vec3 LocalPosition { get; }
    public IReadOnlyList<Vec3> LocalWaypoints { get; }
}

public sealed class ChunkLootAnchorDescriptor
{
    public ChunkLootAnchorDescriptor(string nodeId, Vec3 localPosition)
    {
        NodeId = nodeId ?? string.Empty;
        LocalPosition = localPosition;
    }

    public string NodeId { get; }
    public Vec3 LocalPosition { get; }
}

public sealed class ChunkTacticalFixtureDescriptor
{
    public ChunkTacticalFixtureDescriptor(
        string nodeId,
        TacticalFixtureKind kind,
        Vec3 localPosition,
        string label = "")
    {
        NodeId = nodeId ?? string.Empty;
        Kind = kind;
        LocalPosition = localPosition;
        Label = label ?? string.Empty;
    }

    public string NodeId { get; }
    public TacticalFixtureKind Kind { get; }
    public Vec3 LocalPosition { get; }
    public string Label { get; }
}

/// <summary>
/// Engine-free metadata describing a modular map chunk's bounds, sockets, and local gameplay anchors.
/// </summary>
public sealed class ChunkDescriptor
{
    public ChunkDescriptor(
        string chunkId,
        MapBounds localBounds,
        IReadOnlyList<ChunkSocketDescriptor> sockets = null,
        ChunkBaseEntranceDescriptor baseEntrance = null,
        IReadOnlyList<ChunkSoldierSpawnDescriptor> squadSpawns = null,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> bivouacPatrolSpawns = null,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> sweepPatrolSpawns = null,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> reinforcementSpawns = null,
        Vec3? campfireLocalPosition = null,
        IReadOnlyList<Vec3> qrfEntryLocalAnchors = null,
        IReadOnlyList<Vec3> retreatExitLocalAnchors = null,
        IReadOnlyList<ChunkLootAnchorDescriptor> lootAnchors = null,
        Vec3? commsRelayLocalAnchor = null,
        string scenePath = "")
        : this(
            chunkId,
            localBounds,
            sockets,
            baseEntrance,
            squadSpawns,
            bivouacPatrolSpawns,
            sweepPatrolSpawns,
            reinforcementSpawns,
            campfireLocalPosition,
            qrfEntryLocalAnchors,
            retreatExitLocalAnchors,
            lootAnchors,
            commsRelayLocalAnchor,
            scenePath,
            null)
    {
    }

    public ChunkDescriptor(
        string chunkId,
        MapBounds localBounds,
        IReadOnlyList<ChunkSocketDescriptor> sockets,
        ChunkBaseEntranceDescriptor baseEntrance,
        IReadOnlyList<ChunkSoldierSpawnDescriptor> squadSpawns,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> bivouacPatrolSpawns,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> sweepPatrolSpawns,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> reinforcementSpawns,
        Vec3? campfireLocalPosition,
        IReadOnlyList<Vec3> qrfEntryLocalAnchors,
        IReadOnlyList<Vec3> retreatExitLocalAnchors,
        IReadOnlyList<ChunkLootAnchorDescriptor> lootAnchors,
        Vec3? commsRelayLocalAnchor,
        string scenePath,
        IReadOnlyList<ChunkTacticalFixtureDescriptor> tacticalFixtures)
    {
        ChunkId = chunkId ?? string.Empty;
        ScenePath = scenePath ?? string.Empty;
        LocalBounds = localBounds;
        Sockets = sockets ?? Array.Empty<ChunkSocketDescriptor>();
        BaseEntrance = baseEntrance;
        SquadSpawns = squadSpawns ?? Array.Empty<ChunkSoldierSpawnDescriptor>();
        BivouacPatrolSpawns = bivouacPatrolSpawns ?? Array.Empty<ChunkPatrolSpawnDescriptor>();
        SweepPatrolSpawns = sweepPatrolSpawns ?? Array.Empty<ChunkPatrolSpawnDescriptor>();
        ReinforcementSpawns = reinforcementSpawns ?? Array.Empty<ChunkPatrolSpawnDescriptor>();
        CampfireLocalPosition = campfireLocalPosition;
        QrfEntryLocalAnchors = qrfEntryLocalAnchors ?? Array.Empty<Vec3>();
        RetreatExitLocalAnchors = retreatExitLocalAnchors ?? Array.Empty<Vec3>();
        LootAnchors = lootAnchors ?? Array.Empty<ChunkLootAnchorDescriptor>();
        CommsRelayLocalAnchor = commsRelayLocalAnchor;
        TacticalFixtures = tacticalFixtures ?? Array.Empty<ChunkTacticalFixtureDescriptor>();
    }

    public string ChunkId { get; }
    public string ScenePath { get; }
    public MapBounds LocalBounds { get; }
    public IReadOnlyList<ChunkSocketDescriptor> Sockets { get; }
    public ChunkBaseEntranceDescriptor BaseEntrance { get; }
    public IReadOnlyList<ChunkSoldierSpawnDescriptor> SquadSpawns { get; }
    public IReadOnlyList<ChunkPatrolSpawnDescriptor> BivouacPatrolSpawns { get; }
    public IReadOnlyList<ChunkPatrolSpawnDescriptor> SweepPatrolSpawns { get; }
    public IReadOnlyList<ChunkPatrolSpawnDescriptor> ReinforcementSpawns { get; }
    public Vec3? CampfireLocalPosition { get; }
    public IReadOnlyList<Vec3> QrfEntryLocalAnchors { get; }
    public IReadOnlyList<Vec3> RetreatExitLocalAnchors { get; }
    public IReadOnlyList<ChunkLootAnchorDescriptor> LootAnchors { get; }
    public Vec3? CommsRelayLocalAnchor { get; }
    public IReadOnlyList<ChunkTacticalFixtureDescriptor> TacticalFixtures { get; }
}
