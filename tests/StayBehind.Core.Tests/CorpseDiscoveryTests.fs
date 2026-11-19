module StayBehind.Core.Tests.CorpseDiscoveryTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private makeSightline (observerId: string) (targetId: string) (hasLos: bool) (dist: float32) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = hasLos
      TargetCover = CoverGrade.None
      Distance = dist }

let private makeCovertState
    (soldiers: (string * Vec3 * SoldierLoadout * ActiveWeaponSlot * int * int * int * int) list)
    (patrols: (string * Vec3 * Vec3 * bool) list)
    (enableQrf: bool) =
    let cfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let scenarioCfg : Slice1ScenarioConfigDto =
        { cfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            TrackAmmo = true
            EnableQrfTimer = enableQrf
            QrfTriggerDurationSeconds = 90.0f
            EnablePatrolRunners = false
            Seed = 909u
            Soldiers = [| for id, pos, _, _, _, _, _, _ in soldiers -> { Id = id; Position = pos } |]
            Patrol = [| for id, pos, _, _ in patrols -> { Id = id; Position = pos; Waypoints = [| pos |] } |] }
    let baseState = Interop.CreateSlice1Scenario scenarioCfg
    let customSoldiers =
        soldiers
        |> List.fold (fun acc (id, _, loadout, slot, ammoRifle, ammo22, ammo9, grenades) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun s ->
                { s with
                    Loadout = loadout
                    ActiveWeaponSlot = slot
                    AmmoRounds = ammoRifle
                    Ammo22LrRounds = ammo22
                    Ammo9mmRounds = ammo9
                    Grenades = grenades }))) baseState.Soldiers
    let customPatrol =
        patrols
        |> List.fold (fun acc (id, _, facing, isArmoured) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun p ->
                { p with
                    Hp = 60
                    Facing = facing
                    IsArmoured = isArmoured
                    IsCampfireWarmer = false
                    RestStance = SoldierStance.Standing
                    Stance = SoldierStance.Standing
                    MoveTarget = None }))) baseState.Patrol
    { baseState with
        Soldiers = customSoldiers
        Patrol = customPatrol }

