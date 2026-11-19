module StayBehind.Core.Tests.PatrolGoalsTests

open System
open System.Globalization
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private parseFloatArray (raw: string) =
    raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun s -> Single.Parse(s.Trim(), CultureInfo.InvariantCulture))

let private pointToSegmentDistanceSqXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) =
    let abx = bx - ax
    let abz = bz - az
    let apx = px - ax
    let apz = pz - az
    let lenSq = abx * abx + abz * abz
    let t = if lenSq <= 1e-8f then 0.0f else Math.Clamp((apx * abx + apz * abz) / lenSq, 0.0f, 1.0f)
    let cx = ax + t * abx - px
    let cz = az + t * abz - pz
    cx * cx + cz * cz

let private pointInTriangleXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    let sign (x1: float32) (z1: float32) (x2: float32) (z2: float32) (x3: float32) (z3: float32) =
        (x1 - x3) * (z2 - z3) - (x2 - x3) * (z1 - z3)
    let d1 = sign px pz ax az bx bz
    let d2 = sign px pz bx bz cx cz
    let d3 = sign px pz cx cz ax az
    let hasNeg = (d1 < -1e-5f) || (d2 < -1e-5f) || (d3 < -1e-5f)
    let hasPos = (d1 > 1e-5f) || (d2 > 1e-5f) || (d3 > 1e-5f)
    not (hasNeg && hasPos)

let private pointToTriangleDistanceXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    if pointInTriangleXZ px pz ax az bx bz cx cz then 0.0f
    else
        let d1 = pointToSegmentDistanceSqXZ px pz ax az bx bz
        let d2 = pointToSegmentDistanceSqXZ px pz bx bz cx cz
        let d3 = pointToSegmentDistanceSqXZ px pz cx cz ax az
        MathF.Sqrt(MathF.Min(d1, MathF.Min(d2, d3)))

let private decodeGridMapCells (gmBlock: string) =
    let m = Regex("""PackedInt32Array\(([^)]+)\)""").Match(gmBlock)
    if not m.Success then Array.empty
    else
        let raw =
            m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
        [| for i in 0 .. 3 .. raw.Length - 3 do
               let xy = raw.[i]
               let zWord = raw.[i + 1]
               let ix = int (int16 (xy &&& 0xFFFF))
               let iz = int (int16 (zWord &&& 0xFFFF))
               yield float32 ix + 0.5f, float32 iz + 0.5f |]

