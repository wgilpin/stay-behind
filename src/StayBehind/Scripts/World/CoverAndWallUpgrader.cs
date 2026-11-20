using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Replaces flat placeholder stone-wall and hedgerow visual meshes across Parish procedurals,
/// POI chunks, and CoverGridMaps with procedural DryStoneWallBuilder and BotanicalHedgerowBuilder
/// assemblies while keeping all StaticBody3D / GridMap collision, cover, and LOS volumes intact.
/// </summary>
public static class CoverAndWallUpgrader
{
    public const int GridItemHedgerow = 0;
    public const int GridItemStoneWall = 1;

    public readonly record struct GridCellEntry(
        int X,
        int Y,
        int Z,
        int ItemId,
        bool RunsAlongZ);

    public readonly record struct GridCoverRun(
        int ItemId,
        bool RunsAlongZ,
        int StartX,
        int StartZ,
        int Y,
        int CellCount);

    /// <summary>
    /// Groups contiguous collinear CoverGridMap cells of the same item kind and orientation
    /// into continuous runs so procedural walls and hedges have seamless geometry and zero gaps.
    /// Pure helper for xUnit reflection verification.
    /// </summary>
    public static List<GridCoverRun> GroupGridRuns(IReadOnlyList<GridCellEntry> cells)
    {
        var runs = new List<GridCoverRun>();
        if (cells == null || cells.Count == 0)
        {
            return runs;
        }

        var occupied = new HashSet<(int ItemId, int X, int Y, int Z)>();
        for (int i = 0; i < cells.Count; i++)
        {
            GridCellEntry c = cells[i];
            if (c.ItemId == GridItemHedgerow || c.ItemId == GridItemStoneWall)
            {
                occupied.Add((c.ItemId, c.X, c.Y, c.Z));
            }
        }

        var xCells = new List<GridCellEntry>();
        var zCells = new List<GridCellEntry>();
        for (int i = 0; i < cells.Count; i++)
        {
            GridCellEntry c = cells[i];
            if (c.ItemId != GridItemHedgerow && c.ItemId != GridItemStoneWall)
            {
                continue;
            }

            bool hasXNeighbor = occupied.Contains((c.ItemId, c.X - 1, c.Y, c.Z)) || occupied.Contains((c.ItemId, c.X + 1, c.Y, c.Z));
            bool hasZNeighbor = occupied.Contains((c.ItemId, c.X, c.Y, c.Z - 1)) || occupied.Contains((c.ItemId, c.X, c.Y, c.Z + 1));

            bool runsAlongZ = (hasXNeighbor, hasZNeighbor) switch
            {
                (true, false) => false,
                (false, true) => true,
                _ => c.RunsAlongZ,
            };

            if (runsAlongZ) zCells.Add(c with { RunsAlongZ = true });
            else xCells.Add(c with { RunsAlongZ = false });
        }

        // Merge X-aligned runs (same ItemId, Y, Z; consecutive X)
        xCells.Sort((a, b) =>
        {
            int cmp = a.ItemId.CompareTo(b.ItemId);
            if (cmp != 0) return cmp;
            cmp = a.Y.CompareTo(b.Y);
            if (cmp != 0) return cmp;
            cmp = a.Z.CompareTo(b.Z);
            if (cmp != 0) return cmp;
            return a.X.CompareTo(b.X);
        });

        for (int i = 0; i < xCells.Count;)
        {
            GridCellEntry start = xCells[i];
            int count = 1;
            while (i + count < xCells.Count)
            {
                GridCellEntry next = xCells[i + count];
                if (next.ItemId == start.ItemId && next.Y == start.Y && next.Z == start.Z && next.X == start.X + count)
                {
                    count++;
                }
                else
                {
                    break;
                }
            }

            runs.Add(new GridCoverRun(start.ItemId, RunsAlongZ: false, start.X, start.Z, start.Y, count));
            i += count;
        }

        // Merge Z-aligned runs (same ItemId, Y, X; consecutive Z)
        zCells.Sort((a, b) =>
        {
            int cmp = a.ItemId.CompareTo(b.ItemId);
            if (cmp != 0) return cmp;
            cmp = a.Y.CompareTo(b.Y);
            if (cmp != 0) return cmp;
            cmp = a.X.CompareTo(b.X);
            if (cmp != 0) return cmp;
            return a.Z.CompareTo(b.Z);
        });

        for (int i = 0; i < zCells.Count;)
        {
            GridCellEntry start = zCells[i];
            int count = 1;
            while (i + count < zCells.Count)
            {
                GridCellEntry next = zCells[i + count];
                if (next.ItemId == start.ItemId && next.Y == start.Y && next.X == start.X && next.Z == start.Z + count)
                {
                    count++;
                }
                else
                {
                    break;
                }
            }

            runs.Add(new GridCoverRun(start.ItemId, RunsAlongZ: true, start.X, start.Z, start.Y, count));
            i += count;
        }

        return runs;
    }

