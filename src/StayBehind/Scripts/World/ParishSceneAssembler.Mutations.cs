using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

public partial class ParishSceneAssembler
{
    public const string FloodlightsGroupName = "ParishFloodlights";
    public const string HeadworksLouvreNodeName = "HeadworksExhaustLouvre";
    public const string GarrisonDumpStackNodePath = "russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack";

    public static string[] ResolvePersistedOpenBreachIds(CoreBridge.OperationSessionCoordinator coordinator) =>
        coordinator?.OpenBreachIds ?? Array.Empty<string>();

    public void ApplyParishWorldMutations(
        NavigationRegion3D navigationRegion,
        ParishBlueprintDto blueprint,
        IReadOnlyCollection<string> activeFloodlightPois,
        bool isDieselLouvresOpen)
    {
        if (navigationRegion == null)
        {
            return;
        }

        SpawnActiveFloodlights(navigationRegion, blueprint, activeFloodlightPois);
        AttachHeadworksExhaustLouvre(navigationRegion, isDieselLouvresOpen);
    }

    private void SpawnActiveFloodlights(
        NavigationRegion3D navigationRegion,
        ParishBlueprintDto blueprint,
        IReadOnlyCollection<string> activeFloodlightPois)
    {
        var existingRoot = navigationRegion.GetNodeOrNull<Node>(FloodlightsGroupName);
        if (existingRoot != null && GodotObject.IsInstanceValid(existingRoot))
        {
            _assembledNodes.Remove(existingRoot);
            existingRoot.GetParent()?.RemoveChild(existingRoot);
            existingRoot.QueueFree();
        }

        if (activeFloodlightPois == null || activeFloodlightPois.Count == 0)
        {
            return;
        }

        var activeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string poiId in activeFloodlightPois)
        {
            if (!string.IsNullOrWhiteSpace(poiId))
            {
                activeIds.Add(poiId.Trim());
            }
        }

        if (activeIds.Count == 0)
        {
            return;
        }

        var poiLookup = BuildPoiPlacementLookup(blueprint);
        var floodlightsRoot = new Node3D { Name = FloodlightsGroupName };
        floodlightsRoot.SetMeta("no_building_occlusion", true);

        var ironMat = CreateSimpleStandardMaterial(new Color(0.16f, 0.17f, 0.19f), 0.7f, 0.45f, false, Colors.Black, 0.0f);
        var bulbMat = CreateSimpleStandardMaterial(new Color(1.0f, 0.94f, 0.80f), 0.1f, 0.2f, true, new Color(1.0f, 0.92f, 0.72f), 2.2f);

        foreach (string poiId in activeIds)
        {
            if (!poiLookup.TryGetValue(poiId, out PlacedPoiDto placement))
            {
                continue;
            }

            Node3D mastRoot = BuildFloodlightMastNode(poiId, placement, ironMat, bulbMat);
            floodlightsRoot.AddChild(mastRoot);
        }

        if (floodlightsRoot.GetChildCount() == 0)
        {
            floodlightsRoot.QueueFree();
            return;
        }

