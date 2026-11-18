using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    private readonly List<string> _selectedSoldierIds = new();
    private string _lastEmittedSelectionSignalId = "";

    public IReadOnlyList<string> SelectedSoldierIds => _selectedSoldierIds;
    public bool IsGroupSelection => _selectedSoldierIds.Count > 1;

    public static string[] ResolveAllLivingSoldierIds(SimulationSnapshotDto snapshot)
    {
        if (snapshot?.Soldiers == null || snapshot.Soldiers.Length == 0)
        {
            return Array.Empty<string>();
        }

        var ids = new List<string>(snapshot.Soldiers.Length);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Hp > 0 && !string.IsNullOrEmpty(soldier.Id))
            {
                ids.Add(soldier.Id);
            }
        }

        return ids.ToArray();
    }

    public static string[] PruneDeadSoldiersFromSelection(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> currentSelection)
    {
        var origins = FilterSelectedLivingSoldiers(snapshot, currentSelection);
        if (origins.Length == 0)
        {
            return Array.Empty<string>();
        }

        var ids = new string[origins.Length];
        for (int i = 0; i < origins.Length; i++)
        {
            ids[i] = origins[i].ActorId;
        }

        return ids;
    }

    public static string[] ResolveToggledSoldierSelection(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> currentSelection,
        string clickedActorId)
    {
        var livingCurrent = PruneDeadSoldiersFromSelection(snapshot, currentSelection);
        if (!IsLivingSoldier(snapshot, clickedActorId))
        {
            return livingCurrent;
        }

        var toggledSet = new HashSet<string>(livingCurrent, StringComparer.Ordinal);
        if (!toggledSet.Remove(clickedActorId))
        {
            toggledSet.Add(clickedActorId);
        }

        if (toggledSet.Count == 0)
        {
            return Array.Empty<string>();
        }

        var ordered = new List<string>(toggledSet.Count);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp > 0 && toggledSet.Contains(s.Id))
            {
                ordered.Add(s.Id);
            }
        }

        return ordered.ToArray();
    }

    public static bool ShouldCancelSingleOperatorModesForSelection(
        IReadOnlyList<string> previousSelection,
        IReadOnlyList<string> nextSelection)
    {
        if (previousSelection == null ||
            nextSelection == null ||
            previousSelection.Count != 1 ||
            nextSelection.Count != 1)
        {
            return true;
        }

        return !string.Equals(previousSelection[0], nextSelection[0], StringComparison.Ordinal);
    }

    public static bool AreSelectionListsEqual(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        int countA = a?.Count ?? 0;
        int countB = b?.Count ?? 0;
        if (countA != countB)
        {
            return false;
        }

        for (int i = 0; i < countA; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public bool SelectAllLivingSoldiers()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var livingIds = ResolveAllLivingSoldierIds(_simulationHost.CurrentSnapshot);
        if (livingIds.Length == 0)
        {
            return false;
        }

        ApplySelectedSoldierIds(livingIds, forceEmit: false);
        return true;
    }

    public bool ToggleSoldierInSelection(string actorId)
    {
        if (_simulationHost == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!IsLivingSoldier(snapshot, actorId))
        {
            return false;
        }

        var next = ResolveToggledSoldierSelection(snapshot, _selectedSoldierIds, actorId);
        ApplySelectedSoldierIds(next, forceEmit: false);
        return true;
    }

    private void SyncLivingSelectionInProcess()
    {
        if (_selectedSoldierIds.Count == 0 || _simulationHost == null)
        {
            return;
        }

        var pruned = PruneDeadSoldiersFromSelection(_simulationHost.CurrentSnapshot, _selectedSoldierIds);
        if (!AreSelectionListsEqual(_selectedSoldierIds, pruned))
        {
            ApplySelectedSoldierIds(pruned, forceEmit: true);
        }
    }

    private void ApplySelectedSoldierIds(IReadOnlyList<string> nextSelection, bool forceEmit)
    {
        var normalized = new List<string>();
        if (nextSelection != null)
        {
            for (int i = 0; i < nextSelection.Count; i++)
            {
                string id = nextSelection[i];
                if (!string.IsNullOrEmpty(id) && !normalized.Contains(id))
                {
                    normalized.Add(id);
                }
            }
        }

        bool changed = !AreSelectionListsEqual(_selectedSoldierIds, normalized);
        if (ShouldCancelSingleOperatorModesForSelection(_selectedSoldierIds, normalized))
        {
            if (_isDroneControlMode)
            {
                SetDroneControlMode(false);
            }

            if (_isGrenadeTargetingMode)
            {
                SetGrenadeTargetingMode(false);
            }
        }

        _selectedSoldierIds.Clear();
        _selectedSoldierIds.AddRange(normalized);
        _selectedSoldierId = _selectedSoldierIds.Count == 1 ? _selectedSoldierIds[0] : null;
        SyncActorPresenterSelection();

        if (changed || forceEmit)
        {
            string signalId = "";
            if (_selectedSoldierIds.Count == 1)
            {
                signalId = _selectedSoldierIds[0];
            }
            else if (_selectedSoldierIds.Count > 1)
            {
                signalId = string.Equals(_lastEmittedSelectionSignalId, _selectedSoldierIds[0], StringComparison.Ordinal)
                    ? _selectedSoldierIds[1]
                    : _selectedSoldierIds[0];
            }

            _lastEmittedSelectionSignalId = signalId;
            EmitSignal(SignalName.SelectionChanged, signalId);
        }
    }

    private void SyncActorPresenterSelection()
    {
        _actorPresenter?.SetSelectedSoldiers(_selectedSoldierIds);
    }

    public static GroupMemberOrigin[] FilterSelectedLivingSoldiers(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds)
    {
        if (snapshot?.Soldiers == null || selectedSoldierIds == null || selectedSoldierIds.Count == 0)
        {
            return Array.Empty<GroupMemberOrigin>();
        }

        var selectedSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < selectedSoldierIds.Count; i++)
        {
            string id = selectedSoldierIds[i];
            if (!string.IsNullOrEmpty(id))
            {
                selectedSet.Add(id);
            }
        }

        if (selectedSet.Count == 0)
        {
            return Array.Empty<GroupMemberOrigin>();
        }

        var living = new List<GroupMemberOrigin>(selectedSet.Count);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Hp > 0 && selectedSet.Contains(soldier.Id))
            {
                living.Add(new GroupMemberOrigin(soldier.Id, soldier.Position));
            }
        }

        return living.ToArray();
    }
}
