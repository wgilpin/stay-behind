using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public bool HandleCacheBergens()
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

        if (_simulationHost.HasBergenCache)
        {
            return false;
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.CacheBergens(_selectedSoldierId));
        return true;
    }

    public static bool CanTriggerRetreatSquad(bool allowOpenExtraction, int missionOutcome)
    {
        return allowOpenExtraction && missionOutcome == (int)MissionOutcomeKind.InProgress;
    }

    public static bool CanTriggerRetreatSquadForSnapshot(SimulationSnapshotDto snapshot)
    {
        return snapshot != null && snapshot.CanRetreatMapEdge;
    }

    public static bool TryResolveBaseEntranceRightClick(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot == null ||
            string.IsNullOrEmpty(selectedSoldierId) ||
            !snapshot.HasBaseEntrance ||
            !snapshot.CanExtract)
        {
            return false;
        }

        command = PlayerCommandDto.Extract(selectedSoldierId);
        return true;
    }

    public static bool TryResolveBergenCacheRightClick(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot == null ||
            string.IsNullOrEmpty(selectedSoldierId) ||
            !snapshot.HasBaseEntrance ||
            !snapshot.HasBergenCache)
        {
            return false;
        }

        var soldiers = snapshot.Soldiers;
        if (soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < soldiers.Length; i++)
        {
            if (soldiers[i].Id != selectedSoldierId || soldiers[i].Hp <= 0)
            {
                continue;
            }

            var pos = soldiers[i].Position;
            var cache = snapshot.BergenCachePosition;
            float dx = pos.X - cache.X;
            float dy = pos.Y - cache.Y;
            float dz = pos.Z - cache.Z;
            float distSq = dx * dx + dy * dy + dz * dz;
            if (distSq <= Simulation.DefaultExtractionRadius * Simulation.DefaultExtractionRadius)
            {
                command = PlayerCommandDto.RetrieveBergens(selectedSoldierId);
            }
            else
            {
                command = PlayerCommandDto.Move(selectedSoldierId, cache);
            }

            return true;
        }

        return false;
    }
}
