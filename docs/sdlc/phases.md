# Phases — Stay-Behind UK (Slice 2B)

Slice 2B starts with a vertical navigation/flat-seam spike and dynamic `MapBounds` tracer (Phase 01), wires `SiteManifest`, `Operation.fs` sub-modules, and woodland `BaseEntranceZone` extraction with enemy LOS/proximity compromise (Phase 02), converts `Farmstead` and `RoadsideRelay` into config-stitched POI routes while splitting oversized C# presenters/controllers (Phase 03), replaces `QRF = 0:00` teleport-scatter with spawned QRF combat waves (Phase 04), and finishes with suppression and grenades (Phase 05).

## Phase 01 — Navigation Stitching Spike & Chunk Tracer

**Goal:** Settle Godot 4.7 multi-chunk navigation (`NavigationLink3D` vs. runtime `BakeNavigationMesh`) across flat-collar chunk seams and wire `MapRecipe` → `RaidHost.tscn` → `RaidMapDefinition` with dynamic `MapBounds`.

**Works after this phase:** Boot a stitched two-chunk woodland route from a `MapRecipe`, pan the camera and render undistorted `~0.5m/cell` fog of war across multi-chunk `MapBounds` (with `SpatialSensorService.cs` and `FogOfWarRenderer.cs` split `< 750` lines), and pathfind across the seam.

**Not in this phase:** Woodland base extraction/exposure rules, `SiteManifest`, full POI chunks, QRF waves, suppression, or grenades.

**Depends on:** nothing

## Phase 02 — Woodland Base Extraction & Hideout Exposure

**Goal:** Split `Operation.fs` (`< 750` lines), introduce `SiteManifest` (keeping `RaidSiteKind` shims), and replace instant `BergenCache`/`RetreatMapEdge` extraction with physical woodland `BaseEntranceZone` extraction and enemy LOS/proximity `HideoutCompromise`.

**Works after this phase:** Preview site intel on `HideoutScreen` via `SiteManifest`, deploy from and extract only at the woodland `BaseEntranceZone` (living `Hp > 0` squadmates rally; field `0`-HP casualties KIA; unrecovered bergens forfeited), and spike compromise when spotted or pursued home.

**Not in this phase:** Stitched `Farmstead`/`RoadsideRelay` POI chunk conversions, spawned QRF waves, suppression, or grenades.

**Depends on:** Phase 01

## Phase 03 — Stitched Rural Routes

**Goal:** Split `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` (`< 750` lines) and convert `Farmstead` and `RoadsideRelay` into flat-collared POI chunks stitched from `WoodlandBase` via `MapRecipe` configs.

**Works after this phase:** Run full scavenging, cutaway building occlusion, runner escape, and comms-relay demolition operations across config-composed `WoodlandBase → Connector → POI` routes while keeping standalone Slice 1/2A fallback scenes green.

**Not in this phase:** Spawned QRF combat waves (retains existing QRF timer until Phase 04), suppression, or grenades.

**Depends on:** Phase 01, Phase 02

## Phase 04 — Spawned QRF Combat Waves

**Goal:** Split `ThreatAudioPresenter.cs` (`< 750` lines) and replace `QRF = 0:00` teleport-scatter with spawned Russian QRF combat waves entering at `QrfEntryAnchor`s and sweeping back toward the woodland withdrawal corridor.

**Works after this phase:** Trigger loud contact or relay rigging to start the QRF arrival countdown, fight or break contact against real rapid-reaction waves (plus follow-up escalation waves) across stitched chunks, and extract physically at `BaseEntranceZone`.

**Not in this phase:** Firefight suppression mechanics or thrown grenades.

**Depends on:** Phase 01, Phase 02, Phase 03

## Phase 05 — Suppression & Grenades

**Goal:** Split `AmbienceAndUiAudioPresenter.cs` (`< 750` lines), add pure-F# `Suppression.fs` and `Grenades.fs`, and widen `PlayerCommandKind` (`14 → 15` for `ThrowGrenade`) with HUD, VFX, and audio cues.

**Works after this phase:** Pin enemies (and suffer suppression under heavy fire/blasts), throw finite fuse-timed grenades to break contact or clear cover, and play the complete Slice 2B operation end-to-end.

**Not in this phase:** Slice 3 regional OS map/cells/caches/national war, Slice 4 grey-man towns/psych profiles, 3D walkable hideouts, enemy drones, EW jammers, night/thermals, or disk saves.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 04
