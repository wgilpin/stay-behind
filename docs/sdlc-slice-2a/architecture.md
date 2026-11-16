# Architecture — Stay-Behind UK (Slice 2A)

## Goals

- Extend Slice 1's pure F# simulation and Godot 4.7.2 shell with a 5–7 day covert hideout-to-raid persistence loop across `FarmsteadSlice1` and one new hand-authored `RoadsideRelay` map.
- Keep every hideout signature rule, supply/calibre economy transition, timed scavenging interaction, runner escape, and QRF scatter rule deterministic and testable in milliseconds via `dotnet test` without launching Godot.
- Preserve backwards compatibility for Slice 1's existing headless tests and direct single-scene editor runs while layering multi-raid campaign state on top.

## Constraints

- Solo developer on macOS Arm64; keep Slice 1's toolchain (`net10.0`, Godot `4.7.2-stable` .NET, Jolt Physics 3D) and `StayBehind.sln` / `src/StayBehind/project.godot` layout unchanged.
- Keep new 3D map geometry (`RoadsideRelay.tscn`) to single-storey structures with doorway clearances `>= 2.35m` so headless/editor `NavigationRegion3D` baking stays idempotent (avoiding Slice 1 `ISS-4`).
- Local only — no network or auth surface, and zero new NuGet packages.

## Approaches considered

1. **Outer Pure F# `OperationState` Wrapping `SimulationState` + C# `OperationSession` Scene Coordinator:** Keep `Simulation.step` focused on single-raid real-time tactics while adding a pure outer campaign module (`Operation.fs`) in `StayBehind.Core` that resolves hideout days, builds `ScenarioConfig` payloads for raids, and folds post-raid outcomes back into persistent state. In `StayBehind`, a thin C# `OperationSession` swaps between a 2D `HideoutScreen.tscn` (`Control`) and the 3D raid scenes (`FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`), while `SimulationHost._Ready()` falls back to standalone Slice 1 config if launched without an active session. Trade-off: adds one `ScenarioConfig` / `RaidResult` mapping seam, but leaves existing Slice 1 tests untouched and keeps hideout math 100% pure F#.
2. **Single Monolithic `SimulationState` Combining Hideout and Tactical Ticks:** Merge multi-day hideout fields directly into `SimulationState` and drive hideout UI via `PlayerCommand` inside `Simulation.step`. Trade-off: eliminates the between-raid fold function, but bloats `SimulationState` and forces ~26 existing Slice 1 test files to construct campaign boilerplate for unit-level firefight tests.
3. **Persistent 3D Scene with Modal `CanvasLayer` Hideout Overlay:** Keep one 3D root scene loaded permanently, pause `_PhysicsProcess` between raids, and draw the hideout as an overlay while hot-swapping map child nodes. Trade-off: avoids top-level scene transitions, but tangles `Terrain3D`, `NavigationRegion3D`, and spatial audio bus lifecycles across two distinct maps.

## Recommended approach

**Approach 1 — Outer Pure F# `OperationState` + C# `OperationSession` Scene Coordinator.** The deciding factor is isolation: Slice 1 already has 26 fast F# test suites against `SimulationState` and working 3D presentation scripts on `FarmsteadSlice1.tscn`. Wrapping `SimulationState` with `Operation.beginRaid` and `Operation.resolveRaid` fulfils [ADR 0001](../adr/0001-fsharp-core-sensor-snapshot.md) without rewriting Slice 1's sensor/combat loop:

