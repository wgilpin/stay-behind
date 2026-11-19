module StayBehind.Core.Tests.LocalAmbushAndHuddleTests

open System
open System.IO
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "StayBehind.sln not found"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private makeSightline (observerId: string) (targetId: string) (dist: float32) (cover: CoverGrade) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = true
      TargetCover = cover
      Distance = dist }

let private makeBlockedSightline (observerId: string) (targetId: string) (dist: float32) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = false
      TargetCover = CoverGrade.None
      Distance = dist }

let private buildLocalAmbushState
    (soldiers: (string * Vec3 * SoldierLoadout * ActiveWeaponSlot) list)
    (patrols: (string * Vec3 * Vec3 * bool * int * PatrolPosture * float32) list)
    : SimulationState =
    let cfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let scenarioCfg : Slice1ScenarioConfigDto =
        { cfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            TrackAmmo = true
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 90.0f
            EnablePatrolRunners = false
            WeaponDamage = 25
            SoldierWeaponCooldownSeconds = 0.75f
            Seed = 505u
            Soldiers = [| for id, pos, _, _ in soldiers -> { Id = id; Position = pos } |]
            Patrol = [| for id, pos, _, _, _, _, _ in patrols -> { Id = id; Position = pos; Waypoints = [| pos |] } |] }
    let baseState = Interop.CreateSlice1Scenario scenarioCfg
    let customSoldiers =
        soldiers
        |> List.fold
            (fun acc (id, _, loadout, slot) ->
                acc
                |> Map.change
                    (ActorId id)
                    (Option.map (fun s ->
                        { s with
                            Loadout = loadout
                            ActiveWeaponSlot = slot
                            AmmoRounds = 30
                            Ammo22LrRounds = 25
                            Ammo9mmRounds = 20 })))
            baseState.Soldiers
    let customPatrol =
        patrols
        |> List.fold
            (fun acc (id, _, facing, isArmoured, hp, posture, awareness) ->
                acc
                |> Map.change
                    (ActorId id)
                    (Option.map (fun p ->
                        { p with
                            Hp = hp
                            Facing = facing
                            IsArmoured = isArmoured
                            Posture = posture
                            Awareness = awareness
                            InvestigateTarget =
                                if posture = PatrolPosture.Investigating then
                                    Some(Vec3.zero, 10.0f)
                                else
                                    None
                            KnownThreatPosition =
                                if posture = PatrolPosture.Engaging then
                                    Some(Vec3.create 0.0f 0.0f 12.0f)
                                else
                                    None
                            IsCampfireWarmer = false
                            RestStance = SoldierStance.Standing
                            Stance = SoldierStance.Standing
                            MoveTarget = None })))
            baseState.Patrol
    { baseState with
        Soldiers = customSoldiers
        Patrol = customPatrol }

