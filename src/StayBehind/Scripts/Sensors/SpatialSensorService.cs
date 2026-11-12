using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Sensors;

public partial class SpatialSensorService : Node
{
    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    private NavigationRegion3D _navigationRegion;

    public override void _Ready()
    {
        _navigationRegion = GetNode<NavigationRegion3D>(NavigationRegionPath);
        if (_navigationRegion.NavigationMesh != null && _navigationRegion.NavigationMesh.GetPolygonCount() == 0)
        {
            _navigationRegion.BakeNavigationMesh(false);
        }
    }

    public SensorSnapshotDto Sample(SimulationSnapshotDto snapshot)
    {
        var entries = new List<NavSteerEntryDto>();
        if (_navigationRegion == null)
        {
            return new SensorSnapshotDto(entries.ToArray());
        }

        var mapRid = _navigationRegion.GetNavigationMap();
        if (!mapRid.IsValid || NavigationServer3D.MapGetIterationId(mapRid) == 0)
        {
            return new SensorSnapshotDto(entries.ToArray());
        }

        foreach (var soldier in snapshot.Soldiers)
        {
            if (soldier.OrderKind != OrderKind.MoveTo)
            {
                continue;
            }

            var from = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
            var to = new Vector3(soldier.MoveTarget.X, soldier.MoveTarget.Y, soldier.MoveTarget.Z);
            var path = NavigationServer3D.MapGetPath(mapRid, from, to, true);

            if (path.Length < 2)
            {
                entries.Add(new NavSteerEntryDto(soldier.Id, new Vec3(0.0f, 0.0f, 0.0f)));
                continue;
            }

            var delta = path[1] - from;
            delta.Y = 0.0f;
            if (delta.LengthSquared() < 1e-6f && path.Length >= 2)
            {
                delta = path[^1] - from;
                delta.Y = 0.0f;
            }

            Vec3 steer;
            if (delta.LengthSquared() > 1e-6f)
            {
                var dir = delta.Normalized();
                steer = new Vec3(dir.X, dir.Y, dir.Z);
            }
            else
            {
                steer = new Vec3(0.0f, 0.0f, 0.0f);
            }

            entries.Add(new NavSteerEntryDto(soldier.Id, steer));
        }

        return new SensorSnapshotDto(entries.ToArray());
    }
}
