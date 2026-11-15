# Test plan — Phase 07 Shaders and Atmosphere

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ShadersAtmosphereTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07` and `ShadersAtmosphereTests.FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. At mission start in the southern sunken lane, confirm the squad's surrounding lane/pasture within `EffectiveSightRange` (`28m` in `Clear`, occluded behind building/wall `Obstacles`) renders at full terrain brightness while the northern farmstead sits visibly darkened under the unexplored fog-of-war shader and unspotted patrols remain hidden. 3. Select `soldier-1`, order a move up onto the pasture or launch the quadcopter (`Q`) north toward the farmstead, then retreat/ground the observer; confirm newly scouted terrain lights up dynamically under the observer/drone `ReconRadius` and settles into an intermediate explored-shroud brightness (lighter than unexplored, darker than active LOS) once unseen again. | manual |
| DC-3 | `ShadersAtmosphereTests.FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind` in `WEATHER: CLEAR | LOS: 28m` and confirm crisp overcast UK daylight with zero active precipitation particles. 2. Press `V` to switch to `WEATHER: RAIN | LOS: 21m`; confirm darkened slate sky/lighting, damp atmospheric haze, wind-angled `RainParticles` streaks across the viewport as you pan the isometric camera (`WASD`), and narrowed `21m` fog-of-war vision. 3. Press `V` to switch to `WEATHER: FOG | LOS: 14m`; confirm dense UK `WorldEnvironment` fog, low-lying drifting `FogParticles` mist billboards, and `14m` fog-of-war sight radius. 4. Press `V` to switch to `WEATHER: SNOW | LOS: 22.4m`; confirm cold pale wintry lighting and drifting `SnowParticles` flakes, then press `V` once more to return cleanly to `Clear`. | manual |
| DC-5 | `ShadersAtmosphereTests.TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, select `soldier-1`, and press `Q` to launch and pilot the quadcopter; confirm `DroneFeedPanel` appears in the right-middle HUD slot (`1280x720`) with zero overlap against `TopLeft`, `TopCenter`, `TopRight`, `BottomLeft`, and `BottomRight`, passes left/right world clicks straight through (`mouse_filter = 2`), and renders a live overhead `SubViewport` camera feed tracking `DroneActor`. 2. Fly the drone from near `soldier-1` out toward `MaxRange` (`28m`), move `soldier-1` so the drone enters `HoverLocked` while `Battery` drains, and press `V` through `Clear -> Rain -> Fog -> Snow -> Clear` (re-launching in `Snow`); confirm scanline/noise static on `DroneFeedPanel` visibly intensifies with horizontal range, low battery, and `Snow` interference, and confirm grounding (`G`, `0%` battery, or `Rain`/`Fog`) cleanly hides/deactivates the airborne feed. 3. Complete a full Slice 1 tactical run — cache bergens (`B`), scout by drone (`Q`), rout >50% of the Russian patrol under UK weather and fog-of-war shaders, and extract (`E`) to `MISSION COMPLETE — EXTRACTED`. | manual |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Headless automated tests in `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs` inspect the repository files directly (`src/StayBehind.Core/*.fs` SHA-256 baseline digests, compiled `StayBehind.Core` assembly references, `.gdshader` source and uniform declarations plus `ShaderMaterial` `.tres` bindings under `src/StayBehind/Shaders/`, C# presentation scripts `FogOfWarRenderer.cs`, `WeatherAtmosphereController.cs`, and `DroneFeedPresenter.cs`, and `.tscn` node hierarchy, `GPUParticles3D` / `WorldEnvironment` / `SubViewport` setup, `mouse_filter = 2` HUD click-through, `1280x720` panel bounds, and untouched `NavigationMesh_farmstead` in `FarmsteadSlice1.tscn` and `TacticalHud.tscn`) without launching Godot.
