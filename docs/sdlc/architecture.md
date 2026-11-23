# Architecture — Stay-Behind UK (Slice 3: Causal Sabotage Graph, OB Corkboard & Sector Alert-Hardening)

## Goals

- Replace disconnected nightly POI clearing with a deterministic, pure-F# **AND/OR Causal Sabotage Graph** (`SabotageGraphState`) protecting a Night-1-gated **Bunker Headworks** target under a 7-night Russian operational countdown, with an anti-softlock solvability invariant that guarantees at least one viable attack vector always remains open.
- Couple nightly raids across time via **four leverage categories** (physical access, operational intel, cross-POI systemic couplings, and persistent dormant prep), **per-POI sector alert-hardening** (paired buddy patrols within the `5.5m` close-huddle witness window, procedural floodlights, and rotated codes / burned leads), and a pre-sortie **VHF QRF lure** toggle in the hideout.
- Render an editor-free **OB Corkboard** inside `HideoutScreen` from immutable F# graph snapshots using a pure-C# deterministic tiered layout (`CorkboardLayoutModel`) and custom `_Draw()` `Control` (`ObCorkboardControl`) with zero `.tscn` authoring or `BoxMesh` usage.

## Constraints

- Solo developer on macOS Arm64; keep `net10.0` (SDK `10.0.404` in `global.json`), `/usr/local/share/dotnet/dotnet`, Godot `4.7.2-stable` .NET, Jolt Physics 3D, zero `GodotSharp` in `StayBehind.Core` ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)), and zero new NuGet packages.
- Respect the `400`-line soft / `600`-line hard file cap (`AGENTS.md`): `Simulation.fs` (`598L`), `InteropOperationDtos.fs` (`568L`), `SimulationPresets.fs` (`566L`), `Domain.fs` (`540L`), `InteropSimulationSnapshotDto.fs` (`518L`), `OperationRaidFold.fs` (`494L`), and `HideoutScreenController*.cs` (`402–479L`) are near or over the soft cap and must not grow; new logic goes into cohesive sibling modules / `partial` classes (`< 400L`).
- Preserve existing test & reflection invariants: `PlayerCommandKind = 16` cases unchanged, zero `BoxMesh` anywhere, trailing constructor overloads on `OperationSnapshotDto` / `SimulationSnapshotDto`, `Parish = None` legacy operations untouched, `ParishMaxLivingActiveEnemies = 20` headroom for QRF waves, and `docs/sdlc/issues.md` preserved in `docs/sdlc/`.
- Keep all Slice 3 gameplay on existing procedural surface parish chunks ([ADR 0004](file:///Users/will/projects/stay-behind/docs/adr/0004-seeded-continuous-parish-canvas.md)); real-world GIS ingestion and subterranean quarry layers stay out of scope.

## Approaches considered

1. **First-Class `SabotageGraphState` on `ParishSectorState` + Flat `ParishRuntimeModifiers` Projection into `SimulationState` & `ParishSceneAssembler`:**
   Add pure-F# `SabotageGraphState` (seeded AND/OR DAG, 7-night operational clock, 3 top-level `OR` Headworks vectors, node states `Rumoured | Verified | Prepared | Burned`, armed VHF lure flag) and `Map<string, SectorHardeningState>` onto `ParishSectorState`. At sortie start (`OperationRaidFold.beginRaidWithMap`), project the graph + hardening state into a flat immutable `ParishRuntimeModifiers` record on `SimulationState` (Headworks physical gate open/sealed + active vulnerability vector, per-POI floodlight flags, per-POI buddy-pair spawn flags, armed VHF lure guard thinning/QRF delay, active intel/access pickups, and dormant charges). At raid fold (`ParishFold.foldParishAfterRaid`), fold collected leverage, systemic fixture demolitions, dormant prep, and per-POI alert incidents (corpses, blasts, completed radio calls) back into the graph and hardening map. `ParishSceneAssembler.Mutations.cs` reads those flat flags via `OperationSessionCoordinator` to spawn/toggle procedural floodlights, Headworks shutter/louvre state, and paired sentry anchor offsets without hand-authored `.tscn` variants.
   - *Trade-off:* Introduces a thin projection seam (`ParishRuntimeModifiers`) between campaign graph and tactical simulation, *but* keeps `Simulation.step` completely decoupled from DAG traversal, preserves all existing standalone raid tests untouched, enforces the "tonight's sabotage reshapes tomorrow's parish" rhythm cleanly, and makes every graph invariant, alert-hardening rule, and corkboard layout 100% unit-testable in `StayBehind.Core.Tests`.
2. **Embed `SabotageGraphState` Directly Inside `SimulationState` (Live Mid-Raid Graph Mutation):**
   Carry the full DAG on `SimulationState` so picking up intel or wrecking infrastructure mutates graph nodes live mid-raid and immediately opens/closes Headworks gates on the same night.
   - *Trade-off:* Removes the campaign-to-raid projection step, *but* bloats `SimulationState` and `Simulation.fs` (already at `598L`), collapses the multi-night causal loop into same-night clearing, and entangles tactical physics ticks with campaign-level DAG rules.
3. **Hardcoded 3-Vector Boolean Flags on `ParishSectorState` (No General DAG):**
   Extend the existing `IsRelaySabotaged` / `IsFuelSabotaged` / `IsGarrisonHqSabotaged` booleans with fixed flags for three scripted Headworks routes and only shuffle which POI holds which key.
   - *Trade-off:* Minimal new types and trivial layout, *but* cannot shuffle `AND`/`OR` prerequisite edges across seeds, reduces the corkboard to a static 3-row checklist, and forces a rewrite when Slice 4 adds underground quarry vectors.

## Recommended approach

**Approach 1 — First-Class `SabotageGraphState` on `ParishSectorState` + Flat `ParishRuntimeModifiers` Projection.** The deciding factor is preserving the clean separation between multi-night campaign state (`OperationState` / `ParishSectorState`) and per-tick tactical simulation (`SimulationState`) while keeping `Simulation.fs` under the `600L` hard cap and making seeded DAG solvability, alert-hardening, and deterministic corkboard layout fast and pure to test.

- **Keep:** `ParishBlueprint` & surface chunk catalog ([ADR 0004](file:///Users/will/projects/stay-behind/docs/adr/0004-seeded-continuous-parish-canvas.md)), `PlayerCommandKind = 16` (intel/access pickups reuse `Interact`; dormant prep & Headworks breaching reuse `UseKitItem` / `UseKitItemAt`), Slice 2E physical perception/corpse-to-radio alarm chain, and `ParishMaxLivingActiveEnemies = 20` wave headroom.
- **Add:**
  - *Pure F# (`StayBehind.Core`, all `< 400L`):*
    - `SabotageGraphTypes.fs`: `SabotageNodeId`, `SabotageNodeKind` (`IntelLead | PhysicalAccess | SystemicCoupling | DormantPrep | HeadworksVector | CrownJewel`), `SabotageNodeStatus` (`Hidden | Rumoured | Verified | Prepared | Burned`), `SabotageGateKind` (`AndGate | OrGate`), `SabotageNode`, `SabotageEdge`, `SectorHardeningState`, `SabotageGraphState` (including `OperationalClockDays = 7`, `VhfLureAvailable`, `VhfLureArmedForNextSortie`), and `ParishRuntimeModifiers`.
    - `SabotageGraph.fs`: Seeded DAG generator (4 tiers: *Intel Sources → Access & Sub-systems → 3 Headworks `OR` Vectors → Bunker Headworks*), guaranteed **non-burnable fallback vector** (Heavy Ordnance / Direct Breach can harden but never burn), `isGraphSolvable` invariant checker, leverage application, systemic coupling evaluation (e.g., cutting feeder power darkens cottage floodlights and opens Headworks backup diesel exhaust louvres tomorrow), and overnight operational countdown tick (`NightsRemaining <= 0` → `OperationDefeat`).
    - `ParishAlertHardening.fs`: Per-POI incident tracker folded from `SimulationState` (unrecovered/discovered corpses, loud blasts, completed radio alarms → increments POI hardening level, stops free `GarrisonReserve` drain on sloppy aborts), projects **buddy-pair patrol spawns** (spawning a paired mate within `~3.0m < 5.5m` close-huddle witness radius while respecting Day-1 `<= 12` mounted patrol cap), **active floodlights** (local sight-range multiplier in `AiVision` unless feeder power is cut), and **code rotation / lead burning** (marks compromised `PhysicalAccess` / stealth nodes `Burned` while preserving the non-burnable fallback).
    - `InteropSabotageGraphDtos.fs`: Flat `[<Struct>]` / immutable DTOs (`SabotageGraphSnapshotDto`, `SabotageNodeDto`, `SabotageEdgeDto`, `SectorHardeningDto`) plus `Interop.GetSabotageGraphSnapshot` and `Interop.SetVhfLureArmed`.
  - *C# Presentation & World (`StayBehind`, all `< 400L`):*
    - `CorkboardLayoutModel.cs` (pure C#, Godot-free): Deterministic 4-column tiered card placement + `AND`/`OR` yarn Bezier/polyline geometry + pin status colours (`Rumoured`, `Verified`, `Prepared`, `Burned`) + POI sector highlight mapping, unit-tested via `StayBehindAssemblyContext`.
    - `ObCorkboardControl.cs` + `HideoutScreenController.Corkboard.cs`: Custom `_Draw()` `Control` inside `HideoutScreen` rendering the corkboard panel, operational countdown banner, card hover/selection tooltip, sector highlight sync, and the one-shot **Arm VHF QRF Lure** toggle button.
    - `ParishSceneAssembler.Mutations.cs`: Data-driven world mutation pass reading `ParishRuntimeModifiers` via `OperationSessionCoordinator` to spawn/toggle procedural floodlight `SpotLight3D`s (off when feeder power cut), toggle Bunker Headworks armoured shutter/louvre visual + breachability metadata, and register buddy-pair patrol spawn offsets — zero `.tscn` scene variants or `BoxMesh`es.
- **Change:**
  - `ParishTypes.fs`: Add `SabotageGraph: SabotageGraphState` and `SectorHardening: Map<string, SectorHardeningState>` to `ParishSectorState` (initialized in `Operation.createNewParishWithSeed`).
  - `SabotageFixtures.fs`: Enforce the **Bunker Headworks hard physical state gate** — ignore `pe8` / `thermite` planting on `headworks-core` while `RuntimeModifiers.IsHeadworksVulnerable = false` (emitting a clear `SimEvent` / UI feedback instead of arming), and allow dormant staged charge persistence across nights unless that specific POI suffers an alert.
  - `AiVision.fs`: Apply a local floodlight sight-range multiplier when a soldier or corpse stands inside an active (powered) POI floodlight radius.
  - `ParishGarrison.fs`, `ParishFold.fs`, `OperationRaidFold.fs`, `OperationHideout.fs`: Hydrate `ParishRuntimeModifiers` into `SimulationState`, apply VHF lure guard thinning/QRF delay when armed, fold leverage pickups + POI hardening + dormant prep survival, prevent sloppy-abort free reserve attrition, and tick the 7-night operational countdown on day advance.
  - `ParishFold` / `OperationRaidFold` victory condition: Parish victory triggers on destroying the **Bunker Headworks** (`CrownJewel` destroyed + living extraction), replacing pure `GarrisonReserve <= 0` attrition as the primary win condition.
- **Delete / Retire:**
  - None (legacy `Parish = None` campaigns and existing standalone raid presets remain intact; `IsRelaySabotaged` / `IsFuelSabotaged` / `IsGarrisonHqSabotaged` stay mirrored from graph systemic nodes so existing DTO consumers continue working).

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, `SabotageGraphState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                         # Pure F# (zero GodotSharp, <400L per new module)
│   │   ├── SabotageGraphTypes.fs                # DAG types, SectorHardeningState, ParishRuntimeModifiers
│   │   ├── SabotageGraph.fs                     # Seeded 4-tier AND/OR DAG, solvability invariant, 7-night clock
│   │   ├── ParishAlertHardening.fs              # Per-POI incident scoring, buddy-pair spawns, floodlights, lead burns
│   │   ├── ParishTypes.fs                       # + SabotageGraph & SectorHardening on ParishSectorState
│   │   ├── AiVision.fs                          # + Local powered floodlight sight-range boost
│   │   ├── SabotageFixtures.fs                  # + Headworks physical state gate & dormant staged charge persistence
│   │   ├── ParishGarrison.fs, ParishFold.fs     # Hydrate modifiers, VHF lure thinning, fold leverage/hardening
│   │   ├── OperationHideout.fs                  # Tick 7-night operational clock, consume armed VHF lure
│   │   └── InteropSabotageGraphDtos.fs, Interop*.fs
│   └── StayBehind/
│       └── Scripts/
│           ├── Presentation/
│           │   ├── CorkboardLayoutModel.cs      # Pure C# deterministic 4-column card & yarn layout (xUnit-tested)
│           │   ├── ObCorkboardControl.cs        # Custom _Draw() Control: cards, AND/OR yarn, brass pins, tooltips
│           │   └── HideoutScreenController.Corkboard.cs # Mounts corkboard, countdown banner, VHF lure toggle
│           └── World/
│               └── ParishSceneAssembler.Mutations.cs    # Procedural floodlights, Headworks louvre/shutter, buddy offsets
└── tests/
    └── StayBehind.Core.Tests/                   # Seeded DAG/solvability, hardening, Headworks gate & corkboard layout tests
```

- **Campaign → Raid Projection Seam (`ParishSectorState` → `ParishRuntimeModifiers` → `SimulationState`):** `OperationRaidFold.beginRaidWithMap` computes `ParishRuntimeModifiers` once at sortie start from `SabotageGraph` + `SectorHardening` + `VhfLureArmedForNextSortie`. Inside `Simulation.step`, `SabotageFixtures`, `AiVision`, and `QrfWave` read only flat fields on `SimulationState.ParishModifiers` — never traversing the DAG per physics tick.
- **Raid → Campaign Fold Seam (`SimulationState` → `ParishFold` → `SabotageGraph` & `ParishAlertHardening`):** On sortie end, `ParishFold.foldParishAfterRaid` passes collected intel/access `NodeId`s, wrecked systemic fixtures, staged dormant charges, and per-POI incident records (corpses left, blasts, completed radio calls) into `SabotageGraph.applyRaidOutcome` and `ParishAlertHardening.foldIncidents`. Any burned stealth branch automatically re-verifies `SabotageGraph.isGraphSolvable` against the non-burnable fallback vector.
- **Core → Corkboard UI Seam (`Interop.GetSabotageGraphSnapshot` → `CorkboardLayoutModel` → `ObCorkboardControl`):** `HideoutScreenController.Corkboard.cs` pulls an immutable `SabotageGraphSnapshotDto` whenever `OperationSession.OperationChanged` fires, runs `CorkboardLayoutModel.ComputeLayout(snapshot, canvasSize)` to get deterministic card rects and `AND`/`OR` yarn segments, and triggers `QueueRedraw()` on `ObCorkboardControl`.

## Data

- **`SabotageGraphState` (`SabotageGraphTypes.fs`):**
  - `Seed: uint32`
  - `OperationalClockTotalNights: int` (default `7`)
  - `NightsElapsed: int` (`>= OperationalClockTotalNights` without Headworks destruction → `OperationDefeat`)
  - `Nodes: Map<SabotageNodeId, SabotageNode>` — each node carries `Id`, `Title`, `BriefNote`, `Tier` (`0..3`), `Kind`, `Gate` (`AndGate | OrGate`), `Status` (`Hidden | Rumoured | Verified | Prepared | Burned`), `PoiInstanceId: string option`, `WorldNodeId: NodeId option`, `IsBurnable: bool`
  - `Edges: SabotageEdge list` — directed `(FromId, ToId, GateKind)`
  - `ActiveCouplings: Set<SystemicCouplingKind>` (e.g., `FeederPowerCut`, `DieselLouvresOpen`, `FuelLineDisrupted`)
  - `DormantPrepByPoi: Map<string, DormantPrepEntry list>` (quiet breaches, staged remote/timed charges; cleared only if that POI suffers an alert)
  - `VhfLureAvailable: bool`, `VhfLureArmedForNextSortie: bool`, `VhfLureConsumed: bool`
- **`SectorHardeningState` (per POI `InstanceId`):**
  - `HardeningLevel: int` (`0` = Baseline, `1` = Alerted: paired buddy patrols + floodlights, `2` = Locked Down: paired patrols + floodlights + compromised codes rotated/burned)
  - `FloodlightsActive: bool` (effective runtime = `FloodlightsActive && not (ActiveCouplings.Contains FeederPowerCut)`)
  - `BuddyPairsEnabled: bool`
  - `LastIncidentNight: int option`
- **`ParishRuntimeModifiers` (flat projection on `SimulationState`):**
  - `IsHeadworksVulnerable: bool` (false on Night 1; true once any `HeadworksVector` node's `AND` prerequisites are `Prepared`)
  - `OpenVectorIds: Set<SabotageNodeId>`
  - `ActiveFloodlightPois: Set<string>` (positions resolved from POI bounds/anchors)
  - `HardenedBuddyPois: Set<string>`
  - `VhfLureActiveTonight: bool` (thins Headworks garrison patrols and adds QRF delay for that single night)
  - `ActiveLeveragePickups: Map<NodeId, SabotageNodeId>` (binds POI containers/desks/relays to graph nodes)

## Key decisions

- **Pre-sortie OB decision for VHF QRF lure over in-field radio action:** Keeps `PlayerCommandKind = 16` untouched, avoids new live-raid QRF diversion AI and HUD clutter, and gives the OB corkboard an active pre-sortie tactical lever.
- **7-night operational countdown with 3 `OR` Headworks vectors (2–3 `AND` prerequisites each) and one non-burnable fallback vector:** Gives enough slack to absorb one burned stealth branch and pivot without making the clock trivial; the non-burnable loud/heavy-breach fallback guarantees `isGraphSolvable` holds across every seed and mid-campaign burn. (Cheap to rebalance via constants in `SabotageGraph.fs`.)
- **POI-scoped dormant prep survival over parish-wide random sweeps:** Quiet breaches and staged charges persist safely overnight unless that specific POI suffers an alert (corpse/blast/completed radio), keeping covert multi-night setup predictable and fair. (Cheap to tighten later if playtesting calls for it.)
- **Stop free `GarrisonReserve` attrition on sloppy aborts:** When a raid triggers an alert in a POI without cleanly securing objectives, `ParishAlertHardening` hardens that sector on following nights instead of letting abort-farming empty the map; Headworks destruction replaces pure reserve zeroing as the parish win condition.
- **Scale & failure handling:** Single local player, small graph (`~10–14` nodes, `~12–18` edges, `4` tiers) — DAG generation, solvability checks, and layout run in `< 0.1 ms`. If a seeded shuffle ever fails the solvability invariant or a POI anchor is missing, `SabotageGraph.generate` falls back deterministically to a validated template and `ParishSceneAssembler.Mutations` logs a warning and skips missing optional light anchors without crashing headless runs.

## Risks and spikes

- **No pre-phase spike required:** Seeded F# parish generation ([ADR 0004](file:///Users/will/projects/stay-behind/docs/adr/0004-seeded-continuous-parish-canvas.md)), runtime `ParishSceneAssembler` chunk mutation, `StayBehindAssemblyContext` C# reflection tests, and Godot `Control._Draw()` are all established in this repo.
- **Day-1 patrol capacity budget (`<= 12` mounted) vs. buddy-pair hardening:** `AGENTS.md` requires keeping mounted Parish patrols `<= 12` on Day 1 so `ParishMaxLivingActiveEnemies` (`20`) leaves room for an `8`-man QRF wave. Buddy-pair hardening must pair existing POI sentries into `<= 3.0m` duos or replace solo posts rather than exceeding the `<= 12` mounted cap.
- **Existing Parish victory/reserve tests:** Slice 2C/2D tests assert `GarrisonReserve <= 0` victory and `ParishMaxDays = 14`; phase plans must intentionally update or scope parish campaign tests so legacy standalone tests stay green while Slice 3 tests prove the Headworks state gate, 7-night clock, and alert-hardening rules.

## Open questions

None.

## Exposure

Local only — no network or auth surface.