[<Fact>]
let ``Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops`` () =
    let cfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac)
    Assert.Equal(PatrolGoalKind.Bivouac, cfg.PatrolGoal)
    Assert.True(cfg.HasCampfire)
    Assert.True(cfg.WaypointDwellSeconds > 0.0f)

    let state0 = Interop.CreateSlice1Scenario cfg
    let snap0 = Interop.ToSnapshot state0

    Assert.Equal(PatrolGoalKind.Bivouac, snap0.PatrolGoal)
    Assert.True(snap0.HasCampfire)
    let firePos = snap0.CampfirePosition
    Assert.True(firePos.Z <= -15.0f, $"Expected campfire in northern farmyard clearing, got Z={firePos.Z}")

    // All 6 Bivouac members start stationary (HasMoveTarget = false): patrol-1..3 warmers, patrol-4..6 outer sentries
    Assert.Equal(6, snap0.Patrol.Length)
    for p in snap0.Patrol do
        Assert.False(p.HasMoveTarget, $"Expected Bivouac member {p.Id} to start stationary with HasMoveTarget = false")

    let warmers0 =
        snap0.Patrol
        |> Array.filter (fun p -> state0.Patrol.[ActorId p.Id].IsCampfireWarmer)
    let outerSentries0 =
        snap0.Patrol
        |> Array.filter (fun p -> not state0.Patrol.[ActorId p.Id].IsCampfireWarmer)

    Assert.Equal(3, warmers0.Length)
    Assert.Equal(3, outerSentries0.Length)

    for w in warmers0 do
        let distToFire = Vec3.distance (Vec3.flattenXZ w.Position) (Vec3.flattenXZ firePos)
        Assert.True(distToFire >= 1.2f && distToFire <= 4.5f, $"Warmer {w.Id} dist to fire was {distToFire}")
        let expectedFacing = Vec3.normalize (Vec3.flattenXZ (Vec3.sub firePos w.Position))
        let dot = Vec3.dot (Vec3.normalize (Vec3.flattenXZ w.Facing)) expectedFacing
        Assert.True(dot > 0.95f, $"Expected warmer {w.Id} facing campfire (dot={dot})")
        Assert.True(
            w.Stance = SoldierStance.Kneeling || w.Stance = SoldierStance.Standing,
            $"Expected warmer {w.Id} in Kneeling or Standing rest, got {w.Stance}")

    Assert.True(
        warmers0 |> Array.exists (fun w -> w.Stance = SoldierStance.Kneeling),
        "Expected at least one Bivouac campfire warmer resting in Kneeling stance")

    let initialOuterFacingById =
        outerSentries0
        |> Array.map (fun s ->
            let memberState = state0.Patrol.[ActorId s.Id]
            let expectedFacing =
                match List.tryHead memberState.Waypoints with
                | Some wp -> Vec3.normalize (Vec3.flattenXZ (Vec3.sub wp memberState.PostAnchor))
                | None -> Vec3.normalize (Vec3.flattenXZ s.Facing)
            let dot = Vec3.dot (Vec3.normalize (Vec3.flattenXZ s.Facing)) expectedFacing
            Assert.True(dot > 0.95f, $"Expected outer sentry {s.Id} facing outward post direction (dot={dot})")
            s.Id, expectedFacing)
        |> Map.ofArray

    // Step 10.0s with zero squad contact: every Bivouac member stays within 0.01m of PostAnchor with HasMoveTarget = false
    let mutable state = state0
    for _ in 1 .. 40 do
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                       yield { ActorId = p.Id; Steer = dir } |]
        let stepRes = Interop.Step state 0.25f Array.empty (SensorSnapshotDto(steers))
        state <- stepRes.State

    let snapAfter = Interop.ToSnapshot state
    for p in snapAfter.Patrol do
        let postAnchor = state.Patrol.[ActorId p.Id].PostAnchor
        Assert.False(p.HasMoveTarget, $"Expected Bivouac member {p.Id} to remain stationary after 10.0s")
        Assert.True(
            Vec3.distance (Vec3.flattenXZ p.Position) (Vec3.flattenXZ postAnchor) <= 0.01f,
            $"Expected Bivouac member {p.Id} within 0.01m of PostAnchor")

    for w in warmers0 do
        let after = snapAfter.Patrol |> Array.find (fun p -> p.Id = w.Id)
        Assert.True(state.Patrol.[ActorId w.Id].IsCampfireWarmer)
        let expectedFacing = Vec3.normalize (Vec3.flattenXZ (Vec3.sub firePos after.Position))
        Assert.True(Vec3.dot (Vec3.normalize (Vec3.flattenXZ after.Facing)) expectedFacing > 0.95f)

    for s in outerSentries0 do
        let after = snapAfter.Patrol |> Array.find (fun p -> p.Id = s.Id)
        Assert.False(state.Patrol.[ActorId s.Id].IsCampfireWarmer)
        let expectedFacing = initialOuterFacingById.[s.Id]
        Assert.True(
            Vec3.dot (Vec3.normalize (Vec3.flattenXZ after.Facing)) expectedFacing > 0.95f,
            $"Expected outer sentry {s.Id} to preserve initial post direction after 10.0s")

    // WaypointPatrol still advances across waypoint loops when given nav steering
    let wpCfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.WaypointPatrol)
    let mutable wpState = Interop.CreateSlice1Scenario wpCfg
    let wpSnap0 = Interop.ToSnapshot wpState
    let wpInitPos = wpSnap0.Patrol |> Array.map (fun p -> p.Id, p.Position) |> Map.ofArray
    for _ in 1 .. 16 do
        let snap = Interop.ToSnapshot wpState
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                       yield { ActorId = p.Id; Steer = dir } |]
        wpState <- (Interop.Step wpState 0.25f Array.empty (SensorSnapshotDto(steers))).State
    let wpSnapEnd = Interop.ToSnapshot wpState
    for p in wpSnapEnd.Patrol do
        let moved = Vec3.distance (Vec3.flattenXZ wpInitPos.[p.Id]) (Vec3.flattenXZ p.Position)
        Assert.True(moved > 1.0f, $"Expected WaypointPatrol member {p.Id} to walk waypoint loop, moved {moved:F2}m")

