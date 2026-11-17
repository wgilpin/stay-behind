module StayBehind.Core.Tests.CalibreScarcityTests

open System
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

let private emptySensors : SensorSnapshotDto =
    SensorSnapshotDto(Array.empty, Array.empty, Array.empty, Array.empty)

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
let ``Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo`` () =
    // 1. AC-1: TrackAmmo = true deducts 1 round per ShotFired for both Nato556 and Ru545 and suppresses fire at 0 (DRY)
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            TrackAmmo = true
            SoldierWeaponCooldownSeconds = 0.25f
            WeaponCooldownSeconds = 999.0f
            InitialRoe = SquadRoe.WeaponsFree
            PatrolHp = 5000
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -1.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 1.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -6.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    Assert.True(seeded.TrackAmmo)

    let mutable sim =
        { seeded with
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with EquippedCalibre = RifleCalibre.Nato556; AmmoRounds = 2; WeaponCooldown = 0.0f }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with EquippedCalibre = RifleCalibre.Ru545; AmmoRounds = 1; WeaponCooldown = 0.0f })) }

    let mutable s1Shots = 0
    let mutable s2Shots = 0
    for _ in 1 .. 6 do
        let stepRes = Interop.Step sim 0.3f Array.empty (fullLosSensorsFor sim)
        sim <- stepRes.State
        for ev in stepRes.Events do
            if ev.Kind = SimEventKind.ShotFired then
                if ev.ActorId = "soldier-1" then s1Shots <- s1Shots + 1
                elif ev.ActorId = "soldier-2" then s2Shots <- s2Shots + 1

    Assert.Equal(2, s1Shots)
    Assert.Equal(1, s2Shots)
    Assert.Equal(0, sim.Soldiers.[ActorId "soldier-1"].AmmoRounds)
    Assert.Equal(0, sim.Soldiers.[ActorId "soldier-2"].AmmoRounds)

    let snapAfterDry = Interop.ToSnapshot sim
    let s1Snap = snapAfterDry.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Snap = snapAfterDry.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(RifleCalibre.Nato556, s1Snap.EquippedCalibre)
    Assert.Equal(0, s1Snap.AmmoRounds)
    Assert.Equal(RifleCalibre.Ru545, s2Snap.EquippedCalibre)
    Assert.Equal(0, s2Snap.AmmoRounds)

    // 2. AC-1 HUD: TacticalHud.tscn + TacticalHud.cs expose calibre, round count, and DRY at 0 while preserving mouse_filter = 2
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let hudTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    Assert.Contains("SelectedAmmoLabel", hudTscn)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscn) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) && nodeType <> "Button" then
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) must retain mouse_filter = 2")

    let loadCtx, asm = loadStayBehindAssembly "StayBehindCalibreHudTest"
    try
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        Assert.NotNull(hudType.GetProperty("SelectedAmmoText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetMethod("GetSoldierAmmoRounds", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetMethod("GetSoldierEquippedCalibre", BindingFlags.Public ||| BindingFlags.Instance))

        let formatSelectedAmmo = hudType.GetMethod("FormatSelectedAmmoText", BindingFlags.Public ||| BindingFlags.Static)
        let formatRosterAmmo = hudType.GetMethod("FormatAmmoReadout", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSelectedAmmo)
        Assert.NotNull(formatRosterAmmo)

        let dryText = formatSelectedAmmo.Invoke(null, [| box s1Snap |]) :?> string
        Assert.Contains("5.56", dryText)
        Assert.Contains("DRY", dryText)

        let loadedS2 = { s2Snap with AmmoRounds = 18 }
        let loadedText = formatSelectedAmmo.Invoke(null, [| box loadedS2 |]) :?> string
        Assert.Contains("5.45", loadedText)
        Assert.Contains("18", loadedText)
        Assert.DoesNotContain("DRY", loadedText)

        let rosterDry = formatRosterAmmo.Invoke(null, [| box s2Snap |]) :?> string
        Assert.Contains("5.45", rosterDry)
        Assert.Contains("DRY", rosterDry)
    finally
        loadCtx.Unload()

    // 3. AC-2: Timed OrderInteract field ammo top-up (cap 90), surplus packing, mismatched-calibre packing, and Meds -> FirstAidKits
    let baseRaid = Operation.beginRaid (Operation.createNew ())
    let interactPos = Vec3.create 2.0f 0.0f 2.0f

    // 3a. Fighting Order soldier with 75 5.56mm rounds loots crate with 30x Ammo556 + 15x Ammo545:
    //     takes 15 into personal ammo (75 -> 90), packs 15 surplus Ammo556 into PocketItem, leaves Ammo545 in node.
    let nodeAmmoMix : LootNode =
        { Id = NodeId "node-ammo-mix"
          Kind = LootNodeKind.Container
          Position = interactPos
          Label = "Ammo Crate"
          Contents =
            [ { Kind = SupplyKind.Ammo556; Quantity = 30 }
              { Kind = SupplyKind.Ammo545; Quantity = 15 } ]
          SearchDurationSeconds = 1.0f
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }

    let fightingRaid =
        { baseRaid with
            Patrol = Map.empty
            LootNodes = Map.ofList [ nodeAmmoMix.Id, nodeAmmoMix ]
            Soldiers =
                baseRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with
                            Position = interactPos
                            CarryingBergen = false
                            PocketItem = None
                            CarriedBergenLoot = []
                            EquippedCalibre = RifleCalibre.Nato556
                            AmmoRounds = 75 }
                    else
                        s) }

    let stepFighting = Interop.Step fightingRaid 1.1f [| PlayerCommandDto.Interact("soldier-1", "node-ammo-mix") |] emptySensors
    let s1AfterMix = stepFighting.State.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(Logistics.PersonalCarryAmmoCap, s1AfterMix.AmmoRounds)
    Assert.Equal(Some { Kind = SupplyKind.Ammo556; Quantity = 15 }, s1AfterMix.PocketItem)
    Assert.Equal<SupplyBundle list>(
        [ { Kind = SupplyKind.Ammo545; Quantity = 15 } ],
        stepFighting.State.LootNodes.[NodeId "node-ammo-mix"].Contents)

    // 3b. Fighting Order Nato556 soldier loots patrol corpse (15x Ammo545 + 1x Rifle545):
    //     mismatched Ammo545 packs into PocketItem without modifying AmmoRounds; heavy Rifle545 remains in corpse.
    let corpseNode = Logistics.createCorpseLootNode (ActorId "patrol-1") interactPos
    let corpseRaid =
        { baseRaid with
            Patrol = Map.empty
            LootNodes = Map.ofList [ corpseNode.Id, corpseNode ]
            Soldiers =
                baseRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with
                            Position = interactPos
                            CarryingBergen = false
                            PocketItem = None
                            CarriedBergenLoot = []
                            EquippedCalibre = RifleCalibre.Nato556
                            AmmoRounds = 25 }
                    else
                        s) }

    let stepCorpse = Interop.Step corpseRaid 2.1f [| PlayerCommandDto.Interact("soldier-1", NodeId.value corpseNode.Id) |] emptySensors
    let s1AfterCorpse = stepCorpse.State.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(25, s1AfterCorpse.AmmoRounds)
    Assert.Equal(Some { Kind = SupplyKind.Ammo545; Quantity = 15 }, s1AfterCorpse.PocketItem)
    Assert.Equal<SupplyBundle list>(
        [ { Kind = SupplyKind.Rifle545; Quantity = 1 } ],
        stepCorpse.State.LootNodes.[corpseNode.Id].Contents)

    // 3c. Bergen-wearing Nato556 soldier with 80 rounds loots 25x Ammo556 + 15x Ammo545 + 2x Meds:
    //     AmmoRounds tops up 80 -> 90, surplus 15x Ammo556 + 15x Ammo545 + 2x Meds pack into CarriedBergenLoot,
    //     and FirstAidKits increments by 2 (2 -> 4).
    let nodeSupplies : LootNode =
        { Id = NodeId "node-supplies"
          Kind = LootNodeKind.Container
          Position = interactPos
          Label = "Aid & Ammo"
          Contents =
            [ { Kind = SupplyKind.Ammo556; Quantity = 25 }
              { Kind = SupplyKind.Ammo545; Quantity = 15 }
              { Kind = SupplyKind.Meds; Quantity = 2 } ]
          SearchDurationSeconds = 1.0f
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }

    let bergenRaid =
        { baseRaid with
            Patrol = Map.empty
            FirstAidKits = 2
            LootNodes = Map.ofList [ nodeSupplies.Id, nodeSupplies ]
            Soldiers =
                baseRaid.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with
                            Position = interactPos
                            CarryingBergen = true
                            PocketItem = None
                            CarriedBergenLoot = []
                            EquippedCalibre = RifleCalibre.Nato556
                            AmmoRounds = 80 }
                    else
                        s) }

    let stepBergen = Interop.Step bergenRaid 1.1f [| PlayerCommandDto.Interact("soldier-1", "node-supplies") |] emptySensors
    let s1AfterBergen = stepBergen.State.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(90, s1AfterBergen.AmmoRounds)
    Assert.Equal(4, stepBergen.State.FirstAidKits)
    Assert.Equal<SupplyBundle list>(
        [ { Kind = SupplyKind.Ammo556; Quantity = 15 }
          { Kind = SupplyKind.Ammo545; Quantity = 15 }
          { Kind = SupplyKind.Meds; Quantity = 2 } ],
        s1AfterBergen.CarriedBergenLoot)
    Assert.Empty(stepBergen.State.LootNodes.[NodeId "node-supplies"].Contents)

