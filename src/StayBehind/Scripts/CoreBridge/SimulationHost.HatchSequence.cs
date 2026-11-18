using Godot;
using StayBehind.Core;
using StayBehind.Presentation;

namespace StayBehind.CoreBridge;

public partial class SimulationHost
{
    private BaseEntrancePresenter _baseEntrancePresenter;
    private readonly HatchSequenceState _hatchSequence = new();

    public bool IsHatchIntroActive => _hatchSequence.ShouldHoldSimulation;
    public HatchSequencePhase CurrentHatchPhase => _hatchSequence.Phase;

    private void ResolveBaseEntrancePresenter()
    {
        _baseEntrancePresenter = GetNodeOrNull<BaseEntrancePresenter>(BaseEntrancePresenterPath)
                                 ?? GetNodeOrNull<BaseEntrancePresenter>("../BaseEntrancePresenter");
    }

    private Vec3 ResolveHatchCenterVec3(SimulationSnapshotDto snapshot)
    {
        var spaceState = IsInsideTree()
            ? (_baseEntrancePresenter?.GetWorld3D()?.DirectSpaceState ?? _actorPresenter?.GetWorld3D()?.DirectSpaceState)
            : null;

        Vec3 hatchCenter = snapshot.BaseEntranceZone.Center;
        if (_baseEntrancePresenter != null && _baseEntrancePresenter.TryGetHatchWorldCenter(out var worldCenter))
        {
            return new Vec3(worldCenter.X, worldCenter.Y, worldCenter.Z);
        }

        if (spaceState != null)
        {
            return new Vec3(
                hatchCenter.X,
                Sensors.SpatialSensorService.SampleTerrainHeight(spaceState, hatchCenter.X, hatchCenter.Z),
                hatchCenter.Z);
        }

        return hatchCenter;
    }

    private void InitializeHatchSequenceOnBoot(SimulationSnapshotDto snapshot)
    {
        _hatchSequence.Reset();
        if (snapshot == null || !snapshot.HasBaseEntrance || snapshot.Soldiers == null || snapshot.Soldiers.Length == 0)
        {
            _baseEntrancePresenter?.SetHatchOpenFraction(0.0f);
            _actorPresenter?.ApplyHatchSequence(null);
            return;
        }

        var spaceState = IsInsideTree()
            ? (_baseEntrancePresenter?.GetWorld3D()?.DirectSpaceState ?? _actorPresenter?.GetWorld3D()?.DirectSpaceState)
            : null;

        var ids = new string[snapshot.Soldiers.Length];
        var spawns = new Vec3[snapshot.Soldiers.Length];
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            ids[i] = snapshot.Soldiers[i].Id;
            var pos = snapshot.Soldiers[i].Position;
            float groundY = spaceState != null
                ? Sensors.SpatialSensorService.SampleTerrainHeight(spaceState, pos.X, pos.Z)
                : pos.Y;
            spawns[i] = new Vec3(pos.X, groundY, pos.Z);
        }

        Vec3 hatchCenter = ResolveHatchCenterVec3(snapshot);
        _hatchSequence.BeginIntro(ids, hatchCenter, spawns);
        _baseEntrancePresenter?.SetHatchOpenFraction(_hatchSequence.HatchOpenFraction);
        _actorPresenter?.ApplyHatchSequence(_hatchSequence);
    }

    private void StartHatchExtraction(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasBaseEntrance || snapshot.ExtractedSoldierIds == null || snapshot.ExtractedSoldierIds.Length == 0)
        {
            return;
        }

        var spaceState = IsInsideTree()
            ? (_baseEntrancePresenter?.GetWorld3D()?.DirectSpaceState ?? _actorPresenter?.GetWorld3D()?.DirectSpaceState)
            : null;

        var extractedIds = snapshot.ExtractedSoldierIds;
        var positions = new Vec3[extractedIds.Length];
        for (int i = 0; i < extractedIds.Length; i++)
        {
            string id = extractedIds[i];
            Vec3 pos = snapshot.BaseEntranceZone.Center;
            for (int s = 0; s < snapshot.Soldiers.Length; s++)
            {
                if (snapshot.Soldiers[s].Id == id)
                {
                    pos = snapshot.Soldiers[s].Position;
                    break;
                }
            }

            float groundY = spaceState != null
                ? Sensors.SpatialSensorService.SampleTerrainHeight(spaceState, pos.X, pos.Z)
                : pos.Y;
            positions[i] = new Vec3(pos.X, groundY, pos.Z);
        }

        Vec3 hatchCenter = ResolveHatchCenterVec3(snapshot);
        _hatchSequence.BeginExtraction(extractedIds, hatchCenter, positions);
        _baseEntrancePresenter?.SetHatchOpenFraction(_hatchSequence.HatchOpenFraction);
        _actorPresenter?.ApplyHatchSequence(_hatchSequence);
    }

    public bool TriggerHatchExtractionForTest()
    {
        var snapshot = CurrentSnapshot;
        if (snapshot == null || !snapshot.HasBaseEntrance || snapshot.Soldiers == null || snapshot.Soldiers.Length == 0)
        {
            return false;
        }

        var livingIds = new System.Collections.Generic.List<string>();
        var positions = new System.Collections.Generic.List<Vec3>();
        var spaceState = IsInsideTree()
            ? (_baseEntrancePresenter?.GetWorld3D()?.DirectSpaceState ?? _actorPresenter?.GetWorld3D()?.DirectSpaceState)
            : null;

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Hp <= 0)
            {
                continue;
            }

            livingIds.Add(snapshot.Soldiers[i].Id);
            var pos = snapshot.Soldiers[i].Position;
            float groundY = spaceState != null
                ? Sensors.SpatialSensorService.SampleTerrainHeight(spaceState, pos.X, pos.Z)
                : pos.Y;
            positions.Add(new Vec3(pos.X, groundY, pos.Z));
        }

        if (livingIds.Count == 0)
        {
            return false;
        }

        _hatchSequence.BeginExtraction(livingIds.ToArray(), ResolveHatchCenterVec3(snapshot), positions.ToArray());
        _baseEntrancePresenter?.SetHatchOpenFraction(_hatchSequence.HatchOpenFraction);
        _actorPresenter?.ApplyHatchSequence(_hatchSequence);
        return true;
    }

    private void StepHatchSequence(float deltaSeconds)
    {
        if (_isPaused || !_hatchSequence.IsActive)
        {
            return;
        }

        _hatchSequence.Step(deltaSeconds);
        _baseEntrancePresenter?.SetHatchOpenFraction(_hatchSequence.HatchOpenFraction);
        _actorPresenter?.ApplyHatchSequence(_hatchSequence);
    }
}