[<Fact>]
let ``VillageSweep_advances_patrol_southward_with_building_inspection_dwells_and_updates_Facing_and_MoveTarget`` () =
    let cfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)
    Assert.Equal(PatrolGoalKind.VillageSweep, cfg.PatrolGoal)
    Assert.False(cfg.HasCampfire)
    Assert.True(cfg.WaypointDwellSeconds > 0.0f)
    Assert.Equal(6, cfg.Patrol.Length)

    // Verify northern separation (> 35m from sunken-lane soldiers at t = 0)
    for p in cfg.Patrol do
        for s in cfg.Soldiers do
            let dist = Vec3.distance (Vec3.flattenXZ p.Position) (Vec3.flattenXZ s.Position)
            Assert.True(dist > 35.0f, $"Expected VillageSweep spawn {p.Id} > 35m from {s.Id}, got {dist:F2}m")

    // Verify building inspection and southward progression waypoints exist across BarnOutbuilding & FarmShed
    let allWaypoints = cfg.Patrol |> Array.collect (fun p -> p.Waypoints)
    let hasBarnInspection =
        allWaypoints |> Array.exists (fun wp -> wp.X >= 3.5f && wp.X <= 14.0f && wp.Z >= -14.5f && wp.Z <= -9.5f)
    let hasShedInspection =
        allWaypoints |> Array.exists (fun wp -> wp.X >= -7.0f && wp.X <= 3.0f && wp.Z >= -14.5f && wp.Z <= -8.5f)
    let reachesSouthSector =
        allWaypoints |> Array.exists (fun wp -> wp.Z >= -1.0f)
    Assert.True(hasBarnInspection, "Expected VillageSweep routes to include BarnOutbuilding yard/doorway inspection waypoint")
    Assert.True(hasShedInspection, "Expected VillageSweep routes to include FarmShed yard/doorway inspection waypoint")
    Assert.True(reachesSouthSector, "Expected VillageSweep routes to sweep south toward wall/entry-lane sector")

    let mutable state = Interop.CreateSlice1Scenario cfg
    let snap0 = Interop.ToSnapshot state
    Assert.Equal(PatrolGoalKind.VillageSweep, snap0.PatrolGoal)
    Assert.False(snap0.HasCampfire)
    for p in snap0.Patrol do
        Assert.True(p.HasMoveTarget, $"Expected VillageSweep member {p.Id} to start with HasMoveTarget=true")
        Assert.Equal(SoldierStance.Standing, p.Stance)

    let initialZById = snap0.Patrol |> Array.map (fun p -> p.Id, p.Position.Z) |> Map.ofArray
    let initialTargetById = snap0.Patrol |> Array.map (fun p -> p.Id, p.MoveTarget) |> Map.ofArray
    let dwellIds = System.Collections.Generic.HashSet<string>()
    let resumedWithNewTargetIds = System.Collections.Generic.HashSet<string>()
    let moveFacingChecked = System.Collections.Generic.HashSet<string>()
    let mutable scanFacingChangesObserved = 0
    let prevFacing = System.Collections.Generic.Dictionary<string, Vec3>()
    for p in snap0.Patrol do
        prevFacing.[p.Id] <- p.Facing

    for _ in 1 .. 60 do
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                       yield { ActorId = p.Id; Steer = dir } |]
        let res = Interop.Step state 0.25f Array.empty (SensorSnapshotDto(steers))
        state <- res.State

        for p in res.Snapshot.Patrol do
            if p.HasMoveTarget then
                let toTarget = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                if Vec3.lengthSq toTarget > 0.5f then
                    let dot = Vec3.dot (Vec3.normalize (Vec3.flattenXZ p.Facing)) toTarget
                    if dot > 0.9f then
                        ignore (moveFacingChecked.Add(p.Id))
                if dwellIds.Contains(p.Id) && Vec3.distance initialTargetById.[p.Id] p.MoveTarget > 0.5f then
                    ignore (resumedWithNewTargetIds.Add(p.Id))
            else
                ignore (dwellIds.Add(p.Id))
                let facingLen = Vec3.length (Vec3.flattenXZ p.Facing)
                Assert.True(facingLen > 0.95f && facingLen < 1.05f, $"Expected normalized XZ scan facing for {p.Id}")
                let dotPrev = Vec3.dot (Vec3.normalize (Vec3.flattenXZ p.Facing)) (Vec3.normalize (Vec3.flattenXZ prevFacing.[p.Id]))
                if dotPrev < 0.98f then
                    scanFacingChangesObserved <- scanFacingChangesObserved + 1
            prevFacing.[p.Id] <- p.Facing

    let snapEnd = Interop.ToSnapshot state
    Assert.Equal(6, moveFacingChecked.Count)
    Assert.True(dwellIds.Count >= 4, $"Expected patrol members to dwell at sweep waypoints, saw {dwellIds.Count}")
    Assert.True(resumedWithNewTargetIds.Count >= 4, $"Expected patrol members to advance MoveTarget after dwell, saw {resumedWithNewTargetIds.Count}")
    Assert.True(scanFacingChangesObserved > 0, "Expected patrol members to update Facing while scanning during inspection dwells")

    for p in snapEnd.Patrol do
        Assert.True(
            p.Position.Z > initialZById.[p.Id] + 6.0f,
            $"Expected sweep member {p.Id} to advance southward from Z={initialZById.[p.Id]:F2}, ended at Z={p.Position.Z:F2}")

