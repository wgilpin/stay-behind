module StayBehind.Core.Tests.PrewarFogAndRecceTests

open System
open System.Collections.Generic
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

let private withStayBehindAssembly (runTest: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindPrewarFogRecceTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        runTest repoRoot asm
    finally
        loadCtx.Unload()

let private buildMinimalParishMapDef (op: OperationState) (fixtures: TacticalFixtureAnchorDto[]) : RaidMapDefinitionDto =
    let mutable bp = Unchecked.defaultof<ParishBlueprintDto>
    Assert.True(Interop.TryGetParishBlueprint(op, &bp))

    let spawns : SoldierSpawnDto[] =
        [| for i in 1..4 ->
               { Id = $"soldier-{i}"
                 Position = Vec3.create (bp.WoodlandOb.Origin.X + float32 i) 0.0f bp.WoodlandOb.Origin.Z } |]

    let lootAnchors =
        op.Parish.Value.PersistentContainers
        |> Map.toSeq
        |> Seq.mapi (fun i (nodeId, _) ->
            { NodeId = NodeId.value nodeId
              Position = Vec3.create (float32 (i * 10 - 20)) 0.0f -15.0f })
        |> Seq.toArray

    RaidMapDefinitionDto(
        "parish_sector",
        bp.Bounds,
        { Center = bp.WoodlandOb.Origin; Radius = 4.5f; IsWoodland = true },
        spawns,
        Array.empty,
        Array.empty,
        Array.empty,
        false,
        Vec3.zero,
        [| bp.RussianGarrison.Origin |],
        [| bp.RussianGarrison.Origin |],
        lootAnchors,
        false,
        Vec3.zero,
        fixtures)

[<Fact>]
let ``FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let presDir = Path.Combine(gameDir, "Scripts", "Presentation")

    let fogMainPath = Path.Combine(presDir, "FogOfWarRenderer.cs")
    let fogBakePath = Path.Combine(presDir, "FogOfWarRenderer.StaticBake.cs")
    let fogParishPath = Path.Combine(presDir, "FogOfWarRenderer.Parish.cs")

    for path in [ fogMainPath; fogBakePath; fogParishPath ] do
        Assert.True(File.Exists(path), $"Expected fog renderer partial at {path}")
        let lines = File.ReadAllLines(path).Length
        Assert.True(lines < 600, $"Expected {Path.GetFileName(path)} < 600 lines, got {lines}")

    let fogMainText = File.ReadAllText(fogMainPath)
    let requiredTokens =
        [ "public void Apply("
          "public override void _Process("
          "private void UpdateFogTexture("
          "private bool EnsureStaticOcclusionBaked("
          "HasGridLos("
          "ImageTexture"
          "EffectiveSightRange"
          "ReconRadius"
          "DroneFlightMode.Grounded"
          "PhysicsRayQueryParameters3D"
          "TerrainLayer"
          "ObstacleLayer"
          "MaterialOverlay"
          "SetShaderParameter"
          "member.IsSpotted"
          "SelectionBody/CollisionShape3D"
          "GetVisibilityAt"
          "GetExploredAt"
          "SoldierStance.Standing"
          "GetSightlineEyeHeight"
          "prev.Stance != s.Stance"
          "ObserverMoveEpsilonSq"
          "_coverMaxY"
          "HeightMapShape3D"
          "PatrolPostureKind.EscapedOffMap" ]

    for token in requiredTokens do
        Assert.Contains(token, fogMainText)

    let sessionPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs")
    let sessionText = File.ReadAllText(sessionPath)
    Assert.DoesNotContain("Microsoft.FSharp.Core", sessionText)
    Assert.DoesNotContain("OptionModule", sessionText)

    let issuesText = File.ReadAllText(Path.Combine(repoRoot, "docs", "sdlc", "issues.md"))
    Assert.Contains("## ISS-17", issuesText)
    Assert.Contains("epic-02-prewar-fog-recce", issuesText)

    let parishAssemblerText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.cs"))
    Assert.Contains("ConfigureParishPreExploredFog(true)", parishAssemblerText)

    withStayBehindAssembly (fun _ asm ->
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)
        Assert.NotNull(fogType.GetMethod("ConfigureParishPreExploredFog", publicInstance))
        Assert.NotNull(fogType.GetMethod("ConfigureMapBounds", publicInstance))
        Assert.NotNull(fogType.GetMethod("GetExploredAt", publicInstance))
        Assert.NotNull(fogType.GetMethod("GetVisibilityAt", publicInstance))
        Assert.NotNull(fogType.GetProperty("IsParishPreExploredFog", publicInstance))

        let gridStateType = asm.GetType("StayBehind.Presentation.FogGridBufferState", throwOnError = true)
        let configureParish = gridStateType.GetMethod("ConfigureParishPreExploredFog", publicInstance)
        let configureBounds = gridStateType.GetMethod("ConfigureMapBounds", publicInstance)
        let getExploredAt = gridStateType.GetMethod("GetExploredAt", publicInstance)
        let getVisibilityAt = gridStateType.GetMethod("GetVisibilityAt", publicInstance)
        let cellsXProp = gridStateType.GetProperty("CellsX", publicInstance)
        let cellsZProp = gridStateType.GetProperty("CellsZ", publicInstance)

        let parishBounds = MapBounds.create -90.0f 90.0f -120.0f 120.0f
        let parishState = Activator.CreateInstance(gridStateType)
        configureParish.Invoke(parishState, [| box true |]) |> ignore
        configureBounds.Invoke(parishState, [| box parishBounds |]) |> ignore

        Assert.Equal(360, cellsXProp.GetValue(parishState) :?> int)
        Assert.Equal(480, cellsZProp.GetValue(parishState) :?> int)

        for (wx, wz) in [ (-80.0f, -100.0f); (0.0f, 0.0f); (75.0f, 95.0f); (-12.0f, 44.0f) ] do
            Assert.Equal(1.0f, getExploredAt.Invoke(parishState, [| box wx; box wz |]) :?> float32, 4)
            Assert.Equal(0.0f, getVisibilityAt.Invoke(parishState, [| box wx; box wz |]) :?> float32, 4)

        // Calling ConfigureParishPreExploredFog(true) after ConfigureMapBounds also pre-fills _exploredGrid.
        let parishAfterState = Activator.CreateInstance(gridStateType)
        configureBounds.Invoke(parishAfterState, [| box parishBounds |]) |> ignore
        Assert.Equal(0.0f, getExploredAt.Invoke(parishAfterState, [| box 0.0f; box 0.0f |]) :?> float32, 4)
        configureParish.Invoke(parishAfterState, [| box true |]) |> ignore
        Assert.Equal(1.0f, getExploredAt.Invoke(parishAfterState, [| box 0.0f; box 0.0f |]) :?> float32, 4)
        Assert.Equal(0.0f, getVisibilityAt.Invoke(parishAfterState, [| box 0.0f; box 0.0f |]) :?> float32, 4)

        // Legacy default keeps explored == 0.0f until observed.
        let legacyState = Activator.CreateInstance(gridStateType)
        let legacyBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        configureBounds.Invoke(legacyState, [| box legacyBounds |]) |> ignore
        Assert.Equal(0.0f, getExploredAt.Invoke(legacyState, [| box 0.0f; box 0.0f |]) :?> float32, 4)
        Assert.Equal(0.0f, getVisibilityAt.Invoke(legacyState, [| box -15.0f; box 15.0f |]) :?> float32, 4))