        navigationRegion.AddChild(floodlightsRoot);
        _assembledNodes.Add(floodlightsRoot);
    }

    private static Dictionary<string, PlacedPoiDto> BuildPoiPlacementLookup(ParishBlueprintDto blueprint)
    {
        var map = new Dictionary<string, PlacedPoiDto>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(blueprint.RussianGarrison.InstanceId))
        {
            map[blueprint.RussianGarrison.InstanceId] = blueprint.RussianGarrison;
        }

        if (blueprint.Pois != null)
        {
            for (int i = 0; i < blueprint.Pois.Length; i++)
            {
                PlacedPoiDto poi = blueprint.Pois[i];
                if (!string.IsNullOrWhiteSpace(poi.InstanceId))
                {
                    map[poi.InstanceId] = poi;
                }
            }
        }

        return map;
    }

    private static Node3D BuildFloodlightMastNode(
        string poiId,
        PlacedPoiDto placement,
        StandardMaterial3D ironMat,
        StandardMaterial3D bulbMat)
    {
        bool isSmallCottage = string.Equals(placement.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.OrdinalIgnoreCase);
        Vec3 localOffset = isSmallCottage
            ? new Vec3(-6.5f, 0.0f, 6.5f)
            : new Vec3(-11.5f, 0.0f, 11.5f);

        Vector3 mastPos = ToVector3(RaidLayoutPlanner.TransformPoint(placement.Origin, placement.RotationDegrees, localOffset));
        Vector3 yardTarget = ToVector3(placement.Origin);

        var mastRoot = new Node3D
        {
            Name = $"Floodlight_{poiId}",
            Position = mastPos
        };
        mastRoot.SetMeta("floodlight_poi_id", poiId);

        var poleMesh = new CylinderMesh
        {
            TopRadius = 0.08f,
            BottomRadius = 0.12f,
            Height = 5.2f,
            RadialSegments = 10,
            Material = ironMat
        };
        mastRoot.AddChild(new MeshInstance3D
        {
            Name = "FloodlightPole",
            Position = new Vector3(0.0f, 2.6f, 0.0f),
            Mesh = poleMesh
        });

        var lampHeadMesh = new CylinderMesh
        {
            TopRadius = 0.16f,
            BottomRadius = 0.22f,
            Height = 0.34f,
            RadialSegments = 12,
            Material = bulbMat
        };
        mastRoot.AddChild(new MeshInstance3D
        {
            Name = "FloodlightLampHead",
            Position = new Vector3(0.0f, 5.25f, 0.0f),
            Mesh = lampHeadMesh
        });

        Vector3 lightLocalPos = new(0.0f, 5.15f, 0.0f);
        Vector3 lightWorldPos = mastPos + lightLocalPos;
        Vector3 aimDir = (yardTarget - lightWorldPos).Normalized();
        if (aimDir.LengthSquared() < 0.0001f)
        {
            aimDir = new Vector3(0.0f, -0.707f, -0.707f);
        }

        var spot = new SpotLight3D
        {
            Name = "FloodlightSpot",
            Position = lightLocalPos,
            Basis = Basis.LookingAt(aimDir, Vector3.Up),
            LightColor = new Color(1.0f, 0.94f, 0.78f),
            LightEnergy = 4.5f,
            SpotRange = 28.0f,
            SpotAngle = 48.0f,
            SpotAttenuation = 1.1f,
            ShadowEnabled = false
        };
        spot.SetMeta("floodlight_poi_id", poiId);
        mastRoot.AddChild(spot);

        return mastRoot;
    }

    private static void AttachHeadworksExhaustLouvre(NavigationRegion3D navigationRegion, bool isDieselLouvresOpen)
    {
        var dumpStack = navigationRegion.GetNodeOrNull<Node3D>(GarrisonDumpStackNodePath);
        if (dumpStack == null)
        {
            return;
        }

        var existing = dumpStack.GetNodeOrNull<Node>(HeadworksLouvreNodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            dumpStack.RemoveChild(existing);
            existing.QueueFree();
        }

        float tiltDeg = isDieselLouvresOpen ? 35.0f : 0.0f;
        var louvreRoot = new Node3D
        {
            Name = HeadworksLouvreNodeName,
            Position = new Vector3(0.0f, 0.92f, 0.72f),
            RotationDegrees = new Vector3(tiltDeg, 0.0f, 0.0f)
        };
        louvreRoot.SetMeta("diesel_louvres_open", isDieselLouvresOpen);

        var shroudMat = CreateSimpleStandardMaterial(
            isDieselLouvresOpen ? new Color(0.24f, 0.21f, 0.19f) : new Color(0.16f, 0.17f, 0.18f),
            0.65f,
            0.55f,
            false,
            Colors.Black,
            0.0f);
        var ventMat = CreateSimpleStandardMaterial(
            isDieselLouvresOpen ? new Color(0.95f, 0.48f, 0.14f) : new Color(0.10f, 0.10f, 0.11f),
            0.2f,
            0.6f,
            isDieselLouvresOpen,
            new Color(1.0f, 0.45f, 0.12f),
            isDieselLouvresOpen ? 1.8f : 0.0f);

        louvreRoot.AddChild(new MeshInstance3D
        {
            Name = "ExhaustCollar",
            Position = new Vector3(0.0f, 0.0f, -0.06f),
            RotationDegrees = new Vector3(90.0f, 0.0f, 0.0f),
            Mesh = new CylinderMesh
            {
                TopRadius = 0.24f,
                BottomRadius = 0.26f,
                Height = 0.22f,
                RadialSegments = 12,
                Material = shroudMat
            }
        });

        louvreRoot.AddChild(new MeshInstance3D
        {
            Name = "VentCoreGlow",
            Position = new Vector3(0.0f, 0.0f, -0.02f),
            RotationDegrees = new Vector3(90.0f, 0.0f, 0.0f),
            Mesh = new CylinderMesh
            {
                TopRadius = 0.18f,
                BottomRadius = 0.18f,
                Height = 0.12f,
                RadialSegments = 10,
                Material = ventMat
            }
        });

        float[] slatOffsetsY = { -0.11f, 0.0f, 0.11f };
        for (int i = 0; i < slatOffsetsY.Length; i++)
        {
            louvreRoot.AddChild(new MeshInstance3D
            {
                Name = $"LouvreSlat{i}",
                Position = new Vector3(0.0f, slatOffsetsY[i], 0.08f),
                RotationDegrees = new Vector3(tiltDeg, 0.0f, 0.0f),
                Mesh = new PrismMesh
                {
                    LeftToRight = 0.5f,
                    Size = new Vector3(0.72f, 0.055f, 0.16f),
                    Material = shroudMat
                }
            });
        }

        dumpStack.AddChild(louvreRoot);
    }

    private static StandardMaterial3D CreateSimpleStandardMaterial(
        Color albedo,
        float metallic,
        float roughness,
        bool emissionEnabled,
        Color emissionColor,
        float emissionEnergy)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Metallic = metallic,
            Roughness = roughness,
            EmissionEnabled = emissionEnabled,
            Emission = emissionColor,
            EmissionEnergyMultiplier = emissionEnergy
        };
    }
}