    /// <summary>
    /// Creates a Parish procedural hedge StaticBody3D with the exact original BoxShape3D
    /// CoverCollisionLayer collider and a layered BotanicalHedgerowBuilder visual assembly.
    /// </summary>
    public static StaticBody3D CreateParishHedgeStaticBody(ParishPrimitiveSpec spec, uint coverCollisionLayer, uint seed)
    {
        var body = new StaticBody3D
        {
            Name = spec.Id,
            CollisionLayer = coverCollisionLayer,
            CollisionMask = 0u,
            Position = new Vector3(spec.Center.X, 0.0f, spec.Center.Z),
            RotationDegrees = new Vector3(0.0f, spec.RotationYDegrees, 0.0f),
        };
        body.SetMeta("no_building_occlusion", true);

        body.AddChild(new CollisionShape3D
        {
            Name = "HedgeCollider",
            Position = new Vector3(0.0f, spec.Center.Y, 0.0f),
            Shape = new BoxShape3D { Size = new Vector3(spec.WidthMeters, spec.HeightMeters, spec.DepthMeters) },
        });

        bool alongZ = spec.DepthMeters > spec.WidthMeters;
        float lengthMeters = alongZ ? spec.DepthMeters : spec.WidthMeters;
        float thicknessMeters = alongZ ? spec.WidthMeters : spec.DepthMeters;
        float localYaw = alongZ ? MathF.PI * 0.5f : 0.0f;

        Transform3D bodyTransform = new Transform3D(
            new Basis(Vector3.Up, Mathf.DegToRad(spec.RotationYDegrees)),
            body.Position);
        Transform3D visualLocal = new Transform3D(new Basis(Vector3.Up, localYaw), Vector3.Zero);
        Transform3D worldTransform = bodyTransform * visualLocal;

        Node3D visual = BotanicalHedgerowBuilder.BuildHedgerowVisualAssembly(
            spec.Id,
            lengthMeters,
            MathF.Max(1.35f, spec.HeightMeters),
            worldTransform,
            seed,
            MathF.Max(BotanicalHedgerowBuilder.BankBaseWidthMeters, thicknessMeters));

        visual.Transform = visualLocal;
        body.AddChild(visual);
        return body;
    }

    /// <summary>
    /// Upgrades all placeholder dry-stone StaticBody3D walls and CoverGridMap hedgerows/stone walls
    /// inside <paramref name="root"/> while preserving every existing collision and LOS shape.
    /// </summary>
    public static int UpgradeWallsAndCoverInHierarchy(Node root, uint seed)
    {
        if (root == null)
        {
            return 0;
        }

        Transform3D initialTransform = root is Node3D n3d ? n3d.Transform : Transform3D.Identity;
        int upgradedCount = 0;
        UpgradeRecursive(root, initialTransform, seed, ref upgradedCount);
        return upgradedCount;
    }

    private static void UpgradeRecursive(Node node, Transform3D accumulatedTransform, uint seed, ref int upgradedCount)
    {
        if (node is GridMap gridMap && IsCoverGridMap(gridMap))
        {
            upgradedCount += UpgradeCoverGridMap(gridMap, accumulatedTransform, seed);
            return;
        }

        if (node is StaticBody3D wallBody && IsDryStoneWallBody(wallBody))
        {
            if (UpgradeDryStoneWallStaticBody(wallBody, accumulatedTransform, seed))
            {
                upgradedCount++;
            }
            return;
        }

        foreach (Node child in node.GetChildren())
        {
            Transform3D childTransform = child is Node3D c3d
                ? accumulatedTransform * c3d.Transform
                : accumulatedTransform;
            UpgradeRecursive(child, childTransform, seed, ref upgradedCount);
        }
    }

