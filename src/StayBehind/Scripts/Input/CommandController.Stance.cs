using Godot;
using StayBehind.Core;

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

    private delegate bool StanceTransitionResolver(SoldierStance currentStance, bool carryingBergen, out SoldierStance nextStance);

    private bool TryApplySelectedStance(StanceTransitionResolver resolveNextStance)
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == _selectedSoldierId)
            {
                if (soldier.OrderKind == OrderKind.PilotDrone)
                {
                    return false;
                }

                if (!resolveNextStance(soldier.Stance, soldier.CarryingBergen, out var nextStance))
                {
                    return false;
                }

                _simulationHost.EnqueueCommand(PlayerCommandDto.SetStance(_selectedSoldierId, nextStance));
                return true;
            }
        }

        return false;
    }

    public bool HandleToggleStance()
    {
        return TryApplySelectedStance((SoldierStance current, bool carryingBergen, out SoldierStance next) =>
        {
            next = NextStanceForCycle(current, carryingBergen);
            return true;
        });
    }

    public bool HandleToggleProne()
    {
        return TryApplySelectedStance(TryResolveToggleProne);
    }

    public bool HandleToggleSprint()
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == _selectedSoldierId)
            {
                if (soldier.IsSprinting)
                {
                    _simulationHost.EnqueueCommand(PlayerCommandDto.SetSprint(_selectedSoldierId, false));
                    return true;
                }

                if (soldier.OrderKind != OrderKind.Hold && soldier.Stamina > 0.0f)
                {
                    _simulationHost.EnqueueCommand(PlayerCommandDto.SetSprint(_selectedSoldierId, true));
                    return true;
                }

                return false;
            }
        }

        return false;
    }
}
