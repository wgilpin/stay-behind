module StayBehind.Core.Tests.CommsRelayFinaleTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open Xunit
open StayBehind.Core

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private findStayBehindAssemblyPath () : string =
    let root = findRepoRoot ()
    let candidates =
        [ Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
          Path.Combine(root, "src", "StayBehind", "bin", "Debug", "net9.0", "StayBehind.dll") ]

    match candidates |> List.tryFind File.Exists with
    | Some p -> p
    | None -> failwithf "StayBehind.dll not found in expected build output folders: %A" candidates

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

let private withStayBehindAssembly (action: Assembly -> 'T) : 'T =
    let dllPath = findStayBehindAssemblyPath ()
    let ctx = StayBehindAssemblyContext(Path.GetDirectoryName(dllPath))
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

let private buildConfigForSite (site: RaidSiteId) (soldiers: SoldierSpawnDto[]) (patrol: PatrolAiSpawnDto[]) : Slice1ScenarioConfigDto =
    { BaseMoveSpeed = 5.0f
      ArrivalRadius = 0.25f
      MaxSightRange = 20.0f
      WeaponRange = 12.0f
      WeaponCooldownSeconds = 0.8f
      SoldierWeaponCooldownSeconds = 0.6f
      WeaponDamage = 35
      PatrolWeaponDamage = 20
      PatrolHp = 100
      Seed = 20261115u
      PatrolRetreatExit = Vec3.create 0.0f 0.0f -20.0f
      StartCarryingBergens = false
      FirstAidKits = 1
      DroneOperatorId = "soldier-1"
      InitialWeather = WeatherCondition.Clear
      InitialRoe = SquadRoe.WeaponsFree
      PatrolGoal = PatrolGoalKind.Bivouac
      HasCampfire = false
      CampfirePosition = Vec3.zero
      WaypointDwellSeconds = 1.0f
      AllowOpenExtraction = false
      EnablePatrolRunners = false
      EnableQrfTimer = true
      QrfTriggerDurationSeconds = 45.0f
      TrackAmmo = true
      Soldiers = soldiers
      Patrol = patrol }

let private emptySensors : SensorSnapshot =
    { NavSteer = Map.empty
      Sightlines = Map.empty
      AdjacentCover = Map.empty
      NearbyCover = Map.empty }

let private makeRoadsideRelayState (demoParts: int) (relayCodes: int) (patrol: PatrolAiSpawnDto[]) : SimulationState =
    let relayNode : LootNode = Logistics.createCommsRelayNode ()
    let s1 : SoldierSpawnDto =
        { Id = "soldier-1"
          Position = Vec3.create (relayNode.Position.X - 0.5f) 0.0f relayNode.Position.Z }
    let s2 : SoldierSpawnDto =
        { Id = "soldier-2"
          Position = Vec3.create -1.0f 0.0f 15.0f }

    let baseState = Interop.CreateSlice1Scenario(buildConfigForSite RoadsideRelay [| s1; s2 |] patrol)
    { baseState with
        RaidSite = RoadsideRelay
        LootNodes = Map.ofList [ relayNode.Id, relayNode ]
        StagedDemolitionParts = demoParts
        StagedRelayCodes = relayCodes
        IsRelayRigged = false }

let private stepCmds (dt: float32) (commands: PlayerCommand list) (state: SimulationState) : SimulationState * SimEvent list =
    Simulation.step state { DeltaSeconds = dt; Commands = commands; Sensors = emptySensors }

let private buildNavSensors (state: SimulationState) : SensorSnapshot =
    let navSteer =
        state.Soldiers
        |> Map.toSeq
        |> Seq.choose (fun (id, s) ->
            if s.Hp <= 0 then
                None
            else
                match s.ActiveOrder with
                | MoveTo dest -> Some(id, Vec3.normalize (Vec3.sub dest s.Position))
                | Extract ->
                    match state.BergenCache with
                    | CachedAt cachePos -> Some(id, Vec3.normalize (Vec3.sub cachePos s.Position))
                    | Uncached -> None
                | Interact nodeId ->
                    match Map.tryFind nodeId state.LootNodes with
                    | Some node -> Some(id, Vec3.normalize (Vec3.sub node.Position s.Position))
                    | None -> None
                | _ -> None)
        |> Map.ofSeq
    { emptySensors with NavSteer = navSteer }

let private stepSeconds (seconds: float32) (dt: float32) (initial: SimulationState) : SimulationState * SimEvent list =
    let steps = int (MathF.Ceiling(seconds / dt))
    let mutable current = initial
    let mutable events = []
    for _ in 1..steps do
        let nextState, evs =
            Simulation.step
                current
                { DeltaSeconds = dt
                  Commands = []
                  Sensors = buildNavSensors current }
        current <- nextState
        events <- events @ evs
    current, events

[<Fact>]
let ``OrderInteract_on_CommsRelay_requires_DemoParts_and_RelayCodes_ticks_RiggingRelay_and_cancels_on_interrupts`` () =
    let op0 = Operation.createNewWithSeed 20261115u
    let farmsteadRaid = Operation.beginRaid op0
    Assert.False(farmsteadRaid.LootNodes |> Map.exists (fun _ n -> n.Kind = LootNodeKind.CommsRelay))
    Assert.False((Interop.ToSnapshot farmsteadRaid).HasCommsRelay)

    let opRoadside = Operation.selectTargetSite RoadsideRelay op0
    let roadsideRaid = Operation.beginRaid opRoadside
    let relayOpt = roadsideRaid.LootNodes |> Map.tryFind Logistics.CommsRelayNodeId
    Assert.True(relayOpt.IsSome, "RoadsideRelay raid should seed relay-comms")
    let relay = relayOpt.Value
    Assert.Equal(LootNodeKind.CommsRelay, relay.Kind)
    Assert.Empty(relay.Contents)
    Assert.Equal(4.0f, relay.SearchDurationSeconds)
    Assert.True(relay.Position.X >= 5.5f && relay.Position.X <= 14.5f)
    Assert.True(relay.Position.Z >= -18.5f && relay.Position.Z <= -9.5f)
    // Clear of MastBaseCollider (world X [11.1..12.5], Z [-16.2..-14.8]) and loot-relay-cabinet (13.2, -11.2)
    let clearOfMast = relay.Position.X < 10.6f || relay.Position.X > 13.0f || relay.Position.Z < -16.7f || relay.Position.Z > -14.3f
    Assert.True(clearOfMast, $"relay-comms at {relay.Position} overlaps mast collider")

    let roadsideSnap = Interop.ToSnapshot roadsideRaid
    Assert.True(roadsideSnap.HasCommsRelay)
    Assert.False(roadsideSnap.CanRigRelay)
    Assert.False(roadsideSnap.IsRelayRigged)

    // Missing codes -> OrderInteract ignored
    let onlyDemo = makeRoadsideRelayState 1 0 [||]
    Assert.False(Simulation.canRigRelay onlyDemo)
    let onlyDemoAfterCmd, _ =
        stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] onlyDemo
    let sOnlyDemo = onlyDemoAfterCmd.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(Hold, sOnlyDemo.ActiveOrder)
    Assert.True(sOnlyDemo.ActiveInteraction.IsNone)

    // Missing demo -> OrderInteract ignored
    let onlyCodes = makeRoadsideRelayState 0 1 [||]
    Assert.False(Simulation.canRigRelay onlyCodes)
    let onlyCodesAfterCmd, _ =
        stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] onlyCodes
    Assert.Equal(Hold, onlyCodesAfterCmd.Soldiers.[ActorId "soldier-1"].ActiveOrder)

    // Pocket RelayCodes carried into raid must NOT double-count if hideout only had that 1 pocket item
    let opWithPocketOnly =
        let baseOp = Operation.createNewWithSeed 777u
        let s1 = baseOp.Roster.[ActorId "soldier-1"]
        let updatedRoster =
            Map.add
                (ActorId "soldier-1")
                { s1 with PocketItem = Some { Kind = SupplyKind.RelayCodes; Quantity = 1 } }
                baseOp.Roster
        { baseOp with
            TargetSite = RoadsideRelay
            Supplies = { baseOp.Supplies with DemolitionParts = 1; RelayCodes = 1 }
            Roster = updatedRoster }
    let raidPocketOnly = Operation.beginRaid opWithPocketOnly
    Assert.Equal(0, raidPocketOnly.StagedRelayCodes)
    Assert.Equal(1, raidPocketOnly.StagedDemolitionParts)
    Assert.True(Simulation.canRigRelay raidPocketOnly)

    // Both DemoParts + RelayCodes present -> ticks RiggingRelay cleanly
    let farPatrol =
        [| { Id = "patrol-1"
             Position = Vec3.create 80.0f 0.0f -80.0f
             Waypoints = [| Vec3.create 80.0f 0.0f -80.0f |] } |]
    let readyState = makeRoadsideRelayState 1 1 farPatrol
    Assert.True(Simulation.canRigRelay readyState)
    Assert.True((Interop.ToSnapshot readyState).CanRigRelay)

    let started, _ =
        stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] readyState
    let midState, _ = stepSeconds 1.5f 0.1f started
    let midSoldier = midState.Soldiers.[ActorId "soldier-1"]
    match midSoldier.ActiveInteraction with
    | Some(RiggingRelay(nodeId, rem, total)) ->
        Assert.Equal(Logistics.CommsRelayNodeId, nodeId)
        Assert.Equal(4.0f, total)
        Assert.True(rem > 0.0f && rem < 4.0f)
    | other -> failwith $"Expected RiggingRelay interaction, got {other}"

    let midDto = (Interop.ToSnapshot midState).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.True(midDto.IsRigging)
    Assert.False(midDto.IsSearching)
    Assert.Equal("relay-comms", midDto.ActiveInteractionNodeId)
    Assert.Equal(4.0f, midDto.InteractionDurationSeconds)

    // Cancel interrupts: MoveSoldier, SetStance, AttackTarget, CacheBergens, Extract, RetreatMapEdge
    let uncachedInterruptCommands =
        [ MoveSoldier(ActorId "soldier-1", Vec3.create 2.0f 0.0f -10.0f)
          SetStance(ActorId "soldier-1", SoldierStance.Prone)
          OrderAttackTarget(ActorId "soldier-1", ActorId "patrol-1")
          OrderCacheBergens(ActorId "soldier-1") ]

    for cmd in uncachedInterruptCommands do
        let cancelled, _ = stepCmds 0.1f [ cmd ] midState
        let cs = cancelled.Soldiers.[ActorId "soldier-1"]
        Assert.True(cs.ActiveInteraction.IsNone, $"Command {cmd} should cancel RiggingRelay")
        Assert.False(cancelled.IsRelayRigged)

    let midWithCacheAndGate =
        { midState with
            BergenCache = CachedAt (Vec3.create 0.0f 0.0f 15.0f)
            AllowOpenExtraction = true }

    for cmd in [ OrderExtract(ActorId "soldier-1"); OrderRetreatMapEdge(ActorId "soldier-1") ] do
        let cancelled, _ = stepCmds 0.1f [ cmd ] midWithCacheAndGate
        let cs = cancelled.Soldiers.[ActorId "soldier-1"]
        Assert.True(cs.ActiveInteraction.IsNone, $"Command {cmd} should cancel RiggingRelay")
        Assert.False(cancelled.IsRelayRigged)

    // Cancel on patrol damage (> 0)
    let patrolNear =
        [| { Id = "patrol-1"
             Position = Vec3.create (readyState.Soldiers.[ActorId "soldier-1"].Position.X + 4.0f) 0.0f readyState.Soldiers.[ActorId "soldier-1"].Position.Z
             Waypoints = [| Vec3.create (readyState.Soldiers.[ActorId "soldier-1"].Position.X + 4.0f) 0.0f readyState.Soldiers.[ActorId "soldier-1"].Position.Z |] } |]
    let combatState = { makeRoadsideRelayState 1 1 patrolNear with Roe = SquadRoe.WeaponsHold }
    let sightForCombat (s: SimulationState) : SensorSnapshot =
        let sp = s.Soldiers.[ActorId "soldier-1"].Position
        let pp = s.Patrol.[ActorId "patrol-1"].Position
        let d = Vec3.distance sp pp
        let sample = { HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = d }
        { emptySensors with
            Sightlines =
                Map.ofList
                    [ (ActorId "soldier-1", ActorId "patrol-1"), sample
                      (ActorId "patrol-1", ActorId "soldier-1"), sample ] }

    let mutable curCombat =
        fst (Simulation.step combatState { DeltaSeconds = 0.1f; Commands = [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ]; Sensors = sightForCombat combatState })
    let mutable tookDamageAndCancelled = false
    for _ in 1..60 do
        if not tookDamageAndCancelled then
            let nextS, evs = Simulation.step curCombat { DeltaSeconds = 0.1f; Commands = []; Sensors = sightForCombat curCombat }
            curCombat <- nextS
            let hitSoldier =
                evs
                |> List.exists (function
                    | ActorDamaged(ActorId "soldier-1", _, dmg, _, _) when dmg > 0 -> true
                    | _ -> false)
            if hitSoldier then
                Assert.True(curCombat.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
                Assert.False(curCombat.IsRelayRigged)
                tookDamageAndCancelled <- true
    Assert.True(tookDamageAndCancelled, "Expected patrol damage during rigging to cancel RiggingRelay")

[<Fact>]
let ``Completing_RiggingRelay_marks_IsRelayRigged_and_immediately_starts_Qrf_countdown_from_covert`` () =
    let covertState = makeRoadsideRelayState 1 1 [||]
    Assert.True(covertState.QrfRemainingSeconds.IsNone)

    let ordered, _ =
        stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] covertState

    let completed, events = stepSeconds 4.5f 0.1f ordered
    Assert.True(completed.IsRelayRigged)
    Assert.False(Simulation.canRigRelay completed)
    Assert.True(completed.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
    Assert.Equal(Hold, completed.Soldiers.[ActorId "soldier-1"].ActiveOrder)

    let hasRelayRigged =
        events
        |> List.exists (function
            | RelayRigged(ActorId "soldier-1", nodeId) -> nodeId = Logistics.CommsRelayNodeId
            | _ -> false)
    Assert.True(hasRelayRigged, "Expected RelayRigged event")

    let hasQrfTriggered =
        events
        |> List.exists (function
            | QrfTriggered _ -> true
            | _ -> false)
    Assert.True(hasQrfTriggered, "Expected immediate QrfTriggered event from covert on rig completion")
    Assert.True(completed.QrfRemainingSeconds.IsSome)
    Assert.True(completed.QrfRemainingSeconds.Value > 0.0f && completed.QrfRemainingSeconds.Value <= completed.QrfTriggerDurationSeconds)

    let snap = Interop.ToSnapshot completed
    Assert.True(snap.IsRelayRigged)
    Assert.False(snap.CanRigRelay)
    Assert.True(snap.HasQrfTimer)

    // When QRF is already counting down, completing RiggingRelay must NOT reset QRF upward
    let activeQrfState =
        { makeRoadsideRelayState 1 1 [||] with
            QrfRemainingSeconds = Some 18.0f }
    let ordered2, _ =
        stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] activeQrfState
    let completed2, _ = stepSeconds 4.5f 0.1f ordered2
    Assert.True(completed2.IsRelayRigged)
    Assert.True(completed2.QrfRemainingSeconds.IsSome)
    Assert.True(completed2.QrfRemainingSeconds.Value <= 15.0f, $"QRF timer should keep ticking down, got {completed2.QrfRemainingSeconds}")

