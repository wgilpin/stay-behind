module StayBehind.Core.Tests.SmokeSightlineTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private sid (s: string) = ActorId s

let private losSample (d: float32) : SightlineSample =
    { HasLineOfSight = true
      TargetCover = CoverGrade.None
      Distance = d }

let private scenario (soldiers: (string * Vec3) list) (patrol: (string * Vec3) list) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Soldiers = soldiers |> List.map (fun (id, p) -> ({ Id = id; Position = p } : SoldierSpawnDto)) |> List.toArray
            Patrol =
                patrol
                |> List.map (fun (id, p) -> ({ Id = id; Position = p; Waypoints = [| p |] } : PatrolAiSpawnDto))
                |> List.toArray }
    Interop.CreateSlice1Scenario cfg

let private withSmoke (count: int) (state: SimulationState) : SimulationState =
    { state with
        Soldiers =
            state.Soldiers
            |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with SmokeGrenades = count } }) }

let private liveCloud (id: int) (center: Vec3) : ActiveSmokeCloud =
    { Id = id
      ThrowerId = sid "soldier-1"
      Center = center
      Radius = 5.5f
      FuseRemainingSeconds = 0.0f
      RemainingSeconds = 14.0f
      TotalSeconds = 14.0f }

let private sensorsOf (pairs: ((string * string) * SightlineSample) list) : SensorSnapshot =
    { NavSteer = Map.empty
      Sightlines = pairs |> List.map (fun ((a, b), s) -> (sid a, sid b), s) |> Map.ofList
      AdjacentCover = Map.empty
      NearbyCover = Map.empty }

let private smokeCmd (actor: string) (target: Vec3) = PlayerCommandDto.UseKitItemAt(actor, "smoke", target)

[<Fact>]
let ``UseKitItemAt_smoke_throws_within_16m_spawns_5_5m_cloud_after_fuse_and_dissipates_after_14s`` () =
    let st0 =
        scenario [ "soldier-1", Vec3.create 0.0f 0.0f 0.0f ] [ "patrol-1", Vec3.create 0.0f 0.0f -40.0f ]
        |> withSmoke 1
    let target = Vec3.create 0.0f 0.0f 10.0f

    let thrown = Interop.Step st0 0.5f [| smokeCmd "soldier-1" target |] emptySensors
    Assert.Contains(thrown.Events, fun e -> e.Kind = SimEventKind.SmokeThrown && e.ActorId = "soldier-1")
    let s1 = thrown.State.Soldiers.[sid "soldier-1"]
    Assert.Equal(Hold, s1.ActiveOrder)
    Assert.Equal(0, s1.Loadout.SmokeGrenades)
    Assert.Empty(thrown.Snapshot.SmokeClouds)

    let fused = Interop.Step thrown.State 0.49f Array.empty emptySensors
    Assert.Empty(fused.Snapshot.SmokeClouds)

    let live = Interop.Step fused.State 0.51f Array.empty emptySensors
    let cloud = Assert.Single(live.Snapshot.SmokeClouds)
    Assert.Equal(5.5f, cloud.Radius)
    Assert.Equal(10.0f, cloud.Center.Z)
    Assert.DoesNotContain(live.Events, fun e -> e.Kind = SimEventKind.SmokeDissipated)

    let almost = Interop.Step live.State 13.9f Array.empty emptySensors
    Assert.Single(almost.Snapshot.SmokeClouds) |> ignore

    let gone = Interop.Step almost.State 0.2f Array.empty emptySensors
    Assert.Empty(gone.Snapshot.SmokeClouds)
    Assert.Empty(gone.State.ActiveSmokeClouds)
    Assert.Contains(gone.Events, fun e -> e.Kind = SimEventKind.SmokeDissipated)

[<Fact>]
let ``Smoke_throw_rejects_out_of_range_zero_count_and_dead_and_keeps_16_command_kinds`` () =
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)
    let base0 =
        scenario [ "soldier-1", Vec3.create 0.0f 0.0f 0.0f ] [ "patrol-1", Vec3.create 0.0f 0.0f -40.0f ]
    let assertRejected (state: SimulationState) (target: Vec3) =
        let r = Interop.Step state 0.0f [| smokeCmd "soldier-1" target |] emptySensors
        Assert.Equal(state, r.State)
        Assert.Empty(r.Events)
    assertRejected (withSmoke 0 base0) (Vec3.create 0.0f 0.0f 5.0f)
    assertRejected (withSmoke 1 base0) (Vec3.create 0.0f 0.0f 16.1f)
    let dead =
        withSmoke 1 base0
        |> fun st -> { st with Soldiers = st.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 }) }
    assertRejected dead (Vec3.create 0.0f 0.0f 5.0f)

