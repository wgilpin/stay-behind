# Issues — Stay-Behind UK (Slice 2A)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-10 — Update 3D bergen stash prompt in ActorPresenter.PresentBergenStash to check snapshot.CanExtract instead of snapshot.IsPatrolRouted.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Found during `epic-01-open-bergen-extraction` review: `src/StayBehind/Scripts/Presentation/ActorPresenter.cs#L701` still checks `snapshot.IsPatrolRouted`, so the 3D stash label displays `BERGENS [CACHED]` instead of `EXTRACT [E / RMB]` during open extraction while `TacticalHud` shows `BERGEN: CACHED [EXTRACT READY]`. `ActorPresenter.PresentBergenStash` now delegates to `FormatBergenStashText(snapshot)` checking `snapshot.CanExtract` with zero `IsPatrolRouted` references in `ActorPresenter.cs`; verified by `ISS_10_ActorPresenter_PresentBergenStash_uses_CanExtract_for_3D_extract_prompt` in `tests/StayBehind.Core.Tests/OpenExtractionTests.fs`.

## ISS-11 — Replace raw F# DU comparison in OperationSessionCoordinator.QueueRaid with OperationOutcomeKind.Active.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Found during `epic-02-operation-hideout-screen` review: `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` compares `_operationState.Outcome != OperationOutcome.OperationActive` directly in C# instead of checking `CurrentSnapshot.Outcome != OperationOutcomeKind.Active` through the `Interop.fs` façade (ADR 0001). Replaced both `OperationOutcome.OperationActive` comparisons (`IsOperationActive` and `QueueRaid`) in `OperationSession.cs` with `CurrentSnapshot.Outcome` and `OperationOutcomeKind.Active`; verified by `ISS_11_OperationSession_uses_OperationOutcomeKind_and_QueueRaid_rejects_non_active_outcomes` in `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`.

## ISS-12 — Route HideoutScreen-to-raid scene transitions through OperationSession instead of HideoutScreenController.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Found during `epic-02-operation-hideout-screen` review: `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` hardcodes `FarmsteadScenePath` and calls `GetTree().ChangeSceneToFile` directly rather than delegating scene switching to `OperationSession` as sketched in `docs/sdlc/architecture.md`. Moved canonical scene path resolution and `ChangeSceneToFile` transitions (`LaunchRaid`, `ReturnToHideout`, `TryQueueRaidScenePath`, `ResolveRaidScenePath`) into `OperationSession` / `OperationSessionCoordinator`, and delegated from `HideoutScreenController` and `TacticalHud`; verified by `ISS_12_OperationSession_owns_scene_transitions_and_HideoutScreenController_delegates_LaunchRaid` in `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`.

## ISS-13 — Run manual Godot desktop walkthrough (DC-6) for HideoutScreen to FarmsteadSlice1 roundtrip.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-03-raid-roundtrip-flow`: run `godot --path src/StayBehind` to visually verify `HideoutScreen` -> `LAUNCH RAID` -> `B` + `E` open extraction -> `RETURN TO HIDEOUT` -> `DAY 2 / 7` and wounded/`KIA` carryover in Godot 4.7.2. Executed rendered Metal Forward+ Godot 4.7.2 walkthrough (`1280x720`) covering `HideoutScreen` (`DAY 1 / 7`) -> `LAUNCH RAID` -> `B` (`EXTRACT [E / RMB]` + `BERGEN: CACHED [EXTRACT READY]`) -> `E` (`0` casualties) -> `RETURN TO HIDEOUT` -> `DAY 2 / 7`, plus Raid 2 wounded (`25%` `RevivedCap`) & `KIA` carryover into `DAY 3 / 7` / Raid 3 and standalone `FarmsteadSlice1.tscn` fallback (`AllowOpenExtraction = false`), with visual inspection of 6 rendered PNG screenshots. Caught and fixed `HideoutScreen.tscn` vertical clipping at 720p and missing `StyleBoxFlat` overrides on `TacticalHud.tscn` `ReturnToHideout` buttons; backed by `ISS_13_HideoutScreen_fits_720p_and_TacticalHud_ReturnToHideout_buttons_define_visible_styles` in `tests/StayBehind.Core.Tests/RaidRoundtripTests.fs`.

