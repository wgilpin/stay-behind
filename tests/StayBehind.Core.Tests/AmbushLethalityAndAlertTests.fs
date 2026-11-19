module StayBehind.Core.Tests.AmbushLethalityAndAlertTests

open System
open System.IO
open StayBehind.Core
open Xunit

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

let private buildAmbushState
    (soldiers: (string * Vec3 * SoldierLoadout * ActiveWeaponSlot) list)
    (patrols: (string * Vec3 * Vec3 * bool * int) list)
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
            Seed = 404u
            Soldiers = [| for id, pos, _, _ in soldiers -> { Id = id; Position = pos } |]
            Patrol = [| for id, pos, _, _, _ in patrols -> { Id = id; Position = pos; Waypoints = [| pos |] } |] }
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
            (fun acc (id, _, facing, isArmoured, hp) ->
                acc
                |> Map.change
                    (ActorId id)
                    (Option.map (fun p ->
                        { p with
                            Hp = hp
                            Facing = facing
                            IsArmoured = isArmoured
                            IsCampfireWarmer = false
                            RestStance = SoldierStance.Standing
                            Stance = SoldierStance.Standing
                            MoveTarget = None })))
            baseState.Patrol
    { baseState with
        Soldiers = customSoldiers
        Patrol = customPatrol }

[<Fact>]
let ``Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot`` () =
    let fullKit (primary: PrimaryWeaponKind) =
        { Loadout.emptyLoadout with
            PrimaryWeapon = primary
            HasSuppressed9mm = true
            HasFsDagger = true }

    let weaponCases =
        [ "Unsuppressed556", fullKit PrimaryWeaponKind.Unsuppressed556, ActiveWeaponSlot.Primary, true, 12.0f
          "Suppressed556", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary, true, 12.0f
          "Ru545", fullKit PrimaryWeaponKind.Ru545, ActiveWeaponSlot.Primary, true, 12.0f
          "Suppressed22Lr_Armoured", fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary, true, 45.0f
          "Suppressed22Lr_Unarmoured", fullKit PrimaryWeaponKind.Suppressed22Lr, ActiveWeaponSlot.Primary, false, 45.0f
          "Sidearm9mm_Armoured", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Sidearm9mm, true, 10.0f
          "DaggerFs_Armoured", fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.DaggerFs, true, 1.8f ]

    // 1. Every active weapon kills a 100-HP unsuspecting blind sentry (facing away, even in High cover) in 1 guaranteed shot
    for label, loadout, slot, isArmoured, dist in weaponCases do
        let shooterPos = Vec3.create 0.0f 0.0f dist
        let targetPos = Vec3.create 0.0f 0.0f 0.0f
        // Sentry faces -Z (away from shooter at +Z), bidirectional LOS present, target in High cover
        let state0 =
            buildAmbushState
                [ "soldier-1", shooterPos, loadout, slot ]
                [ "patrol-1", targetPos, Vec3.create 0.0f 0.0f -1.0f, isArmoured, 100 ]
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" dist CoverGrade.High
                   makeSightline "patrol-1" "soldier-1" dist CoverGrade.None |])
        let step = Interop.Step state0 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
        let p1 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        Assert.True(p1.Hp = 0, $"Expected {label} unseen ambush strike to drop 100-HP sentry in 1 shot, got Hp={p1.Hp}")
        Assert.Contains(step.Events, fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1" && e.Damage = 100 && e.RemainingHp = 0)
        Assert.Contains(step.Events, fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

    // Also verify blocked reverse sightline (patrol -> soldier HasLineOfSight = false) qualifies even when facing toward shooter
    let stateBlockedRev =
        buildAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100 ]
    let sensorsBlockedRev =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 10.0f |])
    let stepBlockedRev = Interop.Step stateBlockedRev 0.1f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsBlockedRev
    Assert.Equal(0, (stepBlockedRev.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)

    // 2a. Rejection: shooter inside target's active forward vision cone with LOS (Awareness still < 0.25 on short dt) does NOT get 100-dmg ambush lethality
    let stateSeen =
        let s =
            buildAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 16.0f, fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100 ]
        { s with
            Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with Stance = SoldierStance.Kneeling }) }
    let sensorsSeen =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 16.0f CoverGrade.None
               makeSightline "patrol-1" "soldier-1" 16.0f CoverGrade.None |])
    let stepSeen = Interop.Step stateSeen 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsSeen
    let p1Seen = stepSeen.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Seen.Hp >= 75, $"Expected seen shooter in forward cone NOT to deal 100 ambush damage, got Hp={p1Seen.Hp}")

    // 2b. Rejection: sprinting shooter does NOT get 100-dmg ambush lethality
    let stateSprinting =
        let s =
            buildAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 12.0f, fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100 ]
        { s with
            Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with IsSprinting = true }) }
    let sensorsBlind12 =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 12.0f CoverGrade.None
               makeSightline "patrol-1" "soldier-1" 12.0f CoverGrade.None |])
    let stepSprint = Interop.Step stateSprinting 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsBlind12
    let p1Sprint = stepSprint.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Sprint.Hp >= 75, $"Expected sprinting shooter NOT to deal 100 ambush damage, got Hp={p1Sprint.Hp}")

    // 2c. Rejection: pinned shooter (Suppression = 1.0) does NOT get 100-dmg ambush lethality
    let statePinned =
        let s =
            buildAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 12.0f, fullKit PrimaryWeaponKind.Suppressed556, ActiveWeaponSlot.Primary ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100 ]
        { s with
            Soldiers = s.Soldiers |> Map.map (fun _ sol -> { sol with Suppression = 1.0f }) }
    let stepPinned = Interop.Step statePinned 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensorsBlind12
    let p1Pinned = stepPinned.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Pinned.Hp >= 75, $"Expected pinned shooter NOT to deal 100 ambush damage, got Hp={p1Pinned.Hp}")