[<Fact>]
let ``Active_cloud_masks_soldier_patrol_drone_corpse_and_base_exposure_sightlines_until_dissipated`` () =
    let corpse = Logistics.createCorpseLootNodeForMember false (sid "patrol-9") (Vec3.create 10.0f 0.0f 0.0f)
    let st0 =
        scenario
            [ "soldier-1", Vec3.create -10.0f 0.0f 0.0f; "soldier-2", Vec3.create -10.0f 0.0f 8.0f ]
            [ "patrol-1", Vec3.create 10.0f 0.0f 0.0f; "patrol-2", Vec3.create 10.0f 0.0f 8.0f ]
    let st =
        { st0 with
            Drone =
                Some
                    { OperatorId = sid "soldier-2"
                      Position = Vec3.create -10.0f 0.0f 0.0f
                      TargetPosition = Vec3.create -10.0f 0.0f 0.0f
                      Battery = 1.0f
                      FlightMode = DroneFlightMode.HoverLocked }
            LootNodes = Map.add corpse.Id corpse st0.LootNodes
            ActiveSmokeClouds = [ liveCloud 1 (Vec3.create 0.0f 0.0f 0.0f) ] }
    let corpseKey = NodeId.value corpse.Id
    let crossing =
        [ ("patrol-1", "soldier-1")
          ("soldier-1", "patrol-1")
          ("drone", "patrol-1")
          ("patrol-1", corpseKey)
          ("patrol-2", "soldier-2") ]
    let sensors =
        sensorsOf (
            (crossing |> List.map (fun k -> k, losSample 20.0f))
            @ [ ("patrol-2", "soldier-2"), losSample 20.0f ]
        )
    // patrol-1 -> corpse sits on the same side as patrol-1 so move the corpse across the cloud from patrol-1
    let corpseAcross = { corpse with Position = Vec3.create -10.0f 0.0f 0.0f }
    let stAcross = { st with LootNodes = Map.add corpse.Id corpseAcross st.LootNodes }

    let masked = AmbushOrdnance.maskSightlines stAcross sensors
    let los k = masked.Sightlines.[(sid (fst k), sid (snd k))].HasLineOfSight
    Assert.False(los ("patrol-1", "soldier-1"))
    Assert.False(los ("soldier-1", "patrol-1"))
    Assert.False(los ("drone", "patrol-1"))
    Assert.False(los ("patrol-1", corpseKey))
    // alongside pair (z = 8, outside the 5.5m cloud) keeps LOS
    Assert.True(los ("patrol-2", "soldier-2"))

    // Through Simulation.step: crossing pairs never produce BaseExposure LOS / spotting; after dissipation they do.
    let stepMasked, _ = Simulation.step stAcross { DeltaSeconds = 0.1f; Commands = []; Sensors = sensors }
    Assert.True(stepMasked.ActiveSmokeClouds.Length = 1)
    let expired = { stAcross with ActiveSmokeClouds = [ { liveCloud 1 Vec3.zero with RemainingSeconds = 0.05f } ] }
    let stepExpired, evs = Simulation.step expired { DeltaSeconds = 0.1f; Commands = []; Sensors = sensors }
    Assert.Empty(stepExpired.ActiveSmokeClouds)
    Assert.Contains(evs, function SmokeDissipated _ -> true | _ -> false)
    let after = AmbushOrdnance.maskSightlines stepExpired sensors
    Assert.True(after.Sightlines.[(sid "patrol-1", sid "soldier-1")].HasLineOfSight)
    Assert.True(after.Sightlines.[(sid "drone", sid "patrol-1")].HasLineOfSight)
    Assert.True(after.Sightlines.[(sid "patrol-1", sid corpseKey)].HasLineOfSight)

