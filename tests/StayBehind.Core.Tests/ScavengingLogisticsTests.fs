module StayBehind.Core.Tests.ScavengingLogisticsTests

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

let private emptySensors : SensorSnapshotDto =
    SensorSnapshotDto(Array.empty, Array.empty, Array.empty, Array.empty)

let private parseFloatArray (raw: string) =
    raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun s -> Single.Parse(s.Trim(), CultureInfo.InvariantCulture))

let private pointToSegmentDistanceSqXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) =
    let abx = bx - ax
    let abz = bz - az
    let apx = px - ax
    let apz = pz - az
    let denom = abx * abx + abz * abz
    let t = if denom <= 1e-6f then 0.0f else Math.Clamp((apx * abx + apz * abz) / denom, 0.0f, 1.0f)
    let cx = ax + t * abx
    let cz = az + t * abz
    let dx = px - cx
    let dz = pz - cz
    dx * dx + dz * dz

let private pointInTriangleXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    let sign p1x p1z p2x p2z p3x p3z =
        (p1x - p3x) * (p2z - p3z) - (p2x - p3x) * (p1z - p3z)
    let d1 = sign px pz ax az bx bz
    let d2 = sign px pz bx bz cx cz
    let d3 = sign px pz cx cz ax az
    let hasNeg = (d1 < -1e-5f) || (d2 < -1e-5f) || (d3 < -1e-5f)
    let hasPos = (d1 > 1e-5f) || (d2 > 1e-5f) || (d3 > 1e-5f)
    not (hasNeg && hasPos)

let private pointToTriangleDistanceXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    if pointInTriangleXZ px pz ax az bx bz cx cz then
        0.0f
    else
        let d1 = pointToSegmentDistanceSqXZ px pz ax az bx bz
        let d2 = pointToSegmentDistanceSqXZ px pz bx bz cx cz
        let d3 = pointToSegmentDistanceSqXZ px pz cx cz ax az
        MathF.Sqrt(MathF.Min(d1, MathF.Min(d2, d3)))

let private fullLosSensorsFor (state: SimulationState) : SensorSnapshotDto =
    let sightlines =
        [| for KeyValue(sId, soldier) in state.Soldiers do
               for KeyValue(pId, patrol) in state.Patrol do
                   let d = Vec3.distance soldier.Position patrol.Position
                   yield
                       { ObserverId = ActorId.value sId
                         TargetId = ActorId.value pId
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = d }
                   yield
                       { ObserverId = ActorId.value pId
                         TargetId = ActorId.value sId
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = d } |]
    SensorSnapshotDto(Array.empty, sightlines, Array.empty, Array.empty)

[<Fact>]
let ``Logistics_classifies_light_vs_heavy_bundles_and_enforces_FightingOrder_single_pocket_vs_bergen_capacity`` () =
    let lightKinds =
        [ SupplyKind.Meds
          SupplyKind.Batteries
          SupplyKind.Ammo556
          SupplyKind.Ammo545
          SupplyKind.RelayCodes ]

    let heavyKinds =
        [ SupplyKind.Rations
          SupplyKind.Fuel
          SupplyKind.Rifle545
          SupplyKind.DemoParts ]

    for kind in lightKinds do
        Assert.True(Logistics.isLight kind, $"Expected {kind} to be classified as light")
        Assert.False(Logistics.isHeavy kind, $"Expected {kind} not to be classified as heavy")

    for kind in heavyKinds do
        Assert.False(Logistics.isLight kind, $"Expected {kind} not to be classified as light")
        Assert.True(Logistics.isHeavy kind, $"Expected {kind} to be classified as heavy")

    let baseState = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    let baseSoldier = baseState.Soldiers.[ActorId "soldier-1"]

    // Fighting Order (CarryingBergen = false): rejects heavy bundles, accepts at most 1 light PocketItem
    let fightingSoldier =
        { baseSoldier with
            CarryingBergen = false
            PocketItem = None
            CarriedBergenLoot = [] }

    let mixedLoot =
        [ { Kind = SupplyKind.Rations; Quantity = 2 }
          { Kind = SupplyKind.Fuel; Quantity = 1 }
          { Kind = SupplyKind.Meds; Quantity = 1 }
          { Kind = SupplyKind.Batteries; Quantity = 2 }
          { Kind = SupplyKind.Rifle545; Quantity = 1 } ]

    let afterFightingLoot, fightingCollected, fightingRemaining =
        Logistics.transferLootToSoldier fightingSoldier mixedLoot

    Assert.Equal(Some { Kind = SupplyKind.Meds; Quantity = 1 }, afterFightingLoot.PocketItem)
    Assert.Empty(afterFightingLoot.CarriedBergenLoot)
    Assert.Equal<SupplyBundle list>([ { Kind = SupplyKind.Meds; Quantity = 1 } ], fightingCollected)
    Assert.Equal<SupplyBundle list>(
        [ { Kind = SupplyKind.Rations; Quantity = 2 }
          { Kind = SupplyKind.Fuel; Quantity = 1 }
          { Kind = SupplyKind.Batteries; Quantity = 2 }
          { Kind = SupplyKind.Rifle545; Quantity = 1 } ],
        fightingRemaining)

    // Bergen-wearing soldier (CarryingBergen = true): packs light and heavy bundles up to 4 slots per bergen
    let bergenSoldier =
        { baseSoldier with
            CarryingBergen = true
            PocketItem = None
            CarriedBergenLoot = [] }

    let sixBundles =
        [ { Kind = SupplyKind.Rations; Quantity = 2 }
          { Kind = SupplyKind.Fuel; Quantity = 1 }
          { Kind = SupplyKind.Meds; Quantity = 1 }
          { Kind = SupplyKind.Rifle545; Quantity = 1 }
          { Kind = SupplyKind.Batteries; Quantity = 2 }
          { Kind = SupplyKind.Ammo545; Quantity = 15 } ]

    let afterBergenLoot, bergenCollected, bergenRemaining =
        Logistics.transferLootToSoldier bergenSoldier sixBundles

    Assert.Equal(4, Logistics.BergenSlotCapacity)
    Assert.Equal(4, afterBergenLoot.CarriedBergenLoot.Length)
    Assert.True(afterBergenLoot.PocketItem.IsNone)
    Assert.Equal(4, bergenCollected.Length)
    Assert.Equal<SupplyBundle list>(
        [ { Kind = SupplyKind.Batteries; Quantity = 2 }
          { Kind = SupplyKind.Ammo545; Quantity = 15 } ],
        bergenRemaining)

