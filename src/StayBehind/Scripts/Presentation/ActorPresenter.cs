using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter : Node3D
{
    [Export]
    public PackedScene SoldierScene { get; set; }

    [Export]
    public PackedScene PatrolScene { get; set; }

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    private readonly Dictionary<string, Node3D> _soldierNodes = new();
    private readonly Dictionary<string, Node3D> _patrolNodes = new();
    private FogOfWarRenderer _fogOfWarRenderer;
    private string _selectedSoldierId;

    public string SelectedSoldierId => _selectedSoldierId;

    private static readonly Color[] SquadColors =
    {
        new Color(0.24f, 0.56f, 0.34f),
        new Color(0.25f, 0.45f, 0.72f),
        new Color(0.72f, 0.55f, 0.24f),
        new Color(0.62f, 0.31f, 0.42f)
    };

    private static readonly Color PatrolColor = new(0.68f, 0.22f, 0.20f);

    public override void _Ready()
    {
        _fogOfWarRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
    }

    public void SetSelectedSoldier(string selectedSoldierId)
    {
        _selectedSoldierId = string.IsNullOrEmpty(selectedSoldierId) ? null : selectedSoldierId;
        UpdateSelectionRings();
    }

    public Node3D GetSoldierNode(string id)
    {
        return !string.IsNullOrEmpty(id) && _soldierNodes.TryGetValue(id, out var node)
            ? node
            : null;
    }

    public Node3D GetPatrolNode(string id)
    {
        return !string.IsNullOrEmpty(id) && _patrolNodes.TryGetValue(id, out var node)
            ? node
            : null;
    }

    public void Present(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (!_soldierNodes.TryGetValue(soldier.Id, out var node))
            {
                node = SpawnActorNode(SoldierScene, soldier.Id, SquadColors[i % SquadColors.Length], initiallyVisible: true);
                _soldierNodes[soldier.Id] = node;
            }

            node.GlobalPosition = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (!_patrolNodes.TryGetValue(patrol.Id, out var node))
            {
                node = SpawnActorNode(PatrolScene, patrol.Id, PatrolColor, initiallyVisible: false);
                _patrolNodes[patrol.Id] = node;
            }

            node.GlobalPosition = new Vector3(patrol.Position.X, patrol.Position.Y, patrol.Position.Z);
        }

        if (_fogOfWarRenderer != null)
        {
            _fogOfWarRenderer.Apply(snapshot, _patrolNodes);
        }
        else
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (_patrolNodes.TryGetValue(patrol.Id, out var node))
                {
                    node.Visible = patrol.IsSpotted;
                }
            }
        }

        UpdateSelectionRings();
    }

    private Node3D SpawnActorNode(PackedScene scene, string id, Color color, bool initiallyVisible)
    {
        var node = scene != null
            ? scene.Instantiate<Node3D>()
            : new Node3D();

        node.Name = id;
        node.Visible = initiallyVisible;
        AddChild(node);

        if (node.GetNodeOrNull<StaticBody3D>("SelectionBody") is StaticBody3D selectionBody)
        {
            selectionBody.SetMeta("actor_id", id);
        }

        if (node.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
        {
            label.Text = id;
        }

        if (node.GetNodeOrNull<MeshInstance3D>("MeshInstance3D") is MeshInstance3D mesh)
        {
            mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = color };
        }

        return node;
    }

    private void UpdateSelectionRings()
    {
        foreach (var (id, node) in _soldierNodes)
        {
            if (node.GetNodeOrNull<Node3D>("SelectionRing") is Node3D ring)
            {
                ring.Visible = id == _selectedSoldierId;
            }
        }
    }
}
