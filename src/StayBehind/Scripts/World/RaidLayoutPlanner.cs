using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.World;

public sealed class RaidLayoutValidationException : InvalidOperationException
{
    public RaidLayoutValidationException(string message) : base(message) { }
}

/// <summary>
/// Pure C# layout validator and coordinate transformer resolving MapRecipe + ChunkDescriptors into RaidMapDefinitionDto.
/// </summary>
public static class RaidLayoutPlanner
{
    private const float SocketPositionEpsilon = 0.05f;
    private const float SocketOppositeNormalDotMax = -0.99f;

    private readonly struct ResolvedChunk
    {
        public ResolvedChunk(MapRecipeChunkPlacement placement, ChunkDescriptor descriptor, int normalizedRotation)
        {
            Placement = placement;
            Descriptor = descriptor;
            NormalizedRotation = normalizedRotation;
        }

        public MapRecipeChunkPlacement Placement { get; }
        public ChunkDescriptor Descriptor { get; }
        public int NormalizedRotation { get; }
    }

    public static RaidMapDefinitionDto Plan(MapRecipe recipe, IEnumerable<ChunkDescriptor> descriptors)
    {
        if (descriptors == null)
        {
            throw new ArgumentNullException(nameof(descriptors));
        }

        var catalog = new Dictionary<string, ChunkDescriptor>(StringComparer.Ordinal);
        foreach (ChunkDescriptor descriptor in descriptors)
        {
            if (descriptor == null || string.IsNullOrWhiteSpace(descriptor.ChunkId))
            {
                throw new RaidLayoutValidationException("ChunkDescriptor entries must define a non-empty ChunkId.");
            }

            if (!catalog.TryAdd(descriptor.ChunkId, descriptor))
            {
                throw new RaidLayoutValidationException($"Duplicate ChunkDescriptor for ChunkId '{descriptor.ChunkId}'.");
            }
        }

        return Plan(recipe, catalog);
    }

    public static RaidMapDefinitionDto Plan(MapRecipe recipe, IReadOnlyDictionary<string, ChunkDescriptor> catalog)
    {
        if (recipe == null)
        {
            throw new ArgumentNullException(nameof(recipe));
        }

        if (catalog == null)
        {
            throw new ArgumentNullException(nameof(catalog));
        }

        if (string.IsNullOrWhiteSpace(recipe.SiteId))
        {
            throw new RaidLayoutValidationException("MapRecipe must define a non-empty SiteId.");
        }

        if (recipe.Chunks == null || recipe.Chunks.Count == 0)
        {
            throw new RaidLayoutValidationException($"MapRecipe '{recipe.SiteId}' must place at least one chunk.");
        }

        var resolvedList = new List<ResolvedChunk>(recipe.Chunks.Count);
        var byInstanceId = new Dictionary<string, ResolvedChunk>(StringComparer.Ordinal);

        foreach (MapRecipeChunkPlacement placement in recipe.Chunks)
        {
            if (placement == null || string.IsNullOrWhiteSpace(placement.ChunkId))
            {
                throw new RaidLayoutValidationException($"MapRecipe '{recipe.SiteId}' contains a chunk placement with empty ChunkId.");
            }

            if (!catalog.TryGetValue(placement.ChunkId, out ChunkDescriptor descriptor) || descriptor == null)
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' references unknown ChunkId '{placement.ChunkId}'.");
            }

            string instanceId = string.IsNullOrWhiteSpace(placement.InstanceId) ? placement.ChunkId : placement.InstanceId;
            int normalizedRot = NormalizeRightAngleDegrees(placement.RotationDegrees);
            var resolved = new ResolvedChunk(placement, descriptor, normalizedRot);

            if (!byInstanceId.TryAdd(instanceId, resolved))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' defines duplicate chunk instanceId '{instanceId}'.");
            }