[<Fact>]
let ``Silent_kills_create_undiscovered_corpses_with_cone_LOS_discovery_and_cancellable_radio_window`` () =
    let forwardZ = Vec3.create 0.0f 0.0f 1.0f
    let s2Loadout =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasSuppressed9mm = true
            HasFsDagger = true }
    let s1Suppressed = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }
    let s4Loud = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556; FragGrenades = 1 }

    // 1. SubsonicSilent (.22 LR), MeleeSilent (F-S dagger), and unalerted SuppressedSupersonic (Suppressed556)
    //    spawn corpse-<id> with IsCorpseDiscovered = false and CheckInRemainingSeconds = None (0.0f in DTO).
    let s22 =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 20.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -10.0f, forwardZ, false ]
            false
    let res22 =
        Interop.Step
            s22
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 30.0f |]))
    let corpse22State = res22.State.LootNodes.[NodeId "corpse-patrol-1"]
    let corpse22Dto = res22.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.False(corpse22State.IsCorpseDiscovered)
    Assert.Equal(None, corpse22State.CheckInRemainingSeconds)
    Assert.False(corpse22Dto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpse22Dto.CheckInRemainingSeconds, 3)

    let sDagger =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 1.5f, s2Loadout, ActiveWeaponSlot.DaggerFs, 0, 0, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            false
    let resDagger =
        Interop.Step
            sDagger
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 1.5f |]))
    let corpseDaggerDto = resDagger.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.False(corpseDaggerDto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpseDaggerDto.CheckInRemainingSeconds, 3)

    let sSupp556 =
        makeCovertState
            [ "soldier-1", Vec3.create 0.0f 0.0f 10.0f, s1Suppressed, ActiveWeaponSlot.Primary, 30, 0, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            false
    let sSupp556Low =
        { sSupp556 with
            Patrol = sSupp556.Patrol |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Hp = 30 })) }
    let resSupp556 =
        Interop.Step
            sSupp556Low
            0.25f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" true 10.0f |]))
    let corpseSuppDto = resSupp556.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.False(corpseSuppDto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpseSuppDto.CheckInRemainingSeconds, 3)

    // LoudUnsuppressed and Frag Grenade kills spawn already discovered corpses (IsCorpseDiscovered = true, CheckInRemainingSeconds = 0.0f / None)
    let sLoud =
        makeCovertState
            [ "soldier-4", Vec3.create 0.0f 0.0f 10.0f, s4Loud, ActiveWeaponSlot.Primary, 30, 0, 0, 1 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            false
    let sLoudLow =
        { sLoud with
            Patrol = sLoud.Patrol |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Hp = 30 })) }
    let resLoud =
        Interop.Step
            sLoudLow
            0.25f
            [| PlayerCommandDto.Attack("soldier-4", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-4" "patrol-1" true 10.0f |]))
    let corpseLoudState = resLoud.State.LootNodes.[NodeId "corpse-patrol-1"]
    let corpseLoudDto = resLoud.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.True(corpseLoudState.IsCorpseDiscovered)
    Assert.Equal(None, corpseLoudState.CheckInRemainingSeconds)
    Assert.True(corpseLoudDto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpseLoudDto.CheckInRemainingSeconds, 3)

    let sFrag0 =
        makeCovertState
            [ "soldier-4", Vec3.create 0.0f 0.0f 10.0f, s4Loud, ActiveWeaponSlot.Primary, 30, 0, 0, 1 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            false
    let sFragThrow = Interop.Step sFrag0 0.1f [| PlayerCommandDto.ThrowGrenade("soldier-4", Vec3.zero) |] (SensorSnapshotDto(Array.empty, Array.empty))
    let sFragDet = Interop.Step sFragThrow.State 1.7f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    let corpseFragDto = sFragDet.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.True(corpseFragDto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpseFragDto.CheckInRemainingSeconds, 3)

    // 2. Cone-gated corpse discovery LOS (0.25x ground concealment: <= 7.0m forward, <= 3.85m peripheral)
    //    patrol-2 at (0, 0, 0) facing +Z (0, 0, 1); corpse-patrol-1 placed behind at (0, 0, -5) (> 1.5m rear blind arc)
    let losBase0 =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 30.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -5.0f, forwardZ, false
              "patrol-2", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            true
    let losKilled =
        Interop.Step
            losBase0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 35.0f |]))

    // Rear blind arc (> 1.5m behind patrol-2 even with HasLineOfSight = true) stays undiscovered
    let stepBlindRear =
        Interop.Step
            losKilled.State
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 5.0f |]))
    let corpseRear = stepBlindRear.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    let p2Rear = stepBlindRear.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.False(corpseRear.IsCorpseDiscovered)
    Assert.Equal(PatrolPostureKind.Patrolling, p2Rear.Posture)

    // Forward cone with HasLineOfSight = false at 6.0m stays undiscovered
    let corpseInFrontPos = Vec3.create 0.0f 0.0f 6.0f
    let stateFrontCorpse =
        { stepBlindRear.State with
            LootNodes =
                stepBlindRear.State.LootNodes
                |> Map.change (NodeId "corpse-patrol-1") (Option.map (fun n -> { n with Position = corpseInFrontPos })) }
    let stepOccludedFront =
        Interop.Step
            stateFrontCorpse
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" false 6.0f |]))
    Assert.False((stepOccludedFront.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")).IsCorpseDiscovered)
    Assert.Equal(PatrolPostureKind.Patrolling, (stepOccludedFront.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).Posture)

    // Forward cone with HasLineOfSight = true at 6.0m (<= 7.0m) discovers corpse, emits CorpseDiscovered,
    // transitions patrol-2 to Investigating targeting corpse position with KnownThreatPosition = None, and starts 6.0s radio window
    let stepDiscovered =
        Interop.Step
            stepOccludedFront.State
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 6.0f |]))
    let corpseDiscoveredDto = stepDiscovered.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    let p2Discovered = stepDiscovered.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(corpseDiscoveredDto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpseDiscoveredDto.CheckInRemainingSeconds, 3)
    Assert.Contains(stepDiscovered.Events, fun e -> e.Kind = SimEventKind.CorpseDiscovered && e.ActorId = "patrol-2" && e.TargetId = "corpse-patrol-1")
    Assert.Equal(PatrolPostureKind.Investigating, p2Discovered.Posture)
    Assert.True(p2Discovered.HasMoveTarget)
    Assert.True(Vec3.distance (Vec3.flattenXZ p2Discovered.MoveTarget) (Vec3.flattenXZ corpseInFrontPos) <= 0.1f)
    Assert.False(p2Discovered.HasKnownThreat)
    Assert.True(stepDiscovered.Snapshot.HasSiteRadioConfirmTimer)
    Assert.Equal(6.0f, stepDiscovered.Snapshot.SiteRadioConfirmRemainingSeconds, 3)
    Assert.Equal(QrfPhaseKind.Dormant, stepDiscovered.Snapshot.QrfPhase)

    // Branch 3a: Witness survives 6.0s -> QrfTriggered emits at 6.0s
    let mutable surviveState = stepDiscovered.State
    for _ in 1 .. 11 do
        let step = Interop.Step surviveState 0.5f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
        Assert.DoesNotContain(step.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
        Assert.Equal(QrfPhaseKind.Dormant, step.Snapshot.QrfPhase)
        surviveState <- step.State
    let qrfConfirmStep = Interop.Step surviveState 0.5f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.Contains(qrfConfirmStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Equal(QrfPhaseKind.Countdown, qrfConfirmStep.Snapshot.QrfPhase)
    Assert.False(qrfConfirmStep.Snapshot.HasSiteRadioConfirmTimer)

    // Branch 3b: Eliminating all living alerted witnesses within the 6.0s window cancels the radio call and keeps QrfWaveState = Dormant
    let step2sIntoRadio = Interop.Step stepDiscovered.State 2.0f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.True(step2sIntoRadio.Snapshot.HasSiteRadioConfirmTimer)
    Assert.Equal(4.0f, step2sIntoRadio.Snapshot.SiteRadioConfirmRemainingSeconds, 2)
    let killWitnessStep =
        Interop.Step
            step2sIntoRadio.State
            0.6f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-2") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-2" true 30.0f |]))
    Assert.False(killWitnessStep.Snapshot.HasSiteRadioConfirmTimer)
    Assert.Equal(0.0f, killWitnessStep.Snapshot.SiteRadioConfirmRemainingSeconds, 3)
    Assert.Equal(QrfPhaseKind.Dormant, killWitnessStep.Snapshot.QrfPhase)

    let afterWindowStep = Interop.Step killWitnessStep.State 5.0f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.DoesNotContain(afterWindowStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Equal(QrfPhaseKind.Dormant, afterWindowStep.Snapshot.QrfPhase)

[<Fact>]
let ``Undiscovered_corpses_use_0_25x_ground_concealment_range_in_core_and_SpatialSensorService`` () =
    let forwardZ = Vec3.create 0.0f 0.0f 1.0f
    let s2Loadout =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasFsDagger = true }

    // 1. Core SimulationCorpseAlert: clear night (effectiveSightRange = 28.0m -> 0.25x = 7.0m forward, 3.85m peripheral)
    //    At 10.0m forward (> 7.0m), sentry does NOT spot corpse. At 6.0m forward (<= 7.0m), sentry spots corpse.
    //    At 5.0m peripheral (60 deg, > 3.85m), sentry does NOT spot corpse. At 3.5m peripheral (<= 3.85m), sentry spots corpse.
    let state10m0 =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 40.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 10.0f, forwardZ, false
              "patrol-2", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            true
    let killed10m =
        Interop.Step
            state10m0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 30.0f |]))

    let stepAt10m =
        Interop.Step
            killed10m.State
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 10.0f |]))
    Assert.False((stepAt10m.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")).IsCorpseDiscovered)
    Assert.Equal(PatrolPostureKind.Patrolling, (stepAt10m.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).Posture)

    let stateAt6m =
        { stepAt10m.State with
            LootNodes =
                stepAt10m.State.LootNodes
                |> Map.change (NodeId "corpse-patrol-1") (Option.map (fun n -> { n with Position = Vec3.create 0.0f 0.0f 6.0f })) }
    let stepAt6m =
        Interop.Step
            stateAt6m
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 6.0f |]))
    Assert.True((stepAt6m.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")).IsCorpseDiscovered)
    Assert.Contains(stepAt6m.Events, fun e -> e.Kind = SimEventKind.CorpseDiscovered && e.ActorId = "patrol-2")

    // Peripheral 60 deg (sin 60 = 0.866, cos 60 = 0.5): 5.0m (> 3.85m) stays undiscovered, 3.5m (<= 3.85m) discovers
    let periphBase =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 40.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 0, 0 ]
            [ "patrol-1", Vec3.create 4.330f 0.0f 2.5f, forwardZ, false
              "patrol-2", Vec3.create 0.0f 0.0f 0.0f, forwardZ, false ]
            false
    let periphKill =
        Interop.Step
            periphBase
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 40.0f |]))
    let periph5m =
        Interop.Step
            periphKill.State
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 5.0f |]))
    Assert.False((periph5m.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")).IsCorpseDiscovered)

    let statePeriph35 =
        { periph5m.State with
            LootNodes =
                periph5m.State.LootNodes
                |> Map.change (NodeId "corpse-patrol-1") (Option.map (fun n -> { n with Position = Vec3.create 3.031f 0.0f 1.75f })) }
    let periph35m =
        Interop.Step
            statePeriph35
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 3.5f |]))
    Assert.True((periph35m.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")).IsCorpseDiscovered)

    // 2. Reflection against StayBehind.dll SpatialSensorService.SelectUndiscoveredCorpseSightlinePairs
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCorpseConcealmentTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let selectCorpsePairs = sensorType.GetMethod("SelectUndiscoveredCorpseSightlinePairs", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(selectCorpsePairs)

        let snap0 = Interop.ToSnapshot stateAt6m
        let patrol0 = { snap0.Patrol.[0] with Id = "patrol-2"; Hp = 60; Posture = PatrolPostureKind.Patrolling; Position = Vec3.zero }
        let corpse6m : LootNodeSnapshotDto =
            { Id = "corpse-6m"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 0.0f 0.0f 6.0f
              Label = "Corpse (6m)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }
        let corpse10m : LootNodeSnapshotDto =
            { corpse6m with
                Id = "corpse-10m"
                Position = Vec3.create 0.0f 0.0f 10.0f
                Label = "Corpse (10m)" }

        let checkSnap =
            SimulationSnapshotDto(
                snap0.ElapsedSeconds,
                snap0.Soldiers,
                [| patrol0 |],
                false,
                MissionOutcomeKind.InProgress,
                snap0.PatrolRetreatExit,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                snap0.Drone,
                WeatherCondition.Clear,
                28.0f,
                SquadRoe.WeaponsTight,
                PatrolGoalKind.Bivouac,
                false,
                Vec3.zero,
                PatrolFallbackState.NotTriggered,
                false,
                [| corpse6m; corpse10m |],
                Array.empty)

        let pairs = selectCorpsePairs.Invoke(null, [| box checkSnap |]) :?> Array
        Assert.Equal(1, pairs.Length)
        let pairObj = pairs.GetValue(0)
        let selectedCorpse = pairObj.GetType().GetProperty("CorpseNode").GetValue(pairObj) :?> LootNodeSnapshotDto
        Assert.Equal("corpse-6m", selectedCorpse.Id)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Silent_kill_corpses_have_no_checkin_timer_and_never_emit_CheckInMissed`` () =
    let forwardZ = Vec3.create 0.0f 0.0f 1.0f
    let s2Loadout =
        { Loadout.emptyLoadout with
            PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
            HasFsDagger = true }
    let s1Suppressed = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }

    let base0 =
        makeCovertState
            [ "soldier-2", Vec3.create -14.0f 0.0f 14.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10, 0, 0
              "soldier-1", Vec3.create 14.0f 0.0f 14.0f, s1Suppressed, ActiveWeaponSlot.Primary, 30, 0, 0, 0 ]
            [ "patrol-1", Vec3.create -14.0f 0.0f -16.0f, forwardZ, false
              "patrol-2", Vec3.create 16.0f 0.0f -16.0f, forwardZ, false ]
            true
    let killed =
        Interop.Step
            base0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 30.0f |]))

    let corpseNode = killed.State.LootNodes.[NodeId "corpse-patrol-1"]
    Assert.Equal(None, corpseNode.CheckInRemainingSeconds)
    Assert.False(corpseNode.IsCorpseDiscovered)

    // Step 60.0s (120 x 0.5s) with no sentry within 0.25x cone LOS: zero CheckInMissed, patrol-2 unalerted at post, QRF Dormant
    let mutable curState = killed.State
    for _ in 1 .. 120 do
        let step = Interop.Step curState 0.5f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
        Assert.DoesNotContain(step.Events, fun e -> e.Kind = SimEventKind.CheckInMissed)
        Assert.Equal(QrfPhaseKind.Dormant, step.Snapshot.QrfPhase)
        curState <- step.State

    let p2After = curState.Patrol.[ActorId "patrol-2"]
    Assert.Equal(Patrolling, p2After.Posture)
    Assert.Equal(0.0f, p2After.Awareness, 4)
    Assert.Equal(None, curState.LootNodes.[NodeId "corpse-patrol-1"].CheckInRemainingSeconds)

