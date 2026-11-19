module StayBehind.Core.Tests.MovementNavigationRegressionTests

open System
open System.Globalization
open System.IO
open System.Numerics
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private parseFloatArray (raw: string) =
    raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun s -> Single.Parse(s.Trim(), CultureInfo.InvariantCulture))

let private closestPointOnTriangle3D (p: Vector3) (a: Vector3) (b: Vector3) (c: Vector3) : Vector3 =
    let ab = b - a
    let ac = c - a
    let ap = p - a
    let d1 = Vector3.Dot(ab, ap)
    let d2 = Vector3.Dot(ac, ap)
    if d1 <= 0.0f && d2 <= 0.0f then
        a
    else
        let bp = p - b
        let d3 = Vector3.Dot(ab, bp)
        let d4 = Vector3.Dot(ac, bp)
        if d3 >= 0.0f && d4 <= d3 then
            b
        else
            let vc = d1 * d4 - d3 * d2
            if vc <= 0.0f && d1 >= 0.0f && d3 <= 0.0f then
                let v = d1 / (d1 - d3)
                a + v * ab
            else
                let cp = p - c
                let d5 = Vector3.Dot(ab, cp)
                let d6 = Vector3.Dot(ac, cp)
                if d6 >= 0.0f && d5 <= d6 then
                    c
                else
                    let vb = d5 * d2 - d1 * d6
                    if vb <= 0.0f && d2 >= 0.0f && d6 <= 0.0f then
                        let w = d2 / (d2 - d6)
                        a + w * ac
                    else
                        let va = d3 * d6 - d5 * d4
                        if va <= 0.0f && (d4 - d3) >= 0.0f && (d5 - d6) >= 0.0f then
                            let w = (d4 - d3) / ((d4 - d3) + (d5 - d6))
                            b + w * (c - b)
                        else
                            let denom = 1.0f / (va + vb + vc)
                            let v = vb * denom
                            let w = vc * denom
                            a + ab * v + ac * w

let private pointInTriangleXZ (px: float32) (pz: float32) (a: Vector3) (b: Vector3) (c: Vector3) =
    let sign (x1: float32) (z1: float32) (x2: float32) (z2: float32) (x3: float32) (z3: float32) =
        (x1 - x3) * (z2 - z3) - (x2 - x3) * (z1 - z3)
    let d1 = sign px pz a.X a.Z b.X b.Z
    let d2 = sign px pz b.X b.Z c.X c.Z
    let d3 = sign px pz c.X c.Z a.X a.Z
    let hasNeg = (d1 < -1e-5f) || (d2 < -1e-5f) || (d3 < -1e-5f)
    let hasPos = (d1 > 1e-5f) || (d2 > 1e-5f) || (d3 > 1e-5f)
    not (hasNeg && hasPos)

