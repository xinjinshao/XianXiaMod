"""Verify explicit console tile audits; generation counts alone are insufficient."""
import argparse
import json
from pathlib import Path

EXPECTED = {"SwordTabletTile": (3, 4), "SingingThunderStoneTile": (2, 3),
            "RiftMembraneTile": (2, 3), "BrokenHeavenTabletTile": (4, 2),
            "ArchiveLightPillarTile": (6, 2)}

APPROACH_FIELDS = ("LeftApproachOpen", "RightApproachOpen")
APPROACH_STRUCTURES = {"SectRuinHalls", "FurnaceWorkshops", "ShallowSpiritChambers"}
PATH_STRUCTURES = {"SectRuinPaths", "FurnaceWorkshopPaths"}
SWEEP_FIELDS = ("LeftSweepClear", "RightSweepClear")


def verify_approaches(structure, *, required=False):
    if required or any(field in structure for field in APPROACH_FIELDS):
        assert all(type(structure.get(field)) is bool for field in APPROACH_FIELDS), f"Invalid or missing entrance approaches: {structure}"

def verify_sweeps(structure, *, required=False):
    if required or any(field in structure for field in SWEEP_FIELDS):
        assert all(type(structure.get(field)) is bool for field in SWEEP_FIELDS), f"Invalid or missing entrance sweeps: {structure}"
        for sweep, approach in zip(SWEEP_FIELDS, APPROACH_FIELDS):
            assert not structure[sweep] or structure.get(approach) is True, f"Clear sweep through a blocked approach: {structure}"

def verify_workshops(report):
    rooms = report.get("FurnaceWorkshops")
    assert isinstance(rooms, list) and 0 < len(rooms) <= 3, "Missing or excessive furnace workshops"
    positions = set()
    for room in rooms:
        assert (room["Width"], room["Height"]) == (35, 17), f"Workshop dimensions: {room}"
        assert room["SlagTiles"] == 238 and room["ShellIntact"] is True, f"Workshop shell: {room}"
        assert room["FurnaceCells"] == 6 and room["AnvilCells"] == 2, f"Workshop stations: {room}"
        assert room.get("StationsIntact") is True, f"Workshop station frames: {room}"
        assert room.get("BiomeActive") is True, f"Furnace biome inactive at workshop center: {room}"
        assert room["BlockedInterior"] == 0 and room["Dry"] is True, f"Workshop interior: {room}"
        verify_approaches(room)
        verify_sweeps(room)
        point = (room["X"], room["Y"])
        assert point not in positions, "Duplicate workshop bounds"
        assert 12 <= point[0] <= report["Width"] - 47 and 12 <= point[1] <= report["Height"] - 29
        positions.add(point)


def verify_workshop_paths(report):
    paths = report.get("FurnaceWorkshopPaths")
    assert isinstance(paths, list) and 0 < len(paths) <= 3, "No saved workshop access paths"
    verify_path_attachments(paths, report["FurnaceWorkshops"])
    for path in paths:
        assert path["Height"] == 6 and 5 <= path["Width"] <= 40
        assert all(path.get(flag) is True for flag in ("InteriorClear", "ShellIntact", "Dry", "OpenWorkshopEntrance", "OpenCavityExit")), path


def verify_sect_paths(report):
    paths = report.get("SectRuinPaths")
    assert isinstance(paths, list) and 0 < len(paths) <= 2, "No saved sect hall access paths"
    verify_path_attachments(paths, report["SectRuinHalls"])
    for path in paths:
        assert path["Height"] == 7 and 5 <= path["Width"] <= 48
        assert all(path.get(flag) is True for flag in ("InteriorClear", "ShellIntact", "Dry", "AttachedHall", "OpenHallEntrance", "OpenCavityExit")), path


def verify_path_attachments(paths, rooms):
    # Both generated corridor layouts meet the room boundary nine tiles above its bottom.
    connected_rooms = set()
    for path in paths:
        attached = [
            room for room in rooms
            if path["Y"] == room["Y"] + room["Height"] - 9
            and (path["X"] + path["Width"] == room["X"] or path["X"] == room["X"] + room["Width"])
        ]
        assert len(attached) == 1, f"Expected one room at the path entrance: {path}, matches: {attached}"
        if "LeftApproachOpen" in attached[0]:
            side = "LeftApproachOpen" if path["X"] < attached[0]["X"] else "RightApproachOpen"
            assert attached[0][side] is True, f"Path has an obstructed entrance approach: {path}"
        room = attached[0]["X"], attached[0]["Y"]
        assert room not in connected_rooms, f"Multiple access paths for room at {room}"
        connected_rooms.add(room)


