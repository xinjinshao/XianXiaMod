"""Run registered integration checks in an isolated generated world or copied save."""
import argparse
import re
import hashlib
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import time
import uuid
from verify_saved_world_audit import PATH_STRUCTURES, STRUCTURES, verify_all_structures, verify_objects


FATAL_MARKERS = ("Load failed!  No backup found.", "Main engine crash")
SERVER_READY_MARKERS = ("Server started", "服务器已启动")
ENDGAME_ROUTES = ("RebuildHeaven", "SeverHeaven", "AcceptStarAbyss")
TOWN_RESIDENTS = ("HerbSectApprentice", "WanderingArtificer", "TribulationObserver",
                  "ArchiveScrollSpirit", "FallenHeavenMessenger")


def validate_world_archive_pairs(directory, names):
    for name in names:
        archive = directory / name
        if any(not path.is_file() or path.stat().st_size == 0
               for path in (archive.with_suffix(".wld"), archive.with_suffix(".twld"))):
            raise RuntimeError(f"Missing world archive pair for {name}: {archive}")


def garden_player_hashes(world):
    hashes = {}
    for suffix in (".plr", ".tplr"):
        path = world.with_suffix(suffix)
        if not path.is_file() or not path.stat().st_size:
            raise RuntimeError(f"Missing garden character file: {path}")
        hashes[suffix] = hashlib.sha256(path.read_bytes()).hexdigest()
    return hashes


def load_garden_manifest(world):
    manifest = json.loads(world.with_suffix(".gardens.json").read_text(encoding="utf-8"))
    if isinstance(manifest, list):  # World-only archives from round 1941.
        return manifest, {}
    hashes = garden_player_hashes(world)
    if manifest.get("player") != hashes:
        raise RuntimeError("Garden character files do not match the saved brewing run")
    return manifest["positions"], hashes


def validate_garden_archive(result, mode):
    entries = [s for s in result["checks"] if s.startswith("garden archive inventory ")]
    positions = []
    for i, entry in enumerate(entries):
        status = "empty" if mode == "verify" and i == 0 else "stocked"
        match = re.fullmatch(rf"garden archive inventory (\d+),(\d+) {status}", entry)
        if not match:
            raise RuntimeError(f"Unexpected garden inventory: {entry}")
        positions.append(tuple(map(int, match.groups())))
    if not positions or positions != sorted(set(positions)):
        raise RuntimeError("Missing or duplicate garden archive coordinates")
    return positions


def log_tail(path, limit=65536):
    """Read bounded current-run output without loading an ever-growing log."""
    if not path.exists():
        return ""
    with path.open("rb") as stream:
        stream.seek(0, 2)
        stream.seek(max(0, stream.tell() - limit))
        return stream.read(limit).decode("utf-8", errors="replace")


def validate_report(result, report):
    if not isinstance(result, dict) or type(result.get("schema")) is not int or result["schema"] != 1:
        raise RuntimeError(f"Invalid summon report schema; inspect {report}")
    if result.get("passed") is not True:
        raise RuntimeError(f"Summon audit failed: {result.get('error')}; report: {report}")
    checks = result.get("checks")
    if not isinstance(checks, list) or not checks or any(not isinstance(check, str) or not check.strip() for check in checks):
        raise RuntimeError(f"Missing or invalid summon check evidence; inspect {report}")
    if not isinstance(result.get("limitations"), str) or not result["limitations"].strip():
        raise RuntimeError(f"Missing summon evidence limitations; inspect {report}")
    return result


def wait_for_report(process, report, output, timeout, *, world_report=None, required_saves=()):
    deadline = time.monotonic() + timeout
    while True:
        exit_code = process.poll()
        tail = log_tail(output)
        marker = next((marker for marker in FATAL_MARKERS if marker in tail), None)
        if marker:
            raise RuntimeError(f"Server failed before audit acceptance ({marker}); inspect {output}")
        incomplete = False
        if (report.exists() and (world_report is None or world_report.exists())
                and all(path.is_file() and path.stat().st_size > 0 for path in required_saves)):
            try:
                result = json.loads(report.read_text(encoding="utf-8"))
            except (json.JSONDecodeError, UnicodeDecodeError):
                incomplete = True
            else:
                return validate_report(result, report)
        if exit_code is not None:
            raise RuntimeError(f"Server exited with code {exit_code} without a complete summon report; inspect {output}")
        if time.monotonic() >= deadline:
            state = ("incomplete JSON" if incomplete else "no report" if not report.exists()
                     else "missing generated world report or save files")
            raise RuntimeError(f"Timed out waiting for summon audit ({state}); inspect {output}")
        time.sleep(0.25)


def extra_mods(entries):
    result = {}
    seen = {"xianxia"}
    for entry in entries:
        name, separator, filename = entry.partition("=")
        if not separator or not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", name):
            raise ValueError("Extra mod must be NAME=PATH with an internal alphanumeric/underscore mod name")
        if name.casefold() in seen or re.fullmatch(r"CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9]", name, re.I):
            raise ValueError("Duplicate, primary or reserved extra mod name: " + name)
        package = Path(filename).resolve(strict=True)
        if not package.is_file() or package.suffix.lower() != ".tmod":
            raise ValueError("Extra mod package must be a .tmod file")
        seen.add(name.casefold())
        result[name] = package
    return result