- **Keep:** `Primitives.fs`, `Readiness.fs`, `Weather.fs`, `SpatialSensorService.cs`, camera/shader/audio presenters, rigged soldier/patrol actors, and `FarmsteadSlice1.tscn` terrain/navmesh/cover layers.
- **Extend:** `Domain.fs`, `Combat.fs`, `Ai.fs`, `Simulation.fs`, `Interop.fs`, `SimulationHost.cs`, `CommandController.cs`, and `TacticalHud` for calibre ammo, pockets vs. bergens, timed container/corpse/relay interactions, runner off-map flight, open extraction, and the `QRF = 0:00` scatter rule; add lootable container nodes to `FarmsteadSlice1.tscn`.
- **Add:** `Logistics.fs` and `Operation.fs` in `StayBehind.Core`; `OperationSession.cs`, `HideoutScreen.tscn`/`HideoutScreenController.cs`, `LootInteractablePresenter.cs`, and `RoadsideRelay.tscn` in `StayBehind`.
- **Replace:** Phase 12's mandatory "full patrol wipe required to unlock extraction" gate becomes Slice 1 legacy/scenario-flag behaviour; Slice 2A raids allow extraction at any time while routing surviving witnesses and QRF expiry into campaign consequences.

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`)
- Tests: xUnit via .NET CLI, run with `dotnet test tests/StayBehind.Core.Tests`
- Deploy: Local macOS Arm64 desktop run (`godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                 # Pure F# library (zero GodotSharp refs)
│   │   ├── Primitives.fs                # IDs, Vec3, deterministic RNG
│   │   ├── Domain.fs                    # Tactical + campaign state, supplies, orders, events
│   │   ├── Readiness.fs                 # Food/water -> stamina; warmth/dryness -> accuracy
│   │   ├── Weather.fs                   # Clear/rain/fog/snow modifiers
│   │   ├── Logistics.fs                 # Supply bundles, pockets vs. bergens, 5.56/5.45 ammo
│   │   ├── Combat.fs                    # Cover hit rolls, calibre ammo consumption, 25% revive
│   │   ├── Ai.fs                        # ROE, patrol goals/cover/fallback, broken-patrol runners
│   │   ├── Simulation.fs                # Tactical raid step: open extract, timed search/rig, QRF scatter
│   │   ├── Operation.fs                 # 5-7 day hideout step, raid config builder, post-raid fold
│   │   └── Interop.fs                   # Blittable DTOs & static façade for Raid + Hideout
│   └── StayBehind/                      # Godot 4.7.2 C# host project
│       ├── Scenes/
│       │   ├── Ui/HideoutScreen.tscn    # 2D covert hideout & raid launch screen
│       │   ├── Ui/TacticalHud.tscn      # Extended with ammo/loot/QRF timer readouts
│       │   ├── Maps/FarmsteadSlice1.tscn
│       │   └── Maps/RoadsideRelay.tscn  # New B-road pharmacy & comms relay POI
│       └── Scripts/
│           ├── CoreBridge/OperationSession.cs
│           ├── CoreBridge/SimulationHost.cs
│           ├── Input/CommandController.cs
│           ├── Sensors/SpatialSensorService.cs
│           └── Presentation/            # HideoutScreenController, LootInteractablePresenter, etc.
└── tests/
    └── StayBehind.Core.Tests/           # Slice 1 suites + Slice 2A hideout/logistics/runner/QRF tests
