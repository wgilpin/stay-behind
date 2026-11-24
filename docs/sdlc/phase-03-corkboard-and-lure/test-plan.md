# Test plan — Phase 03 OB Corkboard UI & VHF QRF Lure

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `VhfLureAndInteropTests.Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption` | automated |
| DC-2 | `VhfLureAndInteropTests.Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie` | automated |
| DC-3 | `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening` | automated |
| DC-4 | `CorkboardLayoutModelTests.HitTestCard_and_inspector_note_surface_brief_intel_and_highlight_shared_POI_sector_cards` | automated |
| DC-5 | `ParishCorkboardUiTests.Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations` | automated |
| DC-6 | `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Targeted slice runs during TDD:

```sh
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build --filter VhfLureAndInteropTests
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build --filter CorkboardLayoutModelTests
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build --filter ParishCorkboardUiTests
```

## Test data

- Seeded parish campaigns created via `Operation.createNewParishWithSeed` (e.g. seeds `101u`, `202u`, `777u`) for deterministic graph generation, VHF lure unlock/consumption, and 4-column layout verification.
- Synthetic `SabotageGraphSnapshotDto` fixtures containing all four visible pin statuses (`Rumoured`, `Verified`, `Prepared`, `Burned`) plus a `Hidden` node, both `AndGate` and `OrGate` edges, and `SectorHardeningEntryDto` entries (powered floodlights, buddy pairs, hardening levels `0..2`).
- Headless Godot `SceneTree` verification script (`src/StayBehind/Scenes/UI/HideoutScreen.tscn`, `HOME=/tmp/godot_home`, outside sandbox) driving `OperationSession` and `HideoutScreenController` via `Variant`-returning helpers and button `pressed` signals.
