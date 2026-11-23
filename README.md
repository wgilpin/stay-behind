# Stay-Behind UK

Real-time tactical stealth/raid game built with **Godot 4.7 (.NET / Mono)**, a Godot-free **F# simulation core** (`src/StayBehind.Core`), and a **C# presentation/scene layer** (`src/StayBehind`).

---

## Prerequisites

- **.NET 10 SDK** (pinned in [global.json](global.json); on macOS invoke `/usr/local/share/dotnet/dotnet`)
- **Godot 4.7 Mono** (`/Applications/Godot_mono.app/Contents/MacOS/Godot`)
- **Python 3** (standard library only — used for [scripts/fetch_assets.py](scripts/fetch_assets.py))

---

## Build, Test & Run

```sh
# Build the full solution (F# core, Godot C# project, and xUnit suite)
/usr/local/share/dotnet/dotnet build StayBehind.sln

# Run the xUnit test suite
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build

# Launch the desktop game
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind
```

---

## Fetching & Baking CC0 Photogrammetry Assets

Pre-baked, game-ready `.res` meshes (`src/StayBehind/Assets/models_optimized/`) and 2K PBR textures (`src/StayBehind/Assets/textures/`, `src/StayBehind/Assets/models/*/textures/`) are committed in the repository so the game runs out of the box.

Raw Poly Haven `.bin` geometry buffers (`src/StayBehind/Assets/models/*/*.bin`, ~1.45 GB) are git-ignored. Whenever you want to fetch fresh assets, add new Poly Haven slugs, or re-bake the optimized meshes:

1. **Fetch CC0 textures and glTF models** (idempotent, verifies MD5 checksums, and automatically enforces `compress/mode=2` VRAM compression + `mipmaps/generate=true` on 3D PBR `.import` files):
   ```sh
   python3 scripts/fetch_assets.py
   ```
   Optional flag: `--assets-dir <path>` to target an alternate Godot `Assets` directory.

2. **Import textures and glTF scenes in Godot:**
   ```sh
   /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --import
   ```
   *(If new textures were imported for the first time, re-run `python3 scripts/fetch_assets.py` followed by `--import` once more so their newly created `.import` files get VRAM compression and mipmaps applied.)*

3. **Bake optimized runtime `.res` meshes** (QEM decimation for rocks/trunks, connected-component foliage subsampling with centroid scaling for trees/shrubs/clutter, writing compressed `ArrayMesh` resources to `src/StayBehind/Assets/models_optimized/`):
   ```sh
   /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind -- --bake-optimized-models
   ```

---

## Performance Telemetry

Run a windowed telemetry pass on the active Parish raid scene (`RaidHost.tscn`, locked to `3440×1440`, VSync disabled, 180-frame warmup + 60-frame sample window):

```sh
# Single baseline pass
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind -- --perf-probe

# Full sequential GPU A/B ablation pass
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind -- --perf-ablation
```

---

## Architecture & Conventions

See [CONTEXT.md](CONTEXT.md) and [AGENTS.md](AGENTS.md) for codebase invariants, F#/C# interop rules, and headless Godot verification notes.
