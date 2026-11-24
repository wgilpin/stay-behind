# Issues — Stay-Behind UK

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Support sampling multiple HeightMapShape3D nodes across stitched chunks in FogOfWarRenderer

**Raised:** 2026-11-16
**Status:** fixed
**Lands in:** epic-02-multi-chunk-occlusion-and-planner

`CollectStaticCollidersRecursive` in `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs` tracks only a single `HeightMapShape3D` (`epic-02-dynamic-bounds-sensor-fog-split`). If multiple stitched chunks use `HeightMapShape3D` terrain colliders, only the last heightmap is sampled across the whole fog grid.

## ISS-2 — Grounding a HoverLocked drone via G loses priority when selected soldier holds grenades

**Raised:** 2026-11-16
**Status:** fixed
**Lands in:** epic-03-tactical-kit-bar-and-iss2-fix

`CommandController.cs` (`epic-03-grenades-command-vfx-and-finale`) routes `G` (`throw_grenade` / `ground_drone`) through `HandleToggleGrenadeTargeting()` before the fallback `HandleGroundDrone()`, so a `HoverLocked` drone (`_isDroneControlMode == false`) cannot be grounded with `G` while the selected soldier has grenades. Fixed in `CommandController.KitActions.cs` (`HandleGKeyPressed` / `ResolveGKeyAction`) so `HandleGroundDrone()` runs before `HandleRetrieveBergens()` and `HandleToggleGrenadeTargeting()`.

## ISS-3 — Replace primitive symmetrical woodland tree meshes in WoodlandBaseChunk.tscn with varied low-poly UK tree assets

**Raised:** 2026-11-17
**Status:** fixed
**Lands in:** unplanned

`src/StayBehind/Scenes/Chunks/WoodlandBaseChunk.tscn` (`WoodlandTrees`) renders 8 symmetrically placed `CylinderMesh` / `SphereMesh` / cone trees (asserted by `tests/StayBehind.Core.Tests/NavStitchSpikeTests.fs`). Replaced with procedural CC0 `.glb` UK deciduous/conifer variants (`uk_oak_tree.glb`, `uk_beech_tree.glb`, `uk_scots_pine.glb` with separate `Trunk` and elevated `Canopy` meshes) and 13 irregularly placed `StaticBody3D` trees.

## ISS-4 — Make trees fade semi-transparently when soldiers or spotted/in-LOS patrols are behind them

**Raised:** 2026-11-17
**Status:** fixed
**Lands in:** unplanned

`src/StayBehind/Scripts/Presentation/BuildingOcclusionController.Discovery.cs` (`ShouldExcludeFromBuildingOcclusion`, asserted by `tests/StayBehind.Core.Tests/MultiChunkOcclusionAndPlannerTests.fs`) excluded `"Trees"` and `"Tree*"` from camera occlusion transparency, leaving soldiers and spotted patrols hidden behind canopies. Removed the tree name exclusion and added `IsTreeGroupContainer` descent through `Trees` group containers so each `StaticBody3D` tree fades individually.

## ISS-5 — Grenade targeting mode lacks a grenade mouse cursor, out-of-range diagonal slash, and click-to-throw on left-click

**Raised:** 2026-11-17
**Status:** fixed 2026-11-17
**Lands in:** fixed on main

Added procedural grenade / out-of-range slashed-grenade custom cursors (`Input.SetCustomMouseCursor`, `ResolveGrenadeCursorState`, `BuildGrenadeCursorRgba32`) and click-to-throw for both left-click and right-click in `src/StayBehind/Scripts/Input/CommandController.Grenades.cs` and `CommandController.RaycastAndSelection.cs` (HUD prompt in `TacticalHud.Formatting.cs`); verified by `ISS_5_grenade_targeting_cursor_shows_grenade_in_range_diagonal_slash_out_of_range_and_throws_on_click` in `tests/StayBehind.Core.Tests/GrenadesAndFinaleTests.fs`.

## ISS-6 — Add whole-team selection and group move orders for living squadmates

**Raised:** 2026-11-17
**Status:** open
**Lands in:** unplanned

