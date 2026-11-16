# Stay-Behind UK — Repository Agent Rules

- **File Size Limit (750 lines):** If any source file exceeds **750 lines**, evaluate splitting it into smaller, cohesive, single-responsibility modules (F#) or `partial` classes / extracted types (C#) before adding substantial new code to it.
  - Before splitting or renaming any file, check `tests/StayBehind.Core.Tests/` and `.tscn` files for hardcoded file paths or source-text scans (several C# presenter/service tests read exact `.cs` file paths directly, and `.tscn` scenes bind primary C# script paths).
- **Phase & Epic Slicing:**
  - **Separate Godot scene/navmesh authoring from core logic:** Keep `.tscn` map/UI scene construction, asset placement, and `NavigationRegion3D` baking in dedicated epics separate from `StayBehind.Core` (F# sim/interop + xUnit) and pure C# presenter/audio logic so headless Godot toolchain issues do not stall simulation work.
  - **Keep thin bridge contracts together:** Bundle tightly coupled `Interop` DTO/enum changes, their C# presenter wiring, and the `StayBehind.Core.Tests` / reflection tests that verify them into the same epic rather than splitting tiny glue steps across multiple epics.
- **Project Context & Invariants:** Read `CONTEXT.md` at the repo root before making code changes for exact `.NET 10` build/test commands, Godot-free `StayBehind.Core` rules, DTO/enum conventions, and headless Godot verification rules.
- **F# Module/Type Name Collision in C#:** F# types in `StayBehind.Core` sharing a name with a companion module (`Vec3`, `MapBounds`) expose their module to C# as `<Name>Module`; construct structs directly via `new Vec3(...)` and `new MapBounds(...)`.
- **No ambiguous reflection overloads:** Avoid overloading public C# methods tested via `Type.GetMethod(name, flags)` without parameter types, which throws `AmbiguousMatchException`.
- **Headless GDScript ↔ C# Interop:** GDScript `--script` tests cannot call C# autoload methods returning non-`Variant` DTO/F# types; drive UI/campaign flows via button `pressed` signals or `Variant`-returning methods.
- **Headless Godot .NET Execution:** Run `Godot_mono.app --headless --script` outside the sandbox (`HOME=/tmp/godot_home`) when C# scene scripts or `NavigationRegion3D` baking must execute, because sandboxed .NET initialization skips C# scripts.
- **POI Patrol Anchor IDs:** In POI `.tscn` chunks with both `BivouacPatrolSpawn` (`patrol-1..N`) and `SweepPatrolSpawn` anchors, give sweep spawns distinct `sweep-1..N` `AnchorId`s so `RaidLayoutPlanner.CountPatrolIds` does not rename campfire warmers (`patrol-1..3`).
