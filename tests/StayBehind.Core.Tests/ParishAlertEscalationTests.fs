module StayBehind.Core.Tests.ParishAlertEscalationTests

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
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private loadStayBehindAssembly (contextName: string) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    loadCtx, asm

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

let private buildFullSightlines (snap: SimulationSnapshotDto) =
    [| for s in snap.Soldiers do
           if s.Hp > 0 then
               for p in snap.Patrol do
                   if p.Hp > 0 && p.Posture <> PatrolPostureKind.EscapedOffMap then
                       let d = Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ p.Position)
                       yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d }
                       yield { ObserverId = p.Id; TargetId = s.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d } |]

let private downPatrolTarget (targetId: string) (shooterId: string) (state0: SimulationState) =
    let mutable state = state0
    let mutable ticks = 0
    while (Interop.ToSnapshot state).Patrol |> Array.exists (fun p -> p.Id = targetId && p.Hp > 0) && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let sightlines = buildFullSightlines snap
        let step = Interop.Step state 0.6f [| PlayerCommandDto.Attack(shooterId, targetId) |] (SensorSnapshotDto(Array.empty, sightlines))
        state <- step.State
    state

[<Fact>]
let ``ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero`` () =
    let fresh = Operation.createNew ()
    Assert.Equal(0, fresh.ParishAlert)
    Assert.Equal(0, fresh.HideoutCompromise)

    let allLiving = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ]

    // 1. Covert ghost raid: QrfRemainingSeconds = None, 0 patrol casualties, 0 escaped runners -> +0 alert / +0 compromise
    let baseRaid = Operation.beginRaid fresh
    let ghostRaid =
        { baseRaid with
            QrfRemainingSeconds = None
            EscapedRunnerIds = []
            Outcome = Victory(allLiving, []) }
    let afterGhost = Operation.resolveRaid fresh ghostRaid
    Assert.Equal(2, afterGhost.Day)
    Assert.Equal(0, afterGhost.ParishAlert)
    Assert.Equal(0, afterGhost.HideoutCompromise)

    // 2. Combat/QRF with 0 escaped runners: +10 base + 2 per casualty, +5 compromise
    let wipedPatrol =
        baseRaid.Patrol
        |> Map.map (fun _ m -> { m with Hp = 0 })
    let combatNoRunnerRaid =
        { baseRaid with
            Patrol = wipedPatrol
            QrfRemainingSeconds = Some 85.0f
            EscapedRunnerIds = []
            Outcome = Victory(allLiving, []) }
    let afterCombatNoRunner = Operation.resolveRaid fresh combatNoRunnerRaid
    // 6 patrol casualties -> 10 + 2*6 = 22 alert, 5 compromise
    Assert.Equal(22, afterCombatNoRunner.ParishAlert)
    Assert.Equal(5, afterCombatNoRunner.HideoutCompromise)

    // 3. Escaped runners: +20 ParishAlert and +15 HideoutCompromise per escaped runner
    let oneEscapedRaid =
        { baseRaid with
            Patrol =
                baseRaid.Patrol
                |> Map.map (fun id m ->
                    if id = ActorId "patrol-6" then { m with Posture = EscapedOffMap }
                    else { m with Hp = 0 })
            QrfRemainingSeconds = Some 70.0f
            EscapedRunnerIds = [ ActorId "patrol-6" ]
            Outcome = Victory(allLiving, []) }
    let afterOneEscaped = Operation.resolveRaid fresh oneEscapedRaid
    Assert.Equal(20, afterOneEscaped.ParishAlert)
    Assert.Equal(15, afterOneEscaped.HideoutCompromise)

    // 4. ScatteredByQrf adds +15 ParishAlert and +20 HideoutCompromise on top of escaped runner / combat deltas
    let scatteredWithRunnerRaid =
        { oneEscapedRaid with
            QrfRemainingSeconds = Some 0.0f
            Outcome = ScatteredByQrf(allLiving, []) }
    let afterScatteredWithRunner = Operation.resolveRaid fresh scatteredWithRunnerRaid
    Assert.Equal(35, afterScatteredWithRunner.ParishAlert)
    Assert.Equal(35, afterScatteredWithRunner.HideoutCompromise)

    // ScatteredByQrf with 0 escaped runners -> (10 + 2*casualties) + 15 alert, 5 + 20 compromise
    let scatteredNoRunnerRaid =
        { combatNoRunnerRaid with
            QrfRemainingSeconds = Some 0.0f
            Outcome = ScatteredByQrf(allLiving, []) }
    let afterScatteredNoRunner = Operation.resolveRaid fresh scatteredNoRunnerRaid
    Assert.Equal(37, afterScatteredNoRunner.ParishAlert)
    Assert.Equal(25, afterScatteredNoRunner.HideoutCompromise)

    // 5. Cold rest decays ParishAlert by 5 (floor 0) and leaves HideoutCompromise unchanged (+0)
    let rested = Operation.stepHideoutColdRest afterScatteredWithRunner
    Assert.Equal(30, rested.ParishAlert)
    Assert.Equal(35, rested.HideoutCompromise)

    let lowAlertRested = Operation.stepHideoutColdRest { fresh with ParishAlert = 3; HideoutCompromise = 18 }
    Assert.Equal(0, lowAlertRested.ParishAlert)
    Assert.Equal(18, lowAlertRested.HideoutCompromise)

    // 6. Clamping ParishAlert at 100 while Phase 04 forced bug-out triggers at >= 100 HideoutCompromise (without OperationDefeat)
    let highStart = { fresh with Day = 2; ParishAlert = 90; HideoutCompromise = 92 }
    let twoRunnersScattered =
        { baseRaid with
            QrfRemainingSeconds = Some 0.0f
            EscapedRunnerIds = [ ActorId "patrol-5"; ActorId "patrol-6" ]
            Outcome = ScatteredByQrf(allLiving, []) }
    let clamped = Operation.resolveRaid highStart twoRunnersScattered
    Assert.Equal(100, clamped.ParishAlert)
    Assert.True(clamped.WasForcedBugOut)
    Assert.Equal(15, clamped.HideoutCompromise)
    Assert.Equal(OperationOutcome.OperationActive, clamped.Outcome)

    // On Day = MaxDays, OperationDefeat takes precedence and clamps HideoutCompromise to 100
    let day7Clamped = Operation.resolveRaid { highStart with Day = fresh.MaxDays } twoRunnersScattered
    Assert.Equal(100, day7Clamped.ParishAlert)
    Assert.Equal(100, day7Clamped.HideoutCompromise)
    Assert.False(day7Clamped.WasForcedBugOut)
    Assert.Equal(OperationOutcome.OperationDefeat, day7Clamped.Outcome)