`CommandController.cs` / `CommandController.RaycastAndSelection.cs`, `ActorPresenter.cs`, and `TacticalHud.Panels.cs` currently track only a single `_selectedSoldierId` and issue one `Move` command at a time; multi-selection and squad formation offsets were deferred in Slice 1 (`epic-03-selection-and-orders.md`). Requires multi-soldier selection, multi-ring presentation, HUD handling, and staggered group `Move` orders.

## ISS-7 — Add Godot EditorPlugin POI scenario-variation slice (custom bounds/sockets, jittered/edge patrols, K-of-N loot & objectives, static/live playtest)

**Raised:** 2026-11-17
**Status:** open
**Lands in:** unplanned (entire new slice)

Dedicated new slice (post–Slice 2C), explored in [.exploration/poi-scenario-editor-plugin.md](../../.exploration/poi-scenario-editor-plugin.md): rescope from a custom map painter to a Godot `EditorPlugin` on top of Godot's built-in 3D editor, adding a custom POI/socket starter, 3D markers with jitter radii, edge entries, K-of-N loot/objective pools (`Assassinate`, `Destroy/Sabotage`), spawn validation (allowing locked interiors), and **Test Population** (static) + **Test Playthrough** modes.

## ISS-8 — Split over-cap source files left by Phase 05

**Raised:** 2026-11-17
**Status:** fixed 2026-11-18
**Lands in:** fixed on working branch

From Phase 05 reviews (epics 01-03). `SimulationCommands.fs` (619), `InteropSimulationDtos.fs` (633) and `InteropSnapshotMapping.fs` (614) are over the 600-line hard cap. `TacticalHud.cs` (594) and `RaycastAndSelection.cs` (586) are close. Check tests that read exact paths before splitting.

Split all five files below 400 lines while keeping existing `TacticalHud.cs` and `CommandController.RaycastAndSelection.cs` test/scene contracts intact:
- `SimulationCommands.fs` (249) + `SimulationSquadCommands.fs` (316)
- `InteropSimulationDtos.fs` (218) + `InteropScenarioConfigDtos.fs` (201) + `InteropCommandDtos.fs` (146)
- `InteropSnapshotMapping.fs` (207) + `InteropActorSnapshotMapping.fs` (162) + `InteropStepMapping.fs` (240)
- `TacticalHud.cs` (360) + `TacticalHud.NodePaths.cs` (241)
- `CommandController.RaycastAndSelection.cs` (275) + `CommandController.RightClickResolution.cs` (318)

## ISS-9 — Update Phase 05 docs and tests after the build

**Raised:** 2026-11-17
**Status:** open
**Lands in:** unplanned

From Phase 05 reviews. `architecture.md` L76 names `CommandController.KitActions.cs`, but targeting lives in `CommandController.Grenades.cs`, `.Claymores.cs` and `.OrdnanceCursor.cs`. L97 lacks `FuseRemainingSeconds` on `ActiveSmokeCloud`. L98 gives `ClaymoreTriggerMode` Command=0, Tripwire=1, but the code has Tripwire=0, Command=1. L19 and L78 omit `AmbushClaymores.fs`. Also add tests for the Claymore snapshot DTO fields, a patrol that moves into tripwire range, and a headless Godot check of the kit buttons. Godot needs an import pass to make `.uid` files for the new C# partials.

## ISS-10 — Claymore emplacement uses a single click instead of a two-click position-then-aim flow with target cursor

**Raised:** 2026-11-17
**Status:** scheduled
**Lands in:** epic-05-claymore-two-click-facing

`CommandController.Claymores.cs` / `CommandController.Grenades.cs` and `AmbushClaymores.fs` (`emplaceOne`) currently emplace a Claymore on a single click facing away from the soldier. Requires a two-click flow: select Claymore (grenade placement cursor) → click 1 in 3m range sets position and switches to a target/aim cursor → click 2 aims the mine's facing and dispatches emplacement.

## ISS-11 — Phase 04 review follow-ups

**Raised:** 2026-11-18
**Status:** open
**Lands in:** unplanned

