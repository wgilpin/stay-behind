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
        public ResolvedChunk(
            string instanceId,
            MapRecipeChunkPlacement placement,
            ChunkDescriptor descriptor,
            int normalizedRotation)
        {
            InstanceId = instanceId;
            Placement = placement;
            Descriptor = descriptor;
            NormalizedRotation = normalizedRotation;
        }

        public string InstanceId { get; }
        public MapRecipeChunkPlacement Placement { get; }
        public ChunkDescriptor Descriptor { get; }
        public int NormalizedRotation { get; }
    }

    private readonly struct RetreatExitCandidate
    {
        public RetreatExitCandidate(Vec3 worldPos, bool fromPrimaryPoi, float distSqFromBase, int order)
        {
            WorldPos = worldPos;
            FromPrimaryPoi = fromPrimaryPoi;
            DistSqFromBase = distSqFromBase;
            Order = order;
        }

        public Vec3 WorldPos { get; }
        public bool FromPrimaryPoi { get; }
        public float DistSqFromBase { get; }
        public int Order { get; }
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
            var resolved = new ResolvedChunk(instanceId, placement, descriptor, normalizedRot);

            if (!byInstanceId.TryAdd(instanceId, resolved))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' defines duplicate chunk instanceId '{instanceId}'.");
            }

            resolvedList.Add(resolved);
        }

        ValidatePrimaryPoiCount(recipe.SiteId, resolvedList);
        ValidateConnections(recipe, byInstanceId);
        BaseEntranceZone baseEntrance = ResolveAndValidateBaseEntrance(recipe.SiteId, resolvedList);
        MapBounds mergedBounds = ComputeMergedBounds(resolvedList);

        Dictionary<string, int> patrolIdCounts = CountPatrolIds(resolvedList);
        var usedPatrolIds = new HashSet<string>(StringComparer.Ordinal);

        var squadSpawns = new List<SoldierSpawnDto>();
        var bivouacPatrols = new List<PatrolAiSpawnDto>();
        var sweepPatrols = new List<PatrolAiSpawnDto>();
        var reinforcementPatrols = new List<PatrolAiSpawnDto>();
        var qrfEntryAnchors = new List<Vec3>();
        var retreatCandidates = new List<RetreatExitCandidate>();
        var lootAnchors = new List<LootAnchorDto>();
        var tacticalFixtures = new List<TacticalFixtureAnchorDto>();

        for (int chunkIdx = 0; chunkIdx < resolvedList.Count; chunkIdx++)
        {
            ResolvedChunk chunk = resolvedList[chunkIdx];
            Vec3 origin = chunk.Placement.Origin;
            int rot = chunk.NormalizedRotation;
            ChunkDescriptor desc = chunk.Descriptor;

            foreach (ChunkSoldierSpawnDescriptor s in desc.SquadSpawns)
            {
                squadSpawns.Add(new SoldierSpawnDto(s.Id, TransformPoint(origin, rot, s.LocalPosition)));
            }

            AppendPatrols(bivouacPatrols, desc.BivouacPatrolSpawns, chunk.InstanceId, origin, rot, patrolIdCounts, usedPatrolIds);
            AppendPatrols(sweepPatrols, desc.SweepPatrolSpawns, chunk.InstanceId, origin, rot, patrolIdCounts, usedPatrolIds);
            AppendPatrols(reinforcementPatrols, desc.ReinforcementSpawns, chunk.InstanceId, origin, rot, patrolIdCounts, usedPatrolIds);

            foreach (Vec3 qrf in desc.QrfEntryLocalAnchors)
            {
                qrfEntryAnchors.Add(TransformPoint(origin, rot, qrf));
            }

            foreach (Vec3 exit in desc.RetreatExitLocalAnchors)
            {
                Vec3 worldExit = TransformPoint(origin, rot, exit);
                float distSq = DistanceSquaredXZ(worldExit, baseEntrance.Center);
                retreatCandidates.Add(new RetreatExitCandidate(
                    worldExit,
                    chunk.Placement.IsPrimaryPoi,
                    distSq,
                    retreatCandidates.Count));
            }

            foreach (ChunkLootAnchorDescriptor loot in desc.LootAnchors)
            {
                lootAnchors.Add(new LootAnchorDto(loot.NodeId, TransformPoint(origin, rot, loot.LocalPosition)));
            }

            foreach (ChunkTacticalFixtureDescriptor fixture in desc.TacticalFixtures)
            {
                tacticalFixtures.Add(new TacticalFixtureAnchorDto(
                    fixture.NodeId,
                    fixture.Kind,
                    TransformPoint(origin, rot, fixture.LocalPosition),
                    fixture.Label));
            }
        }

        Vec3[] retreatExits = SortRetreatExits(retreatCandidates);
        (bool hasCampfire, Vec3 campfirePos) = ResolvePrimaryOptionalAnchor(
            resolvedList,
            baseEntrance.Center,
            static d => d.CampfireLocalPosition);
        (bool hasCommsRelay, Vec3 commsRelayPos) = ResolvePrimaryOptionalAnchor(
            resolvedList,
            baseEntrance.Center,
            static d => d.CommsRelayLocalAnchor);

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
            retreatExits,
            lootAnchors.ToArray(),
            hasCommsRelay,
            commsRelayPos,
            tacticalFixtures.ToArray());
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

    private static void ValidatePrimaryPoiCount(string siteId, IReadOnlyList<ResolvedChunk> chunks)
    {
        int primaryCount = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            if (chunks[i].Placement.IsPrimaryPoi)
            {
                primaryCount++;
            }
        }

        if (primaryCount > 1)
        {
            throw new RaidLayoutValidationException(
                $"MapRecipe '{siteId}' marks {primaryCount} chunks as isPrimaryPoi; expected at most one.");
        }
    }

    private static Dictionary<string, int> CountPatrolIds(IReadOnlyList<ResolvedChunk> chunks)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < chunks.Count; i++)
        {
            ChunkDescriptor desc = chunks[i].Descriptor;
            CountPatrolListIds(counts, desc.BivouacPatrolSpawns);
            CountPatrolListIds(counts, desc.SweepPatrolSpawns);
            CountPatrolListIds(counts, desc.ReinforcementSpawns);
        }

        return counts;
    }

    private static void CountPatrolListIds(
        Dictionary<string, int> counts,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> spawns)
    {
        for (int i = 0; i < spawns.Count; i++)
        {
            string id = spawns[i].Id;
            counts[id] = counts.TryGetValue(id, out int prev) ? prev + 1 : 1;
        }
    }

    private static (bool HasAnchor, Vec3 WorldPos) ResolvePrimaryOptionalAnchor(
        IReadOnlyList<ResolvedChunk> chunks,
        Vec3 baseEntranceCenter,
        Func<ChunkDescriptor, Vec3?> selector)
    {
        bool found = false;
        bool bestIsPrimary = false;
        float bestChunkZ = float.PositiveInfinity;
        float bestDistSq = -1.0f;
        int bestIndex = -1;
        Vec3 bestPos = new Vec3(0.0f, 0.0f, 0.0f);

        for (int i = 0; i < chunks.Count; i++)
        {
            ResolvedChunk chunk = chunks[i];
            Vec3? localAnchor = selector(chunk.Descriptor);
            if (!localAnchor.HasValue)
            {
                continue;
            }

            Vec3 worldAnchor = TransformPoint(chunk.Placement.Origin, chunk.NormalizedRotation, localAnchor.Value);
            bool isPrimary = chunk.Placement.IsPrimaryPoi;
            float chunkZ = chunk.Placement.Origin.Z;
            float distSq = DistanceSquaredXZ(chunk.Placement.Origin, baseEntranceCenter);

            bool better = !found
                || (isPrimary && !bestIsPrimary)
                || (isPrimary == bestIsPrimary && (
                    chunkZ < bestChunkZ - 0.01f
                    || (MathF.Abs(chunkZ - bestChunkZ) <= 0.01f && (
                        distSq > bestDistSq + 0.01f
                        || (MathF.Abs(distSq - bestDistSq) <= 0.01f && i > bestIndex)))));

            if (better)
            {
                found = true;
                bestIsPrimary = isPrimary;
                bestChunkZ = chunkZ;
                bestDistSq = distSq;
                bestIndex = i;
                bestPos = worldAnchor;
            }
        }

        return (found, bestPos);
    }

    private static Vec3[] SortRetreatExits(List<RetreatExitCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return Array.Empty<Vec3>();
        }

        candidates.Sort(static (a, b) =>
        {
            int primaryCmp = b.FromPrimaryPoi.CompareTo(a.FromPrimaryPoi);
            if (primaryCmp != 0)
            {
                return primaryCmp;
            }

            int northCmp = a.WorldPos.Z.CompareTo(b.WorldPos.Z);
            if (northCmp != 0)
            {
                return northCmp;
            }

            int distCmp = b.DistSqFromBase.CompareTo(a.DistSqFromBase);
            if (distCmp != 0)
            {
                return distCmp;
            }

            return a.Order.CompareTo(b.Order);
        });

        var result = new Vec3[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
        {
            result[i] = candidates[i].WorldPos;
        }

        return result;
    }

    private static float DistanceSquaredXZ(Vec3 a, Vec3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }

    private static void AppendPatrols(
        List<PatrolAiSpawnDto> target,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> source,
        string instanceId,
        Vec3 origin,
        int rot,
        IReadOnlyDictionary<string, int> patrolIdCounts,
        HashSet<string> usedPatrolIds)
    {
        foreach (ChunkPatrolSpawnDescriptor p in source)
        {
            string candidateId = patrolIdCounts.TryGetValue(p.Id, out int count) && count > 1
                ? $"{instanceId}:{p.Id}"
                : p.Id;

            if (!usedPatrolIds.Add(candidateId))
            {
                int suffix = 2;
                while (!usedPatrolIds.Add($"{candidateId}_{suffix}"))
                {
                    suffix++;
                }

                candidateId = $"{candidateId}_{suffix}";
            }

            Vec3[] waypoints = new Vec3[p.LocalWaypoints.Count];
            for (int i = 0; i < p.LocalWaypoints.Count; i++)
            {
                waypoints[i] = TransformPoint(origin, rot, p.LocalWaypoints[i]);
            }

            target.Add(new PatrolAiSpawnDto(candidateId, TransformPoint(origin, rot, p.LocalPosition), waypoints));
        }
    }
}
