# Test plan — Phase 04 Dormant Prep & Campaign Verification

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ParishDormantPrepTests.Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie` | automated |
| DC-2 | `ParishDormantPrepTests.Clean_sortie_preserves_quiet_breaches_forward_caches_and_dormant_charges_overnight` | automated |
| DC-3 | `ParishDormantPrepTests.Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive` | automated |
| DC-4 | `ParishDormantPrepUiAndBridgeTests.Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes` | automated |
| DC-5 | `ParishDormantPrepUiAndBridgeTests.Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches` | automated |
| DC-6 | `ParishCampaignVerificationTests.Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat` | automated |
| DC-7 | `ParishCampaignEndToEndHeadlessTests.Headless_godot_seven_night_campaign_verifies_gate_dormant_prep_corkboard_sweep_and_victory` | automated |

## Gaps

None.

## How to run

Build solution and run full xUnit suite (outside sandbox for `dotnet test`):

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Targeted TDD loop filter during epic builds:

```sh
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build --filter ParishDormantPrep
```

## Test data

- Deterministic seeded parish campaigns via `Operation.createNewParishWithSeed` (`101u`, `202u`, `303u`, `404u`, `505u`) and `ParishGenerator.generate`.
- `StayBehindAssemblyContext` collectible `AssemblyLoadContext` loading `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll` for pure-C# `CorkboardLayoutModel` and `ParishSceneAssembler` reflection tests.
- Headless Godot `SceneTree` verification script (`tests/StayBehind.Core.Tests/Scripts/verify_phase04_campaign_e2e.gd`) run via `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script ...` with `HOME=/tmp/godot_home`.