def validate_scope(result, scope, *, expect_calamity=False, expect_boss_checklist=False, soft_hooks_enabled=True):
    if result.get("scope") != scope:
        raise RuntimeError(f"Audit scope mismatch: requested {scope}, received {result.get('scope')}")

    version = result.get("calamityVersion")
    if "calamityVersion" not in result or (
        expect_calamity and (not isinstance(version, str) or not version.strip())
    ) or (not expect_calamity and version is not None):
        expected = "Calamity loaded" if expect_calamity else "Calamity absent"
        raise RuntimeError(f"Audit environment mismatch for {scope}: expected {expected}, received {version!r}")


    checklist_version = result.get("bossChecklistVersion")
    registrations = result.get("bossChecklistRegistrations")
    expected_registrations = 12 if expect_boss_checklist and soft_hooks_enabled else 0
    valid_version = (isinstance(checklist_version, str) and bool(checklist_version.strip())
                     if expect_boss_checklist else checklist_version is None)
    if ("bossChecklistVersion" not in result or not valid_version
            or type(registrations) is not int or registrations != expected_registrations):
        raise RuntimeError(
            f"Boss Checklist environment mismatch for {scope}: expected {expected_registrations} registrations, "
            f"received version {checklist_version!r} and {registrations!r} registrations"
        )

    if scope == "fishing":
        checks = result.get("checks", ())
        required = {
            "native fishing crate audit restores player rewards randomness and world progression",
            "native crate inventory audit restores player cursor click and recipe state",
        }
        if not required.issubset(checks):
            raise RuntimeError("Fishing audit report is missing crate catch or inventory completion evidence")
        hive = result.get("specialWorldFlags", {}).get("NotTheBeesWorld")
        if type(hive) is not bool:
            raise RuntimeError("Fishing audit report is missing the world honey flag")
        families = ("SpiritVein", "Greenwood", "Furnace", "StarAbyss", "Thunder", "Sect", "Heaven", "Moonbone")
        liquids = ("water", "honey") if hive else ("water",)
        summary = []
        for family in families:
            for profile in ("neutral", "happy", "discount", "unhappy"):
                prefix = f"native fishing economy {family}FishingCrate {profile} "
                rows = [check.removeprefix(prefix) for check in checks if check.startswith(prefix)]
                if len(rows) != 1:
                    raise RuntimeError(f"Fishing audit report lacks one sale result for {family} crate at {profile} prices")
                sale = re.fullmatch(r"sealed=(\d+) opened=(\d+) range=(\d+)-(\d+)", rows[0])
                if sale is None:
                    raise RuntimeError(f"Invalid fishing sale result for {family} crate at {profile} prices")
                sealed, opened, low, high = map(int, sale.groups())
                if not 0 < sealed < low <= opened <= high:
                    raise RuntimeError(f"Inconsistent fishing sale result for {family} crate at {profile} prices")
                if profile == "neutral":
                    summary.append(f"{family} resale: sealed {sealed}, opened {opened}, range {low}-{high} copper")
            for liquid in liquids:
                attempts, eligible, converted = validate_fishing_sample(checks, family, liquid)
                summary.append(f"{family} {liquid}: {converted}/{eligible} eligible rolls replaced "
                               f"({converted / eligible:.1%}); {attempts} engine checks")
                if family == "SpiritVein" and liquid == "honey":
                    # The starter path opens as many crates as the fished incense needs.
                    if "native honey angler funds the entire incense from landed crates" not in checks:
                        raise RuntimeError("Fishing audit report lacks the fished honey incense ingredients")
                    continue
                prefix = f"native landed {family}FishingCrate in {liquid} opens once "
                if sum(check.startswith(prefix) for check in checks) != 1:
                    raise RuntimeError(f"Fishing audit report lacks one landed and opened {family} crate in {liquid}")
        return summary


def validate_fishing_sample(checks, family, liquid):
    prefix = f"native pond sample {family}FishingCrate honey={liquid == 'honey'} "
    rows = [check.removeprefix(prefix) for check in checks if check.startswith(prefix)]
    pattern = (r"checks=(\d+) calls=(\d+) honeyFlags=(\d+) eligible=(\d+) converted=(\d+)"
               r"(?: ordinaryConverted=(\d+))? unexpected=(\d+)")
    sample = re.fullmatch(pattern, rows[0]) if len(rows) == 1 else None
    if sample is None:
        raise RuntimeError(f"Fishing audit report lacks one pond sample for {family} in {liquid}")
    attempts, calls, honey_flags, eligible, converted, ordinary, unexpected = (
        int(group) if group is not None else 0 for group in sample.groups()
    )
    # Fixed-seed integration samples catch large changes, while source tests pin the exact half-roll.
    if not (24 <= eligible <= calls <= attempts and 0 <= honey_flags <= calls
            and (honey_flags > 0) == (liquid == "honey")
            and eligible <= 4 * converted <= 3 * eligible and 0 <= ordinary <= converted and unexpected == 0):
        raise RuntimeError(f"Fishing audit pond sample outside expected bounds for {family} in {liquid}: {rows[0]}")
    return attempts, eligible, converted


def validate_world_generation_disabled(result):
    if result.get("worldGenerationEnabled") is not False:
        raise RuntimeError("Audit server did not confirm that cultivation world generation is disabled")


def validate_foundation_archives(result, report):
    prefix = "native foundation save writes both nonempty character files: "
    names = [check.removeprefix(prefix) for check in result["checks"] if check.startswith(prefix)]
    base = [name for name in names if re.fullmatch(r"Foundation-[0-9a-f]{32}\.plr", name)]
    if len(base) != 1:
        raise RuntimeError(f"Expected one earned Foundation archive; inspect {report}")
    stem = Path(base[0]).stem
    expected = {base[0], f"{stem}-legacy-active.failed.plr", f"{stem}-legacy-active.retried.plr"}
    if len(names) != len(expected) or set(names) != expected:
        raise RuntimeError(f"Missing distinct failed or completed retry archives; inspect {report}")

    directory = report.parent / "FoundationCharacter"
    paired = expected | {f"{stem}-legacy-active.plr", f"{stem}-legacy-cleared.plr"}
    for name in paired:
        vanilla = directory / name
        for path in (vanilla, vanilla.with_suffix(".tplr")):
            if not path.is_file() or path.stat().st_size == 0:
                raise RuntimeError(f"Missing or empty Foundation character file: {path}")
    standalone = directory / f"{stem}-vanilla-only.plr"
    if not standalone.is_file() or standalone.stat().st_size == 0 or standalone.with_suffix(".tplr").exists():
        raise RuntimeError(f"Expected a standalone vanilla Foundation character file: {standalone}")
    if "native reusable token cannot restart the completed retry or change resources after disk reload" not in result["checks"]:
        raise RuntimeError(f"Missing post-reload Foundation retry rejection evidence; inspect {report}")