[<Fact>]
let ``Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert`` () =
    let rifleKit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
    let suppKit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }

    // 1. Same-step 3-soldier synchronized ambush volley drops all 3 100-HP sentries in one step
    let syncState0 =
        buildAmbushState
            [ "soldier-1", Vec3.create -6.0f 0.0f 10.0f, rifleKit, ActiveWeaponSlot.Primary
              "soldier-2", Vec3.create 0.0f 0.0f 10.0f, rifleKit, ActiveWeaponSlot.Primary
              "soldier-3", Vec3.create 6.0f 0.0f 10.0f, rifleKit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create -6.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              "patrol-2", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              "patrol-3", Vec3.create 6.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100 ]
    let syncSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.Partial
               makeSightline "patrol-1" "soldier-1" 10.0f CoverGrade.None
               makeSightline "soldier-2" "patrol-2" 10.0f CoverGrade.Partial
               makeSightline "patrol-2" "soldier-2" 10.0f CoverGrade.None
               makeSightline "soldier-3" "patrol-3" 10.0f CoverGrade.Partial
               makeSightline "patrol-3" "soldier-3" 10.0f CoverGrade.None |])
    let syncCmds =
        [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
           PlayerCommandDto.Attack("soldier-2", "patrol-2")
           PlayerCommandDto.Attack("soldier-3", "patrol-3") |]
    let syncStep = Interop.Step syncState0 0.1f syncCmds syncSensors
    for pid in [ "patrol-1"; "patrol-2"; "patrol-3" ] do
        let p = syncStep.Snapshot.Patrol |> Array.find (fun m -> m.Id = pid)
        Assert.Equal(0, p.Hp)

    // 2. Staggered volley within <= 0.4s of first patrol combat alert still gets 100-dmg ambush lethality,
    //    then closes once > 0.4s has elapsed after combat alert.
    //    In Bivouac (campfire at (0,0,-19)), waypoint dwell faces outward from campfire:
    //    patrol-2 at (-25,0,-19) faces (-1,0,0), so soldier-2 at (-17,0,-19) (8m behind at +X) stays in rear blind arc!
    //    patrol-3 at (25,0,-19) faces (+1,0,0), so soldier-3 at (17,0,-19) (8m behind at -X) stays in rear blind arc!
    //    soldier-1 at (0,0,22) (> 44m from patrol-2 & patrol-3, beyond 32m suppressed crack) engages patrol-1 at (0,0,14).
    let staggerState0 =
        buildAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 22.0f, suppKit, ActiveWeaponSlot.Primary
              "soldier-2", Vec3.create -17.0f 0.0f -19.0f, suppKit, ActiveWeaponSlot.Primary
              "soldier-3", Vec3.create 17.0f 0.0f -19.0f, suppKit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 14.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100
              "patrol-2", Vec3.create -25.0f 0.0f -19.0f, Vec3.create -1.0f 0.0f 0.0f, true, 100
              "patrol-3", Vec3.create 25.0f 0.0f -19.0f, Vec3.create 1.0f 0.0f 0.0f, true, 100 ]
    let staggerSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 8.0f CoverGrade.None
               makeSightline "patrol-1" "soldier-1" 8.0f CoverGrade.None
               makeSightline "soldier-2" "patrol-2" 8.0f CoverGrade.High
               makeSightline "patrol-2" "soldier-2" 8.0f CoverGrade.None
               makeSightline "soldier-3" "patrol-3" 8.0f CoverGrade.None
               makeSightline "patrol-3" "soldier-3" 8.0f CoverGrade.None |])

    // Tick 1 (dt = 0.05s): soldier-1 engages patrol-1 (or patrol-1 spots soldier-1 into Engaging)
    let isSnapshotCombatAlerted (s: SimulationState) =
        (Interop.ToSnapshot s).Patrol
        |> Array.exists (fun p -> p.Hp > 0 && (p.Posture = PatrolPostureKind.Engaging || p.Awareness >= 1.0f))
    let mutable stateAlerted = staggerState0
    let mutable ticksToAlert = 0
    while not (isSnapshotCombatAlerted stateAlerted) && ticksToAlert < 10 do
        ticksToAlert <- ticksToAlert + 1
        let r = Interop.Step stateAlerted 0.05f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] staggerSensors
        stateAlerted <- r.State
    Assert.True(isSnapshotCombatAlerted stateAlerted, "Expected patrol-1 to be combat-alerted")

    // Tick within 0.20s (<= 0.40s AmbushVolleyWindowSeconds): soldier-2 fires at blind unsuspecting patrol-2 -> still 100-dmg kill!
    let withinWindowStep =
        Interop.Step stateAlerted 0.20f [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |] staggerSensors
    let p2Within = withinWindowStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(0, p2Within.Hp)

    // Advance past 0.40s after patrol-1 combat alert (+0.30s -> 0.50s > 0.40s):
    // local unseen lethality at distant patrol-3 remains intact (100-dmg kill),
    // while combat-alerted patrol-1 takes standard weapon damage (not 100).
    let expiredWindowStep =
        Interop.Step withinWindowStep.State 0.30f Array.empty staggerSensors
    let postWindowAttackStep =
        Interop.Step expiredWindowStep.State 0.10f [| PlayerCommandDto.Attack("soldier-3", "patrol-3") |] staggerSensors
    let p3AfterWindow = postWindowAttackStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.Equal(0, p3AfterWindow.Hp)

    let p1BeforeAlertedShot = postWindowAttackStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let alertedTargetStep =
        Interop.Step postWindowAttackStep.State 0.80f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] staggerSensors
    let p1AfterAlertedShot = alertedTargetStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let dmgToAlerted = p1BeforeAlertedShot.Hp - p1AfterAlertedShot.Hp
    Assert.True(p1AfterAlertedShot.Hp > 0 && (dmgToAlerted = 0 || dmgToAlerted = 25), $"Expected combat-alerted Engaging patrol-1 to take standard 0 or 25 damage, got delta={dmgToAlerted}, Hp={p1AfterAlertedShot.Hp}")

