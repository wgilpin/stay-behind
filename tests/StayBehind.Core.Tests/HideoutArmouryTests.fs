module StayBehind.Core.Tests.HideoutArmouryTests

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

let private stepToPosition (state: SimulationState) (actorId: string) (target: Vec3) (maxTicks: int) : SimulationState =
    let mutable current = state
    let mutable ticks = 0
    while current.Outcome = InProgress && ticks < maxTicks do
        let soldier = current.Soldiers.[ActorId actorId]
        let delta = Vec3.sub target soldier.Position
        let dist = Vec3.length delta
        if dist <= 0.6f then
            ticks <- maxTicks
        else
            ticks <- ticks + 1
            let steer = Vec3.normalize delta
            let cmds =
                if ticks = 1 then
                    [| PlayerCommandDto.Move(actorId, target) |]
                else
                    Array.empty
            let stepRes = Interop.Step current 0.5f cmds (SensorSnapshotDto([| { ActorId = actorId; Steer = steer } |]))
            current <- stepRes.State
    current

[<Fact>]
let ``ToggleSoldierCalibre_enforces_available_Rifles545_pool_and_ignores_dead_soldiers`` () =
    let fresh = Operation.createNew ()
    Assert.Equal(0, fresh.Supplies.Rifles545)
    Assert.Equal(0, Operation.availableRifles545 fresh)

    // With 0 captured 5.45mm rifles, toggling a living soldier leaves OperationState unchanged
    let noRifleAttempt = Operation.toggleSoldierCalibre (ActorId "soldier-1") fresh
    Assert.Equal(fresh, noRifleAttempt)
    Assert.Equal(RifleCalibre.Nato556, noRifleAttempt.Roster.[ActorId "soldier-1"].EquippedCalibre)

    // With 1 captured 5.45mm rifle and soldier-4 KIA, living soldier-1 can equip Ru545
    let oneRifleOp : OperationState =
        { fresh with
            Supplies = { fresh.Supplies with Rifles545 = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

    Assert.Equal(1, Operation.availableRifles545 oneRifleOp)

    // Dead soldier cannot be toggled even with a spare rifle available
    let deadAttempt = Interop.ToggleSoldierCalibre "soldier-4" oneRifleOp
    Assert.Equal(oneRifleOp, deadAttempt)

    // Living soldier-1 swaps Nato556 -> Ru545, consuming the 1 unassigned 5.45mm rifle
    let s1On545 = Interop.ToggleSoldierCalibre "soldier-1" oneRifleOp
    Assert.Equal(RifleCalibre.Ru545, s1On545.Roster.[ActorId "soldier-1"].EquippedCalibre)
    Assert.Equal(0, Operation.availableRifles545 s1On545)

    // With 0 unassigned 5.45mm rifles remaining, soldier-2 cannot swap onto Ru545
    let s2Blocked = Operation.toggleSoldierCalibre (ActorId "soldier-2") s1On545
    Assert.Equal(s1On545, s2Blocked)
    Assert.Equal(RifleCalibre.Nato556, s2Blocked.Roster.[ActorId "soldier-2"].EquippedCalibre)

    // Toggling soldier-1 back Ru545 -> Nato556 succeeds unconditionally and frees the 5.45mm rifle
    let s1BackTo556 = Interop.ToggleSoldierCalibre "soldier-1" s1On545
    Assert.Equal(RifleCalibre.Nato556, s1BackTo556.Roster.[ActorId "soldier-1"].EquippedCalibre)
    Assert.Equal(1, Operation.availableRifles545 s1BackTo556)

    // Now soldier-2 can swap onto the freed 5.45mm rifle
    let s2On545 = Operation.toggleSoldierCalibre (ActorId "soldier-2") s1BackTo556
    Assert.Equal(RifleCalibre.Ru545, s2On545.Roster.[ActorId "soldier-2"].EquippedCalibre)
    Assert.Equal(0, Operation.availableRifles545 s2On545)

    // Unknown actorId and defeated operation leave OperationState unchanged
    Assert.Equal(s2On545, Interop.ToggleSoldierCalibre "soldier-99" s2On545)
    let defeatedOp = { s2On545 with Outcome = OperationOutcome.OperationDefeat }
    Assert.Equal(defeatedOp, Operation.toggleSoldierCalibre (ActorId "soldier-2") defeatedOp)

[<Fact>]
let ``HideoutScreen_renders_SupplyStock_and_toggles_living_soldiers_between_556_and_captured_545_rifles_into_next_raid`` () =
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. Verify HideoutScreen.tscn includes StockpileSummaryLabel and CalibreButton0..3 while preserving Phase 01 nodes & mouse_filter = 2 on new non-button Controls
    Assert.Contains("""[node name="StockpileSummaryLabel" type="Label" """, tscnText)
    for i in 0 .. 3 do
        Assert.Contains($"""[node name="RosterRow{i}" type="Label" """, tscnText)
        let btnRx = Regex($"""\[node name="CalibreButton{i}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let btnMatch = btnRx.Match(tscnText)
        Assert.True(btnMatch.Success, $"Expected CalibreButton{i} Button in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 0", btnMatch.Value)

    for nodeName in
        [ "StockpilePanel"
          "StockpileStack"
          "StockpileHeaderLabel"
          "StockpileSummaryLabel"
          "RosterSlot0"
          "RosterSlot1"
          "RosterSlot2"
          "RosterSlot3" ] do
        let nodeRx = Regex($"""\[node name="{nodeName}" type="[^"]+"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = nodeRx.Match(tscnText)
        Assert.True(m.Success, $"Expected {nodeName} node in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 2", m.Value)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindHideoutArmouryTest"
    try
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        Assert.NotNull(sessionType.GetMethod("ToggleSoldierCalibre", [| typeof<string> |]))
        Assert.NotNull(sessionType.GetMethod("ToggleSoldierCalibre", [| typeof<int> |]))
        Assert.NotNull(controllerType.GetMethod("ToggleSoldierCalibre", [| typeof<int> |]))

        let baseOp = Operation.createNew ()
        let seededOp : OperationState =
            { baseOp with
                Supplies =
                    { baseOp.Supplies with
                        Rations = 3
                        Fuel = 2
                        Meds = 4
                        DroneBatteries = 1
                        Ammo556 = 75
                        Ammo545 = 30
                        Rifles545 = 1 }
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

        let opCtor = coordType.GetConstructor([| typeof<OperationState> |])
        let coord = opCtor.Invoke([| box seededOp |])

        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let toggleByString = coordType.GetMethod("ToggleSoldierCalibre", [| typeof<string> |])
        let toggleByIndex = coordType.GetMethod("ToggleSoldierCalibre", [| typeof<int> |])
        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        let snap1 = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(3, snap1.Rations)
        Assert.Equal(2, snap1.Fuel)
        Assert.Equal(4, snap1.Meds)
        Assert.Equal(1, snap1.DroneBatteries)
        Assert.Equal(75, snap1.Ammo556)
        Assert.Equal(30, snap1.Ammo545)
        Assert.Equal(1, snap1.Rifles545)
        Assert.Equal(1, snap1.AvailableRifles545)
        Assert.Equal(RifleCalibre.Nato556, snap1.Roster.[0].EquippedCalibre)

        let vm1 = buildVmMethod.Invoke(null, [| box snap1 |])
        let stockpileText1 = vmType.GetProperty("StockpileSummaryText").GetValue(vm1) :?> string
        Assert.Contains("RATIONS: 3", stockpileText1)
        Assert.Contains("FUEL: 2", stockpileText1)
        Assert.Contains("MEDS: 4", stockpileText1)
        Assert.Contains("BATTERIES: 1", stockpileText1)
        Assert.Contains("5.56MM: 75", stockpileText1)
        Assert.Contains("5.45MM: 30", stockpileText1)
        Assert.Contains("5.45 RIFLES: 1/1", stockpileText1)

        let rows1 = vmType.GetProperty("RosterRows").GetValue(vm1) :?> string[]
        Assert.Equal("soldier-1 | HP 100/100", rows1.[0])
        Assert.Equal("soldier-4 | KIA", rows1.[3])

        let btnTexts1 = vmType.GetProperty("CalibreButtonTexts").GetValue(vm1) :?> string[]
        let btnEnabled1 = vmType.GetProperty("CalibreButtonEnabled").GetValue(vm1) :?> bool[]
        Assert.Equal<string[]>([| "5.56MM"; "5.56MM"; "5.56MM"; "5.56MM" |], btnTexts1)
        Assert.Equal<bool[]>([| true; true; true; false |], btnEnabled1)

        // Toggle soldier-2 onto captured 5.45mm rifle using string overload
        let snap2 = toggleByString.Invoke(coord, [| box "soldier-2" |]) :?> OperationSnapshotDto
        Assert.Equal(RifleCalibre.Ru545, snap2.Roster.[1].EquippedCalibre)
        Assert.Equal(0, snap2.AvailableRifles545)

        let vm2 = buildVmMethod.Invoke(null, [| box snap2 |])
        let stockpileText2 = vmType.GetProperty("StockpileSummaryText").GetValue(vm2) :?> string
        Assert.Contains("5.45 RIFLES: 0/1", stockpileText2)
        let btnTexts2 = vmType.GetProperty("CalibreButtonTexts").GetValue(vm2) :?> string[]
        let btnEnabled2 = vmType.GetProperty("CalibreButtonEnabled").GetValue(vm2) :?> bool[]
        Assert.Equal<string[]>([| "5.56MM"; "5.45MM"; "5.56MM"; "5.56MM" |], btnTexts2)
        Assert.Equal<bool[]>([| false; true; false; false |], btnEnabled2)

        // Attempting to toggle soldier-1 (slot 0) via int overload while 0 rifles free is a no-op
        let snapStill2 = toggleByIndex.Invoke(coord, [| box 0 |]) :?> OperationSnapshotDto
        Assert.Equal(RifleCalibre.Nato556, snapStill2.Roster.[0].EquippedCalibre)
        Assert.Equal(RifleCalibre.Ru545, snapStill2.Roster.[1].EquippedCalibre)

        // Launching raid equips soldier-2 with Ru545 + 30 rounds and splits 75 Ammo556 across soldier-1 & soldier-3
        let launchedRaid = queueMethod.Invoke(coord, Array.empty) :?> SimulationState
        let raidSnap = Interop.ToSnapshot launchedRaid
        let s1 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let s2 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
        let s3 = raidSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
        Assert.Equal(RifleCalibre.Nato556, s1.EquippedCalibre)
        Assert.Equal(38, s1.AmmoRounds)
        Assert.Equal(RifleCalibre.Ru545, s2.EquippedCalibre)
        Assert.Equal(30, s2.AmmoRounds)
        Assert.Equal(RifleCalibre.Nato556, s3.EquippedCalibre)
        Assert.Equal(37, s3.AmmoRounds)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Multi_raid_scavenge_retreat_and_545_swap_roundtrip_end_to_end`` () =
    let loadCtx, asm = loadStayBehindAssembly "StayBehindMultiRaidRoundtripTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let coord = Activator.CreateInstance(coordType)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let toggleMethod = coordType.GetMethod("ToggleSoldierCalibre", [| typeof<string> |])
        let resolveBootMethod = hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)
        let tryCompleteMethod = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        // Day 1 initial stockpile
        let day1Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(1, day1Snap.Day)
        Assert.Equal(120, day1Snap.Ammo556)
        Assert.Equal(0, day1Snap.Ammo545)
        Assert.Equal(0, day1Snap.Rifles545)

        // Launch Raid 1
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let boot1 = resolveBootMethod.Invoke(null, [| coord |])
        let bootType = boot1.GetType()
        let raid1Init = bootType.GetProperty("State").GetValue(boot1) :?> SimulationState
        Assert.True(bootType.GetProperty("IsCampaignRaid").GetValue(boot1) :?> bool)
        Assert.True(raid1Init.TrackAmmo)

        // Position soldier-1 near loot-barn and down patrol-1 to spawn corpse-patrol-1 nearby
        let barnPos = raid1Init.LootNodes.[NodeId "loot-barn"].Position
        let corpseNode = Logistics.createCorpseLootNode (ActorId "patrol-1") (Vec3.add barnPos (Vec3.create 1.2f 0.0f 0.0f))
        let raid1Setup =
            { raid1Init with
                Patrol = Map.empty
                IsPatrolRouted = true
                LootNodes = Map.add corpseNode.Id corpseNode raid1Init.LootNodes
                Soldiers =
                    raid1Init.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                        { s with
                            Position = barnPos
                            AmmoRounds = 28 })) }

        // Timed search of loot-barn (2.5s) then corpse-patrol-1 (2.0s) while wearing bergen
        let afterBarn = Interop.Step raid1Setup 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-barn") |] emptySensors
        Assert.Empty(afterBarn.State.LootNodes.[NodeId "loot-barn"].Contents)

        let afterCorpse =
            Interop.Step
                (stepToPosition afterBarn.State "soldier-1" corpseNode.Position 10)
                2.1f
                [| PlayerCommandDto.Interact("soldier-1", NodeId.value corpseNode.Id) |]
                emptySensors
        Assert.Empty(afterCorpse.State.LootNodes.[corpseNode.Id].Contents)

        // Cache bergens and extract all 4 soldiers at cache
        let cachedStep = Interop.Step afterCorpse.State 0.25f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
        Assert.True(cachedStep.Snapshot.HasBergenCache)
        Assert.True(cachedStep.Snapshot.CanExtract)

        let mutable raid1Done = cachedStep.State
        let mutable extractIssued = false
        let mutable ticks = 0
        while raid1Done.Outcome = InProgress && ticks < 80 do
            ticks <- ticks + 1
            let snap = Interop.ToSnapshot raid1Done
            let cachePos = snap.BergenCachePosition
            let steers =
                [| for s in snap.Soldiers do
                       if s.Hp > 0 then
                           let delta = Vec3.sub cachePos s.Position
                           let steer = if Vec3.lengthSq delta > 1e-6f then Vec3.normalize delta else Vec3.zero
                           yield { ActorId = s.Id; Steer = steer } |]
            let cmds =
                if not extractIssued then
                    extractIssued <- true
                    [| PlayerCommandDto.ExtractSquad() |]
                else
                    Array.empty
            raid1Done <- (Interop.Step raid1Done 0.5f cmds (SensorSnapshotDto(steers))).State

        Assert.Equal(MissionOutcomeKind.Victory, (Interop.ToSnapshot raid1Done).Outcome)
        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box raid1Done; box true |]) :?> bool)

        // Day 2 hideout: yard Rations + captured 5.45mm Ammo + Rifle545 folded into SupplyStock
        let day2Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(2, day2Snap.Day)
        Assert.True(day2Snap.Rations >= 1)
        Assert.Equal(118, day2Snap.Ammo556)
        Assert.Equal(15, day2Snap.Ammo545)
        Assert.Equal(1, day2Snap.Rifles545)
        Assert.Equal(1, day2Snap.AvailableRifles545)

        // Swap soldier-2 onto captured 5.45mm rifle
        let day2Swapped = toggleMethod.Invoke(coord, [| box "soldier-2" |]) :?> OperationSnapshotDto
        Assert.Equal(RifleCalibre.Ru545, day2Swapped.Roster.[1].EquippedCalibre)
        Assert.Equal(0, day2Swapped.AvailableRifles545)

        let day2Vm = buildVmMethod.Invoke(null, [| box day2Swapped |])
        let day2StockText = vmType.GetProperty("StockpileSummaryText").GetValue(day2Vm) :?> string
        Assert.Contains("5.45MM: 15", day2StockText)
        Assert.Contains("5.45 RIFLES: 0/1", day2StockText)

        // Launch Raid 2: soldier-2 deploys with Ru545 + 15 rounds; teammates draw remaining 118 Nato556
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let boot2 = resolveBootMethod.Invoke(null, [| coord |])
        let raid2Init = bootType.GetProperty("State").GetValue(boot2) :?> SimulationState
        let raid2Snap = Interop.ToSnapshot raid2Init
        let r2s1 = raid2Snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let r2s2 = raid2Snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
        let r2s3 = raid2Snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
        let r2s4 = raid2Snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")
        Assert.Equal(RifleCalibre.Ru545, r2s2.EquippedCalibre)
        Assert.Equal(15, r2s2.AmmoRounds)
        Assert.Equal(RifleCalibre.Nato556, r2s1.EquippedCalibre)
        Assert.Equal(118, r2s1.AmmoRounds + r2s3.AmmoRounds + r2s4.AmmoRounds)

        // Cache bergens; verify Shed Jerrycan only holds heavy Fuel (Fighting Order leaves it), then loot light Batteries from Trough Cache and retreat
        let cached2 = Interop.Step { raid2Init with Patrol = Map.empty } 0.25f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
        let shedPos = cached2.State.LootNodes.[NodeId "loot-shed"].Position
        let atShed = stepToPosition cached2.State "soldier-1" shedPos 30
        let afterShed = Interop.Step atShed 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-shed") |] emptySensors
        let s1AtShed = afterShed.State.Soldiers.[ActorId "soldier-1"]
        Assert.False(s1AtShed.CarryingBergen)
        Assert.True(s1AtShed.PocketItem.IsNone)
        Assert.True(afterShed.State.LootNodes.[NodeId "loot-shed"].Contents |> List.forall (fun b -> b.Kind = SupplyKind.Fuel))

        let cachePos = afterShed.State.LootNodes.[NodeId "loot-east-yard"].Position
        let atCache = stepToPosition afterShed.State "soldier-1" cachePos 45
        let afterCache = Interop.Step atCache 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-east-yard") |] emptySensors
        let s1Fighting = afterCache.State.Soldiers.[ActorId "soldier-1"]
        Assert.False(s1Fighting.CarryingBergen)
        Assert.True(s1Fighting.PocketItem.IsSome)
        Assert.Equal(SupplyKind.Batteries, s1Fighting.PocketItem.Value.Kind)
        Assert.True(afterCache.State.LootNodes.[NodeId "loot-east-yard"].Contents |> List.exists (fun b -> b.Kind = SupplyKind.Fuel))

        let mutable raid2Done = afterCache.State
        let mutable retreatIssued = false
        let mutable rTicks = 0
        while raid2Done.Outcome = InProgress && rTicks < 100 do
            rTicks <- rTicks + 1
            let snap = Interop.ToSnapshot raid2Done
            let exitTarget = Vec3.create 0.0f 0.0f 25.0f
            let steers =
                [| for s in snap.Soldiers do
                       if s.Hp > 0 then
                           let delta = Vec3.sub exitTarget s.Position
                           let steer = if Vec3.lengthSq delta > 1e-6f then Vec3.normalize delta else Vec3.zero
                           yield { ActorId = s.Id; Steer = steer } |]
            let cmds =
                if not retreatIssued then
                    retreatIssued <- true
                    [| PlayerCommandDto.RetreatSquad() |]
                else
                    Array.empty
            raid2Done <- (Interop.Step raid2Done 0.5f cmds (SensorSnapshotDto(steers))).State

        Assert.Equal(MissionOutcomeKind.Retreated, (Interop.ToSnapshot raid2Done).Outcome)
        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box raid2Done; box true |]) :?> bool)

        // Day 3: pocket Batteries survived; shared bergen Meds forfeited; soldier-2 keeps Ru545 rifle
        let day3Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(3, day3Snap.Day)
        Assert.True(day3Snap.DroneBatteries >= 1)
        Assert.Equal(0, day3Snap.Meds)
        Assert.Equal(1, day3Snap.Rifles545)
        Assert.Equal(0, day3Snap.AvailableRifles545)
        Assert.Equal(RifleCalibre.Ru545, day3Snap.Roster.[1].EquippedCalibre)
    finally
        loadCtx.Unload()
