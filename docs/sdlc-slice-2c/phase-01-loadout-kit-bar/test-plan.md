# Test plan — Phase 01 Explicit Loadouts & Selected-Soldier Kit Bar

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `LoadoutArmouryTests.Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit` | automated |
| DC-2 | `LoadoutArmouryTests.HideoutScreen_assigns_per_soldier_loadouts_within_ArmouryStock_limits_and_hydrates_raid` + `HideoutArmouryTests` | automated |
| DC-3 | `LoadoutArmouryTests.UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio` + 11 widened command-count tests + `AmbienceAudioSplitTests` | automated |
| DC-4 | `LoadoutArmouryTests.BeginRaid_hydrates_loadout_weapon_ammo_and_ActiveWeaponSlot_into_SoldierSnapshotDto` | automated |
| DC-5 | `TacticalKitBarTests.TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem` + `ShadersAtmosphereTests` + headless Godot UI load check | automated |
| DC-6 | `TacticalKitBarTests.CommandController_G_key_grounds_HoverLocked_drone_before_grenade_targeting_ISS2` + `GrenadesAndFinaleTests` | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot UI verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- `Operation.createNew ()` / `Operation.createNewWithSeed` deterministic Day-1 seed (`ArmouryStock` + 4 Day-1 role presets on `soldier-1..4`).
- `Interop.DefaultSlice1Config()` and `Operation.beginRaid` / `beginRaidWithMap` hydrated `SimulationState` snapshots.
- Collectible `StayBehindAssemblyContext` loading `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll` for `OperationSessionCoordinator`, `HideoutScreenController`, `TacticalHud`, `CommandController`, and `AmbienceAndUiAudioPresenter` reflection tests.
