# Epic 03 — In-Raid Selected-Soldier Kit Bar & ISS-2 Fix

**Phase:** 01 Explicit Loadouts & Selected-Soldier Kit Bar
**Goal:** Add the interactive kit strip to `SelectedSoldierCard` (`TacticalHud.KitBar.cs` + `TacticalHud.tscn`) wired through `CommandController.KitActions.cs` to dispatch `UseKitItem` weapon switches, and fix `ISS-2` (`G`-key drone-grounding priority over grenade targeting).
**Done criteria covered:** DC-5, DC-6

## Behaviour

When the player clicks a living squadmate during a raid, `SelectedSoldierCard` displays an interactive kit strip (`SelectedKitBar`) listing that soldier's primary rifle, `9mm` sidearm (if carried), `F-S` dagger (if carried), entry tool badge, and carried ordnance badges/counts (`FRAG`, `SMOKE`, `PE8`, `THERM`, `CLAY`). Unavailable weapons/items are disabled or hidden, and the soldier's current `ActiveWeaponSlot` is highlighted. Clicking a weapon button on the kit strip routes through `CommandController.KitActions.cs` to enqueue `PlayerCommandDto.UseKitItem(actorId, "weapon:<slot>")` on `SimulationHost` (and clicking `FRAG` toggles grenade targeting when grenades remain). Pressing `G` when an airborne drone (`HoverLocked` or `Piloted`) is aloft grounds the drone first even if the selected soldier carries frag grenades (`ISS-2` fixed), while pressing `G` with the drone grounded (and no bergen retrieval pending) still toggles frag grenade targeting.

## Acceptance criteria

- **AC-1** — Given a hydrated `SimulationSnapshotDto` and a selected living soldier, when `TacticalHud` updates `SelectedSoldierCard` (via `TacticalHud.KitBar.cs`), then the kit strip renders weapon buttons (`Primary`, `9mm`, `Dagger`), entry tool status, and ordnance counts/buttons reflecting the soldier's carried `SoldierLoadout`, marks the `ActiveWeaponSlot` button active/pressed, and disables weapon slots the soldier does not carry.
- **AC-2** — Given `TacticalHud.tscn` inspected by `ShadersAtmosphereTests` and headless Godot, when checking every node under `SelectedKitBar` (and the entire `TacticalHud.tscn`), then every `Button` sets `mouse_filter = 0` and `focus_mode = 0`, every non-button `Control` sets `mouse_filter = 2`, and no `BoxMesh` exists anywhere.
- **AC-3** — Given a living soldier selected in `CommandController`, when the kit bar requests a weapon switch (`"Primary"`, `"Sidearm9mm"`, `"DaggerFs"`), then `CommandController.KitActions.cs` resolves and enqueues `PlayerCommandDto.UseKitItem(selectedSoldierId, "weapon:<slot>")` onto `SimulationHost` (rejecting dead soldiers or unowned slots).
- **AC-4** — Given a `HoverLocked` drone (`_isDroneControlMode == false`, `DroneFlightMode.HoverLocked`) and a selected living soldier holding `Grenades > 0`, when pressing `G` (`throw_grenade` / `ground_drone`) in `CommandController`, then `HandleGroundDrone()` runs before `HandleToggleGrenadeTargeting()` and enqueues `PlayerCommandDto.GroundDrone()` instead of entering grenade targeting (`ISS-2` fixed; `docs/sdlc/issues.md` updated to `fixed`), while pressing `G` when the drone is `Grounded` still enters grenade targeting.

## Tests

- `TacticalKitBarTests.TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem` — proves AC-1, AC-2, and AC-3 (kit bar formatting/state model, `CommandController.KitActions` `UseKitItem` dispatch & unowned-slot guard, `TacticalHud.tscn` `mouse_filter`/`focus_mode`).
- `TacticalKitBarTests.CommandController_G_key_grounds_HoverLocked_drone_before_grenade_targeting_ISS2` — proves AC-4 (`G` priority: `HoverLocked` drone grounded even with grenades; `Grounded` drone toggles grenade targeting; `HandleRetrieveBergens` preserved).
- Batched headless Godot `--script` check loading `HideoutScreen.tscn`, `TacticalHud.tscn`, and `RaidHost.tscn` cleanly with zero parse/runtime errors.
- Existing `ShadersAtmosphereTests`, `GrenadesAndFinaleTests`, and `PresenterInputSplitTests` continue to pass.

## Files

- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.KitBar.cs` (new)
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Input/CommandController.KitActions.cs` (new)
- `tests/StayBehind.Core.Tests/TacticalKitBarTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)
- `docs/sdlc/issues.md` (update `ISS-2` status to `fixed`, `Lands in: epic-03-tactical-kit-bar-and-iss2-fix`)

## Out of scope

- Interactive dispatch for Smoke / Claymore / PE8 / Thermite targeting (Phases 04–05; Phase 01 displays their carried counts/badges and enables Frag + Weapon buttons).
- Weapon audio/tracer differences per calibre or silent/suppressed acoustic mechanics (Phase 02).

## Notes

- Remember `ShadersAtmosphereTests.fs:241-252`: EVERY `Button` in `TacticalHud.tscn` MUST have `mouse_filter = 0` AND `focus_mode = 0`, and EVERY non-button `Control` MUST have `mouse_filter = 2`.
- Keep `CommandController.cs` (`686L`) well under `750` lines by placing kit-action resolution/dispatch and `ResolveGKeyAction` helpers in `CommandController.KitActions.cs`, only touching the `G`-key dispatch branch in `CommandController.cs`.
- Do NOT break `Key.Key1` / `Key.Key2` / `Key.Key3` (`WeaponsHold`, `WeaponsTight`, `WeaponsFree` ROE hotkeys in `CommandController.cs:156-170`) — keep kit bar mouse-clickable (and optional non-conflicting shortcuts if needed, or button-driven).
- Note `AGENTS.md`: run headless Godot `--script` outside the sandbox with `HOME=/tmp/godot_home`.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `src/StayBehind/Scripts/Input/CommandController.KitActions.cs` with pure `TryResolveUseKitWeaponCommand` and `ResolveGKeyAction` (`GKeyActionKind`) helpers plus `HandleUseKitWeapon`, `HandleSelectKitWeaponSlot`, `HandleUseKitFragGrenade`, and `HandleGKeyPressed` (`HandleGroundDrone` -> `HandleRetrieveBergens` -> `HandleToggleGrenadeTargeting`).
- Updated `src/StayBehind/Scripts/Input/CommandController.cs` so `G` (`throw_grenade` / `ground_drone`) routes through `HandleGKeyPressed()`, fixing `ISS-2` while preserving `Key.Key1` / `Key.Key2` / `Key.Key3` ROE hotkeys and keeping `CommandController.cs` at `683` lines (`< 750`).
- Updated `docs/sdlc/issues.md` to mark `ISS-2` as `fixed` landing in `epic-03-tactical-kit-bar-and-iss2-fix`.
- Added `src/StayBehind/Scripts/Presentation/TacticalHud.KitBar.cs` with `SelectedKitBarState`, `BuildSelectedKitBarState`, kit formatting helpers, active/inactive/disabled `StyleBoxFlat` overrides, read-only kit strip properties, and button click wiring into `CommandController.HandleUseKitWeapon` / `HandleUseKitFragGrenade`, wired via `TacticalHud.BannersAndWiring.cs`, `TacticalHud.Panels.cs`, and `TacticalHud.cs`.
- Added `SelectedKitBar` (`KitWeaponsRow` with `KitPrimaryButton`, `KitSidearmButton`, `KitDaggerButton`; `KitGearRow` with `KitEntryToolLabel`; `KitOrdnanceRow` with `KitFragButton`, `KitOrdnanceLabel`) to `src/StayBehind/Scenes/Ui/TacticalHud.tscn` with `mouse_filter = 0` and `focus_mode = 0` on all buttons, `mouse_filter = 2` on all non-button controls, and zero `BoxMesh`.

### Tests added

- `tests/StayBehind.Core.Tests/TacticalKitBarTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem`
  - `CommandController_G_key_grounds_HoverLocked_drone_before_grenade_targeting_ISS2`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Build succeeded. 0 Warning(s) 0 Error(s)`
- `Passed!  - Failed:     0, Passed:   250, Skipped:     0, Total:   250, Duration: 328 ms - StayBehind.Core.Tests.dll (net10.0)`
- Batched headless Godot check (`HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /tmp/verify_epic03_headless.gd`): `HEADLESS_EPIC03_OK` (instantiated `HideoutScreen.tscn`, `TacticalHud.tscn`, and `RaidHost.tscn`, verified `SelectedKitBar` `mouse_filter`/`focus_mode`, `KitFragButton` toggle, and `HandleGKeyPressed` drone-grounding priority over grenade targeting).

### Deviations from the plan

- Kept all kit-strip formatting helpers (`FormatKitPrimaryWeaponText`, `FormatKitSidearmText`, `FormatKitEntryToolText`, `FormatKitOrdnanceSummaryText`) inside `TacticalHud.KitBar.cs` instead of modifying `TacticalHud.Formatting.cs`, and added the 1-line bind/update hooks in `TacticalHud.BannersAndWiring.cs` and `TacticalHud.Panels.cs`.

### Follow-ups

- None.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `TacticalKitBarTests.TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem` |
| AC-2 | yes | `TacticalKitBarTests.TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem` + `ShadersAtmosphereTests` + headless Godot (`HEADLESS_EPIC03_OK`) |
| AC-3 | yes | `TacticalKitBarTests.TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem` |
| AC-4 | yes | `TacticalKitBarTests.CommandController_G_key_grounds_HoverLocked_drone_before_grenade_targeting_ISS2` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