[<Fact>]
let ``BeginRaid_scales_patrol_count_durability_sweep_goal_and_Qrf_window_with_walkable_Farmstead_spawns`` () =
    let fresh = Operation.createNew ()

    // Low tier (0..24): 6 troopers, 60 HP, 10 damage, Bivouac, 120s QRF
    for alert in [ 0; 24 ] do
        let raid = Operation.beginRaid { fresh with ParishAlert = alert }
        Assert.Equal(6, raid.Patrol.Count)
        Assert.Equal(PatrolGoalKind.Bivouac, raid.PatrolGoal)
        Assert.True(raid.CampfirePosition.IsSome)
        Assert.Equal(10, raid.PatrolWeaponDamage)
        Assert.Equal(120.0f, raid.QrfTriggerDurationSeconds)
        for _, memberState in Map.toSeq raid.Patrol do
            Assert.Equal(60, memberState.Hp)

    // Elevated tier (25..59): 7 troopers adding patrol-7, 75 HP, 12 damage, Bivouac below 40 and VillageSweep from 40+, 105s QRF
    let elevBivouac = Operation.beginRaid { fresh with ParishAlert = 25 }
    Assert.Equal(7, elevBivouac.Patrol.Count)
    Assert.True(elevBivouac.Patrol.ContainsKey(ActorId "patrol-7"))
    Assert.Equal(PatrolGoalKind.Bivouac, elevBivouac.PatrolGoal)
    Assert.True(elevBivouac.CampfirePosition.IsSome)
    Assert.Equal(12, elevBivouac.PatrolWeaponDamage)
    Assert.Equal(105.0f, elevBivouac.QrfTriggerDurationSeconds)
    for _, memberState in Map.toSeq elevBivouac.Patrol do
        Assert.Equal(75, memberState.Hp)

    for alert in [ 40; 59 ] do
        let elevSweep = Operation.beginRaid { fresh with ParishAlert = alert }
        Assert.Equal(7, elevSweep.Patrol.Count)
        Assert.True(elevSweep.Patrol.ContainsKey(ActorId "patrol-7"))
        Assert.Equal(PatrolGoalKind.VillageSweep, elevSweep.PatrolGoal)
        Assert.True(elevSweep.CampfirePosition.IsNone)
        Assert.Equal(12, elevSweep.PatrolWeaponDamage)
        Assert.Equal(105.0f, elevSweep.QrfTriggerDurationSeconds)
        for _, memberState in Map.toSeq elevSweep.Patrol do
            Assert.Equal(75, memberState.Hp)

    // High tier (60..100): 8 troopers adding patrol-7 and patrol-8, 90 HP, 14 damage, VillageSweep, 90s QRF
    for alert in [ 60; 100 ] do
        let highSweep = Operation.beginRaid { fresh with ParishAlert = alert }
        Assert.Equal(8, highSweep.Patrol.Count)
        Assert.True(highSweep.Patrol.ContainsKey(ActorId "patrol-7"))
        Assert.True(highSweep.Patrol.ContainsKey(ActorId "patrol-8"))
        Assert.Equal(PatrolGoalKind.VillageSweep, highSweep.PatrolGoal)
        Assert.True(highSweep.CampfirePosition.IsNone)
        Assert.Equal(14, highSweep.PatrolWeaponDamage)
        Assert.Equal(90.0f, highSweep.QrfTriggerDurationSeconds)
        for _, memberState in Map.toSeq highSweep.Patrol do
            Assert.Equal(90, memberState.Hp)

    // Verify all spawns & waypoints across tiers are <= 0.6m from baked NavigationMesh_farmstead triangles and clear of buildings/cover
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success && polysMatch.Success)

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
    Assert.True(gmMatch.Success)
    let coverCells = decodeGridMapCells gmMatch.Value

    for alertLabel, alertVal in [ "Low", 0; "ElevatedBivouac", 25; "ElevatedSweep", 45; "HighSweep", 80 ] do
        let raid = Operation.beginRaid { fresh with ParishAlert = alertVal }
        let points =
            [| for _, p in Map.toSeq raid.Patrol -> $"{alertLabel}:spawn:{ActorId.value p.Id}", p.Position.X, p.Position.Z
               for _, p in Map.toSeq raid.Patrol do
                   for wi, wp in p.Waypoints |> List.indexed ->
                       $"{alertLabel}:wp:{ActorId.value p.Id}[{wi}]", wp.X, wp.Z |]
        for label, px, pz in points do
            let minDist =
                triangles
                |> Array.map (fun (i0, i1, i2) ->
                    let ax, az = verts.[i0]
                    let bx, bz = verts.[i1]
                    let cx, cz = verts.[i2]
                    pointToTriangleDistanceXZ px pz ax az bx bz cx cz)
                |> Array.min
            Assert.True(minDist <= 0.6f, $"Point {label} at ({px}, {pz}) is {minDist:F3}m from baked navmesh")
            Assert.False(px >= -6.0f && px <= 0.0f && pz >= -12.25f && pz <= -7.75f, $"{label} overlaps FarmShed")
            Assert.False(px >= 5.0f && px <= 12.0f && pz >= -18.0f && pz <= -13.0f, $"{label} overlaps BarnOutbuilding")
            Assert.False(coverCells |> Array.exists (fun (cx, cz) -> MathF.Abs(px - cx) < 0.65f && MathF.Abs(pz - cz) < 0.65f), $"{label} overlaps CoverGridMap")