[<Fact>]
let ``Extracting_at_bergens_with_rigged_relay_awards_OperationVictory_even_on_final_day_while_retreat_or_scatter_does_not`` () =
    let baseOp = Operation.createNewWithSeed 999u
    let finalDayOp =
        { baseOp with
            Day = baseOp.MaxDays
            TargetSite = RoadsideRelay
            Supplies = { baseOp.Supplies with DemolitionParts = 2; RelayCodes = 2 } }

    let raid = Operation.beginRaid finalDayOp
    let s1 = raid.Soldiers.[ActorId "soldier-1"]
    let allSoldiers = raid.Soldiers |> Map.keys |> Seq.toList

    // 1. Victory on Day 7/7 WITH IsRelayRigged = true -> OperationVictory & consumes 1 DemoParts + 1 RelayCodes
    let riggedVictoryRaid =
        { raid with
            IsRelayRigged = true
            Soldiers = Map.add (ActorId "soldier-1") { s1 with Hp = 90 } raid.Soldiers
            Outcome = Victory(allSoldiers, []) }
    let opWon = Operation.resolveRaid finalDayOp riggedVictoryRaid
    Assert.Equal(OperationOutcome.OperationVictory, opWon.Outcome)
    Assert.Equal(1, opWon.Supplies.DemolitionParts)
    Assert.Equal(1, opWon.Supplies.RelayCodes)
    Assert.Equal(OperationOutcomeKind.Victory, (Interop.ToOperationSnapshot opWon).Outcome)

    // 2. Victory on Day 7/7 WITHOUT IsRelayRigged -> OperationDefeat & does NOT consume DemoParts/RelayCodes
    let unriggedVictoryRaid =
        { raid with
            IsRelayRigged = false
            Outcome = Victory(allSoldiers, []) }
    let opFinalTimeout = Operation.resolveRaid finalDayOp unriggedVictoryRaid
    Assert.Equal(OperationOutcome.OperationDefeat, opFinalTimeout.Outcome)
    Assert.Equal(2, opFinalTimeout.Supplies.DemolitionParts)
    Assert.Equal(2, opFinalTimeout.Supplies.RelayCodes)

    // 3. Retreat, Scatter, or Defeat even WITH IsRelayRigged = true -> NEVER OperationVictory
    let midDayOp = { finalDayOp with Day = 3 }
    let midRaid = Operation.beginRaid midDayOp
    let retreatOp = Operation.resolveRaid midDayOp { midRaid with IsRelayRigged = true; Outcome = RetreatedMapEdge(allSoldiers, []) }
    Assert.NotEqual(OperationOutcome.OperationVictory, retreatOp.Outcome)
    Assert.Equal(2, retreatOp.Supplies.DemolitionParts)
    Assert.Equal(2, retreatOp.Supplies.RelayCodes)

    let scatterOp = Operation.resolveRaid midDayOp { midRaid with IsRelayRigged = true; Outcome = ScatteredByQrf(allSoldiers, []) }
    Assert.NotEqual(OperationOutcome.OperationVictory, scatterOp.Outcome)
    Assert.Equal(2, scatterOp.Supplies.DemolitionParts)
    Assert.Equal(2, scatterOp.Supplies.RelayCodes)

    let wipeOp = Operation.resolveRaid midDayOp { midRaid with IsRelayRigged = true; Outcome = Defeat }
    Assert.Equal(OperationOutcome.OperationDefeat, wipeOp.Outcome)

