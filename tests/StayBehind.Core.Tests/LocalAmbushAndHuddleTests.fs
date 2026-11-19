module StayBehind.Core.Tests.LocalAmbushAndHuddleTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

type private StayBehindAssemblyContext(assemblyDir: string) =
    inherit AssemblyLoadContext(isCollectible = true)

    override _.Load(assemblyName: AssemblyName) : Assembly =
        if String.Equals(assemblyName.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(assemblyDir, $"{assemblyName.Name}.dll")
            if File.Exists(candidate) && assemblyName.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase) then
                base.LoadFromAssemblyPath(candidate)
            else
                null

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
    let sightlinesPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.Sightlines.cs")

    Assert.True(File.Exists(ambushPath), "SimulationAmbush.fs must exist")
    Assert.True(File.ReadAllLines(ambushPath).Length < 400, "SimulationAmbush.fs must stay < 400 lines")
    Assert.True(File.ReadAllLines(patrolAlertPath).Length < 400, "SimulationPatrolAlert.fs must stay < 400 lines")
    Assert.True(File.ReadAllLines(soldiersPath).Length < 600, "SimulationSoldiers.fs must stay < 600 lines")
    Assert.True(File.ReadAllLines(simulationPath).Length < 600, "Simulation.fs must stay < 600 lines")
    Assert.True(File.ReadAllLines(sightlinesPath).Length < 600, "SpatialSensorService.Sightlines.cs must stay < 600 lines")
    Assert.DoesNotContain("Godot", File.ReadAllText(ambushPath), StringComparison.OrdinalIgnoreCase)

    let untouched =
        Interop.CreateSlice1Scenario
            { Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac) with
                AllowOpenExtraction = true }
    Assert.True(SortieResolution.isUntouchedSortie untouched, "Untouched sortie invariant must remain intact")

[<Fact>]
let ``Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter`` () =
    let fullKit (primary: PrimaryWeaponKind) =
        { Loadout.emptyLoadout with
            PrimaryWeapon = primary
            HasSuppressed9mm = true
            HasFsDagger = true }

    let p1Pos = Vec3.create 0.0f 0.0f 0.0f
    let p2Pos = Vec3.create 4.5f 0.0f 0.0f // 4.5m XZ <= 5.5m from patrol-1

    let weaponCases =
        [ "Suppressed22Lr", fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary, Vec3.create 0.0f 0.0f 14.0f, 14.0f
          "Sidearm9mm", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Sidearm9mm, Vec3.create 0.0f 0.0f 10.0f, 10.0f
          "DaggerFs", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.DaggerFs, Vec3.create 0.0f 0.0f 1.8f, 1.8f ]

    for label, loadout, slot, shooterPos, dist in weaponCases do
        // Both sentries face away from each other and away from the shooter (-Z vs shooter at +Z; patrol-2 faces +X)
        let state0 =
            buildLocalAmbushState
                [ "soldier-1", shooterPos, loadout, slot ]
                [ "patrol-1", p1Pos, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f
                  "patrol-2", p2Pos, Vec3.create 1.0f 0.0f 0.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
        let shooterToP2Dist = Vec3.distance shooterPos p2Pos
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" dist CoverGrade.High
                   makeBlockedSightline "patrol-1" "soldier-1" dist
                   makeBlockedSightline "patrol-2" "soldier-1" shooterToP2Dist |])
        let step = Interop.Step state0 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
        let p1 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        let p2 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        Assert.Equal(0, p1.Hp)
        Assert.True(p2.Awareness >= 1.0f, $"Expected {label} close-huddle mate to snap to Awareness=1.0, got {p2.Awareness}")
        Assert.Equal(PatrolPostureKind.Engaging, p2.Posture)
        Assert.True(p2.IsSeekingRadioCover, $"Expected {label} close-huddle mate to enter SeekingRadioCover")
        Assert.True(p2.HasKnownThreat)
        Assert.True(
            Vec3.distance p2.KnownThreatPosition p1Pos < 0.05f,
            $"Expected {label} unseen-shooter huddle threat anchored at comrade position {p1Pos}, got {p2.KnownThreatPosition}")

    // Non-lethal hit (200-HP target survives 100-dmg unseen .22 LR hit) also triggers close-huddle witness on unalerted patrol-2
    let nonLethalState0 =
        buildLocalAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 14.0f, fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary ]
            [ "patrol-1", p1Pos, Vec3.create 0.0f 0.0f -1.0f, true, 200, PatrolPosture.Patrolling, 0.0f
              "patrol-2", p2Pos, Vec3.create 1.0f 0.0f 0.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
    let nonLethalStep =
        Interop.Step
            nonLethalState0
            0.1f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 14.0f CoverGrade.None
                   makeBlockedSightline "patrol-1" "soldier-1" 14.0f
                   makeBlockedSightline "patrol-2" "soldier-1" (Vec3.distance (Vec3.create 0.0f 0.0f 14.0f) p2Pos) |]))
    let p1NonLethal = nonLethalStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2NonLethal = nonLethalStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(100, p1NonLethal.Hp)
    Assert.Equal(1.0f, p2NonLethal.Awareness, 4)
    Assert.True(p2NonLethal.IsSeekingRadioCover)

    // When patrol-2 DOES actively see the shooter in its cone (beyond patrol 22m rifle range so QRF stays Dormant), KnownThreatPosition uses shooter's position instead of comrade's
    let seenShooterPos = Vec3.create 28.0f 0.0f 0.0f
    let stateWitnessSeesShooter =
        buildLocalAmbushState
            [ "soldier-1", seenShooterPos, fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary ]
            [ "patrol-1", p1Pos, Vec3.create -1.0f 0.0f 0.0f, true, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-2", p2Pos, Vec3.create 1.0f 0.0f 0.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
    let seenSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 28.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 28.0f
               makeSightline "patrol-2" "soldier-1" 23.5f CoverGrade.None |])
    let seenStep = Interop.Step stateWitnessSeesShooter 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] seenSensors
    let p2SeenShooter = seenStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(1.0f, p2SeenShooter.Awareness, 4)
    Assert.True(p2SeenShooter.IsSeekingRadioCover)
    Assert.True(
        Vec3.distance p2SeenShooter.KnownThreatPosition seenShooterPos < 0.05f,
        $"Expected witness who sees shooter to anchor KnownThreatPosition at shooter {seenShooterPos}, got {p2SeenShooter.KnownThreatPosition}")

