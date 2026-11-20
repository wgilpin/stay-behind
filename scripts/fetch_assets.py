#!/usr/bin/env python3
"""Idempotent Poly Haven CC0 photogrammetry asset fetcher for Stay-Behind.

Downloads 2K PNG PBR maps (Diffuse, nor_gl, Rough, and Displacement where
requested) for woodland floor, rural road, dry-stone wall, and mossy earth bank
surfaces into src/StayBehind/Assets/textures/, and 2K glTF botanical tree,
shrub, and rock models (including all dependent .bin and texture files in
`include`) into src/StayBehind/Assets/models/{slug}/.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path
from typing import Any

API_BASE = "https://api.polyhaven.com"
USER_AGENT = "StayBehindGame/1.0"
REQUEST_TIMEOUT_SEC = 60

# Preferred CC0 slugs (verified against live GET /assets?t=textures and /assets?t=models).
DEFAULT_TEXTURE_MAPS = ("Diffuse", "nor_gl", "Rough")
HEIGHT_TEXTURE_MAPS = ("Diffuse", "nor_gl", "Rough", "Displacement")

TEXTURE_SPECS: list[dict[str, Any]] = [
    {
        "role": "woodland_floor",
        "candidates": ["leafy_grass", "forest_floor", "forest_leaves_04", "brown_mud_leaves_01"],
        "maps": DEFAULT_TEXTURE_MAPS,
    },
    {
        "role": "rural_road",
        "candidates": ["worn_asphalt", "asphalt_02", "cobblestone_floor_05"],
        "maps": DEFAULT_TEXTURE_MAPS,
    },
    {
        "role": "dry_stone_wall",
        "candidates": ["stacked_stone_wall", "old_stone_wall_02", "mossy_stone_wall"],
        "maps": HEIGHT_TEXTURE_MAPS,
    },
    {
        "role": "mossy_earth",
        "candidates": ["forest_floor", "brown_mud_leaves_01", "leafy_grass"],
        "maps": HEIGHT_TEXTURE_MAPS,
    },
]

MODEL_SPECS: list[dict[str, Any]] = [
    {
        "role": "conifer_fir",
        "candidates": ["fir_tree_01"],
    },
    {
        "role": "conifer_pine",
        "candidates": ["pine_tree_01", "fir_sapling_medium"],
    },
    {
        "role": "deciduous_tree",
        "candidates": ["tree_small_02", "island_tree_01", "jacaranda_tree"],
    },
    {
        "role": "wall_rock_primary",
        "candidates": ["boulder_01", "rock_07", "rock_09"],
    },
    {
        "role": "wall_rock_secondary",
        "candidates": ["rock_07", "rock_09", "coast_rocks_01"],
    },
    {
        "role": "hedge_shrub_1",
        "candidates": ["shrub_04", "shrub_01"],
    },
    {
        "role": "hedge_shrub_2",
        "candidates": ["shrub_02", "shrub_04"],
    },
    {
        "role": "hedge_shrub_3",
        "candidates": ["shrub_03", "shrub_04"],
    },
    {
        "role": "clutter_grass",
        "candidates": ["grass_medium_01", "grass_medium_02"],
    },
    {
        "role": "clutter_fern",
        "candidates": ["fern_02"],
    },
    {
        "role": "clutter_nettle",
        "candidates": ["nettle_plant"],
    },
    {
        "role": "clutter_weed",
        "candidates": ["weed_plant_02"],
    },
]


def fetch_json(url: str) -> dict[str, Any]:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=REQUEST_TIMEOUT_SEC) as resp:
        return json.loads(resp.read().decode("utf-8"))


def compute_md5(path: Path) -> str:
    h = hashlib.md5()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def safe_join(base_dir: Path, rel_path: str) -> Path:
    """Safely join a relative path from API metadata inside base_dir."""
    norm = Path(rel_path)
    if norm.is_absolute() or ".." in norm.parts:
        raise ValueError(f"Unsafe relative path in Poly Haven include metadata: {rel_path!r}")
    target = (base_dir / norm).resolve()
    base_resolved = base_dir.resolve()
    if target != base_resolved and base_resolved not in target.parents:
        raise ValueError(f"Path escapes target directory: {rel_path!r}")
    return target


def download_file(url: str, dest: Path, expected_md5: str | None = None) -> str:
    """Download url to dest idempotently. Returns 'skipped' or 'downloaded'."""
    if dest.exists() and dest.stat().st_size > 0:
        if expected_md5 is None or compute_md5(dest) == expected_md5:
            return "skipped"

    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp_path = dest.with_suffix(dest.suffix + ".part")
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    try:
        with urllib.request.urlopen(req, timeout=REQUEST_TIMEOUT_SEC) as resp, tmp_path.open("wb") as out:
            while True:
                chunk = resp.read(1024 * 256)
                if not chunk:
                    break
                out.write(chunk)
        if expected_md5 is not None:
            actual_md5 = compute_md5(tmp_path)
            if actual_md5 != expected_md5:
                raise RuntimeError(
                    f"MD5 mismatch for {url}: expected {expected_md5}, got {actual_md5}"
                )
        os.replace(tmp_path, dest)
    except Exception:
        if tmp_path.exists():
            tmp_path.unlink(missing_ok=True)
        raise
    return "downloaded"


def select_texture_slug(
    catalog: dict[str, Any], candidates: list[str], required_maps: tuple[str, ...]
) -> tuple[str, dict[str, Any]]:
    for slug in candidates:
        if slug not in catalog:
            continue
        files = fetch_json(f"{API_BASE}/files/{slug}")
        if all(
            isinstance(files.get(map_key, {}).get("2k", {}).get("png"), dict)
            and "url" in files[map_key]["2k"]["png"]
            for map_key in required_maps
        ):
            return slug, files
    raise RuntimeError(f"No candidate texture had 2k PNG {required_maps}: {candidates}")


def select_model_slug(
    catalog: dict[str, Any], candidates: list[str]
) -> tuple[str, dict[str, Any]]:
    for slug in candidates:
        if slug not in catalog:
            continue
        files = fetch_json(f"{API_BASE}/files/{slug}")
        gltf_2k = files.get("gltf", {}).get("2k", {}).get("gltf")
        if isinstance(gltf_2k, dict) and "url" in gltf_2k:
            return slug, files
    raise RuntimeError(f"No candidate model had 2k glTF payload: {candidates}")


def sync_textures(
    textures_catalog: dict[str, Any], textures_dir: Path
) -> tuple[int, int, dict[str, dict[str, str]]]:
    downloaded = 0
    skipped = 0
    manifest: dict[str, dict[str, str]] = {}

    for spec in TEXTURE_SPECS:
        role = spec["role"]
        required_maps: tuple[str, ...] = tuple(spec.get("maps", DEFAULT_TEXTURE_MAPS))
        slug, files = select_texture_slug(textures_catalog, spec["candidates"], required_maps)
        print(f"[texture:{role}] selected slug '{slug}'")
        role_entry: dict[str, str] = {"slug": slug}

        for map_key in required_maps:
            entry = files[map_key]["2k"]["png"]
            url = entry["url"]
            md5 = entry.get("md5")
            filename = Path(urllib.parse.urlparse(url).path).name
            dest = safe_join(textures_dir, filename)
            status = download_file(url, dest, md5)
            if status == "downloaded":
                downloaded += 1
            else:
                skipped += 1
            print(f"  {status:10s} {dest.relative_to(textures_dir.parent.parent)}")
            role_entry[map_key] = filename

        manifest[role] = role_entry

    return downloaded, skipped, manifest


def sync_models(
    models_catalog: dict[str, Any], models_dir: Path
) -> tuple[int, int, dict[str, dict[str, Any]]]:
    downloaded = 0
    skipped = 0
    manifest: dict[str, dict[str, Any]] = {}

    for spec in MODEL_SPECS:
        role = spec["role"]
        slug, files = select_model_slug(models_catalog, spec["candidates"])
        print(f"[model:{role}] selected slug '{slug}'")

        gltf_entry = files["gltf"]["2k"]["gltf"]
        primary_url = gltf_entry["url"]
        primary_md5 = gltf_entry.get("md5")
        primary_name = Path(urllib.parse.urlparse(primary_url).path).name

        slug_dir = safe_join(models_dir, slug)
        primary_dest = safe_join(slug_dir, primary_name)
        status = download_file(primary_url, primary_dest, primary_md5)
        if status == "downloaded":
            downloaded += 1
        else:
            skipped += 1
        print(f"  {status:10s} {primary_dest.relative_to(models_dir.parent.parent)}")

        includes = gltf_entry.get("include") or {}
        include_files: list[str] = []
        for rel_path, meta in sorted(includes.items()):
            inc_url = meta["url"]
            inc_md5 = meta.get("md5")
            inc_dest = safe_join(slug_dir, rel_path)
            inc_status = download_file(inc_url, inc_dest, inc_md5)
            if inc_status == "downloaded":
                downloaded += 1
            else:
                skipped += 1
            print(f"  {inc_status:10s} {inc_dest.relative_to(models_dir.parent.parent)}")
            include_files.append(rel_path)

        manifest[role] = {
            "slug": slug,
            "gltf": f"{slug}/{primary_name}",
            "include_count": len(include_files),
        }

    return downloaded, skipped, manifest


def enforce_vram_mipmaps_on_imports(assets_dir: Path) -> int:
    """Enforce VRAM compression (compress/mode=2) and mipmaps on 3D PBR texture .import files."""
    updated = 0
    search_roots = [assets_dir / "textures", assets_dir / "models"]
    for root in search_roots:
        if not root.exists():
            continue
        for imp_path in sorted(root.rglob("*.import")):
            name = imp_path.name.lower()
            if not any(name.endswith(ext) for ext in (".png.import", ".jpg.import", ".jpeg.import", ".webp.import")):
                continue
            text = imp_path.read_text(encoding="utf-8")
            new_text = text.replace("compress/mode=0", "compress/mode=2").replace(
                "mipmaps/generate=false", "mipmaps/generate=true"
            )
            if new_text != text:
                imp_path.write_text(new_text, encoding="utf-8")
                updated += 1
    return updated


def main() -> int:
    repo_root = Path(__file__).resolve().parent.parent
    default_assets_dir = repo_root / "src" / "StayBehind" / "Assets"

    parser = argparse.ArgumentParser(description="Fetch CC0 Poly Haven textures and 3D tree models.")
    parser.add_argument(
        "--assets-dir",
        type=Path,
        default=default_assets_dir,
        help=f"Target Godot Assets directory (default: {default_assets_dir})",
    )
    args = parser.parse_args()

    assets_dir: Path = args.assets_dir.resolve()
    textures_dir = assets_dir / "textures"
    models_dir = assets_dir / "models"

    print(f"Querying Poly Haven catalog ({API_BASE}) with User-Agent '{USER_AGENT}'...")
    textures_catalog = fetch_json(f"{API_BASE}/assets?t=textures")
    models_catalog = fetch_json(f"{API_BASE}/assets?t=models")
    print(f"Catalog loaded: {len(textures_catalog)} textures, {len(models_catalog)} models.")

    tex_dl, tex_skip, tex_manifest = sync_textures(textures_catalog, textures_dir)
    mod_dl, mod_skip, mod_manifest = sync_models(models_catalog, models_dir)
    imp_updated = enforce_vram_mipmaps_on_imports(assets_dir)

    print(
        f"\nDone. Downloaded: {tex_dl + mod_dl} file(s), Skipped (up-to-date): {tex_skip + mod_skip} file(s), "
        f"Enforced VRAM+mipmaps on {imp_updated} .import file(s)."
    )
    print("Textures:", json.dumps(tex_manifest, indent=2))
    print("Models:", json.dumps(mod_manifest, indent=2))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except urllib.error.URLError as exc:
        print(f"Network error contacting Poly Haven API: {exc}", file=sys.stderr)
        sys.exit(1)