[<Fact>]
let ``BeginRaid_seeds_mixed_patrol_armour_and_Interop_projects_Investigating_armour_and_corpse_timers`` () =
    // 1. Operation.beginRaid (Farmstead Bivouac & RoadsideRelay) seeds mixed IsArmoured = false lookouts/warmers and IsArmoured = true regulars
    let opFarm = Operation.createNewWithSeed 42u
    let farmRaid = Operation.beginRaid opFarm
    let farmSnap = Interop.ToSnapshot farmRaid
    Assert.Contains(farmSnap.Patrol, fun p -> not p.IsQrfMember && not p.IsArmoured)
    Assert.Contains(farmSnap.Patrol, fun p -> not p.IsQrfMember && p.IsArmoured)

    let opRelay = { opFarm with TargetSite = RoadsideRelay; ParishAlert = 50 }
    let relayRaid = Operation.beginRaid opRelay
    let relaySnap = Interop.ToSnapshot relayRaid
    Assert.Contains(relaySnap.Patrol, fun p -> not p.IsQrfMember && not p.IsArmoured)
    Assert.Contains(relaySnap.Patrol, fun p -> not p.IsQrfMember && p.IsArmoured)

    // 2. Operation.beginRaidWithMap also seeds mixed patrol armour, and spawned QRF wave members all have IsArmoured = true
    let mapDef : RaidMapDefinition =
        { SiteId = "farmstead"
          Bounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
          BaseEntrance = { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.0f; IsWoodland = true }
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -2.0f 0.0f 20.0f }
              { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 2.0f 0.0f 20.0f } ]
          BivouacPatrolSpawns =
            [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create -2.0f 0.0f -18.0f; Waypoints = [ Vec3.create -2.0f 0.0f -18.0f ] }
              { Id = ActorId "patrol-2"; SpawnPosition = Vec3.create 2.0f 0.0f -18.0f; Waypoints = [ Vec3.create 2.0f 0.0f -18.0f ] }
              { Id = ActorId "patrol-4"; SpawnPosition = Vec3.create -10.0f 0.0f -14.0f; Waypoints = [ Vec3.create -10.0f 0.0f -14.0f; Vec3.create -6.0f 0.0f -14.0f ] }
              { Id = ActorId "patrol-5"; SpawnPosition = Vec3.create 10.0f 0.0f -14.0f; Waypoints = [ Vec3.create 10.0f 0.0f -14.0f; Vec3.create 6.0f 0.0f -14.0f ] } ]
          SweepPatrolSpawns = []
          ReinforcementSpawns = []
          CampfirePosition = Some(Vec3.create 0.0f 0.0f -19.0f)
          QrfEntryAnchors = [ Vec3.create 0.0f 0.0f -26.0f ]
          GarrisonQrfAnchor = None
          RetreatExits = [ Vec3.create 0.0f 0.0f -26.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures = Map.empty }
    let mapRaid = Operation.beginRaidWithMap opFarm mapDef
    let mapSnap = Interop.ToSnapshot mapRaid
    Assert.Contains(mapSnap.Patrol, fun p -> p.Id = "patrol-1" && not p.IsArmoured)
    Assert.Contains(mapSnap.Patrol, fun p -> not p.IsQrfMember && p.IsArmoured)

    // Spawn QRF wave and verify all QRF members have IsArmoured = true in state and PatrolMemberSnapshotDto
    let countdownState =
        { mapRaid with
            QrfRemainingSeconds = Some 0.1f
            QrfWaveState = Countdown 0.1f }
    let waveStep = Interop.Step countdownState 0.2f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    let qrfMembers = waveStep.Snapshot.Patrol |> Array.filter (fun p -> p.IsQrfMember)
    Assert.NotEmpty(qrfMembers)
    Assert.All(qrfMembers, fun m -> Assert.True(m.IsArmoured, $"QRF member {m.Id} must have IsArmoured = true"))

    // 3. Interop projects Investigating, IsCorpseDiscovered, CheckInRemainingSeconds, SiteRadioConfirmRemainingSeconds, and AcousticTier
    let forwardZ = Vec3.create 0.0f 0.0f 1.0f
    let s1Suppressed = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed556 }
    let s2Subsonic = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr; HasFsDagger = true }
    let s4Loud = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
    let tierState0 =
        makeCovertState
            [ "soldier-1", Vec3.create -10.0f 0.0f 10.0f, s1Suppressed, ActiveWeaponSlot.Primary, 30, 0, 0, 0
              "soldier-2", Vec3.create 0.0f 0.0f 10.0f, s2Subsonic, ActiveWeaponSlot.Primary, 0, 10, 0, 0
              "soldier-3", Vec3.create 10.0f 0.0f 10.0f, s2Subsonic, ActiveWeaponSlot.DaggerFs, 0, 0, 0, 0
              "soldier-4", Vec3.create 20.0f 0.0f 10.0f, s4Loud, ActiveWeaponSlot.Primary, 30, 0, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f -10.0f, forwardZ, false
              "patrol-2", Vec3.create -10.0f 0.0f 0.0f, forwardZ, true
              "patrol-3", Vec3.create 10.0f 0.0f 8.5f, forwardZ, false
              "patrol-4", Vec3.create 20.0f 0.0f 0.0f, forwardZ, true ]
            true

    let stepTiers =
        Interop.Step
            tierState0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1")
               PlayerCommandDto.Attack("soldier-1", "patrol-2")
               PlayerCommandDto.Attack("soldier-3", "patrol-3")
               PlayerCommandDto.Attack("soldier-4", "patrol-4") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-2" "patrol-1" true 20.0f
                   makeSightline "soldier-1" "patrol-2" true 10.0f
                   makeSightline "soldier-3" "patrol-3" true 1.5f
                   makeSightline "soldier-4" "patrol-4" true 10.0f |]))

    let shotByActor (actorId: string) =
        stepTiers.Events |> Array.find (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = actorId)

    Assert.Equal(AcousticTier.SuppressedSupersonic, (shotByActor "soldier-1").AcousticTier)
    Assert.Equal(AcousticTier.SubsonicSilent, (shotByActor "soldier-2").AcousticTier)
    Assert.Equal(AcousticTier.MeleeSilent, (shotByActor "soldier-3").AcousticTier)
    Assert.Equal(AcousticTier.LoudUnsuppressed, (shotByActor "soldier-4").AcousticTier)

    // Check corpse DTO + Investigating + SiteRadioConfirmRemainingSeconds projection
    let corpse1Dto = stepTiers.Snapshot.LootNodes |> Array.find (fun n -> n.Id = "corpse-patrol-1")
    Assert.False(corpse1Dto.IsCorpseDiscovered)
    Assert.Equal(0.0f, corpse1Dto.CheckInRemainingSeconds, 3)

    let discoverState0 =
        makeCovertState
            [ "soldier-2", Vec3.create 0.0f 0.0f 30.0f, s2Subsonic, ActiveWeaponSlot.Primary, 0, 10, 0, 0 ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 6.0f, forwardZ, false
              "patrol-2", Vec3.create 0.0f 0.0f 0.0f, forwardZ, true ]
            true
    let discoverKill =
        Interop.Step
            discoverState0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 24.0f |]))
    let discoverStep =
        Interop.Step
            discoverKill.State
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-2" "corpse-patrol-1" true 6.0f |]))
    let p2Dto = discoverStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(p2Dto.IsArmoured)
    Assert.Equal(PatrolPostureKind.Investigating, p2Dto.Posture)
    Assert.True(discoverStep.Snapshot.HasSiteRadioConfirmTimer)
    Assert.Equal(6.0f, discoverStep.Snapshot.SiteRadioConfirmRemainingSeconds, 3)