[<Fact>]
let ``Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness`` () =
    let s22Kit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr }
    let p1Pos = Vec3.create 0.0f 0.0f 0.0f
    let p2Pos = Vec3.create 0.0f 0.0f -12.0f // 12m > 5.5m from patrol-1
    let shooterPos = Vec3.create 0.0f 0.0f 16.0f

    // 1. Forward cone (facing +Z) & Peripheral cone (facing (1, 0, 0.5) => cos ~ 0.447, range <= 15.4m) with unobstructed LOS -> escalate
    for label, p2Facing in
        [ "ForwardCone", Vec3.create 0.0f 0.0f 1.0f
          "PeripheralCone", Vec3.create 1.0f 0.0f 0.5f ] do
        let state0 =
            buildLocalAmbushState
                [ "soldier-1", shooterPos, s22Kit, ActiveWeaponSlot.Primary ]
                [ "patrol-1", p1Pos, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f
                  "patrol-2", p2Pos, p2Facing, true, 100, PatrolPosture.Patrolling, 0.0f ]
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 16.0f CoverGrade.None
                   makeBlockedSightline "patrol-1" "soldier-1" 16.0f
                   makeBlockedSightline "patrol-2" "soldier-1" 28.0f
                   makeSightline "patrol-2" "patrol-1" 12.0f CoverGrade.None |])
        let step = Interop.Step state0 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
        let p2 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        Assert.Equal(1.0f, p2.Awareness, 4)
        Assert.Equal(PatrolPostureKind.Engaging, p2.Posture)
        Assert.True(p2.IsSeekingRadioCover, $"Expected {label} witness at 12m to enter SeekingRadioCover")
        Assert.True(Vec3.distance p2.KnownThreatPosition p1Pos < 0.05f)

    // 2. Occluded LOS (HasLineOfSight = false) while facing patrol-1 at 12m -> stays Patrolling (Awareness = 0.0)
    let stateOccluded =
        buildLocalAmbushState
            [ "soldier-1", shooterPos, s22Kit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", p1Pos, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-2", p2Pos, Vec3.create 0.0f 0.0f 1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
    let sensorsOccluded =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 16.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 16.0f
               makeBlockedSightline "patrol-2" "soldier-1" 28.0f
               makeBlockedSightline "patrol-2" "patrol-1" 12.0f |])
    let stepOccluded = Interop.Step stateOccluded 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsOccluded
    let p2Occluded = stepOccluded.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(PatrolPostureKind.Patrolling, p2Occluded.Posture)
    Assert.Equal(0.0f, p2Occluded.Awareness, 4)
    Assert.False(p2Occluded.IsSeekingRadioCover)

    // 3. Facing away (blind arc) with unobstructed LOS at 12m -> stays Patrolling (Awareness = 0.0)
    let stateBlindArc =
        buildLocalAmbushState
            [ "soldier-1", shooterPos, s22Kit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", p1Pos, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-2", p2Pos, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
    let sensorsBlindArc =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 16.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 16.0f
               makeBlockedSightline "patrol-2" "soldier-1" 28.0f
               makeSightline "patrol-2" "patrol-1" 12.0f CoverGrade.None |])
    let stepBlindArc = Interop.Step stateBlindArc 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsBlindArc
    let p2BlindArc = stepBlindArc.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(PatrolPostureKind.Patrolling, p2BlindArc.Posture)
    Assert.Equal(0.0f, p2BlindArc.Awareness, 4)
    Assert.False(p2BlindArc.IsSeekingRadioCover)

    // 4. AC-3: Same-step 2-operator sync-shot on a 3.0m huddle drops both sentries with zero surviving witnesses and QRF Dormant
    let syncState0 =
        buildLocalAmbushState
            [ "soldier-1", Vec3.create -1.5f 0.0f 14.0f, s22Kit, ActiveWeaponSlot.Primary
              "soldier-2", Vec3.create 1.5f 0.0f 14.0f, s22Kit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create -1.5f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-2", Vec3.create 1.5f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100, PatrolPosture.Patrolling, 0.0f ]
    let syncSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 14.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 14.0f
               makeSightline "soldier-2" "patrol-2" 14.0f CoverGrade.None
               makeBlockedSightline "patrol-2" "soldier-2" 14.0f |])
    let syncStep =
        Interop.Step
            syncState0
            0.1f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
               PlayerCommandDto.Attack("soldier-2", "patrol-2") |]
            syncSensors
    Assert.All(
        syncStep.Snapshot.Patrol,
        fun p ->
            Assert.Equal(0, p.Hp)
            Assert.False(p.IsSeekingRadioCover)
            Assert.False(p.IsRadioCalling))
    Assert.Equal(QrfPhaseKind.Dormant, syncStep.Snapshot.QrfPhase)