    private static bool IsDryStoneWallBody(StaticBody3D body)
    {
        if (body.GetNodeOrNull("DryStoneWallVisual") != null || body.HasMeta("no_wall_upgrade"))
        {
            return false;
        }

        Node parent = body.GetParent();
        if (parent != null)
        {
            string parentName = parent.Name.ToString();
            if (string.Equals(parentName, "GardenWalls", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parentName, "PerimeterWalls", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parentName, "FarmPerimeterBarriers", StringComparison.OrdinalIgnoreCase))
            {
                return HasBoxCollider(body);
            }
        }

        // Also detect standalone dry-stone wall bodies by mat_uk_dry_stone.tres usage
        bool hasDryStoneMat = false;
        foreach (Node child in body.GetChildren())
        {
            if (child is MeshInstance3D mi && mi.Mesh != null)
            {
                Material mat = mi.GetActiveMaterial(0);
                if (mat != null && mat.ResourcePath.EndsWith("mat_uk_dry_stone.tres", StringComparison.OrdinalIgnoreCase))
                {
                    hasDryStoneMat = true;
                    break;
                }
            }
        }

        return hasDryStoneMat && HasBoxCollider(body);
    }

    private static bool HasBoxCollider(StaticBody3D body)
    {
        foreach (Node child in body.GetChildren())
        {
            if (child is CollisionShape3D cs && cs.Shape is BoxShape3D)
            {
                return true;
            }
        }
        return false;
    }

    private static bool UpgradeDryStoneWallStaticBody(StaticBody3D body, Transform3D bodyWorldTransform, uint seed)
    {
        CollisionShape3D boxCollider = null;
        BoxShape3D boxShape = null;
        foreach (Node child in body.GetChildren())
        {
            if (child is CollisionShape3D cs && cs.Shape is BoxShape3D shape)
            {
                boxCollider = cs;
                boxShape = shape;
                break;
            }
        }

        if (boxCollider == null || boxShape == null)
        {
            return false;
        }

        // Hide placeholder flat quad visuals without touching CollisionShape3D or metadata.
        foreach (Node child in body.GetChildren())
        {
            if (child is MeshInstance3D mi)
            {
                mi.Visible = false;
            }
        }

        Vector3 size = boxShape.Size;
        bool alongZ = size.Z > size.X;
        float lengthMeters = alongZ ? size.Z : size.X;
        float heightMeters = MathF.Max(0.6f, size.Y);
        float baseWidth = Math.Clamp(alongZ ? size.X : size.Z, 0.55f, 0.80f);
        if (MathF.Abs(baseWidth - 0.55f) < 0.12f)
        {
            baseWidth = DryStoneWallBuilder.DefaultBaseWidthMeters;
        }
        float topWidth = MathF.Max(0.38f, baseWidth * (DryStoneWallBuilder.DefaultTopWidthMeters / DryStoneWallBuilder.DefaultBaseWidthMeters));

        float localYaw = alongZ ? MathF.PI * 0.5f : 0.0f;
        Vector3 baseOrigin = new(
            boxCollider.Position.X,
            MathF.Max(0.0f, boxCollider.Position.Y - size.Y * 0.5f),
            boxCollider.Position.Z);

        Transform3D visualLocal = new Transform3D(new Basis(Vector3.Up, localYaw), baseOrigin);
        Transform3D visualWorld = bodyWorldTransform * visualLocal;

        Node3D wallVisual = DryStoneWallBuilder.BuildWallVisualAssembly(
            $"{body.GetParent()?.Name}:{body.Name}",
            lengthMeters,
            heightMeters,
            visualWorld,
            seed,
            baseWidth,
            topWidth);

        wallVisual.Transform = visualLocal;
        body.AddChild(wallVisual);
        return true;
    }