[<Fact>]
let ``Patrol_does_not_spot_soldier_through_smoke`` () =
    let run (clouds: ActiveSmokeCloud list) =
        let st0 =
            scenario [ "soldier-1", Vec3.create 0.0f 0.0f 0.0f ] [ "patrol-1", Vec3.create 0.0f 0.0f 12.0f ]
        let st =
            { st0 with
                Roe = SquadRoe.WeaponsFree
                Patrol = st0.Patrol |> Map.map (fun _ m -> { m with Facing = Vec3.create 0.0f 0.0f -1.0f })
                ActiveSmokeClouds = clouds }
        let sensors =
            sensorsOf [ ("patrol-1", "soldier-1"), losSample 12.0f; ("soldier-1", "patrol-1"), losSample 12.0f ]
        let mutable cur = st
        let mutable shots = 0
        for _ in 1 .. 20 do
            let next, evs = Simulation.step cur { DeltaSeconds = 0.25f; Commands = []; Sensors = sensors }
            shots <- shots + (evs |> List.filter (function ShotFired _ -> true | _ -> false) |> List.length)
            cur <- next
        shots, cur.Patrol.[sid "patrol-1"], cur.Soldiers.[sid "soldier-1"]
    let openShots, _, _ = run []
    Assert.True(openShots > 0, "baseline: shots should be exchanged without smoke")
    let smokedShots, smokedPatrol, smokedSoldier = run [ liveCloud 1 (Vec3.create 0.0f 0.0f 6.0f) ]
    Assert.Equal(0, smokedShots)
    Assert.Equal(0.0f, smokedPatrol.Awareness)
    Assert.False(smokedPatrol.IsSpotted)
    Assert.Equal(100, smokedSoldier.Hp)