[<Fact>]
let ``Bivouac_and_VillageSweep_presets_project_onto_baked_navmesh_and_clear_obstacles_and_cover`` () =
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success && polysMatch.Success, "NavigationMesh_farmstead must have baked vertices and polygons")

    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts = [| for i in 0 .. 3 .. coords.Length - 3 -> coords.[i], coords.[i + 2] |]
    let triangles =
        Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(([^)]+)\)")
        |> Seq.cast<Match>
        |> Seq.collect (fun m ->
            let idx =
                m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
            [| for k in 1 .. idx.Length - 2 -> idx.[0], idx.[k], idx.[k + 1] |])
        |> Seq.toArray

    let gmMatch = Regex("""\[node name="CoverGridMap" type="GridMap" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""").Match(tscnText)
    Assert.True(gmMatch.Success, "CoverGridMap missing")
    let coverCells = decodeGridMapCells gmMatch.Value

    let presets =
        [| "DefaultSlice1Config", Interop.DefaultSlice1Config()
           "VillageSweep", Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep) |]

    for presetName, cfg in presets do
        let points =
            [| for s in cfg.Soldiers -> $"{presetName}:soldier:{s.Id}", s.Position.X, s.Position.Z
               for p in cfg.Patrol -> $"{presetName}:patrol_spawn:{p.Id}", p.Position.X, p.Position.Z
               for p in cfg.Patrol do
                   for wi, wp in p.Waypoints |> Array.indexed ->
                       $"{presetName}:patrol_wp:{p.Id}[{wi}]", wp.X, wp.Z
               if cfg.HasCampfire then
                   yield $"{presetName}:CampfirePosition", cfg.CampfirePosition.X, cfg.CampfirePosition.Z
               yield $"{presetName}:PatrolRetreatExit", cfg.PatrolRetreatExit.X, cfg.PatrolRetreatExit.Z |]

        let failures = System.Collections.Generic.List<string>()
        for label, px, pz in points do
            let minDist =
                triangles
                |> Array.map (fun (i0, i1, i2) ->
                    let ax, az = verts.[i0]
                    let bx, bz = verts.[i1]
                    let cx, cz = verts.[i2]
                    pointToTriangleDistanceXZ px pz ax az bx bz cx cz)
                |> Array.min
            if minDist > 0.6f then
                failures.Add($"Point {label} at ({px}, {pz}) is {minDist:F3}m XZ from nearest baked navmesh triangle")

            let inFarmShed = px >= -6.0f && px <= 0.0f && pz >= -12.25f && pz <= -7.75f
            if inFarmShed then failures.Add($"{label} overlaps FarmShed Obstacles footprint")
            let inBarn = px >= 5.0f && px <= 12.0f && pz >= -18.0f && pz <= -13.0f
            if inBarn then failures.Add($"{label} overlaps BarnOutbuilding footprint")
            let inWestBank = px >= -8.25f && px <= -5.75f && pz >= 13.5f && pz <= 25.5f
            let inEastBank = px >= 5.75f && px <= 8.25f && pz >= 13.5f && pz <= 25.5f
            if inWestBank || inEastBank then failures.Add($"{label} overlaps SunkenLaneBank Cover footprint")
            let overlapsCover =
                coverCells |> Array.exists (fun (cx, cz) -> MathF.Abs(px - cx) < 0.65f && MathF.Abs(pz - cz) < 0.65f)
            if overlapsCover then failures.Add($"{label} at ({px}, {pz}) overlaps CoverGridMap Cover cell")
        Assert.True(failures.Count = 0, String.Join("\n", failures))

    // Legacy scenario constructors keep WaypointPatrol with zero dwell delay
    let legacyPatrolCfg : PatrolAiScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 18.0f
          WeaponCooldownSeconds = 1.0f
          WeaponDamage = 35
          Seed = 1u
          PatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 20.0f } |]
          Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = [| Vec3.create 2.0f 0.0f -20.0f; Vec3.create -2.0f 0.0f -20.0f |] } |] }
    let legacyState = Interop.CreatePatrolAiScenario legacyPatrolCfg
    Assert.Equal(PatrolGoalKind.WaypointPatrol, legacyState.PatrolGoal)
    Assert.Equal(0.0f, legacyState.WaypointDwellSeconds, 4)
    let legacySnap = Interop.ToSnapshot legacyState
    Assert.Equal(PatrolGoalKind.WaypointPatrol, legacySnap.PatrolGoal)
    Assert.False(legacySnap.HasCampfire)

    let legacySurvivalCfg : SurvivalScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 18.0f
          WeaponCooldownSeconds = 1.0f
          WeaponDamage = 35
          Seed = 1u
          PatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
          StartCarryingBergens = false
          FirstAidKits = 2
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 20.0f } |]
          Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = [| Vec3.create 2.0f 0.0f -20.0f; Vec3.create -2.0f 0.0f -20.0f |] } |] }
    let survivalState = Interop.CreateSurvivalScenario legacySurvivalCfg
    Assert.Equal(PatrolGoalKind.WaypointPatrol, survivalState.PatrolGoal)
    Assert.Equal(0.0f, survivalState.WaypointDwellSeconds, 4)
    Assert.False((Interop.ToSnapshot survivalState).HasCampfire)

