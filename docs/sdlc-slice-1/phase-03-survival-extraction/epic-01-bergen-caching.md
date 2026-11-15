# Epic 01 — Bergen Caching and Pack Encumbrance

**Phase:** 03 Readiness, Wounds, and Bergen Extraction
**Goal:** Seed squad bergen encumbrance (`CarryingBergen` movement and stealth penalties), handle `CacheBergens` to establish `BergenCache = CachedAt`, and spawn `BergenStashActor` on `FarmsteadSlice1`.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, the stay-behind squad enters `FarmsteadSlice1` carrying heavy bergens (`CarryingBergen = true`), which slows squad movement speed and increases the sight range at which Russian patrol members detect pack-carrying soldiers. Pressing `B` with a living soldier selected (live or while `Spacebar` paused) issues `CacheBergens`, dropping the squad's packs at that soldier's position (`BergenCache = CachedAt(pos)`), clearing `CarryingBergen = false` across the squad, spawning a visible `BergenStashActor` marker in the 3D scene, and updating `TacticalHud`.

## Acceptance criteria

- **AC-1** — Given a survival scenario initialized via `Interop`, when `ToSnapshot` is inspected before caching, then every squad soldier starts with `CarryingBergen = true` and `BergenCache` is `Uncached` (`HasBergenCache = false`).
- **AC-2** — Given two otherwise identical moving soldiers where one has `CarryingBergen = true` and the other has `CarryingBergen = false`, when `Interop.Step` advances movement and patrol sightlines, then the pack-carrying soldier moves slower (e.g. `0.75x` base speed) and can be spotted/engaged by patrol members at a longer detection range than an unencumbered soldier.
- **AC-3** — Given `BergenCache = Uncached` and a living (`Hp > 0`) soldier, when `PlayerCommandDto.CacheBergens(actorId)` is stepped (or previewed while paused and stepped on unpause), then `BergenCache` transitions once to `CachedAt(soldier.Position)`, `BergensCached(actorId, soldier.Position)` is emitted, every squad soldier's `CarryingBergen` becomes `false`, and subsequent `CacheBergens` commands are ignored once cached.
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player selects a living soldier and presses `B`, then `ActorPresenter` spawns `BergenStashActor.tscn` at that soldier's world position, `TacticalHud` updates from `BERGEN: CARRIED` to `BERGEN: CACHED`, and squad movement speed increases immediately.

## Tests

