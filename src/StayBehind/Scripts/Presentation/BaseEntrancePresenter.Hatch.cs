using Godot;

namespace StayBehind.Presentation;

public partial class BaseEntrancePresenter
{
    public const float HatchSizeMeters = 1.5f;
    public const float HatchOpenAngleDegrees = 105.0f;
    public const float ShaftCoamingHeightMeters = 0.14f;
    public const float ShaftDepthMeters = 1.50f;

    public static float ComputeHingePitchDegrees(float openFraction)
    {
        return Mathf.Clamp(openFraction, 0.0f, 1.0f) * HatchOpenAngleDegrees;
    }

    public void SetHatchOpenFraction(float openFraction)
    {
        _hatchOpenFraction = Mathf.Clamp(openFraction, 0.0f, 1.0f);
        ApplyHatchPitch();
    }

    private void ApplyHatchPitch()
    {
        if (_hatchHingePivot != null)
        {
            _hatchHingePivot.RotationDegrees = new Vector3(
                ComputeHingePitchDegrees(_hatchOpenFraction),
                0.0f,
                0.0f);
        }
    }

    private void EnsureMarkerVisual()
    {
        if (_markerRoot != null)
        {
            return;
        }

        _markerRoot = new Node3D { Name = "BaseEntranceMarker" };

        _interactBody = new StaticBody3D
        {
            Name = "InteractBody",
            CollisionLayer = InteractablesCollisionLayer,
            CollisionMask = 0u
        };
        _interactBody.SetMeta(BaseEntranceMetaKey, true);
        _markerRoot.AddChild(_interactBody);

        _interactShape = new CollisionShape3D
        {
            Name = "InteractShape",
            Position = new Vector3(0.0f, 0.55f, 0.0f),
            Shape = new CylinderShape3D { Radius = 1.05f, Height = 1.10f }
        };
        _interactBody.AddChild(_interactShape);

        var timberMat = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.20f, 0.13f), Roughness = 0.90f };
        var turfMat = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.34f, 0.17f), Roughness = 0.94f };
        var bladeMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.42f, 0.19f), Roughness = 0.88f };
        var ironMat = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.19f, 0.20f), Metallic = 0.55f, Roughness = 0.65f };
        var voidMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.02f, 0.02f, 0.025f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Roughness = 1.0f
        };

        BuildShaftFrame(_markerRoot, timberMat, voidMat, ironMat);
        BuildHingedHatch(_markerRoot, timberMat, turfMat, bladeMat, ironMat);

        _label = new Label3D
        {
            Name = "Label3D",
            Position = new Vector3(0.0f, 1.45f, 0.0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 16,
            Modulate = new Color(0.84f, 0.96f, 0.72f),
            Text = MarkerLabelText
        };
        _markerRoot.AddChild(_label);

        AddChild(_markerRoot);
    }

    private static void BuildShaftFrame(
        Node3D root,
        StandardMaterial3D timberMat,
        StandardMaterial3D voidMat,
        StandardMaterial3D ironMat)
    {
        var shaftFrame = new Node3D { Name = "ShaftFrame" };
        float halfSpan = HatchSizeMeters * 0.5f;
        float railWidth = 0.09f;
        float railSpan = HatchSizeMeters + railWidth;
        float railOffset = halfSpan - railWidth * 0.5f;

        AddCuboidMesh(shaftFrame, "NorthRail", new Vector3(railSpan, ShaftCoamingHeightMeters, railWidth), new Vector3(0.0f, ShaftCoamingHeightMeters * 0.5f, -railOffset), timberMat);
        AddCuboidMesh(shaftFrame, "SouthRail", new Vector3(railSpan, ShaftCoamingHeightMeters, railWidth), new Vector3(0.0f, ShaftCoamingHeightMeters * 0.5f, railOffset), timberMat);
        AddCuboidMesh(shaftFrame, "WestRail", new Vector3(railWidth, ShaftCoamingHeightMeters, HatchSizeMeters - railWidth), new Vector3(-railOffset, ShaftCoamingHeightMeters * 0.5f, 0.0f), timberMat);
        AddCuboidMesh(shaftFrame, "EastRail", new Vector3(railWidth, ShaftCoamingHeightMeters, HatchSizeMeters - railWidth), new Vector3(railOffset, ShaftCoamingHeightMeters * 0.5f, 0.0f), timberMat);

        float openingSpan = HatchSizeMeters - railWidth * 2.0f;
        AddCuboidMesh(
            shaftFrame,
            "ShaftOpeningVoid",
            new Vector3(openingSpan, 0.02f, openingSpan),
            new Vector3(0.0f, 0.025f, 0.0f),
            voidMat,
            castShadows: false);

        for (int side = -1; side <= 1; side += 2)
        {
            shaftFrame.AddChild(new MeshInstance3D
            {
                Name = side < 0 ? "ShaftLadderRailLeft" : "ShaftLadderRailRight",
                Position = new Vector3(side * 0.22f, 0.07f, -0.56f),
                Mesh = new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.022f, Height = 0.11f, RadialSegments = 8 },
                MaterialOverride = ironMat
            });
        }

        shaftFrame.AddChild(new MeshInstance3D
        {
            Name = "ShaftLadderRungTop",
            Position = new Vector3(0.0f, 0.09f, -0.56f),
            RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f),
            Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.018f, Height = 0.44f, RadialSegments = 8 },
            MaterialOverride = timberMat
        });

        root.AddChild(shaftFrame);
    }

    private void BuildHingedHatch(
        Node3D root,
        StandardMaterial3D timberMat,
        StandardMaterial3D turfMat,
        StandardMaterial3D bladeMat,
        StandardMaterial3D ironMat)
    {
        float halfSpan = HatchSizeMeters * 0.5f;
        _hatchHingePivot = new Node3D
        {
            Name = "HatchHingePivot",
            Position = new Vector3(0.0f, ShaftCoamingHeightMeters, halfSpan)
        };

        for (int side = -1; side <= 1; side += 2)
        {
            _hatchHingePivot.AddChild(new MeshInstance3D
            {
                Name = side < 0 ? "HingeBarrelLeft" : "HingeBarrelRight",
                Position = new Vector3(side * 0.44f, 0.028f, 0.0f),
                RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f),
                Mesh = new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.032f, Height = 0.16f, RadialSegments = 10 },
                MaterialOverride = ironMat
            });
        }

        AddCuboidMesh(
            _hatchHingePivot,
            "HatchLid",
            new Vector3(HatchSizeMeters, 0.055f, HatchSizeMeters),
            new Vector3(0.0f, 0.0275f, -halfSpan),
            timberMat);

        AddCuboidMesh(
            _hatchHingePivot,
            "HatchGrassTop",
            new Vector3(HatchSizeMeters - 0.06f, 0.032f, HatchSizeMeters - 0.06f),
            new Vector3(0.0f, 0.070f, -halfSpan),
            turfMat);

        var tuftsRoot = new Node3D { Name = "GrassTufts" };
        float[] offsetsX = { -0.55f, -0.28f, 0.02f, 0.30f, 0.56f, -0.44f, -0.14f, 0.16f, 0.46f, -0.52f, -0.22f, 0.10f, 0.38f, 0.58f, -0.36f, -0.04f, 0.26f, 0.50f };
        float[] offsetsZ = { -0.22f, -0.34f, -0.26f, -0.38f, -0.24f, -0.62f, -0.54f, -0.68f, -0.58f, -0.94f, -0.88f, -0.98f, -0.86f, -1.04f, -1.24f, -1.18f, -1.28f, -1.22f };
        for (int i = 0; i < offsetsX.Length; i++)
        {
            float height = 0.10f + (i % 4) * 0.025f;
            tuftsRoot.AddChild(new MeshInstance3D
            {
                Name = $"GrassTuft_{i}",
                Position = new Vector3(offsetsX[i], 0.082f + height * 0.5f, offsetsZ[i]),
                RotationDegrees = new Vector3((i % 3 - 1) * 8.0f, i * 37.0f, ((i + 1) % 3 - 1) * 9.0f),
                Mesh = new PrismMesh { LeftToRight = 0.5f, Size = new Vector3(0.08f, height, 0.05f) },
                MaterialOverride = bladeMat
            });
        }
        _hatchHingePivot.AddChild(tuftsRoot);

        _hatchHingePivot.AddChild(new MeshInstance3D
        {
            Name = "HatchHandle",
            Position = new Vector3(0.0f, 0.068f, -HatchSizeMeters + 0.12f),
            RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f),
            Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.018f, Height = 0.22f, RadialSegments = 8 },
            MaterialOverride = ironMat
        });

        root.AddChild(_hatchHingePivot);
    }

    private static void AddCuboidMesh(
        Node3D parent,
        string name,
        Vector3 size,
        Vector3 position,
        Material material,
        bool castShadows = true)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Position = position,
            Mesh = BuildCuboidArrayMesh(size, Vector3.Zero),
            MaterialOverride = material,
            CastShadow = castShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    public static ArrayMesh BuildCuboidArrayMesh(Vector3 size, Vector3 centerOffset)
    {
        float hx = size.X * 0.5f;
        float hy = size.Y * 0.5f;
        float hz = size.Z * 0.5f;

        var vertices = new Vector3[24];
        var normals = new Vector3[24];
        var indices = new int[36];

        void AddFace(int faceIndex, Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int v = faceIndex * 4;
            vertices[v] = a + centerOffset;
            vertices[v + 1] = b + centerOffset;
            vertices[v + 2] = c + centerOffset;
            vertices[v + 3] = d + centerOffset;
            normals[v] = n;
            normals[v + 1] = n;
            normals[v + 2] = n;
            normals[v + 3] = n;

            int idx = faceIndex * 6;
            indices[idx] = v;
            indices[idx + 1] = v + 1;
            indices[idx + 2] = v + 2;
            indices[idx + 3] = v;
            indices[idx + 4] = v + 2;
            indices[idx + 5] = v + 3;
        }

        AddFace(0, Vector3.Up, new(-hx, hy, -hz), new(hx, hy, -hz), new(hx, hy, hz), new(-hx, hy, hz));
        AddFace(1, Vector3.Down, new(-hx, -hy, hz), new(hx, -hy, hz), new(hx, -hy, -hz), new(-hx, -hy, -hz));
        AddFace(2, Vector3.Back, new(-hx, -hy, hz), new(-hx, hy, hz), new(hx, hy, hz), new(hx, -hy, hz));
        AddFace(3, Vector3.Forward, new(hx, -hy, -hz), new(hx, hy, -hz), new(-hx, hy, -hz), new(-hx, -hy, -hz));
        AddFace(4, Vector3.Right, new(hx, -hy, hz), new(hx, hy, hz), new(hx, hy, -hz), new(hx, -hy, -hz));
        AddFace(5, Vector3.Left, new(-hx, -hy, -hz), new(-hx, hy, -hz), new(-hx, hy, hz), new(-hx, -hy, hz));

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
