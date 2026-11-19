module StayBehind.Core.Tests.SuppressionAndPinningTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindSuppressionPinningTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

[<Fact>]
let ``Sustained_fire_builds_cover_mitigated_suppression_degrades_aim_and_speed_and_pins_patrol_and_Qrf_AI_without_breaking_single_shot_return_fire`` () =
    // AC-1a: Single rifle shot builds cover-mitigated suppression in 0.10..0.30 (< 0.35),
    // without altering WeaponCooldown or consuming DeterministicRng.
    let singleShotCfg (patrolPos: Vec3) : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 10
          Seed = 77u
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 6.0f } |]
          Patrol = [| { Id = "patrol-1"; Position = patrolPos } |] }

    let shooterPos = Vec3.create 0.0f 0.0f 6.0f
    let targetPos = Vec3.create 0.0f 0.0f -6.0f
    let coverNormalTowardShooter = Vec3.create 0.0f 0.0f 1.0f

    let makeSingleShotSensors (coverGrade: CoverGrade) =
        let adj =
            if coverGrade = CoverGrade.None then
                Array.empty
            else
                [| { ActorId = "patrol-1"; Grade = coverGrade; Normal = coverNormalTowardShooter } |]
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = coverGrade
                 Distance = 12.0f } |],
            adj)

    let openInit = Interop.CreateCombatScenario(singleShotCfg targetPos)
    let partialInit = Interop.CreateCombatScenario(singleShotCfg targetPos)
    let highInit = Interop.CreateCombatScenario(singleShotCfg targetPos)

    let openStep = Interop.Step openInit 0.2f Array.empty (makeSingleShotSensors CoverGrade.None)
    let partialStep = Interop.Step partialInit 0.2f Array.empty (makeSingleShotSensors CoverGrade.Partial)
    let highStep = Interop.Step highInit 0.2f Array.empty (makeSingleShotSensors CoverGrade.High)

    let openShot = Assert.Single(openStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))
    Assert.Equal("soldier-1", openShot.ActorId)

    let pOpen = openStep.Snapshot.Patrol.[0]
    let pPartial = partialStep.Snapshot.Patrol.[0]
    let pHigh = highStep.Snapshot.Patrol.[0]
    let sOpen = openStep.Snapshot.Soldiers.[0]

    Assert.Equal(0.75f, sOpen.WeaponCooldown, 4)
    Assert.InRange(pOpen.Suppression, 0.10f, 0.30f)
    Assert.InRange(pPartial.Suppression, 0.10f, 0.30f)
    Assert.InRange(pHigh.Suppression, 0.10f, 0.30f)
    Assert.True(pOpen.Suppression < Suppression.SuppressedThreshold)
    Assert.True(pPartial.Suppression < pOpen.Suppression, $"Expected partial cover ({pPartial.Suppression}) < open ({pOpen.Suppression})")
    Assert.True(pHigh.Suppression < pPartial.Suppression, $"Expected high cover ({pHigh.Suppression}) < partial ({pPartial.Suppression})")
    Assert.False(pOpen.IsPinned)

    // DeterministicRng only advances by the single Combat.resolveShot roll (no RNG consumed by Suppression.fs)
    let _, expectedRng =
        Combat.resolveShotWithAccuracyForStance
            shooterPos
            targetPos
            None
            CoverGrade.None
            SoldierStance.Standing
            12.0f
            22.0f
            1.0f
            openInit.Rng
    Assert.Equal(expectedRng, openStep.State.Rng)

    // Unsuppressed patrol can still return fire immediately on a single-shot exchange
    let returnFireSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f } |])
    let mutualStep = Interop.Step openInit 0.2f Array.empty returnFireSensors
    Assert.Contains(mutualStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-1")

    // AC-1b: Sustained squad fire (3+ shots) suppresses & pins target + nearby allies within 4.5m,
    // while leaving distant units (> 4.5m) unsuppressed; decay is faster in cover than in the open.
    let groupCfg : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.4f
          WeaponDamage = 5
          Seed = 101u
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -1.5f 0.0f 8.0f }
               { Id = "soldier-2"; Position = Vec3.create -0.5f 0.0f 8.0f }
               { Id = "soldier-3"; Position = Vec3.create 0.5f 0.0f 8.0f }
               { Id = "soldier-4"; Position = Vec3.create 1.5f 0.0f 8.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -4.0f }
               { Id = "patrol-2"; Position = Vec3.create 2.0f 0.0f -4.0f }
               { Id = "patrol-3"; Position = Vec3.create 10.0f 0.0f -4.0f } |] }

    let groupSensors =
        SensorSnapshotDto(
            Array.empty,
            [| for s in groupCfg.Soldiers do
                   yield
                       { ObserverId = s.Id
                         TargetId = "patrol-1"
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = Vec3.distance s.Position (Vec3.create 0.0f 0.0f -4.0f) } |])

    let mutable groupState = Interop.CreateCombatScenario groupCfg
    let volley1 = Interop.Step groupState 0.2f Array.empty groupSensors
    groupState <- volley1.State
    let p1After1 = volley1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2After1 = volley1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3After1 = volley1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    Assert.True(p1After1.Suppression >= Suppression.PinnedThreshold, $"Expected patrol-1 pinned after 4-shot volley, got {p1After1.Suppression}")
    Assert.True(p1After1.IsPinned)
    Assert.True(p2After1.Suppression >= Suppression.SuppressedThreshold, $"Expected nearby patrol-2 suppressed (2m <= 4.5m), got {p2After1.Suppression}")
    Assert.Equal(0.0f, p3After1.Suppression, 4)

    let volley2 = Interop.Step groupState 0.5f Array.empty groupSensors
    let p2After2 = volley2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(p2After2.Suppression >= Suppression.PinnedThreshold, $"Expected nearby patrol-2 pinned after sustained fire, got {p2After2.Suppression}")
    Assert.True(p2After2.IsPinned)

    // Decay comparison: in cover (0.26/s) decays faster than in open (0.18/s)
    let holdSensorsOpen = SensorSnapshotDto(Array.empty, Array.empty)
    let holdSensorsCover =
        SensorSnapshotDto(
            Array.empty,
            Array.empty,
            [| { ActorId = "patrol-1"; Grade = CoverGrade.Partial; Normal = coverNormalTowardShooter } |])
    let seededForDecay =
        { volley2.State with
            Roe = SquadRoe.WeaponsHold
            Patrol =
                volley2.State.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Suppression = 0.80f })) }
    let decayOpen = Interop.Step seededForDecay 1.0f Array.empty holdSensorsOpen
    let decayCover = Interop.Step seededForDecay 1.0f Array.empty holdSensorsCover
    let p1DecayOpen = decayOpen.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p1DecayCover = decayCover.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(0.80f - Suppression.DecayPerSecondOpen, p1DecayOpen.Suppression, 3)
    Assert.Equal(0.80f - Suppression.DecayPerSecondInCover, p1DecayCover.Suppression, 3)
    Assert.True(p1DecayCover.Suppression < p1DecayOpen.Suppression)

    // AC-2: Suppressed patrol/QRF suffer aim & speed penalties; pinned patrol/QRF drop to Kneeling,
    // halt offensive MoveTarget advances (unless seeking nearby cover), and cease fire until < 0.70.
    Assert.Equal(1.0f, Suppression.accuracyMultiplier 0.20f, 4)
    Assert.Equal(1.0f, Suppression.moveSpeedMultiplier 0.20f, 4)
    Assert.True(Suppression.accuracyMultiplier 0.50f < 1.0f)
    Assert.True(Suppression.moveSpeedMultiplier 0.50f < 1.0f)
    Assert.Equal(0.45f, Suppression.accuracyMultiplier 1.0f, 4)
    Assert.Equal(0.65f, Suppression.moveSpeedMultiplier 1.0f, 4)

    let qrfBase =
        { (Interop.CreateCombatScenario
            { BaseMoveSpeed = 4.0f
              ArrivalRadius = 0.25f
              MaxSightRange = 28.0f
              WeaponRange = 12.0f
              WeaponCooldownSeconds = 0.5f
              WeaponDamage = 10
              Seed = 303u
              Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 15.0f } |]
              Patrol = [| { Id = "patrol-qrf-w1-1"; Position = Vec3.create 0.0f 0.0f -15.0f } |] }) with
            Roe = SquadRoe.WeaponsHold }
    let qrfSuppressed =
        { qrfBase with
            Patrol =
                qrfBase.Patrol
                |> Map.change (ActorId "patrol-qrf-w1-1") (Option.map (fun p ->
                    { p with
                        IsQrfMember = true
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some(Vec3.create 0.0f 0.0f 15.0f)
                        Suppression = 0.50f })) }
    let qrfUnsuppressed =
        { qrfSuppressed with
            Patrol =
                qrfSuppressed.Patrol
                |> Map.change (ActorId "patrol-qrf-w1-1") (Option.map (fun p -> { p with Suppression = 0.0f })) }

    let qrfMoveSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-qrf-w1-1"; Steer = Vec3.create 0.0f 0.0f 1.0f } |],
            [| { ObserverId = "patrol-qrf-w1-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 30.0f } |])

    let qrfStepNormal = Interop.Step qrfUnsuppressed 0.5f Array.empty qrfMoveSensors
    let qrfStepSupp = Interop.Step qrfSuppressed 0.5f Array.empty qrfMoveSensors
    let qPosNormal = qrfStepNormal.Snapshot.Patrol.[0].Position.Z - (-15.0f)
    let qPosSupp = qrfStepSupp.Snapshot.Patrol.[0].Position.Z - (-15.0f)
    Assert.True(qPosSupp < qPosNormal && qPosSupp > 0.0f, $"Expected suppressed QRF move ({qPosSupp}) < normal ({qPosNormal})")

    // Suppressed patrol hit rate over 40 shots is strictly lower than unsuppressed patrol
    let countPatrolHits (initialSuppression: float32) =
        let burstCfg : CombatScenarioConfigDto =
            { BaseMoveSpeed = 4.5f
              ArrivalRadius = 0.25f
              MaxSightRange = 28.0f
              WeaponRange = 22.0f
              WeaponCooldownSeconds = 0.2f
              WeaponDamage = 1
              Seed = 909u
              Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 10.0f } |]
              Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -4.0f } |] }
        let mutable st = { Interop.CreateCombatScenario burstCfg with Roe = SquadRoe.WeaponsHold }
        let burstSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-1"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 14.0f } |])
        let mutable hits = 0
        for _ in 1..40 do
            st <-
                { st with
                    Soldiers = st.Soldiers |> Map.map (fun _ s -> { s with Hp = 100 })
                    Patrol = st.Patrol |> Map.map (fun _ p -> { p with Suppression = initialSuppression }) }
            let r = Interop.Step st 0.25f Array.empty burstSensors
            st <- r.State
            for ev in r.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "patrol-1" && ev.Hit then
                    hits <- hits + 1
        hits
    let normalPatrolHits = countPatrolHits 0.0f
    let suppPatrolHits = countPatrolHits 0.55f
    Assert.True(suppPatrolHits < normalPatrolHits, $"Expected suppressed patrol hits ({suppPatrolHits}) < unsuppressed ({normalPatrolHits})")

    // Pinned QRF without nearby cover halts offensive advance, drops to Kneeling, and cannot fire even in range
    let qrfPinnedInRange =
        { qrfUnsuppressed with
            Patrol =
                qrfUnsuppressed.Patrol
                |> Map.change (ActorId "patrol-qrf-w1-1") (Option.map (fun p ->
                    { p with
                        Position = Vec3.create 0.0f 0.0f 0.0f
                        Suppression = 0.85f })) }
    let qrfInRangeSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-qrf-w1-1"; Steer = Vec3.create 0.0f 0.0f 1.0f } |],
            [| { ObserverId = "patrol-qrf-w1-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |])
    let qrfPinnedStep = Interop.Step qrfPinnedInRange 0.25f Array.empty qrfInRangeSensors
    let qPinnedSnap = qrfPinnedStep.Snapshot.Patrol.[0]
    Assert.True(qPinnedSnap.IsPinned)
    Assert.Equal(SoldierStance.Kneeling, qPinnedSnap.Stance)
    Assert.False(qPinnedSnap.HasMoveTarget)
    Assert.Equal(0.0f, qPinnedSnap.Position.Z, 4)
    Assert.Empty(qrfPinnedStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Pinned patrol seeking nearby cover CAN move to aligned NearbyCover
    let coverSeekPos = Vec3.create 3.0f 0.0f 0.0f
    let qrfCoverSeekSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-qrf-w1-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |],
            [| { ObserverId = "patrol-qrf-w1-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |],
            Array.empty,
            [| { ActorId = "patrol-qrf-w1-1"
                 Position = coverSeekPos
                 Grade = CoverGrade.Partial
                 Normal = coverNormalTowardShooter } |])
    let qrfSeekStep = Interop.Step qrfPinnedInRange 0.25f Array.empty qrfCoverSeekSensors
    let qSeekSnap = qrfSeekStep.Snapshot.Patrol.[0]
    Assert.True(qSeekSnap.HasMoveTarget)
    Assert.Equal(coverSeekPos, qSeekSnap.MoveTarget)
    Assert.True(qSeekSnap.Position.X > 0.0f)
    Assert.Empty(qrfSeekStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Once suppression decays < 0.70, pinned QRF resumes firing
    let qrfRecovered =
        { qrfPinnedInRange with
            Patrol =
                qrfPinnedInRange.Patrol
                |> Map.change (ActorId "patrol-qrf-w1-1") (Option.map (fun p -> { p with Suppression = 0.72f })) }
    let qrfUnpinnedStep = Interop.Step qrfRecovered 0.25f Array.empty qrfInRangeSensors
    Assert.False(qrfUnpinnedStep.Snapshot.Patrol.[0].IsPinned)
    Assert.Contains(qrfUnpinnedStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-qrf-w1-1")

    // Regular tactical patrol (Bivouac/VillageSweep) pinned halts offensive MoveTarget, drops to Kneeling, and ceases fire
    let bivouacPinned =
        { (Interop.CreateSlice1Scenario
            { Interop.DefaultSlice1Config() with
                StartCarryingBergens = false
                DroneOperatorId = ""
                InitialRoe = SquadRoe.WeaponsHold
                PatrolGoal = PatrolGoalKind.Bivouac
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f } |]
                Patrol =
                    [| { Id = "patrol-4"
                         Position = Vec3.create 0.0f 0.0f -6.0f
                         Waypoints = [| Vec3.create 0.0f 0.0f 4.0f; Vec3.create 0.0f 0.0f -6.0f |] } |] }) with
            Patrol =
                Map.ofList
                    [ ActorId "patrol-4",
                      { Id = ActorId "patrol-4"
                        Position = Vec3.create 0.0f 0.0f -6.0f
                        Hp = 60
                        IsSpotted = true
                        Cover = None
                        Posture = Engaging
                        Waypoints = [ Vec3.create 0.0f 0.0f 4.0f; Vec3.create 0.0f 0.0f -6.0f ]
                        CurrentWaypointIndex = 0
                        WeaponCooldown = 0.0f
                        Facing = Vec3.create 0.0f 0.0f 1.0f
                        Stance = SoldierStance.Standing
                        RestStance = SoldierStance.Standing
                        IsCampfireWarmer = false
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = Some(Vec3.create 0.0f 0.0f 12.0f)
                        Awareness = 1.0f
                        ShockRemainingSeconds = 0.0f
                        ShockFlinchRemainingSeconds = 0.0f
                        KnownThreatPosition = Some(Vec3.create 0.0f 0.0f 12.0f)
                        FallbackTarget = None
                        IsQrfMember = false
                        Suppression = 0.85f
                        IsArmoured = false
                        PostAnchor = Vec3.create 0.0f 0.0f -6.0f
                        InvestigateTarget = None
                        AlarmPhase = NoAlarm } ] }
    let bivouacSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-4"; Steer = Vec3.create 0.0f 0.0f 1.0f } |],
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 18.0f } |])
    let bivouacStep = Interop.Step bivouacPinned 0.25f Array.empty bivouacSensors
    let p4Pinned = bivouacStep.Snapshot.Patrol.[0]
    Assert.True(p4Pinned.IsPinned)
    Assert.Equal(SoldierStance.Kneeling, p4Pinned.Stance)
    Assert.False(p4Pinned.HasMoveTarget)
    Assert.Equal(-6.0f, p4Pinned.Position.Z, 4)
    Assert.Empty(bivouacStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // AC-3: Pinned player soldier cancels Searching / RiggingRelay, clears IsSprinting, reflects accuracy/speed penalties,
    // while MoveTo and Extract still steer the soldier out of the kill zone.
    let baseSlice1 = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    let relayNodeId = Logistics.CommsRelayNodeId
    let relayNode : LootNode =
        { Id = relayNodeId
          Kind = LootNodeKind.CommsRelay
          Position = Vec3.create 0.0f 0.0f 0.0f
          Label = "Comms Relay"
          Contents = []
          SearchDurationSeconds = 4.0f
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }
    let pinnedInteractingState =
        { baseSlice1 with
            LootNodes = Map.add relayNodeId relayNode baseSlice1.LootNodes
            StagedDemolitionParts = 1
            StagedRelayCodes = 1
            AllowOpenExtraction = true
            BaseEntrance = Some { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 3.0f; IsWoodland = true }
            Soldiers =
                baseSlice1.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 0.0f 0.0f 0.0f
                        IsSprinting = true
                        ActiveOrder = Interact relayNodeId
                        ActiveInteraction = Some(RiggingRelay(relayNodeId, 2.5f, 4.0f))
                        Suppression = 0.85f }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 0.0f 0.0f 0.0f
                        IsSprinting = true
                        ActiveOrder = Interact(NodeId "crate-1")
                        ActiveInteraction = Some(Searching(NodeId "crate-1", 1.5f, 2.5f))
                        Suppression = 0.85f })) }

    let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)
    let cancelStep = Interop.Step pinnedInteractingState 0.1f Array.empty emptySensors
    let s1Canceled = cancelStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Canceled = cancelStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.True(s1Canceled.IsPinned)
    Assert.False(s1Canceled.IsRigging)
    Assert.False(s1Canceled.IsSprinting)
    Assert.True(s1Canceled.AccuracyMultiplier < 1.0f)
    Assert.True(s2Canceled.IsPinned)
    Assert.False(s2Canceled.IsSearching)
    Assert.False(s2Canceled.IsSprinting)

    // Pinned soldier still obeys MoveTo and Extract at reduced speed without sprinting
    let moveOrder =
        [| PlayerCommandDto.Move("soldier-1", Vec3.create 0.0f 0.0f 10.0f)
           PlayerCommandDto.SetSprint("soldier-1", true) |]
    let moveSensors =
        SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f } |], Array.empty)
    let pinnedMoveStep = Interop.Step cancelStep.State 0.5f moveOrder moveSensors
    let s1Moved = pinnedMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.MoveTo, s1Moved.OrderKind)
    Assert.False(s1Moved.IsSprinting)
    Assert.True(s1Moved.Position.Z > 0.0f && s1Moved.Position.Z < baseSlice1.BaseMoveSpeed * 0.5f)

    let extractOrder = [| PlayerCommandDto.Extract("soldier-1") |]
    let pinnedExtractStep = Interop.Step pinnedMoveStep.State 0.5f extractOrder moveSensors
    let s1Extract = pinnedExtractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Extract, s1Extract.OrderKind)
    Assert.False(s1Extract.IsSprinting)
    Assert.True(s1Extract.Position.Z > s1Moved.Position.Z)

