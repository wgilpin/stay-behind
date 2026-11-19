module StayBehind.Core.Tests.SortieScrubAndExtractionTiersTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: string -> Assembly -> unit) : unit =
    let root = findRepoRoot ()
    let binDir = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = AssemblyLoadContext("StayBehindSortieScrubTest", isCollectible = true)
    ctx.add_Resolving(fun loadCtx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then loadCtx.LoadFromAssemblyPath(candidate) else null)
    try
        action root (ctx.LoadFromAssemblyPath(dllPath))
    finally
        ctx.Unload()

let private mkWoodlandMapDef () : RaidMapDefinition =
    let center = Vec3.create 0.0f 0.0f 24.0f
    { SiteId = "roadside-relay"
      Bounds = MapBounds.create -30.0f 30.0f -60.0f 30.0f
      BaseEntrance = { Center = center; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
          [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -1.5f 0.0f 24.0f }
            { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 24.0f }
            { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create -1.5f 0.0f 22.5f }
            { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 1.5f 0.0f 22.5f } ]
      BivouacPatrolSpawns =
          [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create 0.0f 0.0f -35.0f; Waypoints = [ Vec3.create 0.0f 0.0f -35.0f ] }
            { Id = ActorId "patrol-2"; SpawnPosition = Vec3.create 5.0f 0.0f -35.0f; Waypoints = [ Vec3.create 5.0f 0.0f -35.0f ] } ]
      SweepPatrolSpawns = []
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ Vec3.create 0.0f 0.0f -55.0f ]
      GarrisonQrfAnchor = None
      RetreatExits = [ Vec3.create 0.0f 0.0f -58.0f ]
      LootAnchors = Map.ofList [ NodeId "relay-pharmacy-shelves", Vec3.create -8.0f 0.0f -20.0f ]
      CommsRelayAnchor = Some(Vec3.create 0.0f 0.0f -30.0f)
      TacticalFixtures =
          Map.ofList
              [ NodeId Sabotage.RelayMastPe8FixtureId,
                { Id = NodeId Sabotage.RelayMastPe8FixtureId
                  Kind = TacticalFixtureKind.ExteriorPe8Target
                  Position = Vec3.create 0.0f 0.0f -30.0f
                  Label = "Relay Mast"
                  State = TacticalFixtureState.Intact }
                NodeId "wire-east",
                { Id = NodeId "wire-east"
                  Kind = TacticalFixtureKind.WireFenceBreach
                  Position = Vec3.create 8.0f 0.0f -10.0f
                  Label = "Perimeter Wire"
                  State = TacticalFixtureState.Locked } ] }