```

- **Campaign seam (`OperationSession.cs` → `Operation.fs` via `Interop.fs`):** Holds the active `OperationState` across Godot scene changes. On the 2D `HideoutScreen`, player task assignments call `Interop.StepHideoutDay(...)` or `Interop.RelocateHideout(...)`. Launching a raid builds a `RaidScenarioConfig` via `Operation.beginRaid`, switches the scene tree to `FarmsteadSlice1.tscn` or `RoadsideRelay.tscn`, and hands the config to `SimulationHost`. When `SimulationState.Outcome` leaves `InProgress`, `OperationSession` calls `Operation.resolveRaid` and transitions back to `HideoutScreen` (or victory/defeat summary).
- **Interactables seam (`CommandController.cs` → `Interactables` physics layer 6):** Static POI containers, spawned downed-patrol corpse markers, and the comms relay sit on existing physics layer 6 (`Interactables`). Right-clicking an interactable enqueues `OrderInteract(actorId, interactableId)`, moving the soldier within interaction radius and ticking a deterministic timer in `Simulation.step` without requiring new per-tick Jolt raycasts.

## Data

- **`OperationState` & `SiteIntelState`:** `Day` (`1..MaxDays`), `MaxDays` (`5..7`, default `7`), `HideoutCompromise` (`0..100`), `ParishAlert` (`0..100`), `DroneCharge` (`float32`), `Supplies` (`SupplyStock`: `Rations`, `Fuel`, `Meds`, `DroneBatteries`, `Ammo556`, `Ammo545`, `Rifles545`, `DemolitionParts`, `RelayCodes`), `Weather` (`WeatherCondition` — global operation forecast rolled daily via `Operation.forecastWeather`), `TargetSite` (`RaidSiteId`: `Farmstead | RoadsideRelay`), `Sites` (`Map<RaidSiteId, SiteIntelState>` where `SiteIntelState` stores `{ Site: RaidSiteId; Containers: Map<NodeId, LootNode> }` for persistent remaining `LootNodeKind.Container` pools per site; patrol strength, HP, goal, and QRF duration are derived dynamically from `ParishAlert` + `TargetSite` via `Operation.raidProfileForAlert` rather than stored in `SiteIntelState`), `Roster` (`Map<ActorId, PersistentSoldier>` with `Hp`, `RevivedCap`, `IsDead`, `EquippedCalibre`, `Readiness`, `PocketItem`, `MedicalRestDays`), `Seed`, `HasRadioWeatherIntel`, `HasRadioPatrolIntel`, `WasForcedBugOut`, and `Outcome` (`OperationActive | OperationVictory | OperationDefeat`).
- **`SupplyBundle` & Loadout Capacity:** Compact typed quantities (`Rations | Fuel | Meds | Batteries | Ammo556 | Ammo545 | Rifle545 | DemoParts | RelayCodes`). A soldier with `CarryingBergen = false` (Fighting Order) holds `PocketItem: SupplyBundle option` (at most 1 light item: meds, ammo, batteries, or codes) and cannot pick up heavy bundles (`Fuel`, `Rations`, `Rifle545`, `DemoParts`) unless wearing a bergen or loading directly into `BergenCache`.
- **`BergenCacheState` & `SimulationState.CachedBergenLoot`:** `BergenCacheState` remains `Uncached | CachedAt of position: Vec3`, while `SimulationState.CachedBergenLoot: SupplyBundle list` stores loot deposited alongside the cached squad bergens. Extracting at `CachedAt` recovers all bergens and `CachedBergenLoot`; `RetreatedMapEdge` or `ScatteredByQrf` forfeits `BergenCache` (`Uncached`) and clears `CachedBergenLoot`.
- **`SoldierState` extensions:** `EquippedCalibre: RifleCalibre` (`Nato556 | Ru545`), `AmmoRounds: int`, `PocketItem: SupplyBundle option`, `CarriedBergenLoot: SupplyBundle list`, and `ActiveInteraction: SoldierInteraction option` (`Searching of nodeId: NodeId * remainingSeconds: float32 * totalSeconds: float32 | RiggingRelay of nodeId: NodeId * remainingSeconds: float32 * totalSeconds: float32`). Any movement order, stance change, or damage cancels an in-progress interaction.
- **`LootNodeKind`, Comms Relay Rigging & Operation Victory (`SimulationState`):** `LootNodeKind` is `Container = 0 | Corpse = 1 | CommsRelay = 2`. `SimulationState` tracks `RaidSite: RaidSiteId`, `StagedDemolitionParts: int`, `StagedRelayCodes: int`, and `IsRelayRigged: bool`. `Operation.beginRaid` stages `op.Supplies.DemolitionParts` and un-pocketed `op.Supplies.RelayCodes`, copies `op.Weather` and `SiteIntelState.Containers`, and injects the `CommsRelay` node (`Logistics.CommsRelayNodeId`) on `RoadsideRelay` raids (while `Operation.resolveRaid` persists only `LootNodeKind.Container` nodes back to `Sites`). `Simulation.canRigRelay` requires an unrigged `CommsRelay` node and at least `1` `DemoParts` plus `1` `RelayCodes` across staged supplies, `CachedBergenLoot`, and living soldiers' `CarriedBergenLoot` / `PocketItem`. Completing `SoldierInteraction.RiggingRelay` emits `RelayRigged`, sets `IsRelayRigged = true`, and starts `QrfRemainingSeconds` if not yet active; extracting via `Victory` with `IsRelayRigged = true` and a living survivor consumes `1` `DemolitionParts` and `1` `RelayCodes` and sets `OperationState.Outcome = OperationVictory`.
- **`PatrolMemberState` & Runners:** Adds `RunningOffMap` posture and `EscapedOffMap` terminal state. When active patrol strength is broken (`<= 1` survivor or `>= 70%` casualties), remaining mobile patrol members break from cover and sprint via `NavSteer` to `PatrolRetreatExit`; crossing exit radius emits `RunnerEscaped` and removes them from the map, spiking `ParishAlert` and `HideoutCompromise` in `Operation.resolveRaid`.
- **`QrfState` & Raid Outcomes:** `QrfRemainingSeconds: float32 option` starts `None` during covert movement and initializes (`~90–120s`, shortened by `ParishAlert`) on first gunshot, confirmed visual contact report, or relay rigging completion. If `QrfRemainingSeconds` hits `0.0` while `InProgress`, `Simulation.step` immediately resolves `ScatteredByQrf`: mobile (`Hp > 0`) squadmates escape in Fighting Order (`PocketItem` only), cached bergens and bulk loot are lost, and `0`-HP downed squadmates become permanent fatalities.

## Key decisions

- **Keep [ADR 0001](../adr/0001-fsharp-core-sensor-snapshot.md) and wrap `SimulationState` rather than mutating its role:** Lets Slice 2A test multi-day hideout compromise, relocation bug-outs, `5.56mm` depletion, and runner escalation in pure F# unit tests without spinning up Godot scenes.
- **In-memory `OperationState` over disk save files for Slice 2A:** A 5–7 day operation is a single-sitting ~30–45 minute run; deferring JSON save serialization avoids schema churn while tuning supply and signature balance, and `OperationState` remains trivially serializable later because it is an immutable F# record.
- **Deterministic `QRF = 0:00` Fighting-Order scatter over spawned QRF combat waves:** Matches `concept.md` directly—delivers hard time pressure after loud contact without authoring BTRs or wave-spawn AI.
- **Reuse physics layer 6 (`Interactables`) with F#-owned coordinates and timers:** Avoids expanding `SpatialSensorService` per-tick raycast matrices; F# checks distance to `LootNode.Position` directly while C# uses layer 6 only for mouse hover/click picking.

## Risks and spikes

- **NavMesh doorway and kerb baking on `RoadsideRelay.tscn`:** Slice 1 `ISS-4` showed `agent_height = 2.0` drops doorway navmesh bridges near `2.05m` lintels. Keep all `RoadsideRelay` doorways `>= 2.35m` high and `>= 1.4m` wide, and verify navmesh connectivity with an automated scene test when building the map.
- **Standalone vs. campaign boot in `SimulationHost.cs`:** Existing Slice 1 headless verification scripts boot `FarmsteadSlice1.tscn` directly. Keep `SimulationHost._Ready()` defaulting to `DefaultSlice1Config()` whenever `OperationSession` has no active raid queued so zero existing scripts regress.
- **No pre-phase spikes required:** Scene transitions, 2D `Control` screens, and layer-6 click raycasts use standard Godot 4.7 APIs already proven in Slice 1.

## Open questions

None.
