using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter : Node3D
{
    [Export]
    public PackedScene SoldierScene { get; set; }

    private readonly Dictionary<string, Node3D> _soldierNodes = new();
    private string _selectedSoldierId;

    public string SelectedSoldierId => _selectedSoldierId;

    private static readonly Color[] SquadColors =
    {
        new Color(0.24f, 0.56f, 0.34f),
        new Color(0.25f, 0.45f, 0.72f),
        new Color(0.72f, 0.55f, 0.24f),
        new Color(0.62f, 0.31f, 0.42f)
    };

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

    public void Present(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (!_soldierNodes.TryGetValue(soldier.Id, out var node))
            {
                node = SpawnSoldierNode(soldier.Id, i);
                _soldierNodes[soldier.Id] = node;
            }

            node.GlobalPosition = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
        }

        UpdateSelectionRings();
    }

    private Node3D SpawnSoldierNode(string id, int index)
    {
        var node = SoldierScene != null
            ? SoldierScene.Instantiate<Node3D>()
            : new Node3D();

        node.Name = id;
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
            var mat = new StandardMaterial3D
            {
                AlbedoColor = SquadColors[index % SquadColors.Length]
            };
            mesh.MaterialOverride = mat;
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
