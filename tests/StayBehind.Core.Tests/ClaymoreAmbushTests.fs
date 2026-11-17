module StayBehind.Core.Tests.ClaymoreAmbushTests

open System
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private sid (s: string) = ActorId s

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private scenarioWith (enableQrf: bool) (soldiers: (string * Vec3) list) (patrol: (string * Vec3) list) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            EnableQrfTimer = enableQrf
            QrfTriggerDurationSeconds = 120.0f
            Soldiers = soldiers |> List.map (fun (id, p) -> ({ Id = id; Position = p } : SoldierSpawnDto)) |> List.toArray
            Patrol =
                patrol
                |> List.map (fun (id, p) -> ({ Id = id; Position = p; Waypoints = [| p |] } : PatrolAiSpawnDto))
                |> List.toArray }
    let st = Interop.CreateSlice1Scenario cfg
    { st with Patrol = st.Patrol |> Map.map (fun _ m -> { m with Hp = 100 }) }

let private scenario soldiers patrol = scenarioWith false soldiers patrol

let private withClaymores (count: int) (state: SimulationState) : SimulationState =
    { state with
        Soldiers =
            state.Soldiers
            |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with ClaymoreMines = count } }) }

let private mine (id: int) (owner: string) (pos: Vec3) (mode: ClaymoreTriggerMode) (arming: float32) : EmplacedClaymore =
    { Id = id
      OwnerId = sid owner
      Position = pos
      Facing = v 1.0f 0.0f
      Mode = mode
      ArmingRemainingSeconds = arming }

let private withMines (mines: EmplacedClaymore list) (state: SimulationState) : SimulationState =
    { state with
        EmplacedClaymores = mines
        NextClaymoreId = 100 }

let private step (state: SimulationState) (dt: float32) (cmds: PlayerCommandDto list) =
    Interop.Step state dt (List.toArray cmds) emptySensors

let private detonated (r: StepResultDto) =
    r.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ClaymoreDetonated)

[<Fact>]
let ``UseKitItemAt_claymore_emplaces_within_3m_facing_target_and_arms_after_1_5s`` () =
    let st0 = scenario [ "soldier-1", v 0.0f 0.0f ] [ "patrol-1", v 0.0f -60.0f ] |> withClaymores 1
    let placed = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", "claymore:tripwire", v 2.0f 0.0f) ]
    let m = Assert.Single(placed.State.EmplacedClaymores)
    Assert.Equal(sid "soldier-1", m.OwnerId)
    Assert.Equal(2.0f, m.Position.X, 3)
    Assert.Equal(1.0f, m.Facing.X, 3)
    Assert.Equal(0.0f, m.Facing.Z, 3)
    Assert.Equal(ClaymoreTriggerMode.Tripwire, m.Mode)
    Assert.Equal(1.5f, m.ArmingRemainingSeconds)
    Assert.Equal(0, placed.State.Soldiers.[sid "soldier-1"].Loadout.ClaymoreMines)
    Assert.Contains(placed.Events, fun e -> e.Kind = SimEventKind.ClaymoreEmplaced && e.ActorId = "soldier-1")
    let dto = Assert.Single(placed.Snapshot.EmplacedClaymores)
    Assert.False(dto.IsArmed)

    let cmd = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", "claymore:command", v 0.0f 3.0f) ]
    let cm = Assert.Single(cmd.State.EmplacedClaymores)
    Assert.Equal(ClaymoreTriggerMode.Command, cm.Mode)
    Assert.Equal(1.0f, cm.Facing.Z, 3)

    let half = step placed.State 1.0f []
    Assert.Equal(0.5f, (Assert.Single(half.State.EmplacedClaymores)).ArmingRemainingSeconds, 3)
    let armed = step half.State 0.6f []
    Assert.True((Assert.Single(armed.Snapshot.EmplacedClaymores)).IsArmed)

[<Fact>]
let ``Claymore_emplace_rejects_out_of_range_zero_count_and_dead`` () =
    let base0 = scenario [ "soldier-1", v 0.0f 0.0f ] [ "patrol-1", v 0.0f -60.0f ]
    let assertRejected (state: SimulationState) (target: Vec3) =
        let r = step state 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", "claymore:tripwire", target) ]
        Assert.Equal(state, r.State)
        Assert.Empty(r.Events)
    assertRejected (withClaymores 1 base0) (v 3.1f 0.0f)
    assertRejected (withClaymores 0 base0) (v 2.0f 0.0f)
    let dead =
        withClaymores 1 base0
        |> fun st -> { st with Soldiers = st.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 }) }
    assertRejected dead (v 2.0f 0.0f)