[<Fact>]
let ``SortieResolution_detects_untouched_sortie_and_classifies_Scrubbed_Withdrawn_and_MissionComplete_tiers`` () =
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    let op = { Operation.createNew () with TargetSite = RoadsideRelay }
    let raid0 = OperationRaidFold.beginRaidWithMap op (mkWoodlandMapDef ())
    let snap0 = Interop.ToSnapshot raid0

    // 1. Fresh woodland campaign sortie starts untouched and scrubbable
    Assert.True(SortieResolution.isUntouchedSortie raid0)
    Assert.True(SortieResolution.canScrubSortie raid0)
    Assert.True(snap0.IsUntouchedSortie)
    Assert.True(snap0.CanScrubSortie)
    Assert.False(snap0.IsSortieScrubbed)
    Assert.Equal(SortieExtractionTier.SortieScrubbed, SortieResolution.classifyExtractionTier raid0)
    Assert.Equal(SortieExtractionTier.SortieScrubbed, snap0.ExtractionTier)

    // 2. Confirmed "sortie:scrub" via UseKitItem sets IsSortieScrubbed = true and extracts at BaseEntranceZone as SortieScrubbed (ev.Hit = false)
    let scrubStep =
        Interop.Step
            raid0
            0.1f
            [| PlayerCommandDto.UseKitItem("soldier-1", "sortie:scrub") |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Victory, scrubStep.Snapshot.Outcome)
    Assert.True(scrubStep.State.IsSortieScrubbed)
    Assert.True(scrubStep.Snapshot.IsSortieScrubbed)
    Assert.Equal(SortieExtractionTier.SortieScrubbed, scrubStep.Snapshot.ExtractionTier)
    let scrubEv = scrubStep.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
    Assert.False(scrubEv.Hit)

    // 3. Any loot, breach, wound, patrol casualty, drone flight, or QRF turns IsUntouchedSortie false -> WithdrawnToHideout
    let lootedRaid =
        { raid0 with
            Soldiers =
                raid0.Soldiers
                |> Map.change
                    (ActorId "soldier-1")
                    (Option.map (fun s ->
                        { s with
                            CarriedBergenLoot =
                                [ { Kind = SupplyKind.Rations
                                    Quantity = 2 } ] })) }
    Assert.False(SortieResolution.isUntouchedSortie lootedRaid)
    Assert.False(SortieResolution.canScrubSortie lootedRaid)
    Assert.Equal(SortieExtractionTier.WithdrawnToHideout, SortieResolution.classifyExtractionTier lootedRaid)

    let breachedRaid =
        { raid0 with
            TacticalFixtures =
                raid0.TacticalFixtures
                |> Map.change (NodeId "wire-east") (Option.map (fun f -> { f with State = TacticalFixtureState.Open })) }
    Assert.False(SortieResolution.isUntouchedSortie breachedRaid)
    Assert.Equal(SortieExtractionTier.WithdrawnToHideout, SortieResolution.classifyExtractionTier breachedRaid)

    let casualtyRaid =
        { raid0 with
            Patrol =
                raid0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m -> { m with Hp = 0 })) }
    Assert.False(SortieResolution.isUntouchedSortie casualtyRaid)
    Assert.Equal(SortieExtractionTier.WithdrawnToHideout, SortieResolution.classifyExtractionTier casualtyRaid)

    let withdrawnStep =
        Interop.Step
            lootedRaid
            0.1f
            [| PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Victory, withdrawnStep.Snapshot.Outcome)
    Assert.False(withdrawnStep.Snapshot.IsSortieScrubbed)
    Assert.Equal(SortieExtractionTier.WithdrawnToHideout, withdrawnStep.Snapshot.ExtractionTier)
    let withdrawnEv = withdrawnStep.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
    Assert.False(withdrawnEv.Hit)

    // 4. Armed relay mast PE8 (or IsRelayRigged = true) -> MissionComplete (ev.Hit = true)
    let sabotagedRaid =
        { raid0 with
            IsRelayRigged = true
            TacticalFixtures =
                raid0.TacticalFixtures
                |> Map.change
                    (NodeId Sabotage.RelayMastPe8FixtureId)
                    (Option.map (fun f -> { f with State = TacticalFixtureState.DelayArmed 55.0f })) }
    Assert.False(SortieResolution.isUntouchedSortie sabotagedRaid)
    Assert.Equal(SortieExtractionTier.MissionComplete, SortieResolution.classifyExtractionTier sabotagedRaid)
    let completeStep =
        Interop.Step
            sabotagedRaid
            0.1f
            [| PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Victory, completeStep.Snapshot.Outcome)
    Assert.Equal(SortieExtractionTier.MissionComplete, completeStep.Snapshot.ExtractionTier)
    let completeEv = completeStep.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
    Assert.True(completeEv.Hit)

    // 5. Standalone Slice 1 (AllowOpenExtraction = false, IsPatrolRouted = true) -> MissionComplete
    let slice1 = { Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()) with IsPatrolRouted = true }
    Assert.Equal(SortieExtractionTier.MissionComplete, SortieResolution.classifyExtractionTier slice1)

[<Fact>]
let ``Confirmed_sortie_scrub_resolves_back_to_same_Hideout_day_preserving_intel_readiness_and_stocks`` () =
    let baseOp = Operation.createNew ()
    // Put campaign on final day (Day 7 / 7) in Rain, with active radio intel and flat drone + 2 spare batteries
    let day7Op =
        { baseOp with
            Day = baseOp.MaxDays
            Weather = WeatherCondition.Rain
            HasRadioWeatherIntel = true
            HasRadioPatrolIntel = true
            DroneCharge = 0.0f
            Supplies = { baseOp.Supplies with DroneBatteries = 2 } }

    let raid0 = OperationRaidFold.beginRaidWithMap day7Op (mkWoodlandMapDef ())
    let scrubStep =
        Interop.Step
            raid0
            0.1f
            [| PlayerCommandDto.UseKitItem("soldier-1", "sortie:scrub") |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Victory, scrubStep.Snapshot.Outcome)
    Assert.True(scrubStep.State.IsSortieScrubbed)

    // Resolving a confirmed scrub stays on Day 7 (Active, NOT Day 8 OperationDefeat) and preserves readiness, intel, and stocks
    let afterScrub = Operation.resolveRaid day7Op scrubStep.State
    Assert.Equal(day7Op.Day, afterScrub.Day)
    Assert.Equal(OperationOutcome.OperationActive, afterScrub.Outcome)
    Assert.True(afterScrub.HasRadioWeatherIntel)
    Assert.True(afterScrub.HasRadioPatrolIntel)
    Assert.Equal(0.0f, afterScrub.DroneCharge, 4)
    Assert.Equal(2, afterScrub.Supplies.DroneBatteries)
    Assert.Equal(day7Op.Armoury, afterScrub.Armoury)
    for kv in day7Op.Roster do
        let afterSoldier = afterScrub.Roster.[kv.Key]
        Assert.Equal(kv.Value.Readiness, afterSoldier.Readiness)
        Assert.Equal(kv.Value.Hp, afterSoldier.Hp)

    // Non-scrubbed extraction on Day 7 without rigging relay still advances to Day 8 -> OperationDefeat
    let lootedRaid =
        { raid0 with
            Soldiers =
                raid0.Soldiers
                |> Map.change
                    (ActorId "soldier-1")
                    (Option.map (fun s ->
                        { s with
                            CarriedBergenLoot = [ { Kind = SupplyKind.Rations; Quantity = 1 } ] })) }
    let withdrawnStep =
        Interop.Step
            lootedRaid
            0.1f
            [| PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty))
    let afterWithdrawn = Operation.resolveRaid day7Op withdrawnStep.State
    Assert.Equal(day7Op.Day + 1, afterWithdrawn.Day)
    Assert.Equal(OperationOutcome.OperationDefeat, afterWithdrawn.Outcome)

