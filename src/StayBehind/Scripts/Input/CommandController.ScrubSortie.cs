using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public enum ExtractRequestAction
    {
        Reject = 0,
        OpenScrubPrompt = 1,
        DispatchScrubSortie = 2,
        DispatchNormalExtract = 3,
    }

    [Signal]
    public delegate void ScrubSortiePromptChangedEventHandler(bool visible);

    private bool _isScrubSortiePromptOpen;

    public bool IsScrubSortiePromptOpen => _isScrubSortiePromptOpen;

    public static bool ShouldPromptScrubSortie(SimulationSnapshotDto snapshot)
    {
        return snapshot != null &&
            snapshot.Outcome == MissionOutcomeKind.InProgress &&
            snapshot.HasBaseEntrance &&
            snapshot.CanExtract &&
            snapshot.CanScrubSortie;
    }

    public static ExtractRequestAction ResolveExtractRequestAction(
        SimulationSnapshotDto snapshot,
        bool isPromptAlreadyOpen)
    {
        if (snapshot == null ||
            snapshot.Outcome != MissionOutcomeKind.InProgress ||
            !snapshot.CanExtract)
        {
            return ExtractRequestAction.Reject;
        }

        if (ShouldPromptScrubSortie(snapshot))
        {
            return isPromptAlreadyOpen
                ? ExtractRequestAction.DispatchScrubSortie
                : ExtractRequestAction.OpenScrubPrompt;
        }

        return ExtractRequestAction.DispatchNormalExtract;
    }

    public static bool IsBaseEntranceExtractCommand(
        SimulationSnapshotDto snapshot,
        PlayerCommandDto command)
    {
        if (snapshot == null || !snapshot.HasBaseEntrance)
        {
            return false;
        }

        return command.Kind == PlayerCommandKind.Extract;
    }

    public static bool IsBaseEntranceExtractBatch(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<PlayerCommandDto> commands)
    {
        if (snapshot == null || !snapshot.HasBaseEntrance || commands == null || commands.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < commands.Count; i++)
        {
            if (!IsBaseEntranceExtractCommand(snapshot, commands[i]))
            {
                return false;
            }
        }

        return true;
    }

    public static bool TryBuildScrubSortieCommand(
        SimulationSnapshotDto snapshot,
        string preferredSoldierId,
        out PlayerCommandDto command)
    {
        command = default;
        if (!ShouldPromptScrubSortie(snapshot) || snapshot.Soldiers == null)
        {
            return false;
        }

        string chosenId = null;
        if (!string.IsNullOrEmpty(preferredSoldierId))
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                if (snapshot.Soldiers[i].Id == preferredSoldierId && snapshot.Soldiers[i].Hp > 0)
                {
                    chosenId = preferredSoldierId;
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(chosenId))
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                if (snapshot.Soldiers[i].Hp > 0)
                {
                    chosenId = snapshot.Soldiers[i].Id;
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(chosenId))
        {
            return false;
        }

        command = PlayerCommandDto.UseKitItem(chosenId, SortieResolution.ScrubSortieKitKey);
        return true;
    }

    public void SetScrubSortiePromptOpen(bool open)
    {
        if (_isScrubSortiePromptOpen == open)
        {
            return;
        }

        _isScrubSortiePromptOpen = open;
        if (IsInsideTree())
        {
            EmitSignal(SignalName.ScrubSortiePromptChanged, _isScrubSortiePromptOpen);
        }
    }

    private void SyncScrubSortiePromptState()
    {
        if (!_isScrubSortiePromptOpen)
        {
            return;
        }

        if (_simulationHost == null || !ShouldPromptScrubSortie(_simulationHost.CurrentSnapshot))
        {
            SetScrubSortiePromptOpen(false);
        }
    }

    private bool TryInterceptUntouchedExtractOrConfirm(SimulationSnapshotDto snapshot)
    {
        var action = ResolveExtractRequestAction(snapshot, _isScrubSortiePromptOpen);
        if (action == ExtractRequestAction.OpenScrubPrompt)
        {
            SetScrubSortiePromptOpen(true);
            return true;
        }

        if (action == ExtractRequestAction.DispatchScrubSortie)
        {
            return ConfirmScrubSortie();
        }

        SetScrubSortiePromptOpen(false);
        return false;
    }

    public bool ConfirmScrubSortie()
    {
        if (_simulationHost == null ||
            !TryBuildScrubSortieCommand(_simulationHost.CurrentSnapshot, _selectedSoldierId, out var cmd))
        {
            SetScrubSortiePromptOpen(false);
            return false;
        }

        SetScrubSortiePromptOpen(false);
        _simulationHost.EnqueueCommand(cmd);
        return true;
    }

    public void CancelScrubSortiePrompt()
    {
        SetScrubSortiePromptOpen(false);
    }
}