[<Fact>]
let ``Smoke_decrement_persists_through_raid_fold`` () =
    let op = Operation.createNew ()
    let raid = Operation.beginRaid op
    let thrower = raid.Soldiers |> Map.toList |> List.find (fun (_, s) -> s.Loadout.SmokeGrenades >= 1) |> fst
    let before = raid.Soldiers.[thrower].Loadout.SmokeGrenades
    let remaining = before - 1
    let step = Interop.Step raid 0.1f [| smokeCmd (ActorId.value thrower) (raid.Soldiers.[thrower].Position) |] emptySensors
    Assert.Equal(remaining, step.State.Soldiers.[thrower].Loadout.SmokeGrenades)
    let ids = step.State.Soldiers |> Map.toList |> List.map fst
    let folded = Operation.resolveRaid op { step.State with Outcome = Victory(ids, []) }
    Assert.Equal(remaining, folded.Roster.[thrower].Loadout.SmokeGrenades)

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "StayBehind.sln not found"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (contextName: string) (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        action repoRoot (loadCtx.LoadFromAssemblyPath(stayBehindDll))
    finally
        loadCtx.Unload()

[<Fact>]
let ``Snapshot_exposes_smoke_clouds_and_SpatialSensorService_drops_pursuit_hold_through_smoke`` () =
    let st0 =
        scenario [ "soldier-1", Vec3.create 0.0f 0.0f 0.0f ]
            [ "patrol-1", Vec3.create 0.0f 0.0f 30.0f; "patrol-2", Vec3.create 30.0f 0.0f 0.0f ]
    let st = { st0 with PatrolGoal = PatrolGoalKind.WaypointPatrol; ActiveSmokeClouds = [ liveCloud 7 (Vec3.create 0.0f 0.0f 15.0f) ] }
    let snap = (Interop.Step st 0.0f Array.empty emptySensors).Snapshot
    let cloud = Assert.Single(snap.SmokeClouds)
    Assert.Equal(7, cloud.Id)
    Assert.Equal(5.5f, cloud.Radius)
    let notYetLive = { st with ActiveSmokeClouds = [ { liveCloud 8 Vec3.zero with FuseRemainingSeconds = 0.5f } ] }
    Assert.Empty((Interop.Step notYetLive 0.0f Array.empty emptySensors).Snapshot.SmokeClouds)

    withStayBehindAssembly "SmokeSensorTest" (fun _ asm ->
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let resolve = sensorType.GetMethod("ResolvePatrolPursuitLos", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolve)
        let soldier = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let patrolOf id = snap.Patrol |> Array.find (fun p -> p.Id = id)
        let holds = Collections.Generic.Dictionary<struct (string * string), float32>()
        holds.[struct ("patrol-1", "soldier-1")] <- 100.0f
        holds.[struct ("patrol-2", "soldier-1")] <- 100.0f
        let call (patrolId: string) =
            resolve.Invoke(null, [| box holds; box snap; box (patrolOf patrolId); box soldier; box false; box 30.0f; box true; box 22.0f |]) :?> bool
        // patrol-1 -> soldier crosses the cloud: hold removed, no LOS granted
        Assert.False(call "patrol-1")
        Assert.False(holds.ContainsKey(struct ("patrol-1", "soldier-1")))
        // patrol-2 -> soldier does not cross: hold kept, LOS granted
        Assert.True(call "patrol-2")
        Assert.True(holds.ContainsKey(struct ("patrol-2", "soldier-1"))))

[<Fact>]
let ``Kit_bar_smoke_button_enters_16m_targeting_and_dispatches_UseKitItemAt`` () =
    let st =
        scenario [ "soldier-1", Vec3.create 0.0f 0.0f 0.0f ] [ "patrol-1", Vec3.create 0.0f 0.0f -40.0f ]
        |> withSmoke 2
    let snap = (Interop.Step st 0.0f Array.empty emptySensors).Snapshot
    withStayBehindAssembly "SmokeKitBarTest" (fun repoRoot asm ->
        let tscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn"))
        let m = Text.RegularExpressions.Regex("""\[node name="KitSmokeButton" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""").Match(tscn)
        Assert.True(m.Success, "Expected KitSmokeButton in TacticalHud.tscn")
        Assert.Contains("mouse_filter = 0", m.Value)
        Assert.DoesNotContain("BoxMesh", tscn)

        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let fmt = hudType.GetMethod("FormatKitSmokeButtonText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.Equal("SMOKE x2", fmt.Invoke(null, [| box snap.Soldiers.[0] |]) :?> string)

        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        Assert.NotNull(cmdType.GetMethod("HandleUseKitSmoke", BindingFlags.Public ||| BindingFlags.Instance))
        let kindType = cmdType.GetNestedType("OrdnanceTargetKind", BindingFlags.Public)
        let smokeKind = Enum.ToObject(kindType, 1)
        Assert.Equal(16.0f, cmdType.GetMethod("ResolveOrdnanceThrowRangeMeters", BindingFlags.Public ||| BindingFlags.Static).Invoke(null, [| smokeKind |]) :?> float32)

        let tryResolve = cmdType.GetMethod("TryResolveOrdnanceThrowCommand", BindingFlags.Public ||| BindingFlags.Static)
        let inRange = Vec3.create 0.0f 0.0f 16.0f
        let okArgs : obj[] = [| smokeKind; box snap; box "soldier-1"; box inRange; null |]
        Assert.True(tryResolve.Invoke(null, okArgs) :?> bool)
        let cmd = okArgs.[4] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.UseKitItem, cmd.Kind)
        Assert.Equal("smoke", cmd.TargetId)
        Assert.Equal(16.0f, cmd.Destination.Z)
        let farArgs : obj[] = [| smokeKind; box snap; box "soldier-1"; box (Vec3.create 0.0f 0.0f 16.5f); null |]
        Assert.False(tryResolve.Invoke(null, farArgs) :?> bool)

        let cursor = cmdType.GetMethod("ResolveOrdnanceCursorState", BindingFlags.Public ||| BindingFlags.Static)
        let cursorAt (p: Vec3) = Convert.ToInt32(cursor.Invoke(null, [| smokeKind; box true; box snap; box "soldier-1"; box true; box p |]))
        Assert.Equal(1, cursorAt inRange)
        Assert.Equal(2, cursorAt (Vec3.create 0.0f 0.0f 16.5f))

        // Cancel paths: Esc/clear-selection and right-click both leave targeting without a command.
        let cs = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input", "CommandController.cs"))
        Assert.Contains("_ordnanceTargetKind == OrdnanceTargetKind.Smoke", cs)
        Assert.Contains("SetGrenadeTargetingMode(false);\n            return true;", cs.Replace("\r\n", "\n"))
        let sel = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input", "CommandController.RaycastAndSelection.cs"))
        Assert.Contains("SetGrenadeTargetingMode(false)", sel))
