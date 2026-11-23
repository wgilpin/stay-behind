using Godot;
using StayBehind.Core;

namespace StayBehind.CoreBridge;

public partial class SimulationHost
{
    public int PendingCommandCount => _pendingCommands.Count;

    public float ElapsedSeconds => _state != null ? Interop.ToSnapshot(_state).ElapsedSeconds : 0.0f;

    public bool IsPatrolRouted => _state != null && Interop.ToSnapshot(_state).IsPatrolRouted;

    public bool HasBergenCache => _state != null && CurrentSnapshot.HasBergenCache;

    public bool AllowOpenExtraction => _state != null && _state.AllowOpenExtraction;

    public int FirstAidKits => _state != null ? CurrentSnapshot.FirstAidKits : 0;

    public int ExtractedCount => _state != null ? CurrentSnapshot.ExtractedSoldierIds.Length : 0;

    public int LostCount => _state != null ? CurrentSnapshot.LostSoldierIds.Length : 0;

    public bool HasDrone => _state != null && CurrentSnapshot.HasDrone;

    public int DroneFlightMode =>
        _state != null && CurrentSnapshot.HasDrone
            ? (int)CurrentSnapshot.Drone.FlightMode
            : (int)StayBehind.Core.DroneFlightMode.Grounded;

    public float DroneBattery => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.Battery : 0.0f;

    public float DroneSignalQuality => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.SignalQuality : 0.0f;

    public string DroneOperatorId => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.OperatorId : "";

    public int Weather => _state != null ? (int)CurrentSnapshot.Weather : (int)WeatherCondition.Clear;

    public PatrolFallbackState CurrentPatrolFallbackState =>
        _state != null ? CurrentSnapshot.PatrolFallbackState : PatrolFallbackState.NotTriggered;

    public bool IsQrfEnabled => _state != null && CurrentSnapshot.IsQrfEnabled;

    public bool HasQrfTimer => _state != null && CurrentSnapshot.HasQrfTimer;

    public float QrfRemainingSeconds => _state != null ? CurrentSnapshot.QrfRemainingSeconds : 0.0f;

    public bool HasCommsRelay => _state != null && CurrentSnapshot.HasCommsRelay;

    public bool IsHeadworksVulnerable => _state != null && CurrentSnapshot.IsHeadworksVulnerable;

    public bool IsRelayRigged => _state != null && CurrentSnapshot.IsRelayRigged;

    public bool CanRigRelay => _state != null && CurrentSnapshot.CanRigRelay;

    public float EffectiveSightRange => _state != null ? CurrentSnapshot.EffectiveSightRange : Simulation.DefaultMaxSightRange;

    public float DroneMaxRange => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.MaxRange : 0.0f;

    public float DroneReconRadius => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.ReconRadius : 0.0f;

    public Vector3 DronePosition
    {
        get
        {
            if (_state == null || !CurrentSnapshot.HasDrone)
            {
                return Vector3.Zero;
            }

            var pos = CurrentSnapshot.Drone.Position;
            return new Vector3(pos.X, pos.Y, pos.Z);
        }
    }

    public void StageOperatorForBreachTest(string actorId, Vector3 position)
    {
        if (_state == null || string.IsNullOrWhiteSpace(actorId))
        {
            return;
        }

        _pendingCommands.Clear();
        _state = Interop.StageBreachOperator(_state, actorId, new Vec3(position.X, position.Y, position.Z));
        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
    }

    public void StageOperatorForCombatTest(string actorId, Vector3 position)
    {
        if (_state == null || string.IsNullOrWhiteSpace(actorId))
        {
            return;
        }

        _pendingCommands.Clear();
        _state = Interop.StageOperatorKeepPatrol(_state, actorId, new Vec3(position.X, position.Y, position.Z));
        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
    }

    public bool IsTacticalFixtureOpen(string nodeId)
    {
        var fixtures = CurrentSnapshot.TacticalFixtures;
        if (fixtures == null || string.IsNullOrEmpty(nodeId))
        {
            return false;
        }

        for (int i = 0; i < fixtures.Length; i++)
        {
            if (fixtures[i].Id == nodeId)
            {
                return fixtures[i].IsOpen;
            }
        }

        return false;
    }

