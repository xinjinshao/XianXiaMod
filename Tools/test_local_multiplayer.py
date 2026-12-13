"""Start a private tModLoader server and two disposable clients on loopback."""
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
from verify_registered_summons import extra_mods


# Independent bounds include repeated rolls of the same material and optional extra shards.
BAG_RULES = {
    "AbyssalStarWombBag": ("AbyssSpiritLens", {"StarEclipseCrystal": (24, 44)}),
    "BlackFurnaceIronGolemBag": ("FurnaceHeatGuard", {"FurnaceSlagIron": (16, 28), "ArtifactBlankShard": (8, 19)}),
    "BrokenHeavenInspectorBag": ("InspectorQuiverSeal", {"ImperialDecreeItem": (1, 1), "HeavenDaoFragment": (24, 44)}),
    "FormlessSwordSoulBag": ("FormlessSwordEmblem", {"SectTrialToken": (16, 28), "ArtifactBlankShard": (8, 19)}),
    "GardenWardenBag": ("GardenLifeCharm", {"GreenwoodRoot": (24, 44)}),
    "GreenwoodMedicineKingEchoBag": ("MedicineKingLifeSeal", {"MedicineKingWoodHeart": (1, 1),
                                        "GreenwoodRoot": (16, 28), "SpringReturnPill": (8, 16)}),
    "HeavenTabletGuardianBag": ("HeavenTabletBulwark", {"HeavenTabletSeal": (1, 1), "HeavenDaoFragment": (24, 44)}),
    "MoonboneImmortalBag": ("MoonboneSpiritBond", {"StarCalamityCore": (1, 1), "Moonbone": (16, 28),
                                                   "DaoSeveringDust": (8, 16)}),
    "OldHeavenDaoCoreBag": ("OldHeavenResonator", {"RouteMaterial": (1, 1), "DaoSeveringDust": (24, 44),
                                                   "SilentTabletDecoration": (1, 1)}),
    "SpiritVeinWyrmBag": ("VeinCoilCharm", {"LowGradeSpiritStone": (12, 18), "SpiritGel": (20, 35),
                                           "LowGradeSpiritCore": (1, 1), "SpiritVeinScale": (12, 18)}),
    "ThunderMarshJiaoBag": ("JiaoStormStride", {"TribulationCloudDew": (16, 28), "ThunderPatternFeather": (8, 16)}),
    "TribulationCloudAvatarBag": ("TribulationConductor", {"FoundationSeal": (1, 1), "TribulationCloudDew": (24, 44)}),
}


def verify_catalog(log, role):
    seen = set()
    prefix = re.escape(f"Loopback catalog roll {role} ")
    for bag, contents in re.findall(prefix + r"(\w+) ([\w=,]+)", log):
        if bag not in BAG_RULES or bag in seen:
            raise RuntimeError(f"{role}: unexpected or repeated {bag}")
        seen.add(bag)
        expert, materials = BAG_RULES[bag]
        expected = {"LowGradeSpiritStone": (8, 16), expert: (1, 1), **materials}
        items = dict(entry.split("=") for entry in contents.split(","))
        for item, (low, high) in expected.items():
            if not low <= int(items.get(item, 0)) <= high:
                raise RuntimeError(f"{role} {bag}: expected {low}..{high} {item}, got {contents}")
        if any(other in items for other, _ in BAG_RULES.values() if other != expert):
            raise RuntimeError(f"{role} {bag}: foreign expert reward")
        if any(boss_bag.removesuffix("Bag") + "Monument" in items for boss_bag in BAG_RULES):
            raise RuntimeError(f"{role} {bag}: unexpected Master monument")
    if seen != BAG_RULES.keys():
        raise RuntimeError(f"{role}: missing bags {BAG_RULES.keys() - seen}")


def verify_boss_history(log, role, encounters, reputations):
    rows = re.findall(re.escape(f"Loopback defeated {role} ") +
                      r"(\w+) (\w+) count=(\d+) bags=(\d+) reputation=(\d+)", log)
    expected = []
    held = 0
    for index, (boss, reputation) in enumerate(zip(encounters, reputations, strict=True), 1):
        for attempt, participants in (("both", ("Reader0", "Reader1")), ("solo0", ("Reader0",)), ("solo1", ("Reader1",))):
            held += int(role in participants)
            expected.append((boss, attempt, str(index), str(held), str(reputation)))
    if rows != expected:
        raise RuntimeError(f"{role}: inconsistent boss history ({len(rows)} reports)")


def verify_monuments(logs, encounters, master):
    totals = [0] * (3 * len(encounters))
    expected = [(boss, attempt) for boss in encounters for attempt in ("both", "solo0", "solo1")]
    for role in ("Reader0", "Reader1"):
        rows = re.findall(re.escape(f"Loopback monument {role} ") + r"(\w+) (\w+) held=(\d+)", logs[role])
        if [(boss, attempt) for boss, attempt, _ in rows] != expected:
            raise RuntimeError(f"{role}: missing or repeated monument report")
        for index, (_, _, held) in enumerate(rows):
            if index % 3 and int(held) < int(rows[index - 1][2]):
                raise RuntimeError(f"{role}: lost a previously collected monument")
            totals[index] += int(held)
    for index, total in enumerate(totals):
        if total != (index % 3 + 1 if master else 0):
            raise RuntimeError(f"{expected[index]}: unexpected shared monument count {total}")


def verify_live_boss_scaling(log, encounters):
    rows = re.findall(r"Loopback boss scaled server (\w+) (\w+) life=(\d+) damage=(\d+) defense=(\d+)", log)
    expected = [(boss, attempt) for boss in encounters for attempt in ("both", "solo0", "solo1")]
    if [(boss, attempt) for boss, attempt, *_ in rows] != expected:
        raise RuntimeError("Missing or repeated live boss scaling samples")
    for index in range(0, len(rows), 3):
        first, second, third = rows[index:index + 3]
        if first[2:] != second[2:] or first[2:] != third[2:]:
            raise RuntimeError(f"Online boss scaling changed with participation for {first[0]}")


def verify_warning_pixels(pixel, x, y, zoom, *, edge_view=False):
    from statistics import median

    # Compare cyan contrast across both edges, above the player's head and below the HUD.
    def contrast(column):
        samples = []
        rows = (range(y - 28 * zoom, y - 2 * zoom) if edge_view
                else range(y - 90 * zoom, y - 35 * zoom))
        for row in rows:
            red, green, blue = pixel((column, row))[:3]
            samples.append((green + blue) / 2 - red)
        return median(samples)

    half = 9 * zoom
    margin = 4 * zoom
    profile = {col: contrast(col) for col in range(x - half - margin, x + half + margin + 1)}
    edges = []
    for sign in (-1, 1):
        expected = x + sign * half
        changes = [(profile[i] - profile[i - sign], i) for i in
                   range(expected - margin + 1, expected + margin)]
        delta, edge = min(changes)
        if delta > -20 or abs(edge - expected) > zoom + 1:
            raise RuntimeError(f"Missing or displaced warning edge at {expected}: {edge}, contrast {delta}")
        edges.append(edge)
    width = edges[1] - edges[0] - 1
    if abs(width - 18 * zoom) > 1:
        raise RuntimeError(f"Incorrect warning width {width} at zoom {zoom}")
    if edge_view:
        def row_contrast(row):
            def cyan(col):
                red, green, blue = pixel((col, row))[:3]
                return (green + blue) / 2 - red
            return median(cyan(col) for col in range(x - 6 * zoom, x + 6 * zoom))

        top = y - 32 * zoom
        delta, start = max((row_contrast(i) - row_contrast(i - 1), i)
                           for i in range(top - 4 * zoom, top + 4 * zoom + 1))
        if delta < 20 or abs(start - top) > zoom:
            raise RuntimeError(f"Incorrect warning top at {start}, expected {top}, contrast {delta}")
    return width


def verify_warning_frame(root, name):
    from PIL import Image

    log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
    zoom, x, y = re.findall(rf"Loopback warning frame {name} zoom=([12])[.,]0 x=(\d+) y=(\d+)", log)[0]
    zoom, x, y = int(zoom), int(x), int(y)
    if zoom != (1 if name == "Reader0" else 2):
        raise RuntimeError(f"Unexpected zoom on {name}")
    with Image.open(root / name / "warning.png") as frame:
        if not 13 * zoom <= x < frame.width - 13 * zoom or not 90 * zoom <= y < frame.height:
            raise RuntimeError(f"Warning sample outside frame on {name}")
        width = verify_warning_pixels(frame.getpixel, x, y, zoom)
        print(f"{name}: {zoom}x warning at x={x}, width={width}px", flush=True)


    edge_x, below = re.findall(rf"Loopback edge frame {name} x=(\d+) below=(\d+)", log)[0]
    if int(edge_x) != x or int(below) != 540 * zoom:
        raise RuntimeError(f"Incorrect offscreen placement on {name}")
    with Image.open(root / name / "edge.png") as edge:
        if edge.size != frame.size:
            raise RuntimeError("Viewport changed during warning capture")
        verify_warning_pixels(edge.getpixel, x, edge.height, zoom, edge_view=True)
        print(f"{name}: verified bottom {32 * zoom}px of warning", flush=True)


def verify_cast_trace(logs):
    spawns = {}
    for step, owner, identity, kind, tick in re.findall(
            r"Loopback trace server step=(\d+) event=spawn owner=(\d+) id=(\d+) type=(\d+) tick=(\d+)", logs["server"]):
        spawns.setdefault((step, owner, kind), []).append((identity, int(tick)))
    expected = {}
    for role in ("server", "Reader0", "Reader1"):
        observations = re.findall(
            rf"Loopback observed {role} (\w+) owner=(\d+) pos=.*? step=(\d+) id=(\d+) type=(\d+) tick=(\d+)", logs[role])
        seen = {}
        for item, owner, step, identity, kind, tick in observations:
            key = (step, owner)
            if key in seen:
                raise RuntimeError(f"Repeated observation on {role}: {key}")
            seen[key] = (item, identity, kind)
            if role == "server":
                events = spawns.get((step, owner, kind), [])
                if len(events) != 1 or events[0][0] != identity or events[0][1] > int(tick):
                    raise RuntimeError(f"Invalid spawn history at {key}: {events}")
        if role == "server":
            for step, item, left, right in re.findall(
                    r"Loopback cast server step=(\d+) item=(\w+) ids=(\d+),(\d+)", logs[role]):
                for owner, identity in enumerate((left, right)):
                    key = (step, str(owner))
                    if seen.get(key, ())[:2] != (item, identity):
                        raise RuntimeError(f"Missing matching observation at {key}")
                    expected[key] = seen[key]
        if not expected or seen != expected:
            raise RuntimeError(f"Inconsistent projectile observations on {role}")


def verify_skill_denials(logs):
    shared = ("BreakthroughRequiresHardmode", "BreakthroughRequiresPlantera", "BreakthroughRequiresGolem")
    expected = (("NeedArtifact", "NeedSpiritSevering", *shared, "NeedEnergy", "NeedEnergy"),
                ("NeedWard", "NeedTribulation", *shared, "BreakthroughRequiresMoonLord", "NeedEnergy"))
    for role in ("server", "Reader0", "Reader1"):
        rows = re.findall(rf"Loopback denial {role} owner=(\d+) index=(\d+) reason=(\w+)", logs[role])
        counts = re.findall(rf"Loopback denial complete {role} count=(\d+)", logs[role])
        inputs = re.findall(rf"Loopback input {role} step=0 available=True owner=([01])", logs[role])
        if role == "server":
            if rows or counts != ["0"]:
                raise RuntimeError("Unexpected server notification")
            continue
        if len(inputs) != 1 or counts != ["9"] or rows != [
                (inputs[0], str(i), name) for i, name in enumerate((*expected[int(inputs[0])], "Success", "CoolingDown"))]:
            raise RuntimeError(f"Unexpected skill feedback on {role}: {rows}")


def verify_session_reload(logs):
    pattern = r" skill=(\d+) array=(\d+) weakness=(\d+) ward=(\d+) revision=(\d+)"

    def timers(log, event):
        rows = re.findall("Loopback session " + event + pattern, logs[log])
        if len(rows) != 1:
            raise RuntimeError(f"Missing or repeated session report on {log}")
        return tuple(map(int, rows[0]))

    saved = timers("Reader1", "saved")
    if not (0 < saved[3] <= 180 and saved[4] == 17 and
            all(limit - 180 <= n <= limit for n, limit in zip(saved, (1200, 480, 3600)))):
        raise RuntimeError(f"Unexpected saved timers: {saved}")
    for role in ("server", "Reader0", "Reader1"):
        current = timers("return" if role == "Reader1" else role, "restored " + role)
        # The server reports after 30 stable ticks. An observer may still be waiting
        # for worm cleanup. Weakness is server-only, refreshed every 30 ticks,
        # whereas the two cooldowns also tick locally between snapshots.
        skill, array, weakness = (a - b for a, b in zip(saved[:3], current[:3]))
        if role == "server":
            valid = all(29 <= delta <= 31 for delta in (skill, array, weakness))
        else:
            valid = (skill >= 0 and weakness >= 0 and 0 <= skill - weakness <= 31
                     and abs(array - min(skill, saved[1])) <= 2 and current[0] > 0)
        if current[3:] != (0, 0) or not valid:
            raise RuntimeError(f"Unexpected restored timers on {role}: {current} from {saved}")


def verify_paid_skills(logs):
    baseline = None
    for role in ("server", "Reader0", "Reader1"):
        rows = re.findall(rf"Loopback paid {role} ids=([\d,]+)", logs[role])
        ids = rows[0].split(",") if len(rows) == 1 else []
        if (len(ids) != 6 or not all(n.isdigit() for n in ids) or
                any(len(set(ids[i:i+3])) != 3 for i in (0, 3)) or baseline is not None and ids != baseline):
            raise RuntimeError(f"Unexpected skill projectiles on {role}: {rows}")
        baseline = ids
        if role != "server":
            owners = re.findall(rf"Loopback input {role} step=0 available=True owner=([01])", logs[role])
            paid = re.findall(rf"Loopback payment {role} owner=(\d+) energy=(\d+) cooldown=(\d+)", logs[role])
            # Dao Severing reduces costs by 20%, rounded up: 48 -> 39 and 60 -> 48.
            if len(owners) != 1 or paid != [(owners[0], "491" if owners[0] == "0" else "482", "1200")]:
                raise RuntimeError(f"Unexpected skill payment on {role}: {paid}")


def verify_star_rope(logs, chest=False):
    drops = re.findall(r"Loopback Star rope server drop=(\d+)", logs["server"])
    if len(drops) != 1 or not 1 <= int(drops[0]) <= 8:
        raise RuntimeError(f"Invalid Star Abyss rope drop: {drops}")
    climb = max(0, int(drops[0]) * 16 - 42)
    roles = [("Reader0", "Reader0"), ("Reader1", "Reader1")]
    if chest:
        owners = re.findall(r"Loopback Star rope server chest exclusive owner=(Reader[01])", logs["server"])
        if (len(owners) != 1 or logs["server"].count("Loopback Star rope server chest emptied, released and saved") != 1
                or logs.get("server-reload", "").count("Loopback Star rope server reloaded empty chest") != 1):
            raise RuntimeError("Star Abyss server did not confirm the empty chest before and after restart")
        roles.append(("Reader1", "Reader1-reload"))
    for name, log_name in roles:
        log = logs.get(log_name, "")
        rows = re.findall(rf"Loopback Star rope {name} climbed rise=(\d+) ticks=(\d+)", log)
        jumps = re.findall(rf"Loopback Star rope {name} jumped from short drop", log)
        landings = re.findall(rf"Loopback Star rope {name} landed ticks=(\d+)", log)
        if climb:
            if len(rows) != 1 or not climb <= int(rows[0][0]) <= climb + 8 or not 5 <= int(rows[0][1]) <= 240 or jumps:
                raise RuntimeError(f"Invalid Star Abyss climb on {name}: {rows}")
        elif len(jumps) != 1 or rows:
            raise RuntimeError(f"Invalid Star Abyss short drop jump on {name}")
        if len(landings) != 1 or not 1 <= int(landings[0]) <= 240:
            raise RuntimeError(f"Invalid Star Abyss landing on {name}: {landings}")
        returns = re.findall(rf"Loopback Star rope {name} returned ticks=(\d+) attached=(True|False)", log)
        if (len(returns) != 1 or not 1 <= int(returns[0][0]) <= (600 if chest else 240)
                or (climb and not chest and returns[0][1] != "True")):
            raise RuntimeError(f"Invalid Star Abyss return on {name}: {returns}")
        phases = re.findall(rf"Loopback Star rope {name} (climbed|jumped|landed|chest ready|chest requested|collected|read ledger hint for empty chest|opened|returned)\b", log)
        expected = ["climbed" if climb else "jumped", "landed"]
        if chest:
            reward = "collected 40/20/1" if log_name == owners[0] else "opened empty"
            if f"Loopback Star rope {name} {reward}" not in log:
                raise RuntimeError(f"Invalid Star Abyss chest access on {log_name}")
            if log_name == name:
                expected.extend(["chest ready", "chest requested"])
            else:
                expected.append("read ledger hint for empty chest")
            expected.append(reward.split()[0])
        if phases != [*expected, "returned"]:
            raise RuntimeError(f"Invalid Star Abyss traversal order on {name}: {phases}")


def verify_thunder_landing(logs):
    descents = re.findall(r"Loopback Thunder shrine server descent=(\d+)", logs["server"])
    if descents != ["192"]:
        raise RuntimeError(f"Invalid Thunder shrine descent: {descents}")
    for name in ("Reader0", "Reader1"):
        thunder_landing_evidence(logs[name], name, "Loopback Thunder shrine", 192)


def thunder_landing_evidence(log, name, prefix, distance):
    rows = re.findall(rf"{prefix} {name} landed distance=(\d+) ticks=(\d+)", log)
    if len(rows) != 1 or not distance - 3 <= int(rows[0][0]) <= distance + 3 or not 10 <= int(rows[0][1]) <= 180:
        raise RuntimeError(f"Invalid Thunder shrine landing on {name}: {rows}")
    return f"{name} landed distance={rows[0][0]} ticks={rows[0][1]}"


def verify_cave_walk(logs, structure="moonbone", court_number=None):
    if court_number is not None:
        selection = re.findall(r"Loopback heaven court selected=(\d+) at=\d+,\d+", logs["server"])
        if selection != [str(court_number)]:
            raise RuntimeError(f"Expected connected court {court_number}; observed {selection}")
    routes = re.findall(rf"Loopback {structure} route distance=(\d+)", logs["server"])
    if len(routes) != 1 or not 100 <= int(routes[0]) <= 500:
        raise RuntimeError(f"Invalid {structure} route: {routes}")
    distance = int(routes[0])
    for name in ("Reader0", "Reader1"):
        rows = re.findall(rf"Loopback {structure} walk {name} leg=(in|out) distance=(\d+) ticks=(\d+)", logs[name])
        if ([row[0] for row in rows] != ["in", "out"]
                or any(not distance <= int(length) <= distance + 4 or not 20 <= int(ticks) <= 240
                       for _, length, ticks in rows)):
            raise RuntimeError(f"Incomplete {structure} walk on {name}: {rows}")


