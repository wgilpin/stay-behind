using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.World;

/// <summary>
/// Pure C# layout planner mapping a seeded <see cref="ParishBlueprintDto"/> and
/// <see cref="ChunkDescriptor"/> catalog into a collision-free namespaced <see cref="RaidMapDefinitionDto"/>.
/// </summary>
public static class ParishLayoutPlanner
{
    public const string ParishSiteId = "parish_sector";

    private readonly struct PlacedChunk
    {
        public PlacedChunk(PlacedPoiDto poi, ChunkDescriptor descriptor, int normalizedRotation)
        {
            Poi = poi;
            Descriptor = descriptor;
            NormalizedRotation = normalizedRotation;
        }

        public PlacedPoiDto Poi { get; }
        public ChunkDescriptor Descriptor { get; }
        public int NormalizedRotation { get; }
    }

    public static RaidMapDefinitionDto Plan(ParishBlueprintDto blueprint, IEnumerable<ChunkDescriptor> descriptors)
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

        return PlanFromCatalog(blueprint, catalog);
    }

    private static RaidMapDefinitionDto PlanFromCatalog(
        ParishBlueprintDto blueprint,
        IReadOnlyDictionary<string, ChunkDescriptor> catalog)
    {
        if (blueprint.Bounds.MinX >= blueprint.Bounds.MaxX || blueprint.Bounds.MinZ >= blueprint.Bounds.MaxZ)
        {
            throw new RaidLayoutValidationException("ParishBlueprintDto must define valid non-empty Bounds.");
        }

        var placedChunks = new List<PlacedChunk>();
        var usedInstanceIds = new HashSet<string>(StringComparer.Ordinal);

        PlacedChunk woodlandChunk = ResolveRequiredChunk(blueprint.WoodlandOb, catalog, usedInstanceIds);
        placedChunks.Add(woodlandChunk);

        if (blueprint.Pois != null)
        {
            for (int i = 0; i < blueprint.Pois.Length; i++)
            {
                PlacedPoiDto poi = blueprint.Pois[i];
                if (string.Equals(poi.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.Ordinal)
                    && (string.IsNullOrWhiteSpace(poi.ChunkId) || !catalog.ContainsKey(poi.ChunkId)))
                {
                    continue;
                }

                placedChunks.Add(ResolveRequiredChunk(poi, catalog, usedInstanceIds));
            }
        }

        bool hasGarrisonDescriptor = !string.IsNullOrWhiteSpace(blueprint.RussianGarrison.ChunkId)
            && catalog.TryGetValue(blueprint.RussianGarrison.ChunkId, out ChunkDescriptor garrisonDesc)
            && garrisonDesc != null;
        PlacedChunk? garrisonPlaced = null;
        if (hasGarrisonDescriptor)
        {
            PlacedChunk placedGarrison = ResolveRequiredChunk(blueprint.RussianGarrison, catalog, usedInstanceIds);
            placedChunks.Add(placedGarrison);
            garrisonPlaced = placedGarrison;
        }

        BaseEntranceZone baseEntrance = ResolveBaseEntrance(woodlandChunk);

        var squadSpawns = new List<SoldierSpawnDto>();
        var bivouacPatrols = new List<PatrolAiSpawnDto>();
        var sweepPatrols = new List<PatrolAiSpawnDto>();
        var reinforcementPatrols = new List<PatrolAiSpawnDto>();
        var qrfEntryAnchors = new List<Vec3>();
        var retreatExits = new List<Vec3>();
        var lootAnchors = new List<LootAnchorDto>();
        var tacticalFixtures = new List<TacticalFixtureAnchorDto>();

        var usedPatrolIds = new HashSet<string>(StringComparer.Ordinal);
        var usedLootIds = new HashSet<string>(StringComparer.Ordinal);
        var usedFixtureIds = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < placedChunks.Count; i++)
        {
            PlacedChunk chunk = placedChunks[i];
            string instanceId = ResolveInstanceId(chunk.Poi);
            Vec3 origin = chunk.Poi.Origin;
            int rot = chunk.NormalizedRotation;
            ChunkDescriptor desc = chunk.Descriptor;

            for (int s = 0; s < desc.SquadSpawns.Count; s++)
            {
                ChunkSoldierSpawnDescriptor spawn = desc.SquadSpawns[s];
                squadSpawns.Add(new SoldierSpawnDto(spawn.Id, RaidLayoutPlanner.TransformPoint(origin, rot, spawn.LocalPosition)));
            }

            AppendNamespacedPatrols(bivouacPatrols, desc.BivouacPatrolSpawns, instanceId, origin, rot, usedPatrolIds);
            AppendNamespacedPatrols(sweepPatrols, desc.SweepPatrolSpawns, instanceId, origin, rot, usedPatrolIds);
            AppendNamespacedPatrols(reinforcementPatrols, desc.ReinforcementSpawns, instanceId, origin, rot, usedPatrolIds);

            for (int q = 0; q < desc.QrfEntryLocalAnchors.Count; q++)
            {
                qrfEntryAnchors.Add(RaidLayoutPlanner.TransformPoint(origin, rot, desc.QrfEntryLocalAnchors[q]));
            }

            for (int r = 0; r < desc.RetreatExitLocalAnchors.Count; r++)
            {
                retreatExits.Add(RaidLayoutPlanner.TransformPoint(origin, rot, desc.RetreatExitLocalAnchors[r]));
            }

            for (int l = 0; l < desc.LootAnchors.Count; l++)
            {
                ChunkLootAnchorDescriptor loot = desc.LootAnchors[l];
                string namespacedId = NamespaceId(instanceId, loot.NodeId);
                if (!usedLootIds.Add(namespacedId))
                {
                    throw new RaidLayoutValidationException($"Duplicate namespaced loot anchor id '{namespacedId}'.");
                }

                lootAnchors.Add(new LootAnchorDto(namespacedId, RaidLayoutPlanner.TransformPoint(origin, rot, loot.LocalPosition)));
            }

            for (int f = 0; f < desc.TacticalFixtures.Count; f++)
            {
                ChunkTacticalFixtureDescriptor fixture = desc.TacticalFixtures[f];
                string namespacedId = NamespaceId(instanceId, fixture.NodeId);
                if (!usedFixtureIds.Add(namespacedId))
                {
                    throw new RaidLayoutValidationException($"Duplicate namespaced tactical fixture id '{namespacedId}'.");
                }

                tacticalFixtures.Add(new TacticalFixtureAnchorDto(
                    namespacedId,
                    fixture.Kind,
                    RaidLayoutPlanner.TransformPoint(origin, rot, fixture.LocalPosition),
                    fixture.Label));
            }
        }

        bool hasGarrisonPlacement = !string.IsNullOrWhiteSpace(blueprint.RussianGarrison.InstanceId)
            || !string.IsNullOrWhiteSpace(blueprint.RussianGarrison.ChunkId);
        bool hasGarrisonQrfAnchor = false;
        Vec3 garrisonQrfAnchor = new Vec3(0.0f, 0.0f, 0.0f);

        if (garrisonPlaced.HasValue)
        {
            PlacedChunk g = garrisonPlaced.Value;
            hasGarrisonQrfAnchor = true;
            garrisonQrfAnchor = g.Descriptor.QrfEntryLocalAnchors.Count > 0
                ? RaidLayoutPlanner.TransformPoint(g.Poi.Origin, g.NormalizedRotation, g.Descriptor.QrfEntryLocalAnchors[0])
                : g.Poi.Origin;
            if (g.Descriptor.QrfEntryLocalAnchors.Count == 0)
            {
                qrfEntryAnchors.Add(garrisonQrfAnchor);
            }
        }
        else if (hasGarrisonPlacement)
        {
            hasGarrisonQrfAnchor = true;
            garrisonQrfAnchor = blueprint.RussianGarrison.Origin;
            qrfEntryAnchors.Add(garrisonQrfAnchor);
        }

        SortRetreatExits(retreatExits, baseEntrance.Center);
        (bool hasCampfire, Vec3 campfirePos) = ResolveOptionalAnchor(placedChunks, ParishIds.FarmsteadPoiInstanceId, static d => d.CampfireLocalPosition);
        (bool hasCommsRelay, Vec3 commsRelayPos) = ResolveOptionalAnchor(placedChunks, ParishIds.RoadsideRelayPoiInstanceId, static d => d.CommsRelayLocalAnchor);

        return new RaidMapDefinitionDto(
            ParishSiteId,
            blueprint.Bounds,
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
            commsRelayPos,
            tacticalFixtures.ToArray(),
            hasGarrisonQrfAnchor,
            garrisonQrfAnchor);
    }

    public static string NamespaceId(string instanceId, string localId)
    {
        if (string.IsNullOrWhiteSpace(localId))
        {
            throw new RaidLayoutValidationException($"Chunk '{instanceId}' contains an empty anchor identifier.");
        }

        string prefix = $"{instanceId}:";
        return localId.StartsWith(prefix, StringComparison.Ordinal)
            ? localId
            : prefix + localId;
    }

    private static PlacedChunk ResolveRequiredChunk(
        PlacedPoiDto poi,
        IReadOnlyDictionary<string, ChunkDescriptor> catalog,
        HashSet<string> usedInstanceIds)
    {
        if (string.IsNullOrWhiteSpace(poi.ChunkId))
        {
            throw new RaidLayoutValidationException("PlacedPoiDto must define a non-empty ChunkId.");
        }

        if (!catalog.TryGetValue(poi.ChunkId, out ChunkDescriptor descriptor) || descriptor == null)
        {
            throw new RaidLayoutValidationException(
                $"Parish blueprint references unknown ChunkId '{poi.ChunkId}' for instance '{poi.InstanceId}'.");
        }

        string instanceId = ResolveInstanceId(poi);
        if (!usedInstanceIds.Add(instanceId))
        {
            throw new RaidLayoutValidationException($"Parish blueprint contains duplicate POI instanceId '{instanceId}'.");
        }

        int rot = NormalizeRightAngleDegrees(poi.RotationDegrees);
        return new PlacedChunk(poi, descriptor, rot);
    }

    private static string ResolveInstanceId(PlacedPoiDto poi) =>
        string.IsNullOrWhiteSpace(poi.InstanceId) ? poi.ChunkId : poi.InstanceId;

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

    private static BaseEntranceZone ResolveBaseEntrance(PlacedChunk woodlandChunk)
    {
        ChunkBaseEntranceDescriptor desc = woodlandChunk.Descriptor.BaseEntrance;
        if (desc == null || !desc.IsWoodland || desc.Radius <= 0.0f)
        {
            throw new RaidLayoutValidationException(
                $"Parish woodland chunk '{woodlandChunk.Descriptor.ChunkId}' must define a valid woodland BaseEntranceZone.");
        }

        Vec3 worldCenter = RaidLayoutPlanner.TransformPoint(
            woodlandChunk.Poi.Origin,
            woodlandChunk.NormalizedRotation,
            desc.LocalCenter);
        return new BaseEntranceZone(worldCenter, desc.Radius, desc.IsWoodland);
    }

    private static void AppendNamespacedPatrols(
        List<PatrolAiSpawnDto> target,
        IReadOnlyList<ChunkPatrolSpawnDescriptor> source,
        string instanceId,
        Vec3 origin,
        int rot,
        HashSet<string> usedPatrolIds)
    {
        for (int i = 0; i < source.Count; i++)
        {
            ChunkPatrolSpawnDescriptor p = source[i];
            string namespacedId = NamespaceId(instanceId, p.Id);
            if (!usedPatrolIds.Add(namespacedId))
            {
                throw new RaidLayoutValidationException($"Duplicate namespaced patrol actor id '{namespacedId}'.");
            }

            var waypoints = new Vec3[p.LocalWaypoints.Count];
            for (int w = 0; w < p.LocalWaypoints.Count; w++)
            {
                waypoints[w] = RaidLayoutPlanner.TransformPoint(origin, rot, p.LocalWaypoints[w]);
            }

            target.Add(new PatrolAiSpawnDto(namespacedId, RaidLayoutPlanner.TransformPoint(origin, rot, p.LocalPosition), waypoints));
        }
    }

    private static (bool HasAnchor, Vec3 WorldPos) ResolveOptionalAnchor(
        IReadOnlyList<PlacedChunk> chunks,
        string preferredInstanceId,
        Func<ChunkDescriptor, Vec3?> selector)
    {
        bool found = false;
        bool bestPreferred = false;
        Vec3 bestPos = new Vec3(0.0f, 0.0f, 0.0f);

        for (int i = 0; i < chunks.Count; i++)
        {
            PlacedChunk chunk = chunks[i];
            Vec3? localAnchor = selector(chunk.Descriptor);
            if (!localAnchor.HasValue)
            {
                continue;
            }

            bool isPreferred = string.Equals(ResolveInstanceId(chunk.Poi), preferredInstanceId, StringComparison.OrdinalIgnoreCase);
            if (!found || (isPreferred && !bestPreferred))
            {
                found = true;
                bestPreferred = isPreferred;
                bestPos = RaidLayoutPlanner.TransformPoint(chunk.Poi.Origin, chunk.NormalizedRotation, localAnchor.Value);
            }
        }

        return (found, bestPos);
    }

    private static void SortRetreatExits(List<Vec3> exits, Vec3 baseCenter)
    {
        exits.Sort((a, b) =>
        {
            int northCmp = a.Z.CompareTo(b.Z);
            if (northCmp != 0)
            {
                return northCmp;
            }

            float distA = (a.X - baseCenter.X) * (a.X - baseCenter.X) + (a.Z - baseCenter.Z) * (a.Z - baseCenter.Z);
            float distB = (b.X - baseCenter.X) * (b.X - baseCenter.X) + (b.Z - baseCenter.Z) * (b.Z - baseCenter.Z);
            return distB.CompareTo(distA);
        });
    }
}
