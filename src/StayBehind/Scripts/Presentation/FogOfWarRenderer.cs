using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class FogOfWarRenderer : Node
{
    public void Apply(SimulationSnapshotDto snapshot, IReadOnlyDictionary<string, Node3D> patrolNodes)
    {
        if (snapshot == null || patrolNodes == null)
        {
            return;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var member = snapshot.Patrol[i];
            if (!patrolNodes.TryGetValue(member.Id, out var node) || node == null)
            {
                continue;
            }

            node.Visible = member.IsSpotted;
            if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
            {
                shape.Disabled = !member.IsSpotted || member.Hp <= 0;
            }
        }
    }
}
