using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace StayBehind.World;

public partial class OfflineModelOptimizer
{
    private static List<MeshInstance3D> LoadDirectVariantMeshInstances(string gltfPath, out Node root)
    {
        var list = new List<MeshInstance3D>();
        root = null;
        var packed = ResourceLoader.Load<PackedScene>(gltfPath);
        if (packed == null || packed.Instantiate() is not Node inst)
        {
            return list;
        }

        root = inst;
        foreach (Node child in inst.GetChildren())
        {
            if (child is MeshInstance3D mi && mi.Mesh != null)
            {
                list.Add(mi);
            }
        }

        if (list.Count == 0)
        {
            CollectMeshInstancesRecursive(inst, list);
        }

        return list;
    }

    private static List<MeshInstance3D> LoadMeshInstances(string gltfPath, out Node root)
    {
        var list = new List<MeshInstance3D>();
        root = null;
        var packed = ResourceLoader.Load<PackedScene>(gltfPath);
        if (packed == null || packed.Instantiate() is not Node inst)
        {
            return list;
        }

        root = inst;
        CollectMeshInstancesRecursive(inst, list);
        return list;
    }

    private static void CollectMeshInstancesRecursive(Node node, List<MeshInstance3D> dest)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            dest.Add(mi);
        }

        foreach (Node child in node.GetChildren())
        {
            CollectMeshInstancesRecursive(child, dest);
        }
    }

    private static int CountSurfaceTris(Mesh mesh, int surface)
    {
        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Variant idxVar = arrays[(int)Mesh.ArrayType.Index];
        if (idxVar.VariantType == Variant.Type.PackedInt32Array)
        {
            return idxVar.AsInt32Array().Length / 3;
        }

        Variant vertVar = arrays[(int)Mesh.ArrayType.Vertex];
        return vertVar.VariantType == Variant.Type.PackedVector3Array ? vertVar.AsVector3Array().Length / 3 : 0;
    }

    private static void ExtractSurface(
        Mesh mesh,
        int surface,
        out Vector3[] positions,
        out Vector3[] normals,
        out Vector2[] uvs,
        out int[] indices)
    {
        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        normals = arrays[(int)Mesh.ArrayType.Normal].VariantType == Variant.Type.PackedVector3Array
            ? arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()
            : Array.Empty<Vector3>();
        uvs = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.PackedVector2Array
            ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()
            : Array.Empty<Vector2>();

        Variant idxVar = arrays[(int)Mesh.ArrayType.Index];
        if (idxVar.VariantType == Variant.Type.PackedInt32Array)
        {
            indices = idxVar.AsInt32Array();
        }
        else
        {
            indices = new int[positions.Length];
            for (int i = 0; i < positions.Length; i++) indices[i] = i;
        }
    }

    private static Material CloneMaterial(MeshInstance3D mi, int surface)
    {
        Material src = mi.GetActiveMaterial(surface) ?? mi.Mesh.SurfaceGetMaterial(surface);
        return src?.Duplicate() as Material ?? src;
    }

    private static void CommitSurface(ArrayMesh target, MeshSimplifier.SimpleMeshData data, bool recalculateNormals, Material material)
    {
        if (data.Indices.Length < 3) return;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        bool hasUvs = data.Uvs != null && data.Uvs.Length == data.Positions.Length;
        bool hasNorms = !recalculateNormals && data.Normals != null && data.Normals.Length == data.Positions.Length;

        for (int i = 0; i < data.Indices.Length; i++)
        {
            int v = data.Indices[i];
            if (hasNorms) st.SetNormal(data.Normals[v]);
            if (hasUvs) st.SetUV(data.Uvs[v]);
            st.AddVertex(data.Positions[v]);
        }

        st.Index();
        if (recalculateNormals || !hasNorms)
        {
            st.GenerateNormals();
        }

        if (hasUvs)
        {
            st.GenerateTangents();
        }

        if (material != null)
        {
            st.SetMaterial(material);
        }

        st.Commit(target);
    }

    private static Error SaveMeshResource(ArrayMesh mesh, string resPath)
    {
        string absPath = ProjectSettings.GlobalizePath(resPath);
        string dir = Path.GetDirectoryName(absPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        return ResourceSaver.Save(mesh, resPath, ResourceSaver.SaverFlags.Compress);
    }
}