[<Fact>]
let ``CommandController_and_TacticalHud_gate_untouched_hatch_exit_behind_Confirm_Scrub_Sortie_prompt`` () =
    withStayBehindAssembly (fun root asm ->
        let hudTscnPath = Path.Combine(root, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn")
        let hudTscn = File.ReadAllText(hudTscnPath)
        Assert.DoesNotContain("BoxMesh", hudTscn)
        Assert.Contains("ScrubSortieBanner", hudTscn)
        Assert.Contains("CONFIRM SCRUB SORTIE?", hudTscn)
        Assert.Contains("ConfirmScrubSortieButton", hudTscn)
        Assert.Contains("CancelScrubSortieButton", hudTscn)

        for btnName in [ "ConfirmScrubSortieButton"; "CancelScrubSortieButton" ] do
            let rx = Regex($"""\[node name="{btnName}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
            let m = rx.Match(hudTscn)
            Assert.True(m.Success, $"Expected Button node {btnName} in TacticalHud.tscn")
            Assert.Contains("mouse_filter = 0", m.Groups.[1].Value)
            Assert.Contains("focus_mode = 0", m.Groups.[1].Value)

        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let shouldPrompt = cmdType.GetMethod("ShouldPromptScrubSortie", BindingFlags.Public ||| BindingFlags.Static)
        let resolveAction = cmdType.GetMethod("ResolveExtractRequestAction", BindingFlags.Public ||| BindingFlags.Static)
        let isBaseExtractCmd = cmdType.GetMethod("IsBaseEntranceExtractCommand", BindingFlags.Public ||| BindingFlags.Static)
        let tryBuildScrub = cmdType.GetMethod("TryBuildScrubSortieCommand", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldPrompt)
        Assert.NotNull(resolveAction)
        Assert.NotNull(isBaseExtractCmd)
        Assert.NotNull(tryBuildScrub)

        let op = { Operation.createNew () with TargetSite = RoadsideRelay }
        let raid0 = OperationRaidFold.beginRaidWithMap op (mkWoodlandMapDef ())
        let snap0 = Interop.ToSnapshot raid0

        // Untouched woodland sortie prompts confirmation first (1 = OpenScrubPrompt), then dispatches scrub (2 = DispatchScrubSortie)
        Assert.True(shouldPrompt.Invoke(null, [| box snap0 |]) :?> bool)
        Assert.Equal(1, Convert.ToInt32(resolveAction.Invoke(null, [| box snap0; box false |])))
        Assert.Equal(2, Convert.ToInt32(resolveAction.Invoke(null, [| box snap0; box true |])))

        // Base-entrance right-click Extract command is recognized for interception on woodland maps
        Assert.True(isBaseExtractCmd.Invoke(null, [| box snap0; box (PlayerCommandDto.Extract("soldier-1")) |]) :?> bool)
        Assert.False(isBaseExtractCmd.Invoke(null, [| box snap0; box (PlayerCommandDto.Move("soldier-1", Vec3.zero)) |]) :?> bool)

        // ConfirmScrubSortie builds UseKitItem("soldier-2", "sortie:scrub")
        let buildArgs : obj[] = [| box snap0; box "soldier-2"; box Unchecked.defaultof<PlayerCommandDto> |]
        Assert.True(tryBuildScrub.Invoke(null, buildArgs) :?> bool)
        let scrubCmd = buildArgs.[2] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.UseKitItem, scrubCmd.Kind)
        Assert.Equal("soldier-2", scrubCmd.ActorId)
        Assert.Equal("sortie:scrub", scrubCmd.TargetId)

        // Once sortie has loot/combat activity, ShouldPromptScrubSortie is false and E extracts immediately (3 = DispatchNormalExtract)
        let touchedRaid =
            { raid0 with
                Soldiers =
                    raid0.Soldiers
                    |> Map.change
                        (ActorId "soldier-1")
                        (Option.map (fun s ->
                            { s with CarriedBergenLoot = [ { Kind = SupplyKind.Fuel; Quantity = 1 } ] })) }
        let touchedSnap = Interop.ToSnapshot touchedRaid
        Assert.False(shouldPrompt.Invoke(null, [| box touchedSnap |]) :?> bool)
        Assert.Equal(3, Convert.ToInt32(resolveAction.Invoke(null, [| box touchedSnap; box false |]))))

[<Fact>]
let ``TacticalHud_and_CombatAudioPresenter_split_banners_and_gate_victory_sting_by_extraction_tier`` () =
    withStayBehindAssembly (fun _ asm ->
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let audioType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let formatTitle = hudType.GetMethod("FormatExtractionBannerTitleText", BindingFlags.Public ||| BindingFlags.Static)
        let formatSummary = hudType.GetMethod("FormatVictoryExtractionSummaryText", BindingFlags.Public ||| BindingFlags.Static)
        let resolveSting = audioType.GetMethod("TryResolveActionOrStingCue", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatTitle)
        Assert.NotNull(formatSummary)
        Assert.NotNull(resolveSting)

        let tryResolveCue (ev: SimEventDto) =
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolveSting.Invoke(null, args) :?> bool
            let cueKey = if isNull args.[1] then "" else args.[1] :?> string
            let is2D = args.[2] :?> bool
            ok, cueKey, is2D

        let op = { Operation.createNew () with TargetSite = RoadsideRelay }
        let raid0 = OperationRaidFold.beginRaidWithMap op (mkWoodlandMapDef ())
        let blindSensors = SensorSnapshotDto(Array.empty)

        // 1. SortieScrubbed -> neutral title, SAME DAY summary, NO victory sting
        let scrubRes = Interop.Step raid0 0.1f [| PlayerCommandDto.UseKitItem("soldier-1", "sortie:scrub") |] blindSensors
        let scrubEv = scrubRes.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
        Assert.Equal("SORTIE SCRUBBED — RETURNED TO HIDEOUT", formatTitle.Invoke(null, [| box scrubRes.Snapshot |]) :?> string)
        let scrubSummary = formatSummary.Invoke(null, [| box scrubRes.Snapshot |]) :?> string
        Assert.Contains("EXTRACTED: 4 | LOST: 0", scrubSummary)
        Assert.Contains("SAME DAY", scrubSummary)
        let okScrub, _, _ = tryResolveCue scrubEv
        Assert.False(okScrub)

        // 2. WithdrawnToHideout (scavenged supplies, no primary sabotage) -> WITHDRAWN TO HIDEOUT, HAUL count, NO victory sting
        let hauledRaid =
            { raid0 with
                Soldiers =
                    raid0.Soldiers
                    |> Map.change
                        (ActorId "soldier-1")
                        (Option.map (fun s ->
                            { s with
                                CarriedBergenLoot = [ { Kind = SupplyKind.Rations; Quantity = 2 } ] })) }
        let withdrawnRes = Interop.Step hauledRaid 0.1f [| PlayerCommandDto.ExtractSquad() |] blindSensors
        let withdrawnEv = withdrawnRes.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
        Assert.Equal("WITHDRAWN TO HIDEOUT", formatTitle.Invoke(null, [| box withdrawnRes.Snapshot |]) :?> string)
        let withdrawnSummary = formatSummary.Invoke(null, [| box withdrawnRes.Snapshot |]) :?> string
        Assert.Contains("EXTRACTED: 4 | LOST: 0", withdrawnSummary)
        Assert.Contains("HAUL: 2", withdrawnSummary)
        let okWithdrawn, _, _ = tryResolveCue withdrawnEv
        Assert.False(okWithdrawn)

        // 3. MissionComplete (sabotage rigged) -> MISSION COMPLETE — EXTRACTED + sting_mission_victory 2D sting
        let sabotagedRaid =
            { raid0 with
                IsRelayRigged = true
                TacticalFixtures =
                    raid0.TacticalFixtures
                    |> Map.change
                        (NodeId Sabotage.RelayMastPe8FixtureId)
                        (Option.map (fun f -> { f with State = TacticalFixtureState.DelayArmed 52.0f })) }
        let completeRes = Interop.Step sabotagedRaid 0.1f [| PlayerCommandDto.ExtractSquad() |] blindSensors
        let completeEv = completeRes.Events |> Array.find (fun e -> e.Kind = SimEventKind.SquadExtracted)
        Assert.Equal("MISSION COMPLETE — EXTRACTED", formatTitle.Invoke(null, [| box completeRes.Snapshot |]) :?> string)
        let okComplete, cueComplete, is2DComplete = tryResolveCue completeEv
        Assert.True(okComplete)
        Assert.Equal("sting_mission_victory", cueComplete)
        Assert.True(is2DComplete))