[<Fact>]
let ``TacticalHud_and_ActorPresenter_surface_SUPP_and_PINNED_indicators`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let scriptsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts")

    // AC-4: PlayerCommandKind is widened to 16 cases, Core stays Godot-free, and all .fs / .cs files < 750 lines
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.TopDirectoryOnly) do
        let lineCount = File.ReadAllLines(fsFile).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lineCount}")
        let text = File.ReadAllText(fsFile)
        Assert.DoesNotContain("open Godot", text, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("GodotSharp", text, StringComparison.OrdinalIgnoreCase)

    for csFile in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories) do
        let lineCount = File.ReadAllLines(csFile).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetRelativePath(scriptsDir, csFile)} < 750 lines, found {lineCount}")

    withStayBehindAssembly (fun _ asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static

        let formatPatrolSuffix = actorType.GetMethod("FormatPatrolStatusSuffix", publicStatic)
        let formatSoldierSuffix = actorType.GetMethod("FormatSoldierStatusSuffix", publicStatic)
        let formatHudRow = hudType.GetMethod("FormatSquadRosterRowText", publicStatic)
        let formatHudSelected = hudType.GetMethod("FormatSelectedSoldierHeaderText", publicStatic)
        let formatHudPatrol = hudType.GetMethod("FormatPatrolStatusText", publicStatic)

        Assert.NotNull(formatPatrolSuffix)
        Assert.NotNull(formatSoldierSuffix)
        Assert.NotNull(formatHudRow)
        Assert.NotNull(formatHudSelected)
        Assert.NotNull(formatHudPatrol)

        let baseSnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let sClean = { baseSnap.Soldiers.[0] with Suppression = 0.20f; IsPinned = false }
        let sSupp = { baseSnap.Soldiers.[0] with Suppression = 0.45f; IsPinned = false }
        let sPinned = { baseSnap.Soldiers.[0] with Suppression = 0.80f; IsPinned = true }

        let pClean = { baseSnap.Patrol.[0] with Posture = PatrolPostureKind.Engaging; Suppression = 0.20f; IsPinned = false }
        let pSupp = { baseSnap.Patrol.[0] with Posture = PatrolPostureKind.Engaging; Suppression = 0.45f; IsPinned = false }
        let pPinned = { baseSnap.Patrol.[0] with Posture = PatrolPostureKind.Engaging; Suppression = 0.80f; IsPinned = true }

        // ActorPresenter 3D suffixes
        let sCleanLabel = formatSoldierSuffix.Invoke(null, [| box sClean |]) :?> string
        let sSuppLabel = formatSoldierSuffix.Invoke(null, [| box sSupp |]) :?> string
        let sPinnedLabel = formatSoldierSuffix.Invoke(null, [| box sPinned |]) :?> string
        Assert.DoesNotContain("[SUPP]", sCleanLabel)
        Assert.DoesNotContain("[PINNED]", sCleanLabel)
        Assert.Contains("[SUPP]", sSuppLabel)
        Assert.Contains("[PINNED]", sPinnedLabel)
        Assert.DoesNotContain("[SUPP]", sPinnedLabel)

        let pCleanLabel = formatPatrolSuffix.Invoke(null, [| box pClean |]) :?> string
        let pSuppLabel = formatPatrolSuffix.Invoke(null, [| box pSupp |]) :?> string
        let pPinnedLabel = formatPatrolSuffix.Invoke(null, [| box pPinned |]) :?> string
        Assert.DoesNotContain("[SUPP]", pCleanLabel)
        Assert.DoesNotContain("[PINNED]", pCleanLabel)
        Assert.Contains("[SUPP]", pSuppLabel)
        Assert.Contains("[PINNED]", pPinnedLabel)
        Assert.DoesNotContain("[SUPP]", pPinnedLabel)

        // TacticalHud roster row & selected card
        let rowClean = formatHudRow.Invoke(null, [| box sClean; box true; box "" |]) :?> string
        let rowSupp = formatHudRow.Invoke(null, [| box sSupp; box true; box "" |]) :?> string
        let rowPinned = formatHudRow.Invoke(null, [| box sPinned; box true; box "" |]) :?> string
        Assert.DoesNotContain("[SUPP]", rowClean)
        Assert.Contains("[SUPP]", rowSupp)
        Assert.Contains("[PINNED]", rowPinned)

        let selClean = formatHudSelected.Invoke(null, [| box sClean |]) :?> string
        let selSupp = formatHudSelected.Invoke(null, [| box sSupp |]) :?> string
        let selPinned = formatHudSelected.Invoke(null, [| box sPinned |]) :?> string
        Assert.DoesNotContain("[SUPP]", selClean)
        Assert.Contains("[SUPP]", selSupp)
        Assert.Contains("[PINNED]", selPinned))