From Phase 04 reviews. HUD label and colour use PE8-only `CanRigRelay`, so a thermite-only carrier sees "[NEED PE8 OR THERMITE]" (`LootInteractablePresenter.cs`, `TacticalHud.Panels.cs`). `SpatialSensorService.TryGetInteractTargetPosition` still offers the relay node. `spotBurning` lets non-responders or QRF members start the radio call, and a wrecked fixture can restart a cancelled call. The 1.5x QRF slowdown covers the first countdown only. The relay rack rigs the relay when the burn starts, but AC-5 of epic 02 says "destroyed". PE8 and thermite charges are not consumed from the Armoury when planted. Update architecture.md for the 15-point post-blast alert bonus and the rack-win rule.

## ISS-12 — No quiet route to the Roadside Relay mast, and PE8 fuse may be too short

**Raised:** 2026-11-18
**Status:** open
**Lands in:** unplanned

From the DC-10 playtest. Patrols surround the mast, so there is no way to plant PE8 without engaging them. The 60s fuse ran out before the squad reached the woodland base, so the off-map extract path is hard to reach. Check the patrol layout and bypass routes in RoadsideRelayPoiChunk.tscn and tune Sabotage.Pe8DelaySeconds. Also: the hideout screen still shows the old DEMO PARTS / RELAY CODES line.

## ISS-13 — Injured soldiers below 25 HP move slower than 25% of max speed

**Raised:** 2026-11-18
**Status:** fixed 2026-11-18
**Lands in:** fixed on main

`SimulationSoldiers.fs` multiplied `baseEffectiveMoveSpeed` by `Combat.hpRatio soldier.Hp` (`Hp / 100.0f`) with no lower bound, so soldiers below 25 HP slowed down toward 1% speed. Added `Combat.MinInjuredMoveSpeedMultiplier` (`0.25f`) and `Combat.moveSpeedMultiplier` (`max(0.25, Hp / 100)` for living soldiers, keeping snapshot `HpRatio` unchanged), wired in `src/StayBehind.Core/SimulationSoldiers.fs`, and verified by `ISS_13_injured_soldier_move_speed_floors_at_twenty_five_percent_of_max_speed` in `tests/StayBehind.Core.Tests/WoundsAndRevivalTests.fs`.

## ISS-14 — Replace woodland exit golf flag/ring with a 1.5m hinged grass-topped shaft hatch and entry/exit climb sequences

**Raised:** 2026-11-18
**Status:** fixed 2026-11-18
**Lands in:** epic-07-hideout-hatch-entry-exit

`BaseEntrancePresenter.cs` currently renders a green `PerimeterRing` and flag (`MarkerPost`, `MarkerBeaconCap`, `MarkerPennant`) with soldiers visible at spawn from frame 0. Replace it with a `1.5m × 1.5m` hinged, grass-topped shaft hatch that starts closed with soldiers hidden, swings open for all 4 soldiers to climb quickly out at raid start then closes, and opens for survivors to climb down and closes when extracted back at the hideout.

## ISS-15 — Add confirm-scrub prompt, same-day return, and 3-tier extraction banners/stings at woodland base

**Raised:** 2026-11-18
**Status:** fixed 2026-11-18
**Lands in:** epic-08-sortie-scrub-and-extraction-tiers

Extracting immediately at `BaseEntranceZone` (`Simulation.fs`, `OperationRaidFold.fs`, `TacticalHud.Panels.cs`, `CombatAudioPresenter.cs`) triggers `MISSION COMPLETE — EXTRACTED` with `sting_mission_victory.wav` and advances `op.Day` with zero overnight hunger/cold cost. Require `"Confirm scrub sortie"` on untouched woodland exits without advancing `op.Day`, and split extraction presentation across `SORTIE SCRUBBED — RETURNED TO HIDEOUT`, `WITHDRAWN TO HIDEOUT`, and `MISSION COMPLETE — EXTRACTED`.


## ISS-16 — Split OperationRaidFold.fs by extracting parish raid-fold persistence into ParishFold.fs

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** epic-01-parish-persistence-stashes

From `epic-01-parish-blueprint-core` review (`pass with follow-ups`). `src/StayBehind.Core/OperationRaidFold.fs` grew from `491` to `515` lines without being split (`architecture.md` line 12 calls for splitting touched over-cap files on first touch); extracted parish hydration and post-raid fold persistence (`FixtureStates`, `FieldStashes`, `DiscoveredOccupationIds`, `PersistentContainers`, off-map PE8 alert) into `src/StayBehind.Core/ParishFold.fs`.