[<Fact>]
let ``LootInteractablePresenter_CommandController_and_TacticalHud_present_CommsRelay_without_BoxMesh_or_new_PlayerCommandKind`` () =
    let root = findRepoRoot ()

    // 1. PlayerCommandKind stays at exactly 14 cases
    let commandKinds = Enum.GetValues(typeof<PlayerCommandKind>) :?> PlayerCommandKind[]
    Assert.Equal(14, commandKinds.Length)

    // 2. Core F# files stay Godot-free
    let coreFiles = Directory.GetFiles(Path.Combine(root, "src", "StayBehind.Core"), "*.fs")
    for file in coreFiles do
        let txt = File.ReadAllText(file)
        Assert.False(txt.Contains("open Godot"), $"Core file {Path.GetFileName(file)} must not open Godot")
        Assert.False(txt.Contains("GodotSharp"), $"Core file {Path.GetFileName(file)} must not reference GodotSharp")

    // 3. Zero BoxMesh in Epic 03 scenes/scripts (ADR-0001)
    let godotFiles =
        [| Path.Combine(root, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn")
           Path.Combine(root, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
           Path.Combine(root, "src", "StayBehind", "Scenes", "Maps", "RoadsideRelay.tscn")
           Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation", "LootInteractablePresenter.cs")
           Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation", "TacticalHud.cs")
           Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation", "HideoutScreenController.cs")
           Path.Combine(root, "src", "StayBehind", "Scripts", "Input", "CommandController.cs")
           Path.Combine(root, "src", "StayBehind", "Scripts", "CoreBridge", "SimulationHost.cs") |]
    for file in godotFiles do
        let txt = File.ReadAllText(file)
        Assert.False(txt.Contains("BoxMesh"), $"BoxMesh forbidden by ADR-0001 in {file}")

    // 4. TacticalHud.tscn has RelayObjectiveLabel with mouse_filter = 2, and every non-button Control has mouse_filter = 2
    let hudText = File.ReadAllText(Path.Combine(root, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn"))
    Assert.Contains("name=\"RelayObjectiveLabel\"", hudText)
    let hudSections = hudText.Split("[node ")
    for i in 1 .. hudSections.Length - 1 do
        let sec = hudSections.[i]
        let typeM = Regex.Match(sec, "type=\"([^\"]+)\"")
        if typeM.Success then
            let nType = typeM.Groups.[1].Value
            if nType = "Control" || nType = "PanelContainer" || nType = "MarginContainer" || nType = "VBoxContainer" || nType = "HBoxContainer" || nType = "Label" || nType = "ProgressBar" || nType = "TextureRect" then
                Assert.Contains("mouse_filter = 2", sec)

    // 5. Inspect LootInteractablePresenter, CommandController, TacticalHud via StayBehind.dll reflection
    withStayBehindAssembly (fun asm ->
        let presenterType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let shouldDisplay = presenterType.GetMethod("ShouldDisplayLootNode", BindingFlags.Public ||| BindingFlags.Static)
        let formatLabel = presenterType.GetMethod("FormatLootNodeLabelText", BindingFlags.Public ||| BindingFlags.Static)
        let canInteract = cmdType.GetMethod("CanInteractWithLootNode", BindingFlags.Public ||| BindingFlags.Static)
        let formatObjective = hudType.GetMethod("FormatRelayObjectiveText", BindingFlags.Public ||| BindingFlags.Static)
        let formatSearch = hudType.GetMethod("FormatSearchProgressText", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(shouldDisplay)
        Assert.NotNull(formatLabel)
        Assert.NotNull(canInteract)
        Assert.NotNull(formatObjective)
        Assert.NotNull(formatSearch)

        let lockedState = makeRoadsideRelayState 0 0 [||]
        let lockedSnap = Interop.ToSnapshot lockedState
        let readyState = makeRoadsideRelayState 1 1 [||]
        let readySnap = Interop.ToSnapshot readyState
        let riggedState = { readyState with IsRelayRigged = true }
        let riggedSnap = Interop.ToSnapshot riggedState

        let relayDto = readySnap.LootNodes |> Array.find (fun n -> n.Id = "relay-comms")
        Assert.True(shouldDisplay.Invoke(null, [| box relayDto |]) :?> bool)

        Assert.Equal("[LOCKED: NEED DEMO+CODES]", formatLabel.Invoke(null, [| box relayDto; box lockedSnap |]) :?> string)
        Assert.Equal("[RIG CHARGES]", formatLabel.Invoke(null, [| box relayDto; box readySnap |]) :?> string)
        Assert.Equal("[RIGGED — EXTRACT!]", formatLabel.Invoke(null, [| box relayDto; box riggedSnap |]) :?> string)

        Assert.False(canInteract.Invoke(null, [| box lockedSnap; box "relay-comms" |]) :?> bool)
        Assert.True(canInteract.Invoke(null, [| box readySnap; box "relay-comms" |]) :?> bool)
        Assert.False(canInteract.Invoke(null, [| box riggedSnap; box "relay-comms" |]) :?> bool)

        Assert.Equal("", formatObjective.Invoke(null, [| box (Interop.ToSnapshot (Interop.CreateScenario { BaseMoveSpeed = 5.0f; ArrivalRadius = 0.25f; Spawns = [||] })) |]) :?> string)
        Assert.Equal("RELAY: NEED DEMO + CODES", formatObjective.Invoke(null, [| box lockedSnap |]) :?> string)
        Assert.Equal("RELAY: RIG CHARGES", formatObjective.Invoke(null, [| box readySnap |]) :?> string)
        Assert.Equal("RELAY: RIGGED — EXTRACT!", formatObjective.Invoke(null, [| box riggedSnap |]) :?> string)

        let midRig, _ =
            stepCmds 0.1f [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ] readyState
            |> fst
            |> stepSeconds 1.0f 0.1f
        let midSoldierDto = (Interop.ToSnapshot midRig).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let progressText = formatSearch.Invoke(null, [| box midSoldierDto |]) :?> string
        Assert.StartsWith("RIGGING", progressText)
    )

[<Fact>]
let ``HideoutScreen_displays_OperationVictoryBanner_and_resets_via_StartNewOperation`` () =
    let root = findRepoRoot ()
    let hideoutTscn = File.ReadAllText(Path.Combine(root, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn"))
    Assert.Contains("name=\"OperationVictoryBanner\"", hideoutTscn)
    Assert.Contains("name=\"OperationVictoryLabel\"", hideoutTscn)
    Assert.Contains("name=\"VictoryNewOperationButton\"", hideoutTscn)
    Assert.Contains("OPERATION COMPLETE — RELAY DESTROYED", hideoutTscn)

    let sections = hideoutTscn.Split("[node ")
    for i in 1 .. sections.Length - 1 do
        let sec = sections.[i]
        let typeM = Regex.Match(sec, "type=\"([^\"]+)\"")
        if typeM.Success then
            let nType = typeM.Groups.[1].Value
            if nType = "Button" || nType = "CheckBox" then
                Assert.Contains("mouse_filter = 0", sec)
            elif nType <> "VBoxContainer" || sec.Contains("mouse_filter") then
                Assert.Contains("mouse_filter = 2", sec)

    let baseOp = Operation.createNewWithSeed 555u
    let wonOp = { baseOp with Outcome = OperationOutcome.OperationVictory }
    let wonSnap = Interop.ToOperationSnapshot wonOp

    withStayBehindAssembly (fun asm ->
        let hideoutCtrlType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let buildVm = hideoutCtrlType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(buildVm)

        let wonVm = buildVm.Invoke(null, [| box wonSnap |])
        let isVictoryProp = vmType.GetProperty("IsVictoryBannerVisible", BindingFlags.Public ||| BindingFlags.Instance)
        let isDefeatProp = vmType.GetProperty("IsDefeatBannerVisible", BindingFlags.Public ||| BindingFlags.Instance)
        let canRestOrLaunchProp = vmType.GetProperty("CanRestOrLaunch", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(isVictoryProp)
        Assert.True(isVictoryProp.GetValue(wonVm) :?> bool)
        Assert.False(isDefeatProp.GetValue(wonVm) :?> bool)
        Assert.False(canRestOrLaunchProp.GetValue(wonVm) :?> bool)

        // Reset via OperationSessionCoordinator.StartNewOperation
        let coord = Activator.CreateInstance(coordType)
        let startNewOp = coordType.GetMethod("StartNewOperation", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(startNewOp)
        let resetSnap = startNewOp.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(OperationOutcomeKind.Active, resetSnap.Outcome)
        Assert.Equal(1, resetSnap.Day)
        Assert.All(resetSnap.Roster, fun s -> Assert.Equal(100, s.Hp))

        let resetVm = buildVm.Invoke(null, [| box resetSnap |])
        Assert.False(isVictoryProp.GetValue(resetVm) :?> bool)
        Assert.True(canRestOrLaunchProp.GetValue(resetVm) :?> bool)
    )

[<Fact>]
let ``Full_operation_scavenge_Farmstead_and_RoadsideRelay_rig_relay_and_extract_before_Qrf_victory_roundtrip`` () =
    // Day 1: Launch on Farmstead, scavenge RelayCodes from loot-west-yard (and DemoParts from loot-east-yard or RoadsideRelay)
    let op0 = Operation.createNewWithSeed 20261115u
    Assert.Equal(Farmstead, op0.TargetSite)
    let raid1 = Operation.beginRaid op0
    // Clear patrols so test exercises deterministic scavenge + rig + extract roundtrip
    let raid1NoPatrol = { raid1 with Patrol = Map.empty }

    // Walk soldier-2 to loot-west-yard to collect RelayCodes
    let westYard = raid1NoPatrol.LootNodes.[NodeId "loot-west-yard"]
    let s2AtWest =
        Map.add (ActorId "soldier-2") { raid1NoPatrol.Soldiers.[ActorId "soldier-2"] with Position = westYard.Position } raid1NoPatrol.Soldiers
    let r1Search, _ =
        stepCmds
            0.1f
            [ OrderInteract(ActorId "soldier-2", NodeId "loot-west-yard") ]
            { raid1NoPatrol with Soldiers = s2AtWest }
    let r1Looted, _ = stepSeconds 3.0f 0.1f r1Search
    let s2Looted = r1Looted.Soldiers.[ActorId "soldier-2"]
    let hasRelayCodesLooted =
        s2Looted.CarriedBergenLoot |> List.exists (fun b -> b.Kind = SupplyKind.RelayCodes && b.Quantity >= 1)
        || (match s2Looted.PocketItem with Some b -> b.Kind = SupplyKind.RelayCodes && b.Quantity >= 1 | None -> false)
    Assert.True(hasRelayCodesLooted, "Expected soldier-2 to collect RelayCodes from loot-west-yard")

    // Cache bergens and extract at bergens on Farmstead
    let r1Cached, _ =
        stepCmds 0.1f [ OrderCacheBergens(ActorId "soldier-1") ] r1Looted
    let r1Extract, _ =
        stepCmds 0.1f [ OrderExtractSquad ] r1Cached
    let r1Done, _ = stepSeconds 12.0f 0.1f r1Extract
    let opAfterRaid1 = Operation.resolveRaid op0 r1Done
    Assert.Equal(OperationOutcome.OperationActive, opAfterRaid1.Outcome)
    Assert.True(opAfterRaid1.Supplies.RelayCodes >= 1)

    // Day 2: Select RoadsideRelay and launch Raid 2
    let opRoadside = Operation.selectTargetSite RoadsideRelay opAfterRaid1
    let raid2 = Operation.beginRaid opRoadside
    Assert.Equal(RoadsideRelay, raid2.RaidSite)
    Assert.True((Interop.ToSnapshot raid2).HasCommsRelay)

    let raid2NoPatrol = { raid2 with Patrol = Map.empty }
    let cabinet = raid2NoPatrol.LootNodes.[NodeId "loot-relay-cabinet"]
    let s3AtCabinet =
        Map.add (ActorId "soldier-3") { raid2NoPatrol.Soldiers.[ActorId "soldier-3"] with Position = cabinet.Position } raid2NoPatrol.Soldiers
    let r2SearchCab, _ =
        stepCmds
            0.1f
            [ OrderInteract(ActorId "soldier-3", NodeId "loot-relay-cabinet") ]
            { raid2NoPatrol with Soldiers = s3AtCabinet }
    let r2LootedCab, _ = stepSeconds 3.0f 0.1f r2SearchCab

    // Confirm CanRigRelay is now true in-raid
    Assert.True(Simulation.canRigRelay r2LootedCab)
    Assert.True((Interop.ToSnapshot r2LootedCab).CanRigRelay)

    // Move soldier-1 to relay-comms, rig charges -> IsRelayRigged = true + immediate QRF countdown
    let relay = r2LootedCab.LootNodes.[Logistics.CommsRelayNodeId]
    let s1AtRelay =
        Map.add (ActorId "soldier-1") { r2LootedCab.Soldiers.[ActorId "soldier-1"] with Position = relay.Position } r2LootedCab.Soldiers
    let r2StartRig, _ =
        stepCmds
            0.1f
            [ OrderInteract(ActorId "soldier-1", Logistics.CommsRelayNodeId) ]
            { r2LootedCab with Soldiers = s1AtRelay }
    let r2Rigged, rigEvents = stepSeconds 4.5f 0.1f r2StartRig
    Assert.True(r2Rigged.IsRelayRigged)
    Assert.True(r2Rigged.QrfRemainingSeconds.IsSome)
    Assert.True(rigEvents |> List.exists (function RelayRigged _ -> true | _ -> false))

    // Cache bergens and extract at bergens before QRF expires -> Victory -> OperationVictory!
    let r2Cached, _ =
        stepCmds 0.1f [ OrderCacheBergens(ActorId "soldier-1") ] r2Rigged
    let r2Extract, _ =
        stepCmds 0.1f [ OrderExtractSquad ] r2Cached
    let r2Done, _ = stepSeconds 12.0f 0.1f r2Extract
    match r2Done.Outcome with
    | Victory _ -> ()
    | other -> failwith $"Expected Victory outcome on extract, got {other}"

    let opWon = Operation.resolveRaid opRoadside r2Done
    Assert.Equal(OperationOutcome.OperationVictory, opWon.Outcome)
    Assert.Equal(OperationOutcomeKind.Victory, (Interop.ToOperationSnapshot opWon).Outcome)