[<Fact>]
let ``Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock`` () =
    // 1. AC-3: Fresh operation initializes scarce finite SupplyStock and allocates evenly across living soldiers
    let fresh = Operation.createNew ()
    Assert.Equal(120, fresh.Supplies.Ammo556)
    Assert.Equal(0, fresh.Supplies.Ammo545)
    Assert.Equal(0, fresh.Supplies.Rifles545)
    Assert.Equal(Combat.DefaultFirstAidKits, fresh.Supplies.Meds)
    Assert.Equal(Logistics.DefaultStartingRations, fresh.Supplies.Rations)
    Assert.Equal(Logistics.DefaultStartingFuel, fresh.Supplies.Fuel)
    Assert.Equal(Logistics.DefaultStartingDroneBatteries, fresh.Supplies.DroneBatteries)
    Assert.Equal(0, fresh.Supplies.DemolitionParts)
    Assert.Equal(0, fresh.Supplies.RelayCodes)

    let freshSnap = Interop.ToOperationSnapshot fresh
    Assert.Equal(Combat.DefaultFirstAidKits, freshSnap.FirstAidKits)
    Assert.Equal(120, freshSnap.Supplies.Ammo556)

    let freshRaid = Operation.beginRaid fresh
    Assert.True(freshRaid.TrackAmmo)
    Assert.Equal(2, freshRaid.FirstAidKits)
    for idNum in 1 .. 4 do
        let s = freshRaid.Soldiers.[ActorId $"soldier-{idNum}"]
        Assert.Equal(RifleCalibre.Nato556, s.EquippedCalibre)
        Assert.Equal(30, s.AmmoRounds)

    // 2. AC-3 & AC-4: Mixed calibre allocation (cap 60/soldier), Victory recovery + KIA Ru545 rifle loss
    let customOp =
        { fresh with
            Supplies =
                { Logistics.emptySupplyStock with
                    Ammo556 = 250
                    Ammo545 = 45
                    Rifles545 = 2
                    Meds = 2
                    Rations = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 })) }

    let customRaid = Operation.beginRaid customOp
    // 2 Nato556 soldiers get 60 each (120 allocated, 130 unallocated); 2 Ru545 soldiers split 45 -> 23 & 22 (0 unallocated)
    Assert.Equal(60, customRaid.Soldiers.[ActorId "soldier-1"].AmmoRounds)
    Assert.Equal(60, customRaid.Soldiers.[ActorId "soldier-2"].AmmoRounds)
    Assert.Equal(RifleCalibre.Ru545, customRaid.Soldiers.[ActorId "soldier-3"].EquippedCalibre)
    Assert.Equal(RifleCalibre.Ru545, customRaid.Soldiers.[ActorId "soldier-4"].EquippedCalibre)
    Assert.Equal(45, customRaid.Soldiers.[ActorId "soldier-3"].AmmoRounds + customRaid.Soldiers.[ActorId "soldier-4"].AmmoRounds)

    // Simulate Victory:
    // - soldier-1 spent 10 rounds (50 left), carries 1x Batteries in bergen + 1x RelayCodes in pocket
    // - soldier-2 spent 5 rounds (55 left), looted 1x Meds into CarriedBergenLoot (incrementing FirstAidKits to 3, LootedMedsIntoKits to 1), then revived someone (-1 kit -> 2 left)
    // - soldier-3 (Ru545) spent 3 rounds (20 left), carries 1x Ammo545 (15) in pocket
    // - soldier-4 (Ru545) is KIA (lost) with 22 rounds + carried 5.45mm rifle -> Rifles545 decrements by 1
    // - CachedBergenLoot holds 2x Rations, 1x Fuel, 1x Rifle545, 1x DemoParts
    let victoryRaid =
        { customRaid with
            FirstAidKits = 2
            LootedMedsIntoKits = 1
            CachedBergenLoot =
                [ { Kind = SupplyKind.Rations; Quantity = 2 }
                  { Kind = SupplyKind.Fuel; Quantity = 1 }
                  { Kind = SupplyKind.Rifle545; Quantity = 1 }
                  { Kind = SupplyKind.DemoParts; Quantity = 1 } ]
            Soldiers =
                customRaid.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 50
                        CarriedBergenLoot = [ { Kind = SupplyKind.Batteries; Quantity = 1 } ]
                        PocketItem = Some { Kind = SupplyKind.RelayCodes; Quantity = 1 } }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 55
                        CarriedBergenLoot = [ { Kind = SupplyKind.Meds; Quantity = 1 } ] }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 20
                        PocketItem = Some { Kind = SupplyKind.Ammo545; Quantity = 15 } }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        AmmoRounds = 22
                        CarriedBergenLoot = [ { Kind = SupplyKind.Fuel; Quantity = 3 } ] }))
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ], [ ActorId "soldier-4" ]) }

    let opAfterVictory = Operation.resolveRaid customOp victoryRaid
    // 130 unallocated + 50 + 55 = 235 Ammo556
    Assert.Equal(235, opAfterVictory.Supplies.Ammo556)
    // 0 unallocated + 20 unspent + 15 pocket = 35 Ammo545
    Assert.Equal(35, opAfterVictory.Supplies.Ammo545)
    // 2 starting Rifles545 + 1 looted Rifle545 - 1 lost on KIA soldier-4 = 2
    Assert.Equal(2, opAfterVictory.Supplies.Rifles545)
    // 2 starting Meds + 1 looted Meds - 1 revive used = 2 (no double-counting!)
    Assert.Equal(2, opAfterVictory.Supplies.Meds)
    Assert.Equal(2, opAfterVictory.FirstAidKits)
    Assert.Equal(3, opAfterVictory.Supplies.Rations)
    Assert.Equal(1, opAfterVictory.Supplies.Fuel)
    Assert.Equal(1, opAfterVictory.Supplies.DroneBatteries)
    Assert.Equal(1, opAfterVictory.Supplies.DemolitionParts)
    Assert.Equal(1, opAfterVictory.Supplies.RelayCodes)

    // 3. AC-4: RetreatedMapEdge forfeits CachedBergenLoot, CarriedBergenLoot, and shared bergen FirstAidKits,
    //    keeping only retreated survivors' unspent AmmoRounds + PocketItems and decrementing Rifles545 for KIA Ru545 soldiers.
    let opForRetreat =
        { fresh with
            Supplies =
                { Logistics.emptySupplyStock with
                    Ammo556 = 200
                    Ammo545 = 30
                    Rifles545 = 2
                    Meds = 2 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 })) }

    let retreatStart = Operation.beginRaid opForRetreat
    // 2 Nato556 get 60 each (120 allocated, 80 unallocated); 2 Ru545 get 15 each (30 allocated, 0 unallocated)
    let retreatedRaid =
        { retreatStart with
            FirstAidKits = 2
            CachedBergenLoot =
                [ { Kind = SupplyKind.Rations; Quantity = 4 }
                  { Kind = SupplyKind.Rifle545; Quantity = 1 } ]
            Soldiers =
                retreatStart.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 40
                        CarriedBergenLoot = [ { Kind = SupplyKind.Fuel; Quantity = 2 } ]
                        PocketItem = Some { Kind = SupplyKind.Meds; Quantity = 1 } }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 50
                        PocketItem = Some { Kind = SupplyKind.Batteries; Quantity = 2 } }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        AmmoRounds = 12
                        PocketItem = Some { Kind = SupplyKind.Ammo545; Quantity = 10 } }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        AmmoRounds = 15
                        PocketItem = Some { Kind = SupplyKind.RelayCodes; Quantity = 1 } }))
            Outcome = RetreatedMapEdge([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ], [ ActorId "soldier-4" ]) }

    let opAfterRetreat = Operation.resolveRaid opForRetreat retreatedRaid
    // 80 unallocated + 40 + 50 = 170 Ammo556
    Assert.Equal(170, opAfterRetreat.Supplies.Ammo556)
    // 0 unallocated + 12 unspent + 10 pocket = 22 Ammo545
    Assert.Equal(22, opAfterRetreat.Supplies.Ammo545)
    // 2 starting Rifles545 - 1 lost on KIA soldier-4 (looted Rifle545 in cache was forfeited) = 1
    Assert.Equal(1, opAfterRetreat.Supplies.Rifles545)
    // Shared FirstAidKits (2) forfeited; only soldier-1's PocketItem Meds (1) survives
    Assert.Equal(1, opAfterRetreat.Supplies.Meds)
    Assert.Equal(1, opAfterRetreat.FirstAidKits)
    Assert.Equal(0, opAfterRetreat.Supplies.Rations)
    Assert.Equal(0, opAfterRetreat.Supplies.Fuel)
    Assert.Equal(2, opAfterRetreat.Supplies.DroneBatteries)
    Assert.Equal(0, opAfterRetreat.Supplies.RelayCodes)