def verify_gardens(report):
    gardens = report.get("GreenwoodGardens")
    assert isinstance(gardens, list) and 0 < len(gardens) <= 3, "No saved Greenwood gardens"
    for garden in gardens:
        assert (garden["Width"], garden["Height"], garden["SoilTiles"]) == (31, 13, 124)
        assert garden["Crops"] == 6 and sorted(garden["CropFrames"]) == [0, 0, 18, 18, 36, 36]
        assert garden.get("BiomeActive") is True, f"Greenwood biome inactive at garden walkway: {garden}"
        assert all(garden.get(flag) is True for flag in ("BedIntact", "WalkwayClear", "Dry", "ShelterIntact")), garden
        verify_approaches(garden)
        verify_sweeps(garden)
        # Older audits lack both fields. Never accept a partial or contradictory pair.
        if "LeftShelterWalkable" in garden or "RightShelterWalkable" in garden:
            for side in ("Left", "Right"):
                walkable = garden.get(side + "ShelterWalkable")
                assert type(walkable) is bool, f"Invalid garden shelter footing: {garden}"
                assert not walkable or garden.get(side + "ApproachOpen") is True, f"Walkable through closed garden entrance: {garden}"


def verify_thunder_shrines(report):
    shrines = report.get("ThunderCloudShrines")
    assert isinstance(shrines, list) and 0 < len(shrines) <= 3, "No saved thunder cloud shrines"
    for shrine in shrines:
        if "ExteriorLandingColumns" in shrine:
            columns = shrine["ExteriorLandingColumns"]
            assert isinstance(columns, list) and all(type(x) is int for x in columns), shrine
            assert columns == sorted(set(columns)), shrine
            assert all(shrine["X"] < x < shrine["X"] + shrine["Width"] - 1 for x in columns), shrine
        assert (shrine["Width"], shrine["Height"], shrine["CloudTiles"]) == (51, 13, 153)
        assert all(shrine.get(flag) is True for flag in ("PlatformIntact", "AirspaceClear", "Dry", "StoneIntact")), shrine
        assert shrine.get("BiomeActive") is True, f"Biome inactive at shrine: {shrine}"


def verify_heaven_courts(report):
    courts = report.get("FallenHeavenCourts")
    assert isinstance(courts, list) and 0 < len(courts) <= 2, "No saved fallen heaven courts"
    for court in courts:
        assert (court["Width"], court["Height"], court["JadeTiles"]) == (49, 23, 247)
        assert all(court.get(flag) is True for flag in ("ShellIntact", "InteriorClear", "EntrancesOpen", "Dry", "TabletIntact", "PillarIntact")), court
        assert court.get("BiomeActive") is True, f"Biome inactive at court: {court}"
        connector = court.get("Connector")
        if connector is None:
            continue
        assert isinstance(connector, dict), connector
        x, y, width, height = (connector.get(name) for name in ("X", "Y", "Width", "Height"))
        assert all(type(value) is int for value in (x, y, width, height)), connector
        assert 3 <= width <= 24 and height == 5 and y == court["Y"] + 16, connector
        assert x + width == court["X"] or x == court["X"] + court["Width"], connector
        assert 12 <= x <= report["Width"] - width - 12, connector
        assert type(connector.get("CaveToLandingWalkable")) is bool, connector


def verify_star_bridges(report):
    bridges = report.get("StarAbyssBridges")
    assert isinstance(bridges, list) and 0 < len(bridges) <= 3, "No saved star abyss bridges"
    for bridge in bridges:
        assert (bridge["Width"], bridge["Height"], bridge["CrystalTiles"]) == (45, 27, 252)
        assert all(bridge.get(flag) is True for flag in ("GeometryIntact", "InteriorClear", "Dry", "MembraneIntact")), bridge
        assert bridge.get("BiomeActive") is True, f"Biome inactive at bridge: {bridge}"


def verify_moonbone_terraces(report):
    terraces = report.get("MoonboneTerraces")
    assert isinstance(terraces, list) and 0 < len(terraces) <= 2, "No saved moonbone terraces"
    for terrace in terraces:
        assert (terrace["Width"], terrace["Height"]) == (47, 23)
        assert terrace["BoneTiles"] in (316, 324)
        assert all(terrace.get(flag) is True for flag in ("GeometryIntact", "InteriorClear", "Dry")), terrace
        assert terrace.get("BiomeActive") is True, f"Biome inactive at terrace: {terrace}"
        connector = terrace.get("Connector")
        if connector is not None:
            assert isinstance(connector, dict), connector
            x, y, width, height = (connector.get(name) for name in ("X", "Y", "Width", "Height"))
            assert all(type(value) is int for value in (x, y, width, height)), connector
            assert 3 <= width <= 24 and height == 5 and y == terrace["Y"] + 15, connector
            assert x + width == terrace["X"] or x == terrace["X"] + terrace["Width"], connector
            assert 12 <= x <= report["Width"] - width - 12, connector
            assert all(connector.get(flag) is True for flag in ("Supported", "Dry", "Clear")), connector
            if "CaveToLandingWalkable" in connector:
                assert type(connector["CaveToLandingWalkable"]) is bool, connector