[<Fact>]
let ``Armed_tripwire_detonates_on_hostile_within_5m`` () =
    let armedMine = mine 1 "soldier-1" (v 0.0f 0.0f) ClaymoreTriggerMode.Tripwire 0.0f
    let run (patrolPos: Vec3) (isQrf: bool) (m: EmplacedClaymore) =
        let st0 =
            scenario [ "soldier-1", v -20.0f 0.0f ] [ "patrol-1", patrolPos ]
            |> fun st ->
                { st with Patrol = st.Patrol |> Map.map (fun _ p -> { p with IsQrfMember = isQrf }) }
            |> withMines [ m ]
        step st0 0.05f []
    let near = run (v 4.9f 0.0f) false armedMine
    Assert.True(detonated near)
    Assert.Empty(near.State.EmplacedClaymores)
    Assert.True(detonated (run (v 0.0f 4.9f) true armedMine))
    Assert.False(detonated (run (v 5.1f 0.0f) false armedMine))
    let unarmed = { armedMine with ArmingRemainingSeconds = 1.0f }
    let u = run (v 2.0f 0.0f) false unarmed
    Assert.False(detonated u)
    Assert.Single(u.State.EmplacedClaymores) |> ignore
    // a soldier walking past never sets off a tripwire
    let friendlyOnly =
        scenario [ "soldier-1", v 2.0f 0.0f ] [ "patrol-1", v 0.0f -60.0f ] |> withMines [ armedMine ]
    Assert.False(detonated (step friendlyOnly 0.05f []))

[<Fact>]
let ``Clacker_detonates_only_owners_armed_command_mines`` () =
    let st0 =
        scenario
            [ "soldier-1", v -30.0f 0.0f; "soldier-4", v -30.0f 10.0f ]
            [ "patrol-1", v 0.0f -60.0f ]
        |> withMines
            [ mine 1 "soldier-4" (v 0.0f 0.0f) ClaymoreTriggerMode.Command 0.0f
              mine 2 "soldier-4" (v 0.0f 5.0f) ClaymoreTriggerMode.Command 0.0f
              mine 3 "soldier-1" (v 0.0f 10.0f) ClaymoreTriggerMode.Command 0.0f
              mine 4 "soldier-4" (v 0.0f 15.0f) ClaymoreTriggerMode.Tripwire 0.0f
              mine 5 "soldier-4" (v 0.0f 20.0f) ClaymoreTriggerMode.Command 1.0f ]
    let r = step st0 0.05f [ PlayerCommandDto.UseKitItem("soldier-4", "claymore:detonate") ]
    let fired =
        r.Events
        |> Array.filter (fun e -> e.Kind = SimEventKind.ClaymoreDetonated)
        |> Array.map (fun e -> e.TargetId)
        |> Array.sort
    Assert.Equal<string[]>([| "1"; "2" |], fired)
    Assert.Equal<int list>([ 3; 4; 5 ], r.State.EmplacedClaymores |> List.map (fun m -> m.Id))

    let deadOwner =
        { st0 with
            Soldiers = st0.Soldiers |> Map.add (sid "soldier-4") { st0.Soldiers.[sid "soldier-4"] with Hp = 0 } }
    let d = step deadOwner 0.05f [ PlayerCommandDto.UseKitItem("soldier-4", "claymore:detonate") ]
    Assert.False(detonated d)
    Assert.Equal(5, d.State.EmplacedClaymores.Length)

[<Fact>]
let ``Detonation_kills_in_8m_arc_wounds_and_pins_to_14m_and_spares_outside_arc`` () =
    let rad = Math.PI / 180.0
    let off61 = v (float32 (7.0 * Math.Cos(61.0 * rad))) (float32 (7.0 * Math.Sin(61.0 * rad)))
    let off61Far = v (float32 (12.0 * Math.Cos(61.0 * rad))) (float32 (12.0 * Math.Sin(61.0 * rad)))
    let st0 =
        scenario
            [ "soldier-1", v -3.0f 0.0f; "soldier-2", v 5.0f 0.0f ]
            [ "p-kill", v 7.9f 0.0f
              "p-wound-a", v 8.1f 0.0f
              "p-wound-b", v 13.9f 0.0f
              "p-far", v 14.1f 0.0f
              "p-off-axis", off61
              "p-off-axis-wound", off61Far
              "p-behind", v -2.0f 0.0f ]
        |> withMines [ mine 1 "soldier-1" (v 0.0f 0.0f) ClaymoreTriggerMode.Command 0.0f ]
    let r = step st0 0.05f [ PlayerCommandDto.UseKitItem("soldier-1", "claymore:detonate") ]
    let p id = r.State.Patrol.[sid id]
    let before id = st0.Patrol.[sid id]
    Assert.Equal(0, (p "p-kill").Hp)
    for id in [ "p-wound-a"; "p-wound-b" ] do
        Assert.Equal((before id).Hp - 60, (p id).Hp)
        Assert.True(Suppression.isPinned (p id).Suppression, id + " should be pinned")
    for id in [ "p-far"; "p-off-axis"; "p-off-axis-wound"; "p-behind" ] do
        Assert.Equal((before id).Hp, (p id).Hp)
        Assert.False(Suppression.isPinned (p id).Suppression, id + " should not be pinned")
    Assert.Equal(0, r.State.Soldiers.[sid "soldier-2"].Hp)
    Assert.True(r.State.Soldiers.[sid "soldier-1"].Hp > 0)
    Assert.Empty(r.State.EmplacedClaymores)

