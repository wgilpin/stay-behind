# Epic 07 — Hideout Hatch Visual & Entry/Exit Sequences

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** Replace the woodland base exit golf flag and green perimeter ring (`ISS-14`) with a historically accurate `1.5m × 1.5m` hinged, grass-topped shaft hatch, and choreograph quick squad emergence at raid start and survivor descent on hideout extraction.

## Behaviour

Where `BaseEntrancePresenter` currently displays a green `TorusMesh` perimeter ring and pennant flag post over `BaseEntranceZone`, it instead renders a `1.5m × 1.5m` timber/camouflaged hatch hinged along one edge with grass growing across its top surface, seated over a dark vertical shaft entrance (built with procedural `ArrayMesh` / non-`BoxMesh` meshes). When a scenario with a `BaseEntranceZone` boots, the hatch begins closed (`0°` hinge angle) with no soldiers visible above ground; the hatch immediately swings open on its hinge, all 4 squadmates climb quickly up out of the shaft onto their starting spawn positions, and the hatch swings shut once they are clear. When the mission ends via hideout extraction (`SquadExtracted` / `MissionOutcomeKind.Victory` at `BaseEntranceZone`), the hatch swings open, all surviving squadmates climb quickly down into the shaft and disappear, and the hatch swings shut behind them.

## Acceptance criteria

- **AC-1** — Given a `SimulationSnapshotDto` with `HasBaseEntrance = true`, when `BaseEntrancePresenter` builds its `BaseEntranceMarker`, then there is no `PerimeterRing`, `MarkerPost`, `MarkerBeaconCap`, or `MarkerPennant`, and instead a `1.5m × 1.5m` hatch lid (hinged on one side via a dedicated hinge pivot, topped with grass blades/turf) sits over a dark shaft entrance with zero `BoxMesh` anywhere in `BaseEntrancePresenter*.cs`, preserving `InteractablesCollisionLayer = 32u`, `base_entrance` metadata, `ShouldDisplayEntrance`, `FormatEntranceLabelText` (`"WOODLAND BASE [E / RMB]"`), and `BaseEntrancePresenter.cs < 250` lines.
- **AC-2** — Given a `RaidHost` scenario boot with `HasBaseEntrance = true`, when the scenario starts (`t = 0`), then the hatch starts closed (`0°`) and all 4 squadmate nodes start hidden inside/below the shaft; the hatch immediately swings open (`~90°–110°`), all 4 soldiers climb rapidly out of the shaft onto their `SquadSpawn` positions, and the hatch closes (`0°`) again while preserving normal tactical control once emerged.
- **AC-3** — Given an active `BaseEntranceZone` raid ending in `SquadExtracted` (`MissionOutcomeKind.Victory`), when survivors extract at the woodland hideout, then the hatch swings open, all extracted surviving soldiers move/climb rapidly down into the shaft and hide, and the hatch closes (`0°`) cleanly even after `SimulationHost` marks the mission outcome as `Victory`.

## Tests

- `HideoutHatchTests.BaseEntrancePresenter_builds_150cm_hinged_grass_hatch_and_shaft_without_BoxMesh_or_flag_ring` — AC-1.
- `HideoutHatchTests.Hideout_hatch_entry_and_extraction_sequence_state_machine_opens_climbs_and_closes` — AC-2, AC-3.
- Headless Godot `--script` check on `RaidHost.tscn` verifying the `BaseEntranceMarker` hatch/shaft node tree, initial closed + hidden soldiers state, intro open → emerge → close progression, and extraction open → descend → close progression.
- Existing `RaidHostBaseRoundtripTests`, `ExtractionVictoryTests`, `OpenExtractionTests`, and `PresenterInputSplitTests` must pass.

## Files

- Update `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.cs` (keep `< 250` lines) and add `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.Hatch.cs` for the `1.5m × 1.5m` hinged grass-topped lid, shaft geometry (`ArrayMesh` / `CylinderMesh`, zero `BoxMesh`), and open/close hinge animation state.
- Update `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (or a new `ActorPresenter.HatchSequence.cs` partial, keeping every `ActorPresenter*.cs` free of `BoxMesh`, even in comments) to hide soldiers before emergence and drive the rapid climb-out / climb-down shaft transitions.
- Update `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (and `TacticalHud.cs` / `CommandController.cs` if intro gating or post-`Victory` presentation stepping is needed) so the intro emergence and post-extraction descent animations run smoothly to completion.
- Add `tests/StayBehind.Core.Tests/HideoutHatchTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`) and update any affected assertions in `tests/StayBehind.Core.Tests/RaidHostBaseRoundtripTests.fs` only if needed while keeping existing contracts green.

## Out of scope

- Modifying `StayBehind.Core` extraction mechanics, `BaseEntranceZone` `4.5m` radius, or `SquadRetreatedMapEdge` / `SquadScatteredByQrf` off-map outcomes (descent sequence applies only to hideout extraction at `BaseEntranceZone`).
- Interior underground bunker rooms or playable sub-surface navigation meshes.

## Notes