def verify_moonbone_chest(logs, walk=False, structure="Moonbone", mine=False, shallow_right=False, contest=False, brew=False,
                          greenwood_right=False, smelt=False, smith=False, sect_stock=False, furnace_index=None):
    prefix = f"Loopback {structure} chest"
    bundle = {"Thunder shrine": "2/2/30", "Heaven court": "2/20/2", "Moonbone": "2/12/30",
              "Shallow chamber": "12/25/1", "Greenwood garden": "2/2/2", "Furnace workshop": "9/10/1"}.get(structure)
    if structure == "Sect ruin":
        rolls = re.findall(rf"{prefix} server bundle=((?:\d+/)+\d+)", logs["server"])
        if len(rolls) != 1 or not re.fullmatch(r"(?:[6-9]|10)/[2-4]/[12]/10", rolls[0]):
            raise RuntimeError(f"Invalid Sect ruin chest bundle: {rolls}")
        bundle = rolls[0]
    thunder = structure == "Thunder shrine"
    owners = re.findall(rf"{prefix} server exclusive owner=(Reader[01])", logs["server"])
    if len(owners) != 1:
        raise RuntimeError(f"Invalid Moonbone chest ownership: {owners}")
    winner = owners[0]
    reconnect = winner if mine or brew or smelt or sect_stock else "Reader1"
    reconnect_log = "sect-reload" if sect_stock else "smelter-reload" if smelt else "brewer-reload" if brew else "miner-reload" if mine else "Reader1-reload"
    evidence = {
        "server": [f"server exclusive owner={winner}", "server emptied, released and saved"],
        "server-reload": ["server reloaded empty"],
        reconnect_log: [f"{reconnect} read ledger hint for empty chest", f"{reconnect} opened empty"],
    }
    for name in ("Reader0", "Reader1"):
        outcome = f"collected {bundle}" if name == winner else "opened empty"
        evidence[name] = [f"{name} ready", f"{name} requested", f"{name} {outcome}"]
    if brew:
        evidence[winner].append(f"{winner} brewed 2 regeneration potions at bottle station")
        evidence[winner].append(f"{winner} saved brewing inventory")
        evidence[reconnect_log].append(f"{winner} reloaded brewing inventory potions=2 ingredients=0")
        if any(" brewed " in logs[name] for name in ("Reader0", "Reader1") if name != winner):
            raise RuntimeError("Greenwood chest observer reported brewing")
    if smelt:
        stock = "bars=2 ore=0 wood=10 recall=1 chain=15" if smith else "bars=3 ore=0 wood=10 recall=1"
        evidence[winner].append(f"{winner} saved workshop inventory {stock}")
        evidence[reconnect_log].append(f"{winner} reloaded workshop inventory {stock}")
    if sect_stock:
        evidence[winner].append(f"{winner} saved sect inventory {bundle}")
        evidence[reconnect_log].append(f"{winner} reloaded sect inventory {bundle}")
    if contest:
        del evidence[reconnect_log]
        evidence["server"].insert(-1, "server confirmed one mined cell and empty chest")
        evidence["server-reload"].append("server reloaded mined cell")
        received = []
        for name in ("Reader0", "Reader1"):
            totals = re.findall(rf"{prefix} {name} contested stones=(\d+)", logs[name])
            if len(totals) != 1:
                raise RuntimeError(f"Missing unique contested mining result for {name}")
            saved = re.findall(rf"{prefix} {name} saved mining inventory stones=(\d+)", logs[name])
            if len(saved) != 1 or int(saved[0]) < int(totals[0]):
                raise RuntimeError(f"Invalid saved contested inventory for {name}: {saved}")
            received.append(int(totals[0]))
            evidence[name].extend([f"{name} mine ready", f"{name} struck intact ore",
                                   f"{name} contested stones={totals[0]}", f"{name} saved mining inventory stones={saved[0]}"])
            evidence[name + "-reload"] = [f"{name} read ledger hint for empty chest", f"{name} opened empty",
                                          f"{name} confirmed mined cell after restart",
                                          f"{name} reloaded mining inventory stones={saved[0]}"]
        if sorted(received) != [0, 1]:
            raise RuntimeError(f"Expected exactly one contested stone: {received}")
    elif mine:
        totals = re.findall(rf"{prefix} {winner} saved mining inventory stones=(\d+)", logs[winner])
        if len(totals) != 1 or int(totals[0]) <= 0:
            raise RuntimeError(f"Invalid saved mining inventory on {winner}: {totals}")
        evidence[winner].append(f"{winner} mined and picked up 1 stone")
        evidence[winner].append(f"{winner} saved mining inventory stones={totals[0]}")
        evidence["server-reload"].append("server reloaded mined cell")
        evidence[reconnect_log].extend([f"{reconnect} confirmed mined cell after restart",
                                       f"{reconnect} reloaded mining inventory stones={totals[0]}"])
    if walk:
        distances = re.findall(rf"{prefix} server approach distance=(\d+)", logs["server"])
        if len(distances) != 1 or not (56 if thunder else 100) <= int(distances[0]) <= 1024:
            raise RuntimeError(f"Invalid Moonbone chest route: {distances}")
        distance = int(distances[0])
        evidence["server"].insert(0, f"server approach distance={distance}")
        if shallow_right or greenwood_right:
            evidence["server"].insert(0, "server entrance=right")
        for name in ("Reader0", "Reader1"):
            rows = re.findall(rf"{prefix} {name} walked distance=(\d+) ticks=(\d+)", logs[name])
            if len(rows) != 1 or not distance <= int(rows[0][0]) <= distance + 4 or not 20 <= int(rows[0][1]) <= 600:
                raise RuntimeError(f"Invalid Moonbone chest walk on {name}: {rows}")
            evidence[name].insert(0, f"{name} walked distance={rows[0][0]} ticks={rows[0][1]}")
    if thunder:
        for name in ("Reader0", "Reader1"):
            evidence[name].insert(0, thunder_landing_evidence(logs[name], name, prefix, 192))
    if structure == "Sect ruin":
        evidence["server"].insert(0, f"server bundle={bundle}")
    if furnace_index is not None:
        evidence["server"].insert(0, f"server selected workshop={furnace_index}")
    for name, expected in evidence.items():
        rows = re.findall(rf"{prefix} ([^\r\n]+)", logs[name])
        if rows != expected:
            raise RuntimeError(f"Invalid Moonbone chest evidence on {name}: {rows}")


def verify_tide(logs, natural=False):
    natural_kills = re.findall(r"Loopback tide natural kill server count=(\d+)", logs["server"])
    if natural_kills != ([str(i) for i in range(1, 85)] if natural else []):
        raise RuntimeError("Unexpected natural Spirit Tide kill evidence")
    durations = re.findall(r"Loopback tide full run ticks=(\d+) kills=53", logs["server"])
    if (natural and (len(durations) != 1 or not 0 < int(durations[0]) <= 14400)) or (not natural and durations):
        raise RuntimeError(f"Invalid unboosted Spirit Tide run duration: {durations}")
    reward_slots = None
    stages = [(1, 0), (1, 5), (1, 5), (1, 5), (2, 0), (3, 0), (0, 0), (1, 0), (0, 0)]
    if natural:
        stages.insert(8, (3, 23))
    reward_step = len(stages) - 1
    for role in ("server", "Reader0", "Reader1"):
        rows = re.findall(rf"Loopback tide {role} step=(\d+) wave=(\d+) kills=(\d+) paused=(True|False) pearls=(\d+) seeds=(\d+) pills=(\d+) stoneReward=(\d+)", logs[role])
        expected = [(str(i), str(wave), str(kills), str(i == 2), str(int(i == reward_step)), str(5 if i == reward_step else 0), str(2 if i == reward_step else 0), str(20 if i == reward_step else 0))
                    for i, (wave, kills) in enumerate(stages)]
        if rows != expected:
            raise RuntimeError(f"Invalid Spirit Tide history on {role}: {rows}")
        if logs[role].count(f"Loopback tide natural spawn {role}") != int(natural):
            raise RuntimeError(f"Unexpected natural Spirit Tide spawn evidence on {role}")
        pickups = re.findall(rf"Loopback tide pickup {role} collector=([0-9,]+) observer=([0-9,]+) slots=(\d+,\d+,\d+,\d+)", logs[role])
        if len(pickups) != 1 or pickups[0][:2] != ("1,5,2,20", "0,0,0,0"):
            raise RuntimeError(f"Invalid Spirit Tide pickup on {role}: {pickups}")
        slots = tuple(map(int, pickups[0][2].split(",")))
        if len(set(slots)) != 4 or (reward_slots is not None and reward_slots != slots):
            raise RuntimeError(f"Inconsistent Spirit Tide reward slots on {role}: {slots}")
        reward_slots = slots


def verify_ammo(logs):
    baseline = None
    owners = set()
    for role in ("server", "Reader0", "Reader1"):
        if role != "server":
            inputs = re.findall(rf"Loopback input {role} step=(\d+) available=(True|False) owner=([01])", logs[role])
            owner = inputs[0][2] if inputs else None
            if owner is None or owner in owners or inputs != [
                    (str(step), str(step < 2 + int(owner)), owner) for step in range(4)]:
                raise RuntimeError(f"Unexpected ammo inputs on {role}: {inputs}")
            owners.add(owner)
        rows = re.findall(rf"Loopback ammo result {role} step=(\d+) ids=(-?\d+),(-?\d+) wood=(\d+,\d+)", logs[role])
        if (len(rows) != 4 or [r[0] for r in rows] != list("0123") or
                [r[3] for r in rows] != ["1,0", "0,0", "0,0", "0,0"] or
                any((int(n) < 0 if step < 2 + owner else n != "-1")
                    for step, row in enumerate(rows) for owner, n in enumerate(row[1:3])) or
                baseline is not None and baseline != rows):
            raise RuntimeError(f"Invalid arrow results on {role}: {rows}")
        baseline = rows


def verify_recovery(logs, reloaded, partial=False, drained=False):
    owner = "0" if reloaded and not drained else "1"
    amounts = "10,3" if reloaded else "4,0" if partial else "0,0"
    for role in ("server", "Reader0", "Reader1"):
        ready = re.findall(rf"Loopback recovery ready {role} owner=(\d+)", logs[role])
        rows = re.findall(rf"Loopback recovery complete {role} owner=(\d+) rewards=(\d+,\d+) rep=(\d+)", logs[role])
        if ready != [owner] or rows != [(owner, amounts, "18")]:
            raise RuntimeError(f"Invalid reward recovery on {role}: {rows}")
        previews = re.findall(rf"Loopback recovery preview {role} shown=(True|False)", logs[role])
        expected_previews = [str(role == "Reader1" and not drained)] if reloaded and role != "server" else []
        if previews != expected_previews:
            raise RuntimeError(f"Invalid recovery conversation preview on {role}: {previews}")


def verify_commissions(logs):
    bosses = [("garden_warden", 10), ("black_furnace_iron_golem", 10), ("thunder_marsh_jiao", 18),
              ("formless_sword_soul", 24), ("heaven_tablet_guardian", 36), ("greenwood_medicine_king_echo", 24),
              ("formless_sword_soul", 0), ("broken_heaven_inspector", 36), ("moonbone_immortal", 60),
              ("old_heaven_dao_core", 80)]
    expected = [("HerbSectApprentice", 8, "10,3"), ("WanderingArtificer", 8, "10,3"),
                ("TribulationObserver", 12, "8,3"), ("ArchiveScrollSpirit", 16, "2,1"),
                ("FallenHeavenMessenger", 24, "6,1"), ("HerbSectApprentice", 12, "5,3"),
                ("WanderingArtificer", 16, "2,6"), ("TribulationObserver", 18, "3,4"),
                ("ArchiveScrollSpirit", 24, "4,6"), ("FallenHeavenMessenger", 30, "8,6")]
    baseline = None
    for role in ("server", "Reader0", "Reader1"):
        visits = re.findall(rf"Loopback visit {role} step=(\d+) npc=(\d+)", logs[role])
        gates = re.findall(rf"Loopback gate {role} step=(\d+) boss=(\w+) shared=(True|False) rep=(\d+)", logs[role])
        defeats = re.findall(rf"Loopback defeated {role} step=(\d+) rep=(\d+)", logs[role])
        if len(gates) != len(expected) or len(defeats) != len(expected):
            raise RuntimeError(f"Incomplete boss gates on {role}")
        for phase, offset in (("blocked", -1), ("unlocked", 0)):
            stages = re.findall(rf"Loopback {phase} {role} step=(\d+) stage=(\d+)", logs[role])
            if stages != [(str(i), str(stage + offset)) for i, stage in enumerate((5, 5, 6, 7, 7), 5)]:
                raise RuntimeError(f"Invalid {phase} commission stages on {role}")
        if role != "server" and re.findall(rf"Loopback settled {role} step=(\d+)", logs[role]) != list("0123456789"):
            raise RuntimeError(f"Missing settled commission replies on {role}")
        rows = re.findall(rf"Loopback commission {role} step=(\d+) contact=(\w+) rep=(\d+),(\d+) rewards=(-?\d+,-?\d+)/(-?\d+,-?\d+)", logs[role])
        if len(rows) != len(expected) or [s for s, _ in visits] != list("0123456789"):
            raise RuntimeError(f"Incomplete commissions on {role}")
        if baseline is not None and (visits, rows) != baseline:
            raise RuntimeError(f"Commission results disagree on {role}: {rows}")
        baseline = (visits, rows)
        for i, (name, gain, reward) in enumerate(expected):
            step, contact, before, after, left, right = rows[i]
            boss, points = bosses[i]
            previous = rows[i-1][3] if i else "0"
            if (gates[i] != (str(i), boss, str(points == 0), previous) or defeats[i] != (str(i), before)
                    or int(before) != int(previous) + points):
                raise RuntimeError(f"Incorrect boss progression on {role}: {gates[i]}, {defeats[i]}")
            if (int(step) != i or contact != name or int(after) - int(before) != gain
                    or sorted((left, right)) != ["0,0", reward]):
                raise RuntimeError(f"Invalid commission on {role}: {rows[i]}")


def verify_array_handoff(logs):
    names = ["GreenwoodMedicineCauldron", "ThunderTalismanArrayPlate", "GreenwoodArrayPlate"]
    baseline = {}
    for source in ("server", "Reader0", "Reader1", "Reader2", "return"):
        role = "Reader1" if source == "return" else source
        steps = {"Reader1": [0], "Reader2": [1], "return": [2]}.get(source, [0, 1, 2])
        clean = re.findall(rf"Loopback clean array {role} step=(\d+) slot=1 peer=(\w+)", logs[source])
        rows = re.findall(rf"Loopback cast {role} step=(\d+) item=(\w+) ids=(\d+),(\d+) cost=(\d+) array=True", logs[source])
        exits = re.findall(rf"Loopback departure {role} step=(\d+) owner=1 disconnect=True delta=(-?\d+) survivor=(\d+)", logs[source])
        if clean != [(str(i), "Reader2" if i == 1 else "Reader1") for i in steps] or len(rows) != len(steps):
            raise RuntimeError(f"Incomplete array handoff on {source}")
        for i, row in zip(steps, rows):
            if (row[:2] != (str(i), names[i]) or (int(row[4]) == 0) != (role == "server")
                    or baseline.setdefault(i, row[2:4]) != row[2:4]):
                raise RuntimeError(f"Inconsistent handoff cast on {source}: {row}")
        if len(exits) != (2 if len(steps) == 3 else 0) or any(
                int(step) != i or abs(int(delta)) > 15 or survivor != baseline[i][0]
                for i, (step, delta, survivor) in enumerate(exits)):
            raise RuntimeError(f"Invalid disconnect on {source}")
    # Include the gaps between clients, even when an extra field expires before the next join.
    observed = re.findall(r"Loopback observed server \w+ owner=(\d+) pos=.*? step=(\d+) id=(\d+) type=(\d+)", logs["server"])
    kinds = {kind for _, _, _, kind in observed}
    spawns = re.findall(r"Loopback trace server step=(\d+) event=spawn owner=(\d+) id=(\d+) type=(\d+)", logs["server"])
    if (len(kinds) != 3 or len(observed) != 6
            or {(s, o, identity) for o, s, identity, _ in observed} != {
                (str(i), str(o), baseline[i][o]) for i in range(3) for o in range(2)}
            or sorted((s, o, identity, kind) for o, s, identity, kind in observed) !=
            sorted(row for row in spawns if row[3] in kinds)):
        raise RuntimeError("Unexpected array creation during slot handoff")


def verify_array_exit(logs):
    names = ["GreenwoodArrayPlate", "GreenwoodMedicineCauldron", "ThunderTalismanArrayPlate", "GreenwoodArrayPlate"]
    baseline = None
    for role in ("server", "Reader0", "Reader1"):
        recoveries = re.findall(rf"Loopback recovered {role} step=(\d+) owner=(\d+) frozen=(\d+) elapsed=(\d+)", logs[role])
        clocks = re.findall(rf"Loopback clocks {role} step=(\d+) dead=(\d+) skill=(\d+),(\d+) weak=(\d+),(\d+) ward=(\d+)", logs[role])
        if len(clocks) != 3:
            raise RuntimeError(f"Missing death clocks on {role}")
        for i, row in enumerate(clocks):
            step, dead, skill, remaining, weak, resumed, ward = map(int, row)
            tolerance = 1 if role == "server" else 35
            if (step != i or dead <= 0 or not 0 < skill <= 1200 or not 0 < weak <= 1800 or ward
                    or abs(max(0, skill - dead - 30) - remaining) > tolerance
                    or abs(weak - resumed - 30) > tolerance):
                raise RuntimeError(f"Invalid death clocks on {role}: {row}")
        if len(recoveries) != 3:
            raise RuntimeError(f"Missing array respawns on {role}")
        if role == "server":
            authoritative = [int(row[2]) for row in recoveries]
        for i, (step, owner, frozen, elapsed) in enumerate(recoveries):
            if (int(step) != i or int(owner) != i % 2 or not 0 < int(frozen) < 480
                    or int(elapsed) <= 0 or abs(int(frozen) - authoritative[i]) > 35
                    or abs(int(elapsed) - int(frozen)) > (1 if role == "server" else 35)):
                raise RuntimeError(f"Invalid array respawn on {role}: {recoveries[i]}")
        rows = re.findall(rf"Loopback cast {role} step=(\d+) item=(\w+) ids=(\d+),(\d+) cost=(\d+) array=True", logs[role])
        exits = re.findall(rf"Loopback departure {role} step=(\d+) owner=(\d+) disconnect=(True|False) delta=(-?\d+) survivor=(\d+)", logs[role])
        if [r[1] for r in rows] != names or len(exits) != (3 if role == "Reader1" else 4):
            raise RuntimeError(f"Incomplete array departures on {role}")
        ids = [r[:4] for r in rows]
        if baseline is not None and baseline != ids:
            raise RuntimeError(f"Array identities differ on {role}")
        baseline = ids
        for i, row in enumerate(rows):
            if int(row[0]) != i or (int(row[4]) == 0) != (role == "server"):
                raise RuntimeError(f"Invalid array payment on {role}")
        for i, (step, owner, dropped, delta, survivor) in enumerate(exits):
            if (int(step) != i or int(owner) != i % 2 or (dropped == "True") != (i == 3)
                    or abs(int(delta)) > 15 or survivor != rows[i][3 - i % 2]):
                raise RuntimeError(f"Invalid departure on {role}: {exits[i]}")


def verify_casts(logs, arrays=False, stress=False, array_range=False):
    baseline = None
    for role in ("server", "Reader0", "Reader1"):
        rows = re.findall(rf"Loopback cast {role} step=(\d+) item=(\w+) ids=(\d+,\d+) cost=(\d+) array=(True|False)", logs[role])
        if arrays:
            if role == "server" and re.findall(r"Loopback replay rejected step=(\d+) owners=(\d+)", logs[role]) != [
                    (str(i), "2") for i in range(6)]:
                raise RuntimeError("Incomplete post-cooldown array replay checks")
            names = ["GreenwoodArrayPlate", "GreenwoodMedicineCauldron", "ThunderTalismanArrayPlate"] * 2
            fields = re.findall(rf"Loopback field {role} step=(\d+) lifetime=(\d+),(\d+) cooldown=(\d+)", logs[role])
            if len(fields) != 6 or [r[1] for r in rows] != names or any(r[4] != "True" for r in rows):
                raise RuntimeError(f"Incomplete array cycles on {role}")
            if role != "server":
                probes = re.findall(rf"Loopback removal probe {role} step=(\d+) id=(\d+)", logs[role])
                if probes != [(row[0], row[2].split(",")[int(role[-1])]) for row in rows]:
                    raise RuntimeError(f"Missing or incorrect array removal probe on {role}")
            if array_range and role == "server":
                exits = re.findall(r"Loopback range step=(\d+) owner=(\d+) distance=(\d+)", logs[role])
                if len(exits) != 6 or any(int(s) != i or int(o) != i % 2 or int(d) <= 1600
                                          for i, (s, o, d) in enumerate(exits)):
                    raise RuntimeError(f"Invalid array departures: {exits}")
            for i, (step, left, right, cooldown) in enumerate(fields):
                lifetime = 240 if i % 3 == 2 else 300
                tolerance = 1 if role == "server" else 10
                invalid = any(not 95 <= int(n) <= 145 if array_range and owner == i % 2
                              else abs(int(n) - lifetime) > tolerance for owner, n in enumerate((left, right)))
                if int(step) != i or invalid or not 460 <= int(cooldown) <= 520:
                    raise RuntimeError(f"Invalid array timing on {role}: {fields[i]}")
        elif stress:
            sequence = [(r[1], r[4]) for r in rows]
            if (len(rows) != 54 or len({r[1] for r in rows[:18]}) != 18 or sequence != sequence[:18] * 3
                    or sum(r[4] == "True" for r in rows) != 9):
                raise RuntimeError(f"Incomplete repeated casts on {role}")
        elif len(rows) != 18 or len({row[1] for row in rows}) != 18 or sum(row[4] == "True" for row in rows) != 3:
            raise RuntimeError(f"Incomplete cast coverage on {role}")
        if any(int(row[0]) != i or (int(row[3]) == 0) != (role == "server") for i, row in enumerate(rows)):
            raise RuntimeError(f"Invalid cast order or cost on {role}")
        observed = [(step, item, ids, array) for step, item, ids, cost, array in rows]
        if baseline is not None and observed != baseline:
            raise RuntimeError(f"Cast identity mismatch on {role}")
        baseline = observed


def verify_summons(logs, unlocked=False, last=False):
    expected = {p.stem for p in (Path(__file__).resolve().parents[1] / "Content/Items/BossSummons").glob("*.cs")}
    baseline = None
    for role in ("server", "Reader0", "Reader1"):
        rows = re.findall(rf"Loopback summons {role} step=(\d+) item=(\w+) stacks=(\d+,\d+) bosses=(\d+)", logs[role])
        if len(rows) != 12 or {row[1] for row in rows} != expected or rows[-1][1] != "SpiritVeinIncense":
            raise RuntimeError(f"Incomplete summon coverage on {role}")
        for i, (step, item, stacks, bosses) in enumerate(rows):
            allowed = unlocked or i == 11
            expected_stacks = ("1,2", "2,1") if allowed else ("2,2",)
            if last:
                expected_stacks = ("0,1",) if i % 2 == 0 else ("1,0",)
            if int(step) != i or int(bosses) != int(allowed) or stacks not in expected_stacks:
                raise RuntimeError(f"Invalid summon transaction on {role}: {item}, {stacks}, {bosses}")
        if baseline is not None and rows != baseline:
            raise RuntimeError(f"Summon ownership mismatch on {role}")
        baseline = rows


def verify_ambient(logs, roof=False):
    strikes = set()
    for name in ("server", "Reader0", "Reader1"):
        log = logs[name]
        warning, = re.findall(rf"Loopback ambient warning {name} id=(\d+) owner=(\d+) x=([0-9.]+) life=(\d+)", log)
        bolt, = re.findall(rf"Loopback ambient bolt {name} id=(\d+) delay=(\d+)", log)
        loss, = re.findall(rf"Loopback ambient complete {name} loss=(\d+)", log)
        strikes.add((*warning[:3], bolt[0]))
        if not 0 < int(warning[3]) <= 36 or not 0 < int(bolt[1]) <= 37:
            raise RuntimeError(f"Invalid warning duration on {name}: {warning}, {bolt}")
        if name == "server" and int(bolt[1]) != int(warning[3]):
            raise RuntimeError("Server released lightning before warning expiry")
        if roof:
            gaps = re.findall(rf"Loopback ambient roof {name} gap=(\d+)\b", log)
            if len(gaps) != 1 or int(gaps[0]) > (18 if name == "server" else 54):
                raise RuntimeError(f"Invalid roof interception on {name}: {gaps}")
        if (int(loss) > 0) != (not roof and name == "Reader1"):
            raise RuntimeError(f"Unexpected damage on {name}")
    if len(strikes) != 1:
        raise RuntimeError(f"Inconsistent ambient strike {strikes}")