[<Fact>]
let ``Unseen_deliberate_shot_kills_Patrolling_and_Investigating_targets_including_armoured_across_all_weapons`` () =
    let fullKit (primary: PrimaryWeaponKind) =
        { Loadout.emptyLoadout with
            PrimaryWeapon = primary
            HasSuppressed9mm = true
            HasFsDagger = true }

    let weaponCases =
        [ "Suppressed22Lr", fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary, 45.0f
          "Sidearm9mm", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Sidearm9mm, 10.0f
          "Suppressed556", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary, 12.0f
          "Unsuppressed556", fullKit PrimaryWeaponKind.Unsuppressed556, ActiveWeaponSlot.Primary, 12.0f
          "Ru545", fullKit PrimaryWeaponKind.Ru545, ActiveWeaponSlot.Primary, 12.0f
          "DaggerFs", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.DaggerFs, 1.8f ]

    let targetStates =
        [ "Patrolling", PatrolPosture.Patrolling, 0.0f
          "Investigating", PatrolPosture.Investigating, 0.65f ]

    for weaponLabel, loadout, slot, dist in weaponCases do
        for postureLabel, posture, awareness in targetStates do
            for isArmoured in [ false; true ] do
                let shooterPos = Vec3.create 0.0f 0.0f dist
                let targetPos = Vec3.create 0.0f 0.0f 0.0f
                let state0 =
                    buildLocalAmbushState
                        [ "soldier-1", shooterPos, loadout, slot ]
                        [ "patrol-1", targetPos, Vec3.create 0.0f 0.0f -1.0f, isArmoured, 100, posture, awareness ]
                let sensors =
                    SensorSnapshotDto(
                        Array.empty,
                        [| makeSightline "soldier-1" "patrol-1" dist CoverGrade.High
                           makeSightline "patrol-1" "soldier-1" dist CoverGrade.None |])
                let step = Interop.Step state0 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
                let p1 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
                Assert.True(
                    p1.Hp = 0,
                    $"Expected {weaponLabel} unseen deliberate shot vs {postureLabel} (Armoured={isArmoured}) to kill in 1 hit, got Hp={p1.Hp}")
                Assert.Contains(
                    step.Events,
                    fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1" && e.Damage = 100 && e.RemainingHp = 0)
                Assert.Contains(step.Events, fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

[<Fact>]
let ``Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage`` () =
    let fullKit (primary: PrimaryWeaponKind) =
        { Loadout.emptyLoadout with
            PrimaryWeapon = primary
            HasSuppressed9mm = true
            HasFsDagger = true }
    let suppKit = fullKit PrimaryWeaponKind.Suppressed556

    // 1. AC-2: patrol-1 is combat-alerted (Engaging, Awareness = 1.0) for > 0.4s, yet unseen deliberate shots
    //    against Patrolling (0.0) and Investigating (0.65) targets elsewhere on the map still kill in 1 hit (100 dmg).
    let remoteState0 =
        buildLocalAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 22.0f, suppKit, ActiveWeaponSlot.Primary
              "soldier-2", Vec3.create -17.0f 0.0f -19.0f, suppKit, ActiveWeaponSlot.Primary
              "soldier-3", Vec3.create 17.0f 0.0f -19.0f, suppKit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 14.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100, PatrolPosture.Engaging, 1.0f
              "patrol-2", Vec3.create -25.0f 0.0f -19.0f, Vec3.create -1.0f 0.0f 0.0f, true, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-3", Vec3.create 25.0f 0.0f -19.0f, Vec3.create 1.0f 0.0f 0.0f, true, 100, PatrolPosture.Investigating, 0.65f ]
    let remoteSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 8.0f CoverGrade.None
               makeSightline "patrol-1" "soldier-1" 8.0f CoverGrade.None
               makeSightline "soldier-2" "patrol-2" 8.0f CoverGrade.High
               makeBlockedSightline "patrol-2" "soldier-2" 8.0f
               makeSightline "soldier-3" "patrol-3" 8.0f CoverGrade.High
               makeBlockedSightline "patrol-3" "soldier-3" 8.0f |])

    // Advance well past old 0.40s map-wide AmbushVolleyWindowSeconds while patrol-1 remains Engaging
    let afterAlertDelay = Interop.Step remoteState0 0.80f Array.empty remoteSensors
    let p1StillEngaging = afterAlertDelay.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, p1StillEngaging.Posture)
    Assert.Equal(1.0f, p1StillEngaging.Awareness, 4)

    let localKillsStep =
        Interop.Step
            afterAlertDelay.State
            0.10f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-2")
               PlayerCommandDto.Attack("soldier-3", "patrol-3") |]
            remoteSensors
    let p2Killed = localKillsStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Killed = localKillsStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.Equal(0, p2Killed.Hp)
    Assert.Equal(0, p3Killed.Hp)
    Assert.Contains(localKillsStep.Events, fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-2" && e.Damage = 100)
    Assert.Contains(localKillsStep.Events, fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-3" && e.Damage = 100)

    // 2. AC-3a: Engaging (Awareness = 1.0) targets take standard RNG + standard damage/armour deflection
    let measureAlertedFirstHit (loadout: SoldierLoadout) (slot: ActiveWeaponSlot) (isArmoured: bool) =
        let base0 =
            buildLocalAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, loadout, slot ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, isArmoured, 100, PatrolPosture.Engaging, 1.0f ]
        let sensors = SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.Partial |])
        let mutable st = base0
        let mutable dmgOpt : int option = None
        let mutable sawMiss = false
        let mutable ticks = 0
        while (dmgOpt.IsNone || not sawMiss) && ticks < 40 do
            ticks <- ticks + 1
            let current =
                if dmgOpt.IsSome then
                    { st with Patrol = st.Patrol |> Map.map (fun _ p -> { p with Hp = 100 }) }
                else
                    st
            let res = Interop.Step current 0.8f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
            st <- res.State
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-1" then
                    let hitThisTick = res.Events |> Array.exists (fun d -> d.Kind = SimEventKind.ActorDamaged && d.ActorId = "patrol-1")
                    if not hitThisTick then
                        sawMiss <- true
                if ev.Kind = SimEventKind.ActorDamaged && ev.ActorId = "patrol-1" && dmgOpt.IsNone then
                    dmgOpt <- Some ev.Damage
        Assert.True(dmgOpt.IsSome, "Expected at least one hit within 40 shots")
        dmgOpt.Value, sawMiss

    let dmg22Arm, miss22Arm = measureAlertedFirstHit (fullKit PrimaryWeaponKind.Suppressed22Lr) ActiveWeaponSlot.Primary true
    Assert.Equal(5, dmg22Arm)
    Assert.True(miss22Arm)

    let dmg22Unarm, miss22Unarm = measureAlertedFirstHit (fullKit PrimaryWeaponKind.Suppressed22Lr) ActiveWeaponSlot.Primary false
    Assert.Equal(20, dmg22Unarm)
    Assert.True(miss22Unarm)

    let dmg9mm, miss9mm = measureAlertedFirstHit (fullKit PrimaryWeaponKind.Suppressed556) ActiveWeaponSlot.Sidearm9mm true
    Assert.Equal(35, dmg9mm)
    Assert.True(miss9mm)

    for primary in [ PrimaryWeaponKind.Suppressed556; PrimaryWeaponKind.Unsuppressed556; PrimaryWeaponKind.Ru545 ] do
        let dmgRifle, missRifle = measureAlertedFirstHit (fullKit primary) ActiveWeaponSlot.Primary true
        Assert.Equal(25, dmgRifle)
        Assert.True(missRifle)

    // 3. AC-3b: Actively seen shooter in target's forward cone reverts to standard damage (no 100-dmg ambush)
    let stateSeen =
        let s =
            buildLocalAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 16.0f, suppKit, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
        { s with Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with Stance = SoldierStance.Kneeling }) }
    let sensorsSeen =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 16.0f CoverGrade.None
               makeSightline "patrol-1" "soldier-1" 16.0f CoverGrade.None |])
    let stepSeen = Interop.Step stateSeen 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsSeen
    let p1Seen = stepSeen.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Seen.Hp >= 75, $"Expected seen shooter in forward cone NOT to deal 100 ambush damage, got Hp={p1Seen.Hp}")

    // 4. AC-3c: Sprinting or pinned shooter reverts to standard damage (no 100-dmg ambush)
    let blindSensors12 =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 12.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 12.0f |])
    let stateSprint =
        let s =
            buildLocalAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 12.0f, suppKit, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
        { s with Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with IsSprinting = true }) }
    let stepSprint = Interop.Step stateSprint 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] blindSensors12
    Assert.True((stepSprint.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp >= 75)

    let statePinned =
        let s =
            buildLocalAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 12.0f, suppKit, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
        { s with Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with Suppression = 1.0f }) }
    let stepPinned = Interop.Step statePinned 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] blindSensors12
    Assert.True((stepPinned.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp >= 75)

[<Fact>]
let ``Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let ambushPath = Path.Combine(coreDir, "SimulationAmbush.fs")
    let patrolAlertPath = Path.Combine(coreDir, "SimulationPatrolAlert.fs")
    let soldiersPath = Path.Combine(coreDir, "SimulationSoldiers.fs")
    let simulationPath = Path.Combine(coreDir, "Simulation.fs")

    Assert.True(File.Exists(ambushPath), "SimulationAmbush.fs must exist")
    Assert.True(File.ReadAllLines(ambushPath).Length < 400, "SimulationAmbush.fs must stay < 400 lines")
    Assert.True(File.ReadAllLines(patrolAlertPath).Length < 400, "SimulationPatrolAlert.fs must stay < 400 lines")
    Assert.True(File.ReadAllLines(soldiersPath).Length < 600, "SimulationSoldiers.fs must stay < 600 lines")
    Assert.True(File.ReadAllLines(simulationPath).Length < 600, "Simulation.fs must stay < 600 lines")
    Assert.DoesNotContain("Godot", File.ReadAllText(ambushPath), StringComparison.OrdinalIgnoreCase)

    let untouched =
        Interop.CreateSlice1Scenario
            { Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac) with
                AllowOpenExtraction = true }
    Assert.True(SortieResolution.isUntouchedSortie untouched, "Untouched sortie invariant must remain intact")
