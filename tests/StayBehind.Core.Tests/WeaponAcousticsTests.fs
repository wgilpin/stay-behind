module StayBehind.Core.Tests.WeaponAcousticsTests

open System
open System.IO
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

[<Fact>]
let ``Core_and_script_files_stay_under_750_lines_after_simulation_splits`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let scriptsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts")

    // Extracted modules and Acoustics.fs must exist
    Assert.True(File.Exists(Path.Combine(coreDir, "Acoustics.fs")), "Acoustics.fs must exist")
    Assert.True(File.Exists(Path.Combine(coreDir, "SimulationInteractions.fs")), "SimulationInteractions.fs must exist")
    Assert.True(File.Exists(Path.Combine(coreDir, "SimulationPatrolAlert.fs")), "SimulationPatrolAlert.fs must exist")

    // Every .fs file in StayBehind.Core must be < 750 lines and contain zero Godot/GodotSharp references
    let coreFsFiles = Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories)
    Assert.NotEmpty(coreFsFiles)
    for file in coreFsFiles do
        let lines = File.ReadAllLines(file)
        Assert.True(lines.Length < 750, $"{Path.GetFileName(file)} has {lines.Length} lines (>= 750)")
        let raw = File.ReadAllText(file)
        Assert.False(Regex.IsMatch(raw, "godot", RegexOptions.IgnoreCase), $"{Path.GetFileName(file)} must not reference Godot")

    // Every .cs file in StayBehind/Scripts must be < 750 lines
    let scriptCsFiles = Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories)
    Assert.NotEmpty(scriptCsFiles)
    for file in scriptCsFiles do
        let lines = File.ReadAllLines(file)
        Assert.True(lines.Length < 750, $"{Path.GetFileName(file)} has {lines.Length} lines (>= 750)")

let private makeSightline (observerId: string) (targetId: string) (dist: float32) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = true
      TargetCover = CoverGrade.None
      Distance = dist }

let private makeSteerTo (actorPos: Vec3) (targetPos: Vec3) (actorId: string) =
    let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub targetPos actorPos))
    { ActorId = actorId; Steer = dir }

let private baseCovertTestState (soldiers: (string * Vec3 * SoldierLoadout * ActiveWeaponSlot * int * int * int) list) (patrols: (string * Vec3 * bool) list) =
    let cfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let scenarioCfg : Slice1ScenarioConfigDto =
        { cfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            TrackAmmo = true
            EnableQrfTimer = false
            EnablePatrolRunners = false
            Seed = 777u
            Soldiers = [| for id, pos, _, _, _, _, _ in soldiers -> { Id = id; Position = pos } |]
            Patrol = [| for id, pos, _ in patrols -> { Id = id; Position = pos; Waypoints = [| pos |] } |] }
    let baseState = Interop.CreateSlice1Scenario scenarioCfg
    let customSoldiers =
        soldiers
        |> List.fold (fun acc (id, _, loadout, slot, ammoRifle, ammo22, ammo9) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun s ->
                { s with
                    Loadout = loadout
                    ActiveWeaponSlot = slot
                    AmmoRounds = ammoRifle
                    Ammo22LrRounds = ammo22
                    Ammo9mmRounds = ammo9 }))) baseState.Soldiers
    let customPatrol =
        patrols
        |> List.fold (fun acc (id, _, isArmoured) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun p ->
                { p with
                    Hp = 60
                    IsArmoured = isArmoured
                    IsCampfireWarmer = false
                    RestStance = SoldierStance.Standing
                    Stance = SoldierStance.Standing
                    MoveTarget = None }))) baseState.Patrol
    { baseState with
        Soldiers = customSoldiers
        Patrol = customPatrol }

[<Fact>]
let ``ActiveWeaponSlot_profiles_enforce_range_ammo_consumption_dagger_stalk_and_22lr_armour_deflection`` () =
    let s2Loadout =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasSuppressed9mm = true
            HasFsDagger = true }

    // 1. .22 LR engages at 60m (<= 75m optic envelope) without self-spotting beyond fog visibility radius, kills unarmoured sentry in 1 hit (100 dmg, Ammo22LrRounds - 1)
    let state22Unarmoured =
        baseCovertTestState
            [ "soldier-2", Vec3.create 0.0f 0.0f 30.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 5 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -30.0f, false ]
    let sensors60m = SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" 60.0f |])
    let step22Kill = Interop.Step state22Unarmoured 0.25f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] sensors60m
    let p1After22 = step22Kill.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let s2After22 = step22Kill.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.False(p1After22.IsSpotted, ".22 LR carrier alone must not spot target at 60m beyond fog visibility radius")
    Assert.Equal(0, p1After22.Hp)
    Assert.Equal(9, s2After22.Ammo22LrRounds)
    Assert.Equal(100, Acoustics.resolveWeaponAttackDamage 35 state22Unarmoured.Soldiers.[ActorId "soldier-2"] state22Unarmoured.Patrol.[ActorId "patrol-1"])
    Assert.Contains(step22Kill.Events, fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1" && e.Damage = 60 && e.RemainingHp = 0)
    Assert.Contains(step22Kill.Events, fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

    // 2a. .22 LR at 60m against unsuspecting body-armoured regular lands a 100-damage headshot kill (DC-7 refinement)
    let state22Armoured =
        baseCovertTestState
            [ "soldier-2", Vec3.create 0.0f 0.0f 30.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 5 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -30.0f, true ]
    let step22Headshot = Interop.Step state22Armoured 0.25f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] sensors60m
    let p1ArmouredHeadshot = step22Headshot.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let s2AfterHeadshot = step22Headshot.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(0, p1ArmouredHeadshot.Hp)
    Assert.Equal(9, s2AfterHeadshot.Ammo22LrRounds)
    Assert.Contains(step22Headshot.Events, fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

    // 2b. .22 LR at 60m against an alerted (Investigating) body-armoured regular deflects off torso armour for 5 chip damage and escalates to Engaging
    let mutable state22AlertedArmoured =
        { state22Armoured with
            Patrol =
                state22Armoured.Patrol
                |> Map.map (fun _ p -> { p with Posture = PatrolPosture.Investigating; Awareness = 0.65f; InvestigateTarget = Some(Vec3.zero, 10.0f) }) }
    let mutable chipSnap : SimulationSnapshotDto option = None
    let mutable chipEvents : SimEventDto[] = Array.empty
    let mutable chipTicks = 0
    while chipSnap.IsNone && chipTicks < 20 do
        chipTicks <- chipTicks + 1
        let step22Chip = Interop.Step state22AlertedArmoured 0.6f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] sensors60m
        state22AlertedArmoured <- step22Chip.State
        if step22Chip.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1") then
            chipSnap <- Some step22Chip.Snapshot
            chipEvents <- step22Chip.Events
    Assert.True(chipSnap.IsSome, "Expected .22 LR hit on alerted armoured sentry within 20 ticks")
    let p1ArmouredAfter = chipSnap.Value.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(55, p1ArmouredAfter.Hp)
    Assert.Equal(1.0f, p1ArmouredAfter.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Engaging, p1ArmouredAfter.Posture)
    Assert.Contains(chipEvents, fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1" && e.Damage = 5)

    // 3. Sidearm9mm closes from 16m to <= 12m before firing, consumes 1 Ammo9mmRounds, and deals 100 damage vs. unalerted sentry
    let mutable state9mm =
        baseCovertTestState
            [ "soldier-2", Vec3.create 0.0f 0.0f 16.0f, s2Loadout, ActiveWeaponSlot.Sidearm9mm, 0, 0, 8 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, true ]
    let step9mmFar =
        Interop.Step
            state9mm
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto([| makeSteerTo (Vec3.create 0.0f 0.0f 16.0f) (Vec3.create 0.0f 0.0f 0.0f) "soldier-2" |], [| makeSightline "soldier-2" "patrol-1" 16.0f |]))
    Assert.Empty(step9mmFar.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))
    state9mm <- step9mmFar.State
    let mutable ticks9mm = 0
    while (Interop.ToSnapshot state9mm).Patrol.[0].Hp > 0 && ticks9mm < 20 do
        ticks9mm <- ticks9mm + 1
        let sPos = (Interop.ToSnapshot state9mm).Soldiers.[0].Position
        let pPos = (Interop.ToSnapshot state9mm).Patrol.[0].Position
        let dist = Vec3.distance (Vec3.flattenXZ sPos) (Vec3.flattenXZ pPos)
        let sensors = SensorSnapshotDto([| makeSteerTo sPos pPos "soldier-2" |], [| makeSightline "soldier-2" "patrol-1" dist |])
        let res = Interop.Step state9mm 0.25f Array.empty sensors
        state9mm <- res.State
    let snap9mm = Interop.ToSnapshot state9mm
    Assert.Equal(0, snap9mm.Patrol.[0].Hp)
    Assert.Equal(7, snap9mm.Soldiers.[0].Ammo9mmRounds)
    Assert.True(Vec3.distance (Vec3.flattenXZ snap9mm.Soldiers.[0].Position) (Vec3.flattenXZ snap9mm.Patrol.[0].Position) <= 12.1f)

    // 3b. Sidearm9mm against an already-alerted target deals 35 damage (not 100)
    let baseAlert9mm =
        baseCovertTestState
            [ "soldier-2", Vec3.create 0.0f 0.0f 8.0f, s2Loadout, ActiveWeaponSlot.Sidearm9mm, 0, 0, 8 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, false ]
    let stateAlert9mm =
        { baseAlert9mm with
            Patrol = baseAlert9mm.Patrol |> Map.map (fun _ p -> { p with Awareness = 1.0f; Posture = PatrolPosture.Engaging }) }
    let mutAlert9mm = ref stateAlert9mm
    let mutable hitDmg9mm = 0
    let mutable alertTicks = 0
    while hitDmg9mm = 0 && alertTicks < 20 do
        alertTicks <- alertTicks + 1
        let res = Interop.Step !mutAlert9mm 0.6f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" 8.0f |]))
        mutAlert9mm := res.State
        for ev in res.Events do
            if ev.Kind = SimEventKind.ActorDamaged && ev.ActorId = "patrol-1" then
                hitDmg9mm <- ev.Damage
    Assert.Equal(35, hitDmg9mm)

    // 4. DaggerFs with ZERO ammo stalks from 8m to <= 2.2m and executes a 100-damage takedown
    let mutable stateDagger =
        baseCovertTestState
            [ "soldier-2", Vec3.create 0.0f 0.0f 8.0f, s2Loadout, ActiveWeaponSlot.DaggerFs, 0, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, true ]
    let stepDaggerFar =
        Interop.Step
            stateDagger
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto([| makeSteerTo (Vec3.create 0.0f 0.0f 8.0f) (Vec3.create 0.0f 0.0f 0.0f) "soldier-2" |], [| makeSightline "soldier-2" "patrol-1" 8.0f |]))
    Assert.Empty(stepDaggerFar.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ActorDamaged))
    stateDagger <- stepDaggerFar.State
    let mutable ticksDagger = 0
    while (Interop.ToSnapshot stateDagger).Patrol.[0].Hp > 0 && ticksDagger < 25 do
        ticksDagger <- ticksDagger + 1
        let sPos = (Interop.ToSnapshot stateDagger).Soldiers.[0].Position
        let pPos = (Interop.ToSnapshot stateDagger).Patrol.[0].Position
        let dist = Vec3.distance (Vec3.flattenXZ sPos) (Vec3.flattenXZ pPos)
        let sensors = SensorSnapshotDto([| makeSteerTo sPos pPos "soldier-2" |], [| makeSightline "soldier-2" "patrol-1" dist |])
        let res = Interop.Step stateDagger 0.25f Array.empty sensors
        stateDagger <- res.State
    let snapDagger = Interop.ToSnapshot stateDagger
    Assert.Equal(0, snapDagger.Patrol.[0].Hp)
    Assert.Equal(0, snapDagger.Soldiers.[0].AmmoRounds)
    Assert.Equal(0, snapDagger.Soldiers.[0].Ammo22LrRounds)
    Assert.Equal(0, snapDagger.Soldiers.[0].Ammo9mmRounds)
    Assert.True(Vec3.distance (Vec3.flattenXZ snapDagger.Soldiers.[0].Position) (Vec3.flattenXZ snapDagger.Patrol.[0].Position) <= 2.25f)

[<Fact>]
let ``AcousticTiers_distinguish_loud_QRF_suppressed_masked_investigation_and_silent_kills_without_premature_fallback`` () =
    let shooterPos = Vec3.create 0.0f 0.0f 10.0f
    let makeQrfSpreadState (primaryWeapon: PrimaryWeaponKind) (targetHp: int) =
        let loadout = { Loadout.emptyLoadout with PrimaryWeapon = primaryWeapon }
        let baseState =
            baseCovertTestState
                [ "soldier-1", shooterPos, loadout, ActiveWeaponSlot.Primary, 30, 0, 0 ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, false    // 10m from shooter
                  "patrol-2", Vec3.create 0.0f 0.0f -8.0f, false   // 18m from shooter (<= 32m)
                  "patrol-3", Vec3.create 0.0f 0.0f -45.0f, false ] // 55m from shooter (> 32m)
        { baseState with
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 90.0f
            Patrol =
                baseState.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Hp = targetHp })) }

    // 1. AC-3a (refined by DC-7): Unsuppressed556 (LoudUnsuppressed) alerts nearby mate (8m <= 14m from target) to Engaging,
    //    puts distant unseen 55m patrol into sector Investigating (Awareness = 0.65), and triggers QRF
    let loudState = makeQrfSpreadState PrimaryWeaponKind.Unsuppressed556 35
    let sight10m = SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" 10.0f |])
    let loudStep = Interop.Step loudState 0.25f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sight10m
    let p2Loud = loudStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Loud = loudStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.Equal(1.0f, p2Loud.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Engaging, p2Loud.Posture)
    Assert.Equal(Acoustics.DefaultInvestigateAwareness, p3Loud.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Investigating, p3Loud.Posture)
    Assert.False(p3Loud.HasKnownThreat)
    Assert.Equal(QrfPhaseKind.Countdown, loudStep.Snapshot.QrfPhase)
    Assert.Contains(loudStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // 2. AC-3b: Suppressed556 (SuppressedSupersonic) clean kill puts <= 32m patrol into Investigating (masked +-12m), leaves 55m Patrolling, keeps QRF Dormant
    let mutable suppState = makeQrfSpreadState PrimaryWeaponKind.Suppressed556 35
    let mutable suppTicks = 0
    let mutable sawSuppressedQrf = false
    while (Interop.ToSnapshot suppState).Patrol.[0].Hp > 0 && suppTicks < 10 do
        suppTicks <- suppTicks + 1
        let step = Interop.Step suppState 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sight10m
        if step.Events |> Array.exists (fun e -> e.Kind = SimEventKind.QrfTriggered) then
            sawSuppressedQrf <- true
        suppState <- step.State

    let suppSnap = Interop.ToSnapshot suppState
    Assert.Equal(0, (suppSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)
    let p2Supp = suppSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Supp = suppSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.Equal(PatrolPostureKind.Investigating, p2Supp.Posture)
    Assert.True(p2Supp.Awareness > 0.0f && p2Supp.Awareness < 1.0f, $"Expected Awareness in (0,1), got {p2Supp.Awareness}")
    Assert.True(p2Supp.HasMoveTarget, "Investigating patrol must move toward masked origin")
    Assert.True(Vec3.distance (Vec3.flattenXZ shooterPos) (Vec3.flattenXZ p2Supp.MoveTarget) <= 12.01f, "Masked origin must stay within +-12m of shooter")
    Assert.Equal(PatrolPostureKind.Patrolling, p3Supp.Posture)
    Assert.Equal(0.0f, p3Supp.Awareness, 4)
    Assert.Equal(QrfPhaseKind.Dormant, suppSnap.QrfPhase)
    Assert.False(sawSuppressedQrf, "Suppressed556 clean kill must not emit QrfTriggered")

    // Advancing another tick moves Investigating patrol toward its masked MoveTarget while QRF remains Dormant
    let p2Steer = makeSteerTo p2Supp.Position p2Supp.MoveTarget "patrol-2"
    let stepInvestigateMove = Interop.Step suppState 0.5f Array.empty (SensorSnapshotDto([| p2Steer |], Array.empty))
    let p2AfterMove = stepInvestigateMove.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(PatrolPostureKind.Investigating, p2AfterMove.Posture)
    Assert.True(Vec3.distance (Vec3.flattenXZ p2Supp.Position) (Vec3.flattenXZ p2AfterMove.Position) > 0.5f)
    Assert.Equal(QrfPhaseKind.Dormant, stepInvestigateMove.Snapshot.QrfPhase)

    // 3. AC-4: Eliminating 2 of 4 isolated unarmoured sentries (> 15m from mates) silently keeps remaining 2 Patrolling, Fallback = NotTriggered, QRF = Dormant
    let s2FullKit =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasSuppressed9mm = true
            HasFsDagger = true }
    let silentGarrison0 =
        let s =
            baseCovertTestState
                [ "soldier-2", Vec3.create 0.0f 0.0f 15.0f, s2FullKit, ActiveWeaponSlot.Primary, 0, 15, 10 ]
                [ "patrol-1", Vec3.create -20.0f 0.0f -10.0f, false
                  "patrol-2", Vec3.create 0.0f 0.0f 5.0f, false
                  "patrol-3", Vec3.create -20.0f 0.0f -30.0f, false
                  "patrol-4", Vec3.create 20.0f 0.0f -30.0f, false ]
        { s with
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 90.0f }

    // Kill patrol-1 silently via .22 LR (> 15m from all mates)
    let stepKill1 =
        Interop.Step
            silentGarrison0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" 32.0f |]))
    // Switch to Sidearm9mm and kill patrol-2 silently at 10m (> 15m from patrol-3 and patrol-4)
    let stepSwitch9mm =
        Interop.Step
            stepKill1.State
            0.1f
            [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:Sidearm9mm") |]
            (SensorSnapshotDto(Array.empty, Array.empty))
    let stepKill2 =
        Interop.Step
            stepSwitch9mm.State
            0.6f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-2" 10.0f |]))
    let stepAfterSilent2 = Interop.Step stepKill2.State 0.5f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))

    let snapSilent = stepAfterSilent2.Snapshot
    let p3Silent = snapSilent.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    let p4Silent = snapSilent.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.Equal(2, snapSilent.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length)
    Assert.Equal(PatrolPostureKind.Patrolling, p3Silent.Posture)
    Assert.Equal(0.0f, p3Silent.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Patrolling, p4Silent.Posture)
    Assert.Equal(0.0f, p4Silent.Awareness, 4)
    Assert.Equal(PatrolFallbackState.NotTriggered, snapSilent.PatrolFallbackState)
    Assert.Equal(QrfPhaseKind.Dormant, snapSilent.QrfPhase)

    // Also verify DaggerFs silent kill on patrol-1 + patrol-2 keeps remaining 2 unalerted without fallback/QRF
    let daggerGarrison0 =
        let s =
            baseCovertTestState
                [ "soldier-2", Vec3.create -20.0f 0.0f -8.5f, s2FullKit, ActiveWeaponSlot.DaggerFs, 0, 0, 0 ]
                [ "patrol-1", Vec3.create -20.0f 0.0f -10.0f, false
                  "patrol-2", Vec3.create 20.0f 0.0f -10.0f, false
                  "patrol-3", Vec3.create -20.0f 0.0f -30.0f, false
                  "patrol-4", Vec3.create 20.0f 0.0f -30.0f, false ]
        { s with
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 90.0f }
    let daggerKill1 =
        Interop.Step
            daggerGarrison0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" 1.5f |]))
    let daggerRepositioned =
        { daggerKill1.State with
            Soldiers =
                daggerKill1.State.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Position = Vec3.create 20.0f 0.0f -8.5f })) }
    let daggerKill2 =
        Interop.Step
            daggerRepositioned
            0.6f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-2" 1.5f |]))
    let snapDaggerSilent = daggerKill2.Snapshot
    Assert.Equal(2, snapDaggerSilent.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length)
    Assert.Equal(PatrolFallbackState.NotTriggered, snapDaggerSilent.PatrolFallbackState)
    Assert.Equal(QrfPhaseKind.Dormant, snapDaggerSilent.QrfPhase)
    Assert.Equal(PatrolPostureKind.Patrolling, (snapDaggerSilent.Patrol |> Array.find (fun p -> p.Id = "patrol-3")).Posture)
    Assert.Equal(PatrolPostureKind.Patrolling, (snapDaggerSilent.Patrol |> Array.find (fun p -> p.Id = "patrol-4")).Posture)
