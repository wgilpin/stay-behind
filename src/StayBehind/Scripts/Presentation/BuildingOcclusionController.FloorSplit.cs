using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class BuildingOcclusionController
{
    public const float FloorTriangleMaxY = 0.05f;
    private const string OpaqueFloorSuffix = "_OpaqueFloor";

    /// <summary>
    /// Separates triangle indices into floor faces (all vertices at or below
    /// <paramref name="maxFloorY"/> in building-local space) and remaining wall/structure faces.
    /// </summary>
    public static void PartitionFloorAndWallTriangles(
        float[] vertexY,
        int[] triangleIndices,
        float maxFloorY,
        out int[] floorIndices,
        out int[] wallIndices)
    {
        if (vertexY == null || vertexY.Length == 0)
        {
            floorIndices = Array.Empty<int>();
            wallIndices = Array.Empty<int>();
            return;
        }

        int indexCount = triangleIndices != null ? triangleIndices.Length : vertexY.Length;
        if (indexCount < 3)
        {
            floorIndices = Array.Empty<int>();
            wallIndices = Array.Empty<int>();
            return;
        }

        var floorList = new List<int>(indexCount / 4);
        var wallList = new List<int>(indexCount);

        for (int t = 0; t + 2 < indexCount; t += 3)
        {
            int i0 = triangleIndices != null ? triangleIndices[t] : t;
            int i1 = triangleIndices != null ? triangleIndices[t + 1] : t + 1;
            int i2 = triangleIndices != null ? triangleIndices[t + 2] : t + 2;

            if ((uint)i0 >= (uint)vertexY.Length ||
                (uint)i1 >= (uint)vertexY.Length ||
                (uint)i2 >= (uint)vertexY.Length)
            {
                continue;
            }

            if (vertexY[i0] <= maxFloorY &&
                vertexY[i1] <= maxFloorY &&
                vertexY[i2] <= maxFloorY)
            {
                floorList.Add(i0);
                floorList.Add(i1);
                floorList.Add(i2);
            }
            else
            {
                wallList.Add(i0);
                wallList.Add(i1);
                wallList.Add(i2);
            }
        }

        floorIndices = floorList.ToArray();
        wallIndices = wallList.ToArray();
    }

    private static void SplitOpaqueFloorMeshes(
        List<MeshInstance3D> occludableMeshes,
        List<MeshInstance3D> roofMeshes)
    {
        var roofSet = new HashSet<MeshInstance3D>(roofMeshes);

        for (int i = occludableMeshes.Count - 1; i >= 0; i--)
        {
            var meshInstance = occludableMeshes[i];
            if (meshInstance == null ||
                !IsInstanceValid(meshInstance) ||
                roofSet.Contains(meshInstance))
            {
                continue;
            }

            if (meshInstance.Name.ToString().EndsWith(OpaqueFloorSuffix, StringComparison.Ordinal))
            {
                occludableMeshes.RemoveAt(i);
                continue;
            }

            if (meshInstance.Mesh is not ArrayMesh sourceMesh)
            {
                continue;
            }

            int surfaceCount = sourceMesh.GetSurfaceCount();
            if (surfaceCount == 0)
            {
                continue;
            }

            bool hasAnyFloor = false;
            bool hasAnyWall = false;
            var splitSurfaces = new List<(Godot.Collections.Array Arrays, Material Material, int[] FloorIndices, int[] WallIndices)>(surfaceCount);

            for (int s = 0; s < surfaceCount; s++)
            {
                if (sourceMesh.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles)
                {
                    hasAnyWall = true;
                    continue;
                }

                var arrays = sourceMesh.SurfaceGetArrays(s);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (vertices == null || vertices.Length == 0)
                {
                    continue;
                }

                var vertexY = new float[vertices.Length];
                for (int v = 0; v < vertices.Length; v++)
                {
                    vertexY[v] = vertices[v].Y;
                }

                var rawIndicesVar = arrays[(int)Mesh.ArrayType.Index];
                int[] rawIndices = rawIndicesVar.VariantType == Variant.Type.Nil
                    ? null
                    : rawIndicesVar.AsInt32Array();

                PartitionFloorAndWallTriangles(
                    vertexY,
                    rawIndices,
                    FloorTriangleMaxY,
                    out var floorIndices,
                    out var wallIndices);

                if (floorIndices.Length > 0)
                {
                    hasAnyFloor = true;
                }

                if (wallIndices.Length > 0)
                {
                    hasAnyWall = true;
                }

                var mat = meshInstance.GetActiveMaterial(s) ?? sourceMesh.SurfaceGetMaterial(s);
                splitSurfaces.Add((arrays, mat, floorIndices, wallIndices));
            }

            if (!hasAnyFloor)
            {
                continue;
            }

            if (!hasAnyWall)
            {
                meshInstance.Transparency = 0.0f;
                meshInstance.SetInstanceShaderParameter(OcclusionOpacityShaderParam, 1.0f);
                occludableMeshes.RemoveAt(i);
                continue;
            }

            var parent = meshInstance.GetParent();
            if (parent == null)
            {
                continue;
            }

            var floorArrayMesh = new ArrayMesh();
            var wallArrayMesh = new ArrayMesh();

            for (int s = 0; s < splitSurfaces.Count; s++)
            {
                var (arrays, mat, floorIndices, wallIndices) = splitSurfaces[s];
                if (floorIndices.Length > 0)
                {
                    var floorArrays = BuildFilteredSurfaceArrays(arrays, floorIndices);
                    int surfIdx = floorArrayMesh.GetSurfaceCount();
                    floorArrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, floorArrays);
                    if (mat != null)
                    {
                        floorArrayMesh.SurfaceSetMaterial(surfIdx, mat);
                    }
                }

                if (wallIndices.Length > 0)
                {
                    var wallArrays = BuildFilteredSurfaceArrays(arrays, wallIndices);
                    int surfIdx = wallArrayMesh.GetSurfaceCount();
                    wallArrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, wallArrays);
                    if (mat != null)
                    {
                        wallArrayMesh.SurfaceSetMaterial(surfIdx, mat);
                    }
                }
            }

            var floorNodeName = $"{meshInstance.Name}{OpaqueFloorSuffix}";
            if (parent.GetNodeOrNull<MeshInstance3D>(floorNodeName) == null)
            {
                var floorMeshInstance = new MeshInstance3D
                {
                    Name = floorNodeName,
                    Mesh = floorArrayMesh,
                    Transform = meshInstance.Transform,
                    CastShadow = meshInstance.CastShadow,
                    Transparency = 0.0f,
                    MaterialOverlay = meshInstance.MaterialOverlay,
                    MaterialOverride = meshInstance.MaterialOverride
                };
                floorMeshInstance.SetInstanceShaderParameter(OcclusionOpacityShaderParam, 1.0f);
                parent.AddChild(floorMeshInstance);
            }

            meshInstance.Mesh = wallArrayMesh;
        }
    }

    private static Godot.Collections.Array BuildFilteredSurfaceArrays(
        Godot.Collections.Array sourceArrays,
        int[] selectedIndices)
    {
        var sourceVertices = sourceArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int sourceVertexCount = sourceVertices.Length;
        var oldToNew = new int[sourceVertexCount];
        Array.Fill(oldToNew, -1);

        var usedOldIndices = new List<int>(sourceVertexCount);
        var remappedIndices = new int[selectedIndices.Length];

        for (int i = 0; i < selectedIndices.Length; i++)
        {
            int oldIdx = selectedIndices[i];
            int newIdx = oldToNew[oldIdx];
            if (newIdx < 0)
            {
                newIdx = usedOldIndices.Count;
                oldToNew[oldIdx] = newIdx;
                usedOldIndices.Add(oldIdx);
            }

            remappedIndices[i] = newIdx;
        }

        int newVertexCount = usedOldIndices.Count;
        var result = new Godot.Collections.Array();
        result.Resize((int)Mesh.ArrayType.Max);

        result[(int)Mesh.ArrayType.Vertex] = CompactArray(sourceVertices, sourceVertexCount, usedOldIndices, newVertexCount);
        result[(int)Mesh.ArrayType.Index] = remappedIndices;

        CopyOptionalArray(sourceArrays, result, Mesh.ArrayType.Normal, sourceVertexCount, usedOldIndices, newVertexCount, v => v.AsVector3Array(), a => Variant.From(a));
        CopyOptionalArray(sourceArrays, result, Mesh.ArrayType.Tangent, sourceVertexCount, usedOldIndices, newVertexCount, v => v.AsFloat32Array(), a => Variant.From(a));
        CopyOptionalArray(sourceArrays, result, Mesh.ArrayType.Color, sourceVertexCount, usedOldIndices, newVertexCount, v => v.AsColorArray(), a => Variant.From(a));
        CopyOptionalArray(sourceArrays, result, Mesh.ArrayType.TexUV, sourceVertexCount, usedOldIndices, newVertexCount, v => v.AsVector2Array(), a => Variant.From(a));
        CopyOptionalArray(sourceArrays, result, Mesh.ArrayType.TexUV2, sourceVertexCount, usedOldIndices, newVertexCount, v => v.AsVector2Array(), a => Variant.From(a));

        return result;
    }

    private static void CopyOptionalArray<T>(
        Godot.Collections.Array sourceArrays,
        Godot.Collections.Array destArrays,
        Mesh.ArrayType arrayType,
        int sourceVertexCount,
        List<int> usedOldIndices,
        int newVertexCount,
        Func<Variant, T[]> extractor,
        Func<T[], Variant> packer)
    {
        var raw = sourceArrays[(int)arrayType];
        if (raw.VariantType == Variant.Type.Nil)
        {
            return;
        }

        var source = extractor(raw);
        if (source == null || source.Length == 0 || source.Length % sourceVertexCount != 0)
        {
            return;
        }

        destArrays[(int)arrayType] = packer(CompactArray(source, sourceVertexCount, usedOldIndices, newVertexCount));
    }

    private static T[] CompactArray<T>(
        T[] source,
        int sourceVertexCount,
        List<int> usedOldIndices,
        int newVertexCount)
    {
        int stride = source.Length / sourceVertexCount;
        var dest = new T[newVertexCount * stride];
        for (int newIdx = 0; newIdx < newVertexCount; newIdx++)
        {
            int oldBase = usedOldIndices[newIdx] * stride;
            int newBase = newIdx * stride;
            for (int k = 0; k < stride; k++)
            {
                dest[newBase + k] = source[oldBase + k];
            }
        }

        return dest;
    }
}