def verify_shallow_chambers(report):
    chambers = report.get("ShallowSpiritChambers")
    assert isinstance(chambers, list) and 0 < len(chambers) <= 3, "No saved shallow spirit chambers"
    for chamber in chambers:
        assert (chamber["Width"], chamber["Height"]) == (29, 15)
        assert 1 <= chamber["OreTiles"] <= 64 and chamber["OreTiles"] + chamber["MossTiles"] == 119
        assert chamber["ExposedOreTiles"] == min(chamber["OreTiles"], 6)
        verify_approaches(chamber)
        verify_sweeps(chamber)
        if any(key in chamber for key in ("ConnectorSpan", "LeftCaveWalkable", "RightCaveWalkable")):
            span = chamber.get("ConnectorSpan")
            assert type(span) is int and (span == 0 or 3 <= abs(span) <= 16), f"Invalid chamber span: {chamber}"
            for side in ("Left", "Right"):
                walkable = chamber.get(side + "CaveWalkable")
                assert type(walkable) is bool, f"Missing chamber route: {chamber}"
                assert not walkable or chamber.get(side + "ApproachOpen") is True, f"Closed chamber route: {chamber}"
        assert all(chamber.get(flag) is True for flag in ("GeometryIntact", "InteriorClear", "Dry", "OreSeamIntact")), chamber
        assert chamber.get("BiomeActive") is True, f"Biome inactive at chamber: {chamber}"


def verify_sect_halls(report):
    for hall in report["SectRuinHalls"]:
        assert hall["Bricks"] == 278 and hall["BlockedInterior"] == 0 and hall["SwordTablets"] >= 2, hall
        assert hall["EntrancesOpen"] is True and hall["Dry"] is True, hall
        verify_approaches(hall)
        verify_sweeps(hall)
        assert hall.get("BiomeActive") is True, f"Sect biome inactive at hall center: {hall}"
        chests = hall.get("SupplyChests")
        assert isinstance(chests, list) and len(chests) <= 1
        for chest in chests:
            assert chest["Intact"] is True and (chest["x"], chest["y"]) == (hall["X"] + 19, hall["Y"] + 14), chest


STRUCTURES = {
    "SectRuinHalls": (2, 41, 41, 19, verify_sect_halls),
    "SectRuinPaths": (2, 5, 48, 7, verify_sect_paths),
    "GreenwoodGardens": (3, 31, 31, 13, verify_gardens),
    "FurnaceWorkshops": (3, 35, 35, 17, verify_workshops),
    "FurnaceWorkshopPaths": (3, 5, 40, 6, verify_workshop_paths),
    "ThunderCloudShrines": (3, 51, 51, 13, verify_thunder_shrines),
    "FallenHeavenCourts": (2, 49, 49, 23, verify_heaven_courts),
    "StarAbyssBridges": (3, 45, 45, 27, verify_star_bridges),
    "MoonboneTerraces": (2, 47, 47, 23, verify_moonbone_terraces),
    "ShallowSpiritChambers": (3, 29, 29, 15, verify_shallow_chambers),
}


def verify_all_structures(report, *, require_approaches=False):
    """Check every recorded fresh structure, including cross-system rectangle conflicts.

    A safe placement may be skipped; empty lists are reported rather than treated as coverage.
    This cannot discover structures missing from the saved registry or prove player traversal.
    """
    rectangles = []
    counts = {}
    for name, (limit, min_width, max_width, height, validate) in STRUCTURES.items():
        entries = report.get(name)
        assert isinstance(entries, list) and len(entries) <= limit, f"Missing or excessive registry: {name}"
        counts[name] = len(entries)
        for entry in entries:
            if name in PATH_STRUCTURES and (require_approaches or "PathSweepClear" in entry):
                assert type(entry.get("PathSweepClear")) is bool, f"Invalid or missing connector sweep: {entry}"
                if "CavityToCenterWalkable" in entry:
                    assert type(entry["CavityToCenterWalkable"]) is bool, f"Invalid footing result: {entry}"
                    assert not entry["CavityToCenterWalkable"] or entry.get("CavityToCenterClear") is True, f"Walkable without clearance: {entry}"
                if "CavityToCenterClear" in entry:
                    assert type(entry["CavityToCenterClear"]) is bool, f"Invalid cavity-to-center sweep: {entry}"
                    assert not entry["CavityToCenterClear"] or entry["PathSweepClear"], f"Blocked connector on clear route: {entry}"
            if require_approaches and name in APPROACH_STRUCTURES:
                verify_approaches(entry, required=True)
                verify_sweeps(entry, required=True)
            x, y, w, h = (entry[key] for key in ("X", "Y", "Width", "Height"))
            assert all(type(value) is int for value in (x, y, w, h)), f"Noninteger bounds: {name}"
            assert min_width <= w <= max_width and h == height, f"Invalid dimensions: {name}: {entry}"
            assert 12 <= x <= report["Width"] - w - 12 and 12 <= y <= report["Height"] - h - 12, f"Out of world: {name}: {entry}"
            for other_name, ox, oy, ow, oh in rectangles:
                assert not (x < ox + ow and x + w > ox and y < oy + oh and y + h > oy), f"Overlapping structures: {name} and {other_name}"
            rectangles.append((name, x, y, w, h))
        if entries:
            validate(report)
    return counts