def verify_late_timers(samples, duration=4680):
    if len(samples) != 3 or min(samples) <= 0 or max(samples) >= duration or max(samples) - min(samples) > 60:
        raise RuntimeError(f"Late trial timer disagreement {samples}")


def verify_trial_history(log, role):
    rows = re.findall(re.escape(f"Loopback progression cleared {role} ") +
                      r"stage=(\d+) masks=(\d+),(\d+) ticks=(\d+)", log)
    if len(rows) != 6:
        raise RuntimeError(f"{role}: expected six completed trials")
    for stage, (row, seconds) in enumerate(zip(rows, (26, 30, 42, 55, 74, 78)), 3):
        actual, first, second, ticks = map(int, row)
        mask = (1 << (stage + 1)) - 8
        if (actual, first, second) != (stage, mask, mask):
            raise RuntimeError(f"{role}: unexpected trial progression {row}")
        # Both samples follow a 45-tick stability window. Clients can lag behind server updates.
        if role == "server" and abs(ticks - seconds * 60) > 45:
            raise RuntimeError(f"Unexpected trial duration at stage {stage}: {ticks} ticks")


def verify_queue(log):
    from collections import Counter

    def counts(values):
        result = Counter()
        for entry in filter(None, values.split(",")):
            item, prefix, amount = map(int, entry.split(":"))
            result[item, prefix] += amount
        return result

    stages = {}
    for stage, pending, carried in re.findall(r"Loopback queue (\w+) pending=([0-9:,]*) carried=([0-9:,]*)", log):
        if stage in stages:
            raise RuntimeError(f"Repeated queue stage {stage}")
        stages[stage] = counts(pending), counts(carried)
    if set(stages) != {"saved", "full", "partial", "resumed", "recovered", "drained"}:
        raise RuntimeError(f"Unexpected queue stages {list(stages)}")
    expected = sum(stages["saved"], Counter())
    for stage, (pending, carried) in stages.items():
        if pending + carried != expected:
            raise RuntimeError(f"Reward loss or duplication during {stage}")
    full, partial = stages["full"][0], stages["partial"][0]
    if not partial or not partial < full or len(full - partial) != 1:
        raise RuntimeError("One free slot must deliver exactly one reward type")
    if stages["partial"] != stages["resumed"] or stages["recovered"][0] or stages["drained"][0]:
        raise RuntimeError("Partial queue changed on reload or failed to drain")


def verify_rewards(log, role, boss):
    snapshots = []
    for event in ("opened", "final inventory"):
        prefix = re.escape(f"Loopback {boss} {event} {role} rewards=")
        matches = re.findall(prefix + r"([0-9,]+)", log)
        if len(matches) != 1:
            raise RuntimeError(f"{role}: expected one {event} report")
        snapshots.append(tuple(map(int, matches[0].split(","))))
    if snapshots[0] != snapshots[1]:
        raise RuntimeError(f"{role}: rewards changed after opening {snapshots}")
    if boss == "jiao":
        dew, feathers, stones, strides = snapshots[0]
        if not (16 <= dew <= 28 and 8 <= feathers <= 16 and 8 <= stones <= 16 and strides == 1):
            raise RuntimeError(f"{role}: unexpected jiao rewards {snapshots[0]}")
        return
    stones, gel, cores, scales, charms = snapshots[0]
    if not (12 <= stones <= 18 and 20 <= gel <= 35 and cores == charms == 1 and 12 <= scales <= 18):
        raise RuntimeError(f"{role}: unexpected rewards {snapshots[0]}")


def verify_loopback_mods(log, expected, server_versions=None):
    loaded = re.findall(r"Loopback optional mod (\w+) version=([^\r\n]+)", log)
    if len(loaded) != len(expected) or {name for name, _ in loaded} != set(expected):
        raise RuntimeError(f"Incorrect optional mods in loopback world: {loaded}")
    versions = dict(loaded)
    if server_versions is not None and versions != server_versions:
        raise RuntimeError(f"Loopback mod version mismatch: server={server_versions}, observed={versions}")
    return versions