[<Fact>]
let ``Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage`` () =
    let s2Kit =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasSuppressed9mm = true
            HasFsDagger = true }
    let s556Kit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }
    let loud556Kit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
    let ru545Kit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Ru545 }

    let measureFirstHitDamage (loadout: SoldierLoadout) (slot: ActiveWeaponSlot) (isArmoured: bool) (posture: PatrolPosture) (awareness: float32) =
        let base0 =
            buildAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, loadout, slot ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, isArmoured, 100 ]
        let mutable state =
            { base0 with
                Patrol =
                    base0.Patrol
                    |> Map.map (fun _ p ->
                        { p with
                            Posture = posture
                            Awareness = awareness
                            InvestigateTarget =
                                if posture = PatrolPosture.Investigating then Some(Vec3.zero, 10.0f) else None }) }
        let sensors = SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.Partial |])
        let mutable dmgOpt : int option = None
        let mutable sawMiss = false
        let mutable ticks = 0
        while (dmgOpt.IsNone || not sawMiss) && ticks < 40 do
            ticks <- ticks + 1
            let currentState =
                if dmgOpt.IsSome then
                    { state with
                        Patrol =
                            state.Patrol
                            |> Map.map (fun _ p -> { p with Hp = 100; Posture = PatrolPosture.Engaging; Awareness = 1.0f }) }
                else
                    state
            let step = Interop.Step currentState 0.8f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
            state <- step.State
            for ev in step.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-1" then
                    let hitThisTick =
                        step.Events |> Array.exists (fun d -> d.Kind = SimEventKind.ActorDamaged && d.ActorId = "patrol-1")
                    if not hitThisTick then
                        sawMiss <- true
                if ev.Kind = SimEventKind.ActorDamaged && ev.ActorId = "patrol-1" && dmgOpt.IsNone then
                    dmgOpt <- Some ev.Damage
        Assert.True(dmgOpt.IsSome, "Expected at least one hit within 40 shots")
        dmgOpt.Value, sawMiss

    // 1. Subsonic witness silencing on blind Investigating (< 1.0 awareness): unarmoured .22 LR and Sidearm9mm deal guaranteed 100 dmg
    for slot, isArmoured in [ ActiveWeaponSlot.Primary, false; ActiveWeaponSlot.Sidearm9mm, true ] do
        let witnessBase =
            buildAmbushState
                [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, s2Kit, slot ]
                [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, isArmoured, 100 ]
        let witnessState =
            { witnessBase with
                Patrol =
                    witnessBase.Patrol
                    |> Map.map (fun _ p ->
                        { p with
                            Posture = PatrolPosture.Investigating
                            Awareness = 0.65f
                            InvestigateTarget = Some(Vec3.zero, 10.0f) }) }
        let witnessStep =
            Interop.Step
                witnessState
                0.2f
                [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
                (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.High; makeBlockedSightline "patrol-1" "soldier-1" 10.0f |]))
        Assert.Equal(0, (witnessStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)
        Assert.Equal(QrfPhaseKind.Dormant, witnessStep.Snapshot.QrfPhase)

    // 2. Combat-alerted (Engaging) armoured target vs Suppressed22Lr -> 5 chip damage + standard RNG (sawMiss)
    let dmg22EngArmoured, miss22EngArmoured = measureFirstHitDamage s2Kit ActiveWeaponSlot.Primary true PatrolPosture.Engaging 1.0f
    Assert.Equal(5, dmg22EngArmoured)
    Assert.True(miss22EngArmoured)

    // 3. Combat-alerted (Engaging) unarmoured target vs Suppressed22Lr -> 20 damage + standard RNG (sawMiss)
    let dmg22EngUnarmoured, miss22EngUnarmoured = measureFirstHitDamage s2Kit ActiveWeaponSlot.Primary false PatrolPosture.Engaging 1.0f
    Assert.Equal(20, dmg22EngUnarmoured)
    Assert.True(miss22EngUnarmoured)

    // 4. Combat-alerted (Engaging) target vs Sidearm9mm -> 35 damage + standard RNG (sawMiss)
    let dmg9mm, miss9mm = measureFirstHitDamage s2Kit ActiveWeaponSlot.Sidearm9mm true PatrolPosture.Engaging 1.0f
    Assert.Equal(35, dmg9mm)
    Assert.True(miss9mm)

    // 5. Combat-alerted (Engaging) targets vs Suppressed556, Unsuppressed556, and Ru545 -> WeaponDamage (25) + standard RNG (sawMiss)
    for kit, posture, awareness in
        [ s556Kit, PatrolPosture.Engaging, 1.0f
          loud556Kit, PatrolPosture.Engaging, 1.0f
          ru545Kit, PatrolPosture.Engaging, 1.0f ] do
        let dmgRifle, missRifle = measureFirstHitDamage kit ActiveWeaponSlot.Primary true posture awareness
        Assert.Equal(25, dmgRifle)
        Assert.True(missRifle)

[<Fact>]
let ``Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets`` () =
    let s2Kit =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasSuppressed9mm = true
            HasFsDagger = true }
    let s556Kit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }

    // 1a. Subsonic (.22 LR & Sidearm9mm, 4.0m radius): shooter at (0,0,0), patrol-1 at (0,0,-4.5) (4.5m), patrol-2 at (6.0,0,-4.5) (6.0m > 5.5m huddle radius, 7.5m > 4.0m from shooter, facing +X away)
    for slot in [ ActiveWeaponSlot.Primary; ActiveWeaponSlot.Sidearm9mm ] do
        let subState0 =
            buildAmbushState
                [ "soldier-2", Vec3.create 0.0f 0.0f 0.0f, s2Kit, slot ]
                [ "patrol-1", Vec3.create 0.0f 0.0f -4.5f, Vec3.create 0.0f 0.0f -1.0f, true, 100
                  "patrol-2", Vec3.create 6.0f 0.0f -4.5f, Vec3.create 1.0f 0.0f 0.0f, true, 100 ]
        let subSensors =
            SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-2" "patrol-1" 4.5f CoverGrade.None
                   makeBlockedSightline "patrol-1" "soldier-2" 4.5f
                   makeSightline "soldier-2" "patrol-2" 7.5f CoverGrade.None
                   makeBlockedSightline "patrol-2" "soldier-2" 7.5f |])
        let subKill1 = Interop.Step subState0 0.2f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] subSensors
        Assert.Equal(0, (subKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)
        let p2AfterSub1 = subKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        Assert.Equal(PatrolPostureKind.Patrolling, p2AfterSub1.Posture)
        Assert.Equal(0.0f, p2AfterSub1.Awareness, 4)

        let subKill2 = Interop.Step subKill1.State 0.8f [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |] subSensors
        Assert.Equal(0, (subKill2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).Hp)
        Assert.Equal(QrfPhaseKind.Dormant, subKill2.Snapshot.QrfPhase)

    // 1b. MeleeSilent (DaggerFs, 1.5m radius): shooter at (0,0,0), patrol-1 at (0,0,-1.8), patrol-2 at (0,0,4.0) (5.8m > 5.5m huddle radius, facing +Z away)
    let daggerState0 =
        buildAmbushState
            [ "soldier-2", Vec3.create 0.0f 0.0f 0.0f, s2Kit, ActiveWeaponSlot.DaggerFs ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -1.8f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              "patrol-2", Vec3.create 0.0f 0.0f 4.0f, Vec3.create 0.0f 0.0f 1.0f, true, 100 ]
    let daggerSensors1 =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-2" "patrol-1" 1.8f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-2" 1.8f |])
    let daggerKill1 = Interop.Step daggerState0 0.2f [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |] daggerSensors1
    Assert.Equal(0, (daggerKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)
    let p2AfterDagger1 = daggerKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(PatrolPostureKind.Patrolling, p2AfterDagger1.Posture)
    Assert.Equal(0.0f, p2AfterDagger1.Awareness, 4)

    let daggerMove =
        Interop.Step
            daggerKill1.State
            0.8f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 0.0f 0.0f 2.2f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |], Array.empty))
    let daggerSensors2 =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-2" "patrol-2" 1.8f CoverGrade.None
               makeBlockedSightline "patrol-2" "soldier-2" 1.8f |])
    let daggerKill2 = Interop.Step daggerMove.State 0.2f [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |] daggerSensors2
    Assert.Equal(0, (daggerKill2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).Hp)
    Assert.Equal(QrfPhaseKind.Dormant, daggerKill2.Snapshot.QrfPhase)

    // 2. Suppressed556 (32m crack): kills patrol-1 in 1 shot; isolated patrol-3 (42m from shooter) stays Patrolling (repeatable 1-shot!),
    //    while clustered patrol-2 (18m from shooter <= 32m) enters Investigating (blocks instant Suppressed556 1-shot until investigation expires + decays < 0.25)
    let suppState0 =
        buildAmbushState
            [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, s556Kit, ActiveWeaponSlot.Primary
              "soldier-3", Vec3.create 0.0f 0.0f -22.0f, s556Kit, ActiveWeaponSlot.Primary ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              "patrol-2", Vec3.create 0.0f 0.0f -8.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100   // 18m from soldier-1 (<= 32m)
              "patrol-3", Vec3.create 0.0f 0.0f -32.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100 ] // 42m from soldier-1 (> 32m), 10m from soldier-3
    let suppSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 10.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 10.0f
               makeSightline "soldier-1" "patrol-2" 18.0f CoverGrade.None
               makeBlockedSightline "patrol-2" "soldier-1" 18.0f
               makeSightline "soldier-3" "patrol-3" 10.0f CoverGrade.None
               makeBlockedSightline "patrol-3" "soldier-3" 10.0f |])

    let suppKill1 = Interop.Step suppState0 0.2f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] suppSensors
    Assert.Equal(0, (suppKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Hp)
    let p2Clustered = suppKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Isolated = suppKill1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.Equal(PatrolPostureKind.Investigating, p2Clustered.Posture)
    Assert.Equal(0.65f, p2Clustered.Awareness, 3)
    Assert.Equal(PatrolPostureKind.Patrolling, p3Isolated.Posture)
    Assert.Equal(0.0f, p3Isolated.Awareness, 4)

    // Isolated patrol-3 (> 32m from shot 1) can STILL be killed in 1 shot by soldier-3!
    let suppKillIsolated = Interop.Step suppKill1.State 0.2f [| PlayerCommandDto.Attack("soldier-3", "patrol-3") |] suppSensors
    Assert.Equal(0, (suppKillIsolated.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")).Hp)

    // Meanwhile clustered patrol-2 is Investigating (0.65 < 1.0) and unseen, so immediate follow-up shot by soldier-1 still drops patrol-2 in 1 hit
    let suppBlockedFollowUp = Interop.Step suppKillIsolated.State 0.8f [| PlayerCommandDto.Attack("soldier-1", "patrol-2") |] suppSensors
    let p2AfterFollowUp = suppBlockedFollowUp.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(0, p2AfterFollowUp.Hp)

    // Now verify that if we wait out patrol-2's walk + 12s investigation sweep without shooting, 1-shot ambush lethality returns!
    let mutable waitState = suppKill1.State
    for _ in 1 .. 45 do
        let snapW = Interop.ToSnapshot waitState
        let p2W = snapW.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        let steers =
            if p2W.HasMoveTarget then
                let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p2W.MoveTarget p2W.Position))
                [| { ActorId = "patrol-2"; Steer = dir } |]
            else
                Array.empty
        waitState <- (Interop.Step waitState 0.5f Array.empty (SensorSnapshotDto(steers, Array.empty))).State
    let p2Reset = (Interop.ToSnapshot waitState).Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.Equal(PatrolPostureKind.Patrolling, p2Reset.Posture)
    Assert.True(p2Reset.Awareness < Acoustics.AmbushMaxTargetAwareness, $"Expected awareness < 0.25 after investigation reset, got {p2Reset.Awareness}")
    let p2ResetDist = Vec3.distance (Vec3.flattenXZ (Vec3.create 0.0f 0.0f 10.0f)) (Vec3.flattenXZ p2Reset.Position)
    let resetSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-2" p2ResetDist CoverGrade.None
               makeBlockedSightline "patrol-2" "soldier-1" p2ResetDist |])
    let suppAfterReset = Interop.Step waitState 0.2f [| PlayerCommandDto.Attack("soldier-1", "patrol-2") |] resetSensors
    Assert.Equal(0, (suppAfterReset.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).Hp)

