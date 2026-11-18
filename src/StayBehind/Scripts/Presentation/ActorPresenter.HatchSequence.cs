using Godot;
using StayBehind.Core;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
    private HatchSequenceState _activeHatchSequence;

    public void ApplyHatchSequence(HatchSequenceState sequence)
    {
        _activeHatchSequence = sequence;
        if (sequence == null || !sequence.ShouldOverrideSoldiers)
        {
            foreach (var kvp in _soldierNodes)
            {
                if (!kvp.Value.Visible)
                {
                    kvp.Value.Visible = true;
                }
            }

            if (sequence == null || !sequence.IsActive)
            {
                _activeHatchSequence = null;
            }
            return;
        }

        foreach (var kvp in _soldierNodes)
        {
            if (!sequence.TryGetSoldierPose(kvp.Key, out var pose))
            {
                continue;
            }

            var node = kvp.Value;
            node.Visible = pose.IsVisible;
            node.GlobalPosition = new Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z);

            if (pose.IsVisible && node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
            {
                rig.Position = Vector3.Zero;
                OrientRigTowardDirection(rig, pose.Facing.X, pose.Facing.Z, 0.85f);
                rig.Rotation = new Vector3(0.0f, rig.Rotation.Y, 0.0f);
                UpdateRigAnimationTree(rig, kvp.Key, pose.IsMoving ? 1.25f : 1.0f, pose.IsMoving ? "move" : "idle", firedThisTick: false);
            }
        }
    }
}