[<Fact>]
let ``HideoutScreen_renders_ParishAlert_HideoutCompromise_and_forecasted_patrol_qrf_pressure`` () =
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // Verify HideoutScreen.tscn renders threat & forecast labels with mouse_filter = 2 on non-button controls
    Assert.Contains("""[node name="ParishAlertLabel" type="Label" """, tscnText)
    Assert.Contains("PARISH ALERT: 0%", tscnText)
    Assert.Contains("""[node name="HideoutCompromiseLabel" type="Label" """, tscnText)
    Assert.Contains("HIDEOUT COMPROMISE: 0%", tscnText)
    Assert.Contains("""[node name="SitePressureLabel" type="Label" """, tscnText)
    Assert.Contains("PATROL: 6", tscnText)
    Assert.Contains("QRF: ~120s", tscnText)

    for nodeName in [ "ThreatPanel"; "ThreatStack"; "ThreatRow"; "ParishAlertLabel"; "HideoutCompromiseLabel"; "SitePressureLabel" ] do
        let nodeRx = Regex($"""\[node name="{nodeName}" type="[^"]+"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = nodeRx.Match(tscnText)
        Assert.True(m.Success, $"Expected {nodeName} node in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 2", m.Value)

    // Verify earlier OperationSnapshotDto constructor overloads remain intact alongside new fields
    let legacy7 = OperationSnapshotDto(1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active, Array.empty)
    Assert.Equal(0, legacy7.ParishAlert)
    Assert.Equal(0, legacy7.HideoutCompromise)
    Assert.Equal(6, legacy7.ExpectedPatrolCount)
    Assert.Equal(120, legacy7.ExpectedQrfSeconds)

    let legacy9 = OperationSnapshotDto(1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active, Array.empty, Logistics.defaultStartingSupplyStock, 0)
    Assert.Equal(0, legacy9.ParishAlert)
    Assert.Equal(6, legacy9.ExpectedPatrolCount)
    Assert.Equal(120, legacy9.ExpectedQrfSeconds)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindHideoutThreatTest"
    try
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        let baseOp = Operation.createNew ()
        for alert, comp, expectedPatrol, expectedQrf in [ (0, 0, 6, 120); (35, 25, 7, 105); (75, 50, 8, 90) ] do
            let snap = Interop.ToOperationSnapshot { baseOp with ParishAlert = alert; HideoutCompromise = comp }
            Assert.Equal(alert, snap.ParishAlert)
            Assert.Equal(comp, snap.HideoutCompromise)
            Assert.Equal(expectedPatrol, snap.ExpectedPatrolCount)
            Assert.Equal(expectedQrf, snap.ExpectedQrfSeconds)

            let vm = buildVmMethod.Invoke(null, [| box snap |])
            Assert.Equal($"PARISH ALERT: {alert}%%", vmType.GetProperty("ParishAlertText").GetValue(vm) :?> string)
            Assert.Equal($"HIDEOUT COMPROMISE: {comp}%%", vmType.GetProperty("HideoutCompromiseText").GetValue(vm) :?> string)
            Assert.Equal($"PATROL: {expectedPatrol}", vmType.GetProperty("PatrolForecastText").GetValue(vm) :?> string)
            Assert.Equal($"QRF: ~{expectedQrf}s", vmType.GetProperty("QrfForecastText").GetValue(vm) :?> string)
            Assert.Contains($"PATROL: {expectedPatrol}", vmType.GetProperty("SitePressureText").GetValue(vm) :?> string)
            Assert.Contains($"QRF: ~{expectedQrf}s", vmType.GetProperty("SitePressureText").GetValue(vm) :?> string)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip`` () =
    let loadCtx, asm = loadStayBehindAssembly "StayBehindParishEscalationRoundtripTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let coord = Activator.CreateInstance(coordType)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveBootMethod = hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)
        let tryCompleteMethod = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        // Day 1 HideoutScreen starts at 0% alert, 0% compromise, 6 patrol, ~120s QRF
        let day1Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(0, day1Snap.ParishAlert)
        Assert.Equal(0, day1Snap.HideoutCompromise)
        Assert.Equal(6, day1Snap.ExpectedPatrolCount)
        Assert.Equal(120, day1Snap.ExpectedQrfSeconds)

        // Launch Raid 1: Low tier (6 troopers, 60 HP, 120s QRF)
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let boot1 = resolveBootMethod.Invoke(null, [| coord |])
        let bootType = boot1.GetType()
        let raid1Init = bootType.GetProperty("State").GetValue(boot1) :?> SimulationState
        Assert.Equal(6, raid1Init.Patrol.Count)
        Assert.Equal(120.0f, raid1Init.QrfTriggerDurationSeconds)

        // Position squad safely with WeaponsHold + tank HP, trigger QRF, down 5 patrol members so patrol-6 breaks and runs off-map
        let mutable raid1 =
            { raid1Init with
                Roe = SquadRoe.WeaponsHold
                Soldiers =
                    raid1Init.Soldiers
                    |> Map.map (fun id s ->
                        let pos =
                            if id = ActorId "soldier-1" then Vec3.create 0.0f 0.0f -4.0f
                            else Vec3.create 0.0f 0.0f 18.0f
                        { s with
                            Position = pos
                            Hp = 1000
                            PocketItem = if id = ActorId "soldier-1" then Some { Kind = SupplyKind.Batteries; Quantity = 1 } else None
                            CarryingBergen = false })
                BergenCache = CachedAt(Vec3.create 0.0f 0.0f 15.0f)
                CachedBergenLoot = [ { Kind = SupplyKind.Rations; Quantity = 3 } ] }

        for pid in [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4"; "patrol-5" ] do
            raid1 <- downPatrolTarget pid "soldier-1" raid1

        Assert.True(raid1.QrfRemainingSeconds.IsSome)

        // Let broken patrol-6 sprint north to PatrolRetreatExit -> RunnerEscaped
        let mutable escapeTicks = 0
        while List.isEmpty raid1.EscapedRunnerIds && escapeTicks < 40 do
            escapeTicks <- escapeTicks + 1
            let snap = Interop.ToSnapshot raid1
            let p6 = snap.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
            let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub raid1.PatrolRetreatExit p6.Position))
            let step = Interop.Step raid1 0.5f Array.empty (SensorSnapshotDto([| { ActorId = "patrol-6"; Steer = dir } |]))
            raid1 <- step.State

        Assert.Equal<ActorId list>([ ActorId "patrol-6" ], raid1.EscapedRunnerIds)

        // Let QRF run down to 0:00 -> ScatteredByQrf (preserves soldier-1 PocketItem, forfeits CachedBergenLoot)
        let raid1BeforeScatter = { raid1 with QrfRemainingSeconds = Some 0.4f }
        let scatterStep = Interop.Step raid1BeforeScatter 0.5f Array.empty (SensorSnapshotDto(Array.empty))
        raid1 <- scatterStep.State
        Assert.Equal(MissionOutcomeKind.Scattered, scatterStep.Snapshot.Outcome)

        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box raid1; box true |]) :?> bool)

        // Day 2 HideoutScreen: escaped runner (+20/+15) + Qrf scatter (+15/+20) -> 35% ParishAlert, 35% HideoutCompromise -> PATROL: 7 | QRF: ~105s
        let day2Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(2, day2Snap.Day)
        Assert.Equal(35, day2Snap.ParishAlert)
        Assert.Equal(35, day2Snap.HideoutCompromise)
        Assert.Equal(7, day2Snap.ExpectedPatrolCount)
        Assert.Equal(105, day2Snap.ExpectedQrfSeconds)
        Assert.True(day2Snap.DroneBatteries >= Logistics.DefaultStartingDroneBatteries + 1)
        Assert.Equal(Logistics.DefaultStartingRations, day2Snap.Rations)

        let day2Vm = buildVmMethod.Invoke(null, [| box day2Snap |])
        Assert.Equal("PARISH ALERT: 35%", vmType.GetProperty("ParishAlertText").GetValue(day2Vm) :?> string)
        Assert.Equal("HIDEOUT COMPROMISE: 35%", vmType.GetProperty("HideoutCompromiseText").GetValue(day2Vm) :?> string)
        Assert.Equal("PATROL: 7", vmType.GetProperty("PatrolForecastText").GetValue(day2Vm) :?> string)
        Assert.Equal("QRF: ~105s", vmType.GetProperty("QrfForecastText").GetValue(day2Vm) :?> string)

        // Launch Raid 2 -> spawns Elevated tier (7 troopers including patrol-7, 75 HP, 12 damage, 105s QRF)
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let boot2 = resolveBootMethod.Invoke(null, [| coord |])
        let raid2Init = bootType.GetProperty("State").GetValue(boot2) :?> SimulationState
        Assert.Equal(7, raid2Init.Patrol.Count)
        Assert.True(raid2Init.Patrol.ContainsKey(ActorId "patrol-7"))
        Assert.Equal(12, raid2Init.PatrolWeaponDamage)
        Assert.Equal(105.0f, raid2Init.QrfTriggerDurationSeconds)
        for _, m in Map.toSeq raid2Init.Patrol do
            Assert.Equal(75, m.Hp)
    finally
        loadCtx.Unload()