    private static bool IsCoverGridMap(GridMap gridMap)
    {
        if (gridMap.HasMeta("procedural_cover_upgraded"))
        {
            return false;
        }

        if (string.Equals(gridMap.Name.ToString(), "CoverGridMap", StringComparison.OrdinalIgnoreCase))
        {
            return gridMap.MeshLibrary != null;
        }

        return gridMap.MeshLibrary != null &&
            gridMap.MeshLibrary.ResourcePath.EndsWith("RuralCoverMeshLibrary.tres", StringComparison.OrdinalIgnoreCase);
    }

    private static int UpgradeCoverGridMap(GridMap gridMap, Transform3D gridWorldTransform, uint seed)
    {
        Godot.Collections.Array<Vector3I> usedCells = gridMap.GetUsedCells();
        if (usedCells == null || usedCells.Count == 0)
        {
            return 0;
        }

        var entries = new List<GridCellEntry>(usedCells.Count);
        for (int i = 0; i < usedCells.Count; i++)
        {
            Vector3I cell = usedCells[i];
            int item = gridMap.GetCellItem(cell);
            if (item != GridItemHedgerow && item != GridItemStoneWall)
            {
                continue;
            }

            int orientation = gridMap.GetCellItemOrientation(cell);
            Basis cellBasis = gridMap.GetBasisWithOrthogonalIndex(orientation);
            bool runsAlongZ = MathF.Abs(cellBasis.X.Z) > MathF.Abs(cellBasis.X.X);
            entries.Add(new GridCellEntry(cell.X, cell.Y, cell.Z, item, runsAlongZ));
        }

        List<GridCoverRun> runs = GroupGridRuns(entries);
        if (runs.Count == 0)
        {
            return 0;
        }

        // Strip only visual meshes from a duplicated MeshLibrary so GridMap collision & LOS remain 100% active.
        if (gridMap.MeshLibrary.Duplicate() is MeshLibrary collisionOnlyLibrary)
        {
            collisionOnlyLibrary.SetItemMesh(GridItemHedgerow, null);
            collisionOnlyLibrary.SetItemMesh(GridItemStoneWall, null);
            gridMap.MeshLibrary = collisionOnlyLibrary;
        }

        gridMap.SetMeta("procedural_cover_upgraded", true);

        Node parent = gridMap.GetParent();
        if (parent == null)
        {
            return 0;
        }

        var visualsRoot = new Node3D
        {
            Name = $"{gridMap.Name}_ProceduralVisuals",
            Transform = gridMap.Transform,
        };
        visualsRoot.SetMeta("no_building_occlusion", true);

        Vector3 cellSize = gridMap.CellSize;
        for (int i = 0; i < runs.Count; i++)
        {
            GridCoverRun run = runs[i];
            float lengthMeters = run.CellCount * (run.RunsAlongZ ? cellSize.Z : cellSize.X);
            float centerX = run.RunsAlongZ
                ? (run.StartX + 0.5f) * cellSize.X
                : (run.StartX + run.CellCount * 0.5f) * cellSize.X;
            float centerZ = run.RunsAlongZ
                ? (run.StartZ + run.CellCount * 0.5f) * cellSize.Z
                : (run.StartZ + 0.5f) * cellSize.Z;
            float baseY = run.Y * cellSize.Y;

            float localYaw = run.RunsAlongZ ? MathF.PI * 0.5f : 0.0f;
            Transform3D runLocal = new Transform3D(new Basis(Vector3.Up, localYaw), new Vector3(centerX, baseY, centerZ));
            Transform3D runWorld = gridWorldTransform * runLocal;

            string key = $"{parent.Name}:{gridMap.Name}:run:{i}:{run.ItemId}";
            Node3D visual = run.ItemId == GridItemHedgerow
                ? BotanicalHedgerowBuilder.BuildHedgerowVisualAssembly(
                    key,
                    lengthMeters,
                    targetHeightMeters: 1.55f,
                    runWorld,
                    seed)
                : DryStoneWallBuilder.BuildWallVisualAssembly(
                    key,
                    lengthMeters,
                    heightMeters: 1.25f,
                    runWorld,
                    seed);

            visual.Name = run.ItemId == GridItemHedgerow ? $"HedgerowRun_{i}" : $"StoneWallRun_{i}";
            visual.Transform = runLocal;
            visualsRoot.AddChild(visual);
        }

        parent.AddChild(visualsRoot);
        return runs.Count;
    }
}