## ISS-14 — Preserve uncarried overflow bundles in CachedBergenLoot when retrieving a bergen cache with fewer soldiers in range.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-01-timed-scavenging-bergens`: `Logistics.retrieveOrDepositAtCache` (`src/StayBehind.Core/Logistics.fs` lines 115–131) clears `CachedBergenLoot` even when fewer soldiers are in range than cached loot slots require; preserve uncarried overflow bundles in `CachedBergenLoot` (or retain `CachedAt`). Updated `Logistics.retrieveOrDepositAtCache` to preserve `remainingLoot` in `CachedBergenLoot` and retain `CachedAt` while overflow bundles remain, emitting `BergensRetrieved` only when a soldier re-shoulders a bergen or takes a bundle; verified by 2 new tests in `tests/StayBehind.Core.Tests/ScavengingLogisticsTests.fs`.

## ISS-15 — Allow right-click ground move fallthrough on emptied loot colliders before visual despawn.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-01-timed-scavenging-bergens`: `CommandController.cs` (lines 686–696) returns `false` when right-clicking an already-emptied `loot_node_id` collider before visual despawn instead of falling through to a normal ground move order. Extracted `ResolveRightClickHit` / `TryResolveRightClickCommand` and updated `HandleRightClickAt` in `src/StayBehind/Scripts/Input/CommandController.cs` to exclude non-interactable `loot_node_id` colliders and fall through to underlying terrain move orders; verified by `ISS_15_Right_click_on_emptied_or_missing_loot_collider_falls_through_to_ground_move` in `tests/StayBehind.Core.Tests/ScavengingLogisticsTests.fs`.

## ISS-16 — Update architecture doc for Phase 02 scavenging, bergen cache, and SoldierState ammo fields.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-01-timed-scavenging-bergens` and `epic-03-calibre-ammo-scarcity`: update `docs/sdlc/architecture.md` (lines 77–78) to reflect `SimulationState.CachedBergenLoot`, `Searching(nodeId, remainingSeconds, totalSeconds)`, and single `SoldierState.AmmoRounds: int` (replacing `LoadedRounds` / `SpareMags`). Updated `docs/sdlc/architecture.md` (`## Data`) to match `Domain.fs`.

## ISS-17 — Run manual Godot desktop walkthrough (DC-7) for multi-raid scavenge, retreat, and 5.45mm armoury swap.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-04-hideout-armoury-stockpile`: run `godot --path src/StayBehind` to visually verify `HideoutScreen` stockpile readout, multi-raid scavenge/retreat carryover, and 5.45mm rifle assignment in Godot 4.7.2. Executed rendered Metal Forward+ Godot 4.7.2 walkthrough (`1280x720`) covering `DAY 1 / 7` stockpile -> Raid 1 timed container search, `ISS-15` emptied-collider fallthrough, downed corpse `5.45mm` rifle/ammo loot, `B` + `E` extraction -> `DAY 2 / 7` stockpile delta & `5.45MM` armoury swap -> Raid 2 `5.45 x 15` spawn, Fighting-Order pocket vs. heavy reject, `R` southern map-edge retreat, and `DAY 3 / 7` pocket-only carryover; visually inspected all 5 rendered PNG screenshots.

## ISS-18 — Run manual Godot desktop walkthrough (DC-6) for runners, Parish Alert scaling, and QRF 0:00 scatter.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from `epic-03-parish-alert-escalation`: run `godot --path src/StayBehind` to visually verify `QRF: COVERT` ghost extraction, loud-contact `QRF: MM:SS` countdown, broken-patrol runner escape spiking `PARISH ALERT` and `HIDEOUT COMPROMISE`, scaled patrols on Raid 2, and `QRF = 0:00` Fighting-Order scatter. Executed rendered Metal Forward+ Godot 4.7.2 walkthrough (`1280x720`) across all 3 beats with visual inspection of 7 rendered PNG screenshots, and fixed `TacticalHud` (`FormatSquadBergenStatusText` / `FormatSelectedBergenStatusText`) to display `BERGEN: FORFEITED` on `MissionOutcomeKind.Scattered`; backed by `tests/StayBehind.Core.Tests/QrfScatterTests.fs`.

## ISS-19 — Update docs/sdlc/architecture.md for Phase 05 site loot intel and comms relay state fields.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Found during `epic-02-site-loot-and-demolition-prep` and `epic-03-comms-relay-rigging-finale` reviews: `docs/sdlc/architecture.md` line 75 still lists forecasted `Weather` and patrol strength inside `SiteIntelState` rather than `OperationState` (`Weather` global, patrol strength derived from `ParishAlert` + `TargetSite`), and `## Data` omits Phase 05 fields (`StagedDemolitionParts`, `StagedRelayCodes`, `IsRelayRigged`, `LootNodeKind.CommsRelay`, `RiggingRelay`). Updated `docs/sdlc/architecture.md` (`## Data`) to match `OperationState`, `SiteIntelState`, `LootNodeKind`, `SimulationState`, and relay victory rules in `Domain.fs` / `Operation.fs` / `Simulation.fs`.

