module StayBehind.Core.Tests.CorkboardLayoutModelTests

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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        ctx.Unload()

let private prop<'T> (name: string) (target: obj) : 'T =
    let p = target.GetType().GetProperty(name, BindingFlags.Public ||| BindingFlags.Instance)
    Assert.NotNull(p)
    p.GetValue(target) :?> 'T

let private propObj (name: string) (target: obj) : obj =
    let p = target.GetType().GetProperty(name, BindingFlags.Public ||| BindingFlags.Instance)
    Assert.NotNull(p)
    p.GetValue(target)

let private toObjArray (value: obj) : obj[] =
    let enumerable = value :?> System.Collections.IEnumerable
    [| for item in enumerable -> item |]

let private makeNode
    (id: string)
    (title: string)
    (note: string)
    (tier: int)
    (kind: SabotageNodeKindDto)
    (gate: SabotageGateKindDto)
    (status: SabotageNodeStatusDto)
    (poiId: string)
    (isBurnable: bool)
    : SabotageNodeDto =
    { Id = id
      Title = title
      BriefNote = note
      Tier = tier
      Kind = kind
      Gate = gate
      Status = status
      PoiInstanceId = poiId
      WorldNodeId = ""
      IsBurnable = isBurnable }

let private makeSyntheticSnapshot () : SabotageGraphSnapshotDto =
    let nodes =
        [| makeNode "n-hidden" "Hidden Lead" "Should never render." 0 SabotageNodeKindDto.IntelLead SabotageGateKindDto.OrGate SabotageNodeStatusDto.Hidden ParishIds.FarmsteadPoiInstanceId true
           makeNode "n-rumoured" "Signal Cipher Ledger" "Locate sentry cipher notes." 0 SabotageNodeKindDto.IntelLead SabotageGateKindDto.OrGate SabotageNodeStatusDto.Rumoured "scavenge_cottage_01" true
           makeNode "n-verified" "Feeder Wiring Schematic" "Trace feeder lines." 1 SabotageNodeKindDto.PhysicalAccess SabotageGateKindDto.AndGate SabotageNodeStatusDto.Verified ParishIds.RoadsideRelayPoiInstanceId true
           makeNode "n-prepared" "Fuel Reserve Demolition" "Primary fuel sabotaged." 1 SabotageNodeKindDto.SystemicCoupling SabotageGateKindDto.AndGate SabotageNodeStatusDto.Prepared ParishIds.FarmsteadPoiInstanceId false
           makeNode "n-burned" "Covert Cipher Entry" "Codes rotated after alert." 2 SabotageNodeKindDto.HeadworksVector SabotageGateKindDto.AndGate SabotageNodeStatusDto.Burned ParishIds.RussianGarrisonPoiInstanceId true
           makeNode "n-heavy-vec" "Heavy Ordnance Breach" "Force outer bunker shutter." 2 SabotageNodeKindDto.HeadworksVector SabotageGateKindDto.AndGate SabotageNodeStatusDto.Verified ParishIds.RussianGarrisonPoiInstanceId false
           makeNode "n-crown" "Bunker Headworks" "Destroy garrison headworks." 3 SabotageNodeKindDto.CrownJewel SabotageGateKindDto.OrGate SabotageNodeStatusDto.Verified ParishIds.RussianGarrisonPoiInstanceId false |]
    let edges : SabotageEdgeDto[] =
        [| { SabotageEdgeDto.FromId = "n-hidden"; ToId = "n-verified"; GateKind = SabotageGateKindDto.AndGate }
           { SabotageEdgeDto.FromId = "n-rumoured"; ToId = "n-verified"; GateKind = SabotageGateKindDto.AndGate }
           { SabotageEdgeDto.FromId = "n-verified"; ToId = "n-heavy-vec"; GateKind = SabotageGateKindDto.AndGate }
           { SabotageEdgeDto.FromId = "n-prepared"; ToId = "n-heavy-vec"; GateKind = SabotageGateKindDto.AndGate }
           { SabotageEdgeDto.FromId = "n-burned"; ToId = "n-crown"; GateKind = SabotageGateKindDto.OrGate }
           { SabotageEdgeDto.FromId = "n-heavy-vec"; ToId = "n-crown"; GateKind = SabotageGateKindDto.OrGate } |]
    let hardening =
        [| { PoiInstanceId = "scavenge_cottage_01"; HardeningLevel = 0; FloodlightsActive = false; BuddyPairsEnabled = false; HasLastIncidentNight = false; LastIncidentNight = 0 }
           { PoiInstanceId = ParishIds.RoadsideRelayPoiInstanceId; HardeningLevel = 1; FloodlightsActive = true; BuddyPairsEnabled = false; HasLastIncidentNight = true; LastIncidentNight = 1 }
           { PoiInstanceId = ParishIds.RussianGarrisonPoiInstanceId; HardeningLevel = 2; FloodlightsActive = true; BuddyPairsEnabled = true; HasLastIncidentNight = true; LastIncidentNight = 2 } |]
    SabotageGraphSnapshotDto(
        true,
        404u,
        7,
        2,
        true,
        false,
        nodes,
        edges,
        [| "n-heavy-vec" |],
        true,
        false,
        false,
        Array.empty,
        [| ParishIds.RoadsideRelayPoiInstanceId; ParishIds.RussianGarrisonPoiInstanceId |],
        hardening)

