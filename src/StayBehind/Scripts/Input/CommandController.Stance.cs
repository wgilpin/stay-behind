using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public static SoldierStance NextStanceForCycle(SoldierStance currentStance, bool carryingBergen)
    {
        return currentStance switch
        {
            SoldierStance.Standing => SoldierStance.Kneeling,
            SoldierStance.Kneeling => carryingBergen ? SoldierStance.Standing : SoldierStance.Prone,
            _ => SoldierStance.Standing,
        };
    }

    public static bool TryResolveToggleProne(SoldierStance currentStance, bool carryingBergen, out SoldierStance nextStance)
    {
        if (carryingBergen)
        {
            nextStance = currentStance;
            return false;
        }

        nextStance = currentStance == SoldierStance.Prone
            ? SoldierStance.Standing
            : SoldierStance.Prone;
        return true;
    }

    public static PlayerCommandDto[] ResolveGroupCycleStanceCommands(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds)
    {
        if (snapshot?.Soldiers == null)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var living = FilterSelectedLivingSoldiers(snapshot, selectedSoldierIds);
        if (living.Length == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var selectedSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < living.Length; i++)
        {
            selectedSet.Add(living[i].ActorId);
        }

        SoldierStance? leadTargetStance = null;
        var commands = new List<PlayerCommandDto>(living.Length);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp <= 0 || !selectedSet.Contains(s.Id) || s.OrderKind == OrderKind.PilotDrone)
            {
                continue;
            }

            if (!leadTargetStance.HasValue)
            {
                leadTargetStance = NextStanceForCycle(s.Stance, s.CarryingBergen);
            }

            var target = leadTargetStance.Value;
            if (target == SoldierStance.Prone && s.CarryingBergen)
            {
                target = SoldierStance.Standing;
            }

            commands.Add(PlayerCommandDto.SetStance(s.Id, target));
        }

        return commands.ToArray();
    }

    public static PlayerCommandDto[] ResolveGroupToggleProneCommands(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds)
    {
        if (snapshot?.Soldiers == null)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var living = FilterSelectedLivingSoldiers(snapshot, selectedSoldierIds);
        if (living.Length == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var selectedSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < living.Length; i++)
        {
            selectedSet.Add(living[i].ActorId);
        }

        var eligible = new List<SoldierSnapshotDto>(living.Length);
        bool allProne = true;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp <= 0 || !selectedSet.Contains(s.Id) || s.OrderKind == OrderKind.PilotDrone || s.CarryingBergen)
            {
                continue;
            }

            eligible.Add(s);
            if (s.Stance != SoldierStance.Prone)
            {
                allProne = false;
            }
        }

        if (eligible.Count == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var nextStance = allProne ? SoldierStance.Standing : SoldierStance.Prone;
        var commands = new PlayerCommandDto[eligible.Count];
        for (int i = 0; i < eligible.Count; i++)
        {
            commands[i] = PlayerCommandDto.SetStance(eligible[i].Id, nextStance);
        }

        return commands;
    }

    public static PlayerCommandDto[] ResolveGroupToggleSprintCommands(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<string> selectedSoldierIds)
    {
        if (snapshot?.Soldiers == null)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var living = FilterSelectedLivingSoldiers(snapshot, selectedSoldierIds);
        if (living.Length == 0)
        {
            return Array.Empty<PlayerCommandDto>();
        }

        var selectedSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < living.Length; i++)
        {
            selectedSet.Add(living[i].ActorId);
        }

        bool anySprinting = false;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp > 0 && selectedSet.Contains(s.Id) && s.IsSprinting)
            {
                anySprinting = true;
                break;
            }
        }

        var commands = new List<PlayerCommandDto>(living.Length);
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp <= 0 || !selectedSet.Contains(s.Id))
            {
                continue;
            }

            if (anySprinting)
            {
                if (s.IsSprinting)
                {
                    commands.Add(PlayerCommandDto.SetSprint(s.Id, false));
                }
            }
            else if (s.OrderKind != OrderKind.Hold && s.Stamina > 0.0f)
            {
                commands.Add(PlayerCommandDto.SetSprint(s.Id, true));
            }
        }

        return commands.ToArray();
    }

    public bool HandleToggleStance()
    {
        SyncLivingSelectionInProcess();
        if (_selectedSoldierIds.Count == 0 ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var commands = ResolveGroupCycleStanceCommands(_simulationHost.CurrentSnapshot, _selectedSoldierIds);
        if (commands.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < commands.Length; i++)
        {
            _simulationHost.EnqueueCommand(commands[i]);
        }

        return true;
    }

    public bool HandleToggleProne()
    {
        SyncLivingSelectionInProcess();
        if (_selectedSoldierIds.Count == 0 ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var commands = ResolveGroupToggleProneCommands(_simulationHost.CurrentSnapshot, _selectedSoldierIds);
        if (commands.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < commands.Length; i++)
        {
            _simulationHost.EnqueueCommand(commands[i]);
        }

        return true;
    }

    public bool HandleToggleSprint()
    {
        SyncLivingSelectionInProcess();
        if (_selectedSoldierIds.Count == 0 ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var commands = ResolveGroupToggleSprintCommands(_simulationHost.CurrentSnapshot, _selectedSoldierIds);
        if (commands.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < commands.Length; i++)
        {
            _simulationHost.EnqueueCommand(commands[i]);
        }

        return true;
    }
}