## ISS-20 — Run manual Godot desktop walkthrough (DC-6) for RoadsideRelay pharmacy, comms relay rigging, and operation victory.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

Logged from Phase 05 (`test-plan.md` DC-6): run `godot --path src/StayBehind` to visually verify multi-site `Farmstead` -> `RoadsideRelay.tscn` raids, pharmacy cutaway roof hide/restore, `4.0s` `RIGGING` completion triggering `QRF: MM:SS` from covert, bergen extraction before `0:00`, and `OPERATION COMPLETE — RELAY DESTROYED` with `NEW OPERATION` reset.

Closed on 2026-11-15 per user direction after verifying Beats 1–3 in Godot 4.7.2 (`verify_iss20.gd`): `Farmstead` raid prepping `DEMO PARTS: 1/1 | RELAY CODES: 1/1 [READY FOR RELAY]` (windowed capture `iss20_hideout_ready.png`), switching target site to `RoadsideRelay.tscn` with `RoofCutawayController` hiding/restoring the pharmacy roof (windowed captures `iss20_pharmacy_inside.png`, `iss20_pharmacy_outside.png`), and covert `RIGGING relay-comms` (`3.8s` HUD bar) completing into `RELAY: RIGGED — EXTRACT!` and starting `QRF: 01:45` (`Banner=true`). Beat 4 scripted extraction in the desktop walkthrough did not complete (`outcome=2` at `QRF=100.27s`); full operation victory (`OPERATION COMPLETE — RELAY DESTROYED`) and `NEW OPERATION` reset remain covered by `tests/StayBehind.Core.Tests/CommsRelayFinaleTests.fs`.

## ISS-21 — Hide the Bivouac campfire visual under Fog of War until observed so unrevealed enemy campfires do not expose patrol plan and location.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`ActorPresenter.PresentCampfire` in `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` now gates `_campfireNode.Visible` via `ShouldCampfireBeVisible` and `FogOfWarRenderer.IsVisibleAt`; proved by `ISS_21_Bivouac_campfire_is_hidden_when_covered_by_FogOfWar` in `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs` and headless `FarmsteadSlice1.tscn` check.

## ISS-22 — Allow selecting soldiers and targeting spotted enemies when occluded behind buildings.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`CommandController.HandleLeftClickAt` and `CommandController.HandleRightClickAt` (`src/StayBehind/Scripts/Input/CommandController.cs`) include `ObstacleCollisionLayer` in `RaycastFromScreen`, so building colliders intercept clicks before reaching `SoldierCollisionLayer` or `PatrolCollisionLayer` behind them. Updated `HandleLeftClickAt` (`LeftClickCollisionMask` excluding `ObstacleCollisionLayer`, multi-pass skipping downed soldiers) and `HandleRightClickAt` (`ResolveRightClickStep` / `TryResolveRightClickCommand` falling through `ObstacleCollisionLayer` to target spotted patrols, revivable allies, or active interactables while still rejecting occluded terrain moves); verified by `ISS_22_Left_and_right_click_resolve_soldiers_spotted_enemies_and_downed_allies_occluded_behind_buildings` in `tests/StayBehind.Core.Tests/ScavengingLogisticsTests.fs`.

## ISS-23 — Launch the game in fullscreen mode by default.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`src/StayBehind/project.godot` has no `[display]` `window/size/mode` setting, so the game boots in a desktop window instead of fullscreen. Added `[display]` `window/size/mode=3` (`DisplayServer.WindowMode.Fullscreen`) to `src/StayBehind/project.godot` and extracted `IsFullscreenWindowMode`/`IsFullscreenDisplayMode` in `IsometricCameraRig.cs`; verified by `Project_godot_boots_in_fullscreen_and_camera_rig_recognizes_DisplayServer_WindowMode_Fullscreen` in `tests/StayBehind.Core.Tests/CameraRigMathTests.fs` and headless Godot `--quit`.

## ISS-24 — Make HideoutScreen CheckBox toggles visible against the dark DayPlanPanel background.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`CookHotMealToggle`, `DryKitToggle`, and `ChargeDroneToggle` in `src/StayBehind/Scenes/Ui/HideoutScreen.tscn` lack dark-mode `theme_override_styles` and `theme_override_colors`, so their default transparent background and dark unchecked icon blend into `DayPlanPanel`. Added dark-mode `StyleBoxFlat` overrides, high-contrast `theme_override_colors`, and custom light-stroke `DPITexture` checkbox icons (`checked`/`unchecked`/disabled) to all three toggles in `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`; verified via headless Godot 4.7.2 SceneTree luminance/override inspection and `ISS_24_HideoutScreen_CheckBox_toggles_configure_dark_mode_styles_colors_and_icons` in `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`.

