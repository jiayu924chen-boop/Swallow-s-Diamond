#!/usr/bin/env python3
"""Read-only Unity asset/configuration checks using Python's standard library.

Run from any directory: python Tools/verify_project.py
Optional migration proof: --baseline work/asset_migration_baseline.json
This checks serialized files and source contracts; Unity import/Play Mode still
need to be checked in the editor.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
from pathlib import Path
import re
import sys

GUID = re.compile(r"(?m)^guid: ([0-9a-f]{32})\s*$")
REFERENCE = re.compile(r"guid: ([0-9a-f]{32})")
SERIALIZED = {".prefab", ".unity", ".asset", ".anim", ".controller", ".mat", ".overridecontroller"}
BUILTIN_GUIDS = {"0000000000000000e000000000000000", "0000000000000000f000000000000000", "0" * 32}
# Stable MonoScript GUIDs supplied by the declared com.unity.ugui package.
# These are package references, not missing scripts owned by this project.
UGUI_GUIDS = {
    "0cd44c1031e13a943bb63640046fad76": "CanvasScaler",
    "30649d3a9faa99c48a7b1166b86bf2a0": "VerticalLayoutGroup",
    "306cc8c2b49d7114eaa3623786fc2126": "ContentSizeFitter",
    "4e29b1a8efbd4b44bb3f3716e73f07ff": "Button",
    "4f231c4fb786f3946a6b90b886c48677": "StandaloneInputModule",
    "59f8146938fff824cb5fd77236b75775": "HorizontalLayoutGroup",
    "5f7201a12d95ffc409449d95f23cf332": "Text",
    "76c392e42b5098c458856cdf6ecaaaa1": "EventSystem",
    "dc42784cf147c0c48a680349fa168899": "Mask",
    "fe87c0e1cc204ed48ad3b37840f39efc": "Image",
}
RESOURCE_FIELDS = {
    "sceneBackground", "boardBackground", "boardCell", "carpet", "target",
    "backIcon", "restartIcon", "backgroundImage", "image", "animationFrames",
    "animationFolder", "triggerAnimationFolders", "logoResource",
    "startButtonResource", "transitionImageResource",
}
COMPONENT_DECL = re.compile(
    r"\b(?:public|internal)\s+(?:(?:sealed|abstract|partial)\s+)*class\s+"
    r"(?P<name>\w+)\s*:\s*(?P<base>MonoBehaviour|ScriptableObject|Graphic)\b"
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--json", type=Path, dest="report_path")
    args = parser.parse_args()
    root = args.root.resolve()
    assets = root / "Assets"
    errors: list[str] = []
    warnings: list[str] = []
    counts: collections.Counter[str] = collections.Counter()

    def relative(path: Path) -> str:
        return path.relative_to(root).as_posix()

    def fail(message: str) -> None:
        errors.append(message)

    def read(path: Path) -> str:
        return path.read_text(encoding="utf-8-sig")

    def load_json(path: Path):
        def unique_pairs(pairs):
            result = {}
            for key, value in pairs:
                if key in result:
                    fail(f"{relative(path)}: duplicate JSON field {key!r}")
                result[key] = value
            return result
        try:
            return json.loads(read(path), object_pairs_hook=unique_pairs)
        except (ValueError, UnicodeError) as exc:
            fail(f"{relative(path)}: invalid JSON: {exc}")
            return None

    if not assets.is_dir():
        parser.error(f"Unity Assets directory does not exist: {assets}")

    paths = sorted(assets.rglob("*"))
    guid_to_paths: dict[str, list[Path]] = collections.defaultdict(list)
    for path in paths:
        if path.is_file() and path.suffix == ".meta":
            match = GUID.search(read(path))
            if not match:
                fail(f"{relative(path)}: missing or invalid GUID")
                continue
            guid_to_paths[match.group(1)].append(Path(str(path)[:-5]))
            if not Path(str(path)[:-5]).exists():
                fail(f"{relative(path)}: orphan .meta has no matching asset/directory")
        elif not path.name.startswith(".") and not Path(str(path) + ".meta").exists():
            fail(f"{relative(path)}: missing .meta; import in Unity or add a stable GUID")
    for guid, matches in guid_to_paths.items():
        if len(matches) != 1:
            fail(f"Duplicate GUID {guid}: {', '.join(relative(p) for p in matches)}")
    counts["asset_guids"] = len(guid_to_paths)

    package_guids = set()
    for directory in (root / "Packages", root / "Library" / "PackageCache"):
        if directory.exists():
            for meta in directory.rglob("*.meta"):
                try:
                    match = GUID.search(read(meta))
                    if match:
                        package_guids.add(match.group(1))
                except (OSError, UnicodeError):
                    continue
    manifest_path = root / "Packages" / "manifest.json"
    manifest = load_json(manifest_path) if manifest_path.exists() else {}
    ugui_declared = "com.unity.ugui" in (manifest or {}).get("dependencies", {})
    reference_sites: dict[str, set[str]] = collections.defaultdict(set)
    for path in paths:
        if path.suffix in SERIALIZED and path.is_file():
            counts["serialized_files"] += 1
            for guid in REFERENCE.findall(read(path)):
                reference_sites[guid].add(relative(path))
    for guid, sites in sorted(reference_sites.items()):
        if guid in guid_to_paths:
            counts["resolved_project_reference_guids"] += 1
        elif guid in BUILTIN_GUIDS:
            counts["builtin_reference_guids"] += 1
        elif guid in package_guids or (ugui_declared and guid in UGUI_GUIDS):
            counts["package_reference_guids"] += 1
        else:
            fail(f"Unresolved GUID {guid}: {', '.join(sorted(sites))}")

    resource_keys: dict[str, list[Path]] = collections.defaultdict(list)
    for path in paths:
        if "Resources" in path.parts and path.suffix != ".meta":
            index = path.parts.index("Resources")
            key = Path(*path.parts[index + 1:]).as_posix()
            if path.is_file():
                key = str(Path(key).with_suffix("")).replace("\\", "/")
            resource_keys[key].append(path)
    for key, matches in resource_keys.items():
        if len(matches) > 1:
            fail(f"Duplicate Resources key {key!r}: {', '.join(relative(p) for p in matches)}")

    def check_resource(value: str, location: str, prefix: bool = False) -> None:
        if not value:
            return
        key = value.replace("\\", "/").rstrip("/")
        if Path(key).suffix:
            key = str(Path(key).with_suffix("")).replace("\\", "/")
        valid = key in resource_keys or (prefix and any(k.startswith(key) for k in resource_keys))
        counts["resource_paths_checked"] += 1
        if not valid:
            fail(f"{location}: Resources path {value!r} does not exist")

    configs: dict[str, object] = {}
    for path in sorted((assets / "StreamingAssets").rglob("*.json")):
        data = load_json(path)
        configs[relative(path)] = data
        counts["streaming_json_files"] += 1

        def walk(node, address=""):
            if isinstance(node, dict):
                for key, value in node.items():
                    location = f"{relative(path)}:{address}.{key}"
                    if key in RESOURCE_FIELDS:
                        values = value if isinstance(value, list) else [value]
                        for entry in values:
                            if isinstance(entry, str):
                                check_resource(entry, location)
                    if key == "videoPath" and isinstance(value, str) and value:
                        if not (assets / "StreamingAssets" / value).is_file():
                            fail(f"{location}: StreamingAssets video does not exist: {value}")
                    walk(value, f"{address}.{key}")
            elif isinstance(node, list):
                for index, value in enumerate(node):
                    walk(value, f"{address}[{index}]")
        walk(data)

    menu = configs.get("Assets/StreamingAssets/Menu/menu_config.json")
    if isinstance(menu, dict):
        for index, decoration in enumerate(menu.get("decorations", [])):
            if not isinstance(decoration, dict):
                fail(f"Menu decoration {index}: expected an object")
                continue
            for sequence in decoration.get("triggerSequences") or []:
                frames = sequence.get("frames") if isinstance(sequence, dict) else None
                if not isinstance(frames, list) or not frames:
                    fail(f"Menu decoration {index}: expected a nonempty frame sequence")
                    continue
                for frame in frames:
                    if (not isinstance(frame, dict) or not isinstance(frame.get("image"), str)
                            or not frame["image"] or type(frame.get("ticks")) is not int or frame["ticks"] < 1):
                        fail(f"Menu decoration {index}: each frame needs an image and positive tick count")
            for vector in ("position", "size", "shadowOffset", "shadowScale"):
                value = decoration.get(vector)
                if not isinstance(value, dict):
                    continue
                unexpected = set(value) - {"x", "y"}
                if unexpected:
                    fail(f"Menu decoration {index}.{vector}: misplaced fields {sorted(unexpected)}; vector fields only accept x/y")

    levels: dict[int, Path] = {}
    for path in sorted((assets / "Resources" / "Data" / "Levels").glob("*.json")):
        counts["levels"] += 1
        data = load_json(path)
        number = re.search(r"(\d+)$", path.stem)
        if number:
            value = int(number.group(1))
            if value in levels:
                fail(f"Duplicate level number {value}: {relative(path)}")
            levels[value] = path
        if isinstance(data, dict):
            level = data.get("level", data)
            if not isinstance(level, dict) or not isinstance(level.get("rows"), int) or not isinstance(level.get("cols"), int):
                fail(f"{relative(path)}: missing integer rows/cols")
    if not levels:
        fail("Resources/Data/Levels contains no numbered level JSON")
    if isinstance(menu, dict):
        for index, button in enumerate(menu.get("buttons", [])):
            for number in button.get("levels", []):
                if number not in levels:
                    fail(f"Menu chapter {index + 1}: configured level {number} is absent")

    art = configs.get("Assets/StreamingAssets/Art/game_art_config.json")
    if isinstance(menu, dict) and isinstance(art, dict):
        chapters = menu.get("buttons", [])
        seen_levels = set()
        for index, button in enumerate(chapters, 1):
            for number in button.get("levels", []):
                if number in seen_levels:
                    fail(f"Menu assigns level {number} more than once (chapter {index})")
                seen_levels.add(number)
        art_indices = []
        for chapter in art.get("chapters", []):
            index = chapter.get("chapterIndex")
            art_indices.append(index)
            if type(index) is not int or not 1 <= index <= len(chapters):
                fail(f"Invalid art chapterIndex: {index}")
            elif "levels" in chapter and chapter["levels"] != chapters[index - 1].get("levels"):
                fail(f"Art chapter {index}: levels must match the menu mapping")
        if sorted(x for x in art_indices if type(x) is int) != list(range(1, len(chapters) + 1)):
            fail("Expected one art mapping per menu chapter")

    # Check literal Resources calls and resource constants, including digit-frame prefixes.
    for path in sorted(assets.rglob("*.cs")):
        source = read(path)
        counts["scripts"] += 1
        for declaration in COMPONENT_DECL.finditer(source):
            name = declaration.group("name")
            if path.stem != name:
                fail(f"{relative(path)}: Unity component {name} must be declared in {name}.cs")
        checked = set()
        for match in re.finditer(r'Resources\.Load(?:All)?(?:<[^>]+>)?\s*\(\s*"([^"\n]+)"', source):
            value = match.group(1)
            prefix = source[match.end():].lstrip().startswith("+")
            if value not in checked:
                check_resource(value, relative(path), prefix)
                checked.add(value)
        for match in re.finditer(r'const\s+string\s+(\w+)\s*=\s*"([^"\n]+)"', source):
            name, value = match.groups()
            if ("ResourcePath" in name or "ResourceFolder" in name) and value not in checked:
                check_resource(value, f"{relative(path)}:{name}")
                checked.add(value)
        for match in re.finditer(r'"((?:Art/Sprites/|Prefabs/|Config/)[^"\n]+)"', source):
            value = match.group(1)
            if value not in checked:
                prefix = source[match.end():].lstrip().startswith("+")
                check_resource(value, relative(path), prefix)
                checked.add(value)

    audio_path = assets / "Resources" / "Config" / "AudioConfig.asset"
    if audio_path.exists():
        kinds = re.findall(r"(?m)^\s*- soundType: (\S+)\s*$", read(audio_path))
        for required in ("bgm", "UI", "move", "target", "win", "chapter", "start"):
            if kinds.count(required) != 1:
                fail(f"AudioConfig: required type {required!r} must have exactly one entry")
        for duplicate, count in collections.Counter(kinds).items():
            if count > 1:
                fail(f"AudioConfig: duplicate type {duplicate!r}")
    else:
        fail("Resources/Config/AudioConfig.asset is absent")

    build_settings = root / "ProjectSettings" / "EditorBuildSettings.asset"
    if build_settings.exists():
        for value in re.findall(r"(?m)^\s+path: (Assets/.+)$", read(build_settings)):
            counts["build_scenes"] += 1
            if not (root / value.strip()).is_file():
                fail(f"Build Settings scene is missing: {value}")

    if args.baseline:
        baseline_path = args.baseline if args.baseline.is_absolute() else root / args.baseline
        baseline = json.loads(read(baseline_path))
        baseline_guids = {v["guid"] for v in baseline.values() if v.get("guid")}
        # Retired duplicate GUIDs are accounted for only if the entire original
        # sequence still resolves to identical PNG bytes, tick for tick.
        retired_guids = set()
        for decoration in (menu or {}).get("decorations", []):
            for sequence in decoration.get("triggerSequences") or []:
                frames = sequence.get("frames") or []
                if not frames or errors:
                    continue
                folder = Path(frames[0]["image"]).parent.name
                old_dir = f"Assets/Resources/Menu/animation/{folder}"
                old_paths = [k for k in baseline if Path(k).parent.as_posix() == old_dir
                             and k.endswith(".png") and Path(k).stem.isdigit()]
                if not old_paths:
                    continue
                old_paths.sort(key=lambda k: int(Path(k).stem))
                actual = []
                for frame in frames:
                    png = resource_keys[frame["image"]][0]
                    actual.extend([hashlib.sha256(png.read_bytes()).hexdigest()] * frame["ticks"])
                if actual != [baseline[k]["sha256"] for k in old_paths]:
                    fail(f"{folder}: merged sequence differs from the baseline")
                    continue
                retired_guids.update(baseline[k + ".meta"]["guid"] for k in old_paths)
        counts["duplicate_frame_guids_retired"] = len(retired_guids - guid_to_paths.keys())
        for guid in sorted(baseline_guids - guid_to_paths.keys() - retired_guids):
            fail(f"Migration lost original GUID {guid}")
        counts["original_guids_preserved"] = len(baseline_guids & guid_to_paths.keys())
        # Level content is a gameplay contract; relocation must not change the bytes.
        for old_path, entry in baseline.items():
            if old_path.startswith("Assets/Resources/levels/") and old_path.endswith(".json"):
                destination = assets / "Resources" / "Data" / "Levels" / Path(old_path).name
                if not destination.exists() or hashlib.sha256(destination.read_bytes()).hexdigest() != entry["sha256"]:
                    fail(f"Migration changed/missed level contents: {old_path}")

    report = {"passed": not errors, "counts": dict(sorted(counts.items())), "errors": errors, "warnings": warnings}
    for error in errors:
        print(f"ERROR: {error}")
    for warning in warnings:
        print(f"WARNING: {warning}")
    print(
        f"Assets: {counts['asset_guids']} GUIDs; "
        f"references: {counts['resolved_project_reference_guids']} project, "
        f"{counts['package_reference_guids']} package, {counts['builtin_reference_guids']} built-in."
    )
    print(
        f"Content: {counts['resource_paths_checked']} resource paths, "
        f"{counts['streaming_json_files']} config JSONs, {counts['levels']} levels, "
        f"{counts['build_scenes']} scenes, {counts['scripts']} scripts."
    )
    if args.baseline:
        print(f"Migration: {counts['original_guids_preserved']} original GUIDs preserved; {counts['duplicate_frame_guids_retired']} duplicate frame GUIDs retired; level bytes checked.")
    print(f"{'PASS' if not errors else 'FAIL'}: {len(errors)} errors, {len(warnings)} warnings.")
    if args.report_path:
        destination = args.report_path if args.report_path.is_absolute() else root / args.report_path
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