[<Fact>]
let ``Detonation_raises_loud_alert_and_QRF_like_frag`` () =
    let st0 =
        scenarioWith true [ "soldier-1", v -3.0f 0.0f ] [ "patrol-1", v 9.0f 0.0f; "patrol-2", v 60.0f 0.0f ]
        |> withMines [ mine 7 "soldier-1" (v 0.0f 0.0f) ClaymoreTriggerMode.Command 0.0f ]
    let r = step st0 0.1f [ PlayerCommandDto.UseKitItem("soldier-1", "claymore:detonate") ]
    let det = r.Events |> Array.find (fun e -> e.Kind = SimEventKind.ClaymoreDetonated)
    Assert.Equal(AcousticTier.LoudUnsuppressed, det.AcousticTier)
    Assert.Equal("7", det.TargetId)
    Assert.Contains(r.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.True(r.Snapshot.HasQrfTimer)
    Assert.Equal(40, r.State.Patrol.[sid "patrol-1"].Hp)
    Assert.Equal(24, int SimEventKind.ClaymoreEmplaced)
    Assert.Equal(25, int SimEventKind.ClaymoreDetonated)
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    // The frag baseline raises the same tier and QRF trigger.
    let frag = scenarioWith true [ "soldier-1", v 0.0f 12.0f ] [ "patrol-1", v 0.0f 0.0f ]
    let thrown = step frag 0.5f [ PlayerCommandDto.ThrowGrenade("soldier-1", v 0.0f 0.0f) ]
    let boom = step thrown.State 1.2f []
    let fragDet = boom.Events |> Array.find (fun e -> e.Kind = SimEventKind.GrenadeDetonated)
    Assert.Equal(fragDet.AcousticTier, det.AcousticTier)
    Assert.Contains(boom.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Equal(boom.Snapshot.HasQrfTimer, r.Snapshot.HasQrfTimer)


[<Fact>]
let ``UseKitItemAt_aimed_claymore_key_preserves_explicit_facing_regardless_of_soldier_direction`` () =
    let st0 = scenario [ "soldier-1", v 0.0f 0.0f ] [ "patrol-1", v 0.0f -60.0f ] |> withClaymores 2
    // Mine at (2,0): old behaviour faces +X (away from soldier); explicit aim faces -Z.
    let key = ClaymoreAim.encodeAimedKitKey "claymore:tripwire" (v 0.0f -2.0f)
    let placed = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", key, v 2.0f 0.0f) ]
    let m = Assert.Single(placed.State.EmplacedClaymores)
    Assert.Equal(2.0f, m.Position.X, 3)
    Assert.Equal(0.0f, m.Facing.X, 3)
    Assert.Equal(-1.0f, m.Facing.Z, 3)
    Assert.Equal(ClaymoreTriggerMode.Tripwire, m.Mode)
    Assert.Contains(placed.Events, fun e -> e.Kind = SimEventKind.ClaymoreEmplaced)
    // Command mode, aimed back toward the soldier.
    let cmdKey = ClaymoreAim.encodeAimedKitKey "claymore:command" (v -3.0f 0.0f)
    let placed2 = step placed.State 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", cmdKey, v 0.0f 2.0f) ]
    let m2 = placed2.State.EmplacedClaymores |> List.find (fun x -> x.Mode = ClaymoreTriggerMode.Command)
    Assert.Equal(-1.0f, m2.Facing.X, 3)
    Assert.Equal(0.0f, m2.Facing.Z, 3)

[<Fact>]
let ``UseKitItemAt_aimed_claymore_keeps_range_check_and_falls_back_on_zero_or_malformed_facing`` () =
    let st0 = scenario [ "soldier-1", v 0.0f 0.0f ] [ "patrol-1", v 0.0f -60.0f ] |> withClaymores 3
    // Out of 3m range: rejected, mine not consumed.
    let far = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", ClaymoreAim.encodeAimedKitKey "claymore:tripwire" (v 0.0f 1.0f), v 0.0f 3.5f) ]
    Assert.Empty(far.State.EmplacedClaymores)
    // Zero facing: old away-from-soldier facing (+X for a mine at (2,0)).
    let zero = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", ClaymoreAim.encodeAimedKitKey "claymore:tripwire" (v 0.0f 0.0f), v 2.0f 0.0f) ]
    let mz = Assert.Single(zero.State.EmplacedClaymores)
    Assert.Equal(1.0f, mz.Facing.X, 3)
    // Malformed suffix is not positioned: ignored, no mine.
    let bad = step st0 0.0f [ PlayerCommandDto.UseKitItemAt("soldier-1", "claymore:tripwire@nonsense", v 2.0f 0.0f) ]
    Assert.Empty(bad.State.EmplacedClaymores)
    // Plain key still works (backwards compatible) and codec round-trips.
    Assert.Equal(Some("claymore:command", v 0.5f 0.25f), ClaymoreAim.tryDecodeAimedKitKey (ClaymoreAim.encodeAimedKitKey "claymore:command" (v 0.5f 0.25f)))
    Assert.Equal("smoke", ClaymoreAim.encodeAimedKitKey "smoke" (v 1.0f 0.0f))