## ISS-17 — Remove direct Microsoft.FSharp.Core OptionModule usage in OperationSession.cs

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** epic-02-prewar-fog-recce

From `epic-02-parish-session-planner` review (`pass with follow-ups`). `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` previously imported `Microsoft.FSharp.Core` and inspected `_operationState.Parish` via `OptionModule.IsSome`; replaced with `Interop.TryGetParishBlueprint(_operationState, out _)` (ADR 0001).

## ISS-18 — When a raid starts, the camera view does not include the squad at spawn

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** fixed on main

`IsometricCameraRig.cs` started at its scene-authored position (`(0, 0, 14)` in `RaidHost.tscn`) without centering on `definition.SquadSpawns`. Added `ComputeFocusTarget` / `FocusOnSquadSpawns` in `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs`, wired it in `ParishSceneAssembler.cs` and `RaidSceneAssembler.cs`, and verified it with `ISS_18_raid_start_focuses_camera_rig_on_squad_spawns_within_map_bounds` in `tests/StayBehind.Core.Tests/DynamicMapBoundsTests.fs`.

## ISS-19 — Split scavenge-cottage placement and container seeding out of ParishGenerator.fs

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** epic-01-local-alerts-qrf

From `epic-01-parish-persistence-stashes` review (`pass with follow-ups`). Extracted cottage placement, roadside BUA shells, namespacing, and cottage/garrison container seeding into `src/StayBehind.Core/ParishCottages.fs` (`< 220` lines), leaving `src/StayBehind.Core/ParishGenerator.fs` under `260` lines (alongside `QrfWave.fs` → `QrfPursuer.fs` + `QrfWave.fs`).

## ISS-20 — Split OperationRaidFold.fs below the 400-line soft cap

**Raised:** 2026-11-19
**Status:** open
**Lands in:** unplanned

From `epic-01-garrison-attrition-core` review (`pass with follow-ups`). `src/StayBehind.Core/OperationRaidFold.fs` sits at `492` lines (below the `600`-line hard cap, above the `400`-line soft target in `docs/sdlc/architecture.md`); extract raid-boot/setup helpers into a companion module.

## ISS-21 — Update concept.md and architecture.md to reflect Phase 05 night clock, dawn LOS, and lighting split

**Raised:** 2026-11-19
**Status:** open
**Lands in:** unplanned

From `epic-01-night-clock-dawn-and-moonlight` review (`pass with follow-ups`). `docs/sdlc/concept.md` (line 24) still lists day/night cycles under `Out of scope`, and `docs/sdlc/architecture.md` (lines 53–66 & 78–86) omits `NightClock.fs`, `WeatherAtmosphereController.Lighting.cs`, and `ParishSectorState.NightMinutes`.

## ISS-22 — Trim WeatherAtmosphereController.cs below the 400-line soft cap

**Raised:** 2026-11-19
**Status:** open
**Lands in:** unplanned

From `epic-01-night-clock-dawn-and-moonlight` review (`pass with follow-ups`). `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs` sits at `401` lines (1 line above the `400`-line soft target in `AGENTS.md`, well under the `600`-line hard cap).

## ISS-23 — Running Godot prevents macOS screen sleep because keep_screen_on is unset in project.godot

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** fixed on main

`src/StayBehind/project.godot` (`[display]`) lacked `window/energy_saving/keep_screen_on=false`, so Godot left `display/window/energy_saving/keep_screen_on` enabled and prevented screen sleep. Added `window/energy_saving/keep_screen_on=false` inside the existing `[display]` section and verified via `ISS_23_project_godot_disables_keep_screen_on_under_single_display_section` in `tests/StayBehind.Core.Tests/CameraRigMathTests.fs`.

## ISS-24 — Killed and cleared POI sentries respawn when re-deploying on the same night

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** fixed on main

`ParishGarrison.deploySentriesForSortie` (`src/StayBehind.Core/ParishGarrison.fs`) truncated the full `PatrolSpawns` list against `parish.GarrisonReserve` on every sortie, so killed sentries respawned across same-night sorties. Added `KilledPatrolIdsTonight` and `ClearedPoiIdsTonight` on `ParishSectorState` (`ParishTypes.fs`, `ParishFold.fs`, `OperationHideout.fs`), filtered in `deploySentriesForSortie` and reset overnight; verified by `Cleared_and_killed_POI_sentries_do_not_respawn_same_night_and_reset_overnight` in `tests/StayBehind.Core.Tests/GarrisonAttritionAndObCoreTests.fs`.