    public Vector3 GetSoldierPosition(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                var p = snapshot.Soldiers[i].Position;
                return new Vector3(p.X, p.Y, p.Z);
            }
        }

        return Vector3.Zero;
    }

    private bool TryGetSoldier(string actorId, out SoldierSnapshotDto soldier)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                soldier = snapshot.Soldiers[i];
                return true;
            }
        }

        soldier = default;
        return false;
    }

    private bool TryGetPatrolMember(string patrolId, out PatrolMemberSnapshotDto member)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (snapshot.Patrol[i].Id == patrolId)
            {
                member = snapshot.Patrol[i];
                return true;
            }
        }

        member = default;
        return false;
    }

    public bool IsSoldierCarryingBergen(string actorId) =>
        TryGetSoldier(actorId, out var s) && s.CarryingBergen;

    public int GetSoldierOrderKind(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.OrderKind : -1;

    public int GetSoldierStance(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.Stance : -1;

    public int GetSoldierCoverGrade(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.CoverGrade : -1;

    public string GetSoldierAttackTargetId(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (s.AttackTargetId ?? "") : "";

    public int GetSoldierHp(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Hp : -1;

    public int GetSoldierRevivedCap(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.RevivedCap : -1;

    public int GetSoldierAmmoRounds(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.AmmoRounds : -1;

    public int GetSoldierGrenades(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Grenades : -1;

    public int GetActiveGrenadeCount() =>
        _state != null && CurrentSnapshot.ActiveGrenades != null ? CurrentSnapshot.ActiveGrenades.Length : 0;

    public StayBehind.Core.RifleCalibre GetSoldierEquippedCalibre(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.EquippedCalibre : StayBehind.Core.RifleCalibre.Nato556;

    public float GetSoldierHpRatio(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.HpRatio : -1.0f;

    public float GetSoldierStamina(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Stamina : -1.0f;

    public float GetSoldierMaxStamina(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.MaxStamina : -1.0f;

    public bool IsSoldierSprinting(string actorId) =>
        TryGetSoldier(actorId, out var s) && s.IsSprinting;

    public float GetSoldierAccuracyMultiplier(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.AccuracyMultiplier : -1.0f;

    public float GetSoldierFood(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Food : -1.0f;

    public float GetSoldierHydration(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Hydration : -1.0f;

    public float GetSoldierWarmth(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Warmth : -1.0f;

    public float GetSoldierDryness(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Dryness : -1.0f;

    public int GetPatrolHp(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) ? p.Hp : -1;

    public int GetPatrolPosture(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) ? (int)p.Posture : -1;

    public Vector3 GetPatrolPosition(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) ? new Vector3(p.Position.X, p.Position.Y, p.Position.Z) : Vector3.Zero;

    public bool IsPatrolArmoured(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) && p.IsArmoured;

    public void FinishHatchAndStepForTest(float seconds)
    {
        if (_state == null)
        {
            return;
        }

        int guard = 0;
        while (_hatchSequence.IsActive && guard++ < 100)
        {
            StepHatchSequence(0.25f);
        }

        float remaining = System.MathF.Max(0.0f, seconds);
        const float dt = 0.05f;
        while (remaining > 1e-4f && MissionOutcome == (int)MissionOutcomeKind.InProgress)
        {
            float stepDt = System.MathF.Min(dt, remaining);
            StepSimulationTick(stepDt);
            remaining -= stepDt;
        }
    }

    public Vector3 GetTacticalFixturePosition(string nodeId)
    {
        var fixtures = CurrentSnapshot.TacticalFixtures;
        if (fixtures == null || string.IsNullOrEmpty(nodeId))
        {
            return Vector3.Zero;
        }

        for (int i = 0; i < fixtures.Length; i++)
        {
            if (fixtures[i].Id == nodeId)
            {
                var p = fixtures[i].Position;
                return new Vector3(p.X, p.Y, p.Z);
            }
        }

        return Vector3.Zero;
    }

    public Vector3 GetLootNodePosition(string nodeId)
    {
        var nodes = CurrentSnapshot.LootNodes;
        if (nodes == null || string.IsNullOrEmpty(nodeId))
        {
            return Vector3.Zero;
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id == nodeId)
            {
                var p = nodes[i].Position;
                return new Vector3(p.X, p.Y, p.Z);
            }
        }

        return Vector3.Zero;
    }

    public int GetLootNodeItemCount(string nodeId)
    {
        var nodes = CurrentSnapshot.LootNodes;
        if (nodes == null || string.IsNullOrEmpty(nodeId))
        {
            return 0;
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id == nodeId)
            {
                var contents = nodes[i].Contents;
                if (contents == null)
                {
                    return 0;
                }

                int total = 0;
                for (int c = 0; c < contents.Length; c++)
                {
                    total += contents[c].Quantity;
                }

                return total;
            }
        }

        return 0;
    }

    public static SimulationState TryRecordDiscoveredOccupationIds(
        SimulationState state,
        System.Collections.Generic.IReadOnlyCollection<string> occupationIds)
    {
        if (state == null || occupationIds == null || occupationIds.Count == 0)
        {
            return state;
        }

        return Interop.RecordDiscoveredOccupationIds(state, occupationIds);
    }

    public bool RecordDiscoveredOccupationIds(System.Collections.Generic.IReadOnlyCollection<string> occupationIds)
    {
        if (_state == null || occupationIds == null || occupationIds.Count == 0)
        {
            return false;
        }

        SimulationState updated = TryRecordDiscoveredOccupationIds(_state, occupationIds);
        if (ReferenceEquals(updated, _state))
        {
            return false;
        }

        _state = updated;
        EmitSignal(SignalName.SnapshotChanged);
        return true;
    }

    public void EnqueueExtractAllForTest()
    {
        EnqueueCommand(PlayerCommandDto.ExtractSquad());
    }

    public void EnqueueCacheBergensForTest(string actorId)
    {
        EnqueueCommand(PlayerCommandDto.CacheBergens(actorId));
    }

    public void EnqueueUseKitItemAtForTest(string actorId, string kitKey, Vector3 targetPosition)
    {
        EnqueueCommand(PlayerCommandDto.UseKitItemAt(actorId, kitKey, new Vec3(targetPosition.X, targetPosition.Y, targetPosition.Z)));
    }

    public void StagePatrolMemberForTest(string patrolId, Vector3 position)
    {
        if (_state == null || string.IsNullOrWhiteSpace(patrolId))
        {
            return;
        }

        _pendingCommands.Clear();
        _state = Interop.StagePatrolMemberForTest(_state, patrolId, new Vec3(position.X, position.Y, position.Z));
        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
    }

    public void EliminateRemainingEnemyForceForTest()
    {
        if (_state == null)
        {
            return;
        }

        _pendingCommands.Clear();
        _state = Interop.EliminateRemainingEnemyForceForTest(_state);
        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
    }
}