def validate_world_difficulty(result, expected, *, field="worldDifficulty"):
    actual = result.get(field)
    if type(actual) is not int or actual != expected:
        raise RuntimeError(f"World difficulty mismatch: expected {expected}, received {actual!r}")


def validate_language(result, expected):
    actual = result.get("language")
    if actual != expected:
        raise RuntimeError(f"Audit language mismatch: expected {expected}, received {actual!r}")


def generation_settings(size, seed, difficulty=0):
    return [f"autocreate={size}", f"seed={seed}", "worldname=SummonProbe", f"difficulty={difficulty}"]


def validate_special_world(report, flags):
    for flag in flags:
        if report.get(flag) is not True:
            raise ValueError(f"Required special world flag is not active: {flag}")


def validate_loaded_special_world(report, flags):
    if flags:
        reported = report.get("specialWorldFlags")
        if not isinstance(reported, dict):
            raise ValueError("Loaded world audit is missing specialWorldFlags")
        validate_special_world(reported, flags)


SPECIAL_WORLD_FLAGS = (
    "DrunkWorld", "GoodWorld", "NotTheBeesWorld", "RemixWorld", "DontStarveWorld", "NoTrapsWorld", "TenthAnniversaryWorld",
    "ZenithWorld",
)


def validate_generated_world(report, size, required=(), *, require_gold_supplies=False, require_moonbone_connector=False,
                             require_greenwood_approach=False, require_walkable=(), empty_world_generation_setting=None, expected_difficulty=None,
                             expected_seed=None, require_thunder_landing=False, require_star_rope=False):
    if expected_difficulty is not None:
        validate_world_difficulty(report, expected_difficulty, field="WorldDifficulty")
    if expected_seed is not None and report.get("WorldSeed") != expected_seed:
        raise RuntimeError(f"World seed mismatch: expected {expected_seed!r}, received {report.get('WorldSeed')!r}")
    dimensions = {1: (4200, 1200), 2: (6400, 1800), 3: (8400, 2400)}
    actual = (report["Width"], report["Height"])
    if actual != dimensions[size]:
        raise ValueError(f"Generated world size {size} has unexpected dimensions: {actual}")
    verify_objects(report, expect_empty=empty_world_generation_setting is not None)
    supplies = report["GoldChestSupplies"]
    surface = report["Surface"]
    if type(surface) not in (int, float) or not 0 <= surface < actual[1] - 200:
        raise ValueError(f"Invalid generated world surface: {surface}")
    for field in ("ModTiles", "ModWalls"):
        count = report.get(field)
        if type(count) is not int or not 0 <= count <= actual[0] * actual[1]:
            raise ValueError(f"Invalid generated world count: {field}")
    if require_gold_supplies and not supplies:
        raise ValueError("Required underground gold chest supplies did not generate")
    if len(supplies) > max(1, actual[0] // 420):
        raise ValueError("Gold chest supply count exceeds the world limit")
    positions = set()
    for chest in supplies:
        position = (chest["X"], chest["Y"])
        stacks = chest["Stacks"]
        slots = chest["Slots"]
        x, y = position
        if (type(x) is not int or type(y) is not int or not 0 <= x < actual[0] - 1
                or not surface <= y < actual[1] - 200 or position in positions
                or len(stacks) != 1 or type(stacks[0]) is not int or not 4 <= stacks[0] <= 8
                or len(slots) != 1 or type(slots[0]) is not int or not 0 <= slots[0] < 40):
            raise ValueError(f"Invalid gold chest supply: {chest}")
        positions.add(position)
    chest_count = report["ChestsWithSpiritStones"]
    stone_count = report["ChestSpiritStoneTotal"]
    gold_stone_count = sum(chest["Stacks"][0] for chest in supplies)
    if (type(chest_count) is not int or type(stone_count) is not int or chest_count < len(supplies)
            or stone_count < gold_stone_count + chest_count - len(supplies)):
        raise ValueError("Chest spirit stone totals do not account for the reported supplies")
    counts = verify_all_structures(report, require_approaches=True)
    if require_moonbone_connector and not any(entry.get("Connector") for entry in report["MoonboneTerraces"]):
        raise ValueError("Required Moonbone terrace connector did not generate")
    # Only fresh worlds (and their immediate reload) must still contain the original supplies.
    for registry, field, label, contents in (
            ("ShallowSpiritChambers", "MiningSupplies", "mining", (("Torch", 12), ("Rope", 25), ("MiningPotion", 1))),
            ("GreenwoodGardens", "BrewingSupplies", "Greenwood brewing", (("BottledWater", 2), ("Daybloom", 2), ("Mushroom", 2))),
            ("FurnaceWorkshops", "WorkshopSupplies", "workshop", (("IronOre", 9), ("Wood", 10), ("RecallPotion", 1)))):
        expected = [{"Name": name, "stack": stack} for name, stack in contents]
        for entry in report[registry]:
            if field not in entry:
                continue  # Historical reports predate the corresponding chest.
            items = entry[field]
            if items != expected or any(type(item["stack"]) is not int for item in items):
                raise ValueError(f"Invalid {label} supplies at ({entry['X']}, {entry['Y']})")
    if require_greenwood_approach and not any(
            garden.get("LeftSweepClear") is True or garden.get("RightSweepClear") is True
            for garden in report["GreenwoodGardens"]):
        raise ValueError("Required Greenwood garden entrance did not pass the player collision sweep")
    if empty_world_generation_setting is not None:
        if report["WorldGenerationEnabled"] is not empty_world_generation_setting:
            raise ValueError("Running mod did not load the expected world generation setting")
        for field in ("ModTiles", "ModWalls", "ChestsWithSpiritStones", "ChestSpiritStoneTotal"):
            if type(report[field]) is not int or report[field] != 0:
                raise ValueError(f"Expected no mod-generated content: {field}")
        if supplies or any(counts.values()):
            raise ValueError("Expected no mod-generated supplies or registered structures")
    if require_thunder_landing:
        shrines = report.get("ThunderCloudShrines", [])
        if not shrines or any(not shrine.get("ExteriorLandingColumns") for shrine in shrines):
            raise ValueError("Every Thunder shrine must offer an exterior landing column")
    if require_star_rope:
        def has_star_rope(bridge):
            path = bridge.get("Connector")
            if not isinstance(path, dict):
                return False
            width, drop, x = (path.get(key) for key in ("Width", "ExitDrop", "X"))
            return (type(width) is int and 3 <= width <= 24 and type(drop) is int and 1 <= drop <= 8
                    and type(x) is int and (x + width == bridge["X"] or x == bridge["X"] + bridge["Width"])
                    and path.get("Y") == bridge["Y"] + 21 and path.get("Height") == 5
                    and all(path.get(flag) is True for flag in ("Supported", "Dry", "Clear", "OpenCavityExit", "RopeIntact")))
        bridges = report["StarAbyssBridges"]
        if not any(has_star_rope(bridge) for bridge in bridges):
            if not bridges:
                raise ValueError("No safe Star Abyss rope connector: no bridges generated")
            candidates = []
            for bridge in bridges:
                path = bridge.get("Connector")
                location = f"({bridge['X']}, {bridge['Y']})"
                candidates.append(
                    f"{location} drop={path.get('ExitDrop')}, rope={path.get('RopeIntact')}"
                    if isinstance(path, dict) else f"{location} no connector"
                )
            raise ValueError("No safe Star Abyss rope connector: " + "; ".join(candidates))
    for name in require_walkable:
        if name in ("MoonboneTerraces", "FallenHeavenCourts"):
            if not any((site.get("Connector") or {}).get("CaveToLandingWalkable") is True
                       for site in report[name]):
                raise ValueError(f"No supported route from a natural cave to a landing in {name}")
        elif name == "ShallowSpiritChambers":
            if not report[name]:
                raise ValueError("No shallow chambers generated for cave access checks")
            for chamber in report[name]:
                if not any(chamber.get(side + "CaveWalkable") is True for side in ("Left", "Right")):
                    raise ValueError(f"No supported cave route to shallow chamber at ({chamber['X']}, {chamber['Y']})")
        elif name == "GreenwoodGardens":
            if not report[name]:
                raise ValueError("No Greenwood gardens generated for shelter access checks")
            for garden in report[name]:
                if not any(garden.get(side + "ShelterWalkable") is True for side in ("Left", "Right")):
                    raise ValueError(f"No supported route to Greenwood shelter at ({garden['X']}, {garden['Y']})")
        elif not any(path.get("CavityToCenterWalkable") is True for path in report[name]):
            raise ValueError(f"No continuously supported route from cave to room: {name}")
    for structure in required:
        if counts[structure] == 0:
            raise ValueError(f"Required structure did not generate: {structure}")
    return counts


def describe_gold_chest_budget(supplies):
    quantities = [chest["Stacks"][0] for chest in supplies]
    return (f"Generated underground gold chests with spirit supplies: {len(quantities)}. "
            f"Total lower-grade spirit stones: {sum(quantities)}.")


def validate_reload(generated, reloaded, size, *, require_greenwood_approach=False, require_walkable=(), empty_world_generation_setting=None,
                    expected_difficulty=None, expected_seed=None, require_thunder_landing=False, require_star_rope=False):
    validate_generated_world(reloaded, size, require_greenwood_approach=require_greenwood_approach,
                             require_walkable=require_walkable, require_thunder_landing=require_thunder_landing,
                             require_star_rope=require_star_rope,
                             empty_world_generation_setting=empty_world_generation_setting,
                             expected_difficulty=expected_difficulty, expected_seed=expected_seed)
    for field in ("Width", "Height", "Surface", "ModTiles", "ModWalls", "Objects", "GoldChestSupplies",
                  "ChestsWithSpiritStones", "ChestSpiritStoneTotal",
                  *verify_all_structures(generated)):
        if generated[field] != reloaded[field]:
            raise ValueError(f"World audit changed after reload: {field}")
    for flag in SPECIAL_WORLD_FLAGS:
        if flag not in generated and flag not in reloaded:
            continue
        original, current = generated.get(flag), reloaded.get(flag)
        if type(original) is not bool or type(current) is not bool or original != current:
            raise ValueError(f"World audit changed after reload: {flag}")


def wait_for_reloaded_world(process, report, output, timeout):
    deadline = time.monotonic() + timeout
    while True:
        exit_code = process.poll()
        tail = log_tail(output)
        marker = next((marker for marker in FATAL_MARKERS if marker in tail), None)
        if marker:
            raise RuntimeError(f"Reload failed before server startup ({marker}); inspect {output}")
        if exit_code is not None:
            raise RuntimeError(f"Reload server exited with code {exit_code} before acceptance; inspect {output}")
        if report.is_file() and any(marker in tail for marker in SERVER_READY_MARKERS):
            return json.loads(report.read_text(encoding="utf-8"))
        if time.monotonic() >= deadline:
            raise RuntimeError(f"Reload did not produce a world report and start the server; inspect {output}")
        time.sleep(0.25)


def verify_reload(command, tml, environment, root, report, timeout, *, reenabled=False, verify_gold_chest=False):
    env = dict(environment, XIANXIA_AUDIT_SUMMONS="1" if verify_gold_chest else "0",
               XIANXIA_AUDIT_GENERATED_WORLD="0", XIANXIA_AUDIT_RELOADED_WORLD="reenabled" if reenabled else "1")
    if verify_gold_chest:
        env["XIANXIA_AUDIT_SCOPE"] = "gold-chest"
    output_path = root / ("reenabled-reload-server.log" if reenabled else "reload-server.log")
    with output_path.open("w", encoding="utf-8") as output:
        process = subprocess.Popen(command, cwd=tml, env=env, stdin=subprocess.PIPE,
                                   stdout=output, stderr=subprocess.STDOUT)
        try:
            if verify_gold_chest:
                chest_report = report.with_name("reloaded-gold-chest-audit.json")
                result = wait_for_report(process, chest_report, output_path, timeout, world_report=report)
                if result.get("scope") != "gold-chest" or not any(
                    check.startswith("native natural gold chest at ") for check in result["checks"]
                ):
                    raise RuntimeError(f"Reload is missing natural gold chest transfer evidence; inspect {chest_report}")
                print(f"Reloaded natural gold chest transfer passed: {len(result['checks'])} checks. Report: {chest_report}")
            return wait_for_reloaded_world(process, report, output_path, timeout)
        finally:
            if process.poll() is None:
                process.kill()
            process.communicate(timeout=30)


def set_mod_config(save, **settings):
    configs = save / "ModConfigs"
    configs.mkdir(exist_ok=True)
    path = configs / "XianXia_XianXiaConfig.json"
    current = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
    current.update(settings)
    path.write_text(json.dumps(current), encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--tml", required=True, type=Path)
    parser.add_argument("--package", required=True, type=Path)
    world_choice = parser.add_mutually_exclusive_group(required=True)
    world_choice.add_argument("--world", type=Path, help="Copy an existing modded world and its .twld companion")
    world_choice.add_argument("--vanilla-world", type=Path, help="Copy an existing unmodded .wld without a .twld companion")
    world_choice.add_argument("--generate-world", action="store_true", help="Generate an isolated world instead of copying an existing save")
    parser.add_argument("--world-size", type=int, choices=(1, 2, 3), help="Generated world size: small (default), medium, or large")
    parser.add_argument("--difficulty", type=int, choices=(0, 1, 2, 3),
                        help="World difficulty to verify (0 classic, 1 expert, 2 master, 3 journey); also sets difficulty for new worlds")
    parser.add_argument("--language", choices=("en-US", "zh-Hans"), default="en-US",
                        help="Dedicated server language to verify")
    parser.add_argument("--require-moonbone-connector", action="store_true",
                        help="Require at least one verified Moonbone terrace connector in the generated world")
    parser.add_argument("--require-greenwood-approach", action="store_true",
                        help="Require at least one Greenwood garden entrance to pass the player collision sweep before and after reload")
    parser.add_argument("--require-thunder-landing", action="store_true",
                        help="Require a clear exterior landing column on every generated Thunder shrine before and after reload")
    parser.add_argument("--require-star-rope", action="store_true",
                        help="Require a dry, supported Star Abyss connector to an intact rope drop before and after reload")
    parser.add_argument("--require-walkable", action="append", choices=sorted(PATH_STRUCTURES | {"GreenwoodGardens", "ShallowSpiritChambers", "MoonboneTerraces", "FallenHeavenCourts"}), default=[],
                        help="Require a supported route for each selected cave path type or terrace, and access to every selected garden or shallow chamber on generation and reload")
    parser.add_argument("--require-structure", action="append", choices=tuple(STRUCTURES), default=[],
                        help="Require at least one valid generated structure of this type; repeat as needed")
    parser.add_argument("--require-gold-supplies", action="store_true",
                        help="Require at least one supplied underground gold chest in the generated world")
    parser.add_argument("--require-foundation-archives", action="store_true",
                        help="Require the full Foundation character file migration and replay evidence")
    parser.add_argument("--disable-mod-worldgen", action="store_true",
                        help="Disable XianXia world generation in the isolated dedicated server")
    parser.add_argument("--disable-soft-hooks", action="store_true",
                        help="Disable XianXia soft compatibility hooks in the disposable server config")
    parser.add_argument("--seed", default="20261020")
    parser.add_argument("--require-special-world", action="append", default=[], choices=SPECIAL_WORLD_FLAGS,
                        help="Require an engine world flag when loading a save or generating and reloading a world; repeat to require several flags")
    parser.add_argument("--timeout", type=int, default=180)
    parser.add_argument("--extra-mod", action="append", default=[], metavar="NAME=PATH", help="Copy and enable an explicit optional dependency in the disposable mod directory; repeat for dependencies")
    parser.add_argument("--scope", choices=("full", "calamity-recipes", "class-paths", "class-world", "garden-harvest", "workshop-crafting",
                                           "gold-chest", "route-world", "town-world", "tide-world", "frame-world", "lamp-world", "fishing"), default="full")
    parser.add_argument("--expect-class-stage", type=int, choices=range(6),
                        help="With class-world, reload the four saved readers beside an archived stage world")
    parser.add_argument("--save-route-archives", action="store_true")
    parser.add_argument("--save-town-archives", action="store_true")
    parser.add_argument("--save-tide-archive", action="store_true")
    parser.add_argument("--save-frame-archive", action="store_true")
    parser.add_argument("--garden-archive", choices=("save", "verify"),
                        help="Save a looted garden copy or verify its first chest is empty and all others stocked")
    parser.add_argument("--save-lamp-archive", action="store_true")
    frame_state = parser.add_mutually_exclusive_group()
    frame_state.add_argument("--save-removed-frame-archive", action="store_true")
    frame_state.add_argument("--expect-frame-removed", action="store_true")
    tide_state = parser.add_mutually_exclusive_group()
    tide_state.add_argument("--expect-tide-pending", action="store_true")
    tide_state.add_argument("--expect-tide-settled", action="store_true")
    parser.add_argument("--expect-route", choices=ENDGAME_ROUTES)
    parser.add_argument("--expect-resident", choices=TOWN_RESIDENTS)
    parser.add_argument("--expect-resident-name", help="For town-world, require this exact saved given name")
    parser.add_argument("--town-followup", action="store_true",
                        help="Include the second commission and a partially collected initial reward in the town archive")
    town_claim = parser.add_mutually_exclusive_group()
    town_claim.add_argument("--save-town-claim-archive", action="store_true")
    town_claim.add_argument("--expect-town-claim-reputation", type=int)
    parser.add_argument("--route-character", action="append", type=Path, default=[],
                        help="For route-world, load three equipped .plr/.tplr pairs, one per route")
    args = parser.parse_args()
    if args.scope == "class-world" and not args.world:
        parser.error("--scope class-world requires --world")
    if args.expect_class_stage is not None and args.scope != "class-world":
        parser.error("--expect-class-stage requires --scope class-world")
    if args.save_route_archives and not ((args.scope == "full" and (args.vanilla_world or args.world))
                                         or (args.scope == "class-paths" and args.world)):
        parser.error("--save-route-archives requires full with an existing world or class-paths with a modded special world")
    if args.save_town_archives and (args.scope != "full" or not args.vanilla_world):
        parser.error("--save-town-archives requires --scope full and --vanilla-world")
    if args.save_tide_archive and (args.scope != "full" or not args.vanilla_world):
        parser.error("--save-tide-archive requires --scope full and --vanilla-world")
    if args.scope == "tide-world" and not args.world:
        parser.error("--scope tide-world requires --world")
    if args.save_frame_archive and (args.scope != "full" or not args.vanilla_world):
        parser.error("--save-frame-archive requires --scope full and --vanilla-world")
    if args.scope == "frame-world" and not args.world:
        parser.error("--scope frame-world requires --world")
    if args.scope == "workshop-crafting" and not args.world:
        parser.error("--scope workshop-crafting requires --world")
    if args.garden_archive and (args.scope != "garden-harvest" or not args.world):
        parser.error("--garden-archive requires --scope garden-harvest and --world")
    if args.scope == "lamp-world" and not args.world:
        parser.error("--scope lamp-world requires --world")
    if args.save_lamp_archive and args.scope != "lamp-world":
        parser.error("--save-lamp-archive requires --scope lamp-world")
    if (args.save_removed_frame_archive or args.expect_frame_removed) and args.scope != "frame-world":
        parser.error("frame removal options require --scope frame-world")
    if args.expect_tide_pending and args.scope != "tide-world":
        parser.error("--expect-tide-pending requires --scope tide-world")
    if args.expect_tide_settled and args.scope != "tide-world":
        parser.error("--expect-tide-settled requires --scope tide-world")
    if (args.scope == "route-world") != bool(args.expect_route) or (args.expect_route and not args.world):
        parser.error("--scope route-world requires --world and --expect-route")
    if (args.scope == "town-world") != bool(args.expect_resident) or (args.expect_resident and not args.world):
        parser.error("--scope town-world requires --world and --expect-resident")
    if args.expect_resident_name is not None and (args.scope != "town-world" or not args.expect_resident_name.strip()):
        parser.error("--expect-resident-name requires --scope town-world and a nonempty name")
    if (args.save_town_claim_archive or args.expect_town_claim_reputation is not None) and args.scope != "town-world":
        parser.error("town commission archive options require --scope town-world")
    if args.town_followup and not (args.save_town_claim_archive or args.expect_town_claim_reputation is not None):
        parser.error("--town-followup requires a town claim save or reload")
    if args.expect_town_claim_reputation is not None and args.expect_town_claim_reputation <= 0:
        parser.error("--expect-town-claim-reputation requires a positive total reputation")
    if args.route_character and (args.scope != "route-world" or len(args.route_character) != len(ENDGAME_ROUTES)):
        parser.error("--route-character requires --scope route-world and exactly three character files")
    if args.require_foundation_archives and args.scope != "full":
        parser.error("--require-foundation-archives requires --scope full")
    if args.world_size is not None and not args.generate_world:
        parser.error("--world-size requires --generate-world")
    if args.require_moonbone_connector and not args.generate_world:
        parser.error("--require-moonbone-connector requires --generate-world")
    if args.require_greenwood_approach and not args.generate_world:
        parser.error("--require-greenwood-approach requires --generate-world")
    if args.require_thunder_landing and not args.generate_world:
        parser.error("--require-thunder-landing requires --generate-world")
    if args.require_star_rope and not args.generate_world:
        parser.error("--require-star-rope requires --generate-world")
    if args.require_walkable and not args.generate_world:
        parser.error("--require-walkable requires --generate-world")
    if args.require_structure and not args.generate_world:
        parser.error("--require-structure requires --generate-world")
    if args.require_gold_supplies and not args.generate_world:
        parser.error("--require-gold-supplies requires --generate-world")
    if args.disable_mod_worldgen and (args.require_structure or args.require_gold_supplies
                                      or args.require_moonbone_connector or args.require_greenwood_approach or args.require_walkable
                                      or args.require_thunder_landing or args.require_star_rope):
        parser.error("--disable-mod-worldgen cannot be combined with positive generation requirements")
    dependencies = extra_mods(args.extra_mod)
    tml = args.tml.resolve(strict=True)
    package = args.package.resolve(strict=True)
    if args.timeout <= 0:
        parser.error("timeout must be positive")
    if not args.seed or any(c in args.seed for c in "\r\n"):
        parser.error("seed must be a nonempty single line")
    original_hashes = {path: hashlib.sha256(path.read_bytes()).hexdigest() for path in dependencies.values()}
    source_path = args.world or args.vanilla_world
    source = source_path.resolve(strict=True) if source_path else None
    companion = None
    if source:
        if source.suffix.lower() != ".wld":
            parser.error("Expected a .wld world")
        companion_path = source.with_suffix(".twld")
        if args.vanilla_world:
            if companion_path.exists() or companion_path.is_symlink():
                parser.error("--vanilla-world cannot omit an existing .twld companion; use --world")
        else:
            if not companion_path.is_file():
                parser.error("--world requires a .twld companion; use --vanilla-world for an unmodded save")
            companion = companion_path.resolve(strict=True)
            original_hashes[companion] = hashlib.sha256(companion.read_bytes()).hexdigest()
        original_hashes[source] = hashlib.sha256(source.read_bytes()).hexdigest()
    if package.suffix.lower() != ".tmod":
        parser.error("Expected a .tmod package")
    root = Path(__file__).resolve().parents[1] / ".tml-test" / ("summons-" + uuid.uuid4().hex)
    save = root / "save"
    mods = save / "Mods"
    worlds = save / "Worlds"
    mods.mkdir(parents=True)
    worlds.mkdir()
    if args.disable_mod_worldgen:
        set_mod_config(save, EnableWorldGeneration=False)
    if args.disable_soft_hooks:
        set_mod_config(save, EnableSoftCompatibilityHooks=False)
    world = worlds / "SummonProbe.wld"
    if source:
        shutil.copy2(source, world)
    if companion:
        shutil.copy2(companion, world.with_suffix(".twld"))
    garden_player = {}
    if args.garden_archive == "verify":
        garden_positions, garden_player = load_garden_manifest(source)
        for suffix, digest in garden_player.items():
            path = source.with_suffix(suffix)
            original_hashes[path] = digest
            directory = save / "XianXia" / "GardenWorld"
            directory.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, directory / ("LootedGarden" + suffix))
    if args.expect_town_claim_reputation is not None:
        directory = save / "XianXia" / "TownClaimInput"
        directory.mkdir(parents=True)
        for suffix in (".plr", ".tplr"):
            path = source.with_suffix(suffix)
            if not path.is_file() or not path.stat().st_size:
                parser.error("Town claim reload requires matching claimant .plr and .tplr files beside the world")
            original_hashes[path] = hashlib.sha256(path.read_bytes()).hexdigest()
            shutil.copy2(path, directory / ("Claimant" + suffix))
    if args.expect_class_stage is not None:
        directory = save / "XianXia" / "ClassReaders"
        directory.mkdir(parents=True)
        for index in range(4):
            for suffix in (".plr", ".tplr"):
                path = source.parent / f"Reader{index}{suffix}"
                if not path.is_file() or not path.stat().st_size:
                    parser.error(f"Missing class reader file: {path}")
                original_hashes[path] = hashlib.sha256(path.read_bytes()).hexdigest()
                shutil.copy2(path, directory / path.name)
    for index, character in enumerate(args.route_character):
        character = character.resolve(strict=True)
        pair = (character, character.with_suffix(".tplr"))
        if character.suffix.lower() != ".plr" or any(not path.is_file() or path.stat().st_size == 0 for path in pair):
            parser.error("--route-character requires a nonempty .plr and its .tplr companion")
        directory = save / "XianXia" / "RouteCharacterInputs"
        directory.mkdir(parents=True, exist_ok=True)
        for path in pair:
            original_hashes[path] = hashlib.sha256(path.read_bytes()).hexdigest()
            shutil.copy2(path, directory / f"{index}{path.suffix.lower()}")
    shutil.copy2(package, mods / "XianXia.tmod")
    for name, dependency in dependencies.items():
        shutil.copy2(dependency, mods / (name + ".tmod"))
    (mods / "enabled.json").write_text(json.dumps(["XianXia", *dependencies]), encoding="utf-8")
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]
    expected_difficulty = args.difficulty
    world_settings = []
    if args.generate_world:
        expected_difficulty = 0 if expected_difficulty is None else expected_difficulty
        world_settings = generation_settings(args.world_size or 1, args.seed, expected_difficulty)
    config = root / "serverconfig.txt"
    config.write_text("\n".join([
        f"world={world}", *world_settings, "maxplayers=1", "ip=127.0.0.1", f"port={port}",
        f"password={uuid.uuid4().hex}", "upnp=0", f"language={args.language}",
        f"banlist={root / 'banlist.txt'}", "priority=3",
    ]), encoding="utf-8")
    environment = os.environ.copy()
    environment["XIANXIA_AUDIT_SUMMONS"] = "1"
    environment["XIANXIA_AUDIT_SCOPE"] = args.scope
    environment["XIANXIA_AUDIT_CLASS_STAGE"] = "" if args.expect_class_stage is None else str(args.expect_class_stage)
    environment["XIANXIA_AUDIT_GENERATED_WORLD"] = "1" if args.generate_world else "0"
    environment["XIANXIA_AUDIT_RELOADED_WORLD"] = "0"
    environment["XIANXIA_AUDIT_ROUTE_ARCHIVES"] = "1" if args.save_route_archives else "0"
    environment["XIANXIA_AUDIT_TOWN_ARCHIVES"] = "1" if args.save_town_archives else "0"
    environment["XIANXIA_AUDIT_EXPECT_RESIDENT"] = args.expect_resident or ""
    environment["XIANXIA_AUDIT_EXPECT_RESIDENT_NAME"] = args.expect_resident_name or ""
    environment["XIANXIA_AUDIT_TOWN_FOLLOWUP"] = "1" if args.town_followup else "0"
    environment["XIANXIA_AUDIT_SAVE_TOWN_CLAIM"] = "1" if args.save_town_claim_archive else "0"
    environment["XIANXIA_AUDIT_EXPECT_TOWN_CLAIM_REPUTATION"] = str(args.expect_town_claim_reputation or "")
    environment["XIANXIA_AUDIT_TIDE_ARCHIVE"] = "1" if args.save_tide_archive else "0"
    environment["XIANXIA_AUDIT_FRAME_ARCHIVE"] = "1" if args.save_frame_archive else "0"
    environment["XIANXIA_AUDIT_GARDEN_PLAYER"] = "1" if garden_player else "0"
    environment["XIANXIA_AUDIT_GARDEN_ARCHIVE"] = args.garden_archive or ""
    environment["XIANXIA_AUDIT_LAMP_ARCHIVE"] = "1" if args.save_lamp_archive else "0"
    environment["XIANXIA_AUDIT_REMOVE_FRAME_ARCHIVE"] = "1" if args.save_removed_frame_archive else "0"
    environment["XIANXIA_AUDIT_EXPECT_FRAME_REMOVED"] = "1" if args.expect_frame_removed else "0"
    environment["XIANXIA_AUDIT_EXPECT_TIDE_PENDING"] = "1" if args.expect_tide_pending else "0"
    environment["XIANXIA_AUDIT_EXPECT_TIDE_SETTLED"] = "1" if args.expect_tide_settled else "0"
    environment["XIANXIA_AUDIT_EXPECT_ROUTE"] = args.expect_route or ""
    environment["XIANXIA_AUDIT_ROUTE_CHARACTERS"] = "1" if args.route_character else "0"
    report = save / "XianXia" / "summon-audit.json"
    world_report = report.parent / "generated-world-audit.json" if args.generate_world else None
    print(f"Isolated summon run: {root}", flush=True)
    command = [args.dotnet, "tModLoader.dll", "-server", "-nosteam", "-noupnp",
               "-config", str(config), "-tmlsavedirectory", str(save), "-modpath", str(mods)]
    with (root / "server.log").open("w", encoding="utf-8") as output, \
            (root / "server.err.log").open("w", encoding="utf-8") as errors:
        process = subprocess.Popen(command, cwd=tml, env=environment, stdin=subprocess.PIPE, stdout=output,
            stderr=errors, text=True)
        try:
            result = wait_for_report(process, report, root / "server.log", args.timeout,
                                     world_report=world_report,
                                     required_saves=(world, world.with_suffix(".twld")) if args.generate_world else ())
            scope_summary = validate_scope(result, args.scope, expect_calamity="CalamityMod" in dependencies,
                           expect_boss_checklist="BossChecklist" in dependencies,
                           soft_hooks_enabled=not args.disable_soft_hooks)
            validate_language(result, args.language)
            if args.disable_mod_worldgen:
                validate_world_generation_disabled(result)
            validate_loaded_special_world(result, args.require_special_world)
            if args.require_foundation_archives:
                validate_foundation_archives(result, report)
            if args.save_route_archives:
                validate_world_archive_pairs(report.parent / "RouteWorlds", ENDGAME_ROUTES)
            if args.save_town_archives:
                validate_world_archive_pairs(report.parent / "TownWorlds", TOWN_RESIDENTS)
            if args.save_tide_archive:
                validate_world_archive_pairs(report.parent / "TideWorld", ("MidnightTide", "PendingTide"))
            if args.garden_archive:
                positions = validate_garden_archive(result, args.garden_archive)
                if args.garden_archive == "save":
                    folder = report.parent / "GardenWorld"
                    validate_world_archive_pairs(folder, ("LootedGarden",))
                    manifest = {"positions": positions, "player": garden_player_hashes(folder / "LootedGarden.wld")}
                    (folder / "LootedGarden.gardens.json").write_text(json.dumps(manifest), encoding="utf-8")
                else:
                    if garden_player and "garden brewer retains exactly two potions and no ingredients after restart" not in result["checks"]:
                        raise RuntimeError("Missing reloaded garden inventory evidence")
                    if garden_positions != [list(pos) for pos in positions]:
                        raise RuntimeError("Garden chest positions changed after reload")
            if args.save_frame_archive:
                validate_world_archive_pairs(report.parent / "FrameWorld", ("PlacedFrame",))
            if args.save_removed_frame_archive:
                validate_world_archive_pairs(report.parent / "FrameWorld", ("RemovedFrame",))
            if args.expect_tide_pending:
                validate_world_archive_pairs(report.parent / "TideWorld", ("SettledTide",))
            if expected_difficulty is not None:
                validate_world_difficulty(result, expected_difficulty)
            # Redirected Windows servers cannot reliably consume console shutdown.
            # This disposable world is deliberately never saved back to its source.
            if process.poll() is None:
                process.kill()
            process.communicate(timeout=30)
        finally:
            if process.poll() is None:
                process.kill()
                process.communicate()
    engine_log = tml / "tModLoader-Logs" / "server.log"
    if engine_log.exists():
        shutil.copy2(engine_log, root / "runtime.log")
    if (root / "server.err.log").read_text(encoding="utf-8").strip():
        raise RuntimeError(f"Server wrote stderr; inspect {root}")
    if any(hashlib.sha256(path.read_bytes()).hexdigest() != digest for path, digest in original_hashes.items()):
        raise RuntimeError("Source world or dependency package changed during the isolated audit")
    if args.vanilla_world and (companion_path.exists() or companion_path.is_symlink()):
        raise RuntimeError("A .twld companion appeared next to the original vanilla world")
    if world_report is not None:
        empty_world_generation_setting = False if args.disable_mod_worldgen else None
        generated = json.loads(world_report.read_text(encoding="utf-8"))
        validate_special_world(generated, args.require_special_world)
        counts = validate_generated_world(generated, args.world_size or 1, args.require_structure,
                                          require_gold_supplies=args.require_gold_supplies,
                                          require_moonbone_connector=args.require_moonbone_connector,
                                          require_greenwood_approach=args.require_greenwood_approach,
                                          require_walkable=args.require_walkable,
                                          require_thunder_landing=args.require_thunder_landing,
                                          require_star_rope=args.require_star_rope,
                                          empty_world_generation_setting=empty_world_generation_setting,
                                          expected_difficulty=expected_difficulty, expected_seed=args.seed)
        print(f"Generated world dimensions, object frames and registered structures passed: {counts}")
        print(describe_gold_chest_budget(generated["GoldChestSupplies"]))
        for path in (world, world.with_suffix(".twld")):
            if not path.is_file() or path.stat().st_size == 0:
                raise RuntimeError(f"Generated save is missing: {path}")
        config.write_text("\n".join(line for line in config.read_text(encoding="utf-8").splitlines()
                                     if not line.startswith("autocreate=")), encoding="utf-8")
        reloaded = verify_reload(command, tml, environment, root, report.parent / "reloaded-world-audit.json", args.timeout,
                                 verify_gold_chest=args.require_gold_supplies)
        validate_reload(generated, reloaded, args.world_size or 1,
                        require_greenwood_approach=args.require_greenwood_approach,
                        require_walkable=args.require_walkable,
                        require_thunder_landing=args.require_thunder_landing,
                        require_star_rope=args.require_star_rope,
                        empty_world_generation_setting=empty_world_generation_setting, expected_difficulty=expected_difficulty,
                        expected_seed=args.seed)
        validate_special_world(reloaded, args.require_special_world)
        print("Reloaded world matches generated objects and registered structures.")
        if args.disable_mod_worldgen:
            set_mod_config(save, EnableWorldGeneration=True)
            reenabled = verify_reload(command, tml, environment, root,
                                      report.parent / "reenabled-world-audit.json", args.timeout, reenabled=True)
            validate_reload(generated, reenabled, args.world_size or 1, empty_world_generation_setting=True,
                            expected_difficulty=expected_difficulty, expected_seed=args.seed)
            validate_special_world(reenabled, args.require_special_world)
            print("Re-enabled XianXia world generation and reloaded the existing world without retroactive content.")
    print(f"Registered {args.scope} integration passed: {len(result['checks'])} checks. Report: {report}")
    if scope_summary:
        print("Fixed-seed pond samples and neutral NPC resale:")
        print("\n".join(scope_summary))
    print(result["limitations"])


if __name__ == "__main__":
    main()