[<Fact>]
let ``Campfire_presentation_goal_cycle_hotkey_and_HUD_wiring_preserve_ADR_0001_boundary`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotProj = File.ReadAllText(Path.Combine(gameDir, "project.godot"))
    let hostText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs"))
    let cmdText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let sensorText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    let presenterText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs"))
    let hudCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))

    // 1. project.godot binds cycle_patrol_goal to P (physical_keycode:80)
    Assert.Contains("cycle_patrol_goal={", godotProj)
    Assert.Contains("physical_keycode\":80", godotProj)

    // 2. SimulationHost exposes CurrentPatrolGoal, HasCampfire, CyclePatrolGoal
    Assert.Contains("CurrentPatrolGoal", hostText)
    Assert.Contains("HasCampfire", hostText)
    Assert.Contains("CyclePatrolGoal", hostText)

    // 3. CommandController handles P / cycle_patrol_goal via HandleCyclePatrolGoal cleanly
    Assert.Contains("cycle_patrol_goal", cmdText)
    Assert.Contains("Key.P", cmdText)
    Assert.Contains("HandleCyclePatrolGoal", cmdText)

    // 4. SpatialSensorService steers unengaged patrol members using HasMoveTarget / MoveTarget
    Assert.Contains("patrol.HasMoveTarget", sensorText)
    Assert.Contains("patrol.MoveTarget", sensorText)

    // 5. ActorPresenter renders campfire and respects patrol.Stance, patrol.HasMoveTarget, patrol.Facing
    Assert.Contains("BivouacCampfire", presenterText)
    Assert.Contains("PresentCampfire", presenterText)
    Assert.Contains("GetCampfireNode", presenterText)
    Assert.Contains("patrol.HasMoveTarget", presenterText)
    Assert.Contains("patrol.Stance", presenterText)
    Assert.Contains("patrol.Facing", presenterText)

    // 6. TacticalHud shows BIVOUAC / SWEEP on PatrolStatusLabel and P Goal on ControlLegendLabel
    Assert.Contains("BIVOUAC", hudCsText)
    Assert.Contains("SWEEP", hudCsText)
    Assert.Contains("P Goal", hudTscnText)

    // 7. Compiled StayBehind.dll reflection verification
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindPatrolGoalsTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        Assert.NotNull(hostType.GetProperty("CurrentPatrolGoal", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetProperty("HasCampfire", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetMethod("CyclePatrolGoal", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(cmdType.GetMethod("HandleCyclePatrolGoal", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(presenterType.GetMethod("GetCampfireNode", BindingFlags.Public ||| BindingFlags.Instance))

        let formatGoalTag = hudType.GetMethod("FormatPatrolGoalTag", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatGoalTag)
        Assert.Equal("BIVOUAC", formatGoalTag.Invoke(null, [| box PatrolGoalKind.Bivouac |]) :?> string)
        Assert.Equal("SWEEP", formatGoalTag.Invoke(null, [| box PatrolGoalKind.VillageSweep |]) :?> string)
    finally
        loadCtx.Unload()

    // 8. Pure F# boundary: StayBehind.Core retains zero GodotSharp references
    let referencedNames =
        typeof<SimulationState>.Assembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)
    Assert.DoesNotContain(referencedNames, fun n -> not (isNull n) && n.Contains("GodotSharp", StringComparison.OrdinalIgnoreCase))

[<Fact>]
let ``ISS_21_Bivouac_campfire_is_hidden_when_covered_by_FogOfWar`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let presenterText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs"))

    Assert.Contains("ShouldCampfireBeVisible", presenterText)
    Assert.Contains("IsVisibleAt", presenterText)
    Assert.DoesNotContain("_campfireNode.Visible = true;", presenterText)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCampfireFowTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let shouldShowMethod =
            presenterType.GetMethod(
                "ShouldCampfireBeVisible",
                BindingFlags.Public ||| BindingFlags.Static,
                null,
                [| typeof<bool>; typeof<bool> |],
                null)
        Assert.NotNull(shouldShowMethod)

        Assert.False(shouldShowMethod.Invoke(null, [| box true; box false |]) :?> bool)
        Assert.True(shouldShowMethod.Invoke(null, [| box true; box true |]) :?> bool)
        Assert.False(shouldShowMethod.Invoke(null, [| box false; box true |]) :?> bool)
        Assert.False(shouldShowMethod.Invoke(null, [| box false; box false |]) :?> bool)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Bivouac_outer_sentry_returns_to_PostAnchor_after_investigation_and_holds_stationary`` () =
    let cfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac)
    let state0 = Interop.CreateSlice1Scenario cfg
    let p4Id = ActorId "patrol-4"
    let p4Init = state0.Patrol.[p4Id]
    let postAnchor = p4Init.PostAnchor
    let expectedOutwardFacing =
        match List.tryHead p4Init.Waypoints with
        | Some wp -> Vec3.normalize (Vec3.flattenXZ (Vec3.sub wp postAnchor))
        | None -> Vec3.normalize (Vec3.flattenXZ p4Init.Facing)

    // Lure patrol-4 8m away from PostAnchor into Posture = Investigating
    let lurePos = Vec3.add postAnchor (Vec3.create 0.0f 0.0f 8.0f)
    let luredPatrol =
        state0.Patrol
        |> Map.change p4Id (Option.map (fun p ->
            { p with
                Position = lurePos
                Posture = Investigating
                Awareness = Acoustics.DefaultInvestigateAwareness
                InvestigateTarget = Some(lurePos, 0.5f)
                MoveTarget = None }))
    let mutable state = { state0 with Patrol = luredPatrol }

    // Step until InvestigateTarget expires, sentry returns to PostAnchor, and holds stationary
    let mutable sawReturnMove = false
    let mutable returnedAndStoppedAtTick = -1
    for tick in 1 .. 40 do
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let delta = Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)
                       if Vec3.lengthSq delta > 1e-6f then
                           yield { ActorId = p.Id; Steer = Vec3.normalize delta } |]
        let step = Interop.Step state 0.25f Array.empty (SensorSnapshotDto(steers))
        state <- step.State
        let p4 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
        if p4.HasMoveTarget then
            Assert.True(
                Vec3.distance (Vec3.flattenXZ p4.MoveTarget) (Vec3.flattenXZ postAnchor) <= 0.01f,
                $"Expected returning Bivouac sentry MoveTarget to be PostAnchor, got {p4.MoveTarget}")
            sawReturnMove <- true
        elif sawReturnMove && returnedAndStoppedAtTick < 0 then
            returnedAndStoppedAtTick <- tick

    Assert.True(sawReturnMove, "Expected lured Bivouac sentry to walk back toward PostAnchor after InvestigateTarget expired")
    Assert.True(returnedAndStoppedAtTick > 0, "Expected lured Bivouac sentry to arrive at PostAnchor and clear MoveTarget")

    // Continue stepping another 5.0s: must stay stationary at PostAnchor (never resume waypoint cycling)
    for _ in 1 .. 20 do
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let delta = Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)
                       if Vec3.lengthSq delta > 1e-6f then
                           yield { ActorId = p.Id; Steer = Vec3.normalize delta } |]
        state <- (Interop.Step state 0.25f Array.empty (SensorSnapshotDto(steers))).State
        let p4After = (Interop.ToSnapshot state).Patrol |> Array.find (fun p -> p.Id = "patrol-4")
        Assert.False(p4After.HasMoveTarget, "Expected returned Bivouac sentry to hold stationary without resuming waypoint cycling")
        Assert.True(
            Vec3.distance (Vec3.flattenXZ p4After.Position) (Vec3.flattenXZ postAnchor) <= 0.01f,
            $"Expected returned sentry within 0.01m of PostAnchor, was at {p4After.Position}")

    let finalP4 = (Interop.ToSnapshot state).Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    let finalDot = Vec3.dot (Vec3.normalize (Vec3.flattenXZ finalP4.Facing)) expectedOutwardFacing
    Assert.True(finalDot > 0.95f, $"Expected returned sentry to restore outward post facing (dot={finalDot:F3})")