- `BergenCachingTests.Survival_scenario_seeds_soldiers_carrying_bergens_with_uncached_stash` — verifies default `CarryingBergen = true` and `HasBergenCache = false` snapshot projection (`AC-1`).
- `BergenCachingTests.Carrying_bergen_reduces_move_speed_and_expands_patrol_detection_range` — verifies movement distance penalty and expanded enemy LOS detection threshold while carrying a bergen (`AC-2`).
- `BergenCachingTests.CacheBergens_establishes_CachedAt_and_clears_squad_bergen_penalties` — verifies single `CachedAt` transition, `BergensCached` event emission, squad-wide `CarryingBergen = false`, and idempotence on repeated commands (`AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, presses `B` on a selected soldier, and verifies `BergenStashActor` placement, HUD state change, and unencumbered speed (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Actors/BergenStashActor.tscn`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/BergenCachingTests.fs`

## Out of scope

Post-rout extraction at the cached bergens (`Epic 04`), HP-scaled wound speed and first-aid revival (`Epic 02`), and readiness/stamina/sprint (`Epic 03`).

## Notes

- Keep existing `CreateScenario`, `CreatePatrolScenario`, `CreateCombatScenario`, and `CreatePatrolAiScenario` builders in `Interop.fs` defaulting to `CarryingBergen = false` (or explicit flag) so all 28 Phase 01/02 tests continue passing unchanged, and introduce a survival scenario config (`DefaultSurvivalConfig` / `CreateSurvivalScenario`) with `CarryingBergen = true` used by `SimulationHost.cs`.
- Give `BergenStashActor.tscn` a child `StaticBody3D` (`InteractionBody`) on Physics Layer 6 (`32u`, `Interactables`) with metadata `"bergen_cache" = true` and a clean root `MeshInstance3D` placeholder so `Epic 04` can right-click it for extraction and Phase 06 can swap the placeholder mesh to a CC0 `.glb` pack without touching `Interop.fs` or sightline/cover layers (`1u | 4u | 16u`).

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `Domain.fs` with `OrderCacheBergens` (`PlayerCommand`), `BergensCached` (`SimEvent`), and `StartCarryingBergens` (`ScenarioConfig`).
- Extended `Ai.fs` with `BergenDetectionRangeMultiplier` (`1.25f`) and `effectiveSoldierDetectionRange` so patrol members spot and engage pack-carrying soldiers at an expanded detection range.
- Extended `Simulation.fs` with `BergenMoveSpeedMultiplier` (`0.75f`) applied to soldiers with `CarryingBergen = true`, `createScenario` seeding from `StartCarryingBergens`, and single-transition `OrderCacheBergens` handling that sets `BergenCache = CachedAt(soldier.Position)`, clears `CarryingBergen = false` across the squad, emits `BergensCached` once on step, and ignores duplicate/post-cache commands.
- Extended `Interop.fs` with `SurvivalScenarioConfigDto`, `DefaultSurvivalConfig`, `CreateSurvivalScenario`, `SoldierSnapshotDto.CarryingBergen`, `PlayerCommandKind.CacheBergens` / `PlayerCommandDto.CacheBergens`, `SimEventKind.BergensCached`, and `SimulationSnapshotDto.HasBergenCache` / `BergenCachePosition` while keeping Phase 01/02 scenario builders defaulting to `StartCarryingBergens = false`.
- Added Physics Layer 6 (`Interactables`) and `cache_bergens` (`B`) input action to `src/StayBehind/project.godot`, created `src/StayBehind/Scenes/Actors/BergenStashActor.tscn` (`InteractionBody` on layer `32` with `bergen_cache = true`), wired `CommandController.HandleCacheBergens` (`B` key live or paused), seeded `SimulationHost` with `DefaultSurvivalConfig` and `BergensCached` / `SnapshotChanged` signals, spawned `BergenStashActor` in `ActorPresenter`, and added `BERGEN: CARRIED` / `BERGEN: CACHED` status readout to `TacticalHud.tscn` / `TacticalHud.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/BergenCachingTests.fs`: `Survival_scenario_seeds_soldiers_carrying_bergens_with_uncached_stash`
- `tests/StayBehind.Core.Tests/BergenCachingTests.fs`: `Carrying_bergen_reduces_move_speed_and_expands_patrol_detection_range`
- `tests/StayBehind.Core.Tests/BergenCachingTests.fs`: `CacheBergens_establishes_CachedAt_and_clears_squad_bergen_penalties`

### Suite result

- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet test /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests --no-restore`: `Passed!  - Failed:     0, Passed:    31, Skipped:     0, Total:    31, Duration: 57 ms - StayBehind.Core.Tests.dll (net10.0)`
- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet build /Users/will/projects/stay-behind/StayBehind.sln --no-restore`: `Build succeeded. 0 Warning(s), 0 Error(s)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/943eb327-81f7-442c-9fe0-13dd70a9b10f/scratch/verify_dc2.gd`: `VERIFY_DC2 PASS: encumbered=1.519m unencumbered=2.250m stash=(-6.0, 0.0, 7.518753) hud=BERGEN: CACHED`

### Deviations from the plan

- `ActorPresenter.cs` loads `res://Scenes/Actors/BergenStashActor.tscn` as a fallback when `BergenStashScene` is unset on the scene instance, so `FarmsteadSlice1.tscn` needed no edits.

### Follow-ups

- None (post-rout extraction on right-clicking `BergenStashActor` belongs to `Epic 04`).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `BergenCachingTests.Survival_scenario_seeds_soldiers_carrying_bergens_with_uncached_stash` |
| AC-2 | yes | `BergenCachingTests.Carrying_bergen_reduces_move_speed_and_expands_patrol_detection_range` |
| AC-3 | yes | `BergenCachingTests.CacheBergens_establishes_CachedAt_and_clears_squad_bergen_penalties` |
| AC-4 | yes | `Manual: DC-2 walkthrough (test-plan.md)` (`verify_dc2.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