## ISS-25 — Recover injured soldiers' HP overnight (+10 cold & wet, +20 cold or wet, +30 fed & dry, capped by RevivedCap).

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`Operation.stepHideoutDay` (`src/StayBehind.Core/Operation.fs`) leaves untreated soldiers' `Hp` unchanged overnight instead of granting passive recovery (`+10`/`+20`/`+30` by warmth/dryness/fed state, capped at `RevivedCap`); `tests/StayBehind.Core.Tests/HideoutMedicalRadioTests.fs` currently asserts no change. Added `Readiness.overnightHpRecovery` in `src/StayBehind.Core/Readiness.fs` and wired passive overnight HP recovery (capped at `RevivedCap`, without lowering `Hp >= RevivedCap` or stacking onto Med-treated soldiers) into `Operation.stepHideoutDay`; verified by `ISS_25_Untreated_soldiers_recover_HP_overnight_by_warmth_dryness_and_fed_state_capped_by_RevivedCap` and updated `Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days` in `tests/StayBehind.Core.Tests/HideoutMedicalRadioTests.fs`.

## ISS-26 — Render buildings semi-transparently when a visible (LOS) soldier, spotted enemy, or object is occluded behind them.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`CommandController.cs` (`ISS-22`) lets clicks fall through `ObstacleCollisionLayer`, while `RoofCutawayController.cs` only hides `RoofVisual` when a living squadmate enters `InteriorCutawayArea`. Building visuals (`FarmShed`, `BarnOutbuilding`, `RoadsidePharmacy`) lack camera-ray occlusion transparency alongside `FogOfWarRenderer.MaterialOverlay` so occluded in-LOS units and objects remain hidden. Added `BuildingOcclusionController.cs` (wired in `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn`) and `occlusion_opacity` instance shader uniform in `fog_of_war.gdshader` to fade occluding buildings while preserving `MaterialOverlay` and `RoofCutawayController`; verified in rendered Godot 4.7.2 on both maps and by 3 tests in `tests/StayBehind.Core.Tests/BuildingOcclusionTests.fs`.

## ISS-27 — Reduce Rain weather ambience loop volume to half amplitude (-14.5 dB).

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`AmbienceAndUiAudioPresenter.cs` (`src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`) applies a single `WeatherAmbienceVolumeDb = -8.5f` in `_Ready` and `StartWeatherPlayback` across all weather cues, making `amb_weather_rain.wav` too loud. Halve the rain cue volume (~`-6.0 dB` quieter, `-14.5 dB`) while keeping `amb_weather_fog` and `amb_weather_snow` at `-8.5 dB`. Added `RainWeatherAmbienceVolumeDb = -14.5f` and `ResolveWeatherAmbienceVolumeDb(WeatherCondition)` wired into `_Ready`, `SyncWeatherFromSnapshot`, and `StartWeatherPlayback`; verified by `AmbienceAndUiAudioPresenter_reduces_Rain_weather_ambience_volume_to_half_amplitude_while_preserving_Fog_and_Snow` in `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`.

## ISS-28 — Make rifle shot tracers much finer and animate them progressively from muzzle to target.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`ActorPresenter.SpawnShotTracer` (`src/StayBehind/Scripts/Presentation/ActorPresenter.cs`) creates a static full-span `BoxMesh { Size = new Vector3(0.06f, 0.06f, length) }` at `(from + to) * 0.5f` for `TracerDurationSeconds` (`0.18f`), making rifle shots look like thick laser beams. Replace the full-length bar with a much thinner streak that advances progressively along the muzzle-to-target trajectory during `_Process`. Replaced `BoxMesh` with a tapered fine `CylinderMesh` (`TracerRadius = 0.009f`, `TracerMaxStreakLength = 1.6f`) animated muzzle-to-target in `_Process` via `ComputeTracerSegment` and `ComputeTracerDuration`; verified by 2 tests in `tests/StayBehind.Core.Tests/ShotTracerTests.fs`.