[<Fact>]
let ``Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap`` () =
    let loudKit = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
    let shooterPos = Vec3.create 0.0f 0.0f 12.0f

    let state0 =
        buildAmbushState
            [ "soldier-1", shooterPos, loudKit, ActiveWeaponSlot.Primary ]
            [ // patrol-1: target at (0,0,0), blind to shooter -> killed in 1 shot!
              "patrol-1", Vec3.create 0.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              // patrol-2: 10m from patrol-1 (<= 14m MateAlertRadius), no LOS to shooter -> enters Engaging + shock + KnownThreatPosition!
              "patrol-2", Vec3.create 10.0f 0.0f 0.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              // patrol-3: 22m from patrol-1 (> 14m), HAS LOS to shooter within sight range -> enters Engaging + shock + KnownThreatPosition!
              "patrol-3", Vec3.create -22.0f 0.0f 4.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100
              // patrol-4: 45m from patrol-1 (> 14m) and NO LOS to shooter -> enters Investigating (Awareness = 0.65, KnownThreatPosition = None, rough sector <= 15m)!
              "patrol-4", Vec3.create 0.0f 0.0f -45.0f, Vec3.create 0.0f 0.0f -1.0f, true, 100 ]
    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 12.0f CoverGrade.None
               makeBlockedSightline "patrol-1" "soldier-1" 12.0f
               makeBlockedSightline "patrol-2" "soldier-1" 15.6f
               makeSightline "patrol-3" "soldier-1" 23.4f CoverGrade.None
               makeBlockedSightline "patrol-4" "soldier-1" 57.0f |])

    let step = Interop.Step state0 0.2f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
    let p1 = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2Near = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Los = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    let p4Distant = step.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")

    Assert.Equal(0, p1.Hp)

    // Near mate (<= 14m) and in-LOS patrol enter Engaging with kneeling shock and KnownThreatPosition
    for p in [ p2Near; p3Los ] do
        Assert.Equal(PatrolPostureKind.Engaging, p.Posture)
        Assert.Equal(1.0f, p.Awareness, 4)
        Assert.Equal(SoldierStance.Kneeling, p.Stance)
        Assert.True(p.ShockRemainingSeconds >= Ai.ContactShockMinSeconds)
        Assert.True(p.HasKnownThreat)

    // Distant unseen patrol (> 14m, no shooter LOS) enters sector Investigating without KnownThreatPosition
    Assert.Equal(PatrolPostureKind.Investigating, p4Distant.Posture)
    Assert.Equal(Acoustics.DefaultInvestigateAwareness, p4Distant.Awareness, 4)
    Assert.False(p4Distant.HasKnownThreat, "Distant unseen patrol must not receive omniscient KnownThreatPosition")
    Assert.True(p4Distant.HasMoveTarget, "Distant unseen patrol must move toward rough gunshot sound sector")
    let sectorDist = Vec3.distance (Vec3.flattenXZ shooterPos) (Vec3.flattenXZ p4Distant.MoveTarget)
    Assert.True(sectorDist <= Acoustics.DistantGunshotSectorJitterMeters + 0.05f, $"Expected rough sound sector within 15m, got {sectorDist}m")

    // QRF countdown still starts on LoudUnsuppressed gunfire
    Assert.Equal(QrfPhaseKind.Countdown, step.Snapshot.QrfPhase)
    Assert.Contains(step.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // Verify module split & file-size caps (< 400L SimulationPatrolAlert.fs, < 600L touched .fs files, zero GodotSharp)
    let rec findRoot (d: DirectoryInfo) =
        if isNull d then failwith "StayBehind.sln not found"
        elif File.Exists(Path.Combine(d.FullName, "StayBehind.sln")) then d.FullName
        else findRoot d.Parent
    let repoRoot = findRoot (DirectoryInfo(AppContext.BaseDirectory))
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let patrolAlertPath = Path.Combine(coreDir, "SimulationPatrolAlert.fs")
    let corpseAlertPath = Path.Combine(coreDir, "SimulationCorpseAlert.fs")
    Assert.True(File.Exists(patrolAlertPath), "SimulationPatrolAlert.fs must remain on disk")
    Assert.True(File.Exists(corpseAlertPath), "SimulationCorpseAlert.fs must exist")
    Assert.True(File.ReadAllLines(patrolAlertPath).Length < 400, "SimulationPatrolAlert.fs must stay < 400 lines")
    Assert.True(File.ReadAllLines(corpseAlertPath).Length < 400, "SimulationCorpseAlert.fs must stay < 400 lines")
    for name in [ "Acoustics.fs"; "Domain.fs"; "Ai.fs"; "SimulationPresets.fs"; "SimulationAmbush.fs"; "SimulationSoldiers.fs"; "SimulationPatrolAlert.fs"; "SimulationPatrolFallback.fs"; "SimulationCorpseAlert.fs"; "Simulation.fs" ] do
        let p = Path.Combine(coreDir, name)
        let lines = File.ReadAllLines(p).Length
        Assert.True(lines < 600, $"{name} has {lines} lines (expected < 600)")
        Assert.DoesNotContain("Godot", File.ReadAllText(p), StringComparison.OrdinalIgnoreCase)