[<Fact>]
let ``OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let presDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
        let occCtrlPath = Path.Combine(presDir, "OccupationVisibilityController.cs")
        let lootPresPath = Path.Combine(presDir, "LootInteractablePresenter.cs")

        Assert.True(File.Exists(occCtrlPath), $"Expected OccupationVisibilityController.cs at {occCtrlPath}")
        Assert.True(File.ReadAllLines(occCtrlPath).Length < 280, "OccupationVisibilityController.cs must be < 280 lines")
        Assert.True(File.ReadAllLines(lootPresPath).Length < 550, "LootInteractablePresenter.cs must be < 550 lines")

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        let occType = asm.GetType("StayBehind.Presentation.OccupationVisibilityController", throwOnError = true)
        let anchorType = asm.GetType("StayBehind.Presentation.OccupationPropAnchor", throwOnError = true)
        let lootType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        let simHostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)

        let shouldRevealProp = occType.GetMethod("ShouldRevealParishOccupationItem", publicStatic)
        let collectNewIds = occType.GetMethod("CollectNewlyDiscoveredOccupationIds", publicStatic)
        let shouldDisplayLootInParish = lootType.GetMethod("ShouldDisplayLootNodeInParish", publicStatic)
        let shouldDisplayFixtureInParish = lootType.GetMethod("ShouldDisplayTacticalFixtureInParish", publicStatic)
        let tryRecordDiscovered = simHostType.GetMethod("TryRecordDiscoveredOccupationIds", publicStatic)
        let tryCompleteCampaignRaid = simHostType.GetMethod("TryCompleteCampaignRaid", publicStatic)

        Assert.NotNull(shouldRevealProp)
        Assert.NotNull(collectNewIds)
        Assert.NotNull(shouldDisplayLootInParish)
        Assert.NotNull(shouldDisplayFixtureInParish)
        Assert.NotNull(tryRecordDiscovered)
        Assert.NotNull(tryCompleteCampaignRaid)
        Assert.NotNull(simHostType.GetProperty("IsParishRaid", publicInstance))
        Assert.NotNull(simHostType.GetMethod("RecordDiscoveredOccupationIds", publicInstance))

        // AC-3: Pure ShouldRevealParishOccupationItem checks
        Assert.False(shouldRevealProp.Invoke(null, [| box true; box false; box false |]) :?> bool)
        Assert.True(shouldRevealProp.Invoke(null, [| box true; box true; box false |]) :?> bool)
        Assert.True(shouldRevealProp.Invoke(null, [| box true; box false; box true |]) :?> bool)
        Assert.True(shouldRevealProp.Invoke(null, [| box false; box false; box false |]) :?> bool)

        // AC-3 & AC-4: Parish Day 1 -> record spotted -> resolve -> Day 2 persistence
        let createParish = coordType.GetMethod("CreateParishWithSeed", publicStatic)
        let queueRaid = coordType.GetMethod("QueueRaid", publicInstance)
        let consumeParish = coordType.GetMethod("ConsumeOrBeginParishRaid", publicInstance)

        let coord = createParish.Invoke(null, [| box 14u |])
        let currentOp = coordType.GetProperty("CurrentOperation", publicInstance).GetValue(coord) :?> OperationState

        let fixtureWireId = "farmstead_poi:breach-wire"
        let fixtures : TacticalFixtureAnchorDto[] =
            [| { NodeId = fixtureWireId
                 Kind = TacticalFixtureKind.WireFenceBreach
                 Position = Vec3.create 25.0f 0.0f -30.0f
                 Label = "Perimeter Wire" } |]

        let mapDef = buildMinimalParishMapDef currentOp fixtures
        Assert.NotNull(queueRaid.Invoke(coord, Array.empty))
        let day1Raid = consumeParish.Invoke(coord, [| box mapDef |]) :?> SimulationState

        // Add a field stash and an active corpse in Day 1 snapshot for presentation gating checks
        let containerId = day1Raid.LootNodes |> Map.findKey (fun _ n -> n.Kind = LootNodeKind.Container) |> NodeId.value
        let containerSnap = (Interop.ToSnapshot day1Raid).LootNodes |> Array.find (fun n -> n.Id = containerId)
        let fieldStashSnap : LootNodeSnapshotDto =
            { containerSnap with
                Id = "field-stash-d1-1"
                Label = "Field Stash (Day 1)"
                Position = Vec3.create 28.0f 0.0f -32.0f }
        let corpseSnap : LootNodeSnapshotDto =
            { Id = "corpse-patrol-1"
              Kind = LootNodeKind.Corpse
              Position = Vec3.create 30.0f 0.0f -34.0f
              Label = "Corpse (patrol-1)"
              Contents = Array.empty
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 20.0f }

        let emptyDiscovered : IReadOnlyCollection<string> = [||]
        Assert.False(shouldDisplayLootInParish.Invoke(null, [| box containerSnap; box true; box false; box emptyDiscovered |]) :?> bool)
        Assert.False(shouldDisplayLootInParish.Invoke(null, [| box fieldStashSnap; box true; box false; box emptyDiscovered |]) :?> bool)
        Assert.False(shouldDisplayLootInParish.Invoke(null, [| box corpseSnap; box true; box false; box emptyDiscovered |]) :?> bool)

        // Legacy raid continues displaying containers & locked fixtures even without live LOS
        let wireSnap = (Interop.ToSnapshot day1Raid).TacticalFixtures.[0]
        Assert.False(shouldDisplayFixtureInParish.Invoke(null, [| box wireSnap; box true; box false; box emptyDiscovered |]) :?> bool)
        Assert.True(shouldDisplayLootInParish.Invoke(null, [| box containerSnap; box false; box false; box emptyDiscovered |]) :?> bool)
        Assert.True(shouldDisplayFixtureInParish.Invoke(null, [| box wireSnap; box false; box false; box emptyDiscovered |]) :?> bool)

        // Corpse follows live LOS only (even if its ID were in discoveredIds)
        let corpseOnlySet : IReadOnlyCollection<string> = [| corpseSnap.Id |]
        Assert.False(shouldDisplayLootInParish.Invoke(null, [| box corpseSnap; box true; box false; box corpseOnlySet |]) :?> bool)
        Assert.True(shouldDisplayLootInParish.Invoke(null, [| box corpseSnap; box true; box true; box emptyDiscovered |]) :?> bool)

        // Spot an occupation prop + the container + the breach fixture on Day 1 via live visibility predicate
        let day1Snap = Interop.ToSnapshot day1Raid
        let snapshotWithExtra =
            SimulationSnapshotDto(
                day1Snap.ElapsedSeconds, day1Snap.Soldiers, day1Snap.Patrol, day1Snap.IsPatrolRouted, day1Snap.Outcome,
                day1Snap.PatrolRetreatExit, day1Snap.HasBergenCache, day1Snap.BergenCachePosition, day1Snap.FirstAidKits,
                day1Snap.ExtractedSoldierIds, day1Snap.LostSoldierIds, day1Snap.Drone, day1Snap.Weather,
                day1Snap.EffectiveSightRange, day1Snap.Roe, day1Snap.PatrolGoal, day1Snap.HasCampfire, day1Snap.CampfirePosition,
                day1Snap.PatrolFallbackState, day1Snap.CanExtract,
                Array.append day1Snap.LootNodes [| fieldStashSnap; corpseSnap |],
                day1Snap.CachedBergenLoot, day1Snap.TrackAmmo, day1Snap.EnablePatrolRunners, day1Snap.EscapedRunnerIds,
                day1Snap.IsQrfEnabled, day1Snap.HasQrfTimer, day1Snap.QrfRemainingSeconds, day1Snap.HasCommsRelay,
                day1Snap.IsRelayRigged, day1Snap.CanRigRelay, day1Snap.MapBounds, day1Snap.HasBaseEntrance,
                day1Snap.BaseEntranceZone, day1Snap.CanRetreatMapEdge, day1Snap.HasBaseExposure, day1Snap.BaseExposure,
                day1Snap.QrfPhase, day1Snap.QrfWaveCount, day1Snap.IsQrfWaveActive, day1Snap.ActiveGrenades,
                day1Snap.HasSiteRadioConfirmTimer, day1Snap.SiteRadioConfirmRemainingSeconds, day1Snap.TacticalFixtures,
                day1Snap.SmokeClouds, day1Snap.EmplacedClaymores, day1Snap.IsUntouchedSortie, day1Snap.CanScrubSortie,
                day1Snap.IsSortieScrubbed, day1Snap.ExtractionTier, day1Snap.DiscoveredOccupationIds)

        let propAnchors =
            let list = System.Collections.ArrayList()
            list.Add(Activator.CreateInstance(anchorType, [| box "occ-garrison-tent"; box 25.0f; box -30.0f |])) |> ignore
            list.Add(Activator.CreateInstance(anchorType, [| box "occ-far-radar"; box -70.0f; box -90.0f |])) |> ignore
            let typedArr = Array.CreateInstance(anchorType, list.Count)
            list.CopyTo(typedArr, 0)
            typedArr

        let isVisibleInZone = Func<float32, float32, bool>(fun x z -> x >= 20.0f && z >= -35.0f && z <= -25.0f)
        let spottedIds =
            collectNewIds.Invoke(null, [| box snapshotWithExtra; box propAnchors; box isVisibleInZone |]) :?> string[]

        Assert.Contains("occ-garrison-tent", spottedIds)
        Assert.Contains(fixtureWireId, spottedIds)
        Assert.Contains(fieldStashSnap.Id, spottedIds)
        Assert.DoesNotContain("occ-far-radar", spottedIds)
        Assert.DoesNotContain(corpseSnap.Id, spottedIds)

        let recordedRaid =
            tryRecordDiscovered.Invoke(null, [| box day1Raid; box (spottedIds :> IReadOnlyCollection<string>) |]) :?> SimulationState
        let finishedDay1 =
            { recordedRaid with
                HasSortieActivity = true
                Outcome = Victory(recordedRaid.Soldiers |> Map.keys |> Seq.toList, []) }

        let completed =
            tryCompleteCampaignRaid.Invoke(null, [| coord; box finishedDay1; box true |]) :?> bool
        Assert.True(completed)

        Assert.NotNull(queueRaid.Invoke(coord, Array.empty))
        let day2Raid = consumeParish.Invoke(coord, [| box mapDef |]) :?> SimulationState
        let day2Snap = Interop.ToSnapshot day2Raid
        Assert.Contains("occ-garrison-tent", day2Snap.DiscoveredOccupationIds)
        Assert.Contains(fixtureWireId, day2Snap.DiscoveredOccupationIds)

        let day2DiscoveredSet : IReadOnlyCollection<string> = day2Snap.DiscoveredOccupationIds
        Assert.True(shouldRevealProp.Invoke(null, [| box true; box false; box (Array.Exists(day2Snap.DiscoveredOccupationIds, fun id -> id = "occ-garrison-tent")) |]) :?> bool)
        Assert.True(shouldDisplayFixtureInParish.Invoke(null, [| box wireSnap; box true; box false; box day2DiscoveredSet |]) :?> bool))