[<Fact>]
let ``SpatialSensorService_selects_and_raycasts_living_patrol_mate_cone_sightline_pairs`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let state =
        buildLocalAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 50.0f, Loadout.emptyLoadout, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f 1.0f, false, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-2", Vec3.create 0.0f 0.0f 10.0f, Vec3.create 0.0f 0.0f -1.0f, false, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-3", Vec3.create 8.0f 0.0f 8.0f, Vec3.create 0.0f 0.0f 1.0f, false, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-4", Vec3.create 0.0f 0.0f 45.0f, Vec3.create 0.0f 0.0f -1.0f, false, 100, PatrolPosture.Patrolling, 0.0f
              "patrol-5", Vec3.create 0.0f 0.0f 5.0f, Vec3.create 0.0f 0.0f -1.0f, false, 0, PatrolPosture.Patrolling, 0.0f
              "patrol-6", Vec3.create 0.0f 0.0f 6.0f, Vec3.create 0.0f 0.0f -1.0f, false, 100, PatrolPosture.EscapedOffMap, 0.0f ]
    let snapshot = Interop.ToSnapshot state

    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let selectMethod = sensorType.GetMethod("SelectLivingPatrolMateSightlinePairs", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(selectMethod)

        let rawPairs = selectMethod.Invoke(null, [| box snapshot |]) :?> Array
        let pairs =
            [ for item in rawPairs do
                let pairType = item.GetType()
                let obs = pairType.GetProperty("Observer").GetValue(item) :?> PatrolMemberSnapshotDto
                let com = pairType.GetProperty("Comrade").GetValue(item) :?> PatrolMemberSnapshotDto
                yield obs, com ]

        let pairIds = pairs |> List.map (fun (o, c) -> o.Id, c.Id) |> Set.ofList
        Assert.DoesNotContain(pairs, fun (o, c) -> o.Id = c.Id)
        Assert.All(
            pairs,
            fun (o, c) ->
                Assert.True(o.Hp > 0 && o.Posture <> PatrolPostureKind.EscapedOffMap)
                Assert.True(c.Hp > 0 && c.Posture <> PatrolPostureKind.EscapedOffMap))
        Assert.Contains(("patrol-1", "patrol-2"), pairIds)
        Assert.Contains(("patrol-2", "patrol-1"), pairIds)
        Assert.Contains(("patrol-1", "patrol-3"), pairIds)
        Assert.DoesNotContain(("patrol-3", "patrol-1"), pairIds)
        Assert.DoesNotContain(("patrol-3", "patrol-2"), pairIds)
        Assert.DoesNotContain(("patrol-2", "patrol-3"), pairIds)
        Assert.False(pairIds |> Set.exists (fun (o, c) -> o = "patrol-4" || c = "patrol-4" || o = "patrol-5" || c = "patrol-5" || o = "patrol-6" || c = "patrol-6"))
    finally
        ctx.Unload()

    let sightlinesText =
        File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.Sightlines.cs"))
    Assert.Contains("SelectLivingPatrolMateSightlinePairs(snapshot)", sightlinesText)
    Assert.Contains("TerrainLayer | ObstacleLayer", sightlinesText)