[<Fact>]
let ``Legacy_Slice1_constructors_default_to_TrackAmmo_false_preserving_sustained_firefights`` () =
    let s0 = Interop.CreateScenario(Interop.DefaultConfig())
    let s1 = Interop.CreatePatrolScenario(Interop.DefaultPatrolConfig())
    let s2 = Interop.CreateCombatScenario(Interop.DefaultCombatConfig())
    let s3 = Interop.CreatePatrolAiScenario(Interop.DefaultPatrolAiConfig())
    let s4 = Interop.CreateSurvivalScenario(Interop.DefaultSurvivalConfig())
    let defaultCfg = Interop.DefaultSlice1Config()
    let s5 = Interop.CreateSlice1Scenario(defaultCfg)

    Assert.False(defaultCfg.TrackAmmo)
    for st in [ s0; s1; s2; s3; s4; s5 ] do
        Assert.False(st.TrackAmmo)

    // Even with AmmoRounds = 0, TrackAmmo = false allows sustained firing indefinitely without depletion
    let mutable combatSim =
        { s5 with
            Roe = SquadRoe.WeaponsFree
            Soldiers = s5.Soldiers |> Map.map (fun _ s -> { s with AmmoRounds = 0 })
            Patrol =
                s5.Patrol
                |> Map.map (fun id p ->
                    if id = ActorId "patrol-1" then
                        { p with Position = Vec3.add s5.Soldiers.[ActorId "soldier-1"].Position (Vec3.create 4.0f 0.0f 0.0f); Hp = 5000 }
                    else
                        { p with Hp = 0 }) }

    let mutable shots = 0
    for _ in 1 .. 15 do
        let stepRes = Interop.Step combatSim 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (fullLosSensorsFor combatSim)
        combatSim <- stepRes.State
        shots <- shots + (stepRes.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1") |> Array.length)

    Assert.True(shots >= 8, $"Expected unrestricted legacy Slice 1 firing when TrackAmmo = false, got {shots}")
