using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class LootInteractablePresenter
{
    public enum ContainerPropKind
    {
        WoodenCrate = 0,
        Jerrycan = 1,
        SupplyBox = 2,
        TroughCache = 3,
        PharmacyCabinet = 4,
        PharmacyShelf = 5,
        VanCargoCrate = 6,
        RelayCabinet = 7,
        CommsRelayStation = 8,
        CorpseMarkerless = 9
    }

    private readonly Dictionary<string, StandardMaterial3D> _propMaterials = new();

    public static ContainerPropKind ResolveContainerPropKind(string nodeId, string label, LootNodeKind kind)
    {
        if (kind == LootNodeKind.Corpse)
        {
            return ContainerPropKind.CorpseMarkerless;
        }

        if (kind == LootNodeKind.CommsRelay)
        {
            return ContainerPropKind.CommsRelayStation;
        }

        string normalizedId = (nodeId ?? string.Empty).Trim().ToLowerInvariant();
        string normalizedLabel = (label ?? string.Empty).Trim().ToLowerInvariant();

        switch (normalizedId)
        {
            case "loot-shed":
                return ContainerPropKind.Jerrycan;
            case "loot-barn":
                return ContainerPropKind.WoodenCrate;
            case "loot-west-yard":
                return ContainerPropKind.SupplyBox;
            case "loot-east-yard":
                return ContainerPropKind.TroughCache;
            case "loot-pharmacy-dispensary":
                return ContainerPropKind.PharmacyCabinet;
            case "loot-pharmacy-backroom":
                return ContainerPropKind.PharmacyShelf;
            case "loot-roadside-van":
                return ContainerPropKind.VanCargoCrate;
            case "loot-relay-cabinet":
                return ContainerPropKind.RelayCabinet;
        }

        if (normalizedLabel.Contains("jerrycan", StringComparison.Ordinal))
        {
            return ContainerPropKind.Jerrycan;
        }

        if (normalizedLabel.Contains("dispensary", StringComparison.Ordinal))
        {
            return ContainerPropKind.PharmacyCabinet;
        }

        if (normalizedLabel.Contains("backroom", StringComparison.Ordinal) ||
            normalizedLabel.Contains("pharmacy", StringComparison.Ordinal))
        {
            return ContainerPropKind.PharmacyShelf;
        }

        if (normalizedLabel.Contains("van", StringComparison.Ordinal))
        {
            return ContainerPropKind.VanCargoCrate;
        }

        if (normalizedLabel.Contains("relay", StringComparison.Ordinal) ||
            normalizedLabel.Contains("cabinet", StringComparison.Ordinal))
        {
            return ContainerPropKind.RelayCabinet;
        }

        if (normalizedLabel.Contains("cache", StringComparison.Ordinal) ||
            normalizedLabel.Contains("trough", StringComparison.Ordinal))
        {
            return ContainerPropKind.TroughCache;
        }

        if (normalizedLabel.Contains("crate", StringComparison.Ordinal))
        {
            return ContainerPropKind.WoodenCrate;
        }

        return ContainerPropKind.SupplyBox;
    }

    public static float ResolveLabelHeight(ContainerPropKind propKind)
    {
        return propKind switch
        {
            ContainerPropKind.PharmacyCabinet => 1.38f,
            ContainerPropKind.PharmacyShelf => 1.42f,
            ContainerPropKind.RelayCabinet => 1.42f,
            ContainerPropKind.CommsRelayStation => 2.05f,
            ContainerPropKind.VanCargoCrate => 1.12f,
            _ => 1.05f
        };
    }

    private StandardMaterial3D GetPropMaterial(string key, Color color, float roughness, float metallic = 0.0f)
    {
        if (_propMaterials.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = roughness,
            Metallic = metallic
        };
        _propMaterials[key] = mat;
        return mat;
    }

    private Node3D BuildLootPropVisual(LootNodeSnapshotDto dto)
    {
        var propKind = ResolveContainerPropKind(dto.Id, dto.Label, dto.Kind);
        var propRoot = new Node3D { Name = "PropVisual" };

        switch (propKind)
        {
            case ContainerPropKind.Jerrycan:
                PopulateJerrycanProp(propRoot);
                break;
            case ContainerPropKind.WoodenCrate:
                PopulateWoodenCrateProp(propRoot);
                break;
            case ContainerPropKind.SupplyBox:
                PopulateSupplyBoxProp(propRoot);
                break;
            case ContainerPropKind.TroughCache:
                PopulateTroughCacheProp(propRoot);
                break;
            case ContainerPropKind.PharmacyCabinet:
                PopulatePharmacyCabinetProp(propRoot);
                break;
            case ContainerPropKind.PharmacyShelf:
                PopulatePharmacyShelfProp(propRoot);
                break;
            case ContainerPropKind.VanCargoCrate:
                PopulateVanCargoCrateProp(propRoot);
                break;
            case ContainerPropKind.RelayCabinet:
                PopulateRelayCabinetProp(propRoot);
                break;
            case ContainerPropKind.CommsRelayStation:
                PopulateCommsRelayStationProp(propRoot);
                break;
        }

        return propRoot;
    }

    private Node3D BuildTacticalFixturePropVisual(TacticalFixtureSnapshotDto fixture)
    {
        var propRoot = new Node3D { Name = "PropVisual" };
        var markerSteel = GetPropMaterial("breach_steel", new Color(0.28f, 0.30f, 0.33f), 0.45f, 0.60f);
        var hazardAmber = GetPropMaterial("hazard_amber", new Color(0.86f, 0.66f, 0.18f), 0.50f);

        if (fixture.Kind == TacticalFixtureKind.LockedDoorBreach)
        {
            AddPart(propRoot, "LatchPlate", BuildCuboidMesh(new Vector3(0.16f, 0.24f, 0.06f)), new Vector3(0.0f, 0.92f, 0.0f), markerSteel);
            AddPart(propRoot, "PadlockShackle", new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.045f, Height = 0.10f, RadialSegments = 10 }, new Vector3(0.0f, 0.86f, 0.04f), hazardAmber);
        }
        else if (fixture.Kind == TacticalFixtureKind.ExteriorPe8Target || fixture.Kind == TacticalFixtureKind.InteriorThermiteTarget)
        {
            var sabotageRed = GetPropMaterial("sabotage_red", new Color(0.84f, 0.24f, 0.18f), 0.45f);
            AddPart(propRoot, "TargetCollar", new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.20f, Height = 0.10f, RadialSegments = 12 }, new Vector3(0.0f, 0.05f, 0.0f), markerSteel);
            AddPart(propRoot, "TargetMarker", BuildCuboidMesh(new Vector3(0.18f, 0.18f, 0.18f)), new Vector3(0.0f, 0.20f, 0.0f), sabotageRed);
        }
        else
        {
            AddPart(propRoot, "WireMarkerStake", new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.035f, Height = 0.92f, RadialSegments = 10 }, new Vector3(0.0f, 0.46f, 0.0f), markerSteel);
            AddPart(propRoot, "CutTag", BuildCuboidMesh(new Vector3(0.18f, 0.10f, 0.03f)), new Vector3(0.0f, 0.88f, 0.0f), hazardAmber);
        }

        return propRoot;
    }

    private void PopulateJerrycanProp(Node3D root)
    {
        var oliveSteel = GetPropMaterial("jerry_olive", new Color(0.24f, 0.31f, 0.17f), 0.56f, 0.25f);
        var fuelRed = GetPropMaterial("jerry_red", new Color(0.58f, 0.17f, 0.14f), 0.52f, 0.25f);
        var gunmetal = GetPropMaterial("gunmetal", new Color(0.16f, 0.17f, 0.19f), 0.42f, 0.68f);

        // Primary upright 20L olive steel jerrycan
        var primary = new Node3D
        {
            Name = "PrimaryJerrycan",
            Position = new Vector3(-0.12f, 0.0f, 0.02f),
            RotationDegrees = new Vector3(0.0f, 18.0f, 0.0f)
        };
        AddPart(primary, "Body", BuildCuboidMesh(new Vector3(0.34f, 0.40f, 0.18f)), new Vector3(0.0f, 0.20f, 0.0f), oliveSteel);
        AddPart(primary, "Shoulder", BuildTaperedTopMesh(new Vector3(0.34f, 0.06f, 0.18f), new Vector3(0.28f, 0.0f, 0.14f)), new Vector3(0.0f, 0.43f, 0.0f), oliveSteel);
        AddPart(primary, "HandleRear", BuildCuboidMesh(new Vector3(0.18f, 0.06f, 0.04f)), new Vector3(-0.04f, 0.49f, 0.0f), oliveSteel);
        AddPart(primary, "Spout", new CylinderMesh { TopRadius = 0.028f, BottomRadius = 0.032f, Height = 0.08f, RadialSegments = 10 }, new Vector3(0.10f, 0.48f, 0.0f), gunmetal, new Vector3(0.0f, 0.0f, -25.0f));
        AddPart(primary, "Rib", BuildCuboidMesh(new Vector3(0.22f, 0.24f, 0.20f)), new Vector3(0.0f, 0.20f, 0.0f), gunmetal);
        root.AddChild(primary);

        // Secondary weathered red fuel reserve can angled beside it
        var reserve = new Node3D
        {
            Name = "ReserveJerrycan",
            Position = new Vector3(0.18f, 0.0f, -0.04f),
            RotationDegrees = new Vector3(0.0f, -28.0f, 0.0f)
        };
        AddPart(reserve, "Body", BuildCuboidMesh(new Vector3(0.28f, 0.34f, 0.16f)), new Vector3(0.0f, 0.17f, 0.0f), fuelRed);
        AddPart(reserve, "Shoulder", BuildTaperedTopMesh(new Vector3(0.28f, 0.05f, 0.16f), new Vector3(0.22f, 0.0f, 0.12f)), new Vector3(0.0f, 0.365f, 0.0f), fuelRed);
        AddPart(reserve, "Handle", BuildCuboidMesh(new Vector3(0.14f, 0.05f, 0.035f)), new Vector3(-0.03f, 0.415f, 0.0f), fuelRed);
        AddPart(reserve, "Cap", new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.028f, Height = 0.06f, RadialSegments = 10 }, new Vector3(0.08f, 0.41f, 0.0f), gunmetal, new Vector3(0.0f, 0.0f, -20.0f));
        root.AddChild(reserve);
    }

    private void PopulateWoodenCrateProp(Node3D root)
    {
        var oakLight = GetPropMaterial("crate_timber", new Color(0.50f, 0.36f, 0.21f), 0.86f);
        var oakDark = GetPropMaterial("crate_inner", new Color(0.31f, 0.21f, 0.12f), 0.90f);
        var iron = GetPropMaterial("iron_clasp", new Color(0.18f, 0.19f, 0.21f), 0.55f, 0.60f);

        // Recessed inner plank body
        AddPart(root, "InnerCore", BuildCuboidMesh(new Vector3(0.76f, 0.46f, 0.54f)), new Vector3(0.0f, 0.26f, 0.0f), oakDark);

        // Bottom skid runners
        AddPart(root, "SkidLeft", BuildCuboidMesh(new Vector3(0.10f, 0.05f, 0.60f)), new Vector3(-0.30f, 0.025f, 0.0f), oakLight);
        AddPart(root, "SkidRight", BuildCuboidMesh(new Vector3(0.10f, 0.05f, 0.60f)), new Vector3(0.30f, 0.025f, 0.0f), oakLight);

        // Corner timber posts
        foreach (float sx in new[] { -0.37f, 0.37f })
        {
            foreach (float sz in new[] { -0.26f, 0.26f })
            {
                AddPart(root, $"CornerPost_{sx:F2}_{sz:F2}", BuildCuboidMesh(new Vector3(0.08f, 0.48f, 0.08f)), new Vector3(sx, 0.28f, sz), oakLight);
            }
        }

        // Top & bottom perimeter frame rails + top plank lid slats
        AddPart(root, "LidFrameFront", BuildCuboidMesh(new Vector3(0.84f, 0.06f, 0.08f)), new Vector3(0.0f, 0.52f, 0.26f), oakLight);
        AddPart(root, "LidFrameBack", BuildCuboidMesh(new Vector3(0.84f, 0.06f, 0.08f)), new Vector3(0.0f, 0.52f, -0.26f), oakLight);
        AddPart(root, "LidPlanks", BuildCuboidMesh(new Vector3(0.78f, 0.04f, 0.46f)), new Vector3(0.0f, 0.52f, 0.0f), oakLight);
        AddPart(root, "RailFrontBot", BuildCuboidMesh(new Vector3(0.84f, 0.07f, 0.06f)), new Vector3(0.0f, 0.09f, 0.27f), oakLight);
        AddPart(root, "RailBackBot", BuildCuboidMesh(new Vector3(0.84f, 0.07f, 0.06f)), new Vector3(0.0f, 0.09f, -0.27f), oakLight);

        // Diagonal cross-braces on front and back
        AddPart(root, "CrossFront", BuildCuboidMesh(new Vector3(0.72f, 0.06f, 0.03f)), new Vector3(0.0f, 0.29f, 0.28f), oakLight, new Vector3(0.0f, 0.0f, 28.0f));
        AddPart(root, "CrossBack", BuildCuboidMesh(new Vector3(0.72f, 0.06f, 0.03f)), new Vector3(0.0f, 0.29f, -0.28f), oakLight, new Vector3(0.0f, 0.0f, -28.0f));

        // Iron lid hinges/clasps
        AddPart(root, "ClaspLeft", BuildCuboidMesh(new Vector3(0.06f, 0.10f, 0.04f)), new Vector3(-0.22f, 0.48f, 0.29f), iron);
        AddPart(root, "ClaspRight", BuildCuboidMesh(new Vector3(0.06f, 0.10f, 0.04f)), new Vector3(0.22f, 0.48f, 0.29f), iron);
    }

    private void PopulateSupplyBoxProp(Node3D root)
    {
        var oliveBody = GetPropMaterial("mil_olive_body", new Color(0.23f, 0.30f, 0.17f), 0.64f, 0.18f);
        var oliveLid = GetPropMaterial("mil_olive_lid", new Color(0.18f, 0.24f, 0.14f), 0.58f, 0.22f);
        var stencilYellow = GetPropMaterial("ordnance_stencil", new Color(0.70f, 0.63f, 0.34f), 0.72f);
        var brass = GetPropMaterial("brass_latch", new Color(0.56f, 0.46f, 0.22f), 0.38f, 0.65f);
        var skidWood = GetPropMaterial("crate_inner", new Color(0.31f, 0.21f, 0.12f), 0.90f);

        // Low timber pallet skid
        AddPart(root, "Skid", BuildCuboidMesh(new Vector3(0.76f, 0.05f, 0.50f)), new Vector3(0.0f, 0.025f, 0.0f), skidWood);

        // Main military ammo/supply chest
        AddPart(root, "ChestBody", BuildCuboidMesh(new Vector3(0.70f, 0.30f, 0.44f)), new Vector3(0.0f, 0.20f, 0.0f), oliveBody);
        AddPart(root, "ChestLid", BuildCuboidMesh(new Vector3(0.74f, 0.08f, 0.48f)), new Vector3(0.0f, 0.39f, 0.0f), oliveLid);
        AddPart(root, "LidRib", BuildCuboidMesh(new Vector3(0.58f, 0.025f, 0.34f)), new Vector3(0.0f, 0.44f, 0.0f), oliveBody);

        // Stenciled ordnance stripe & brass front latches
        AddPart(root, "OrdnanceStripe", BuildCuboidMesh(new Vector3(0.14f, 0.028f, 0.49f)), new Vector3(-0.18f, 0.395f, 0.0f), stencilYellow);
        AddPart(root, "LatchLeft", BuildCuboidMesh(new Vector3(0.05f, 0.10f, 0.03f)), new Vector3(-0.20f, 0.34f, 0.235f), brass);
        AddPart(root, "LatchRight", BuildCuboidMesh(new Vector3(0.05f, 0.10f, 0.03f)), new Vector3(0.20f, 0.34f, 0.235f), brass);

        // Side carry handles
        AddPart(root, "HandleLeft", BuildCuboidMesh(new Vector3(0.04f, 0.05f, 0.18f)), new Vector3(-0.36f, 0.24f, 0.0f), brass);
        AddPart(root, "HandleRight", BuildCuboidMesh(new Vector3(0.04f, 0.05f, 0.18f)), new Vector3(0.36f, 0.24f, 0.0f), brass);
    }

    private void PopulateTroughCacheProp(Node3D root)
    {
        var tarpCanvas = GetPropMaterial("tarp_canvas", new Color(0.30f, 0.33f, 0.22f), 0.88f);
        var webbing = GetPropMaterial("webbing_strap", new Color(0.16f, 0.15f, 0.13f), 0.85f);
        var gearCase = GetPropMaterial("gear_case", new Color(0.19f, 0.24f, 0.20f), 0.56f, 0.25f);
        var fuelRed = GetPropMaterial("jerry_red", new Color(0.58f, 0.17f, 0.14f), 0.52f, 0.25f);
        var gunmetal = GetPropMaterial("gunmetal", new Color(0.16f, 0.17f, 0.19f), 0.42f, 0.68f);

        // Draped waterproof tarpaulin pack bundle
        AddPart(root, "TarpBase", BuildTaperedTopMesh(new Vector3(0.76f, 0.32f, 0.52f), new Vector3(0.58f, 0.0f, 0.36f)), new Vector3(-0.04f, 0.16f, 0.0f), tarpCanvas);
        AddPart(root, "Strap1", BuildCuboidMesh(new Vector3(0.06f, 0.33f, 0.44f)), new Vector3(-0.20f, 0.17f, 0.0f), webbing);
        AddPart(root, "Strap2", BuildCuboidMesh(new Vector3(0.06f, 0.33f, 0.44f)), new Vector3(0.10f, 0.17f, 0.0f), webbing);

        // Hard demolition/battery equipment case strapped beside the tarp
        AddPart(root, "DemoCase", BuildCuboidMesh(new Vector3(0.34f, 0.24f, 0.28f)), new Vector3(0.16f, 0.22f, 0.14f), gearCase, new Vector3(0.0f, 14.0f, 0.0f));
        AddPart(root, "SpareFuelTin", BuildCuboidMesh(new Vector3(0.18f, 0.28f, 0.14f)), new Vector3(0.30f, 0.14f, -0.14f), fuelRed, new Vector3(0.0f, -20.0f, 0.0f));
        AddPart(root, "TinCap", new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.024f, Height = 0.05f, RadialSegments = 8 }, new Vector3(0.32f, 0.30f, -0.14f), gunmetal);
    }

    private void PopulatePharmacyCabinetProp(Node3D root)
    {
        var enamelWhite = GetPropMaterial("pharma_white", new Color(0.86f, 0.87f, 0.85f), 0.38f, 0.10f);
        var plinthGrey = GetPropMaterial("pharma_plinth", new Color(0.30f, 0.33f, 0.36f), 0.55f, 0.35f);
        var crossRed = GetPropMaterial("pharma_red", new Color(0.76f, 0.16f, 0.16f), 0.45f);
        var chrome = GetPropMaterial("chrome", new Color(0.68f, 0.71f, 0.74f), 0.24f, 0.82f);

        AddPart(root, "Plinth", BuildCuboidMesh(new Vector3(0.74f, 0.08f, 0.42f)), new Vector3(0.0f, 0.04f, 0.0f), plinthGrey);
        AddPart(root, "CabinetBody", BuildCuboidMesh(new Vector3(0.76f, 0.94f, 0.44f)), new Vector3(0.0f, 0.55f, 0.0f), enamelWhite);
        AddPart(root, "TopLip", BuildCuboidMesh(new Vector3(0.80f, 0.05f, 0.48f)), new Vector3(0.0f, 1.045f, 0.0f), enamelWhite);
        AddPart(root, "DoorSeam", BuildCuboidMesh(new Vector3(0.02f, 0.86f, 0.02f)), new Vector3(0.0f, 0.55f, 0.22f), plinthGrey);
        AddPart(root, "HandleLeft", BuildCuboidMesh(new Vector3(0.025f, 0.14f, 0.03f)), new Vector3(-0.06f, 0.55f, 0.23f), chrome);
        AddPart(root, "HandleRight", BuildCuboidMesh(new Vector3(0.025f, 0.14f, 0.03f)), new Vector3(0.06f, 0.55f, 0.23f), chrome);

        // Front and top red medical crosses so the cabinet reads from every camera angle
        AddPart(root, "FrontCrossV", BuildCuboidMesh(new Vector3(0.07f, 0.24f, 0.02f)), new Vector3(0.0f, 0.82f, 0.225f), crossRed);
        AddPart(root, "FrontCrossH", BuildCuboidMesh(new Vector3(0.24f, 0.07f, 0.02f)), new Vector3(0.0f, 0.82f, 0.225f), crossRed);
        AddPart(root, "TopCrossV", BuildCuboidMesh(new Vector3(0.08f, 0.02f, 0.24f)), new Vector3(0.0f, 1.075f, 0.0f), crossRed);
        AddPart(root, "TopCrossH", BuildCuboidMesh(new Vector3(0.24f, 0.02f, 0.08f)), new Vector3(0.0f, 1.075f, 0.0f), crossRed);
    }

    private void PopulatePharmacyShelfProp(Node3D root)
    {
        var rackSteel = GetPropMaterial("rack_steel", new Color(0.38f, 0.41f, 0.44f), 0.48f, 0.55f);
        var enamelWhite = GetPropMaterial("pharma_white", new Color(0.86f, 0.87f, 0.85f), 0.38f, 0.10f);
        var crossRed = GetPropMaterial("pharma_red", new Color(0.76f, 0.16f, 0.16f), 0.45f);
        var bottleAmber = GetPropMaterial("bottle_amber", new Color(0.52f, 0.28f, 0.10f), 0.26f);
        var bottleBlue = GetPropMaterial("bottle_blue", new Color(0.20f, 0.38f, 0.60f), 0.28f);

        // 4 steel corner uprights
        foreach (float sx in new[] { -0.40f, 0.40f })
        {
            foreach (float sz in new[] { -0.18f, 0.18f })
            {
                AddPart(root, $"Post_{sx:F2}_{sz:F2}", BuildCuboidMesh(new Vector3(0.04f, 1.06f, 0.04f)), new Vector3(sx, 0.53f, sz), rackSteel);
            }
        }

        // 3 horizontal steel shelves
        AddPart(root, "ShelfLow", BuildCuboidMesh(new Vector3(0.86f, 0.04f, 0.42f)), new Vector3(0.0f, 0.12f, 0.0f), rackSteel);
        AddPart(root, "ShelfMid", BuildCuboidMesh(new Vector3(0.86f, 0.04f, 0.42f)), new Vector3(0.0f, 0.54f, 0.0f), rackSteel);
        AddPart(root, "ShelfTop", BuildCuboidMesh(new Vector3(0.86f, 0.04f, 0.42f)), new Vector3(0.0f, 0.96f, 0.0f), rackSteel);

        // Medical cartons & bottles on shelves
        AddPart(root, "MedBoxLow", BuildCuboidMesh(new Vector3(0.32f, 0.22f, 0.28f)), new Vector3(-0.18f, 0.25f, 0.0f), enamelWhite);
        AddPart(root, "MedBoxLowStripe", BuildCuboidMesh(new Vector3(0.10f, 0.10f, 0.29f)), new Vector3(-0.18f, 0.25f, 0.0f), crossRed);
        AddPart(root, "MedBoxMid", BuildCuboidMesh(new Vector3(0.34f, 0.20f, 0.28f)), new Vector3(0.16f, 0.66f, 0.0f), enamelWhite);
        AddPart(root, "MedBoxTop", BuildCuboidMesh(new Vector3(0.28f, 0.16f, 0.26f)), new Vector3(-0.18f, 1.06f, 0.0f), enamelWhite);
        AddPart(root, "TopCrossH", BuildCuboidMesh(new Vector3(0.14f, 0.02f, 0.05f)), new Vector3(-0.18f, 1.145f, 0.0f), crossRed);
        AddPart(root, "TopCrossV", BuildCuboidMesh(new Vector3(0.05f, 0.02f, 0.14f)), new Vector3(-0.18f, 1.145f, 0.0f), crossRed);

        AddPart(root, "Bottle1", new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.05f, Height = 0.18f, RadialSegments = 10 }, new Vector3(0.14f, 1.07f, 0.05f), bottleAmber);
        AddPart(root, "Bottle2", new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.045f, Height = 0.16f, RadialSegments = 10 }, new Vector3(0.26f, 1.06f, -0.04f), bottleBlue);
        AddPart(root, "Bottle3", new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.05f, Height = 0.18f, RadialSegments = 10 }, new Vector3(-0.20f, 0.65f, 0.04f), bottleBlue);
    }

    private void PopulateVanCargoCrateProp(Node3D root)
    {
        var vanSlate = GetPropMaterial("van_slate", new Color(0.26f, 0.30f, 0.34f), 0.54f, 0.35f);
        var bumperRubber = GetPropMaterial("rubber_dark", new Color(0.14f, 0.15f, 0.16f), 0.85f);
        var hazardAmber = GetPropMaterial("hazard_amber", new Color(0.82f, 0.64f, 0.16f), 0.52f);
        var batteryBlue = GetPropMaterial("battery_pack", new Color(0.20f, 0.35f, 0.50f), 0.45f, 0.25f);
        var gunmetal = GetPropMaterial("gunmetal", new Color(0.16f, 0.17f, 0.19f), 0.42f, 0.68f);

        // Ruggedized utility/van battery & equipment trunk
        AddPart(root, "BaseBumpers", BuildCuboidMesh(new Vector3(0.86f, 0.08f, 0.58f)), new Vector3(0.0f, 0.04f, 0.0f), bumperRubber);
        AddPart(root, "TrunkBody", BuildCuboidMesh(new Vector3(0.80f, 0.38f, 0.52f)), new Vector3(0.0f, 0.27f, 0.0f), vanSlate);
        AddPart(root, "TrunkLid", BuildCuboidMesh(new Vector3(0.84f, 0.08f, 0.56f)), new Vector3(0.0f, 0.50f, 0.0f), vanSlate);
        AddPart(root, "HazardBand", BuildCuboidMesh(new Vector3(0.82f, 0.06f, 0.54f)), new Vector3(0.0f, 0.36f, 0.0f), hazardAmber);
        AddPart(root, "Latch1", BuildCuboidMesh(new Vector3(0.06f, 0.10f, 0.03f)), new Vector3(-0.22f, 0.44f, 0.275f), gunmetal);
        AddPart(root, "Latch2", BuildCuboidMesh(new Vector3(0.06f, 0.10f, 0.03f)), new Vector3(0.22f, 0.44f, 0.275f), gunmetal);

        // Exposed battery pack & jumper terminal coil seated on top
        AddPart(root, "BatteryCell", BuildCuboidMesh(new Vector3(0.26f, 0.14f, 0.20f)), new Vector3(-0.16f, 0.61f, 0.02f), batteryBlue);
        AddPart(root, "TerminalA", new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.04f, RadialSegments = 8 }, new Vector3(-0.22f, 0.70f, 0.02f), gunmetal);
        AddPart(root, "TerminalB", new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.04f, RadialSegments = 8 }, new Vector3(-0.10f, 0.70f, 0.02f), hazardAmber);
    }

    private void PopulateRelayCabinetProp(Node3D root)
    {
        var cabinetGrey = GetPropMaterial("relay_cab_grey", new Color(0.35f, 0.39f, 0.37f), 0.50f, 0.45f);
        var concretePad = GetPropMaterial("concrete_pad", new Color(0.48f, 0.49f, 0.47f), 0.90f);
        var louverDark = GetPropMaterial("gunmetal", new Color(0.16f, 0.17f, 0.19f), 0.42f, 0.68f);
        var hazardAmber = GetPropMaterial("hazard_amber", new Color(0.82f, 0.64f, 0.16f), 0.52f);

        AddPart(root, "ConcretePlinth", BuildCuboidMesh(new Vector3(0.78f, 0.10f, 0.54f)), new Vector3(0.0f, 0.05f, 0.0f), concretePad);
        AddPart(root, "CabinetBody", BuildCuboidMesh(new Vector3(0.70f, 0.90f, 0.46f)), new Vector3(0.0f, 0.55f, 0.0f), cabinetGrey);
        AddPart(root, "RainHood", BuildTaperedTopMesh(new Vector3(0.76f, 0.08f, 0.52f), new Vector3(0.68f, 0.0f, 0.44f)), new Vector3(0.0f, 1.04f, 0.0f), cabinetGrey);
        AddPart(root, "Louvers", BuildCuboidMesh(new Vector3(0.44f, 0.18f, 0.02f)), new Vector3(0.0f, 0.32f, 0.235f), louverDark);
        AddPart(root, "DoorHandle", BuildCuboidMesh(new Vector3(0.04f, 0.14f, 0.04f)), new Vector3(0.24f, 0.58f, 0.24f), louverDark);
        AddPart(root, "WarningPlate", BuildCuboidMesh(new Vector3(0.16f, 0.12f, 0.02f)), new Vector3(-0.14f, 0.78f, 0.235f), hazardAmber);
        AddPart(root, "ConduitPipe", new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.032f, Height = 0.65f, RadialSegments = 10 }, new Vector3(-0.37f, 0.45f, -0.10f), louverDark);
    }

    private void PopulateCommsRelayStationProp(Node3D root)
    {
        var rackOlive = GetPropMaterial("mil_olive_body", new Color(0.23f, 0.30f, 0.17f), 0.54f, 0.32f);
        var consoleDark = GetPropMaterial("gunmetal", new Color(0.16f, 0.17f, 0.19f), 0.42f, 0.68f);
        var concretePad = GetPropMaterial("concrete_pad", new Color(0.48f, 0.49f, 0.47f), 0.90f);
        var chrome = GetPropMaterial("chrome", new Color(0.68f, 0.71f, 0.74f), 0.24f, 0.82f);

        AddPart(root, "BasePad", BuildCuboidMesh(new Vector3(0.92f, 0.10f, 0.68f)), new Vector3(0.0f, 0.05f, 0.0f), concretePad);
        AddPart(root, "TransceiverRack", BuildCuboidMesh(new Vector3(0.80f, 0.92f, 0.56f)), new Vector3(0.0f, 0.56f, 0.0f), rackOlive);
        AddPart(root, "ControlFace", BuildCuboidMesh(new Vector3(0.68f, 0.40f, 0.04f)), new Vector3(0.0f, 0.72f, 0.285f), consoleDark);
        AddPart(root, "Dial1", new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.03f, RadialSegments = 12 }, new Vector3(-0.18f, 0.78f, 0.305f), chrome, new Vector3(90.0f, 0.0f, 0.0f));
        AddPart(root, "Dial2", new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.03f, RadialSegments = 12 }, new Vector3(0.0f, 0.78f, 0.305f), chrome, new Vector3(90.0f, 0.0f, 0.0f));
        AddPart(root, "AntennaMast", new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.035f, Height = 0.92f, RadialSegments = 10 }, new Vector3(0.30f, 1.44f, -0.18f), chrome);
        AddPart(root, "BeaconCollar", new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.16f, Height = 0.08f, RadialSegments = 12 }, new Vector3(-0.14f, 1.06f, 0.0f), consoleDark);

        // Status beacon named MarkerMesh so Present(...) dynamically updates locked/ready/rigged state color
        var beacon = new MeshInstance3D
        {
            Name = "MarkerMesh",
            Position = new Vector3(-0.14f, 1.20f, 0.0f),
            Mesh = CreateRelayBeaconMesh(),
            MaterialOverride = _relayLockedMaterial
        };
        root.AddChild(beacon);
    }

    private static void AddPart(
        Node3D parent,
        string name,
        Mesh mesh,
        Vector3 position,
        Material material,
        Vector3? rotationDegrees = null)
    {
        var part = new MeshInstance3D
        {
            Name = name,
            Position = position,
            Mesh = mesh,
            MaterialOverride = material
        };
        if (rotationDegrees.HasValue)
        {
            part.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(part);
    }

    private static ArrayMesh BuildCuboidMesh(Vector3 size)
    {
        return BuildTaperedTopMesh(size, size);
    }

    private static ArrayMesh BuildTaperedTopMesh(Vector3 bottomSize, Vector3 topSize)
    {
        float bx = bottomSize.X * 0.5f;
        float bz = bottomSize.Z * 0.5f;
        float tx = topSize.X * 0.5f;
        float tz = topSize.Z * 0.5f;
        float hy = bottomSize.Y * 0.5f;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var t0 = new Vector3(-tx, hy, -tz);
        var t1 = new Vector3(tx, hy, -tz);
        var t2 = new Vector3(tx, hy, tz);
        var t3 = new Vector3(-tx, hy, tz);

        var b0 = new Vector3(-bx, -hy, -bz);
        var b1 = new Vector3(bx, -hy, -bz);
        var b2 = new Vector3(bx, -hy, bz);
        var b3 = new Vector3(-bx, -hy, bz);

        // Top (+Y) & Bottom (-Y)
        AddQuad(st, t0, t1, t2, t3, Vector3.Up);
        AddQuad(st, b3, b2, b1, b0, Vector3.Down);

        // Front (+Z) & Back (-Z)
        AddQuad(st, t3, t2, b2, b3, ComputeFaceNormal(t3, t2, b2));
        AddQuad(st, t1, t0, b0, b1, ComputeFaceNormal(t1, t0, b0));

        // Right (+X) & Left (-X)
        AddQuad(st, t2, t1, b1, b2, ComputeFaceNormal(t2, t1, b1));
        AddQuad(st, t0, t3, b3, b0, ComputeFaceNormal(t0, t3, b3));

        return st.Commit();
    }

    private static Vector3 ComputeFaceNormal(Vector3 a, Vector3 b, Vector3 c)
    {
        // Godot CW front face: (c - a) x (b - a) points outward
        Vector3 n = (c - a).Cross(b - a);
        return n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;
    }

    private static void AddQuad(SurfaceTool st, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
    {
        st.SetNormal(normal);
        st.SetUV(new Vector2(0.0f, 0.0f));
        st.AddVertex(p0);
        st.SetUV(new Vector2(1.0f, 0.0f));
        st.AddVertex(p1);
        st.SetUV(new Vector2(1.0f, 1.0f));
        st.AddVertex(p2);

        st.SetUV(new Vector2(0.0f, 0.0f));
        st.AddVertex(p0);
        st.SetUV(new Vector2(1.0f, 1.0f));
        st.AddVertex(p2);
        st.SetUV(new Vector2(0.0f, 1.0f));
        st.AddVertex(p3);
    }
}