def run(engine, dotnet, package, readers, world):
    scaling_players = next((int(arg.split("=", 1)[1]) for arg in sys.argv if arg.startswith("--boss-scaling-players=")), 0)
    if scaling_players not in (0, 1, 2, 4):
        raise ValueError("Boss scaling player count must be 1, 2 or 4")
    dependencies = extra_mods([arg.removeprefix("--extra-mod=") for arg in sys.argv if arg.startswith("--extra-mod=")])
    server_versions = None
    if world.name != "SummonProbe.wld":
        raise ValueError("Expected SummonProbe.wld fixture")
    for file in (engine / "tModLoader.dll", dotnet, package, world, world.with_suffix(".twld"),
                 *(readers / f"Reader{i}.{ext}" for i in range(max(3, scaling_players)) for ext in ("plr", "tplr"))):
        if not file.is_file():
            raise FileNotFoundError(file)
    Path(".tml-test").mkdir(exist_ok=True)
    root = Path(tempfile.mkdtemp(prefix="dual-", dir=".tml-test")).resolve()
    print(root, flush=True)
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = str(sock.getsockname()[1])
    password = secrets.token_hex(12)
    processes = []
    moonbone_chest_walk = "--moonbone-chest-walk" in sys.argv
    moonbone_chest = moonbone_chest_walk or "--moonbone-chest" in sys.argv
    court_chest = "--heaven-court-chest" in sys.argv
    thunder_chest = "--thunder-shrine-chest" in sys.argv
    shallow_contest = "--shallow-mine-contend" in sys.argv
    shallow_mine = shallow_contest or "--shallow-chamber-mine" in sys.argv
    shallow_right = "--shallow-chamber-right" in sys.argv
    shallow_chest = shallow_mine or shallow_right or "--shallow-chamber-chest" in sys.argv
    greenwood_brew = "--greenwood-garden-brew" in sys.argv
    greenwood_right = "--greenwood-garden-right" in sys.argv
    greenwood_chest = greenwood_brew or greenwood_right or "--greenwood-garden-chest" in sys.argv
    sect_stock = "--sect-ruin-stock" in sys.argv
    sect_chest = sect_stock or "--sect-ruin-chest" in sys.argv
    furnace_smith = "--furnace-workshop-chain" in sys.argv
    furnace_smelt = furnace_smith or "--furnace-workshop-smelt" in sys.argv
    furnace_indices = [arg.split("=", 1)[1] for arg in sys.argv if arg.startswith("--furnace-workshop-index=")]
    if len(furnace_indices) > 1 or any(not re.fullmatch(r"[1-3]", value) for value in furnace_indices):
        raise ValueError("Expected one Furnace workshop index from 1 to 3")
    furnace_index = int(furnace_indices[0]) if furnace_indices else None
    furnace_chest = furnace_smelt or furnace_index is not None or "--furnace-workshop-chest" in sys.argv
    cave_chest = moonbone_chest or court_chest or thunder_chest or shallow_chest or greenwood_chest or sect_chest or furnace_chest
    star_chest = "--star-rope-chest" in sys.argv
    star_rope = star_chest or "--star-rope" in sys.argv
    court_options = [arg for arg in sys.argv[1:]
                     if arg == "--heaven-court-walk" or arg.startswith("--heaven-court-walk=")]
    court_walk = bool(court_options)
    court_number = 1
    if court_walk:
        number = court_options[0].partition("=")[2] if "=" in court_options[0] else "1"
        if len(court_options) != 1 or number not in ("1", "2"):
            raise ValueError("Use one --heaven-court-walk option with court number 1 or 2")
        court_number = int(number)
    thunder_land = "--thunder-shrine-land" in sys.argv
    cave_walk = thunder_land or star_rope or cave_chest or court_walk or "--moonbone-walk" in sys.argv
    tide_natural = "--tide-natural" in sys.argv
    tide = tide_natural or "--tide" in sys.argv
    ammo = "--ammo" in sys.argv
    pills = "--pills" in sys.argv
    companions = "--companions" in sys.argv
    partial_recovery = "--commission-partial" in sys.argv
    recovery = partial_recovery or "--commission-recovery" in sys.argv
    commissions = recovery or "--commissions" in sys.argv
    array_range = "--array-range" in sys.argv
    arrays = array_range or "--arrays" in sys.argv
    stress = "--cast-stress" in sys.argv
    array_exit = "--array-exit" in sys.argv
    array_handoff = "--array-handoff" in sys.argv
    casts = array_handoff or array_exit or arrays or stress or "--casts" in sys.argv
    persist = "--summons-reload" in sys.argv
    last_summon = persist or "--summons-last" in sys.argv
    summon_player_recovery = "--summons-player-recovery" in sys.argv
    summon_player_threshold = summon_player_recovery or "--summons-player-threshold" in sys.argv
    summon_threshold = summon_player_threshold or "--summons-threshold" in sys.argv
    unlocked = summon_threshold or last_summon or "--summons-unlocked" in sys.argv
    starter_awakening = "--starter-natural-awakening" in sys.argv
    starter_natural_slime = starter_awakening or "--starter-natural-slime" in sys.argv
    starter_enemy = os.environ.get("XIANXIA_TEST_STARTER_ENEMY", "slime") if starter_natural_slime else "slime"
    starter_contest = starter_natural_slime and os.environ.get("XIANXIA_TEST_STARTER_CONTEST") == "1"
    if starter_enemy not in ("slime", "worm", "bat") or (starter_awakening and starter_enemy != "slime"):
        raise ValueError("Invalid starter enemy for the requested audit")
    if starter_contest and starter_awakening:
        raise ValueError("Starter pickup contest cannot continue to the awakening recipe")
    starter_material, starter_stack_max = ("stone", 2) if starter_enemy == "worm" else ("gel", 2 if starter_enemy == "bat" else 3)
    fishing_crate_moonbone = "--fishing-crate-moonbone" in sys.argv
    fishing_restart = "--fishing-restart" in sys.argv
    fishing_hardmode_sites = [site for site in ("star-abyss", "thunder", "sect", "heaven") if f"--fishing-{site}" in sys.argv]
    fishing_furnace = "--fishing-furnace" in sys.argv
    fishing_greenwood = "--fishing-greenwood" in sys.argv
    fishing_moonbone = "--fishing-moonbone" in sys.argv
    fishing_awaken_reload = (fishing_restart and not fishing_moonbone) or "--fishing-awaken-reload" in sys.argv
    fishing_awaken = fishing_awaken_reload or "--fishing-awaken" in sys.argv
    fishing_reload = fishing_moonbone or fishing_awaken_reload or "--fishing-reload" in sys.argv
    fishing_sale = "--fishing-sale" in sys.argv
    fishing_natural_reel = fishing_sale or "--fishing-natural-reel" in sys.argv
    fishing_natural_crate = fishing_natural_reel or "--fishing-natural-crate" in sys.argv
    fishing_open = fishing_natural_crate or bool(fishing_hardmode_sites) or fishing_furnace or fishing_greenwood or fishing_moonbone or fishing_awaken or fishing_reload or "--fishing-open" in sys.argv
    fishing_land = fishing_open or "--fishing-land" in sys.argv
    fishing_natural_bite = "--fishing-natural-bite" in sys.argv
    fishing_cast = fishing_land or fishing_natural_bite or "--fishing-cast" in sys.argv
    fishing_crate_gate = fishing_crate_moonbone or "--fishing-crate-gate" in sys.argv
    fishing_crate = fishing_crate_gate or "--fishing-crate" in sys.argv
    summons = fishing_cast or fishing_crate or starter_natural_slime or unlocked or "--summons" in sys.argv
    roof = "--ambient-roof" in sys.argv
    visual = "--ambient-visual" in sys.argv
    ambient = visual or roof or "--ambient" in sys.argv
    chinese_tooltip = "--late-trial-tooltip-zh" in sys.argv
    late_trial_tooltip = chinese_tooltip or "--late-trial-tooltip" in sys.argv
    tooltip_through_clear = "--tooltip-through-clear" in sys.argv
    late_trial_token = "--late-trial-token" in sys.argv
    late_trial = late_trial_token or late_trial_tooltip or "--late-trial" in sys.argv
    tooltip_stage = next((int(arg.split("=", 1)[1]) for arg in sys.argv if arg.startswith("--tooltip-stage=")), 3)
    late_trials = ((3, 1560, 8), (5, 2520, 56), (6, 3300, 120), (8, 4680, 504))
    if tooltip_stage not in {stage for stage, _, _ in late_trials}:
        raise ValueError("Tooltip stage must be 3, 5, 6 or 8")
    progression_housing = "--progression-housing" in sys.argv
    progression = progression_housing or "--progression" in sys.argv
    catalog = "--catalog" in sys.argv
    reconnect = "--reconnect" in sys.argv
    handoff = reconnect or "--handoff" in sys.argv
    master = "--master" in sys.argv
    furnace_slam_mine = "--furnace-slam-mine" in sys.argv
    furnace_slam_breach = furnace_slam_mine or "--furnace-slam-breach" in sys.argv
    furnace_slam_wall = furnace_slam_breach or "--furnace-slam-wall" in sys.argv
    furnace_slam_late = "--furnace-slam-late" in sys.argv
    furnace_slam_reuse = "--furnace-slam-reuse" in sys.argv
    furnace_slam_cancel = furnace_slam_reuse or "--furnace-slam-cancel" in sys.argv
    furnace_slam = furnace_slam_cancel or furnace_slam_late or furnace_slam_wall or "--furnace-slam" in sys.argv
    core_bags = "--core-bags" in sys.argv
    if core_bags and (handoff or scaling_players or furnace_slam):
        raise ValueError("--core-bags cannot be combined with handoff, scaling or furnace modes")
    bosses = bool(scaling_players) or furnace_slam or master or handoff or core_bags or "--bosses" in sys.argv

    def launch(role, extra, log_name=None):
        save = root / role
        mods = save / "Mods"
        mods.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(package, mods / "XianXia.tmod")
        for name, dependency in dependencies.items():
            shutil.copyfile(dependency, mods / (name + ".tmod"))
        (mods / "enabled.json").write_text(json.dumps(["XianXia", *dependencies]))
        if dependencies:
            (save / "extra-mods.txt").write_text("\n".join(dependencies), encoding="ascii")
        client_display = dict(DisplayWidth=1200, DisplayHeight=900, Fullscreen=False,
                              UIScale=1.0, ResetDefaultUIScale=False) if late_trial_tooltip and role != "server" else {}
        chinese_client = (chinese_tooltip and role != "server") or (progression_housing and role == "Reader1")
        (save / "config.json").write_text(json.dumps(dict(
            Language="zh-Hans" if chinese_client else "en-US",
            LastLaunchedTModLoaderVersion="1.0",
            UseRazerRGB=False, UseCorsairRGB=False, UseLogitechRGB=False, UseSteelSeriesRGB=False, **client_display)))
        (save / "loopback.enabled").touch()
        if cave_walk:
            if furnace_chest:
                (save / "furnace-workshop-chest.enabled").touch()
            if furnace_index is not None:
                (save / "furnace-workshop-index.txt").write_text(str(furnace_index), encoding="ascii")
            if furnace_smelt:
                (save / "furnace-workshop-smelt.enabled").touch()
            if furnace_smith:
                (save / "furnace-workshop-chain.enabled").touch()
            if sect_chest:
                (save / "sect-ruin-chest.enabled").touch()
            if sect_stock:
                (save / "sect-ruin-stock.enabled").touch()
            if greenwood_chest:
                (save / "greenwood-garden-chest.enabled").touch()
            if greenwood_brew:
                (save / "greenwood-garden-brew.enabled").touch()
            if greenwood_right:
                (save / "greenwood-garden-right.enabled").touch()
            (save / "moonbone-walk.enabled").touch()
            if thunder_land:
                (save / "thunder-shrine-land.enabled").touch()
            if thunder_chest:
                (save / "thunder-shrine-chest.enabled").touch()
            if shallow_chest:
                (save / "shallow-chamber-chest.enabled").touch()
            if shallow_mine:
                (save / "shallow-chamber-mine.enabled").touch()
            if shallow_right:
                (save / "shallow-chamber-right.enabled").touch()
            if shallow_contest:
                (save / "shallow-mine-contend.enabled").touch()
            if court_walk:
                (save / "heaven-court-walk.enabled").write_text(str(court_number), encoding="ascii")
            if court_chest:
                (save / "heaven-court-chest.enabled").touch()
            if star_rope:
                (save / "star-rope.enabled").touch()
            if star_chest:
                (save / "star-rope-chest.enabled").touch()
            if moonbone_chest:
                (save / "moonbone-chest.enabled").touch()
            if moonbone_chest_walk:
                (save / "moonbone-chest-walk.enabled").touch()
        elif tide:
            (save / "tide.enabled").touch()
            if tide_natural:
                (save / "tide-natural.enabled").touch()
        elif companions:
            (save / "companions.enabled").touch()
            if os.environ.get("XIANXIA_TEST_CULTIVATOR_ONLY") == "1":
                (save / "cultivator-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_LARVA_ONLY") == "1":
                (save / "larva-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_MOONBONE_ONLY") == "1":
                (save / "moonbone-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_ARCHIVE_ECHO_ONLY") == "1":
                (save / "archive-echo-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_ARCHIVE_SOUL_ONLY") == "1":
                (save / "archive-soul-only.enabled").touch()
            if (os.environ.get("XIANXIA_TEST_CELESTIAL_PUPPET_ONLY") == "1"
                    or os.environ.get("XIANXIA_TEST_SUMMONED_PUPPET_ONLY") == "1"):
                (save / "celestial-puppet-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_SUMMONED_PUPPET_ONLY") == "1":
                (save / "summoned-puppet.enabled").touch()
            if (os.environ.get("XIANXIA_TEST_IRON_SHARD_ONLY") == "1"
                    or os.environ.get("XIANXIA_TEST_SUMMONED_SHARD_ONLY") == "1"):
                (save / "iron-shard-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_SUMMONED_SHARD_ONLY") == "1":
                (save / "summoned-shard.enabled").touch()
            if os.environ.get("XIANXIA_TEST_JADE_WORM_ONLY") == "1":
                (save / "jade-worm-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_TALISMAN_BAT_ONLY") == "1":
                (save / "talisman-bat-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_GARDEN_VINE_ONLY") == "1":
                (save / "garden-vine-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_CLOUDLING_ONLY") == "1":
                (save / "cloudling-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_SUMMONED_SOUL_ONLY") == "1":
                (save / "summoned-soul-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_CLOUD_BOTTLE_ONLY") == "1":
                (save / "cloud-bottle-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_CLOUD_BOTTLE_JUMP_ONLY") == "1":
                (save / "cloud-bottle-jump-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_RARE_WINGS_ONLY") == "1":
                (save / "rare-wings-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_RARE_VANITY_ONLY") == "1":
                (save / "rare-vanity-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_RARE_PETS_ONLY") == "1":
                (save / "rare-pets-only.enabled").touch()
            saved_pet = os.environ.get("XIANXIA_TEST_SAVED_RARE_PET")
            if saved_pet in ("golem", "tablet"):
                (save / "saved-rare-pet.enabled").write_text(saved_pet, encoding="ascii")
            if os.environ.get("XIANXIA_TEST_RARE_DECORATIONS_ONLY") == "1":
                (save / "rare-decorations-only.enabled").touch()
            if os.environ.get("XIANXIA_TEST_RARE_DECORATION_PLACEMENT") == "1":
                (save / "rare-decoration-placement.enabled").touch()
            if os.environ.get("XIANXIA_TEST_MONUMENT_PLACEMENT") == "1":
                (save / "monument-placement.enabled").touch()
            if os.environ.get("XIANXIA_TEST_TABLET_GUARD_PUSH") == "1":
                (save / "tablet-guard-push.enabled").touch()
                if os.environ.get("XIANXIA_TEST_TABLET_GUARD_WALL") == "1":
                    (save / "tablet-guard-wall.enabled").touch()
                if os.environ.get("XIANXIA_TEST_TABLET_GUARD_SWAP") == "1":
                    (save / "tablet-guard-swap.enabled").touch()
                if os.environ.get("XIANXIA_TEST_TABLET_GUARD_DISCONNECT") == "1":
                    (save / "tablet-guard-disconnect.enabled").touch()
            if os.environ.get("XIANXIA_TEST_TABLET_GUARD_PURSUIT") == "1":
                (save / "tablet-guard-pursuit.enabled").touch()
                if os.environ.get("XIANXIA_TEST_TABLET_GUARD_PURSUIT_WALL") == "1":
                    (save / "tablet-guard-pursuit-wall.enabled").touch()
            if os.environ.get("XIANXIA_TEST_TABLET_GUARD_SPAWN") == "1":
                (save / "tablet-guard-spawn.enabled").touch()
            if os.environ.get("XIANXIA_TEST_HEAVEN_POPULATION") == "1":
                selected_court = os.environ.get("XIANXIA_TEST_HEAVEN_COURT", "1")
                (save / "heaven-population.enabled").write_text(selected_court, encoding="ascii")
                if os.environ.get("XIANXIA_TEST_SHALLOW_POPULATION") == "1":
                    (save / "shallow-population.enabled").touch()
                    if os.environ.get("XIANXIA_TEST_SHALLOW_CONTACT") == "1":
                        target = os.environ.get("XIANXIA_TEST_SHALLOW_CONTACT_TARGET", "slime")
                        (save / "shallow-contact.enabled").write_text(target, encoding="ascii")
                if os.environ.get("XIANXIA_TEST_HEAVEN_HARVEST") == "1":
                    (save / "heaven-population-harvest.enabled").touch()
                if os.environ.get("XIANXIA_TEST_HEAVEN_RECOVERY") == "1":
                    (save / "heaven-population-recovery.enabled").touch()
            if os.environ.get("XIANXIA_TEST_RARE_LAMP_VISUAL") == "1":
                (save / "rare-lamp-visual.enabled").touch()
        elif pills:
            (save / "pills.enabled").touch()
        elif ammo:
            (save / "ammo.enabled").touch()
        elif commissions:
            (save / "commissions.enabled").touch()
            if recovery:
                (save / "recovery.enabled").touch()
                if partial_recovery:
                    (save / "recover-partial.enabled").touch()
        elif casts:
            (save / "casts.enabled").touch()
            if array_handoff:
                (save / "array-handoff.enabled").touch()
            if array_exit:
                (save / "array-exit.enabled").touch()
            if stress:
                (save / "stress.enabled").touch()
            if arrays:
                (save / "arrays.enabled").touch()
                if array_range:
                    (save / "range.enabled").touch()
        elif summons:
            if fishing_cast:
                (save / "fishing-cast.enabled").touch()
            if fishing_sale:
                (save / "fishing-sale.enabled").touch()
            if fishing_natural_reel:
                (save / "fishing-natural-reel.enabled").touch()
            if fishing_natural_crate:
                (save / "fishing-natural-crate.enabled").touch()
            if fishing_natural_bite:
                (save / "fishing-natural-bite.enabled").touch()
            if fishing_land:
                (save / "fishing-land.enabled").touch()
            if fishing_open:
                (save / "fishing-open.enabled").touch()
            for site in fishing_hardmode_sites:
                (save / f"fishing-{site}.enabled").touch()
            if fishing_furnace:
                (save / "fishing-furnace.enabled").touch()
            if fishing_greenwood:
                (save / "fishing-greenwood.enabled").touch()
            if fishing_moonbone:
                (save / "fishing-moonbone.enabled").touch()
            if fishing_awaken:
                (save / "fishing-awaken.enabled").touch()
            if fishing_reload:
                (save / "fishing-reload.enabled").touch()
            if fishing_restart:
                (save / "fishing-restart.enabled").touch()
            if fishing_crate:
                (save / "fishing-crate.enabled").touch()
            if fishing_crate_gate:
                (save / "fishing-crate-gate.enabled").touch()
            if fishing_crate_moonbone:
                (save / "fishing-crate-moonbone.enabled").touch()
            if starter_natural_slime:
                (save / "starter-natural-slime.enabled").touch()
                if starter_enemy != "slime":
                    (save / "starter-enemy.txt").write_text(starter_enemy, encoding="ascii")
                if starter_contest:
                    (save / "starter-pickup-contest.enabled").touch()
            if starter_awakening:
                (save / "starter-natural-awakening.enabled").touch()
            if summon_threshold:
                (save / "summon-site-threshold.enabled").touch()
            if summon_player_threshold:
                (save / "summon-player-threshold.enabled").touch()
            if summon_player_recovery:
                (save / "summon-player-recovery.enabled").touch()
            (save / "summons.enabled").touch()
            if unlocked:
                (save / "unlocked.enabled").touch()
            if persist:
                (save / "persist-summons.enabled").touch()
            if last_summon:
                (save / "last-summon.enabled").touch()
        elif ambient:
            (save / "ambient.enabled").touch()
            if visual:
                (save / "visual.enabled").touch()
            if roof:
                (save / "roof.enabled").touch()
        elif late_trial:
            (save / "late-trial.enabled").touch()
            if late_trial_token:
                (save / "late-trial-token.enabled").touch()
                (save / f"observe-{tooltip_stage}.enabled").touch()
            if late_trial_tooltip:
                (save / "focused-trial-tooltip.enabled").touch()
                (save / f"observe-{tooltip_stage}.enabled").touch()
                if not tooltip_through_clear:
                    (save / "focused-trial-sample-only.enabled").touch()
        elif progression:
            (save / "progression.enabled").touch()
        elif bosses:
            (save / "bosses.enabled").touch()
            if os.environ.get("XIANXIA_TEST_EARNED_BAGS") == "1":
                (save / "earned-catalog.enabled").touch()
            if core_bags:
                (save / "core-bags.enabled").touch()
            if furnace_slam:
                (save / "furnace-slam.enabled").touch()
                if furnace_slam_wall:
                    (save / "furnace-slam-wall.enabled").touch()
                if furnace_slam_breach:
                    (save / "furnace-slam-breach.enabled").touch()
                if furnace_slam_mine:
                    (save / "furnace-slam-mine.enabled").touch()
                if furnace_slam_late:
                    (save / "furnace-slam-late.enabled").touch()
                if furnace_slam_cancel:
                    (save / "furnace-slam-cancel.enabled").touch()
                if furnace_slam_reuse:
                    (save / "furnace-slam-reuse.enabled").touch()
            if scaling_players:
                (save / "boss-scaling-players.txt").write_text(str(scaling_players), encoding="ascii")
            if master:
                (save / "master.enabled").touch()
            if handoff:
                (save / "handoff.enabled").touch()
                if reconnect:
                    (save / "reconnect.enabled").touch()
        elif catalog:
            (save / "catalog.enabled").touch()
            if os.environ.get("XIANXIA_TEST_EXPERT_EQUIPMENT") == "1":
                (save / "catalog-equipment.enabled").touch()
        args = [dotnet, "tModLoader.dll", "-nosteam", "-xianxia-loopback", "-tmlsavedirectory", save,
                "-modpath", mods, "-port", port, "-pass", password, *extra]
        with (root / ((log_name or role) + ".log")).open("wb") as log:
            proc = subprocess.Popen(args, cwd=engine, stdin=subprocess.PIPE, stdout=log,
                stderr=subprocess.STDOUT, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
                env=dict(os.environ, FNA3D_FORCE_DRIVER="OpenGL", SDL_AUDIODRIVER="dummy"))
        processes.append(proc)
        return proc

    def wait_for(role, text, timeout=100):
        nonlocal server_versions
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            if any(proc.poll() is not None for proc in processes):
                raise RuntimeError("process exited before " + text)
            log = (root / (role + ".log")).read_text(encoding="utf8", errors="replace")
            if "An error occurred while loading XianXia" in log:
                raise RuntimeError(f"XianXia failed to load, see {root / (role + '.log')}")
            if "/ERROR]" in log or "/FATAL]" in log or "Loopback failure:" in log:
                raise RuntimeError("runtime error in " + role)
            if text in log:
                if dependencies and text.startswith("Loopback"):
                    if server_versions is None:
                        server_log = (root / "server.log").read_text(encoding="utf8", errors="replace")
                        server_versions = verify_loopback_mods(server_log, dependencies)
                    verify_loopback_mods(log, dependencies, server_versions)
                return
            time.sleep(0.5)
        raise TimeoutError(text)

    def children(role, target):
        prefix = f"Loopback children {role} target={target} slots="
        log = (root / (role + ".log")).read_text(encoding="utf8", errors="replace")
        matches = re.findall(re.escape(prefix) + r"([0-9,]+)", log)
        if len(matches) != 1 or len(set(matches[0].split(","))) not in (2, 3):
            raise RuntimeError("Missing or invalid child chains on " + role)
        return matches[0]

    def disconnect(proc, next_phase):
        boss = "SpiritVeinWyrm" if next_phase == "Replacement" else "ThunderMarshJiao"
        peer = "Reader1" if next_phase == "Replacement" else "Reader2"
        for role in ("server", "Reader0", peer):
            wait_for(role, f"Loopback chain verified {role} {boss} target=1")
        if next_phase == "Replacement":
            slots = children("server", 1)
            if any(children(role, 1) != slots for role in ("Reader0", peer)):
                raise RuntimeError("Child chains disagree before disconnect")
        proc.kill()
        proc.wait(timeout=10)
        proc.stdin.close()
        processes.remove(proc)
        wait_for("Reader0", f"Loopback chain verified Reader0 {boss} target=0")
        (root / "server" / (boss + ".observed")).touch()
        for role in ("server", "Reader0"):
            wait_for(role, f"Loopback chain verified {role} {boss} target=0")
            wait_for(role, f"Loopback released {role} slot=1 next={next_phase}")
            if next_phase == "Replacement":
                if children(role, 0) != slots:
                    raise RuntimeError("Child slots changed during retargeting")
                wait_for(role, f"Loopback family cleared {role}")

    def fixture(source, folder, sidecar):
        folder.mkdir(parents=True)
        shutil.copy2(source, folder)
        shutil.copy2(source.with_suffix(sidecar), folder)
        return folder / source.name

    def open_catalog():
        peers = ("Reader0", "Reader1")
        for name in peers:
            wait_for(name, f"Loopback catalog ready {name}")
        for name in peers:
            (root / name / "catalog-open.enabled").touch()
            wait_for(name, f"Loopback catalog done {name} count=12")
        for name in peers:
            (root / name / "catalog-finish.enabled").touch()
            wait_for(name, f"Loopback catalog isolated {name}")
            log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
            verify_catalog(log, name)
            if os.environ.get("XIANXIA_TEST_EXPERT_EQUIPMENT") == "1":
                rows = re.findall(rf"Loopback expert accessory {name} (\w+) equipped duplicate vanity", log)
                if sorted(rows) != sorted(expert for expert, _ in BAG_RULES.values()):
                    raise RuntimeError(f"{name}: missing expert equipment samples: {rows}")

    try:
        copy = fixture(world, root / "server" / "Worlds", ".twld")
        server_args = ["-server", "-ip", "127.0.0.1", "-noupnp", "-maxplayers", str(scaling_players or 2), "-world", copy]
        launch("server", server_args)
        wait_for("server", "Server started")
        if bosses:
            wait_for("server", f"Loopback difficulty server master={master}")
        clients = {}
        client_count = scaling_players or (1 if late_trial or furnace_slam_late else 2)
        for index in range(client_count):
            name = f"Reader{index}"
            player = fixture(readers / (name + ".plr"), root / name / "Players", ".tplr")
            joined = launch(name, ["-join", "127.0.0.1", "-player", player])
            clients[name] = joined
            wait_for("server", name + " has joined")
            wait_for(name, "Entering world with player: " + name + ", IsCloud=False")
            if not catalog and not bosses and not progression and not late_trial and not ambient and not summons and not casts and not commissions and not ammo and not pills and not companions and not tide and not cave_walk:
                wait_for("server", "Loopback seeded " + name)
        if furnace_slam:
            for name in clients:
                wait_for(name, f"Loopback furnace slam ready {name}")
            (root / "server" / "start-furnace-slam.enabled").touch()
            if furnace_slam_late:
                wait_for("server", "Loopback furnace slam warning held server")
                wait_for("Reader0", "Loopback furnace slam warning Reader0 ")
                guest = fixture(readers / "Reader1.plr", root / "Reader1" / "Players", ".tplr")
                clients["Reader1"] = launch("Reader1", ["-join", "127.0.0.1", "-player", guest])
                wait_for("Reader1", "Loopback furnace slam ready Reader1")
                warnings = []
                for name in ("server", *clients):
                    prefix = f"Loopback furnace slam warning {name} "
                    wait_for(name, prefix)
                    log = (root / f"{name}.log").read_text(encoding="utf8", errors="replace")
                    warnings.append(re.search(re.escape(prefix) + r"slot=(\d+) x=(\d+) y=(\d+)", log).groups())
                if len(set(warnings)) != 1:
                    raise RuntimeError(f"Late client received a different furnace warning: {warnings}")
                (root / "server" / "release-furnace-slam.enabled").touch()
            samples = []
            for name in ("server", *clients):
                prefix = f"Loopback furnace slam complete {name} "
                wait_for(name, prefix)
                log = (root / f"{name}.log").read_text(encoding="utf8", errors="replace")
                samples.append(tuple(map(int, re.search(re.escape(prefix) + r"id=(\d+) damage=(\d+) loss=(\d+)", log).groups())))
            owner_hit, guest_hit = samples[1][2] > 0, samples[2][2] > 0
            if (len({sample[:2] for sample in samples}) != 1
                or owner_hit != (not furnace_slam_late and not furnace_slam_cancel)
                or guest_hit != (not furnace_slam_cancel and (furnace_slam_breach or furnace_slam_late))):
                raise RuntimeError(f"Inconsistent furnace slam samples: {samples}")
            if furnace_slam_wall:
                wait_for("Reader1", "Loopback furnace slam wall verified Reader1")
            if furnace_slam_mine:
                for name in ("server", *clients):
                    wait_for(name, f"Loopback furnace slam pick opening {name} id={samples[0][0]}")
            elif furnace_slam_breach:
                wait_for("server", f"Loopback furnace slam wall removed server id={samples[0][0]}")
            if furnace_slam_cancel:
                wait_for("server", f"Loopback furnace slam source removed server id={samples[0][0]}")
                for name in ("server", *clients):
                    wait_for(name, f"Loopback furnace slam harmless fade {name} id={samples[0][0]}")
            if furnace_slam_reuse:
                replacements = []
                for name in ("server", *clients):
                    prefix = f"Loopback furnace slam same slot {name} "
                    wait_for(name, prefix)
                    log = (root / f"{name}.log").read_text(encoding="utf8", errors="replace")
                    replacements.append(re.search(re.escape(prefix) + r"slot=(\d+) from=(\d+) to=(\d+)", log).groups())
                if len(set(replacements)) != 1:
                    raise RuntimeError(f"Furnace source replacement identities disagree: {replacements}")
            print(f"Verified shared furnace slam and actual client health loss: {samples}", flush=True)
            return
        if scaling_players:
            wait_for("server", f"Loopback scaling matrix complete players={scaling_players}")
            log = (root / "server.log").read_text(encoding="utf8", errors="replace")
            rows = re.findall(r"Loopback scaling matrix (\w+) mode=([012]) players=(\d+) life=\d+ damage=\d+ defense=\d+", log)
            expected = {(bag.removesuffix("Bag"), str(mode), str(scaling_players)) for bag in BAG_RULES for mode in range(3)}
            if len(rows) != len(expected) or set(rows) != expected:
                raise RuntimeError(f"Incomplete live boss scaling matrix: {len(rows)} rows")
            print(f"Verified {len(rows)} boss spawns with {scaling_players} connected players", flush=True)
            return
        if cave_chest:
            structure = "Thunder shrine" if thunder_chest else "Heaven court" if court_chest else "Moonbone"
            if shallow_chest:
                structure = "Shallow chamber"
            if greenwood_chest:
                structure = "Greenwood garden"
            if sect_chest:
                structure = "Sect ruin"
            if furnace_chest:
                structure = "Furnace workshop"
            chest_log = f"Loopback {structure} chest"
            for name in clients:
                wait_for(name, f"{chest_log} {name} ready")
            (root / "moonbone-contend.enabled").touch()
            for name in clients:
                wait_for(name, f"{chest_log} {name} requested")
            (root / "moonbone-observe.enabled").touch()
            wait_for("server", f"{chest_log} server exclusive owner=")
            (root / "moonbone-release.enabled").touch()
            for name in clients:
                wait_for(name, f"{chest_log} {name} collected" if
                         f"owner={name}" in (root / "server.log").read_text(encoding="utf8", errors="replace")
                         else f"{chest_log} {name} opened empty")
            if shallow_contest:
                for name in clients:
                    wait_for(name, f"{chest_log} {name} mine ready")
                (root / "shallow-first-strikes.enabled").touch()
                for name in clients:
                    wait_for(name, f"{chest_log} {name} struck intact ore")
                (root / "shallow-finish-mining.enabled").touch()
                for name in clients:
                    wait_for(name, f"{chest_log} {name} contested stones=")
                    wait_for(name, f"{chest_log} {name} saved mining inventory")
                reconnects = [(name, name + "-reload") for name in clients]
            elif shallow_mine:
                owner = next(name for name in clients
                             if f"owner={name}" in (root / "server.log").read_text(encoding="utf8", errors="replace"))
                wait_for(owner, f"{chest_log} {owner} saved mining inventory")
                reconnects = [(owner, "miner-reload")]
            else:
                reconnects = [("Reader1", "Reader1-reload")]
            if greenwood_brew:
                owner = next(name for name in clients
                             if f"owner={name}" in (root / "server.log").read_text(encoding="utf8", errors="replace"))
                wait_for(owner, f"{chest_log} {owner} saved brewing inventory")
                reconnects = [(owner, "brewer-reload")]
            if furnace_smelt:
                owner = next(name for name in clients
                             if f"owner={name}" in (root / "server.log").read_text(encoding="utf8", errors="replace"))
                wait_for(owner, f"{chest_log} {owner} saved workshop inventory")
                reconnects = [(owner, "smelter-reload")]
            if sect_stock:
                owner = next(name for name in clients
                             if f"owner={name}" in (root / "server.log").read_text(encoding="utf8", errors="replace"))
                wait_for(owner, f"{chest_log} {owner} saved sect inventory")
                reconnects = [(owner, "sect-reload")]
            wait_for("server", f"{chest_log} server emptied, released and saved")
            for proc in reversed(processes):
                proc.terminate()
                proc.wait(timeout=10)
                proc.stdin.close()
            processes.clear()
            (root / "server" / "moonbone-reload.enabled").touch()
            launch("server", ["-server", "-ip", "127.0.0.1", "-noupnp", "-maxplayers", "2", "-world", copy], "server-reload")
            wait_for("server-reload", "Server started")
            for reconnect, reconnect_log in reconnects:
                player = root / reconnect / "Players" / (reconnect + ".plr")
                launch(reconnect, ["-join", "127.0.0.1", "-player", player], reconnect_log)
                wait_for("server-reload", f"{chest_log} server reloaded empty")
                wait_for(reconnect_log, f"{chest_log} {reconnect} opened empty")
                if shallow_mine:
                    wait_for(reconnect_log, f"{chest_log} {reconnect} reloaded mining inventory")
                if greenwood_brew:
                    wait_for(reconnect_log, f"{chest_log} {reconnect} reloaded brewing inventory potions=2 ingredients=0")
                if furnace_smelt:
                    wait_for(reconnect_log, f"{chest_log} {reconnect} reloaded workshop inventory")
                if sect_stock:
                    wait_for(reconnect_log, f"{chest_log} {reconnect} reloaded sect inventory")
            log_names = ["server", "Reader0", "Reader1", "server-reload", *(label for _, label in reconnects)]
            verify_moonbone_chest({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                                   for name in log_names},
                                  walk=moonbone_chest_walk or structure != "Moonbone", structure=structure,
                                  mine=shallow_mine, shallow_right=shallow_right, contest=shallow_contest,
                                  brew=greenwood_brew, greenwood_right=greenwood_right, smelt=furnace_smelt, smith=furnace_smith,
                                  sect_stock=sect_stock, furnace_index=furnace_index)
            print(f"Verified natural {structure} chest transfer and empty reopen before and after restart", flush=True)
            return
        if star_rope:
            if star_chest:
                for name in clients:
                    wait_for(name, f"Loopback Star rope {name} chest ready")
                (root / "star-chest-contend.enabled").touch()
                for name in clients:
                    wait_for(name, f"Loopback Star rope {name} chest requested")
                (root / "star-chest-observe.enabled").touch()
                wait_for("server", "Loopback Star rope server chest exclusive owner=")
                (root / "star-chest-release.enabled").touch()
            for name in clients:
                wait_for(name, f"Loopback Star rope {name} returned")
            log_names = ["server", "Reader0", "Reader1"]
            if star_chest:
                wait_for("server", "Loopback Star rope server chest emptied, released and saved")
                for proc in reversed(processes):
                    proc.terminate()
                    proc.wait(timeout=10)
                    proc.stdin.close()
                processes.clear()
                (root / "server" / "star-rope-reload.enabled").touch()
                launch("server", ["-server", "-ip", "127.0.0.1", "-noupnp", "-maxplayers", "2", "-world", copy], "server-reload")
                wait_for("server-reload", "Server started")
                player = root / "Reader1" / "Players" / "Reader1.plr"
                launch("Reader1", ["-join", "127.0.0.1", "-player", player], "Reader1-reload")
                wait_for("server-reload", "Loopback Star rope server reloaded empty chest")
                wait_for("Reader1-reload", "Loopback Star rope Reader1 returned")
                log_names.extend(["server-reload", "Reader1-reload"])
            verify_star_rope({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                              for name in log_names}, chest=star_chest)
            print("Verified native Star Abyss passage round trip on both clients", flush=True)
            return
        if thunder_land:
            for name in clients:
                wait_for(name, f"Loopback Thunder shrine {name} landed")
            verify_thunder_landing({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                                    for name in ("server", "Reader0", "Reader1")})
            print("Verified native Thunder shrine landing on both clients", flush=True)
            return
        if cave_walk:
            structure = "heaven court" if court_walk else "moonbone"
            for name in ("Reader0", "Reader1"):
                wait_for(name, f"Loopback {structure} walk {name} leg=out ")
            verify_cave_walk({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                              for name in ("server", "Reader0", "Reader1")}, structure, court_number if court_walk else None)
            print(f"Verified {structure} cave to landing traversal on both clients", flush=True)
            return
        if tide:
            roles = ("server", "Reader0", "Reader1")
            for step in range(10 if tide_natural else 9):
                for name in roles:
                    (root / name / f"tide-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback tide {name} step={step} ", timeout=(250 if step == 8 else 135) if tide_natural else 100)
            for name in roles:
                (root / name / f"tide-{10 if tide_natural else 9}.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback tide pickup {name} ")
            verify_tide({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                         for name in roles}, natural=tide_natural)
            print("Verified Spirit Tide start, pause, waves, dawn, restart and pearl", flush=True)
            return
        def verify_cultivator(reader0_log):
            logs = (("server", "server"), ("Reader0", reader0_log), ("Reader1", "Reader1"))
            for step, result in ((50, "hit"), (52, "dodge"), (54, "cover")):
                for name, _ in logs:
                    (root / name / f"companion-{step}.enabled").touch()
                for name, log_name in logs:
                    wait_for(log_name, f"Loopback cultivator warning {name} left step={step}")
                    wait_for(log_name, f"Loopback cultivator {result} {name} target=")
                for name, _ in logs:
                    (root / name / f"companion-{step + 1}.enabled").touch()
                for name, log_name in logs:
                    wait_for(log_name, f"Loopback cultivator cleanup {name} step={step + 1}")

        if companions and os.environ.get("XIANXIA_TEST_HEAVEN_POPULATION") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles:
                (root / role / "companion-214.enabled").touch()
            court_number = int(os.environ.get("XIANXIA_TEST_HEAVEN_COURT", "1"))
            site_prefix = f"Loopback heaven population site court={court_number} "
            wait_for("server", site_prefix)
            server_log = (root / "server.log").read_text(encoding="utf8", errors="replace")
            site = re.search(re.escape(site_prefix) + r"x=\d+ y=\d+ size=\d+x\d+ difficulty=\d+ seed=(.+)", server_log)
            if not site:
                raise RuntimeError("Missing generated heaven court world identity")
            expected_seed = os.environ.get("XIANXIA_TEST_HEAVEN_SEED")
            if expected_seed is not None and site.group(1) != expected_seed:
                raise RuntimeError(f"Heaven court fixture seed mismatch: expected {expected_seed!r}, found {site.group(1)!r}")
            print(site.group(0), flush=True)
            for role in roles[1:]:
                wait_for(role, f"Loopback heaven population ready {role}")
            if os.environ.get("XIANXIA_TEST_SHALLOW_CONTACT") == "1":
                target = os.environ.get("XIANXIA_TEST_SHALLOW_CONTACT_TARGET", "slime")
                contact_types = {"slime": "WanderingSpiritSlime", "worm": "ShatteredJadeWorm", "worm-dash": "ShatteredJadeWorm",
                                 "worm-wall": "ShatteredJadeWorm",
                                 "worm-retarget": "ShatteredJadeWorm",
                                 "bat": "TalismanBat", "bat-shot": "TalismanBatBolt", "bat-wall": "TalismanBatBolt",
                                 "bat-impact": "TalismanBatBolt", "bat-dodge": "TalismanBatBolt"}
                enemy_name = contact_types.get(target)
                if enemy_name is None:
                    raise ValueError(f"Unknown shallow contact target: {target!r}")
                (root / "shallow-contact-start.enabled").touch()
                wait_for("server", "Loopback shallow contact natural slot=", timeout=240)
                for role in roles:
                    wait_for(role, f"Loopback shallow contact ready {role} ")
                (root / "shallow-contact-expose.enabled").touch()
                if target == "worm-wall":
                    wait_for("server", "Loopback shallow worm wall built server remaining=")
                    for role in roles:
                        wait_for(role, f"Loopback shallow worm wall cancelled {role}")
                    wait_for("server", "Loopback shallow worm wall removed server ticks=")
                    for role in roles:
                        wait_for(role, f"Loopback shallow worm wall opened {role}")
                    wait_for("server", "Loopback shallow worm rebuilt server ticks=")
                if target == "worm-retarget":
                    wait_for("server", "Loopback shallow worm switched server target=1 remaining=")
                    for role in roles:
                        wait_for(role, f"Loopback shallow worm old warning {role} target=0 ")
                        wait_for(role, f"Loopback shallow worm old warning cleared {role} target=1")
                    wait_for("server", "Loopback shallow worm retarget rebuilt server ticks=")
                if target in ("worm-dash", "worm-wall", "worm-retarget"):
                    for role in roles:
                        wait_for(role, f"Loopback shallow worm warning {role} remaining=")
                        wait_for(role, f"Loopback shallow worm dash {role} sequence=")
                    sequences = {re.search(rf"Loopback shallow worm dash {role} sequence=(\d+)",
                                           (root / f"{role}.log").read_text(encoding="utf8", errors="replace")).group(1)
                                 for role in roles}
                    if len(sequences) != 1:
                        raise RuntimeError(f"Clients observed different shallow worm dash sequences: {sequences}")
                if target == "bat-wall":
                    wait_for("server", "Loopback shallow bat wall built server remaining=", timeout=180)
                    for role in roles:
                        wait_for(role, f"Loopback shallow bat wall cancelled {role}")
                    wait_for("server", "Loopback shallow bat wall removed server ticks=")
                    for role in roles:
                        wait_for(role, f"Loopback shallow bat wall opened {role}")
                if target in ("bat-shot", "bat-wall", "bat-impact", "bat-dodge"):
                    for role in roles:
                        wait_for(role, f"Loopback shallow bat warning {role} remaining=", timeout=180)
                        wait_for(role, f"Loopback shallow bat bolt {role} id=")
                    ids = {re.search(rf"Loopback shallow bat bolt {role} id=(\d+)",
                                     (root / f"{role}.log").read_text(encoding="utf8", errors="replace")).group(1)
                           for role in roles}
                    if len(ids) != 1:
                        raise RuntimeError(f"Clients observed different shallow bat bolt ids: {ids}")
                if target == "bat-impact":
                    bolt_id = next(iter(ids))
                    wait_for("server", f"Loopback shallow bat impact wall server id={bolt_id} ")
                    wait_for("server", f"Loopback shallow bat impact collision server id={bolt_id} ")
                    for role in roles:
                        wait_for(role, f"Loopback shallow bat impact settled {role} id={bolt_id} life=100 observer=100")
                    print("Verified native Talisman Bat bolt tile collision without player damage", flush=True)
                elif target == "bat-dodge":
                    bolt_id = next(iter(ids))
                    for role in roles:
                        wait_for(role, f"Loopback shallow bat dodge passed {role} id={bolt_id} rise=")
                        wait_for(role, f"Loopback shallow bat dodge settled {role} id={bolt_id} life=100 observer=100")
                    print("Verified engine-resolved movement dodges the locked Talisman Bat bolt", flush=True)
                else:
                    receiver = "Reader1" if target == "worm-retarget" else "Reader0"
                    wait_for(receiver, f"Loopback shallow contact native hit {receiver} damage=")
                    hit_log = (root / f"{receiver}.log").read_text(encoding="utf8", errors="replace")
                    hit = re.search(rf"Loopback shallow contact native hit {receiver} damage=(\d+) defense=(\d+) type={enemy_name}\b", hit_log)
                    if not hit:
                        raise RuntimeError(f"Shallow contact hit did not come from {enemy_name}")
                    damage, defense = map(int, hit.groups())
                    if not 0 < damage < 100 or defense != 0:
                        raise RuntimeError(f"Unexpected shallow contact sample: damage={damage}, defense={defense}")
                    for role in roles:
                        wait_for(role, f"Loopback shallow contact settled {role} loss={damage} life={100 - damage} observer=100")
                    print(f"Verified native {enemy_name} contact and life synchronization: damage={damage}", flush=True)
                for role in roles:
                    (root / role / "heaven-population-finish.enabled").touch()
                    wait_for(role, f"Loopback heaven population finished {role}")
                return
            (root / "server" / "heaven-population-start.enabled").touch()
            shallow = os.environ.get("XIANXIA_TEST_SHALLOW_POPULATION") == "1"
            recovery = os.environ.get("XIANXIA_TEST_HEAVEN_RECOVERY") == "1"
            harvest = os.environ.get("XIANXIA_TEST_HEAVEN_HARVEST") == "1"
            if shallow:
                if recovery:
                    raise ValueError("Spawn-cap recovery is reserved for the Heaven Court population audit")
                wait_for("server", "Loopback shallow population preHardmode=True", timeout=10)
                wait_for("server", "Loopback heaven population early ticks=7200 ", timeout=240)
                phases = ["early"]
            else:
                wait_for("server", "Loopback heaven population gated ticks=3600 ", timeout=140)
                wait_for("server", "Loopback heaven population unlocked ticks=" if recovery
                         else "Loopback heaven population unlocked ticks=7200 ", timeout=240)
                phases = ["gated", "unlocked"]
            if recovery:
                phases.append("recovery")
                wait_for("server", "Loopback heaven recovery cleared=", timeout=120)
                wait_for("server", "Loopback heaven population recovery ticks=3600 ", timeout=140)
                wait_for("server", "Loopback heaven recovery below cap", timeout=3)
            elif harvest:
                phases.append("harvest")
                wait_for("server", "Loopback heaven yield initial=", timeout=240)
            log = (root / "server.log").read_text(encoding="utf8", errors="replace")
            for phase in phases:
                match = re.search(rf"Loopback heaven population {phase} ticks=\d+ candidates=(\d+).*", log)
                if not match:
                    raise RuntimeError(f"Missing natural heaven court population summary for {phase}")
                pressure = re.search(rf"Loopback heaven pressure {phase} checks=(\d+) capped=(\d+) searches=(\d+).*", log)
                if not pressure:
                    raise RuntimeError(f"Missing natural heaven court spawn pressure for {phase}")
                checks, capped, searches = map(int, pressure.groups())
                if checks <= 0 or capped + searches > checks or int(match.group(1)) > searches:
                    raise RuntimeError(f"Inconsistent natural heaven court spawn pressure for {phase}")
                if phase == "recovery" and (searches == 0 or int(match.group(1)) == 0):
                    raise RuntimeError("Natural heaven court did not resume spawn searches and candidates after clearing")
                print(pressure.group(0), flush=True)
                print(match.group(0), flush=True)
            if recovery:
                for summary in re.findall(r"Loopback heaven recovery (?:cleared=|below cap).*", log):
                    print(summary, flush=True)
            elif harvest:
                print(re.search(r"Loopback heaven yield initial=.*", log).group(0), flush=True)
            for role in roles:
                (root / role / "heaven-population-finish.enabled").touch()
                wait_for(role, f"Loopback heaven population finished {role}")
            return
        if companions and os.environ.get("XIANXIA_TEST_TABLET_GUARD_SPAWN") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles:
                (root / role / "companion-213.enabled").touch()
            wait_for("server", "Loopback tablet spawn gated candidates=", timeout=150)
            for role in roles:
                wait_for(role, f"Loopback tablet spawn natural {role}", timeout=200)
            if os.environ.get("XIANXIA_TEST_TABLET_GUARD_LOOT") == "1":
                pickup = os.environ.get("XIANXIA_TEST_TABLET_GUARD_PICKUP") == "1"
                capacity = pickup and os.environ.get("XIANXIA_TEST_TABLET_GUARD_CAPACITY") == "1"
                partial = capacity and os.environ.get("XIANXIA_TEST_TABLET_GUARD_PARTIAL") == "1"
                contest = pickup and os.environ.get("XIANXIA_TEST_TABLET_GUARD_CONTEST") == "1"
                if capacity and contest:
                    raise ValueError("Run Tablet Guard capacity and pickup contest as separate scenarios")
                found = set()
                for cycle in range(16):
                    for role in roles:
                        (root / role / f"tablet-loot-{cycle}-defeat.enabled").touch()
                    prefix = f"Loopback tablet loot server cycle={cycle}"
                    wait_for("server", prefix, timeout=180)
                    server_log = (root / "server.log").read_text(encoding="utf8", errors="replace")
                    decree, jade = re.search(re.escape(prefix) + r" decree=([0-2]) jade=([0-2])", server_log).groups()
                    for role in roles[1:]:
                        (root / role / f"tablet-loot-{cycle}-expect-{decree}-{jade}.enabled").touch()
                        wait_for(role, f"Loopback tablet loot {role} cycle={cycle} decree={decree} jade={jade}")
                    found.update(material for material, count in (("decree", decree), ("jade", jade)) if count != "0")
                    check_capacity = capacity and (decree != "0" or jade != "0")
                    check_partial = partial and "2" in (decree, jade)
                    if check_capacity:
                        for role in roles:
                            if check_partial:
                                (root / role / f"tablet-loot-{cycle}-partial.enabled").touch()
                            (root / role / f"tablet-loot-{cycle}-capacity.enabled").touch()
                        for role in roles:
                            wait_for(role, f"Loopback tablet loot full {role} cycle={cycle} decree={decree} jade={jade}")
                        for role in roles:
                            (root / role / f"tablet-loot-{cycle}-space.enabled").touch()
                        for role in roles:
                            wait_for(role, f"Loopback tablet loot space {role} cycle={cycle}")
                    if contest and (decree != "0" or jade != "0"):
                        for role in roles:
                            (root / role / f"tablet-loot-{cycle}-contest.enabled").touch()
                        for role in roles:
                            wait_for(role, f"Loopback tablet loot staged {role} cycle={cycle}")
                        release = str(int(time.time() * 1000) + 2000)
                        for role in roles:
                            marker = root / role / f"tablet-loot-{cycle}-release.txt"
                            temporary_marker = marker.with_suffix(".tmp")
                            temporary_marker.write_text(release, encoding="ascii")
                            temporary_marker.replace(marker)
                        prefix = f"Loopback tablet loot contested server cycle={cycle} split="
                        wait_for("server", prefix)
                        server_log = (root / "server.log").read_text(encoding="utf8", errors="replace")
                        split = re.search(re.escape(prefix) + r"([0-2](?:-[0-2]){3})", server_log).group(1)
                        for role in roles[1:]:
                            (root / role / f"tablet-loot-{cycle}-split-{split}.enabled").touch()
                        for role in roles[1:]:
                            wait_for(role, f"Loopback tablet loot contested {role} cycle={cycle} split={split}")
                    elif pickup:
                        for role in roles:
                            (root / role / f"tablet-loot-{cycle}-pickup.enabled").touch()
                        if check_partial:
                            owner_decree, owner_jade = int(decree) // 2, int(jade) // 2
                            world_decree, world_jade = int(decree) - owner_decree, int(jade) - owner_jade
                            for role in roles:
                                wait_for(role, f"Loopback tablet loot partial {role} cycle={cycle} owner={owner_decree}/{owner_jade} world={world_decree}/{world_jade}")
                            for role in roles:
                                (root / role / f"tablet-loot-{cycle}-peer-pickup.enabled").touch()
                            for role in roles:
                                wait_for(role, f"Loopback tablet loot remainder {role} cycle={cycle} owner={owner_decree}/{owner_jade} peer={world_decree}/{world_jade}")
                        else:
                            for role in roles:
                                wait_for(role, f"Loopback tablet loot picked {role} cycle={cycle} decree={decree} jade={jade} observer=0")
                        if check_capacity:
                            (root / "Reader0" / f"tablet-loot-{cycle}-restore.enabled").touch()
                            wait_for("Reader0", f"Loopback tablet loot restored Reader0 cycle={cycle}")
                            for role in ("server", "Reader1"):
                                (root / role / f"tablet-loot-{cycle}-restore.enabled").touch()
                                wait_for(role, f"Loopback tablet loot restored {role} cycle={cycle}")
                    else:
                        for role in roles:
                            (root / role / f"tablet-loot-{cycle}-clear.enabled").touch()
                            wait_for(role, f"Loopback tablet loot cleared {role} cycle={cycle}")
                    if check_partial or not partial and len(found) == 2:
                        break
                else:
                    target = "a stack of two" if partial else "both materials"
                    raise RuntimeError(f"Did not observe {target} within 16 natural Tablet Guard kills")
                if partial:
                    print(f"Verified Tablet Guard partial pickup and remainder across {cycle + 1} natural kills", flush=True)
                else:
                    print(f"Verified both Tablet Guard drops across {cycle + 1} natural kills", flush=True)
            for role in reversed(roles):
                (root / role / "tablet-guard-spawn-cleanup.enabled").touch()
                wait_for(role, f"Loopback tablet spawn cleaned {role}")
            print("Verified natural post-Golem Tablet Guard spawn on both clients", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_TABLET_GUARD_PURSUIT") == "1":
            roles = ("server", "Reader0", "Reader1")
            pursuit_wall = os.environ.get("XIANXIA_TEST_TABLET_GUARD_PURSUIT_WALL") == "1"
            for role in roles:
                (root / role / "companion-212.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback tablet pursuit ready {role}")
            for role in (*roles[1:], roles[0]):
                (root / role / "tablet-guard-pursuit-start.enabled").touch()
            if pursuit_wall:
                for role in roles:
                    wait_for(role, f"Loopback tablet pursuit blocked {role} target=0")
                (root / "server" / "tablet-guard-pursuit-open.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback tablet pursuit opened {role}")
            for role in roles:
                wait_for(role, f"Loopback tablet pursuit crossed {role} target=0")
            for role in roles:
                (root / role / "tablet-guard-pursuit-cleanup.enabled").touch()
                wait_for(role, f"Loopback tablet pursuit cleaned {role}")
            obstacle = "after opening a wall" if pursuit_wall else "across a step"
            print(f"Verified natural Tablet Guard pursuit {obstacle} on both clients", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_TABLET_GUARD_PUSH") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles:
                (root / role / "companion-210.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback tablet guard ready {role}")
            for role in (*roles[1:], roles[0]):
                (root / role / "tablet-guard-start.enabled").touch()
            if os.environ.get("XIANXIA_TEST_TABLET_GUARD_WALL") == "1":
                wait_for("server", "Loopback tablet guard blocked server active charge")
                for role in roles[1:]:
                    wait_for(role, f"Loopback tablet guard blocked {role} no horizontal impulse")
                (root / "server" / "tablet-guard-open.enabled").touch()
            disconnected = os.environ.get("XIANXIA_TEST_TABLET_GUARD_DISCONNECT") == "1"
            if disconnected:
                wait_for("server", "Loopback tablet guard active charge before disconnect")
                departing = clients.pop("Reader0")
                departing.kill()
                departing.wait(timeout=10)
                departing.stdin.close()
                processes.remove(departing)
                wait_for("server", "Reader0 has left.")
            wait_for("server", "Loopback tablet guard push server charged and completed")
            swapped = disconnected or os.environ.get("XIANXIA_TEST_TABLET_GUARD_SWAP") == "1"
            if swapped:
                wait_for("server", "Loopback tablet guard old charge cancelled")
                wait_for("server", "Loopback tablet guard fresh windup ticks=160")
            if not disconnected:
                wait_for("Reader0", f"Loopback tablet guard push Reader0 target={not swapped}")
            wait_for("Reader1", f"Loopback tablet guard push Reader1 target={swapped}")
            print("Verified live Tablet Guard target displacement and spectator exclusion", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_RARE_LAMP_VISUAL") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step in range(180, 183):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback rare lamp visual {role} step={step}")
            print("Verified the rare lamp lights the scene on both rendered clients", flush=True)
            return
        monuments = os.environ.get("XIANXIA_TEST_MONUMENT_PLACEMENT") == "1"
        if companions and (monuments or os.environ.get("XIANXIA_TEST_RARE_DECORATION_PLACEMENT") == "1"):
            roles = ("server", "Reader0", "Reader1")
            if monuments:
                names = tuple(boss + "Monument" for boss in (
                    "SpiritVeinWyrm", "GardenWarden", "BlackFurnaceIronGolem", "TribulationCloudAvatar",
                    "ThunderMarshJiao", "AbyssalStarWomb", "FormlessSwordSoul", "GreenwoodMedicineKingEcho",
                    "HeavenTabletGuardian", "BrokenHeavenInspector", "MoonboneImmortal", "OldHeavenDaoCore"))
            else:
                names = ("SpiritVeinWyrmTrophy", "AbyssalStarWombLamp", "MedicineKingCauldronDecoration", "SilentTabletDecoration")
            start = 190 if monuments else 172
            for step, name in enumerate(names, start):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback decoration placement {role} {name} stack=1")
            end = start + len(names)
            if monuments:
                for role in roles:
                    (root / role / f"companion-{end}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback monument removal {role} count={len(names)}")
                end += 1
            for role in roles:
                (root / role / f"companion-{end}.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback decoration placement {role} restored")
            if monuments:
                for step in range(end + 1, end + 4):
                    for role in roles:
                        (root / role / f"companion-{step}.enabled").touch()
                    for role in roles:
                        wait_for(role, f"Loopback monument pickup verified {role} step={step}")
            print(f"Verified live hotbar placement for {len(names)} decorations", flush=True)
            return
        saved_pet = os.environ.get("XIANXIA_TEST_SAVED_RARE_PET")
        if companions and saved_pet in ("golem", "tablet"):
            roles = ("server", "Reader0", "Reader1")
            for step, active in ((170, True), (171, False)):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback saved rare pet {role} {saved_pet} active={active}")
            print(f"Verified a saved {saved_pet} pet restored automatically and dismissed across a live session", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_RARE_DECORATIONS_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step in range(160, 167):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback rare decorations verified {role} step={step}")
            print("Verified live rare decorations, lamp wiring, and full/open inventory pickup", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_RARE_PETS_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            log_names = dict(zip(roles, roles))
            full_pet_steps = (*range(150, 160), 168, 169)

            def pet_steps(steps, suffix=""):
                for step in steps:
                    for role in roles:
                        (root / role / f"companion-{step}.enabled").touch()
                    marker = "ready" if step % 2 else "verified"
                    for role in roles:
                        wait_for(log_names[role], f"Loopback rare pets {marker} {role} step={step}{suffix}")

            reconnect_pet = os.environ.get("XIANXIA_TEST_RARE_PET_RECONNECT")
            if reconnect_pet in ("1", "golem"):
                departure_step = 154 if reconnect_pet == "golem" else 158
                pet_steps(range(150, departure_step))
                for role in roles:
                    (root / role / "rare-pet-reconnect.enabled").touch()
                    if reconnect_pet == "golem":
                        (root / role / "rare-pet-golem-reconnect.enabled").touch()
                    for step in range(150, departure_step):
                        (root / role / f"companion-{step}.enabled").unlink()
                departing = clients.pop("Reader0")
                departing.kill()
                departing.wait(timeout=10)
                departing.stdin.close()
                processes.remove(departing)
                for role in ("server", "Reader1"):
                    (root / role / f"companion-{departure_step}.enabled").touch()
                    wait_for(role, f"Loopback rare pet reconnect {role} vacant=True slot=0")

                save = root / "Reader0"
                (save / "rare-pet-returning.enabled").touch()
                for suffix in (".plr", ".tplr"):
                    shutil.copy2(readers / ("Reader0" + suffix), save / "Players")
                log_names["Reader0"] = "Reader0-pet-return"
                launch("Reader0", ["-join", "127.0.0.1", "-player", save / "Players" / "Reader0.plr"],
                       log_names["Reader0"])
                wait_for(log_names["Reader0"], "Entering world with player: Reader0, IsCloud=False")
                for role in roles:
                    (root / role / "companion-159.enabled").touch()
                for role in roles:
                    wait_for(log_names[role], f"Loopback rare pet reconnect {role} vacant=False slot=0")
                    (root / role / f"companion-{departure_step}.enabled").unlink(missing_ok=True)
                    (root / role / "companion-159.enabled").unlink()
                return_steps = (150, 151, 152, 153, 168, 169) if reconnect_pet == "golem" else full_pet_steps
                pet_steps(return_steps, " after reconnect")
                print("Verified rare pet cleanup and resummon after the owner disconnected and rejoined", flush=True)
                return
            pet_steps(full_pet_steps)
            print("Verified live rare pet summon, reuse, replacement and dismissal", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_RARE_VANITY_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step in (140, 142, 144, 146, 148):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    if step == 140:
                        wait_for(role, f"Loopback rare vanity baseline {role}")
                    else:
                        wait_for(role, f"Loopback rare vanity appearance {role} step={step}")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback rare vanity cleanup {role} step={step + 1}")
            print("Verified live rare mask and robe appearance replacement and removal", flush=True)
            return
        rare_wings = os.environ.get("XIANXIA_TEST_RARE_WINGS_ONLY") == "1"
        if companions and (rare_wings or os.environ.get("XIANXIA_TEST_CLOUD_BOTTLE_JUMP_ONLY") == "1"):
            roles = ("server", "Reader0", "Reader1")
            probe = "rare wing" if rare_wings else "cloud jump"
            cases = ((136, "flight=120"), (138, "flight=180")) if rare_wings else ((132, "extra jumps=1"), (134, "extra jumps=1"))
            for step, outcome in cases:
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback {probe} ready {role} step={step}")
                (root / "Reader0" / f"cloud-jump-go-{step}.enabled").touch()
                wait_for("Reader0", f"Loopback {probe} input Reader0 step={step} {outcome}")
                for role in ("server", "Reader1"):
                    wait_for(role, f"Loopback {probe} synchronized {role} step={step}")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback {probe} cleanup {role} step={step + 1}")
            print(f"Verified live {probe} input and networked ascent", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_CLOUD_BOTTLE_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step, result in ((128, "protected"), (130, "unequipped")):
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback cloud bottle ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback cloud bottle {result} {role} target=")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback cloud bottle cleanup {role} step={step + 1}")
            print("Verified live Cloud Bottle immunity and damage against Tesla Turret bolts", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_CLOUDLING_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step, result in ((118, "hit"), (120, "source loss"), (122, "warning loss")):
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback cloudling ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback cloudling warning {role} step={step}")
                    if result != "warning loss":
                        wait_for(role, f"Loopback cloudling strike {role} step={step}")
                    wait_for(role, f"Loopback cloudling {result} {role} target=")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback cloudling cleanup {role} step={step + 1}")
            print("Verified live cloudling collision and source loss before and after lightning release", flush=True)
            return
        garden_vine = os.environ.get("XIANXIA_TEST_GARDEN_VINE_ONLY") == "1"
        summoned_soul = os.environ.get("XIANXIA_TEST_SUMMONED_SOUL_ONLY") == "1"
        if companions and (summoned_soul or garden_vine or os.environ.get("XIANXIA_TEST_TALISMAN_BAT_ONLY") == "1"):
            roles = ("server", "Reader0", "Reader1")
            if summoned_soul:
                enemy, cases = "summoned soul", ((124, "dodge"), (126, "hit"))
            elif garden_vine:
                enemy = "garden vine"
                cases = ((106, "dodge"), (108, "hit"), (110, "range"), (112, "range"), (114, "dodge"), (116, "source loss"))
            else:
                enemy, cases = "talisman bat", ((100, "dodge"), (102, "hit"), (104, "wall"))
            for step, result in cases:
                case_enemy = "summoned vine" if step in (114, 116) else enemy
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback {case_enemy} ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback {case_enemy} warning {role} left step={step}", timeout=150)
                    if result == "source loss":
                        wait_for(role, f"Loopback {case_enemy} live bolt {role}")
                    stage = f" step={step}" if result == "range" else ""
                    wait_for(role, f"Loopback {case_enemy} {result} {role}{stage} target=")
                if result == "wall":
                    (root / "server" / "talisman-bat-remove-wall.enabled").touch()
                    for role in roles:
                        wait_for(role, f"Loopback talisman bat rebuilt warning {role} right", timeout=150)
                        wait_for(role, f"Loopback talisman bat rebuilt dodge {role} target=400 observer=400")
                if garden_vine and step == 112:
                    for role in (*roles[1:], roles[0]):
                        (root / role / "garden-vine-reenter-range.enabled").touch()
                    for role in roles:
                        wait_for(role, f"Loopback garden vine rebuilt warning {role} right")
                        wait_for(role, f"Loopback garden vine rebuilt dodge {role} target=400 observer=400")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback {case_enemy} cleanup {role} step={step + 1}")
            print(f"Verified live {enemy} cases across two clients: {', '.join(result for _, result in cases)}", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_JADE_WORM_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles[1:]:
                (root / role / "companion-94.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback jade worm ready {role} step=94")
            (root / "server" / "companion-94.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm warning {role} left step=94")
                wait_for(role, f"Loopback jade worm dash {role} up-left after target switched right")
            for role in roles:
                (root / role / "companion-95.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm cleanup {role} step=95")
            for role in roles[1:]:
                (root / role / "companion-96.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback jade worm ready {role} step=96")
            (root / "server" / "companion-96.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm warning {role} left step=96")
                wait_for(role, f"Loopback jade worm harmless overlap {role}")
                wait_for(role, f"Loopback jade worm contact hit {role} target=")
            for role in roles:
                (root / role / "companion-97.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm cleanup {role} step=97")
            for role in roles[1:]:
                (root / role / "companion-98.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback jade worm ready {role} step=98")
            (root / "server" / "companion-98.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm warning {role} left step=98")
                wait_for(role, f"Loopback jade worm wall {role} target=400 observer=400")
            (root / "server" / "jade-worm-remove-wall.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm rebuilt warning {role} right")
                wait_for(role, f"Loopback jade worm rebuilt dash {role} up-right")
            for role in roles:
                (root / role / "companion-99.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback jade worm cleanup {role} step=99")
            print("Verified live Shattered Jade Worm locked dash, contact, and fresh windup after wall removal", flush=True)
            return
        if companions and (os.environ.get("XIANXIA_TEST_IRON_SHARD_ONLY") == "1"
                           or os.environ.get("XIANXIA_TEST_SUMMONED_SHARD_ONLY") == "1"):
            roles = ("server", "Reader0", "Reader1")
            for step, neighbors in ((86, 2), (88, 1)):
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback iron shard ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback iron shard warning {role} left step={step}")
                    wait_for(role, f"Loopback iron shard swarm dash {role} step={step} neighbors={neighbors} after target switched right")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback iron shard cleanup {role} step={step + 1}")
            for role in roles[1:]:
                (root / role / "companion-90.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback iron shard ready {role} step=90")
            (root / "server" / "companion-90.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback iron shard warning {role} left step=90")
                wait_for(role, f"Loopback iron shard harmless overlap {role}")
                wait_for(role, f"Loopback iron shard contact hit {role} target=")
            for role in roles:
                (root / role / "companion-91.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback iron shard cleanup {role} step=91")
            for role in roles[1:]:
                (root / role / "companion-92.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback iron shard ready {role} step=92")
            (root / "server" / "companion-92.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback iron shard warning {role} left step=92")
                wait_for(role, f"Loopback iron shard wall {role} neighbors=2 target=400 observer=400")
            (root / "server" / "iron-shard-remove-wall.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback iron shard rebuilt warning {role} right")
                wait_for(role, f"Loopback iron shard rebuilt hit {role} target=")
            for role in roles:
                (root / role / "companion-93.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback iron shard cleanup {role} step=93")
            print("Verified live Iron Shard Spirit swarm speed, charge contact, wall cancellation, and fresh windup", flush=True)
            return
        if companions and (os.environ.get("XIANXIA_TEST_CELESTIAL_PUPPET_ONLY") == "1"
                           or os.environ.get("XIANXIA_TEST_SUMMONED_PUPPET_ONLY") == "1"):
            roles = ("server", "Reader0", "Reader1")
            for role in roles[1:]:
                (root / role / "companion-76.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback celestial puppet ready {role} step=76")
            (root / "server" / "companion-76.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet opening warning {role} left")
                wait_for(role, f"Loopback celestial puppet dash {role} left")
                wait_for(role, f"Loopback celestial puppet jumping shot warning {role} left step=76")
                wait_for(role, f"Loopback celestial puppet jump and bolt {role}")
                wait_for(role, f"Loopback celestial puppet warning {role} left")
                wait_for(role, f"Loopback celestial puppet charge {role} left after target switched right")
            for role in roles:
                (root / role / "companion-77.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet cleanup {role} step=77")
            for role in roles[1:]:
                (root / role / "companion-78.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback celestial puppet ready {role} step=78")
            (root / "server" / "companion-78.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet harmless overlap {role}")
                wait_for(role, f"Loopback celestial puppet contact hit {role} target=")
            for role in roles:
                (root / role / "companion-79.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet cleanup {role} step=79")
            for role in roles[1:]:
                (root / role / "companion-80.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback celestial puppet ready {role} step=80")
            (root / "server" / "companion-80.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet wall {role} target=400 observer=400")
            (root / "server" / "celestial-puppet-remove-wall.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet rebuilt warning {role}")
                wait_for(role, f"Loopback celestial puppet rebuilt charge {role} left after target switched right")
            for role in roles:
                (root / role / "companion-81.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet cleanup {role} step=81")
            for role in roles[1:]:
                (root / role / "companion-82.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback celestial puppet ready {role} step=82")
            (root / "server" / "companion-82.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet opening contact warning {role}")
                wait_for(role, f"Loopback celestial puppet opening harmless overlap {role}")
                wait_for(role, f"Loopback celestial puppet opening contact hit {role} target=")
            for role in roles:
                (root / role / "companion-83.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet cleanup {role} step=83")
            for role in roles[1:]:
                (root / role / "companion-84.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback celestial puppet ready {role} step=84")
            (root / "server" / "companion-84.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet jumping shot warning {role} left step=84")
                wait_for(role, f"Loopback celestial puppet jumping shot hit {role} target=")
            for role in roles:
                (root / role / "companion-85.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback celestial puppet cleanup {role} step=85")
            print("Verified live Celestial Puppet rotation, both contact windows, wall recovery, and jumping shot hit", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_ARCHIVE_SOUL_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step, outcome in ((70, "dodge"), (72, "hit"), (74, "wall")):
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback archive soul ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback archive soul warning {role} left step={step}")
                    wait_for(role, f"Loopback archive soul {outcome} {role} target=")
                if outcome == "wall":
                    (root / "server" / "archive-soul-remove-wall.enabled").touch()
                    for role in roles:
                        wait_for(role, f"Loopback archive soul rebuilt warning {role} up-left")
                        wait_for(role, f"Loopback archive soul rebuilt hit {role} target=")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback archive soul cleanup {role} step={step + 1}")
            print("Verified live natural Archive Soul dodge, hit, wall cancellation, and fresh aim", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_ARCHIVE_ECHO_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles[1:]:
                (root / role / "companion-66.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback archive echo ready {role} step=66")
            (root / "server" / "companion-66.enabled").touch()
            for role in roles:
                for volley in range(1, 3):
                    wait_for(role, f"Loopback archive echo warning {role} left volley={volley}")
                    wait_for(role, f"Loopback archive echo dodge {role} volley={volley} rays=3 target=400 observer=400")
                wait_for(role, f"Loopback archive echo warning {role} left volley=3")
                wait_for(role, f"Loopback archive echo wall {role} defense=28 target=400 observer=400")
            (root / "server" / "archive-echo-remove-wall.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback archive echo rebuilt warning {role} left")
                wait_for(role, f"Loopback archive echo dodge {role} volley=3 rays=3 target=400 observer=400")
                wait_for(role, f"Loopback archive echo shield {role} volley=3 defense=72")
                wait_for(role, f"Loopback archive echo shield expired {role} defense=28")
            for role in roles:
                (root / role / "companion-67.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback archive echo cleanup {role} step=67")
            for role in roles[1:]:
                (root / role / "companion-68.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback archive echo ready {role} step=68")
            (root / "server" / "companion-68.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback archive echo hit {role} rays=3 target=")
            for role in roles:
                (root / role / "companion-69.enabled").touch()
            for role in roles:
                wait_for(role, f"Loopback archive echo cleanup {role} step=69")
            print("Verified live Scripture Archive Echo wall cancellation, rebuilt shield, and direct hit", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_MOONBONE_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for step, outcome in ((58, "dodge"), (60, "hit"), (62, "wall"), (64, "range")):
                for role in roles[1:]:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles[1:]:
                    wait_for(role, f"Loopback moonbone ready {role} step={step}")
                (root / "server" / f"companion-{step}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback moonbone warning {role} left step={step}")
                    suffix = "" if outcome in ("wall", "range") else f" step={step}"
                    wait_for(role, f"Loopback moonbone {outcome} {role}{suffix} target=")
                if outcome == "wall":
                    (root / "server" / "moonbone-remove-wall.enabled").touch()
                if outcome == "range":
                    for role in roles:
                        (root / role / "moonbone-reenter-range.enabled").touch()
                if outcome in ("wall", "range"):
                    for role in roles:
                        wait_for(role, f"Loopback moonbone rebuilt warning {role} step={step}")
                        wait_for(role, f"Loopback moonbone recovered hit {role} step={step} target=")
                for role in roles:
                    (root / role / f"companion-{step + 1}.enabled").touch()
                for role in roles:
                    wait_for(role, f"Loopback moonbone cleanup {role} step={step + 1}")
            print("Verified live Moonbone Cultivator dodge, hit, wall and range cancellation, and fresh windups", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_LARVA_ONLY") == "1":
            roles = ("server", "Reader0", "Reader1")
            for role in roles[1:]:
                (root / role / "companion-56.enabled").touch()
            for role in roles[1:]:
                wait_for(role, f"Loopback larva ready {role}")
            for step, expected in (
                (56, ("Loopback larva warning {role} left", "Loopback larva leap {role} left after target switched right")),
                (57, ("Loopback larva cleanup {role}",)),
            ):
                for role in roles:
                    (root / role / f"companion-{step}.enabled").touch()
                for role in roles:
                    for marker in expected:
                        wait_for(role, marker.format(role=role))
                if step == 56:
                    for role in roles[:2]:
                        wait_for(role, f"Loopback larva slow {role} target only")
                        wait_for(role, f"Loopback larva recovery {role} slow expired")
                    wait_for("Reader1", "Loopback larva recovery Reader1 observer unaffected")
            print("Verified live Star Abyss Larva warning and locked leap", flush=True)
            return
        if companions and os.environ.get("XIANXIA_TEST_CULTIVATOR_ONLY") == "1":
            verify_cultivator("Reader0")
            print("Verified live Star Eclipsed Cultivator warning and player hit", flush=True)
            return
        if companions:
            roles = ("server", "Reader0", "Reader1")
            expected_counts = ((1, 1), (0, 1), (1, 1), (0, 0))
            gates = {8: "RequiresHardmode", 12: "RequiresPlantera", 16: "RequiresGolem", 20: "RequiresMoonLord"}
            crafts = {
                0: ("companion pendant", "stones=8 stars=3"),
                4: ("furnace contract", "stones=18 slag=16 embers=2"),
                8: ("Star Abyss contract", "crystals=8 membranes=8 stones=16"),
                12: ("Nascent Soul talisman", "sword=8 pages=12 stones=20"),
                16: ("Celestial Puppet token", "seal=1 fragments=12 stones=24"),
                20: ("Archived Soul contract", "moonbone=20 remnant=8 stones=36"),
            }
            for step, (owner_count, peer_count) in enumerate(expected_counts * 6):
                for name in roles:
                    (root / name / f"companion-{step}.enabled").touch()
                if step in gates:
                    for name in roles:
                        wait_for(name, f"Loopback companion world denied {name} step={step} gate={gates[step]}")
                    for name in roles:
                        (root / name / f"companion-unlock-{step}.enabled").touch()
                if step in crafts:
                    item, materials = crafts[step]
                    for name in roles[1:]:
                        wait_for(name, f"Loopback crafted {item} {name} {materials}")
                if step % 4 == 0:
                    for name in roles:
                        wait_for(name, f"Loopback companion wall blocked {name} step={step} life=")
                    (root / "server" / f"companion-open-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback companions {name} step={step} owner={owner_count} peer={peer_count}")
                    if step % 4 == 0:
                        wait_for(name, f"Loopback companion combat {name} step={step} life=")
                if step % 4 == 0:
                    for name in roles[1:]:
                        wait_for(name, f"Loopback companion mana denied {name} step={step}\n")
                        wait_for(name, f"Loopback companion mana paid {name} step={step} mana=")
                elif step % 4 == 2:
                    wait_for("Reader0", f"Loopback companion mana paid Reader0 step={step} mana=")
            for name in roles:
                (root / name / "companion-24.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback spirit bolts {name} owner=3 peer=3")
                log = (root / f"{name}.log").read_text(encoding="utf8", errors="replace")
                if not re.search(rf"Loopback companion combat {name} step=8 life=\d+ burn=False patrol=True", log):
                    raise AssertionError(f"{name} did not verify the moving spirit target")
            mixed_slots = ((1, 2, 1), (2, 3, 3), (2, 3, 3), (1, 2, 1), (2, 3, 5), (0, 0, 0))
            for step, (count, slots, types) in enumerate(mixed_slots):
                for name in roles:
                    (root / name / f"companion-{25 + step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback mixed spirit slots {name} step={step} count={count} slots={slots} types={types}")
                    if step in (3, 4):
                        accessory = "necklace" if step == 3 else "contract"
                        wait_for(name, f"Loopback spirit equipment {name} step={step} same spirit; accessory={accessory}")
            for name in roles:
                (root / name / "companion-31.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback spirit reconnect {name} step=31 owner=1 peer=1")
            for name in roles[1:]:
                wait_for(name, f"Loopback crafted spirits saved {name} count=6")
            departing = clients.pop("Reader0")
            departing.kill()
            departing.wait(timeout=10)
            departing.stdin.close()
            processes.remove(departing)
            for name in ("server", "Reader1"):
                (root / name / "companion-32.enabled").touch()
                wait_for(name, f"Loopback spirit reconnect {name} step=32 owner=0 peer=1")
            (root / "Reader0" / "companion-reconnect.enabled").touch()
            player = root / "Reader0" / "Players" / "Reader0.plr"
            launch("Reader0", ["-join", "127.0.0.1", "-player", player], "Reader0-reconnect")
            wait_for("Reader0-reconnect", "Entering world with player: Reader0, IsCloud=False")
            for step, owner_count in ((33, 0), (34, 1)):
                for name in roles:
                    (root / name / f"companion-{step}.enabled").touch()
                for name in roles:
                    log_name = "Reader0-reconnect" if name == "Reader0" else name
                    wait_for(log_name, f"Loopback spirit reconnect {name} step={step} owner={owner_count} peer=1")
            wait_for("Reader0-reconnect", "Loopback crafted spirits reloaded Reader0 count=6")
            for step, owner_count in ((35, 0), (36, 0), (37, 1)):
                for name in roles:
                    (root / name / f"companion-{step}.enabled").touch()
                for name in roles:
                    log_name = "Reader0-reconnect" if name == "Reader0" else name
                    wait_for(log_name, f"Loopback spirit respawn {name} step={step} owner={owner_count} peer=1")
            for name in roles:
                (root / name / "companion-38.enabled").touch()
            for name in roles:
                log_name = "Reader0-reconnect" if name == "Reader0" else name
                wait_for(log_name, f"Loopback spirit marks {name} first=")
            for name in roles:
                (root / name / "companion-39.enabled").touch()
            for name in roles:
                log_name = "Reader0-reconnect" if name == "Reader0" else name
                wait_for(log_name, f"Loopback spirit marks cleanup {name}")
            for kind in range(1, 6):
                for summoned in (True, False):
                    step = 40 + (kind - 1) * 2 + int(not summoned)
                    for name in roles:
                        (root / name / f"companion-{step}.enabled").touch()
                    slots = (2 if kind == 5 else 1) if summoned else 0
                    for name in roles:
                        log_name = "Reader0-reconnect" if name == "Reader0" else name
                        wait_for(log_name, f"Loopback reloaded spirit {name} kind={kind} owner={int(summoned)} peer=1 slots={slots}")
                        if summoned:
                            wait_for(log_name, f"Loopback reloaded spirit hit {name} kind={kind} life=")
            verify_cultivator("Reader0-reconnect")
            print("Verified live spirit combat, distinct marked targets, and owner lifecycle", flush=True)
            return
        if pills:
            roles = ("server", "Reader0", "Reader1")
            for name in roles:
                wait_for(name, f"Loopback combat pills ready {name}")
            for name in roles:
                (root / name / "consume-thunder.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback combat pills fatigue {name}")
                wait_for(name, f"Loopback combat pills retry ready {name}")
            for name in roles:
                (root / name / "try-wind-during-fatigue.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback combat pills early retry {name}")
                wait_for(name, f"Loopback combat pills expired {name}", timeout=150)
            for name in roles:
                (root / name / "consume-wind.enabled").touch()
            for name in roles[:2]:
                wait_for(name, f"Loopback combat pills complete {name}")
            (root / "Reader1" / "check-pill-observer.enabled").touch()
            wait_for("Reader1", "Loopback combat pills complete Reader1")
            print("Verified combat pill fatigue, server denial before expiry and consumption after expiry", flush=True)
            return
        if ammo:
            roles = ("server", "Reader0", "Reader1")
            for step in range(4):
                for name in roles:
                    wait_for(name, f"Loopback ammo ready {name} step={step} ok")
                for name in roles:
                    (root / name / f"arrow-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback ammo result {name} step={step} ")
            for name in roles:
                (root / name / "denials.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback denial ready {name}")
            for name in roles:
                (root / name / "request-skills.enabled").touch()
            for index in range(2, 7):
                for name in roles:
                    wait_for(name, f"Loopback gate checked {name} index={index - 1}")
                for name in roles:
                    (root / name / f"world-gate-{index}.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback gate checked {name} index=6")
            for name in roles:
                (root / name / "paid-skills.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback denial complete {name} count=")
            logs = {name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                    for name in roles}
            verify_ammo(logs)
            verify_skill_denials(logs)
            verify_paid_skills(logs)
            print("Verified native arrow priority, fallback, empty inventory and private skill feedback", flush=True)
            return
        if recovery:
            roles = ("server", "Reader0", "Reader1")
            phases = [("", 1), ("-reload", 0)]
            if partial_recovery:
                phases.append(("-drained", 1))
            for suffix, owner in phases:
                drained = suffix == "-drained"
                if suffix:
                    for proc in reversed(processes):
                        proc.kill()
                        proc.wait(timeout=10)
                        proc.stdin.close()
                    processes.clear()
                    for name in roles:
                        (root / name / "recovery-run.enabled").unlink()
                        (root / name / "recovery-visit.enabled").unlink()
                        (root / name / "recover-loaded.enabled").touch()
                        if drained:
                            (root / name / "recover-drained.enabled").touch()
                    launch("server", ["-server", "-ip", "127.0.0.1", "-noupnp", "-maxplayers", "2", "-world", copy], "server" + suffix)
                    wait_for("server" + suffix, "Server started")
                    for name in (("Reader0", "Reader1") if drained else ("Reader1", "Reader0")):
                        saved = root / name / "Players" / (name + ".plr")
                        launch(name, ["-join", "127.0.0.1", "-player", saved], name + suffix)
                        wait_for("server" + suffix, name + " has joined")
                        wait_for(name + suffix, "Entering world with player: " + name + ", IsCloud=False")
                for name in roles:
                    (root / name / "recovery-visit.enabled").touch()
                for name in roles:
                    wait_for(name + suffix, f"Loopback recovery ready {name} owner={owner}")
                for name in roles:
                    (root / name / "recovery-run.enabled").touch()
                for name in roles:
                    wait_for(name + suffix, f"Loopback recovery complete {name} ")
                verify_recovery({name: (root / (name + suffix + ".log")).read_text(encoding="utf8", errors="replace")
                                 for name in roles}, bool(suffix), partial_recovery, drained)
                print("Verified no reissue after second restart" if drained else "Verified recovery after slot reversal" if suffix else "Verified full inventory and saved rewards", flush=True)
            return
        if commissions:
            roles = ("server", "Reader0", "Reader1")
            for name in roles[1:]:
                wait_for(name, f"Loopback locked commission housing {name} culture=")
            for step in range(10):
                actions = [("visit", "visit")]
                if step >= 5:
                    actions.extend([("blocked", "blocked"), ("unlock", "unlocked")])
                for action, result in actions + [("gate", "gate"), ("defeat", "defeated"), ("claim", "commission")]:
                    for name in roles:
                        (root / name / f"{action}-{step}.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback {result} {name} step={step} ")
                    if step == 0 and action == "visit":
                        for name in roles[1:]:
                            wait_for(name, f"Loopback locked commission resident {name} culture=")
                    if step == 0 and action == "defeat":
                        for name in roles[1:]:
                            (root / name / "unavailable-commission.enabled").touch()
                        for name in roles[1:]:
                            wait_for(name, f"Loopback unavailable commission {name} step=0")
            verify_commissions({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                                for name in roles})
            print("Verified five initial and five realm-gated followup commissions", flush=True)
            return
        if array_handoff:
            peer_proc = clients["Reader1"]
            for step, (peer, log) in enumerate((("Reader1", "Reader1"), ("Reader2", "Reader2"), ("Reader1", "return"))):
                if step:
                    character = root / peer / "Players" / (peer + ".plr")
                    if step == 1:
                        fixture(readers / character.name, character.parent, ".tplr")
                    else:
                        (root / peer / "return.enabled").touch()
                    peer_proc = launch(peer, ["-join", "127.0.0.1", "-player", character], log)
                participants = (("server", "server"), ("Reader0", "Reader0"), (peer, log))
                for name, source in participants:
                    wait_for(source, f"Loopback clean array {name} step={step} slot=1 peer={peer}")
                for marker, result in (("equip", "equipped"), ("fire", "cast")):
                    for name, _ in participants:
                        (root / name / f"{marker}-{step}.enabled").touch()
                    for name, source in participants:
                        wait_for(source, f"Loopback {result} {name} step={step} ")
                if step < 2:
                    peer_proc.kill()
                    peer_proc.wait(timeout=10)
                    peer_proc.stdin.close()
                    processes.remove(peer_proc)
                    for name in ("server", "Reader0"):
                        wait_for(name, f"Loopback departure {name} step={step} ")
            verify_array_handoff({key: (root / (key + ".log")).read_text(encoding="utf8", errors="replace")
                                  for key in ("server", "Reader0", "Reader1", "Reader2", "return")})
            print("Verified two array disconnects, replacement and return", flush=True)
            return
        if casts:
            roles = ("server", "Reader0", "Reader1")
            for name in roles:
                wait_for(name, f"Loopback cast ready {name}")
            for step in range(4 if array_exit else 6 if arrays else 54 if stress else 18):
                for name in roles:
                    (root / name / f"equip-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback equipped {name} step={step} ready")
                for name in roles:
                    (root / name / f"fire-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback cast {name} step={step} ")
                if array_exit:
                    if step == 3:
                        proc = clients["Reader1"]
                        proc.kill()
                        proc.wait(timeout=10)
                        proc.stdin.close()
                        processes.remove(proc)
                    else:
                        (root / f"Reader{step % 2}" / f"death-{step}.enabled").touch()
                    for name in roles[:2] if step == 3 else roles:
                        wait_for(name, f"Loopback departure {name} step={step} ")
                    if step < 3:
                        for name in roles:
                            wait_for(name, f"Loopback recovered {name} step={step} ")
            logs = {name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                    for name in roles}
            if array_exit:
                verify_array_exit(logs)
                print("Verified three array deaths and one disconnect", flush=True)
                return
            verify_casts(logs, arrays, stress, array_range)
            if stress and not arrays:
                verify_cast_trace(logs)
            print("Verified six array cycles" if arrays else
                  f"Verified {54 if stress else 18} concurrent spirit casts", flush=True)
            return
        if summons:
            roles = ("server", "Reader0", "Reader1")

            def open_fishing_crate():
                for name in roles:
                    (root / name / "open-fishing-crate.enabled").touch()
                rewards = []
                for name in roles:
                    prefix = f"Loopback fishing crate opened {name} stones="
                    wait_for(name, prefix)
                    log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                    rewards.append(re.search(re.escape(prefix) + r"(\d+) material=(\d+)", log).groups())
                if len(set(rewards)) != 1:
                    raise RuntimeError(f"Fishing crate rewards differ across peers: {rewards}")
                print(f"Verified native fishing crate opening on all peers: {rewards[0][0]} stones, {rewards[0][1]} biome materials", flush=True)
                return rewards[0]

            for name in roles:
                wait_for(name, f"Loopback summons ready {name}")
            if fishing_cast:
                for name in roles:
                    wait_for(name, f"Loopback fishing pond ready {name}")
                for name in roles:
                    (root / name / "cast-fishing-rod.enabled").touch()
                identities = []
                for name in roles:
                    prefix = f"Loopback fishing bobber landed {name} identity="
                    wait_for(name, prefix)
                    log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                    identities.append(int(re.search(re.escape(prefix) + r"(\d+)", log)[1]))
                if len(set(identities)) != 1:
                    raise RuntimeError(f"Fishing bobber identities differ across peers: {identities}")
                if fishing_natural_bite:
                    prefix = f"Loopback natural fishing bite Reader0 identity={identities[0]} milliseconds="
                    wait_for("Reader0", prefix, timeout=180)
                    log = (root / "Reader0.log").read_text(encoding="utf8", errors="replace")
                    elapsed = int(re.search(re.escape(prefix) + r"(\d+)", log)[1])
                    if elapsed <= 0:
                        raise RuntimeError(f"Invalid natural fishing wait: {elapsed} ms")
                    print(f"Verified the first natural fishing bite after {elapsed} ms", flush=True)
                    return
                if fishing_land:
                    for name in roles:
                        (root / name / "fish-for-crate.enabled").touch()
                    if fishing_natural_crate:
                        prefix = "Loopback natural fishing crate bite Reader0 milliseconds="
                        wait_for("Reader0", prefix, timeout=840)
                        log = (root / "Reader0.log").read_text(encoding="utf8", errors="replace")
                        elapsed, bites = map(int, re.search(re.escape(prefix) + r"(\d+) bites=(\d+)", log).groups())
                        if elapsed <= 0 or bites <= 0:
                            raise RuntimeError(f"Invalid natural crate sample: {elapsed} ms, {bites} bites")
                        print(f"Verified a natural crate bite after {elapsed} ms and {bites} bites", flush=True)
                    else:
                        wait_for("Reader0", "Loopback fishing crate bite Reader0 frames=")
                    for name in roles:
                        wait_for(name, f"Loopback fishing crate landed {name} inventory=1 observer=0")
                    print("Verified a native fished crate delivered to the angler on all peers", flush=True)
                    if fishing_natural_reel:
                        prefix = "Loopback natural fishing inventory Reader0 otherItems="
                        wait_for("Reader0", prefix)
                        log = (root / "Reader0.log").read_text(encoding="utf8", errors="replace")
                        other_items, bait_spent = map(int, re.search(re.escape(prefix) + r"(\d+) baitSpent=(\d+)", log).groups())
                        print(f"Verified {other_items} other items gained and {bait_spent} bait spent", flush=True)
                    if fishing_open:
                        stones, material = open_fishing_crate()
                    if fishing_sale:
                        for name in roles:
                            (root / name / "sell-fished-rewards.enabled").touch()
                        prefix = "Loopback fishing sale Reader0 paid="
                        wait_for("Reader0", prefix)
                        log = (root / "Reader0.log").read_text(encoding="utf8", errors="replace")
                        paid, quote = map(int, re.search(re.escape(prefix) + r"(\d+) quote=(\d+)", log).groups())
                        if paid <= 0 or paid != quote:
                            raise RuntimeError(f"Invalid native fishing sale: paid={paid}, quote={quote}")
                        for name in roles:
                            wait_for(name, f"Loopback fishing sale inventory cleared {name}")
                        print(f"Verified the angler sold crate rewards for {paid} copper", flush=True)
                    if fishing_moonbone:
                        for name in roles:
                            (root / name / "craft-fished-moonbone.enabled").touch()
                        wait_for("Reader0", "Loopback fishing Moonbone bench placed Reader0")
                        for name in roles:
                            wait_for(name, f"Loopback fishing Moonbone crafted {name} dust={int(material) - 2} moonbone=1")
                        material = int(material) - 2
                        print("Verified a fished Moonbone crate, bench placement and native Moonbone crafting", flush=True)
                    if fishing_awaken:
                        for name in roles:
                            (root / name / "craft-fished-talisman.enabled").touch()
                        for name in roles:
                            wait_for(name, f"Loopback fished talisman crafted {name}")
                        for name in roles:
                            (root / name / "use-fished-talisman.enabled").touch()
                        for name in roles:
                            wait_for(name, f"Loopback fished talisman awakened {name} stage=1 observer=0")
                        stones, material = int(stones) - 3, int(material) - 2
                        print("Verified crafting and authoritative awakening with the fished crate rewards", flush=True)
                    if fishing_reload:
                        saved = root / "Reader0" / "Players" / "Reader0.plr"
                        for entry in (saved, saved.with_suffix(".tplr")):
                            if not entry.is_file() or entry.stat().st_size == 0:
                                raise RuntimeError(f"Missing saved fishing character file: {entry}")
                        if fishing_restart:
                            (root / "server" / "save-fishing-world.enabled").touch()
                            wait_for("server", "Loopback fished world saved server")
                            for proc in reversed(processes):
                                proc.terminate()
                                proc.wait(timeout=10)
                                proc.stdin.close()
                            processes.clear()
                            for name in roles:
                                (root / name / "return-fished-rewards.enabled").touch()
                            launch("server", server_args, "fishing-server-restart")
                            wait_for("fishing-server-restart", "Server started")
                            for name in ("Reader0", "Reader1"):
                                player = root / name / "Players" / f"{name}.plr"
                                launch(name, ["-join", "127.0.0.1", "-player", player], f"fishing-{name}-restart")
                                wait_for("fishing-server-restart", f"{name} has joined.")
                            for name in roles:
                                crafted = " moonbone=1" if fishing_moonbone else ""
                                wait_for(f"fishing-{name}-restart",
                                         f"Loopback fished rewards reloaded {name} stones={stones} material={material} stage={int(fishing_awaken)}{crafted}")
                            print("Verified the saved fishing world and player after dedicated server restart", flush=True)
                            return
                        angler_client = clients["Reader0"]
                        (root / "server" / "watch-fished-disconnect.enabled").touch()
                        angler_client.kill()
                        angler_client.wait(timeout=10)
                        angler_client.stdin.close()
                        processes.remove(angler_client)
                        wait_for("server", "Loopback fishing angler disconnected server")
                        for name in roles:
                            (root / name / "return-fished-rewards.enabled").touch()
                        launch("Reader0", ["-join", "127.0.0.1", "-player", saved], "fishing-return")
                        wait_for("fishing-return", "Entering world with player: Reader0, IsCloud=False")
                        for name in roles:
                            crafted = " moonbone=1" if fishing_moonbone else ""
                            wait_for("fishing-return" if name == "Reader0" else name,
                                     f"Loopback fished rewards reloaded {name} stones={stones} material={material} stage={int(fishing_awaken)}{crafted}")
                        print("Verified exact fishing rewards after the angler rejoined from disk", flush=True)
                    return
                print(f"Verified one native fishing bobber on all peers: {identities[0]}", flush=True)
                return
            if fishing_crate:
                for name in roles:
                    wait_for(name, f"Loopback fishing crate ready {name}")
                if fishing_crate_gate:
                    for name in roles:
                        (root / name / "check-locked-fishing-crate.enabled").touch()
                    wait_for("Reader0", "Loopback fishing crate split Reader0")
                    for name in roles:
                        (root / name / "confirm-locked-fishing-crate.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback fishing crate locked {name}")
                    if fishing_crate_moonbone:
                        for step in range(1, 5):
                            for name in roles:
                                (root / name / f"fishing-crate-progress-{step}.enabled").touch()
                            for name in roles:
                                wait_for(name, f"Loopback fishing crate progress {name} step={step}")
                    else:
                        for name in roles:
                            (root / name / "unlock-fishing-crate.enabled").touch()
                        for name in roles:
                            wait_for(name, f"Loopback fishing crate unlocked {name}")
                _, materials = open_fishing_crate()
                if fishing_crate_moonbone:
                    for name in roles:
                        (root / name / "craft-fished-moonbone.enabled").touch()
                    wait_for("Reader0", "Loopback fishing Moonbone bench placed Reader0")
                    for name in roles:
                        wait_for(name, f"Loopback fishing Moonbone crafted {name} dust={int(materials) - 2} moonbone=1")
                    print("Verified native Moonbone crafting and inventory sync on all peers", flush=True)
                return
            if starter_natural_slime:
                collected = 0
                if starter_awakening:
                    for name in roles:
                        (root / name / "start-natural-vein-0.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter trees ready {name}")
                    for name in roles:
                        (root / name / "harvest-starter-wood.enabled").touch()
                    wood_amounts = []
                    for name in roles:
                        prefix = f"Loopback starter wood harvested {name} count="
                        wait_for(name, prefix)
                        log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                        wood_amounts.append(int(re.search(re.escape(prefix) + r"(\d+)", log)[1]))
                    if len(set(wood_amounts)) != 1 or wood_amounts[0] < 10:
                        raise RuntimeError(f"Starter wood disagrees across peers: {wood_amounts}")
                    for name in roles:
                        (root / name / "watch-starter-slime.enabled").touch()
                for cycle in range(2 if starter_awakening else 1):
                    for name in roles:
                        (root / name / f"start-natural-vein-{cycle}.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter {starter_enemy} spawned {name} cycle={cycle}", timeout=360)
                    for name in roles:
                        (root / name / f"defeat-natural-slime-{cycle}.enabled").touch()
                    amounts = []
                    for name in roles:
                        prefix = f"Loopback starter {starter_enemy} {starter_material} {name} cycle={cycle} stack="
                        wait_for(name, prefix)
                        log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                        amounts.append(int(re.search(re.escape(prefix) + r"(\d+)", log)[1]))
                    if len(set(amounts)) != 1 or not 1 <= amounts[0] <= starter_stack_max:
                        raise RuntimeError(f"Starter {starter_enemy} {starter_material} disagrees across peers: {amounts}")
                    collected += amounts[0]
                    if starter_contest:
                        (root / "server" / f"pickup-natural-gel-{cycle}.enabled").touch()
                        for name in ("Reader0", "Reader1"):
                            wait_for(name, f"Loopback starter {starter_enemy} contest approached {name}")
                        received = []
                        for name in roles:
                            prefix = f"Loopback starter {starter_enemy} {starter_material} pickup {name} cycle={cycle} "
                            wait_for(name, prefix)
                            log = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                            received.append(tuple(map(int, re.search(re.escape(prefix) + r"collector=(\d+) observer=(\d+)", log).groups())))
                        if len(set(received)) != 1 or received[0] not in ((collected, 0), (0, collected)):
                            raise RuntimeError(f"Starter pickup contest disagrees across peers: {received}")
                        print(f"Verified starter {starter_enemy} pickup contest: Reader0={received[0][0]} Reader1={received[0][1]}", flush=True)
                        return
                    for name in roles:
                        (root / name / f"pickup-natural-gel-{cycle}.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter {starter_enemy} {starter_material} pickup {name} cycle={cycle} collector={collected} observer=0")
                    if collected >= 2:
                        break
                if starter_awakening:
                    for name in roles:
                        wait_for(name, f"Loopback starter ore ready {name} blocks=3")
                    for name in roles:
                        (root / name / "mine-starter-ore.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter workbench supplies {name} mined=3 gel={collected}")
                    (root / "Reader0" / "craft-starter-workbench.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter workbench crafted {name}")
                    for name in roles:
                        (root / name / "place-starter-workbench.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter workbench placed {name}")
                    for name in roles:
                        (root / name / "craft-starter-talisman.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter talisman crafted {name}")
                    for name in roles:
                        (root / name / "use-starter-talisman.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback starter talisman awakened {name} stage=1 observer=0")
                    print(f"Verified mining three stones, natural gel pickup of {collected}, harvesting {wood_amounts[0]} wood, workbench placement, talisman crafting and authoritative awakening", flush=True)
                    return
                print(f"Verified starter {starter_enemy} and {starter_material} pickup of {collected} on server and both clients", flush=True)
                return
            for step in range(12):
                for name in roles:
                    (root / name / f"summon-{step}.enabled").touch()
                if summon_threshold:
                    for phase in range(4):
                        for name in roles:
                            (root / name / f"summon-site-count-{step}-{phase}.enabled").touch()
                        recovery_phase = summon_player_recovery and phase == 2
                        if recovery_phase:
                            for name in roles:
                                wait_for(name, f"Loopback player arena drop {name} step={step} stack=1")
                            (root / "Reader0" / f"summon-site-recover-{step}.enabled").touch()
                        for name in roles:
                            wait_for(name, f"Loopback summon threshold {name} step={step} phase={phase} ")
                            if name != "server":
                                can_place = name == "Reader0" and phase % 2 == 0 and (
                                    summon_player_recovery or summon_player_threshold and step == 0)
                                wait_for(name, f"Loopback summon construction tooltip {name} step={step} phase={phase} place={can_place} blocks=")
                            if summon_player_recovery or summon_player_threshold and step == 0:
                                remaining = 2 if phase == 0 or recovery_phase else int(phase < 3 or summon_player_recovery)
                                wait_for(name, f"Loopback player arena bricks {name} step={step} phase={phase} stack={remaining}")
                if unlocked:
                    for name in roles:
                        wait_for(name, f"Loopback summon site {name} step={step} ready")
                    for name in roles:
                        (root / name / f"cast-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback summons {name} step={step} ")
            verify_summons({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                            for name in roles}, unlocked, last_summon)
            if persist:
                for name, client in clients.items():
                    client.kill()
                    client.wait(timeout=10)
                    client.stdin.close()
                    processes.remove(client)
                for name in clients:
                    wait_for("server", name + " has left")
                for name in reversed(clients):
                    (root / name / "reload-summons.enabled").touch()
                    saved = root / name / "Players" / (name + ".plr")
                    launch(name, ["-join", "127.0.0.1", "-player", saved], name + "-reload")
                    wait_for(name + "-reload", "Entering world with player: " + name + ", IsCloud=False")
                for slot, name in enumerate(reversed(clients)):
                    wait_for(name + "-reload", f"Loopback summon reload {name} slot={slot} snapshots=12")
                print("Verified 24 summon saves and reversed player slots", flush=True)
            print("Verified 12 final-item summons" if last_summon else "Verified 12 contested summons" if unlocked else "Verified 11 denied summons and one contested summon", flush=True)
            return
        if ambient:
            roles = ("server", "Reader0", "Reader1")
            for name in roles[1:]:
                wait_for(name, f"Loopback ambient ready {name}")
            (root / "server" / "start-ambient.enabled").touch()
            for name in roles:
                wait_for(name, f"Loopback ambient complete {name} loss=")
            verify_ambient({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                            for name in roles}, roof)
            if visual:
                for name in roles[1:]:
                    wait_for(name, f"Loopback warning frame {name}")
                    verify_warning_frame(root, name)
            print("Verified ambient roof interception" if roof else "Verified shared ambient lightning and localized damage", flush=True)
            return
        if late_trial:
            guest = fixture(readers / "Reader1.plr", root / "Reader1" / "Players", ".tplr")
            for stage, duration, mask in late_trials:
                if (late_trial_token or late_trial_tooltip) and stage != tooltip_stage:
                    continue
                label = f"observer-{stage}"
                peers = (("server", "server"), ("Reader0", "Reader0"), ("Reader1", label))
                marker = root / "Reader1" / f"observe-{stage}.enabled"
                marker.touch()
                observer = launch("Reader1", ["-join", "127.0.0.1", "-player", guest], label)
                if late_trial_token:
                    wait_for(label, "Entering world with player: Reader1, IsCloud=False")
                else:
                    # This scenario measures a guest joining an already active trial.
                    wait_for(label, "JITModsAsync completed" if chinese_tooltip else "Sandboxing: XianXia")
                (root / "server" / f"start-{stage}.enabled").touch()
                wait_for("server", f"Loopback late trial started stage={stage}")
                if late_trial_token:
                    wait_for("Reader0", "Loopback crafted and placed retry workbench Reader0")
                    wait_for("Reader0", "Loopback crafted retry token Reader0")
                wait_for(label, "Entering world with player: Reader1, IsCloud=False")
                for name, log in peers:
                    wait_for(log, f"Loopback late trial observed {name} stage={stage} remaining=")
                if late_trial_token:
                    (root / "Reader0" / "fail-retry-attempt.enabled").touch()
                    wait_for("Reader0", "Loopback retry death triggered Reader0")
                    wait_for("server", "Loopback retry death observed server")
                    prior_mask = (1 << stage) - 8
                    for name, log in peers:
                        wait_for(log, f"Loopback retry failure synchronized {name} stage={stage} mask={prior_mask} attempts=1")
                    (root / "Reader0" / "use-retry-after-failure.enabled").touch()
                    for name, log in peers:
                        wait_for(log, f"Loopback shortened retry observed {name} stage={stage} remaining=")
                for name, _ in peers:
                    (root / name / f"sample-{stage}.enabled").touch()
                samples = []
                for name, log in peers:
                    prefix = f"Loopback late trial sampled {name} stage={stage} remaining="
                    wait_for(log, prefix)
                    data = (root / (log + ".log")).read_text(encoding="utf8", errors="replace")
                    samples.append(int(re.search(re.escape(prefix) + r"(\d+)", data)[1]))
                verify_late_timers(samples, duration * 9 // 10 if late_trial_token else duration)
                if late_trial_token:
                    for name, log in peers:
                        wait_for(log, f"Loopback retry workbench synchronized {name}")
                        wait_for(log, f"Loopback retry tokens retained {name} stage={stage}")
                for name, log in peers[1:]:
                    culture = "zh-Hans" if chinese_tooltip else "en-US"
                    wait_for(log, f"Loopback late trial energy tooltip {name} stage={stage} culture={culture} phase=sample")
                    if late_trial_tooltip:
                        wait_for(log, f"Loopback verified scaled breakthrough drawing {name} cases=33")
                if late_trial_tooltip and not tooltip_through_clear:
                    print(f"Verified energy tooltip dimensions and local trial advice on both clients at stage {stage}", flush=True)
                    return
                for name, log in peers:
                    wait_for(log, f"Loopback late trial cleared {name} stage={stage} masks={mask},0")
                for name, log in peers[1:]:
                    wait_for(log, f"Loopback late trial energy tooltip {name} stage={stage} culture={culture} phase=cleared")
                print(f"Verified late trial stage {stage}, timers {samples}", flush=True)
                if late_trial_token:
                    for name, log in peers[1:]:
                        saved_stage, saved_mask = (stage, mask) if name == "Reader0" else (0, 0)
                        wait_for(log, f"Loopback retry character reloaded {name} stage={saved_stage} mask={saved_mask} tokens=1")
                    retry_clients = [observer, clients["Reader0"]]
                    save_world = root / "server" / "save-retry-world.enabled"
                    for restart in (False, True):
                        for client in retry_clients:
                            client.kill()
                            client.wait(timeout=10)
                            client.stdin.close()
                            processes.remove(client)
                        if restart:
                            server_process, = processes
                            server_process.terminate()
                            server_process.wait(timeout=10)
                            server_process.stdin.close()
                            processes.remove(server_process)
                            save_world.unlink()
                            server_log = "server-retry-restart"
                            launch("server", server_args, server_log)
                            wait_for(server_log, "Server started")
                        else:
                            server_log = "server"
                            for name, _ in peers[1:]:
                                wait_for(server_log, f"{name} has left.")
                            for name, _ in peers:
                                (root / name / f"rejoin-retry-{stage}.enabled").touch()
                            save_world.touch()
                        suffix = "retry-restart" if restart else "retry-rejoin"
                        retry_clients = []
                        for name, _ in peers[1:]:
                            player = root / name / "Players" / f"{name}.plr"
                            log = f"{name}-{suffix}"
                            retry_clients.append(launch(name, ["-join", "127.0.0.1", "-player", player], log))
                            wait_for(log, f"Entering world with player: {name}, IsCloud=False")
                        for name, _ in peers:
                            log = server_log if name == "server" else f"{name}-{suffix}"
                            wait_for(log, f"Loopback retry rejoined {name} stage={stage} masks={mask},0 tokens=1,1")
                        if not restart:
                            wait_for(server_log, "Loopback retry world saved server")
                    print("Verified training token and trial completion after client reconnect and dedicated server restart", flush=True)
                    return
                observer.kill()
                observer.wait(timeout=10)
                observer.stdin.close()
                processes.remove(observer)
                marker.unlink()
            return
        if progression:
            roles = ("server", "Reader0", "Reader1")
            for name in roles:
                wait_for(name, f"Loopback progression ready {name}")
                wait_for(name, f"Loopback progression housing {name} locked")
            if progression_housing:
                for action in ("give", "remove"):
                    for name in roles:
                        (root / name / f"housing-root-{action}.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback progression housing {name} root-{action}")
            cases = [("1,0", "1,2"), ("2,1", "1,1"), ("2,2", "2,1"), ("2,2", "2,2")]
            cases.extend((f"{stage},{stage}", "1,1") for stage in range(3, 9))
            for step, (stages, stacks) in enumerate(cases):
                stage = step - 1
                if step >= 4:
                    for name in roles:
                        wait_for(name, f"Loopback progression gate {name} stage={stage}")
                for name in roles[1:]:
                    (root / name / f"use-{step}.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback progression {name} step={step} stages={stages} stacks={stacks}")
                if step == 0:
                    for name in roles:
                        wait_for(name, f"Loopback progression housing {name} ready")
                if step in (1, 2):
                    for index, name in enumerate(roles[1:]):
                        stock = int(step == 2 or index == 0)
                        wait_for(name, f"Loopback progression apprentice {name} step={step} foundation={stock}")
                    if step == 1 and progression_housing:
                        wait_for("Reader0", "Loopback progression apprentice purchase Reader0 quote=1000")
                if step == 3 and progression_housing:
                    for name in roles:
                        wait_for(name, f"Loopback progression apprentice purchase preserved {name}")
                    (root / "server" / "apprentice-trial-gate.enabled").touch()
                if step == 4 and progression_housing:
                    for name in roles:
                        wait_for(name, f"Loopback progression apprentice purchase consumed {name}")
                if step >= 4:
                    mask = (8, 24, 56, 120, 248, 504)[stage - 3]
                    for name in roles:
                        wait_for(name, f"Loopback progression cleared {name} stage={stage} masks={mask},{mask} ticks=")
                    if step == 4 and progression_housing:
                        for name, culture in zip(roles[1:], ("en-US", "zh-Hans")):
                            for phase in ("active", "cleared"):
                                wait_for(name, f"Loopback progression apprentice ledger {name} culture={culture} phase={phase}")
                        print("Verified apprentice pill purchase, Foundation trial completion and both clients' ledger guidance", flush=True)
                        return
            for name in roles:
                verify_trial_history((root / (name + ".log")).read_text(encoding="utf8", errors="replace"), name)
            print("Verified concurrent breakthroughs, rejected requests and all four trial kinds through Dao Severing", flush=True)
            return
        if bosses:
            roles = ("server", "Reader0", "Reader1")
            for name in roles:
                wait_for(name, f"Loopback bosses ready {name}")
            if handoff:
                peer = "Reader1" if reconnect else "Reader2"
                character = root / peer / "Players" / (peer + ".plr")
                if not reconnect:
                    fixture(readers / "Reader2.plr", character.parent, ".tplr")
                for number, attempt in enumerate(("swap", "rejoin")):
                    (root / "server" / f"SpiritVeinWyrm-{attempt}.enabled").touch()
                    if number == 0 or reconnect:
                        wait_for("server", f"Loopback both credited before disconnect round={number}")
                        joined.kill()
                        joined.wait(timeout=10)
                        joined.stdin.close()
                        processes.remove(joined)
                        for name in ("server", "Reader0"):
                            wait_for(name, f"Loopback vacancy {name} round={number}")
                        log = ("watch", "retry")[number] if reconnect else peer
                        (root / peer / (log + ".enabled")).touch()
                        joined = launch(peer, ["-join", "127.0.0.1", "-player", character], log)
                        wait_for(log, f"Entering world with player: {peer}, IsCloud=False")
                        wait_for(log, f"Loopback observed {peer} slot=1 round={number}")
                        (root / "server" / f"finish-{number}.enabled").touch()
                    for name, held in (("server", 0), ("Reader0", number + 1), (peer, number)):
                        wait_for(log if name == peer else name,
                                 f"Loopback defeated {name} SpiritVeinWyrm {attempt} count=1 bags={held} reputation=5")
                print(f"Verified {peer} eligibility after participant disconnect", flush=True)
                return
            encounters = ("SpiritVeinWyrm", "GardenWarden", "BlackFurnaceIronGolem", "TribulationCloudAvatar",
                          "ThunderMarshJiao", "AbyssalStarWomb", "FormlessSwordSoul", "GreenwoodMedicineKingEcho",
                          "HeavenTabletGuardian", "BrokenHeavenInspector", "MoonboneImmortal", "OldHeavenDaoCore")
            if {boss + "Bag" for boss in encounters} != BAG_RULES.keys():
                raise RuntimeError("Encounter list differs from registered bag expectations")
            reputations = (5, 15, 25, 37, 55, 73, 97, 121, 157, 193, 253, 333)
            if core_bags:
                encounters, reputations = ("OldHeavenDaoCore",), (80,)
            for count, boss in enumerate(encounters, 1):
                for attempt in ("both", "solo0", "solo1"):
                    (root / "server" / f"{boss}-{attempt}.enabled").touch()
                    if boss == "BlackFurnaceIronGolem" and attempt == "solo1":
                        wait_for("Reader1", "Loopback furnace client swings Reader1 warning=")
                        (root / "server" / "finish-furnace-swing.enabled").touch()
                    for name in roles:
                        wait_for(name, f"Loopback defeated {name} {boss} {attempt} count={count} bags=")
            for name in roles:
                verify_boss_history((root / (name + ".log")).read_text(encoding="utf8", errors="replace"),
                                    name, encounters, reputations)
            verify_monuments({role: (root / (role + ".log")).read_text(encoding="utf8", errors="replace")
                              for role in roles[1:]}, encounters, master)
            server_history = (root / "server.log").read_text(encoding="utf8", errors="replace")
            verify_live_boss_scaling(server_history, encounters)
            if core_bags:
                for name in roles[1:]:
                    (root / name / "core-bag-open.enabled").touch()
                for name in roles[1:]:
                    wait_for(name, f"Loopback Core bag stable {name}")
                    history = (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                    rolls = re.findall(rf"Loopback Core bag opened {re.escape(name)} dust=(\d+) route=1 remaining=1", history)
                    if len(rolls) != 1 or not 24 <= int(rolls[0]) <= 44:
                        raise RuntimeError(f"{name}: missing or invalid Core bag reward roll")
                for name in roles:
                    (root / name / "core-route.enabled").touch()
                for name in roles:
                    wait_for(name, f"Loopback Core route ready {name}")
                (root / "core-route-submit.enabled").touch()
                wait_for("server", "Loopback Core route committed server winner=")
                server_history = (root / "server.log").read_text(encoding="utf8", errors="replace")
                outcomes = re.findall(r"Loopback Core route committed server winner=(Reader[01]) route=(\w+)", server_history)
                if len(outcomes) != 1 or outcomes[0] not in (("Reader0", "SeverHeaven"), ("Reader1", "RebuildHeaven")):
                    raise RuntimeError(f"Inconsistent Core route winner: {outcomes}")
                winner, route = outcomes[0]
                for name in roles[1:]:
                    material, rejected = (0, False) if name == winner else (1, True)
                    wait_for(name, f"Loopback Core route stable {name} route={route} material={material} rejected={rejected}")
                for proc in reversed(processes):
                    proc.terminate()
                    proc.wait(timeout=10)
                    proc.stdin.close()
                processes.clear()
                for name in roles:
                    (root / name / "core-route-reload.enabled").touch()
                launch("server", server_args, "core-route-server-restart")
                wait_for("core-route-server-restart", "Server started")
                for name in roles[1:]:
                    player = root / name / "Players" / f"{name}.plr"
                    launch(name, ["-join", "127.0.0.1", "-player", player], f"core-route-{name}-restart")
                    wait_for("core-route-server-restart", f"{name} has joined.")
                counts = tuple(int(name != winner) for name in roles[1:])
                for name, count in zip(roles[1:], counts, strict=True):
                    wait_for(f"core-route-{name}-restart", f"Loopback Core route reloaded {name} route={route} material={count}")
                wait_for("core-route-server-restart",
                         f"Loopback Core route reloaded server route={route} material={counts[0]}/{counts[1]}")
                (root / "core-route-retry.enabled").touch()
                for name, count in zip(roles[1:], counts, strict=True):
                    wait_for(f"core-route-{name}-restart", f"Loopback Core route retry denied {name} route={route} material={count}")
                (root / "server" / "core-route-retry-checked.enabled").touch()
                wait_for("core-route-server-restart",
                         f"Loopback Core route retry verified server route={route} material={counts[0]}/{counts[1]}")
                print(f"Verified Core bag pickup, route competition and restart persistence (master={master})", flush=True)
                return
            if os.environ.get("XIANXIA_TEST_EARNED_BAGS") == "1":
                open_catalog()
                print("Verified both clients opening all twelve earned bags", flush=True)
            for boss in ("GardenWarden", "BlackFurnaceIronGolem"):
                wait_for("Reader0", f"Loopback boss contact Reader0 {boss} loss=")
                wait_for("Reader0", f"Loopback dash windows Reader0 {boss} warning=")
            wait_for("server", "Loopback furnace armor strikes server warning=")
            client_history = (root / "Reader1.log").read_text(encoding="utf8", errors="replace")
            swings = re.findall(r"Loopback furnace client swings Reader1 warning=(\d+,\d+,\d+) recovery=(\d+,\d+,\d+)", client_history)
            server_losses = re.findall(r"Loopback furnace client swings server loss=(\d+)", server_history)
            if len(swings) != 1 or server_losses != [str(sum(map(int, ",".join(swings[0]).split(","))))]:
                raise RuntimeError("Furnace client swings did not match the authoritative life loss")
            print(f"Verified 36 boss deaths, participation, reputation and shared monuments (master={master})", flush=True)
            return
        if catalog:
            open_catalog()
            print("Verified both clients opening all twelve bags", flush=True)
            return
        for role in ("server", "Reader0", "Reader1"):
            wait_for(role, f"Loopback verified {role} Reader0=4/8 Reader1=5/24")
        wait_for("Reader1", "Loopback saved Reader1")
        saved = root / "Reader1" / "Players" / "Reader1.plr"
        if saved.with_suffix(".tplr").read_bytes() == (readers / "Reader1.tplr").read_bytes():
            raise RuntimeError("Reader1 mod save did not change")
        disconnect(joined, "Replacement")
        player = fixture(readers / "Reader2.plr", root / "Reader2" / "Players", ".tplr")
        replacement = launch("Reader2", ["-join", "127.0.0.1", "-player", player])
        wait_for("server", "Loopback clean import Reader2 slot=1")
        wait_for("Reader2", "Entering world with player: Reader2, IsCloud=False")
        for role in ("server", "Reader0", "Reader2"):
            wait_for(role, f"Loopback reused {role} Reader0=4/8 Reader2=6/56")
        disconnect(replacement, "Return")
        (root / "Reader1" / "return.enabled").touch()
        returning = launch("Reader1", ["-join", "127.0.0.1", "-player", saved], "return")
        wait_for("return", "Entering world with player: Reader1, IsCloud=False")
        for role in ("server", "Reader0", "Reader1"):
            wait_for("return" if role == "Reader1" else role,
                     f"Loopback returned {role} Reader0=4/8 Reader1=5/24")
        verify_session_reload({name: (root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                               for name in ("server", "Reader0", "Reader1", "return")})
        if "--sessions" in sys.argv:
            print("Verified disconnect, slot replacement and saved cooldown recovery", flush=True)
            return
        for role in ("server", "Reader0", "Reader1"):
            wait_for("return" if role == "Reader1" else role, f"Loopback wipe ready {role} children=")
        for role in ("Reader0", "Reader1"):
            (root / role / "wipe.enabled").touch()
        for role in ("server", "Reader0", "Reader1"):
            log = "return" if role == "Reader1" else role
            wait_for(log, f"Loopback both dead {role}")
            wait_for(log, f"Loopback wipe cleared {role} ticks=")
        clients = (("Reader0", "Reader0"), ("Reader1", "return"))
        for boss in ("wyrm", "jiao"):
            if boss == "jiao":
                (root / "server" / "jiao.enabled").touch()
            wait_for("server", f"Loopback {boss} rematch both participants")
            for role, log in (("server", "server"), *clients):
                if boss == "wyrm":
                    wait_for(log, f"Loopback revived {role}")
                wait_for(log, f"Loopback {boss} rematch complete {role} held={int(role != 'server')}")
            for role, log in clients:
                (root / role / f"{boss}-open.enabled").touch()
                wait_for(log, f"Loopback {boss} opened {role} rewards=")
            for role, log in clients:
                (root / role / f"{boss}-finish.enabled").touch()
                wait_for(log, f"Loopback {boss} final inventory {role} rewards=")
                verify_rewards((root / (log + ".log")).read_text(encoding="utf8", errors="replace"), role, boss)
        wait_for("return", "Loopback overflow saved Reader1 totals=")
        wait_for("return", "Loopback delivered totals=")

        def totals(log, event):
            data = (root / (log + ".log")).read_text(encoding="utf8", errors="replace")
            values = re.findall(re.escape("Loopback " + event + " totals=") + r"([0-9,]+)", data)
            if len(values) != 1:
                raise RuntimeError(f"Expected one {event} report in {log}")
            return tuple(map(int, values[0].split(",")))

        expected = totals("return", "delivered")
        if expected == totals("return", "overflow saved Reader1"):
            raise RuntimeError("No delayed rewards to recover")
        (root / "Reader1" / "reload.enabled").touch()
        for log in ("full", "partial", "drained"):
            (root / "Reader1" / (log + ".enabled")).touch()
            returning.kill()
            returning.wait(timeout=10)
            returning.stdin.close()
            processes.remove(returning)
            returning = launch("Reader1", ["-join", "127.0.0.1", "-player", saved], log)
            wait_for(log, "Entering world with player: Reader1, IsCloud=False")
            if log == "full":
                wait_for(log, "Loopback queue partial pending=")
                continue
            wait_for(log, "Loopback reload complete totals=")
            actual = totals(log, "reload complete")
            if actual != expected:
                raise RuntimeError(f"{log}: expected {expected}, received {actual}")
        verify_queue("\n".join((root / (name + ".log")).read_text(encoding="utf8", errors="replace")
                               for name in ("return", "full", "partial", "drained")))
        print("Verified both rematches, partial delivery and three inventory reloads", flush=True)
    finally:
        for marker in root.glob("*/*.enabled"):
            marker.unlink(missing_ok=True)
        for proc in reversed(processes):
            if proc.poll() is None:
                proc.terminate()
        for proc in reversed(processes):
            proc.wait(timeout=45)
            proc.stdin.close()


if __name__ == "__main__":
    run(*(Path(arg).resolve() for arg in sys.argv[1:] if not arg.startswith(("--heaven-court-walk=", "--furnace-workshop-index=", "--extra-mod=", "--tooltip-stage=", "--boss-scaling-players=")) and arg not in ("--thunder-shrine-land", "--thunder-shrine-chest", "--furnace-workshop-chain", "--furnace-workshop-smelt", "--furnace-workshop-chest", "--sect-ruin-stock", "--sect-ruin-chest", "--greenwood-garden-right", "--greenwood-garden-brew", "--greenwood-garden-chest", "--shallow-chamber-chest", "--shallow-chamber-mine", "--shallow-mine-contend", "--shallow-chamber-right", "--star-rope", "--star-rope-chest", "--moonbone-walk", "--heaven-court-walk", "--heaven-court-chest", "--moonbone-chest", "--moonbone-chest-walk", "--tide-natural", "--tide", "--sessions", "--catalog", "--bosses", "--core-bags", "--furnace-slam", "--furnace-slam-wall", "--furnace-slam-breach", "--furnace-slam-mine", "--furnace-slam-late", "--furnace-slam-cancel", "--furnace-slam-reuse", "--handoff", "--reconnect", "--master", "--progression", "--progression-housing", "--late-trial", "--late-trial-token", "--late-trial-tooltip", "--late-trial-tooltip-zh", "--tooltip-through-clear", "--ambient", "--ambient-roof", "--ambient-visual", "--summons", "--fishing-cast", "--fishing-natural-bite", "--fishing-natural-crate", "--fishing-natural-reel", "--fishing-sale", "--fishing-land", "--fishing-open", "--fishing-greenwood", "--fishing-furnace", "--fishing-star-abyss", "--fishing-thunder", "--fishing-sect", "--fishing-heaven", "--fishing-moonbone", "--fishing-awaken", "--fishing-reload", "--fishing-awaken-reload", "--fishing-restart", "--fishing-crate", "--fishing-crate-gate", "--fishing-crate-moonbone", "--starter-natural-slime", "--starter-natural-awakening", "--summons-unlocked", "--summons-threshold", "--summons-player-threshold", "--summons-player-recovery", "--summons-last", "--summons-reload", "--casts", "--arrays", "--array-range", "--array-exit", "--array-handoff", "--commissions", "--ammo", "--pills", "--companions", "--commission-recovery", "--commission-partial", "--cast-stress")))