[<Fact>]
let ``Parish_low_alert_Bivouac_holds_all_POI_sentries_stationary_while_high_alert_VillageSweep_moves`` () =
    let campfire = Vec3.create -56.0f 0.0f -13.0f
    let parishMap : RaidMapDefinition =
        { SiteId = ParishIds.ParishSectorSiteId
          Bounds = ParishGenerator.ParishBounds
          BaseEntrance = { Center = Vec3.create 0.0f 0.0f 88.0f; Radius = 8.0f; IsWoodland = true }
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -3.0f 0.0f 88.0f }
              { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create -1.0f 0.0f 88.0f }
              { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create 1.0f 0.0f 88.0f }
              { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 3.0f 0.0f 88.0f } ]
          BivouacPatrolSpawns =
            [ // Farmstead campfire warmers
              { Id = ActorId "farmstead_poi:patrol-1"; SpawnPosition = Vec3.create -58.0f 0.0f -12.0f; Waypoints = [ Vec3.create -58.0f 0.0f -12.0f ] }
              { Id = ActorId "farmstead_poi:patrol-2"; SpawnPosition = Vec3.create -54.0f 0.0f -12.0f; Waypoints = [ Vec3.create -54.0f 0.0f -12.0f ] }
              { Id = ActorId "farmstead_poi:patrol-3"; SpawnPosition = Vec3.create -56.0f 0.0f -15.2f; Waypoints = [ Vec3.create -56.0f 0.0f -15.2f ] }
              // Farmstead outer sentry
              { Id = ActorId "farmstead_poi:patrol-4"; SpawnPosition = Vec3.create -64.5f 0.0f -11.5f; Waypoints = [ Vec3.create -67.5f 0.0f -14.5f; Vec3.create -60.5f 0.0f -15.5f ] }
              // Roadside Relay POI sentries
              { Id = ActorId "roadside_relay_poi:patrol-1"; SpawnPosition = Vec3.create 58.0f 0.0f -11.5f; Waypoints = [ Vec3.create 58.0f 0.0f -16.0f; Vec3.create 61.5f 0.0f -11.5f ] }
              { Id = ActorId "roadside_relay_poi:patrol-2"; SpawnPosition = Vec3.create 50.0f 0.0f 3.0f; Waypoints = [ Vec3.create 45.0f 0.0f 3.0f; Vec3.create 50.0f 0.0f 8.0f ] }
              // Russian Garrison POI sentries
              { Id = ActorId "russian_garrison_poi:patrol-1"; SpawnPosition = Vec3.create -6.0f 0.0f -82.0f; Waypoints = [ Vec3.create -6.0f 0.0f -76.0f; Vec3.create -12.0f 0.0f -82.0f ] }
              { Id = ActorId "russian_garrison_poi:patrol-2"; SpawnPosition = Vec3.create 6.0f 0.0f -82.0f; Waypoints = [ Vec3.create 6.0f 0.0f -76.0f; Vec3.create 12.0f 0.0f -82.0f ] } ]
          SweepPatrolSpawns =
            [ { Id = ActorId "farmstead_poi:sweep-1"; SpawnPosition = Vec3.create -58.0f 0.0f -12.0f; Waypoints = [ Vec3.create -58.0f 0.0f -2.0f; Vec3.create -50.0f 0.0f -2.0f ] }
              { Id = ActorId "roadside_relay_poi:sweep-1"; SpawnPosition = Vec3.create 56.0f 0.0f -10.0f; Waypoints = [ Vec3.create 56.0f 0.0f 0.0f; Vec3.create 48.0f 0.0f 0.0f ] }
              { Id = ActorId "russian_garrison_poi:sweep-1"; SpawnPosition = Vec3.create 0.0f 0.0f -82.0f; Waypoints = [ Vec3.create 0.0f 0.0f -72.0f; Vec3.create 8.0f 0.0f -72.0f ] } ]
          ReinforcementSpawns = []
          CampfirePosition = Some campfire
          QrfEntryAnchors = [ Vec3.create 0.0f 0.0f -108.0f ]
          GarrisonQrfAnchor = Some(Vec3.create 0.0f 0.0f -90.0f)
          RetreatExits = [ Vec3.create 0.0f 0.0f -114.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures = Map.empty }

    // Low alert (ParishAlert < 40) -> Bivouac: all POI sentries hold stationary while preserving IsCampfireWarmer flags
    let opLow = Operation.createNewParishWithSeed 42u
    Assert.True(opLow.ParishAlert < 40)
    let mutable lowState = Operation.beginRaidWithMap opLow parishMap
    Assert.Equal(PatrolGoalKind.Bivouac, lowState.PatrolGoal)

    for idx in 1 .. 3 do
        Assert.True(lowState.Patrol.[ActorId $"farmstead_poi:patrol-{idx}"].IsCampfireWarmer)
    for outerId in
        [ "farmstead_poi:patrol-4"
          "roadside_relay_poi:patrol-1"
          "roadside_relay_poi:patrol-2"
          "russian_garrison_poi:patrol-1"
          "russian_garrison_poi:patrol-2" ] do
        Assert.False(lowState.Patrol.[ActorId outerId].IsCampfireWarmer, $"Expected {outerId} to keep IsCampfireWarmer = false")

    for _ in 1 .. 40 do
        let snap = Interop.ToSnapshot lowState
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                       yield { ActorId = p.Id; Steer = dir } |]
        lowState <- (Interop.Step lowState 0.25f Array.empty (SensorSnapshotDto(steers))).State

    let lowSnapAfter = Interop.ToSnapshot lowState
    for p in lowSnapAfter.Patrol do
        let anchor = lowState.Patrol.[ActorId p.Id].PostAnchor
        Assert.False(p.HasMoveTarget, $"Expected Parish Bivouac sentry {p.Id} to remain stationary")
        Assert.True(
            Vec3.distance (Vec3.flattenXZ p.Position) (Vec3.flattenXZ anchor) <= 0.01f,
            $"Expected Parish Bivouac sentry {p.Id} within 0.01m of PostAnchor")

    // High alert (ParishAlert >= 40) -> VillageSweep: sentries advance along waypoints
    let opHigh = { opLow with ParishAlert = 50 }
    let mutable highState = Operation.beginRaidWithMap opHigh parishMap
    Assert.Equal(PatrolGoalKind.VillageSweep, highState.PatrolGoal)
    let highInitPos = (Interop.ToSnapshot highState).Patrol |> Array.map (fun p -> p.Id, p.Position) |> Map.ofArray

    for _ in 1 .. 16 do
        let snap = Interop.ToSnapshot highState
        let steers =
            [| for p in snap.Patrol do
                   if p.HasMoveTarget then
                       let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position))
                       yield { ActorId = p.Id; Steer = dir } |]
        highState <- (Interop.Step highState 0.25f Array.empty (SensorSnapshotDto(steers))).State

    let highSnapAfter = Interop.ToSnapshot highState
    for p in highSnapAfter.Patrol do
        let moved = Vec3.distance (Vec3.flattenXZ highInitPos.[p.Id]) (Vec3.flattenXZ p.Position)
        Assert.True(moved > 2.0f, $"Expected high-alert Parish VillageSweep sentry {p.Id} to move > 2m, moved {moved:F2}m")

[<Fact>]
let ``Phase01_Epic01_core_modules_respect_line_caps_and_zero_Godot_dependency`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let tuningLines = File.ReadAllLines(Path.Combine(coreDir, "SimulationPatrolTuning.fs")).Length
    let presetsLines = File.ReadAllLines(Path.Combine(coreDir, "SimulationPresets.fs")).Length
    let modesLines = File.ReadAllLines(Path.Combine(coreDir, "SimulationPatrolModes.fs")).Length

    Assert.True(tuningLines < 400, $"Expected SimulationPatrolTuning.fs < 400 lines, got {tuningLines}")
    Assert.True(presetsLines < 600, $"Expected SimulationPresets.fs < 600 lines, got {presetsLines}")
    Assert.True(modesLines < 600, $"Expected SimulationPatrolModes.fs < 600 lines, got {modesLines}")

    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories) do
        let text = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", text, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("GodotSharp", text, StringComparison.OrdinalIgnoreCase)