            resolvedList.Add(resolved);
        }

        ValidateConnections(recipe, byInstanceId);
        BaseEntranceZone baseEntrance = ResolveAndValidateBaseEntrance(recipe.SiteId, resolvedList);
        MapBounds mergedBounds = ComputeMergedBounds(resolvedList);

        var squadSpawns = new List<SoldierSpawnDto>();
        var bivouacPatrols = new List<PatrolAiSpawnDto>();
        var sweepPatrols = new List<PatrolAiSpawnDto>();
        var reinforcementPatrols = new List<PatrolAiSpawnDto>();
        var qrfEntryAnchors = new List<Vec3>();
        var retreatExits = new List<Vec3>();
        var lootAnchors = new List<LootAnchorDto>();
        bool hasCampfire = false;
        Vec3 campfirePos = new Vec3(0.0f, 0.0f, 0.0f);
        bool hasCommsRelay = false;
        Vec3 commsRelayPos = new Vec3(0.0f, 0.0f, 0.0f);

        foreach (ResolvedChunk chunk in resolvedList)
        {
            Vec3 origin = chunk.Placement.Origin;
            int rot = chunk.NormalizedRotation;
            ChunkDescriptor desc = chunk.Descriptor;

            foreach (ChunkSoldierSpawnDescriptor s in desc.SquadSpawns)
            {
                squadSpawns.Add(new SoldierSpawnDto(s.Id, TransformPoint(origin, rot, s.LocalPosition)));
            }

            AppendPatrols(bivouacPatrols, desc.BivouacPatrolSpawns, origin, rot);
            AppendPatrols(sweepPatrols, desc.SweepPatrolSpawns, origin, rot);
            AppendPatrols(reinforcementPatrols, desc.ReinforcementSpawns, origin, rot);

            if (!hasCampfire && desc.CampfireLocalPosition.HasValue)
            {
                hasCampfire = true;
                campfirePos = TransformPoint(origin, rot, desc.CampfireLocalPosition.Value);
            }

            foreach (Vec3 qrf in desc.QrfEntryLocalAnchors)
            {
                qrfEntryAnchors.Add(TransformPoint(origin, rot, qrf));
            }

            foreach (Vec3 exit in desc.RetreatExitLocalAnchors)
            {
                retreatExits.Add(TransformPoint(origin, rot, exit));
            }

            foreach (ChunkLootAnchorDescriptor loot in desc.LootAnchors)
            {
                lootAnchors.Add(new LootAnchorDto(loot.NodeId, TransformPoint(origin, rot, loot.LocalPosition)));
            }

            if (!hasCommsRelay && desc.CommsRelayLocalAnchor.HasValue)
            {
                hasCommsRelay = true;
                commsRelayPos = TransformPoint(origin, rot, desc.CommsRelayLocalAnchor.Value);
            }
        }

        return new RaidMapDefinitionDto(
            recipe.SiteId,
            mergedBounds,
            baseEntrance,
            squadSpawns.ToArray(),
            bivouacPatrols.ToArray(),
            sweepPatrols.ToArray(),
            reinforcementPatrols.ToArray(),
            hasCampfire,
            campfirePos,
            qrfEntryAnchors.ToArray(),
            retreatExits.ToArray(),
            lootAnchors.ToArray(),
            hasCommsRelay,
            commsRelayPos);
    }

    public static Vec3 TransformPoint(Vec3 origin, int rotationDegrees, Vec3 localPoint)
    {
        Vec3 rotated = TransformDirection(rotationDegrees, localPoint);
        return new Vec3(origin.X + rotated.X, origin.Y + rotated.Y, origin.Z + rotated.Z);
    }

    public static Vec3 TransformDirection(int rotationDegrees, Vec3 localDirection)
    {
        int normalized = NormalizeRightAngleDegrees(rotationDegrees);
        return normalized switch
        {
            0 => localDirection,
            90 => new Vec3(localDirection.Z, localDirection.Y, -localDirection.X),
            180 => new Vec3(-localDirection.X, localDirection.Y, -localDirection.Z),
            270 => new Vec3(-localDirection.Z, localDirection.Y, localDirection.X),
            _ => throw new RaidLayoutValidationException($"Unsupported chunk rotation '{rotationDegrees}°'."),
        };
    }

    private static Vec3 NormalizeXZ(Vec3 v)
    {
        float len = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
        return len > 1e-6f ? new Vec3(v.X / len, 0.0f, v.Z / len) : new Vec3(0.0f, 0.0f, 0.0f);
    }

    private static int NormalizeRightAngleDegrees(int rotationDegrees)
    {
        int normalized = ((rotationDegrees % 360) + 360) % 360;
        if (normalized != 0 && normalized != 90 && normalized != 180 && normalized != 270)
        {
            throw new RaidLayoutValidationException(
                $"Chunk rotation must be 0, 90, 180, or 270 degrees (got {rotationDegrees}°).");
        }

        return normalized;
    }

    private static void ValidateConnections(MapRecipe recipe, IReadOnlyDictionary<string, ResolvedChunk> byInstanceId)
    {
        if (recipe.Connections == null)
        {
            return;
        }

        foreach (MapRecipeSocketConnection conn in recipe.Connections)
        {
            if (conn == null)
            {
                continue;
            }

            if (!byInstanceId.TryGetValue(conn.FromInstanceId, out ResolvedChunk fromChunk))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' connection references unknown source instance '{conn.FromInstanceId}'.");
            }

            if (!byInstanceId.TryGetValue(conn.ToInstanceId, out ResolvedChunk toChunk))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' connection references unknown target instance '{conn.ToInstanceId}'.");
            }

            if (string.Equals(conn.FromInstanceId, conn.ToInstanceId, StringComparison.Ordinal))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' cannot connect chunk instance '{conn.FromInstanceId}' to itself.");
            }

            ChunkSocketDescriptor fromSocket = FindSocket(fromChunk.Descriptor, conn.FromSocket, conn.FromInstanceId);
            ChunkSocketDescriptor toSocket = FindSocket(toChunk.Descriptor, conn.ToSocket, conn.ToInstanceId);

            if (!string.Equals(fromSocket.Profile, toSocket.Profile, StringComparison.OrdinalIgnoreCase))
            {
                throw new RaidLayoutValidationException(
                    $"Incompatible socket profile between '{conn.FromInstanceId}.{fromSocket.Name}' ('{fromSocket.Profile}') and '{conn.ToInstanceId}.{toSocket.Name}' ('{toSocket.Profile}').");
            }

            Vec3 worldPosA = TransformPoint(fromChunk.Placement.Origin, fromChunk.NormalizedRotation, fromSocket.LocalPosition);
            Vec3 worldPosB = TransformPoint(toChunk.Placement.Origin, toChunk.NormalizedRotation, toSocket.LocalPosition);

            if (MathF.Abs(worldPosA.X - worldPosB.X) > SocketPositionEpsilon
                || MathF.Abs(worldPosA.Y - worldPosB.Y) > SocketPositionEpsilon
                || MathF.Abs(worldPosA.Z - worldPosB.Z) > SocketPositionEpsilon)
            {
                throw new RaidLayoutValidationException(
                    $"Unaligned sockets '{conn.FromInstanceId}.{fromSocket.Name}' at ({worldPosA.X:F2}, {worldPosA.Y:F2}, {worldPosA.Z:F2}) and '{conn.ToInstanceId}.{toSocket.Name}' at ({worldPosB.X:F2}, {worldPosB.Y:F2}, {worldPosB.Z:F2}).");
            }

            Vec3 worldNormA = NormalizeXZ(TransformDirection(fromChunk.NormalizedRotation, fromSocket.LocalOutwardNormal));
            Vec3 worldNormB = NormalizeXZ(TransformDirection(toChunk.NormalizedRotation, toSocket.LocalOutwardNormal));
            float normalDot = worldNormA.X * worldNormB.X + worldNormA.Z * worldNormB.Z;

            if (normalDot > SocketOppositeNormalDotMax)
            {
                throw new RaidLayoutValidationException(
                    $"Incompatible socket directions between '{conn.FromInstanceId}.{fromSocket.Name}' and '{conn.ToInstanceId}.{toSocket.Name}' (outward normals must oppose).");
            }
        }
    }

    private static ChunkSocketDescriptor FindSocket(ChunkDescriptor descriptor, string socketName, string instanceId)
    {
        foreach (ChunkSocketDescriptor socket in descriptor.Sockets)
        {
            if (string.Equals(socket.Name, socketName, StringComparison.OrdinalIgnoreCase))
            {
                return socket;
            }
        }

        throw new RaidLayoutValidationException(
            $"Chunk '{descriptor.ChunkId}' (instance '{instanceId}') does not define socket '{socketName}'.");
    }

    private static BaseEntranceZone ResolveAndValidateBaseEntrance(string siteId, IReadOnlyList<ResolvedChunk> chunks)
    {
        ResolvedChunk? owner = null;
        int count = 0;

        foreach (ResolvedChunk chunk in chunks)
        {
            if (chunk.Descriptor.BaseEntrance != null)
            {
                owner = chunk;
                count++;
            }
        }

        if (count == 0 || !owner.HasValue)
        {
            throw new RaidLayoutValidationException(
                $"MapRecipe '{siteId}' must include a woodland BaseEntranceZone anchor.");
        }

        if (count > 1)
        {
            throw new RaidLayoutValidationException(
                $"MapRecipe '{siteId}' defines {count} BaseEntranceZone anchors; expected exactly one.");
        }

        ResolvedChunk baseChunk = owner.Value;
        ChunkBaseEntranceDescriptor desc = baseChunk.Descriptor.BaseEntrance;
        if (!desc.IsWoodland)
        {
            throw new RaidLayoutValidationException(
                $"MapRecipe '{siteId}' BaseEntranceZone on chunk '{baseChunk.Descriptor.ChunkId}' must be woodland (IsWoodland = true).");
        }

        if (desc.Radius <= 0.0f)
        {
            throw new RaidLayoutValidationException(
                $"MapRecipe '{siteId}' BaseEntranceZone radius must be positive (got {desc.Radius}).");
        }

        Vec3 worldCenter = TransformPoint(baseChunk.Placement.Origin, baseChunk.NormalizedRotation, desc.LocalCenter);
        return new BaseEntranceZone(worldCenter, desc.Radius, desc.IsWoodland);
    }

    private static MapBounds ComputeMergedBounds(IReadOnlyList<ResolvedChunk> chunks)
    {
        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minZ = float.PositiveInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (ResolvedChunk chunk in chunks)
        {
            MapBounds b = chunk.Descriptor.LocalBounds;
            Vec3 origin = chunk.Placement.Origin;
            int rot = chunk.NormalizedRotation;

            Span<Vec3> corners =
            [
                TransformPoint(origin, rot, new Vec3(b.MinX, 0.0f, b.MinZ)),
                TransformPoint(origin, rot, new Vec3(b.MinX, 0.0f, b.MaxZ)),
                TransformPoint(origin, rot, new Vec3(b.MaxX, 0.0f, b.MinZ)),
                TransformPoint(origin, rot, new Vec3(b.MaxX, 0.0f, b.MaxZ)),
            ];

            for (int i = 0; i < corners.Length; i++)
            {
                minX = MathF.Min(minX, corners[i].X);
                maxX = MathF.Max(maxX, corners[i].X);
                minZ = MathF.Min(minZ, corners[i].Z);
                maxZ = MathF.Max(maxZ, corners[i].Z);
            }
        }

        return new MapBounds(minX, maxX, minZ, maxZ);
    }

    private static void AppendPatrols(
        List<PatrolAiSpawnDto> target,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> source,
        Vec3 origin,
        int rot)
    {
        foreach (ChunkPatrolSpawnDescriptor p in source)
        {
            Vec3[] waypoints = new Vec3[p.LocalWaypoints.Count];
            for (int i = 0; i < p.LocalWaypoints.Count; i++)
            {
                waypoints[i] = TransformPoint(origin, rot, p.LocalWaypoints[i]);
            }

            target.Add(new PatrolAiSpawnDto(p.Id, TransformPoint(origin, rot, p.LocalPosition), waypoints));
        }
    }
}
