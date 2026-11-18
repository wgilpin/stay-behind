using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
    private readonly HashSet<string> _selectedSoldierIdSet = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> SelectedSoldierIds => _selectedSoldierIdSet;

    public void SetSelectedSoldiers(IReadOnlyList<string> selectedSoldierIds)
    {
        _selectedSoldierIdSet.Clear();
        string firstId = null;
        if (selectedSoldierIds != null)
        {
            for (int i = 0; i < selectedSoldierIds.Count; i++)
            {
                string id = selectedSoldierIds[i];
                if (!string.IsNullOrEmpty(id))
                {
                    _selectedSoldierIdSet.Add(id);
                    firstId ??= id;
                }
            }
        }

        _selectedSoldierId = _selectedSoldierIdSet.Count == 1 ? firstId : null;
        UpdateSelectionRings();
    }

    public static bool ShouldShowSelectionRing(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds,
        string soldierId)
    {
        if (string.IsNullOrEmpty(soldierId) || selectedSoldierIds == null || selectedSoldierIds.Count == 0)
        {
            return false;
        }

        bool isSelected = false;
        for (int i = 0; i < selectedSoldierIds.Count; i++)
        {
            if (string.Equals(selectedSoldierIds[i], soldierId, StringComparison.Ordinal))
            {
                isSelected = true;
                break;
            }
        }

        if (!isSelected)
        {
            return false;
        }

        if (snapshot?.Soldiers != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                if (snapshot.Soldiers[i].Id == soldierId)
                {
                    return snapshot.Soldiers[i].Hp > 0;
                }
            }

            return false;
        }

        return true;
    }

    private void UpdateSelectionRings(SimulationSnapshotDto snapshot = null)
    {
        foreach (var (id, node) in _soldierNodes)
        {
            if (node.GetNodeOrNull<Node3D>("SelectionRing") is Node3D ring)
            {
                bool isAlive = true;
                if (snapshot != null)
                {
                    for (int i = 0; i < snapshot.Soldiers.Length; i++)
                    {
                        if (snapshot.Soldiers[i].Id == id)
                        {
                            isAlive = snapshot.Soldiers[i].Hp > 0;
                            break;
                        }
                    }
                }

                bool selected = _selectedSoldierIdSet.Contains(id) ||
                                (!string.IsNullOrEmpty(_selectedSoldierId) && id == _selectedSoldierId);
                ring.Visible = isAlive && selected;
            }
        }
    }

    private void UpdateFocusReticles(SimulationSnapshotDto snapshot)
    {
        var focusedTargets = new HashSet<string>();
        if (snapshot != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var soldier = snapshot.Soldiers[i];
                if (soldier.Hp > 0 &&
                    soldier.OrderKind == OrderKind.AttackTarget &&
                    !string.IsNullOrEmpty(soldier.AttackTargetId))
                {
                    focusedTargets.Add(soldier.AttackTargetId);
                }
            }
        }

        foreach (var (patrolId, node) in _patrolNodes)
        {
            if (node.GetNodeOrNull<Node3D>("FocusReticle") is not Node3D reticle)
            {
                continue;
            }

            bool isVisibleTarget = false;
            if (snapshot != null && focusedTargets.Contains(patrolId))
            {
                for (int i = 0; i < snapshot.Patrol.Length; i++)
                {
                    var patrol = snapshot.Patrol[i];
                    if (patrol.Id == patrolId)
                    {
                        isVisibleTarget = patrol.Hp > 0 && patrol.Posture != PatrolPostureKind.EscapedOffMap && patrol.IsSpotted;
                        break;
                    }
                }
            }

            reticle.Visible = isVisibleTarget;
        }
    }
}