[<Fact>]
let ``Caching_and_retrieving_bergens_transfers_CarriedBergenLoot_and_PocketItem_into_CachedBergenLoot_without_breaking_CachedAt`` () =
    let baseRaid = Interop.BeginRaid(Interop.CreateNewOperation())
    let rations = { Kind = SupplyKind.Rations; Quantity = 2 }
    let fuel = { Kind = SupplyKind.Fuel; Quantity = 1 }
    let meds = { Kind = SupplyKind.Meds; Quantity = 1 }

    let loadedSoldiers =
        baseRaid.Soldiers
        |> Map.map (fun id s ->
            if id = ActorId "soldier-1" then
                { s with CarryingBergen = true; CarriedBergenLoot = [ rations ] }
            elif id = ActorId "soldier-2" then
                { s with CarryingBergen = true; CarriedBergenLoot = [ fuel ] }
            else
                { s with CarryingBergen = true; CarriedBergenLoot = [] })

    let raidWithLoot = { baseRaid with Soldiers = loadedSoldiers }
    let expectedCachePos = raidWithLoot.Soldiers.[ActorId "soldier-1"].Position

    // Caching bergens transfers CarriedBergenLoot into CachedBergenLoot and preserves BergenCache = CachedAt pos
    let cachedStep = Interop.Step raidWithLoot 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt expectedCachePos, cachedStep.State.BergenCache)
    Assert.True(cachedStep.Snapshot.HasBergenCache)
    Assert.All(cachedStep.Snapshot.Soldiers, fun s ->
        Assert.False(s.CarryingBergen)
        Assert.Empty(s.CarriedBergenLoot))
    Assert.Equal(2, cachedStep.State.CachedBergenLoot.Length)
    Assert.Contains(rations, cachedStep.State.CachedBergenLoot)
    Assert.Contains(fuel, cachedStep.State.CachedBergenLoot)

    // Give soldier-1 a light PocketItem and position soldier-2 within DefaultExtractionRadius (1.75m)
    let soldiersWithPocket =
        cachedStep.State.Soldiers
        |> Map.map (fun id s ->
            if id = ActorId "soldier-1" then
                { s with Position = expectedCachePos; PocketItem = Some meds }
            elif id = ActorId "soldier-2" then
                { s with Position = Vec3.add expectedCachePos (Vec3.create 1.0f 0.0f 0.0f) }
            else
                { s with Position = Vec3.add expectedCachePos (Vec3.create 10.0f 0.0f 0.0f) })

    let stateBeforeDeposit = { cachedStep.State with Soldiers = soldiersWithPocket }

    // First RetrieveBergens deposits PocketItems into CachedBergenLoot and keeps BergenCache = CachedAt pos
    let depositStep = Interop.Step stateBeforeDeposit 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt expectedCachePos, depositStep.State.BergenCache)
    Assert.True(depositStep.Snapshot.HasBergenCache)
    Assert.True(depositStep.State.Soldiers.[ActorId "soldier-1"].PocketItem.IsNone)
    Assert.False(depositStep.State.Soldiers.[ActorId "soldier-1"].CarryingBergen)
    Assert.Equal(3, depositStep.State.CachedBergenLoot.Length)
    Assert.Contains(meds, depositStep.State.CachedBergenLoot)

    // Second RetrieveBergens with empty pockets re-shoulders bergens for living soldiers in range and clears cache
    let retrieveStep = Interop.Step depositStep.State 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.Uncached, retrieveStep.State.BergenCache)
    Assert.False(retrieveStep.Snapshot.HasBergenCache)
    Assert.Empty(retrieveStep.State.CachedBergenLoot)
    Assert.True(retrieveStep.State.Soldiers.[ActorId "soldier-1"].CarryingBergen)
    Assert.True(retrieveStep.State.Soldiers.[ActorId "soldier-2"].CarryingBergen)
    Assert.False(retrieveStep.State.Soldiers.[ActorId "soldier-3"].CarryingBergen)
    let reshoulderedTotal =
        retrieveStep.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot.Length
        + retrieveStep.State.Soldiers.[ActorId "soldier-2"].CarriedBergenLoot.Length
    Assert.Equal(3, reshoulderedTotal)
    Assert.Contains(retrieveStep.Events, fun e -> e.Kind = SimEventKind.BergensRetrieved && e.ActorId = "soldier-1")