[<Fact>]
let ``Vertical_navmesh_projection_prevents_sloped_terrain_XZ_shift_and_50mm_portal_oscillation`` () =
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    let navMatch = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""").Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success && polysMatch.Success)

    let rawCoords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts =
        [| for i in 0 .. 3 .. rawCoords.Length - 3 ->
               Vector3(rawCoords.[i], rawCoords.[i + 1], rawCoords.[i + 2]) |]

    let triangles =
        Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(([^)]+)\)")
        |> Seq.cast<Match>
        |> Seq.collect (fun m ->
            let idx =
                m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
            [| for k in 1 .. idx.Length - 2 -> verts.[idx.[0]], verts.[idx.[k]], verts.[idx.[k + 1]] |])
        |> Seq.toArray

    // Sunken-lane slope ramp coordinate where units previously oscillated across portal Z = 13.25
    let slopeTerrainPoint = Vector3(5.524f, -0.680f, 13.194f)
    let closest3D =
        triangles
        |> Array.map (fun (a, b, c) -> closestPointOnTriangle3D slopeTerrainPoint a b c)
        |> Array.minBy (fun q -> Vector3.DistanceSquared(slopeTerrainPoint, q))

    let slopeShiftXZ =
        MathF.Sqrt(
            (closest3D.X - slopeTerrainPoint.X) * (closest3D.X - slopeTerrainPoint.X)
            + (closest3D.Z - slopeTerrainPoint.Z) * (closest3D.Z - slopeTerrainPoint.Z))

    // Confirm the baked sloped navmesh sits above terrain and shifts 3D perpendicular projection > 8cm downhill past Z = 13.25
    Assert.True(slopeShiftXZ > 0.08f, $"Expected > 0.08m 3D slope shift, observed {slopeShiftXZ:F4}m")
    Assert.True(closest3D.Z > 13.25f, $"Expected 3D projection to shift downhill past Z=13.25, got Z={closest3D.Z:F4}")

    // Vertical segment projection ((x, 20, z) -> (x, -20, z)) minimizes pure XZ distance, giving 0.0m shift on walkable sloped triangles
    let containingTriangles =
        triangles
        |> Array.filter (fun (a, b, c) -> pointInTriangleXZ slopeTerrainPoint.X slopeTerrainPoint.Z a b c)
    Assert.NotEmpty(containingTriangles)

    let sensorPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.cs")
    let sensorText = File.ReadAllText(sensorPath)
    Assert.Contains("MapGetClosestPointToSegment", sensorText)
    Assert.Contains("ProjectToNavMesh", sensorText)
    Assert.DoesNotContain("candidate.LengthSquared() > 0.0025f", sensorText)

    let cmdPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input", "CommandController.cs")
    let cmdText = File.ReadAllText(cmdPath)
    Assert.Contains("MapGetClosestPointToSegment", cmdText)

[<Fact>]
let ``Patrol_sensor_seam_prevents_Engaging_to_Patrolling_velocity_dropout_and_obstacle_shadow_oscillation`` () =
    let config = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)
    let rawState0 = Interop.CreateSlice1Scenario config
    let state0 =
        let s4Pos = rawState0.Soldiers.[ActorId "soldier-4"].Position
        let seededPatrol =
            rawState0.Patrol
            |> Map.change (ActorId "patrol-5") (Option.map (fun p ->
                { p with
                    Awareness = 1.0f
                    Facing = Simulation.directionXZ p.Position s4Pos p.Facing
                    KnownThreatPosition = Some s4Pos }))
        { rawState0 with Patrol = seededPatrol }
    let snap0 = Interop.ToSnapshot state0
    let patrol5 = snap0.Patrol |> Array.find (fun (p: PatrolMemberSnapshotDto) -> p.Id = "patrol-5")
    Assert.True(patrol5.HasWaypoint)

    // Tick 1: patrol-5 spots soldier-4 at 30m (> 22m WeaponRange, <= 35m bergen detection range) and enters Engaging
    let engageSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-5"; Steer = Vec3.create -1.0f 0.0f 0.0f } |],
            [| { ObserverId = "patrol-5"
                 TargetId = "soldier-4"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 30.0f } |])
    let emptyCmds : PlayerCommandDto array = Array.empty
    let step1 = Interop.Step state0 (1.0f / 60.0f) emptyCmds engageSensors
    let p5After1 = step1.Snapshot.Patrol |> Array.find (fun (p: PatrolMemberSnapshotDto) -> p.Id = "patrol-5")
    Assert.Equal(PatrolPostureKind.Engaging, p5After1.Posture)

    // Tick 2A (broken seam behavior): LOS drops without emitting fallback waypoint NavSteer -> unit freezes for a tick
    let droppedSteerSensors = SensorSnapshotDto(Array.empty, Array.empty)
    let step2Broken = Interop.Step step1.State (1.0f / 60.0f) emptyCmds droppedSteerSensors
    let p5Broken = step2Broken.Snapshot.Patrol |> Array.find (fun (p: PatrolMemberSnapshotDto) -> p.Id = "patrol-5")
    Assert.Equal(PatrolPostureKind.Patrolling, p5Broken.Posture)
    Assert.Equal(0.0f, Vec3.distance p5After1.Position p5Broken.Position, 5)

    // Tick 2B (fixed seam behavior): fallback waypoint steer is always emitted when LOS is absent -> continuous movement
    let wpDir = Vec3.normalize (Vec3.sub p5After1.CurrentWaypoint p5After1.Position)
    let fallbackSteerSensors =
        SensorSnapshotDto([| { ActorId = "patrol-5"; Steer = wpDir } |], Array.empty)
    let step2Fixed = Interop.Step step1.State (1.0f / 60.0f) emptyCmds fallbackSteerSensors
    let p5Fixed = step2Fixed.Snapshot.Patrol |> Array.find (fun (p: PatrolMemberSnapshotDto) -> p.Id = "patrol-5")
    Assert.Equal(PatrolPostureKind.Patrolling, p5Fixed.Posture)
    Assert.True(Vec3.distance p5After1.Position p5Fixed.Position > 0.05f)

    // Tick 2C (obstacle-corner pursuit retention outside WeaponRange): patrol keeps closing without firing through obstacle
    let pursuitSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-5"; Steer = Vec3.create -1.0f 0.0f 0.0f } |],
            [| { ObserverId = "patrol-5"
                 TargetId = "soldier-4"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 30.0f } |])
    let step2Pursuit = Interop.Step step1.State (1.0f / 60.0f) emptyCmds pursuitSensors
    let p5Pursuit = step2Pursuit.Snapshot.Patrol |> Array.find (fun (p: PatrolMemberSnapshotDto) -> p.Id = "patrol-5")
    Assert.Equal(PatrolPostureKind.Engaging, p5Pursuit.Posture)
    Assert.True(Vec3.distance p5After1.Position p5Pursuit.Position > 0.05f)
    Assert.DoesNotContain(step2Pursuit.Events, fun ev -> ev.Kind = SimEventKind.ShotFired)

    let repoRoot = findRepoRoot ()
    let sensorPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.cs")
    let sensorText = File.ReadAllText(sensorPath)
    Assert.Contains("BergenDetectionRangeMultiplier", sensorText)
    Assert.Contains("KneelingDetectionRangeMultiplier", sensorText)
    Assert.Contains("patrolDetectionMultiplier", sensorText)
    Assert.DoesNotContain("else if (patrol.Posture == PatrolPostureKind.Patrolling && patrol.HasWaypoint)", sensorText)

[<Fact>]
let ``Zero_delta_PreviewCommands_preserves_ElapsedSeconds_and_ActorPresenter_guards_moving_pose_continuity`` () =
    let state0 = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    let moveCmds = [| PlayerCommandDto.Move("soldier-2", Vec3.create -2.0f 0.0f -5.0f) |]
    let step1 =
        Interop.Step
            state0
            (1.0f / 60.0f)
            moveCmds
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))

    let s2Stepped = step1.Snapshot.Soldiers |> Array.find (fun (s: SoldierSnapshotDto) -> s.Id = "soldier-2")
    let previewSnap =
        Interop.PreviewCommands step1.State [| PlayerCommandDto.SetSprint("soldier-1", true) |]
    let s2Preview = previewSnap.Soldiers |> Array.find (fun (s: SoldierSnapshotDto) -> s.Id = "soldier-2")

    // PreviewCommands does not advance ElapsedSeconds or positions; ActorPresenter must detect zero-time previews
    Assert.Equal(step1.Snapshot.ElapsedSeconds, previewSnap.ElapsedSeconds, 6)
    Assert.Equal(s2Stepped.Position.X, s2Preview.Position.X, 6)
    Assert.Equal(s2Stepped.Position.Z, s2Preview.Position.Z, 6)
    Assert.Equal(OrderKind.MoveTo, s2Preview.OrderKind)

    let repoRoot = findRepoRoot ()
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("_lastPresentedElapsedSeconds", presenterText)
    Assert.Contains("_actorMovingStates", presenterText)
    Assert.Contains("_moveStateHoldTimers", presenterText)