def verify_objects(report, *, expect_empty=False):
    entries = report["Objects"]
    assert len(entries) == len(EXPECTED) and {e["Name"] for e in entries} == set(EXPECTED)
    for entry in entries:
        height, count = EXPECTED[entry["Name"]]
        if expect_empty:
            count = 0
        assert entry["Height"] == height
        assert entry["Origins"] == entry["Complete"] == count, f"Missing/incomplete: {entry}"
        assert entry.get("Supported") == count, f"Missing/invalid support: {entry}"
        assert entry["Cells"] == count * height * 2, f"Orphan tiles: {entry}"


def verify(run, *, required=(), all_structures=False):
    root = Path(run)
    log = (root / "runtime.log").read_text(encoding="utf-8-sig")
    reports = [json.loads(line.split("SavedWorldAudit: ", 1)[1])
               for line in log.splitlines() if "SavedWorldAudit: " in line]
    assert reports, "No actual console tile audit recorded"
    report = reports[-1]
    assert "Server started" in log and "[ERROR]" not in log, "Server startup/error check failed"
    verify_objects(report)
    for name in required:
        STRUCTURES[name][-1](report)
    if all_structures:
        report["VerifiedStructureCounts"] = verify_all_structures(report)
    for extension in ("wld", "twld"):
        assert (root / "save/Worlds" / f"GenerationProbe.{extension}").stat().st_size > 0
    report["Scope"] = ("Final loaded counts/frames and all registered fresh structure geometry/bounds; unregistered structures, global accessibility and full biome activation unverified"
                       if all_structures else "Final loaded tile counts and frames; accessibility/biome activation unverified")
    (root / "save-audit-report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"Saved tile audit passed: {report['Width']}x{report['Height']}; {root}")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    parser.add_argument("--require-workshops", action="store_true", help="Require saved furnace room shells and both vanilla station footprints")
    parser.add_argument("--require-workshop-paths", action="store_true")
    parser.add_argument("--require-sect-paths", action="store_true", help="Require hall connectors with an open dry cave beyond the finished tunnel")
    parser.add_argument("--require-greenwood-gardens", action="store_true", help="Require planted gardens and intact vanilla alchemy shelters")
    parser.add_argument("--require-thunder-shrines", action="store_true", help="Require flat thunder cloud platforms and complete singing stones")
    parser.add_argument("--require-heaven-courts", action="store_true", help="Require open jade courts with complete tablets and archive pillars")
    parser.add_argument("--require-star-bridges", action="store_true", help="Require broken crystal crossings, dry lower landings and complete rift membranes")
    parser.add_argument("--require-moonbone-terraces", action="store_true", help="Require dry lunar terraces with intact steps, raised center and broken ribs")
    parser.add_argument("--require-shallow-chambers", action="store_true", help="Require dry starter chambers with intact exposed spirit-ore seams")
    parser.add_argument("--verify-structures", action="store_true", help="Validate every recorded fresh structure, world bounds and cross-system overlaps; report skipped placements as zero")
    args = parser.parse_args()
    required = [name for option, name in (
        ("require_workshops", "FurnaceWorkshops"),
        ("require_workshop_paths", "FurnaceWorkshopPaths"),
        ("require_sect_paths", "SectRuinPaths"),
        ("require_greenwood_gardens", "GreenwoodGardens"),
        ("require_thunder_shrines", "ThunderCloudShrines"),
        ("require_heaven_courts", "FallenHeavenCourts"),
        ("require_star_bridges", "StarAbyssBridges"),
        ("require_moonbone_terraces", "MoonboneTerraces"),
        ("require_shallow_chambers", "ShallowSpiritChambers"),
    ) if getattr(args, option)]
    for run in args.runs:
        verify(run, required=required, all_structures=args.verify_structures)