- Zero `BoxMesh` anywhere in `BaseEntrancePresenter*.cs` and `ActorPresenter*.cs` (including comments); construct the `1.5m × 1.5m` square hatch frame/lid and shaft collar with `ArrayMesh` quads/prisms (`SurfaceTool` or explicit vertex/index arrays) and `CylinderMesh` / `PrismMesh` grass tufts.
- Keep `BaseEntrancePresenter.cs` strictly `< 250` lines (enforced by `RaidHostBaseRoundtripTests.fs`) and preserve `InteractablesCollisionLayer`, `ShouldDisplayEntrance`, and `FormatEntranceLabelText` public signatures.
- Keep fallback scenarios without `BaseEntranceZone` (such as legacy Slice 1 scenes) spawning soldiers normally with no closed-hatch lock.

---

## Build note — 2026-11-18

**Result:** green

### Tasks done

- Replaced the `PerimeterRing`, `MarkerPost`, `MarkerBeaconCap`, and `MarkerPennant` marker in `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.cs` and `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.Hatch.cs` with a `1.5m × 1.5m` timber-framed, grass-topped hinged hatch (`HatchHingePivot`, `HatchLid`, `HatchGrassTop`, 18 `PrismMesh` `GrassTuft_*` clusters, `ShaftOpeningVoid`, ladder rails/rung) built with `ArrayMesh` (zero `BoxMesh`, `BaseEntrancePresenter.cs` 136 lines `< 250`), keeping `InteractablesCollisionLayer = 32u`, `"base_entrance"`, `"WOODLAND BASE [E / RMB]"`, `ShouldDisplayEntrance`, and `FormatEntranceLabelText`.
- Added `HatchSequenceState` (`src/StayBehind/Scripts/Presentation/HatchSequenceState.cs`), `src/StayBehind/Scripts/Presentation/ActorPresenter.HatchSequence.cs`, `src/StayBehind/Scripts/CoreBridge/SimulationHost.HatchSequence.cs`, and hooks in `SimulationHost.cs`, `ActorPresenter.cs`, and `CommandController.cs` so scenarios with `HasBaseEntrance` start with the hatch closed (`0°`) and all 4 soldiers hidden, swing the hatch open, climb all 4 soldiers rapidly out onto their spawn positions, and close the hatch while holding simulation ticks and tactical input until emergence completes.
- Wired `SquadExtracted` (`MissionOutcomeKind.Victory`) at `BaseEntranceZone` in `SimulationHost.cs` to drive `OutroOpening -> OutroDescending -> OutroClosing -> IdleClosed` in `_Process`, climbing surviving extracted soldiers rapidly down into the shaft, keeping them hidden after closure.

### Tests added

- `tests/StayBehind.Core.Tests/HideoutHatchTests.fs` (`StayBehind.Core.Tests.fsproj`):
  - `BaseEntrancePresenter_builds_150cm_hinged_grass_hatch_and_shaft_without_BoxMesh_or_flag_ring` (AC-1)
  - `Hideout_hatch_intro_starts_closed_hidden_opens_climbs_four_soldiers_out_and_closes` (AC-2)
  - `Hideout_hatch_extraction_opens_climbs_survivors_down_and_closes_keeping_survivors_hidden` (AC-3)
- Scratch headless Godot verification script (`/Users/will/.gemini/antigravity/brain/d18f3173-35a7-450f-9663-d5b204724c30/scratch/verify_hideout_hatch.gd`) exercising `RaidHost.tscn` in Godot 4.7.2 headless mode.

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   320, Skipped:     0, Total:   320, Duration: 425 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/d18f3173-35a7-450f-9663-d5b204724c30/scratch/verify_hideout_hatch.gd` -> `HEADLESS_HIDEOUT_HATCH_OK` (exit code 0)

### Deviations from the plan

- Kept `TacticalHud.cs` unmodified; `SquadExtracted` banners remain in `TopCenter` without obscuring the center shaft descent.
- Added `SimulationHost.TriggerHatchExtractionForTest()` in `SimulationHost.HatchSequence.cs` so the headless `RaidHost.tscn` `--script` check could exercise the full `OutroOpening -> OutroDescending -> OutroClosing -> IdleClosed` runtime sequence without routing through `OperationSession` objectives; in live play, `SimulationHost._PhysicsProcess` invokes the identical `StartHatchExtraction` path on `SimEventKind.SquadExtracted`.

### Follow-ups

- None.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-18

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `HideoutHatchTests.BaseEntrancePresenter_builds_150cm_hinged_grass_hatch_and_shaft_without_BoxMesh_or_flag_ring` (`RaidHostBaseRoundtripTests`, headless `verify_hideout_hatch.gd`) |
| AC-2 | yes | `HideoutHatchTests.Hideout_hatch_intro_starts_closed_hidden_opens_climbs_four_soldiers_out_and_closes` (headless `verify_hideout_hatch.gd`) |
| AC-3 | yes | `HideoutHatchTests.Hideout_hatch_extraction_opens_climbs_survivors_down_and_closes_keeping_survivors_hidden` (headless `verify_hideout_hatch.gd`) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