let private rectOverlaps (a: obj) (b: obj) : bool =
    let ax = prop<float32> "X" a
    let ay = prop<float32> "Y" a
    let aw = prop<float32> "Width" a
    let ah = prop<float32> "Height" a
    let bx = prop<float32> "X" b
    let by = prop<float32> "Y" b
    let bw = prop<float32> "Width" b
    let bh = prop<float32> "Height" b
    ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by

[<Fact>]
let ``ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening`` () =
    withStayBehindAssembly (fun _ asm ->
        let modelType = asm.GetType("StayBehind.Presentation.CorkboardLayoutModel", true)
        let computeLayout = modelType.GetMethod("ComputeLayout", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(computeLayout)

        // AC-1 & AC-5: Verify across multiple seeds and both 960x420 and compact 720x360 canvases
        for seed in [ 101u; 202u; 777u ] do
            let op = Interop.CreateNewParishOperationWithSeed seed
            let snap = Interop.GetSabotageGraphSnapshot op
            for (width, height) in [ 960.0f, 420.0f; 720.0f, 360.0f ] do
                let layout1 = computeLayout.Invoke(null, [| box snap; box width; box height |])
                let layout2 = computeLayout.Invoke(null, [| box snap; box width; box height |])
                let cards1 = propObj "Cards" layout1 |> toObjArray
                let cards2 = propObj "Cards" layout2 |> toObjArray
                let yarns1 = propObj "Yarns" layout1 |> toObjArray
                let yarns2 = propObj "Yarns" layout2 |> toObjArray

                let expectedVisible = snap.Nodes |> Array.filter (fun n -> n.Status <> SabotageNodeStatusDto.Hidden)
                Assert.Equal(expectedVisible.Length, cards1.Length)
                Assert.Equal(cards1.Length, cards2.Length)
                Assert.Equal(yarns1.Length, yarns2.Length)

                // Every card inside canvas bounds and no overlapping pairs
                for i in 0 .. cards1.Length - 1 do
                    let rect = propObj "Rect" cards1.[i]
                    let x = prop<float32> "X" rect
                    let y = prop<float32> "Y" rect
                    let w = prop<float32> "Width" rect
                    let h = prop<float32> "Height" rect
                    Assert.True(x >= 0.0f && y >= 0.0f && w > 0.0f && h > 0.0f, $"Invalid rect on seed {seed}")
                    Assert.True(x + w <= width + 0.01f && y + h <= height + 0.01f, $"Card out of bounds on {width}x{height}")

                    // Bit-for-bit determinism
                    let rect2 = propObj "Rect" cards2.[i]
                    Assert.Equal(prop<string> "NodeId" cards1.[i], prop<string> "NodeId" cards2.[i])
                    Assert.Equal(x, prop<float32> "X" rect2)
                    Assert.Equal(y, prop<float32> "Y" rect2)
                    Assert.Equal(w, prop<float32> "Width" rect2)
                    Assert.Equal(h, prop<float32> "Height" rect2)

                    for j in i + 1 .. cards1.Length - 1 do
                        let otherRect = propObj "Rect" cards1.[j]
                        Assert.False(rectOverlaps rect otherRect, $"Overlapping cards {i} and {j} on {width}x{height}")

                // Strictly increasing X by tier 0..3
                let tierX (tier: int) =
                    cards1
                    |> Array.filter (fun c -> prop<int> "Tier" c = tier)
                    |> Array.map (fun c -> prop<float32> "X" (propObj "Rect" c))
                    |> Array.distinct
                for t in 0 .. 2 do
                    let xsCurr = tierX t
                    let xsNext = tierX (t + 1)
                    Assert.NotEmpty(xsCurr)
                    Assert.NotEmpty(xsNext)
                    Assert.True(Array.max xsCurr < Array.min xsNext, $"Tier {t} X must be strictly less than Tier {t + 1} X")

                // Yarn determinism
                for i in 0 .. yarns1.Length - 1 do
                    let s1 = propObj "Start" yarns1.[i]
                    let s2 = propObj "Start" yarns2.[i]
                    let e1 = propObj "End" yarns1.[i]
                    let e2 = propObj "End" yarns2.[i]
                    Assert.Equal(prop<float32> "X" s1, prop<float32> "X" s2)
                    Assert.Equal(prop<float32> "Y" s1, prop<float32> "Y" s2)
                    Assert.Equal(prop<float32> "X" e1, prop<float32> "X" e2)
                    Assert.Equal(prop<float32> "Y" e1, prop<float32> "Y" e2)

        // AC-1, AC-2, AC-3: Synthetic snapshot with Hidden node, AND/OR edges, all 4 pin states, hardening 0..2 & countdown
        let synth = makeSyntheticSnapshot ()
        let synthLayout = computeLayout.Invoke(null, [| box synth; box 960.0f; box 420.0f |])
        let synthCards = propObj "Cards" synthLayout |> toObjArray
        let synthYarns = propObj "Yarns" synthLayout |> toObjArray

        // Hidden node excluded
        Assert.DoesNotContain(synthCards, fun c -> prop<string> "NodeId" c = "n-hidden")
        Assert.Equal(6, synthCards.Length)

        // Distinct PinState per status
        let pinOf id =
            let card = synthCards |> Array.find (fun c -> prop<string> "NodeId" c = id)
            (propObj "PinState" card).ToString()
        Assert.Equal("Rumoured", pinOf "n-rumoured")
        Assert.Equal("Verified", pinOf "n-verified")
        Assert.Equal("Prepared", pinOf "n-prepared")
        Assert.Equal("Burned", pinOf "n-burned")

        // Hardening flags on cards
        let verifiedCard = synthCards |> Array.find (fun c -> prop<string> "NodeId" c = "n-verified")
        Assert.Equal(1, prop<int> "HardeningLevel" verifiedCard)
        Assert.True(prop<bool> "FloodlightsActive" verifiedCard)
        Assert.False(prop<bool> "BuddyPairsEnabled" verifiedCard)

        let heavyCard = synthCards |> Array.find (fun c -> prop<string> "NodeId" c = "n-heavy-vec")
        Assert.Equal(2, prop<int> "HardeningLevel" heavyCard)
        Assert.True(prop<bool> "FloodlightsActive" heavyCard)
        Assert.True(prop<bool> "BuddyPairsEnabled" heavyCard)

        // Countdown header summary
        Assert.Equal(5, prop<int> "NightsRemaining" synthLayout)
        Assert.Equal(7, prop<int> "OperationalClockTotalNights" synthLayout)
        Assert.True(prop<bool> "IsHeadworksVulnerable" synthLayout)
        let countdown = prop<string> "CountdownSummary" synthLayout
        Assert.Contains("5", countdown)
        Assert.Contains("VULNERABLE", countdown.ToUpperInvariant())

        // Hidden-touching edge omitted; visible AND/OR edges anchored right->left with distinct YarnStyle
        Assert.DoesNotContain(synthYarns, fun y -> prop<string> "FromId" y = "n-hidden" || prop<string> "ToId" y = "n-hidden")
        Assert.Equal(5, synthYarns.Length)
        let andYarn = synthYarns |> Array.find (fun y -> prop<string> "FromId" y = "n-rumoured" && prop<string> "ToId" y = "n-verified")
        let orYarn = synthYarns |> Array.find (fun y -> prop<string> "FromId" y = "n-heavy-vec" && prop<string> "ToId" y = "n-crown")
        Assert.Equal("SolidAnd", (propObj "YarnStyle" andYarn).ToString())
        Assert.Equal("DashedOr", (propObj "YarnStyle" orYarn).ToString())

        let andStart = propObj "Start" andYarn
        let andEnd = propObj "End" andYarn
        let rumouredRight = propObj "RightPin" (synthCards |> Array.find (fun c -> prop<string> "NodeId" c = "n-rumoured"))
        let verifiedLeft = propObj "LeftPin" verifiedCard
        Assert.Equal(prop<float32> "X" rumouredRight, prop<float32> "X" andStart)
        Assert.Equal(prop<float32> "Y" rumouredRight, prop<float32> "Y" andStart)
        Assert.Equal(prop<float32> "X" verifiedLeft, prop<float32> "X" andEnd)
        Assert.Equal(prop<float32> "Y" verifiedLeft, prop<float32> "Y" andEnd))

[<Fact>]
let ``HitTestCard_and_inspector_note_surface_brief_intel_and_highlight_shared_POI_sector_cards`` () =
    withStayBehindAssembly (fun _ asm ->
        let modelType = asm.GetType("StayBehind.Presentation.CorkboardLayoutModel", true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let computeLayout = modelType.GetMethod("ComputeLayout", flags)
        let hitTestCard = modelType.GetMethod("HitTestCard", flags)
        let buildInspector = modelType.GetMethod("BuildInspectorState", flags)
        Assert.NotNull(hitTestCard)
        Assert.NotNull(buildInspector)

        let snap = makeSyntheticSnapshot ()
        let layout = computeLayout.Invoke(null, [| box snap; box 960.0f; box 420.0f |])
        let cards = propObj "Cards" layout |> toObjArray

        // Hit-test inside every visible card's center returns that card's NodeId
        for card in cards do
            let rect = propObj "Rect" card
            let cx = prop<float32> "X" rect + (prop<float32> "Width" rect * 0.5f)
            let cy = prop<float32> "Y" rect + (prop<float32> "Height" rect * 0.5f)
            let hit = hitTestCard.Invoke(null, [| layout; box cx; box cy |]) :?> string
            Assert.Equal(prop<string> "NodeId" card, hit)

        // Hit-test outside all cards returns null
        let missTopLeft = hitTestCard.Invoke(null, [| layout; box 1.0f; box 1.0f |])
        let missFarOut = hitTestCard.Invoke(null, [| layout; box 2000.0f; box 2000.0f |])
        Assert.Null(missTopLeft)
        Assert.Null(missFarOut)

        // BuildInspectorState prioritises hovered over selected
        let hoveredWins = buildInspector.Invoke(null, [| layout; box "n-verified"; box "n-rumoured" |])
        Assert.True(prop<bool> "HasCard" hoveredWins)
        Assert.Equal("n-verified", prop<string> "ActiveNodeId" hoveredWins)
        Assert.Equal("Feeder Wiring Schematic", prop<string> "Title" hoveredWins)
        Assert.Equal("Trace feeder lines.", prop<string> "BriefNote" hoveredWins)
        Assert.Equal("VERIFIED", prop<string> "PinStatusLabel" hoveredWins)
        Assert.Equal("Roadside Relay", prop<string> "PoiLabel" hoveredWins)
        Assert.Contains("FLOODLIGHTS", prop<string> "HardeningSummary" hoveredWins)
        Assert.Contains("Feeder Wiring Schematic", prop<string> "SummaryText" hoveredWins)
        let relayHighlights = prop<string[]> "HighlightedNodeIds" hoveredWins
        Assert.Equal<string[]>([| "n-verified" |], relayHighlights)

        // Falls back to selected when not hovering, and highlights all visible cards sharing that POI
        let selectedFallback = buildInspector.Invoke(null, [| layout; null; box "n-heavy-vec" |])
        Assert.True(prop<bool> "HasCard" selectedFallback)
        Assert.Equal("n-heavy-vec", prop<string> "ActiveNodeId" selectedFallback)
        Assert.Equal("Bunker Headworks", prop<string> "PoiLabel" selectedFallback)
        Assert.Contains("LOCKED DOWN", prop<string> "HardeningSummary" selectedFallback)
        Assert.Contains("BUDDY PAIRS", prop<string> "HardeningSummary" selectedFallback)
        let garrisonHighlights = prop<string[]> "HighlightedNodeIds" selectedFallback
        Assert.Equal(3, garrisonHighlights.Length)
        Assert.Contains("n-burned", garrisonHighlights)
        Assert.Contains("n-heavy-vec", garrisonHighlights)
        Assert.Contains("n-crown", garrisonHighlights)

        // No hover and no selection returns empty inspector state
        let emptyInspector = buildInspector.Invoke(null, [| layout; null; null |])
        Assert.False(prop<bool> "HasCard" emptyInspector)
        Assert.Empty(prop<string[]> "HighlightedNodeIds" emptyInspector))

[<Fact>]
let ``CorkboardLayoutModel_source_is_godot_free_under_soft_cap_and_free_of_BoxMesh`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let sourcePath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "CorkboardLayoutModel.cs")
        Assert.True(File.Exists(sourcePath), $"Expected {sourcePath}")
        let lines = File.ReadAllLines(sourcePath)
        Assert.True(lines.Length < 400, $"Expected CorkboardLayoutModel.cs < 400 lines, actual {lines.Length}")
        let text = String.Join("\n", lines)
        Assert.DoesNotContain("Godot", text, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("BoxMesh", text, StringComparison.OrdinalIgnoreCase)

        // Verify no overloaded public methods on CorkboardLayoutModel (AGENTS.md reflection rule)
        let modelType = asm.GetType("StayBehind.Presentation.CorkboardLayoutModel", true)
        let publicMethods = modelType.GetMethods(BindingFlags.Public ||| BindingFlags.Static ||| BindingFlags.Instance ||| BindingFlags.DeclaredOnly)
        let duplicates =
            publicMethods
            |> Array.countBy (fun m -> m.Name)
            |> Array.filter (fun (_, c) -> c > 1)
        Assert.Empty(duplicates)

        // Verify FormatPoiLabel & FormatVhfLureButtonState across all states
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let fmtPoi = modelType.GetMethod("FormatPoiLabel", flags)
        let fmtLure = modelType.GetMethod("FormatVhfLureButtonState", flags)
        Assert.NotNull(fmtPoi)
        Assert.NotNull(fmtLure)

        Assert.Equal("Bunker Headworks", fmtPoi.Invoke(null, [| box ParishIds.RussianGarrisonPoiInstanceId |]) :?> string)
        Assert.Equal("Roadside Relay", fmtPoi.Invoke(null, [| box ParishIds.RoadsideRelayPoiInstanceId |]) :?> string)
        Assert.Equal("Farmstead", fmtPoi.Invoke(null, [| box ParishIds.FarmsteadPoiInstanceId |]) :?> string)
        Assert.Equal("Cottage", fmtPoi.Invoke(null, [| box "scavenge_cottage_02" |]) :?> string)

        let mkSnap avail armed consumed =
            SabotageGraphSnapshotDto(true, 1u, 7, 0, false, false, Array.empty, Array.empty, Array.empty, avail, armed, consumed)
        let lockedState = fmtLure.Invoke(null, [| box (mkSnap false false false) |])
        let readyState = fmtLure.Invoke(null, [| box (mkSnap true false false) |])
        let armedState = fmtLure.Invoke(null, [| box (mkSnap true true false) |])
        let expendedState = fmtLure.Invoke(null, [| box (mkSnap false false true) |])

        Assert.False(prop<bool> "IsEnabled" lockedState)
        Assert.Equal("VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)", prop<string> "Label" lockedState)
        Assert.True(prop<bool> "IsEnabled" readyState)
        Assert.False(prop<bool> "IsArmed" readyState)
        Assert.Equal("ARM VHF QRF LURE", prop<string> "Label" readyState)
        Assert.True(prop<bool> "IsEnabled" armedState)
        Assert.True(prop<bool> "IsArmed" armedState)
        Assert.Equal("VHF QRF LURE: ARMED (NEXT SORTIE)", prop<string> "Label" armedState)
        Assert.False(prop<bool> "IsEnabled" expendedState)
        Assert.Equal("VHF QRF LURE: EXPENDED", prop<string> "Label" expendedState))