## ISS-25 — Alerted POI sentries should respawn same night when QRF alarm was sounded

**Raised:** 2026-11-19
**Status:** fixed 2026-11-19
**Lands in:** fixed on main

`ParishGarrison.foldTonightPatrolAttrition` (`src/StayBehind.Core/ParishGarrison.fs`) now scopes same-night kill/clear persistence to unalerted POIs (`QrfWaveState = Dormant && QrfWaveCount = 0`), while an alerted sortie (`QrfWaveState <> Dormant || QrfWaveCount > 0`) clears the alerted POI (via `QrfDispatchOrigin`, or dead POI prefixes) so it respawns up to `GarrisonReserve`; verified by `ISS_25_Alerted_POI_respawns_same_night_when_QRF_alarm_sounded_while_silent_POI_stays_clear` in `tests/StayBehind.Core.Tests/GarrisonAttritionAndObCoreTests.fs`.

## ISS-26 — Pressing X to go prone gives no feedback when blocked by Bergens or drone piloting

**Raised:** 2026-11-20
**Status:** open
**Lands in:** unplanned

`CommandController.ResolveGroupToggleProneCommands` (`src/StayBehind/Scripts/Input/CommandController.Stance.cs`) silently filters out soldiers with `CarryingBergen` or `OrderKind.PilotDrone`, leaving `HandleToggleProne` with no HUD or audio feedback in `TacticalHud.cs`. Show a brief HUD notice naming why prone is blocked (e.g. drop Bergens with `B` to go prone).


## ISS-27 — Split SabotageGraph.fs below the 400-line soft cap

**Raised:** 2026-11-23
**Status:** fixed
**Lands in:** unplanned

From `epic-02-headworks-gate-victory` review (`pass with follow-ups`). `src/StayBehind.Core/SabotageGraph.fs` sits at `407` lines (above the `400`-line soft target in `docs/sdlc/architecture.md`, below the `600`-line hard cap); split runtime modifier projection and outcome folding into a companion module before Phase 02 adds systemic couplings and alert-hardening.

## ISS-28 — Sync Phase 02 buddy-pair QRF headroom and architecture.md schema docs

**Raised:** 2026-11-23
**Status:** open
**Lands in:** unplanned

From `epic-02-buddy-pairs-floodlights-couplings` review (`pass with follow-ups`). Expanding buddy-pair sentries up to `ParishMaxLivingActiveEnemies` (`20`) across multiple hardened POIs leaves `0` QRF wave capacity until sentries die, and `docs/sdlc/architecture.md` (lines 12, 38, 107–113, 126) needs syncing for `ActiveFloodlightZones`, `SectorHardeningEntryDto`, `InteropSimulationSnapshotDto.fs`, and the `<= 20` cap.

## ISS-29 — Log warnings on skipped anchors in ParishSceneAssembler.Mutations.cs and sync architecture.md

**Raised:** 2026-11-23
**Status:** open
**Lands in:** unplanned

From `epic-03-world-mutations-headless` review (`pass with follow-ups`). `src/StayBehind/Scripts/World/ParishSceneAssembler.Mutations.cs` (lines 70–73, 191–195) skips missing floodlight POI placements or `GarrisonHqDumpStack` silently instead of calling `GD.PushWarning(...)`, and `docs/sdlc/architecture.md` (lines 19, 42, 82) still describes `ParishSceneAssembler.Mutations` reading `ParishRuntimeModifiers` and registering buddy-pair offsets.


## ISS-30 — Sync architecture.md line 73 for VHF lure consumption on ParishFold.fs

**Raised:** 2026-11-24
**Status:** open
**Lands in:** unplanned

From `epic-01-vhf-lure-core-interop` review (`pass with follow-ups`). `docs/sdlc/architecture.md` (line 73) still attributes `consume armed VHF lure` to `OperationHideout.fs`, whereas `src/StayBehind.Core/ParishFold.fs` consumes the armed VHF lure on non-scrubbed sortie fold via `SabotageGraph.consumeVhfLureIfActive`.