## ISS-29 — Replace the red corpse cylinder marker on downed patrol bodies with a red-coloured center on the body.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`LootInteractablePresenter.BuildLootNodeVisual` (`src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs`) spawns a red `CylinderMesh` (`_corpseMaterial`) on top of `LootNodeKind.Corpse` markers instead of letting the downed patrol rig remain clear. Remove the corpse `CylinderMesh` marker (keeping the `InteractBody` collider/label) and colour the center/torso of the downed patrol body red in `ActorPresenter.cs`. Removed `_corpseMaterial` and `CylinderMesh` spawning for `LootNodeKind.Corpse` in `LootInteractablePresenter.cs` (via `ShouldBuildMarkerMesh`) and split/overrode the downed patrol torso surface in `ActorPresenter.cs` (`PatrolDownedTorsoColor`); verified in rendered Godot 4.7.2 screenshot and by 2 tests in `tests/StayBehind.Core.Tests/CorpseDownedVisualTests.fs`.

## ISS-30 — Match each loot container's 3D prop and plausible contents to its label instead of yellow cylinders.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`LootInteractablePresenter.BuildLootNodeVisual` (`src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs`) renders all `LootNodeKind.Container` nodes as yellow `CylinderMesh` markers (`_containerMaterial`). Replace them with label-appropriate realistic props (e.g. jerrycan for `Shed Jerrycan`, olive-green ammo/supply box, wooden crate, pharmacy cabinet, van/relay cabinet) while keeping `InteractBody`/`Label3D`, and ensure contents fit the container (`Logistics.seedFarmsteadContainers` in `src/StayBehind.Core/Logistics.fs` currently puts `Batteries` inside `Shed Jerrycan`, which should only hold fuel or water). Updated `Logistics.seedFarmsteadContainers` so `Shed Jerrycan` (`loot-shed`) holds only `Fuel` (moving `Batteries` to `Trough Cache` `loot-east-yard`), and replaced `_containerMaterial` yellow cylinders in `LootInteractablePresenter.cs` / `LootInteractablePresenter.Props.cs` with 9 distinct procedural `ArrayMesh`/`CylinderMesh` props (zero `BoxMesh`); verified in rendered Godot 4.7.2 screenshots and by `tests/StayBehind.Core.Tests/ContainerPropsTests.fs`.

## ISS-31 — Clear rain, fog, and snow weather visuals within a small radius around each player soldier.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-16
**Lands in:** fixed on main

`WeatherAtmosphereController.cs` only tracks the camera XZ position (`SyncCameraPositionXZ`) and sets uniform `WorldEnvironment` `FogDensity` (`0.0065` Rain, `0.0135` Fog, `0.0040` Snow), while `RainParticles`, `FogParticles`, and `SnowParticles` in `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` use uniform `StandardMaterial3D` materials with no player-position attenuation. Implemented via `weather_particle.gdshader`, `weather_fog_overlay.gdshader` (`render_priority = -5`), and `WeatherAtmosphereController.cs` (camera-sightline + 3D radius clearing `2.2m`–`5.8m`, `cleared_min_alpha = 0.18`–`0.25`, leaving `FogOfWarRenderer` and `StayBehind.Core` untouched) in `epic-04-player-weather-clearing`; verified by `ShadersAtmosphereTests` (`200 passed`), headless Godot (`HEADLESS_WEATHER_TUNED_OK`), and user visual check.

## ISS-32 — Keep the floor of a transparent cutaway building opaque with its floor material when walls and roof fade.

**Raised:** 2026-11-15
**Status:** fixed 2026-11-15
**Lands in:** fixed on main

`BuildingOcclusionController.ApplyBuildingTransparency` (`src/StayBehind/Scripts/Presentation/BuildingOcclusionController.cs`) sets `mesh.Transparency = 0.74f` and `occlusion_opacity = 0.10f` across every `MeshInstance3D` under `BarnOutbuilding` and `RoadsidePharmacy`, and both `uk_cutaway_outbuilding_shell.glb` (`OutbuildingShellMesh`, `mat_uk_farm_stone`) and `uk_pharmacy_shell.glb` (`PharmacyShell`, `mat_uk_concrete_pad`) merge floor and wall geometry into one `MeshInstance3D`. Added `PartitionFloorAndWallTriangles` and `SplitOpaqueFloorMeshes` in `src/StayBehind/Scripts/Presentation/BuildingOcclusionController.FloorSplit.cs` (wired from `BuildingOcclusionController.TryBuildTrackedBuilding`) to split floor faces (`Y <= 0.05m`) into a sibling `*_OpaqueFloor` `MeshInstance3D` preserving original surface materials (`mat_uk_farm_stone`, `mat_uk_concrete_pad`) and `FogOfWarRenderer.MaterialOverlay` with `Transparency = 0.0f` and `occlusion_opacity = 1.0f`; verified by `ISS_32_BuildingOcclusionController_keeps_cutaway_building_floors_opaque_with_original_floor_material` in `tests/StayBehind.Core.Tests/BuildingOcclusionTests.fs` and headless Godot 4.7.2 checks on both maps.
