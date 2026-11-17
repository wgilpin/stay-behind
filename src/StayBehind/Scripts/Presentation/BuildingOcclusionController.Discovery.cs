using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public sealed class BuildingHierarchyNode
{
    public string Name { get; }
    public bool IsChunkRoot { get; }
    public bool ExcludeFromOcclusion { get; }
    public bool HasRoofCutawayController { get; }
    public bool IsObstacleStaticBody { get; }
    public bool HasAnyMesh { get; }
    public IReadOnlyList<BuildingHierarchyNode> Children { get; }

    public BuildingHierarchyNode(
        string name,
        bool isChunkRoot,
        bool excludeFromOcclusion,
        bool hasRoofCutawayController,
        bool isObstacleStaticBody,
        bool hasAnyMesh,
        IReadOnlyList<BuildingHierarchyNode> children = null)
    {
        Name = name ?? string.Empty;
        IsChunkRoot = isChunkRoot;
        ExcludeFromOcclusion = excludeFromOcclusion;
        HasRoofCutawayController = hasRoofCutawayController;
        IsObstacleStaticBody = isObstacleStaticBody;
        HasAnyMesh = hasAnyMesh;
        Children = children ?? Array.Empty<BuildingHierarchyNode>();
    }
}

public partial class BuildingOcclusionController
{
    public static bool ShouldExcludeFromBuildingOcclusion(string nodeName, bool hasNoBuildingOcclusionMeta)
    {
        return hasNoBuildingOcclusionMeta;
    }

    public static bool IsTreeGroupContainer(string nodeName)
    {
        return !string.IsNullOrEmpty(nodeName) &&
               nodeName.Contains("Trees", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> DiscoverBuildingNames(BuildingHierarchyNode navigationRoot)
    {
        var candidates = new List<BuildingHierarchyNode>();
        CollectBuildingCandidates(
            navigationRoot,
            static n => n.Children,
            static n => n.IsChunkRoot,
            static n => ShouldExcludeFromBuildingOcclusion(n.Name, n.ExcludeFromOcclusion),
            static n => !n.IsObstacleStaticBody && !n.HasRoofCutawayController && IsTreeGroupContainer(n.Name),
            candidates);

        var names = new List<string>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            BuildingHierarchyNode candidate = candidates[i];
            if (!candidate.HasAnyMesh)
            {
                continue;
            }

            if (candidate.HasRoofCutawayController || candidate.IsObstacleStaticBody)
            {
                names.Add(candidate.Name);
            }
        }

        return names;
    }

    private static void CollectBuildingCandidates<TNode>(
        TNode navigationRoot,
        Func<TNode, IEnumerable<TNode>> getChildren,
        Func<TNode, bool> isChunkRoot,
        Func<TNode, bool> isExcluded,
        Func<TNode, bool> isTreeGroup,
        List<TNode> candidates) where TNode : class
    {
        if (navigationRoot == null || candidates == null)
        {
            return;
        }

        foreach (TNode child in getChildren(navigationRoot))
        {
            if (child == null || isExcluded(child))
            {
                continue;
            }

            if (isChunkRoot(child))
            {
                foreach (TNode chunkChild in getChildren(child))
                {
                    AddCandidateOrTreeGroupChildren(chunkChild, getChildren, isExcluded, isTreeGroup, candidates);
                }
            }
            else
            {
                AddCandidateOrTreeGroupChildren(child, getChildren, isExcluded, isTreeGroup, candidates);
            }
        }
    }

    private static void AddCandidateOrTreeGroupChildren<TNode>(
        TNode node,
        Func<TNode, IEnumerable<TNode>> getChildren,
        Func<TNode, bool> isExcluded,
        Func<TNode, bool> isTreeGroup,
        List<TNode> candidates) where TNode : class
    {
        if (node == null || isExcluded(node))
        {
            return;
        }

        if (isTreeGroup != null && isTreeGroup(node))
        {
            foreach (TNode treeChild in getChildren(node))
            {
                if (treeChild != null && !isExcluded(treeChild))
                {
                    candidates.Add(treeChild);
                }
            }
        }
        else
        {
            candidates.Add(node);
        }
    }

    private static bool IsGodotNodeExcluded(Node node)
    {
        bool noOccMeta = node.HasMeta("no_building_occlusion") && node.GetMeta("no_building_occlusion").AsBool();
        return ShouldExcludeFromBuildingOcclusion(node.Name.ToString(), noOccMeta);
    }
}