[<Fact>]
let ``Campaign_Farmstead_seeds_containers_and_downed_patrol_spawns_corpse_with_545_rifle_and_ammo`` () =
    let raid1 = Interop.BeginRaid(Interop.CreateNewOperation())
    let raid2 = Interop.BeginRaid(Interop.CreateNewOperation())
    let snap1 = Interop.ToSnapshot raid1

    Assert.Equal(4, raid1.LootNodes.Count)
    Assert.Equal(4, snap1.LootNodes.Length)
    Assert.Equal<LootNodeSnapshotDto[]>(snap1.LootNodes, (Interop.ToSnapshot raid2).LootNodes)

    let allKinds =
        snap1.LootNodes
        |> Array.collect (fun n -> n.Contents |> Array.map (fun b -> b.Kind))
        |> Set.ofArray
    Assert.Contains(SupplyKind.Rations, allKinds)
    Assert.Contains(SupplyKind.Fuel, allKinds)
    Assert.Contains(SupplyKind.Meds, allKinds)
    Assert.Contains(SupplyKind.Batteries, allKinds)

    // Verify all 4 seeded container positions project <= 0.6m onto NavigationMesh_farmstead
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    let navMatch = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""").Match(tscnText)
    Assert.True(navMatch.Success)
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts = [| for i in 0 .. 3 .. coords.Length - 3 -> coords.[i], coords.[i + 2] |]
    let tris =
        [| for m in Regex("""PackedInt32Array\(([^)]+)\)""").Matches(polysMatch.Groups.[1].Value) do
               let idx = m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries) |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
               for j in 1 .. idx.Length - 2 -> idx.[0], idx.[j], idx.[j + 1] |]

    for node in snap1.LootNodes do
        let minDist =
            tris
            |> Array.map (fun (i0, i1, i2) ->
                let ax, az = verts.[i0]
                let bx, bz = verts.[i1]
                let cx, cz = verts.[i2]
                pointToTriangleDistanceXZ node.Position.X node.Position.Z ax az bx bz cx cz)
            |> Array.min
        Assert.True(minDist <= 0.6f, $"Loot node {node.Id} at ({node.Position.X}, {node.Position.Z}) is {minDist:F3}m from navmesh")

    // Down patrol-1 and verify a Corpse LootNode spawns at its position with Ammo545 + Rifle545
    let targetPatrol = raid1.Patrol.[ActorId "patrol-1"]
    let positionedSoldiers =
        raid1.Soldiers
        |> Map.map (fun id s ->
            if id = ActorId "soldier-1" then
                { s with Position = Vec3.add targetPatrol.Position (Vec3.create 2.0f 0.0f 0.0f); WeaponCooldown = 0.0f }
            else
                { s with Position = Vec3.create -25.0f 0.0f 25.0f })
    let weakPatrol =
        raid1.Patrol
        |> Map.map (fun id p ->
            if id = ActorId "patrol-1" then { p with Hp = 10; Cover = None } else { p with Hp = 0 })
    let mutable sim =
        { raid1 with
            Roe = SquadRoe.WeaponsFree
            Soldiers = positionedSoldiers
            Patrol = weakPatrol }

    let mutable corpseOpt : LootNodeSnapshotDto option = None
    for _ in 1 .. 10 do
        if corpseOpt.IsNone then
            let sensors = fullLosSensorsFor sim
            let step = Interop.Step sim 0.25f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
            sim <- step.State
            corpseOpt <- step.Snapshot.LootNodes |> Array.tryFind (fun n -> n.Kind = LootNodeKind.Corpse)

    let corpse =
        match corpseOpt with
        | Some c -> c
        | None ->
            Assert.Fail("Expected corpse LootNode after patrol-1 downed")
            Unchecked.defaultof<LootNodeSnapshotDto>
    Assert.Equal(targetPatrol.Position.X, corpse.Position.X, 2)
    Assert.Equal(targetPatrol.Position.Z, corpse.Position.Z, 2)
    Assert.Contains(corpse.Contents, fun b -> b.Kind = SupplyKind.Ammo545)
    Assert.Contains(corpse.Contents, fun b -> b.Kind = SupplyKind.Rifle545)

[<Fact>]
let ``Timed_OrderInteract_transfers_compatible_loot_after_duration_and_cancels_on_move_stance_or_damage`` () =
    let baseRaid = Interop.BeginRaid(Interop.CreateNewOperation())
    let barnNode = baseRaid.LootNodes.[NodeId "loot-barn"]

    // Put soldier-1 in Fighting Order away from barn first to verify NavSteer target, then move within InteractRadius
    let distantSoldiers =
        baseRaid.Soldiers
        |> Map.map (fun id s ->
            if id = ActorId "soldier-1" then
                { s with Position = Vec3.add barnNode.Position (Vec3.create 0.0f 0.0f 4.0f); CarryingBergen = false }
            else
                s)
    let distantPreview = Interop.PreviewCommands { baseRaid with Soldiers = distantSoldiers } [| PlayerCommandDto.Interact("soldier-1", "loot-barn") |]
    let s1Preview = distantPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Interact, s1Preview.OrderKind)
    Assert.Equal("loot-barn", s1Preview.InteractTargetId)

    let nearSoldiers =
        baseRaid.Soldiers
        |> Map.map (fun id s ->
            if id = ActorId "soldier-1" then
                { s with Position = Vec3.add barnNode.Position (Vec3.create 1.0f 0.0f 0.0f); CarryingBergen = false; PocketItem = None; CarriedBergenLoot = [] }
            else
                s)
    let nearRaid = { baseRaid with Soldiers = nearSoldiers; Patrol = Map.empty }

    // 1. Complete timed interaction (2.5s): Fighting Order takes Meds (light), leaves Rations (heavy) behind
    let t0 = Interop.Step nearRaid 0.5f [| PlayerCommandDto.Interact("soldier-1", "loot-barn") |] emptySensors
    let s1Mid = t0.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Interact, s1Mid.OrderKind)
    Assert.True(s1Mid.IsSearching)
    Assert.Equal("loot-barn", s1Mid.ActiveInteractionNodeId)
    Assert.Equal(2.0f, s1Mid.InteractionRemainingSeconds, 2)
    Assert.False(s1Mid.HasPocketItem)

    let mutable cur = t0.State
    let mutable collectedEvents = [||]
    for _ in 1 .. 4 do
        let st = Interop.Step cur 0.5f Array.empty emptySensors
        cur <- st.State
        collectedEvents <- Array.append collectedEvents st.Events

    let s1Done = (Interop.ToSnapshot cur).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1Done.OrderKind)
    Assert.False(s1Done.IsSearching)
    Assert.True(s1Done.HasPocketItem)
    Assert.Equal(SupplyKind.Meds, s1Done.PocketItem.Kind)
    Assert.Contains(collectedEvents, fun e -> e.Kind = SimEventKind.LootCollected && e.ActorId = "soldier-1" && e.TargetId = "loot-barn")
    let barnAfter = (Interop.ToSnapshot cur).LootNodes |> Array.find (fun n -> n.Id = "loot-barn")
    Assert.Contains(barnAfter.Contents, fun b -> b.Kind = SupplyKind.Rations)
    Assert.DoesNotContain(barnAfter.Contents, fun b -> b.Kind = SupplyKind.Meds)

    // 2. Cancellation by Move, Stance, Attack, and Damage transfers zero items
    let shedNode = nearRaid.LootNodes.[NodeId "loot-shed"]
    let resetNearShed =
        { nearRaid with
            Soldiers =
                nearRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = shedNode.Position; CarryingBergen = true; PocketItem = None; CarriedBergenLoot = [] }
                    else
                        s) }

    let searchingStep = Interop.Step resetNearShed 1.0f [| PlayerCommandDto.Interact("soldier-1", "loot-shed") |] emptySensors
    Assert.True(searchingStep.State.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsSome)

    let cancelByMove = Interop.Step searchingStep.State 0.5f [| PlayerCommandDto.Move("soldier-1", Vec3.add shedNode.Position (Vec3.create 5.0f 0.0f 0.0f)) |] emptySensors
    Assert.True(cancelByMove.State.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
    Assert.Empty(cancelByMove.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)
    Assert.Equal(shedNode.Contents.Length, cancelByMove.State.LootNodes.[NodeId "loot-shed"].Contents.Length)

    let cancelByStance = Interop.Step searchingStep.State 0.5f [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling) |] emptySensors
    Assert.True(cancelByStance.State.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
    Assert.Equal(Hold, cancelByStance.State.Soldiers.[ActorId "soldier-1"].ActiveOrder)
    Assert.Empty(cancelByStance.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)

    let hostileRaid =
        { resetNearShed with
            Patrol =
                baseRaid.Patrol
                |> Map.map (fun _ p ->
                    { p with
                        Position = Vec3.add shedNode.Position (Vec3.create 2.0f 0.0f 0.0f)
                        Facing = Vec3.create -1.0f 0.0f 0.0f
                        Awareness = 1.0f
                        Posture = Engaging
                        WeaponCooldown = 0.0f }) }
    let searchingHostile = Interop.Step hostileRaid 0.5f [| PlayerCommandDto.Interact("soldier-1", "loot-shed") |] (fullLosSensorsFor hostileRaid)
    let cancelByAttack = Interop.Step searchingHostile.State 0.5f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (fullLosSensorsFor searchingHostile.State)
    Assert.True(cancelByAttack.State.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
    Assert.Empty(cancelByAttack.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)

    // Damage interruption
    let mutable dmgStep = Interop.Step hostileRaid 0.5f [| PlayerCommandDto.Interact("soldier-1", "loot-shed") |] emptySensors
    let mutable tookDamage = false
    for attempt in 1 .. 25 do
        if not tookDamage then
            let curSensors = fullLosSensorsFor dmgStep.State
            let readyPatrol =
                dmgStep.State.Patrol
                |> Map.map (fun _ p ->
                    { p with
                        Facing = Vec3.create -1.0f 0.0f 0.0f
                        Awareness = 1.0f
                        Posture = Engaging
                        WeaponCooldown = 0.0f })
            let readyState = { dmgStep.State with Rng = DeterministicRng.create (uint32 attempt); Patrol = readyPatrol }
            let nextStep = Interop.Step readyState 0.25f Array.empty curSensors
            if nextStep.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "soldier-1" && e.Damage > 0) then
                tookDamage <- true
                dmgStep <- nextStep
            else
                // Re-arm interaction if still clear
                let rearm = Interop.Step hostileRaid 0.5f [| PlayerCommandDto.Interact("soldier-1", "loot-shed") |] emptySensors
                dmgStep <- rearm
    Assert.True(tookDamage, "Expected patrol shot to damage soldier-1 during active search")
    Assert.True(dmgStep.State.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
    Assert.Empty(dmgStep.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)
    Assert.Equal(shedNode.Contents.Length, dmgStep.State.LootNodes.[NodeId "loot-shed"].Contents.Length)

[<Fact>]
let ``FarmsteadSlice1_LootInteractablePresenter_CommandController_and_TacticalHud_wire_layer32_loot_without_BoxMesh_or_mouse_filter_regressions`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let farmsteadTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Maps", "FarmsteadSlice1.tscn"))
    let hudTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "LootInteractablePresenter.cs")
    let actorPresenterCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs"))
    let cmdCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let sensorCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    let hudCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))

    // Scene and script invariants
    Assert.DoesNotContain("""type="BoxMesh" """, farmsteadTscn)
    Assert.DoesNotContain("""BoxMesh(""", farmsteadTscn)
    Assert.Contains("LootInteractablePresenter.cs", farmsteadTscn)
    Assert.Contains("LootInteractablePresenter", farmsteadTscn)
    Assert.True(File.Exists(presenterPath), $"Missing {presenterPath}")
    let presenterCs = File.ReadAllText(presenterPath)
    Assert.DoesNotContain("BoxMesh", presenterCs)
    Assert.Contains("loot_node_id", presenterCs)
    Assert.Contains("CylinderMesh", presenterCs)

    Assert.Contains("P Goal", hudTscn)
    Assert.Contains("StashLootLabel", hudTscn)
    Assert.Contains("SelectedPocketLabel", hudTscn)
    Assert.Contains("SelectedBergenLootLabel", hudTscn)
    Assert.Contains("SelectedSearchLabel", hudTscn)
    Assert.Contains("SelectedSearchBar", hudTscn)

    let controlNodes = Regex("""(?ms)^\[node name="[^"]+" type="([^"]+)"[^\n]*\n(.*?)(?=\n\[|\z)""").Matches(hudTscn)
    for m in controlNodes do
        let nodeType = m.Groups.[1].Value
        let body = m.Groups.[2].Value
        if nodeType <> "Button" && nodeType <> "CanvasLayer" && nodeType <> "SubViewport" && nodeType <> "Camera3D" then
            Assert.Contains("mouse_filter = 2", body)

    Assert.Contains("OrderKind.Interact", sensorCs)
    Assert.Contains("InteractTargetId", sensorCs)
    Assert.Contains("loot_node_id", cmdCs)
    Assert.Contains("PlayerCommandDto.Interact", cmdCs)
    Assert.Contains("HandleRetrieveBergens", cmdCs)
    Assert.Contains("snapshot.CanExtract", actorPresenterCs)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindScavengingTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let lootPresenterType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        Assert.NotNull(lootPresenterType.GetMethod("Present", BindingFlags.Public ||| BindingFlags.Instance))

        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        Assert.NotNull(cmdType.GetMethod("HandleRetrieveBergens", BindingFlags.Public ||| BindingFlags.Instance))

        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let stashFormatter = actorType.GetMethod("FormatBergenStashText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(stashFormatter)

        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        Assert.NotNull(hudType.GetProperty("StashLootText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("SelectedPocketText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("SelectedBergenLootText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("SelectedSearchText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetMethod("FormatSupplyBundleSummary", BindingFlags.Public ||| BindingFlags.Static))
        Assert.Contains("SEARCHING", hudCs)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Standalone_Slice1_scenarios_preserve_CachedAt_Victory_and_unlimited_ammo_defaults`` () =
    let cfg = Interop.DefaultSlice1Config()
    let state = Interop.CreateSlice1Scenario(cfg)
    let snap = Interop.ToSnapshot state

    Assert.Empty(state.LootNodes)
    Assert.Empty(snap.LootNodes)
    Assert.Empty(state.CachedBergenLoot)
    Assert.Empty(snap.CachedBergenLoot)

    // Verify BergenCacheState.CachedAt and MissionOutcome.Victory union shapes remain unchanged
    let cacheStep = Interop.Step state 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
    match cacheStep.State.BergenCache with
    | CachedAt pos -> Assert.Equal(state.Soldiers.[ActorId "soldier-1"].Position, pos)
    | Uncached -> Assert.Fail("Expected CachedAt position")

    let routedState =
        { cacheStep.State with
            IsPatrolRouted = true
            Soldiers =
                cacheStep.State.Soldiers
                |> Map.map (fun _ s -> { s with Position = cacheStep.State.Soldiers.[ActorId "soldier-1"].Position }) }
    let extractStep = Interop.Step routedState 0.1f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    match extractStep.State.Outcome with
    | Victory(extracted, lost) ->
        Assert.Equal(4, extracted.Length)
        Assert.Empty(lost)
    | other -> Assert.Fail($"Expected Victory, got {other}")

    // Unlimited ammo in standalone Slice 1: soldier keeps firing across cooldown cycles with no ammo failure
    let mutable combatSim =
        { state with
            Roe = SquadRoe.WeaponsFree
            Patrol =
                state.Patrol
                |> Map.map (fun id p ->
                    if id = ActorId "patrol-1" then
                        { p with Position = Vec3.add state.Soldiers.[ActorId "soldier-1"].Position (Vec3.create 4.0f 0.0f 0.0f); Hp = 5000 }
                    else
                        { p with Hp = 0 }) }
    let mutable shotCount = 0
    for _ in 1 .. 15 do
        let s = Interop.Step combatSim 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (fullLosSensorsFor combatSim)
        combatSim <- s.State
        shotCount <- shotCount + (s.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1") |> Array.length)
    Assert.True(shotCount >= 8, $"Expected unlimited Slice 1 firing across 15 cycles, got {shotCount} shots")

[<Fact>]
let ``Retrieving_bergen_cache_with_fewer_soldiers_in_range_preserves_overflow_bundles_and_CachedAt_until_collected`` () =
    let baseOp = Interop.CreateNewOperation()
    let baseRaid = Interop.BeginRaid(baseOp)
    let b1 = { Kind = SupplyKind.Rations; Quantity = 2 }
    let b2 = { Kind = SupplyKind.Fuel; Quantity = 1 }
    let b3 = { Kind = SupplyKind.DemoParts; Quantity = 1 }
    let b4 = { Kind = SupplyKind.Rifle545; Quantity = 1 }
    let b5 = { Kind = SupplyKind.Batteries; Quantity = 2 }
    let b6 = { Kind = SupplyKind.Meds; Quantity = 1 }

    let raidWithSixBundles =
        { baseRaid with
            Patrol = Map.empty
            IsPatrolRouted = true
            Soldiers =
                baseRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with CarryingBergen = true; CarriedBergenLoot = [ b1; b2; b3; b4 ] }
                    elif id = ActorId "soldier-2" then
                        { s with CarryingBergen = true; CarriedBergenLoot = [ b5 ] }
                    else
                        { s with CarryingBergen = true; CarriedBergenLoot = [] }) }

    let cachePos = raidWithSixBundles.Soldiers.[ActorId "soldier-1"].Position
    let cachedStep = Interop.Step raidWithSixBundles 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt cachePos, cachedStep.State.BergenCache)
    Assert.Equal(5, cachedStep.State.CachedBergenLoot.Length)

    // Move soldier-2..4 out of range; give soldier-1 a PocketItem b6 to deposit first
    let distantOffset = Vec3.create 10.0f 0.0f 0.0f
    let stateBeforeDeposit =
        { cachedStep.State with
            Soldiers =
                cachedStep.State.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = cachePos; PocketItem = Some b6 }
                    else
                        { s with Position = Vec3.add cachePos distantOffset; PocketItem = None }) }

    let depositStep = Interop.Step stateBeforeDeposit 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt cachePos, depositStep.State.BergenCache)
    Assert.Equal<SupplyBundle list>([ b1; b2; b3; b4; b5; b6 ], depositStep.State.CachedBergenLoot)
    Assert.True(depositStep.State.Soldiers.[ActorId "soldier-1"].PocketItem.IsNone)

    // Single soldier in range retrieves 4 bundles; 2 overflow bundles and CachedAt must remain
    let partialStep = Interop.Step depositStep.State 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt cachePos, partialStep.State.BergenCache)
    Assert.True(partialStep.Snapshot.HasBergenCache)
    Assert.Equal(cachePos, partialStep.Snapshot.BergenCachePosition)
    Assert.Equal<SupplyBundle list>([ b5; b6 ], partialStep.State.CachedBergenLoot)
    Assert.Equal(2, partialStep.Snapshot.CachedBergenLoot.Length)
    Assert.True(partialStep.State.Soldiers.[ActorId "soldier-1"].CarryingBergen)
    Assert.Equal<SupplyBundle list>([ b1; b2; b3; b4 ], partialStep.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)
    Assert.False(partialStep.State.Soldiers.[ActorId "soldier-2"].CarryingBergen)
    Assert.Empty(partialStep.State.Soldiers.[ActorId "soldier-2"].CarriedBergenLoot)
    Assert.Contains(partialStep.Events, fun e -> e.Kind = SimEventKind.BergensRetrieved && e.ActorId = "soldier-1")

    // Calling RetrieveBergens again while only full soldier-1 is in range is a safe no-op
    let repeatFullStep = Interop.Step partialStep.State 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt cachePos, repeatFullStep.State.BergenCache)
    Assert.Equal<SupplyBundle list>([ b5; b6 ], repeatFullStep.State.CachedBergenLoot)
    Assert.Equal<SupplyBundle list>([ b1; b2; b3; b4 ], repeatFullStep.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)
    Assert.Empty(repeatFullStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.BergensRetrieved))

    // Second soldier moves into range and retrieves remaining overflow bundles, clearing CachedAt
    let withSecondInRange =
        { repeatFullStep.State with
            Soldiers =
                repeatFullStep.State.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Position = Vec3.add cachePos (Vec3.create 1.0f 0.0f 0.0f) })) }
    let finishStep = Interop.Step withSecondInRange 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.Uncached, finishStep.State.BergenCache)
    Assert.False(finishStep.Snapshot.HasBergenCache)
    Assert.Empty(finishStep.State.CachedBergenLoot)
    Assert.Empty(finishStep.Snapshot.CachedBergenLoot)
    Assert.Equal<SupplyBundle list>([ b1; b2; b3; b4 ], finishStep.State.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)
    Assert.True(finishStep.State.Soldiers.[ActorId "soldier-2"].CarryingBergen)
    Assert.Equal<SupplyBundle list>([ b5; b6 ], finishStep.State.Soldiers.[ActorId "soldier-2"].CarriedBergenLoot)
    Assert.Contains(finishStep.Events, fun e -> e.Kind = SimEventKind.BergensRetrieved && e.ActorId = "soldier-1")

[<Fact>]
let ``Extracting_or_scattering_with_overflow_bundles_at_CachedAt_recovers_on_Victory_and_forfeits_on_Scatter`` () =
    let baseOp = Interop.CreateNewOperation()
    let baseRaid = Interop.BeginRaid(baseOp)
    let b1 = { Kind = SupplyKind.Rations; Quantity = 2 }
    let b2 = { Kind = SupplyKind.Fuel; Quantity = 1 }
    let b3 = { Kind = SupplyKind.DemoParts; Quantity = 1 }
    let b4 = { Kind = SupplyKind.Rifle545; Quantity = 1 }
    let b5 = { Kind = SupplyKind.Batteries; Quantity = 2 }

    let cachePos = baseRaid.Soldiers.[ActorId "soldier-1"].Position
    let withCachedLoot =
        { baseRaid with
            Patrol = Map.empty
            IsPatrolRouted = true
            Soldiers =
                baseRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = cachePos; CarryingBergen = true; CarriedBergenLoot = [ b1; b2; b3; b4 ] }
                    elif id = ActorId "soldier-2" then
                        { s with Position = Vec3.add cachePos (Vec3.create 10.0f 0.0f 0.0f); CarryingBergen = true; CarriedBergenLoot = [ b5 ] }
                    else
                        { s with Position = Vec3.add cachePos (Vec3.create 10.0f 0.0f 0.0f); CarryingBergen = true; CarriedBergenLoot = [] }) }

    let cached = Interop.Step withCachedLoot 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
    let partialRetrieve = Interop.Step cached.State 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] emptySensors
    Assert.Equal(BergenCacheState.CachedAt cachePos, partialRetrieve.State.BergenCache)
    Assert.Equal<SupplyBundle list>([ b5 ], partialRetrieve.State.CachedBergenLoot)

    // Squad rallies to cachePos and extracts without picking up the 1 overflow bundle: Victory recovers all 5 bundles
    let ralliedForExtract =
        { partialRetrieve.State with
            Soldiers =
                partialRetrieve.State.Soldiers
                |> Map.map (fun _ s -> { s with Position = cachePos }) }
    let extractStep = Interop.Step ralliedForExtract 0.1f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    Assert.Equal(MissionOutcomeKind.Victory, extractStep.Snapshot.Outcome)
    let resolvedOp = Operation.resolveRaid baseOp extractStep.State
    Assert.Equal(baseOp.Supplies.Rations + 2, resolvedOp.Supplies.Rations)
    Assert.Equal(baseOp.Supplies.Fuel + 1, resolvedOp.Supplies.Fuel)
    Assert.Equal(baseOp.Supplies.DemolitionParts + 1, resolvedOp.Supplies.DemolitionParts)
    Assert.Equal(baseOp.Supplies.Rifles545 + 1, resolvedOp.Supplies.Rifles545)
    Assert.Equal(baseOp.Supplies.DroneBatteries + 2, resolvedOp.Supplies.DroneBatteries)

    // QRF scatter while overflow remains clears both CachedAt/CachedBergenLoot and CarriedBergenLoot
    let aboutToScatter =
        { partialRetrieve.State with
            EnableQrfTimer = true
            QrfRemainingSeconds = Some 0.1f }
    let scatterStep = Interop.Step aboutToScatter 0.25f Array.empty emptySensors
    Assert.Equal(MissionOutcomeKind.Scattered, scatterStep.Snapshot.Outcome)
    Assert.Equal(BergenCacheState.Uncached, scatterStep.State.BergenCache)
    Assert.Empty(scatterStep.State.CachedBergenLoot)
    Assert.All(scatterStep.Snapshot.Soldiers, fun s ->
        Assert.False(s.CarryingBergen)
        Assert.Empty(s.CarriedBergenLoot))

[<Fact>]
let ``ISS_15_Right_click_on_emptied_or_missing_loot_collider_falls_through_to_ground_move`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let activeRaid = Interop.BeginRaid(Interop.CreateNewOperation())
    let activeSnap = Interop.ToSnapshot activeRaid
    let emptiedRaid = { activeRaid with LootNodes = Map.add (NodeId "loot-shed") { activeRaid.LootNodes.[NodeId "loot-shed"] with Contents = [] } activeRaid.LootNodes }
    let emptiedSnap = Interop.ToSnapshot emptiedRaid
    let groundTarget = Vec3.create -3.2f 0.0f -6.4f

    let loadCtx = AssemblyLoadContext("StayBehindIss15RightClickTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let candidateType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let outcomeType = cmdType.GetNestedType("RightClickStepOutcome", BindingFlags.Public)
        let resolveHit = cmdType.GetMethod("ResolveRightClickHit", BindingFlags.Public ||| BindingFlags.Static)
        let tryResolve = cmdType.GetMethod("TryResolveRightClickCommand", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(candidateType)
        Assert.NotNull(outcomeType)
        Assert.NotNull(resolveHit)
        Assert.NotNull(tryResolve)

        let makeCandidate (layer: uint32) (hasBergen: bool) (hasLoot: bool) (lootId: string) (actorId: string) (pt: Vec3) =
            Activator.CreateInstance(candidateType, [| box layer; box hasBergen; box hasLoot; box lootId; box actorId; box pt |])

        let mkArr (items: obj[]) =
            let arr = Array.CreateInstance(candidateType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr

        let shedHit = makeCandidate 32u false true "loot-shed" null (Vec3.create -3.0f 0.0f -6.6f)
        let missingHit = makeCandidate 32u false true "loot-missing" null (Vec3.create -3.0f 0.0f -6.6f)
        let terrainHit = makeCandidate 1u false false null null groundTarget
        let obstacleHit = makeCandidate 4u false false null null groundTarget
        let bergenHit = makeCandidate 32u true false null null groundTarget

        let invokeStep (snap: SimulationSnapshotDto) (cand: obj) =
            let args : obj[] = [| box snap; box "soldier-1"; cand; null |]
            let res = Convert.ToInt32(resolveHit.Invoke(null, args))
            res, args.[3] :?> PlayerCommandDto

        let invokeSeq (snap: SimulationSnapshotDto) (cands: obj[]) =
            let args : obj[] = [| box snap; box "soldier-1"; box (mkArr cands); null |]
            let ok = tryResolve.Invoke(null, args) :?> bool
            ok, args.[3] :?> PlayerCommandDto

        // Active loot node issues Interact
        let activeOutcome, activeCmd = invokeStep activeSnap shedHit
        Assert.Equal(1, activeOutcome)
        Assert.Equal(PlayerCommandKind.Interact, activeCmd.Kind)
        Assert.Equal("loot-shed", activeCmd.TargetId)
        let okActive, seqActiveCmd = invokeSeq activeSnap [| shedHit; terrainHit |]
        Assert.True(okActive)
        Assert.Equal(PlayerCommandKind.Interact, seqActiveCmd.Kind)

        // Emptied or removed loot collider returns FallThrough (2) and resolves to ground MoveSoldier
        let emptiedOutcome, _ = invokeStep emptiedSnap shedHit
        Assert.Equal(2, emptiedOutcome)
        let okEmptied, seqEmptiedCmd = invokeSeq emptiedSnap [| shedHit; terrainHit |]
        Assert.True(okEmptied)
        Assert.Equal(PlayerCommandKind.MoveSoldier, seqEmptiedCmd.Kind)
        Assert.Equal(groundTarget, seqEmptiedCmd.Destination)

        let missingOutcome, _ = invokeStep emptiedSnap missingHit
        Assert.Equal(2, missingOutcome)
        let okMissing, seqMissingCmd = invokeSeq emptiedSnap [| missingHit; terrainHit |]
        Assert.True(okMissing)
        Assert.Equal(PlayerCommandKind.MoveSoldier, seqMissingCmd.Kind)
        Assert.Equal(groundTarget, seqMissingCmd.Destination)

        // Emptied loot collider over obstacle rejects, and non-extractable bergen cache rejects without fallthrough
        let okObs, _ = invokeSeq emptiedSnap [| shedHit; obstacleHit |]
        Assert.False(okObs)
        let okBergen, _ = invokeSeq activeSnap [| bergenHit; terrainHit |]
        Assert.False(okBergen)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_22_Left_and_right_click_resolve_soldiers_spotted_enemies_and_downed_allies_occluded_behind_buildings`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let cmdText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    Assert.Contains("LeftClickCollisionMask", cmdText)
    Assert.Contains("allowCutawayBuildingInteriorEntry", cmdText)

    let baseRaid = Interop.BeginRaid(Interop.CreateNewOperation())
    let spottedPatrolId = "patrol-1"
    let unspottedPatrolId = "patrol-2"
    let deadPatrolId = "patrol-3"
    let seededPatrol =
        baseRaid.Patrol
        |> Map.map (fun (ActorId pid) p ->
            if pid = spottedPatrolId then { p with Hp = 60; IsSpotted = true }
            elif pid = unspottedPatrolId then { p with Hp = 60; IsSpotted = false }
            elif pid = deadPatrolId then { p with Hp = 0; IsSpotted = true }
            else p)
    let seededSoldiers =
        baseRaid.Soldiers
        |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 }))
    let raidWithActors =
        { baseRaid with
            Patrol = seededPatrol
            Soldiers = seededSoldiers
            FirstAidKits = 2 }
    let snapWithKits = Interop.ToSnapshot raidWithActors
    let snapNoKits = Interop.ToSnapshot { raidWithActors with FirstAidKits = 0 }
    let groundTarget = Vec3.create 4.0f 0.0f -8.0f

    let loadCtx = AssemblyLoadContext("StayBehindIss22OcclusionTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let leftMaskField = cmdType.GetField("LeftClickCollisionMask", BindingFlags.Public ||| BindingFlags.Static)
        let obsMaskField = cmdType.GetField("ObstacleCollisionLayer", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(leftMaskField)
        Assert.NotNull(obsMaskField)
        let leftMask = leftMaskField.GetRawConstantValue() :?> uint32
        let obsMask = obsMaskField.GetRawConstantValue() :?> uint32
        Assert.Equal(3u, leftMask)
        Assert.Equal(0u, leftMask &&& obsMask)

        let leftCandType = cmdType.GetNestedType("LeftClickHitCandidate", BindingFlags.Public)
        let tryLeft = cmdType.GetMethod("TryResolveLeftClickSelection", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(leftCandType)
        Assert.NotNull(tryLeft)

        let mkLeft (layer: uint32) (actorId: string) =
            Activator.CreateInstance(leftCandType, [| box layer; box actorId |])
        let mkLeftArr (items: obj[]) =
            let arr = Array.CreateInstance(leftCandType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr
        let invokeLeft (snap: SimulationSnapshotDto) (cands: obj[]) =
            let args : obj[] = [| box snap; box (mkLeftArr cands); null |]
            let ok = tryLeft.Invoke(null, args) :?> bool
            ok, args.[2] :?> string

        let lObs = mkLeft 4u null
        let lTerrain = mkLeft 1u null
        let lS1 = mkLeft 2u "soldier-1"
        let lS2Down = mkLeft 2u "soldier-2"

        // Left-click selects living soldier behind building, even past a downed soldier
        let okS1BehindObs, selS1 = invokeLeft snapWithKits [| lObs; lS1; lTerrain |]
        Assert.True(okS1BehindObs)
        Assert.Equal("soldier-1", selS1)

        let okS1BehindDowned, selS1b = invokeLeft snapWithKits [| lObs; lS2Down; lS1; lTerrain |]
        Assert.True(okS1BehindDowned)
        Assert.Equal("soldier-1", selS1b)

        // Downed soldier alone or empty building clears selection
        let okDownedOnly, selDowned = invokeLeft snapWithKits [| lObs; lS2Down; lTerrain |]
        Assert.False(okDownedOnly)
        Assert.Null(selDowned)

        let okEmptyObs, selEmpty = invokeLeft snapWithKits [| lObs; lTerrain |]
        Assert.False(okEmptyObs)
        Assert.Null(selEmpty)

        // Terrain in front of soldier blocks selection
        let okBehindTerrain, selTerrain = invokeLeft snapWithKits [| lTerrain; lS1 |]
        Assert.False(okBehindTerrain)
        Assert.Null(selTerrain)

        // Right-click occlusion tests
        let rightCandType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let tryRight = cmdType.GetMethod("TryResolveRightClickCommand", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(rightCandType)
        Assert.NotNull(tryRight)

        let mkRight (layer: uint32) (hasBergen: bool) (hasLoot: bool) (lootId: string) (actorId: string) (pt: Vec3) =
            Activator.CreateInstance(rightCandType, [| box layer; box hasBergen; box hasLoot; box lootId; box actorId; box pt |])
        let mkRightArr (items: obj[]) =
            let arr = Array.CreateInstance(rightCandType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr
        let invokeRight (snap: SimulationSnapshotDto) (cands: obj[]) =
            let args : obj[] = [| box snap; box "soldier-1"; box (mkRightArr cands); null |]
            let ok = tryRight.Invoke(null, args) :?> bool
            ok, args.[3] :?> PlayerCommandDto

        let rObs = mkRight 4u false false null null groundTarget
        let rTerrain = mkRight 1u false false null null groundTarget
        let rSpottedPatrol = mkRight 8u false false null spottedPatrolId groundTarget
        let rUnspottedPatrol = mkRight 8u false false null unspottedPatrolId groundTarget
        let rDeadPatrol = mkRight 8u false false null deadPatrolId groundTarget
        let rDownedAlly = mkRight 2u false false null "soldier-2" groundTarget
        let rLivingAlly = mkRight 2u false false null "soldier-3" groundTarget
        let rActiveLoot = mkRight 32u false true "loot-shed" null groundTarget

        // Spotted living enemy behind building -> Attack
        let okAttack, cmdAttack = invokeRight snapWithKits [| rObs; rSpottedPatrol; rTerrain |]
        Assert.True(okAttack)
        Assert.Equal(PlayerCommandKind.AttackTarget, cmdAttack.Kind)
        Assert.Equal(spottedPatrolId, cmdAttack.TargetId)

        // Unspotted or dead enemy behind building -> rejected, does NOT attack or move onto terrain behind building
        let okUnspotted, _ = invokeRight snapWithKits [| rObs; rUnspottedPatrol; rTerrain |]
        Assert.False(okUnspotted)
        let okDead, _ = invokeRight snapWithKits [| rObs; rDeadPatrol; rTerrain |]
        Assert.False(okDead)

        // Downed ally behind building -> Revive when kits > 0, rejected when kits = 0
        let okRevive, cmdRevive = invokeRight snapWithKits [| rObs; rDownedAlly; rTerrain |]
        Assert.True(okRevive)
        Assert.Equal(PlayerCommandKind.Revive, cmdRevive.Kind)
        Assert.Equal("soldier-2", cmdRevive.TargetId)

        let okReviveNoKits, _ = invokeRight snapNoKits [| rObs; rDownedAlly; rTerrain |]
        Assert.False(okReviveNoKits)

        // Living ally behind building does not shadow spotted enemy behind them
        let okBehindAlly, cmdBehindAlly = invokeRight snapWithKits [| rObs; rLivingAlly; rSpottedPatrol; rTerrain |]
        Assert.True(okBehindAlly)
        Assert.Equal(PlayerCommandKind.AttackTarget, cmdBehindAlly.Kind)
        Assert.Equal(spottedPatrolId, cmdBehindAlly.TargetId)

        // Active loot behind building fence -> Interact
        let okLoot, cmdLoot = invokeRight snapWithKits [| rObs; rActiveLoot; rTerrain |]
        Assert.True(okLoot)
        Assert.Equal(PlayerCommandKind.Interact, cmdLoot.Kind)
        Assert.Equal("loot-shed", cmdLoot.TargetId)

        // Solid building with no target behind -> rejected (does NOT move behind building)
        let okSolidObs, _ = invokeRight snapWithKits [| rObs; rTerrain |]
        Assert.False(okSolidObs)

        // Normal open ground click -> MoveSoldier
        let okOpenGround, cmdMove = invokeRight snapWithKits [| rTerrain |]
        Assert.True(okOpenGround)
        Assert.Equal(PlayerCommandKind.MoveSoldier, cmdMove.Kind)
        Assert.Equal(groundTarget, cmdMove.Destination)
    finally
        loadCtx.Unload()
