"""Audit runner failure handling: real child handles plus deterministic timeout cases."""
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch

spec = importlib.util.spec_from_file_location("audit_runner", Path(__file__).parents[1] / "verify_registered_summons.py")
runner = importlib.util.module_from_spec(spec)
with patch.object(sys, "path", [str(Path(spec.origin).parent), *sys.path]):
    spec.loader.exec_module(runner)


class AuditWaitTests(unittest.TestCase):
    def test_disabled_generation_requires_an_explicit_runtime_boolean(self):
        runner.validate_world_generation_disabled({"worldGenerationEnabled": False})
        for invalid in ({}, {"worldGenerationEnabled": True}, {"worldGenerationEnabled": 0},
                        {"worldGenerationEnabled": "false"}):
            with self.subTest(report=invalid), self.assertRaisesRegex(RuntimeError, "generation is disabled"):
                runner.validate_world_generation_disabled(invalid)

    def test_reload_requires_startup_after_the_world_report(self):
        for ready in runner.SERVER_READY_MARKERS:
            with self.subTest(ready=ready), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                report = root / "world.json"
                log = root / "server.log"
                report.write_text('{"WorldDifficulty": 2}', encoding="utf-8")
                child = Mock()
                child.poll.return_value = None
                with patch.object(runner.time, "sleep", side_effect=lambda _: log.write_text(ready, encoding="utf-8")) as sleep:
                    self.assertEqual(runner.wait_for_reloaded_world(child, report, log, 5), {"WorldDifficulty": 2})
                    sleep.assert_called_once()
                log.write_text("Main engine crash\n" + ready, encoding="utf-8")
                with self.assertRaisesRegex(RuntimeError, "Reload failed before server startup"):
                    runner.wait_for_reloaded_world(child, report, log, 5)
                log.write_text("", encoding="utf-8")
                child.poll.return_value = 1
                with self.assertRaisesRegex(RuntimeError, "exited with code 1"):
                    runner.wait_for_reloaded_world(child, report, log, 5)
                child.poll.return_value = None
                with self.assertRaisesRegex(RuntimeError, "world report and start the server"):
                    runner.wait_for_reloaded_world(child, report, log, 0)

    def test_foundation_archives_require_real_distinct_files_and_retry_evidence(self):
        with tempfile.TemporaryDirectory() as temp:
            report = Path(temp) / "summon-audit.json"
            directory = report.parent / "FoundationCharacter"
            directory.mkdir()
            stem = "Foundation-" + "a" * 32
            saved = [stem, stem + "-legacy-active.failed", stem + "-legacy-active.retried"]
            paired = saved + [stem + "-legacy-active", stem + "-legacy-cleared"]
            for name in paired:
                for extension in (".plr", ".tplr"):
                    (directory / (name + extension)).write_bytes(b"data")
            (directory / (stem + "-vanilla-only.plr")).write_bytes(b"vanilla")
            checks = ["native foundation save writes both nonempty character files: " + name + ".plr" for name in saved]
            checks.append("native reusable token cannot restart the completed retry or change resources after disk reload")
            runner.validate_foundation_archives({"checks": checks}, report)
            with self.assertRaisesRegex(RuntimeError, "Missing distinct"):
                runner.validate_foundation_archives({"checks": [checks[0], checks[1], checks[1], checks[3]]}, report)
            with self.assertRaisesRegex(RuntimeError, "Missing post-reload"):
                runner.validate_foundation_archives({"checks": checks[:-1]}, report)
            companion = directory / (stem + "-vanilla-only.tplr")
            companion.write_bytes(b"unexpected")
            with self.assertRaisesRegex(RuntimeError, "Expected a standalone"):
                runner.validate_foundation_archives({"checks": checks}, report)
            companion.unlink()
            (directory / (saved[-1] + ".tplr")).write_bytes(b"")
            with self.assertRaisesRegex(RuntimeError, "Missing or empty"):
                runner.validate_foundation_archives({"checks": checks}, report)

    def test_gold_chest_reload_requires_distinct_scope_and_transfer_evidence(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            world_report = root / "reloaded-world-audit.json"
            world_report.write_text("{}", encoding="utf-8")
            child = Mock()
            child.poll.return_value = None
            with patch.object(runner.subprocess, "Popen", return_value=child) as start:
                for result in (
                    {"scope": "full", "checks": ["native natural gold chest at 20,120"]},
                    {"scope": "gold-chest", "checks": ["world progression restored"]},
                ):
                    with patch.object(runner, "wait_for_report", return_value=result), self.assertRaisesRegex(
                        RuntimeError, "missing natural gold chest transfer evidence"
                    ):
                        runner.verify_reload([], root, {}, root, world_report, 5, verify_gold_chest=True)
                valid = {"scope": "gold-chest", "checks": ["native natural gold chest at 20,120"]}
                with patch.object(runner, "wait_for_report", return_value=valid) as wait, patch.object(
                    runner, "wait_for_reloaded_world", return_value={}
                ) as ready:
                    self.assertEqual(runner.verify_reload([], root, {}, root, world_report, 5, verify_gold_chest=True), {})
                ready.assert_called_once_with(child, world_report, root / "reload-server.log", 5)
                self.assertEqual(start.call_args.kwargs["env"]["XIANXIA_AUDIT_SCOPE"], "gold-chest")
                self.assertEqual(start.call_args.kwargs["env"]["XIANXIA_AUDIT_SUMMONS"], "1")
                self.assertEqual(wait.call_args.args[1], root / "reloaded-gold-chest-audit.json")
                self.assertEqual(wait.call_args.kwargs["world_report"], world_report)

    def test_special_world_requires_the_requested_engine_flag(self):
        required = ("ZenithWorld", "RemixWorld", "NotTheBeesWorld")
        self.assertTrue(set(required).issubset(runner.SPECIAL_WORLD_FLAGS))
        runner.validate_special_world({}, ())
        runner.validate_special_world(dict.fromkeys(required, True), required)
        with self.assertRaisesRegex(ValueError, "NotTheBeesWorld"):
            runner.validate_special_world({"ZenithWorld": True, "RemixWorld": True}, required)
        for expected in runner.SPECIAL_WORLD_FLAGS:
            other = "DrunkWorld" if expected != "DrunkWorld" else "GoodWorld"
            runner.validate_special_world({expected: True, other: False}, (expected,))
            for report in ({other: True}, {expected: False}, {expected: 1}, {expected: "true"}):
                with self.subTest(expected=expected, report=report), self.assertRaisesRegex(ValueError, expected):
                    runner.validate_special_world(report, (expected,))

    def test_loaded_world_requires_flags_from_the_engine_report(self):
        flags = ("ZenithWorld", "RemixWorld")
        runner.validate_loaded_special_world({}, ())
        runner.validate_loaded_special_world({"specialWorldFlags": dict.fromkeys(flags, True)}, flags)
        with self.assertRaisesRegex(ValueError, "specialWorldFlags"):
            runner.validate_loaded_special_world({"ZenithWorld": True, "RemixWorld": True}, flags)
        with self.assertRaisesRegex(ValueError, "RemixWorld"):
            runner.validate_loaded_special_world({"specialWorldFlags": {"ZenithWorld": True, "RemixWorld": 1}}, flags)

    def test_generated_landmarks_require_active_biomes(self):
        import verify_saved_world_audit as world
        cases = {
            "ThunderCloudShrines": dict(CloudTiles=153, PlatformIntact=True, AirspaceClear=True, StoneIntact=True),
            "FallenHeavenCourts": dict(JadeTiles=247, ShellIntact=True, InteriorClear=True,
                                       EntrancesOpen=True, TabletIntact=True, PillarIntact=True),
            "StarAbyssBridges": dict(CrystalTiles=252, GeometryIntact=True, InteriorClear=True, MembraneIntact=True),
            "MoonboneTerraces": dict(BoneTiles=316, GeometryIntact=True, InteriorClear=True),
            "ShallowSpiritChambers": dict(OreTiles=6, MossTiles=113, ExposedOreTiles=6,
                                         GeometryIntact=True, InteriorClear=True, OreSeamIntact=True,
                                         LeftApproachOpen=True, RightApproachOpen=False,
                                         LeftSweepClear=True, RightSweepClear=False),
        }
        for name, geometry in cases.items():
            _, width, _, height, _ = world.STRUCTURES[name]
            entry = dict(geometry, X=100, Y=100, Width=width, Height=height, Dry=True, BiomeActive=True)
            report = dict.fromkeys(world.STRUCTURES, [])
            report.update(Width=4200, Height=1200)
            report[name] = [entry]
            with self.subTest(structure=name):
                self.assertEqual(world.verify_all_structures(report)[name], 1)
                if name == "ShallowSpiritChambers":
                    entry["RightSweepClear"] = True
                    with self.assertRaisesRegex(AssertionError, "Clear sweep through a blocked approach"):
                        world.verify_all_structures(report, require_approaches=True)
                    del entry["RightSweepClear"]
                    with self.assertRaisesRegex(AssertionError, "Invalid or missing entrance sweeps"):
                        world.verify_all_structures(report, require_approaches=True)
                    entry["RightSweepClear"] = False
                del entry["BiomeActive"]
                with self.assertRaisesRegex(AssertionError, "Biome inactive"):
                    world.verify_all_structures(report)
                entry["BiomeActive"] = False
                with self.assertRaisesRegex(AssertionError, "Biome inactive"):
                    world.verify_all_structures(report)

    def test_moonbone_terrace_accepts_both_complete_layouts(self):
        import verify_saved_world_audit as world
        terrace = dict(Width=47, Height=23, BoneTiles=316, GeometryIntact=True,
                       InteriorClear=True, Dry=True, BiomeActive=True)
        report = {"MoonboneTerraces": [terrace]}
        for count in (316, 324):
            terrace["BoneTiles"] = count
            world.verify_moonbone_terraces(report)
        terrace["BoneTiles"] = 323
        with self.assertRaises(AssertionError):
            world.verify_moonbone_terraces(report)

    def test_moonbone_terrace_validates_connected_passage(self):
        import verify_saved_world_audit as world
        connector = dict(X=147, Y=115, Width=8, Height=5, Supported=True, Dry=True, Clear=True)
        terrace = dict(X=100, Y=100, Width=47, Height=23, BoneTiles=324, GeometryIntact=True,
                       InteriorClear=True, Dry=True, BiomeActive=True, Connector=connector)
        report = {"Width": 4200, "MoonboneTerraces": [terrace]}
        world.verify_moonbone_terraces(report)
        for field, value in (("X", 148), ("Width", 25), ("Y", 114), ("Clear", False), ("Supported", 1)):
            with self.subTest(field=field), self.assertRaises(AssertionError):
                terrace["Connector"] = dict(connector, **{field: value})
                world.verify_moonbone_terraces(report)

    def test_thunder_shrine_exterior_landing_gate(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=4200, Height=1200, Surface=250, ModTiles=400, ModWalls=80, GoldChestSupplies=[],
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, Objects=[
                          dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count,
                               Cells=count * height * 2)
                          for name, (height, count) in world.EXPECTED.items()
                      ])
        shrine = dict(X=100, Y=100, Width=51, Height=13, CloudTiles=153, PlatformIntact=True,
                      AirspaceClear=True, StoneIntact=True, Dry=True, BiomeActive=True)
        report["ThunderCloudShrines"] = [shrine]
        runner.validate_generated_world(report, 1)
        with self.assertRaisesRegex(ValueError, "exterior landing"):
            runner.validate_generated_world(report, 1, require_thunder_landing=True)
        shrine["ExteriorLandingColumns"] = [101, 149]
        runner.validate_reload(report, report, 1, require_thunder_landing=True)
        blocked = {**shrine, "X": 200, "ExteriorLandingColumns": []}
        with self.assertRaisesRegex(ValueError, "exterior landing"):
            runner.validate_reload(report, {**report, "ThunderCloudShrines": [shrine, blocked]}, 1,
                                   require_thunder_landing=True)
        for columns in ([100], [150], [True], [101, 101], [149, 101]):
            with self.subTest(columns=columns), self.assertRaises(AssertionError):
                world.verify_thunder_shrines({**report, "ThunderCloudShrines": [
                    {**shrine, "ExteriorLandingColumns": columns}]})

    def test_heaven_court_connector_geometry(self):
        import verify_saved_world_audit as world
        court = dict(X=100, Y=100, Width=49, Height=23, JadeTiles=247, ShellIntact=True,
                     InteriorClear=True, EntrancesOpen=True, Dry=True, TabletIntact=True, PillarIntact=True,
                     BiomeActive=True)
        report = {"Width": 4200, "FallenHeavenCourts": [court]}
        world.verify_heaven_courts(report)
        connector = dict(X=87, Y=116, Width=13, Height=5, CaveToLandingWalkable=True)
        for x in (87, 149):
            court["Connector"] = dict(connector, X=x)
            world.verify_heaven_courts(report)
        for field, value in (("X", 88), ("Y", 115), ("Width", 25), ("CaveToLandingWalkable", 1)):
            with self.subTest(field=field), self.assertRaises(AssertionError):
                court["Connector"] = dict(connector, **{field: value})
                world.verify_heaven_courts(report)

    def test_moonbone_passage_reports_walkability_as_a_boolean(self):
        import verify_saved_world_audit as world
        terrace = dict(X=100, Y=100, Width=47, Height=23, BoneTiles=324,
                       BiomeActive=True, GeometryIntact=True, InteriorClear=True, Dry=True)
        connector = dict(X=147, Y=115, Width=8, Height=5, Supported=True, Dry=True, Clear=True)
        terrace["Connector"] = connector
        report = {"Width": 4200, "MoonboneTerraces": [terrace]}
        for value in (True, False):
            connector["CaveToLandingWalkable"] = value
            world.verify_moonbone_terraces(report)
        connector["CaveToLandingWalkable"] = "true"
        with self.assertRaises(AssertionError):
            world.verify_moonbone_terraces(report)

    def test_generated_world_can_require_a_moonbone_connector(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=4200, Height=1200, Surface=250, ModTiles=400, ModWalls=80, GoldChestSupplies=[],
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, Objects=[
                          dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count,
                               Cells=count * height * 2)
                          for name, (height, count) in world.EXPECTED.items()
                      ])
        terrace = dict(X=100, Y=100, Width=47, Height=23, BoneTiles=324, GeometryIntact=True,
                       InteriorClear=True, Dry=True, BiomeActive=True, Connector=None)
        report["MoonboneTerraces"] = [terrace]
        self.assertEqual(runner.validate_generated_world(report, 1)["MoonboneTerraces"], 1)
        with self.assertRaisesRegex(ValueError, "connector did not generate"):
            runner.validate_generated_world(report, 1, require_moonbone_connector=True)
        terrace["Connector"] = dict(X=147, Y=115, Width=8, Height=5, Supported=True, Dry=True, Clear=True)
        self.assertEqual(runner.validate_generated_world(report, 1, require_moonbone_connector=True)["MoonboneTerraces"], 1)
        required = {"require_walkable": ("MoonboneTerraces",)}
        with self.assertRaisesRegex(ValueError, "No supported route"):
            runner.validate_generated_world(report, 1, **required)
        terrace["Connector"]["CaveToLandingWalkable"] = True
        self.assertEqual(runner.validate_generated_world(report, 1, **required)["MoonboneTerraces"], 1)
        blocked = {**terrace, "Connector": {**terrace["Connector"], "CaveToLandingWalkable": False}}
        with self.assertRaisesRegex(ValueError, "No supported route"):
            runner.validate_reload(report, {**report, "MoonboneTerraces": [blocked]}, 1, **required)
        with self.assertRaisesRegex(ValueError, "changed after reload"):
            runner.validate_reload(report, {**report, "MoonboneTerraces": [{**terrace, "Connector": None}]}, 1)

    def test_require_star_rope_checks_generated_and_reloaded_connector(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=4200, Height=1200, Surface=250, ModTiles=400, ModWalls=80, GoldChestSupplies=[],
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, Objects=[
                          dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count,
                               Cells=count * height * 2)
                          for name, (height, count) in world.EXPECTED.items()
                      ])
        bridge = dict(X=100, Y=100, Width=45, Height=27, CrystalTiles=252, GeometryIntact=True,
                      InteriorClear=True, Dry=True, BiomeActive=True, MembraneIntact=True, Connector=None)
        with self.assertRaisesRegex(ValueError, "no bridges generated"):
            runner.validate_generated_world(report, 1, require_star_rope=True)
        report["StarAbyssBridges"] = [bridge]
        runner.validate_generated_world(report, 1)
        with self.assertRaisesRegex(ValueError, r"\(100, 100\) no connector"):
            runner.validate_generated_world(report, 1, require_star_rope=True)
        path = dict(X=97, Y=121, Width=3, Height=5, Supported=True, Dry=True, Clear=True,
                    OpenCavityExit=True, RopeIntact=True, ExitDrop=8)
        bridge["Connector"] = path
        runner.validate_reload(report, report, 1, require_star_rope=True)
        with self.assertRaisesRegex(ValueError, "drop=0, rope=False"):
            flat = {**report, "StarAbyssBridges": [{**bridge, "Connector": {**path, "ExitDrop": 0, "RopeIntact": False}}]}
            runner.validate_generated_world(flat, 1, require_star_rope=True)
        for change in (dict(X=98), dict(RopeIntact=False), dict(Dry=False), dict(ExitDrop=0), dict(ExitDrop=9)):
            with self.subTest(change=change), self.assertRaisesRegex(ValueError, "No safe Star Abyss rope connector"):
                reloaded = {**report, "StarAbyssBridges": [{**bridge, "Connector": {**path, **change}}]}
                runner.validate_reload(report, reloaded, 1, require_star_rope=True)

    def test_fresh_mining_supplies_survive_reload_with_exact_stacks(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=6400, Height=1800, Surface=400, ModTiles=400, ModWalls=80, GoldChestSupplies=[],
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, Objects=[
                          dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count,
                               Cells=count * height * 2)
                          for name, (height, count) in world.EXPECTED.items()])
        chamber = dict(X=800, Y=500, Width=29, Height=15, OreTiles=6, MossTiles=113, ExposedOreTiles=6,
                       GeometryIntact=True, InteriorClear=True, OreSeamIntact=True, Dry=True, BiomeActive=True,
                       LeftApproachOpen=True, RightApproachOpen=False, LeftSweepClear=True, RightSweepClear=False)
        report["ShallowSpiritChambers"] = [chamber]
        runner.validate_generated_world(report, 2)
        kit = [dict(Name="Torch", stack=12), dict(Name="Rope", stack=25), dict(Name="MiningPotion", stack=1)]
        stocked = dict(report, ShallowSpiritChambers=[dict(chamber, MiningSupplies=kit)])
        runner.validate_reload(stocked, stocked, 2)
        gate = ("ShallowSpiritChambers",)
        connected = dict(stocked["ShallowSpiritChambers"][0], ConnectorSpan=-16, LeftCaveWalkable=True, RightCaveWalkable=False)
        routes = dict(report, ShallowSpiritChambers=[connected])
        runner.validate_reload(routes, routes, 2, require_walkable=gate)
        with self.assertRaisesRegex(ValueError, "No supported cave route"):
            runner.validate_generated_world(stocked, 2, require_walkable=gate)
        broken = dict(routes, ShallowSpiritChambers=[connected, dict(connected, X=900, LeftCaveWalkable=False)])
        with self.assertRaisesRegex(ValueError, "No supported cave route.*900"):
            runner.validate_reload(routes, broken, 2, require_walkable=gate)
        for invalid in (dict(connected, ConnectorSpan=17), dict(connected, ConnectorSpan=True),
                        dict(connected, RightCaveWalkable=True), dict(connected, LeftCaveWalkable=1)):
            with self.assertRaisesRegex(AssertionError, "chamber"):
                runner.validate_generated_world(dict(report, ShallowSpiritChambers=[invalid]), 2)
        for contents in (None, [], kit[:2], kit + kit[:1], [*kit[:2], dict(kit[2], stack=True)],
                         [dict(kit[0], stack=11), *kit[1:]], [*kit[:2], dict(kit[2], Name="IronOre")]):
            invalid = dict(report, ShallowSpiritChambers=[dict(chamber, MiningSupplies=contents)])
            with self.assertRaisesRegex(ValueError, "Invalid mining supplies"):
                runner.validate_generated_world(invalid, 2)
            with self.assertRaisesRegex(ValueError, "Invalid mining supplies"):
                runner.validate_reload(stocked, invalid, 2)

    def test_greenwood_seed_regression_requires_a_complete_dry_garden(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=6400, Height=1800, Surface=400, ModTiles=400, ModWalls=80, GoldChestSupplies=[],
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, Objects=[
                          dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count,
                               Cells=count * height * 2)
                          for name, (height, count) in world.EXPECTED.items()
                      ])
        with self.assertRaisesRegex(ValueError, "Required structure did not generate: GreenwoodGardens"):
            runner.validate_generated_world(report, 2, required=("GreenwoodGardens",))
        with self.assertRaisesRegex(ValueError, "Required Greenwood garden entrance"):
            runner.validate_generated_world(report, 2, require_greenwood_approach=True)
        garden = dict(X=2445, Y=473, Width=31, Height=13, SoilTiles=124,
                      Crops=6, CropFrames=[0, 18, 36, 0, 18, 36], BiomeActive=True,
                      BedIntact=True, WalkwayClear=True, Dry=True, ShelterIntact=True,
                      LeftApproachOpen=True, RightApproachOpen=False, LeftSweepClear=True, RightSweepClear=False)
        gate = ("GreenwoodGardens",)
        with self.assertRaisesRegex(ValueError, "No Greenwood gardens"):
            runner.validate_generated_world(report, 2, require_walkable=gate)
        left = dict(garden, LeftShelterWalkable=True, RightShelterWalkable=False)
        right = dict(left, X=2600, LeftApproachOpen=False, LeftSweepClear=False, RightApproachOpen=True,
                     RightSweepClear=True, LeftShelterWalkable=False, RightShelterWalkable=True)
        supplies = [dict(Name=name, stack=2) for name in ("BottledWater", "Daybloom", "Mushroom")]
        stocked = dict(report, GreenwoodGardens=[dict(left, BrewingSupplies=supplies)])
        runner.validate_generated_world(stocked, 2, require_walkable=gate)
        runner.validate_reload(stocked, dict(stocked), 2, require_walkable=gate)
        for contents in (None, [], supplies[:-1], supplies + supplies[:1], list(reversed(supplies)),
                         [dict(supplies[0], stack=2.0), *supplies[1:]], [dict(supplies[0], stack=1), *supplies[1:]]):
            bad = dict(report, GreenwoodGardens=[dict(left, BrewingSupplies=contents)])
            with self.assertRaisesRegex(ValueError, "Invalid Greenwood brewing supplies"):
                runner.validate_generated_world(bad, 2)
            with self.assertRaisesRegex(ValueError, "Invalid Greenwood brewing supplies"):
                runner.validate_reload(stocked, bad, 2)
        pair = dict(report, GreenwoodGardens=[left, right])
        runner.validate_generated_world(pair, 2, require_walkable=gate)
        runner.validate_reload(pair, dict(pair), 2, require_walkable=gate)
        cliff = dict(pair, GreenwoodGardens=[left, dict(right, RightShelterWalkable=False)])
        runner.validate_generated_world(cliff, 2, require_greenwood_approach=True)
        with self.assertRaisesRegex(ValueError, "No supported route.*2600, 473"):
            runner.validate_generated_world(cliff, 2, require_walkable=gate)
        with self.assertRaisesRegex(ValueError, "No supported route.*2600, 473"):
            runner.validate_reload(pair, cliff, 2, require_walkable=gate)
        for invalid in (dict(garden, LeftShelterWalkable=True), dict(left, RightShelterWalkable=0),
                        dict(left, RightShelterWalkable=True)):
            with self.assertRaisesRegex(AssertionError, "garden"):
                runner.validate_generated_world(dict(report, GreenwoodGardens=[invalid]), 2)
        report["GreenwoodGardens"] = [garden]
        with self.assertRaisesRegex(ValueError, "No supported route"):
            runner.validate_generated_world(report, 2, require_walkable=gate)
        self.assertEqual(runner.validate_generated_world(report, 2, require_greenwood_approach=True)["GreenwoodGardens"], 1)
        runner.validate_reload(report, dict(report), 2, require_greenwood_approach=True)
        blocked = dict(garden, LeftApproachOpen=False, LeftSweepClear=False)
        with self.assertRaisesRegex(ValueError, "Required Greenwood garden entrance"):
            runner.validate_reload(report, dict(report, GreenwoodGardens=[blocked]), 2, require_greenwood_approach=True)
        without_sweeps = {key: value for key, value in garden.items() if not key.endswith("SweepClear")}
        with self.assertRaisesRegex(ValueError, "Required Greenwood garden entrance"):
            runner.validate_generated_world(dict(report, GreenwoodGardens=[without_sweeps]), 2, require_greenwood_approach=True)
        right_open = dict(blocked, RightApproachOpen=True, RightSweepClear=True)
        self.assertEqual(runner.validate_generated_world(
            dict(report, GreenwoodGardens=[right_open]), 2, require_greenwood_approach=True)["GreenwoodGardens"], 1)
        with self.assertRaises(AssertionError):
            runner.validate_reload(report, dict(report, GreenwoodGardens=[dict(garden, Dry=False)]), 2)
        with self.assertRaisesRegex(AssertionError, "Clear sweep through a blocked approach"):
            runner.validate_generated_world(dict(report, GreenwoodGardens=[dict(garden, LeftApproachOpen=False)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: GreenwoodGardens"):
            runner.validate_reload(report, dict(report, GreenwoodGardens=[]), 2)

    def test_disabled_world_checks_effective_config_and_absence_of_mod_content(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=4200, Height=1200, Surface=250, WorldGenerationEnabled=False, ModTiles=0, ModWalls=0,
                      ChestsWithSpiritStones=0, ChestSpiritStoneTotal=0, GoldChestSupplies=[], Objects=[
                          dict(Name=name, Height=height, Origins=0, Complete=0, Supported=0, Cells=0)
                          for name, (height, _) in world.EXPECTED.items()
                      ])
        self.assertEqual(runner.validate_generated_world(report, 1, empty_world_generation_setting=False),
                         dict.fromkeys(world.STRUCTURES, 0))
        runner.validate_reload(report, dict(report), 1, empty_world_generation_setting=False)
        for field, value in (("WorldGenerationEnabled", True), ("ModTiles", 1), ("ModWalls", 1),
                             ("ChestsWithSpiritStones", 1), ("ChestSpiritStoneTotal", 4)):
            with self.subTest(field=field), self.assertRaises(ValueError):
                runner.validate_reload(report, dict(report, **{field: value}), 1, empty_world_generation_setting=False)
        orphan = dict(report["Objects"][0], Cells=1)
        with self.assertRaisesRegex(AssertionError, "Orphan tiles"):
            runner.validate_generated_world(dict(report, Objects=[orphan, *report["Objects"][1:]]),
                                            1, empty_world_generation_setting=False)
        reenabled = dict(report, WorldGenerationEnabled=True)
        runner.validate_reload(report, reenabled, 1, empty_world_generation_setting=True)
        with self.assertRaisesRegex(ValueError, "expected world generation setting"):
            runner.validate_reload(report, report, 1, empty_world_generation_setting=True)
        with self.assertRaisesRegex(ValueError, "ModTiles"):
            runner.validate_reload(report, dict(reenabled, ModTiles=1), 1, empty_world_generation_setting=True)

    def test_isolated_world_configuration_can_be_reenabled(self):
        with tempfile.TemporaryDirectory() as temporary:
            save = Path(temporary)
            config = save / "ModConfigs" / "XianXia_XianXiaConfig.json"
            for enabled in (False, True):
                runner.set_mod_config(save, EnableWorldGeneration=enabled)
                self.assertEqual(json.loads(config.read_text(encoding="utf-8")),
                                 {"EnableWorldGeneration": enabled})

    def test_gold_chest_budget_counts_stones_across_validated_chests(self):
        for stacks, expected in (([], (0, 0)), ([4], (1, 4)), ([4, 8, 8], (3, 20))):
            with self.subTest(stacks=stacks):
                supplies = [{"Stacks": [stack]} for stack in stacks]
                count, total = expected
                self.assertEqual(runner.describe_gold_chest_budget(supplies),
                                 f"Generated underground gold chests with spirit supplies: {count}. "
                                 f"Total lower-grade spirit stones: {total}.")

    def test_generated_world_checks_dimensions_objects_and_structure_registry(self):
        import verify_saved_world_audit as world
        report = dict.fromkeys(world.STRUCTURES, [])
        report.update(Width=6400, Height=1800, Surface=350.5, ModTiles=400, ModWalls=80,
                      ChestsWithSpiritStones=2, ChestSpiritStoneTotal=8,
                      GoldChestSupplies=[{"X": 60, "Y": 500, "Stacks": [4], "Slots": [1]}], Objects=[
            dict(Name=name, Height=height, Origins=count, Complete=count, Supported=count, Cells=count * height * 2)
            for name, (height, count) in world.EXPECTED.items()
        ])
        self.assertEqual(runner.validate_generated_world(report, 2), dict.fromkeys(world.STRUCTURES, 0))
        self.assertEqual(runner.validate_generated_world(report, 2, require_gold_supplies=True),
                         dict.fromkeys(world.STRUCTURES, 0))
        empty_supplies = dict(report, GoldChestSupplies=[])
        runner.validate_generated_world(empty_supplies, 2)
        with self.assertRaisesRegex(ValueError, "Required underground gold chest supplies"):
            runner.validate_generated_world(empty_supplies, 2, require_gold_supplies=True)
        runner.validate_reload(report, json.loads(json.dumps(report)), 2)
        for flag in runner.SPECIAL_WORLD_FLAGS:
            special_world = dict(report, **{flag: True})
            runner.validate_reload(special_world, dict(special_world), 2)
            for changed_flag in (False, None, 1, "true"):
                with self.subTest(flag=flag, value=changed_flag), self.assertRaisesRegex(ValueError, flag):
                    runner.validate_reload(special_world, dict(special_world, **{flag: changed_flag}), 2)
            with self.assertRaisesRegex(ValueError, flag):
                runner.validate_reload(special_world, report, 2)
        master_report = dict(report, WorldDifficulty=2)
        runner.validate_generated_world(master_report, 2, expected_difficulty=2)
        runner.validate_reload(master_report, dict(master_report), 2, expected_difficulty=2)
        for wrong_difficulty in (0, 1, 3, True, "2", None):
            wrong_report = dict(report, WorldDifficulty=wrong_difficulty)
            with self.subTest(difficulty=wrong_difficulty), self.assertRaisesRegex(RuntimeError, "World difficulty mismatch"):
                runner.validate_generated_world(wrong_report, 2, expected_difficulty=2)
            with self.subTest(reload_difficulty=wrong_difficulty), self.assertRaisesRegex(RuntimeError, "World difficulty mismatch"):
                runner.validate_reload(master_report, wrong_report, 2, expected_difficulty=2)
        with self.assertRaisesRegex(RuntimeError, "World difficulty mismatch"):
            runner.validate_reload(master_report, report, 2, expected_difficulty=2)
        seeded_report = dict(master_report, WorldSeed="05162020")
        runner.validate_generated_world(seeded_report, 2, expected_difficulty=2, expected_seed="05162020")
        runner.validate_reload(seeded_report, dict(seeded_report), 2, expected_seed="05162020")
        for wrong_seed in ("other seed", "5162020", 5162020, None):
            substituted = dict(seeded_report, WorldSeed=wrong_seed)
            with self.subTest(wrong_seed=wrong_seed), self.assertRaisesRegex(RuntimeError, "World seed mismatch"):
                runner.validate_generated_world(substituted, 2, expected_seed="05162020")
            with self.subTest(reload_seed=wrong_seed), self.assertRaisesRegex(RuntimeError, "World seed mismatch"):
                runner.validate_reload(seeded_report, substituted, 2, expected_seed="05162020")
        for field, value in (("Surface", 351), ("ModTiles", 399), ("ModWalls", 81)):
            with self.subTest(field=field), self.assertRaisesRegex(ValueError, f"changed after reload: {field}"):
                runner.validate_reload(report, dict(report, **{field: value}), 2)
        for field in ("ModTiles", "ModWalls"):
            for value in (None, True, -1, 6400 * 1800 + 1):
                with self.subTest(field=field, value=value), self.assertRaisesRegex(ValueError, field):
                    runner.validate_generated_world(dict(report, **{field: value}), 2)
        for bad in ([{"X": 60, "Y": 500, "Stacks": [9], "Slots": [1]}], report["GoldChestSupplies"] * 2,
                    [{"X": x, "Y": 500, "Stacks": [4], "Slots": [1]} for x in range(16)],
                    *([{"X": x, "Y": y, "Stacks": [4], "Slots": [1]}] for x, y in [(-1, 500), (6399, 500), (60, 350), (60, 1600), (True, 500)])):
            with self.assertRaisesRegex(ValueError, "[Gg]old chest supply"):
                runner.validate_generated_world(dict(report, GoldChestSupplies=bad), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: GoldChestSupplies"):
            runner.validate_reload(report, dict(report, GoldChestSupplies=[]), 2)
        chest = report["GoldChestSupplies"][0]
        for slots in ([], [40], [-1], [1, 2], [True]):
            with self.subTest(slots=slots), self.assertRaisesRegex(ValueError, "Invalid gold chest supply"):
                runner.validate_generated_world(dict(report, GoldChestSupplies=[dict(chest, Slots=slots)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: GoldChestSupplies"):
            runner.validate_reload(report, dict(report, GoldChestSupplies=[dict(chest, Slots=[39])]), 2)
        with self.assertRaisesRegex(ValueError, "totals do not account"):
            runner.validate_generated_world(dict(report, ChestSpiritStoneTotal=4), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: ChestSpiritStoneTotal"):
            runner.validate_reload(report, dict(report, ChestSpiritStoneTotal=7), 2)
        with self.assertRaisesRegex(ValueError, "Required structure did not generate: SectRuinPaths"):
            runner.validate_generated_world(report, 2, ("SectRuinPaths",))
        garden = dict(X=220, Y=140, Width=31, Height=13, SoilTiles=124, Crops=6,
                      CropFrames=[0, 0, 18, 18, 36, 36], BedIntact=True, WalkwayClear=True,
                      Dry=True, ShelterIntact=True)
        for inactive_garden in (garden, dict(garden, BiomeActive=False), dict(garden, BiomeActive=1)):
            with self.subTest(garden=inactive_garden), self.assertRaisesRegex(AssertionError, "Greenwood biome inactive"):
                runner.validate_generated_world(dict(report, GreenwoodGardens=[inactive_garden]), 2)
        active_report = dict(report, GreenwoodGardens=[dict(garden, BiomeActive=True)])
        self.assertEqual(runner.validate_generated_world(active_report, 2, ("GreenwoodGardens",))["GreenwoodGardens"], 1)
        runner.validate_reload(active_report, active_report, 2)
        path = dict(X=100, Y=100, Width=12, Height=7, InteriorClear=True, ShellIntact=True,
                    Dry=True, AttachedHall=True, OpenHallEntrance=True, OpenCavityExit=True, PathSweepClear=True)
        hall = dict(X=112, Y=90, Width=41, Height=19, Bricks=278, BlockedInterior=0, SwordTablets=2,
                    EntrancesOpen=True, Dry=True, SupplyChests=[], BiomeActive=True,
                    LeftApproachOpen=True, RightApproachOpen=True, LeftSweepClear=False, RightSweepClear=False)
        positive = dict(report, SectRuinPaths=[path], SectRuinHalls=[hall])
        self.assertEqual(runner.validate_generated_world(positive, 2, ("SectRuinPaths",))["SectRuinPaths"], 1)
        connected = dict(positive, SectRuinPaths=[dict(path, CavityToCenterClear=True)])
        runner.validate_reload(connected, connected, 2)
        def route(clear, walkable):
            return dict(positive, SectRuinPaths=[dict(path, CavityToCenterClear=clear, CavityToCenterWalkable=walkable)])
        runner.validate_reload(route(True, False), route(True, False), 2)
        gate = ("SectRuinPaths",)
        runner.validate_generated_world(route(True, True), 2, require_walkable=gate)
        runner.validate_reload(route(True, True), route(True, True), 2, require_walkable=gate)
        for unsupported in (connected, route(True, False), dict(positive, SectRuinPaths=[])):
            with self.assertRaisesRegex(ValueError, "supported route.*SectRuinPaths"):
                runner.validate_generated_world(unsupported, 2, require_walkable=gate)
        with self.assertRaisesRegex(ValueError, "supported route.*FurnaceWorkshopPaths"):
            runner.validate_generated_world(route(True, True), 2, require_walkable=gate + ("FurnaceWorkshopPaths",))
        with self.assertRaisesRegex(ValueError, "supported route.*SectRuinPaths"):
            runner.validate_reload(route(True, True), route(True, False), 2, require_walkable=gate)
        with self.assertRaisesRegex(AssertionError, "Invalid footing"):
            runner.validate_generated_world(route(True, 1), 2)
        with self.assertRaisesRegex(AssertionError, "Walkable without clearance"):
            runner.validate_generated_world(route(False, True), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload"):
            runner.validate_reload(route(True, True), route(True, False), 2)
        with self.assertRaisesRegex(AssertionError, "Invalid cavity-to-center"):
            runner.validate_generated_world(dict(positive, SectRuinPaths=[dict(path, CavityToCenterClear=1)]), 2)
        with self.assertRaisesRegex(AssertionError, "Blocked connector"):
            runner.validate_generated_world(dict(positive, SectRuinPaths=[dict(path, PathSweepClear=False, CavityToCenterClear=True)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: SectRuinPaths"):
            runner.validate_reload(connected, positive, 2)
        with self.assertRaisesRegex(AssertionError, "Invalid or missing connector sweep"):
            runner.validate_generated_world(dict(positive, SectRuinPaths=[dict(path, PathSweepClear=1)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: SectRuinPaths"):
            runner.validate_reload(positive, dict(positive, SectRuinPaths=[dict(path, PathSweepClear=False)]), 2)
        from verify_saved_world_audit import verify_all_structures
        old_hall = {key: value for key, value in hall.items()
                    if key not in ("LeftApproachOpen", "RightApproachOpen", "LeftSweepClear", "RightSweepClear")}
        old_report = dict(positive, SectRuinHalls=[old_hall])
        self.assertEqual(verify_all_structures(old_report)["SectRuinPaths"], 1)
        with self.assertRaisesRegex(AssertionError, "Invalid or missing entrance approaches"):
            runner.validate_generated_world(old_report, 2)
        with self.assertRaisesRegex(AssertionError, "Invalid or missing entrance approaches"):
            verify_all_structures(dict(positive, SectRuinHalls=[dict(old_hall, LeftApproachOpen=True)]))
        with self.assertRaisesRegex(AssertionError, "obstructed entrance approach"):
            runner.validate_generated_world(dict(positive, SectRuinHalls=[dict(hall, LeftApproachOpen=False)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: SectRuinHalls"):
            runner.validate_reload(positive, dict(positive, SectRuinHalls=[dict(hall, RightApproachOpen=False)]), 2)
        required = ("SectRuinPaths", "GreenwoodGardens")
        with self.assertRaisesRegex(ValueError, "Required structure did not generate: GreenwoodGardens"):
            runner.validate_generated_world(positive, 2, required)
        both = dict(positive, GreenwoodGardens=active_report["GreenwoodGardens"])
        self.assertEqual(runner.validate_generated_world(both, 2, required)["GreenwoodGardens"], 1)
        with self.assertRaisesRegex(AssertionError, "Sect biome inactive"):
            runner.validate_reload(positive, dict(positive, SectRuinHalls=[dict(hall, BiomeActive=False)]), 2)
        with self.assertRaisesRegex(AssertionError, "Overlapping structures"):
            runner.validate_generated_world(dict(positive, SectRuinPaths=[path, dict(path)]), 2)
        with self.assertRaisesRegex(AssertionError, "Multiple access paths"):
            runner.validate_generated_world(dict(positive, SectRuinPaths=[path, dict(path, X=153)]), 2)
        two_halls = dict(positive, SectRuinHalls=[hall, dict(hall, X=312)],
                         SectRuinPaths=[path, dict(path, X=300)])
        self.assertEqual(runner.validate_generated_world(two_halls, 2)["SectRuinPaths"], 2)
        for invalid_halls in ([], [dict(hall, Y=89)], [hall, dict(hall, X=59)]):
            with self.subTest(halls=invalid_halls), self.assertRaisesRegex(AssertionError, "Expected one room"):
                runner.validate_generated_world(dict(positive, SectRuinHalls=invalid_halls), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: SectRuinPaths"):
            runner.validate_reload(positive, dict(positive, SectRuinPaths=[]), 2)
        path["OpenCavityExit"] = False
        with self.assertRaises(AssertionError):
            runner.validate_generated_world(positive, 2, ("SectRuinPaths",))
        workshop = dict(path, Height=6, OpenWorkshopEntrance=True, OpenCavityExit=True)
        room = dict(X=65, Y=92, Width=35, Height=17, SlagTiles=238, ShellIntact=True,
                    FurnaceCells=6, AnvilCells=2, StationsIntact=True, BlockedInterior=0, Dry=True, BiomeActive=True,
                    LeftApproachOpen=True, RightApproachOpen=True, LeftSweepClear=False, RightSweepClear=False)
        with_workshop = dict(report, FurnaceWorkshopPaths=[workshop], FurnaceWorkshops=[room])
        self.assertEqual(runner.validate_generated_world(with_workshop, 2)["FurnaceWorkshopPaths"], 1)
        kit = [dict(Name="IronOre", stack=9), dict(Name="Wood", stack=10), dict(Name="RecallPotion", stack=1)]
        stocked = dict(with_workshop, FurnaceWorkshops=[dict(room, WorkshopSupplies=kit)])
        runner.validate_reload(stocked, stocked, 2)
        for items in (None, [], kit[:2], kit + kit[:1], [dict(kit[0], stack=8), *kit[1:]],
                      [dict(kit[0], Name="IronBar"), *kit[1:]], [*kit[:2], dict(kit[2], stack=True)]):
            invalid = dict(with_workshop, FurnaceWorkshops=[dict(room, WorkshopSupplies=items)])
            with self.assertRaisesRegex(ValueError, "Invalid workshop supplies"):
                runner.validate_generated_world(invalid, 2)
            with self.assertRaisesRegex(ValueError, "Invalid workshop supplies"):
                runner.validate_reload(stocked, invalid, 2)
        with self.assertRaisesRegex(AssertionError, "obstructed entrance approach"):
            runner.validate_generated_world(dict(with_workshop, FurnaceWorkshops=[dict(room, RightApproachOpen=False)]), 2)
        with self.assertRaisesRegex(ValueError, "changed after reload: FurnaceWorkshops"):
            runner.validate_reload(with_workshop, dict(with_workshop, FurnaceWorkshops=[dict(room, LeftApproachOpen=False)]), 2)
        with self.assertRaisesRegex(AssertionError, "Furnace biome inactive"):
            runner.validate_generated_world(dict(with_workshop, FurnaceWorkshops=[dict(room, BiomeActive=1)]), 2)
        with self.assertRaisesRegex(AssertionError, "Multiple access paths"):
            runner.validate_generated_world(dict(with_workshop, FurnaceWorkshopPaths=[workshop, dict(workshop, X=53)]), 2)
        with self.assertRaisesRegex(AssertionError, "Expected one room"):
            runner.validate_generated_world(dict(with_workshop, FurnaceWorkshops=[dict(room, X=64)]), 2)
        workshop["OpenWorkshopEntrance"] = False
        with self.assertRaises(AssertionError):
            runner.validate_generated_world(with_workshop, 2)
        path["OpenCavityExit"] = True
        path["OpenHallEntrance"] = False
        with self.assertRaises(AssertionError):
            runner.validate_generated_world(positive, 2, ("SectRuinPaths",))
        reordered = dict(report, Objects=list(reversed(report["Objects"])))
        # A report from the same scanner should preserve its stable object ordering.
        with self.assertRaisesRegex(ValueError, "changed after reload: Objects"):
            runner.validate_reload(report, reordered, 2)
        with self.assertRaisesRegex(ValueError, "unexpected dimensions"):
            runner.validate_generated_world(report, 1)
        report["Objects"][0]["Cells"] -= 1
        with self.assertRaisesRegex(AssertionError, "Orphan tiles"):
            runner.validate_generated_world(report, 2)
        report["Objects"][0]["Cells"] += 1
        report["Objects"][0]["Supported"] -= 1
        with self.assertRaisesRegex(AssertionError, "Missing/invalid support"):
            runner.validate_generated_world(report, 2)
        report["Objects"][0]["Supported"] += 1
        del report[next(iter(world.STRUCTURES))]
        with self.assertRaisesRegex(AssertionError, "registry"):
            runner.validate_generated_world(report, 2)

    def test_garden_archive_requires_exact_loot_state_and_distinct_coordinates(self):
        def validate(mode, *rows):
            return runner.validate_garden_archive({"checks": ["garden archive inventory " + row for row in rows]}, mode)

        saved = validate("save", "8,9 stocked", "10,5 stocked")
        self.assertEqual(saved, [(8, 9), (10, 5)])
        self.assertEqual(validate("verify", "8,9 empty", "10,5 stocked"), saved)
        for rows in ((), ("8,9 stocked",), ("8,9 empty", "10,5 empty"),
                     ("8,9 empty", "8,9 stocked"), ("10,5 empty", "8,9 stocked"), ("bad",)):
            with self.subTest(rows=rows), self.assertRaises(RuntimeError):
                validate("verify", *rows)
        with self.assertRaises(RuntimeError):
            validate("save", "8,9 empty")

    def test_generated_sizes_reach_server_config(self):
        for size in (1, 2, 3):
            with self.subTest(size=size):
                self.assertEqual(runner.generation_settings(size, "seed"),
                                 [f"autocreate={size}", "seed=seed", "worldname=SummonProbe", "difficulty=0"])

    def test_world_size_requires_generation_and_rejects_unknown_size(self):
        script = str(Path(__file__).parents[1] / "verify_registered_summons.py")
        base = [sys.executable, script, "--dotnet", "unused", "--tml", "unused", "--package", "unused.tmod"]
        for options, option_name in (
                (["--generate-world", "--scope", "workshop-crafting"], "workshop-crafting"),
                (["--world", "unused.wld", "--garden-archive", "save"], "--garden-archive"),
                (["--generate-world", "--scope", "garden-harvest", "--garden-archive", "verify"], "--garden-archive"),
                (["--world", "unused.wld", "--world-size", "3"], "--world-size"),
                (["--generate-world", "--world-size", "4"], "--world-size"),
                (["--world", "unused.wld", "--require-structure", "SectRuinPaths"], "--require-structure"),
                (["--world", "unused.wld", "--require-walkable", "SectRuinPaths"], "--require-walkable"),
                (["--generate-world", "--disable-mod-worldgen", "--require-walkable", "FurnaceWorkshopPaths"], "--disable-mod-worldgen"),
                (["--world", "unused.wld", "--require-gold-supplies"], "--require-gold-supplies")):
            with self.subTest(options=options):
                result = subprocess.run(base + options, capture_output=True, text=True)
                self.assertEqual(result.returncode, 2)
                self.assertIn(option_name, result.stderr)

    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)
        self.report = self.root / "report.json"
        self.output = self.root / "server.log"
        self.valid = {"schema": 1, "scope": "full", "passed": True, "checks": ["actual assertion"],
                      "limitations": "fixture only", "calamityVersion": None,
                      "bossChecklistVersion": None, "bossChecklistRegistrations": 0}

    def test_garden_player_pair_must_match_the_brewing_run(self):
        world = self.root / "LootedGarden.wld"
        manifest = world.with_suffix(".gardens.json")
        manifest.write_text("[[12, 34]]", encoding="utf-8")
        self.assertEqual(runner.load_garden_manifest(world), ([[12, 34]], {}))
        world.with_suffix(".plr").write_bytes(b"player")
        companion = world.with_suffix(".tplr")
        for empty in (False, True):
            if empty:
                companion.touch()
            with self.assertRaisesRegex(RuntimeError, "Missing garden character"):
                runner.garden_player_hashes(world)
        companion.write_bytes(b"mod data")
        hashes = runner.garden_player_hashes(world)
        manifest.write_text(json.dumps({"positions": [[12, 34]], "player": hashes}), encoding="utf-8")
        self.assertEqual(runner.load_garden_manifest(world), ([[12, 34]], hashes))
        for suffix in (".plr", ".tplr"):
            path = world.with_suffix(suffix)
            original = path.read_bytes()
            path.write_bytes(b"other run")
            with self.assertRaisesRegex(RuntimeError, "do not match"):
                runner.load_garden_manifest(world)
            path.write_bytes(original)

    def test_generated_run_waits_for_both_reports(self):
        self.report.write_text(json.dumps(self.valid), encoding="utf-8")
        generated = self.root / "generated-world-audit.json"
        process = Mock()
        process.poll.return_value = None
        with patch.object(runner.time, "sleep", side_effect=lambda _: generated.write_text("{}")) as sleep:
            result = runner.wait_for_report(process, self.report, self.output, 5, world_report=generated)
        self.assertEqual(result, self.valid)
        sleep.assert_called_once()

    def test_generated_run_waits_for_both_nonempty_save_files(self):
        self.report.write_text(json.dumps(self.valid), encoding="utf-8")
        world, companion = (self.root / name for name in ("probe.wld", "probe.twld"))
        world.write_bytes(b"world")
        companion.touch()
        process = Mock()
        process.poll.return_value = None
        with patch.object(runner.time, "sleep", side_effect=lambda _: companion.write_bytes(b"modded")) as sleep:
            self.assertEqual(runner.wait_for_report(process, self.report, self.output, 5,
                                                    required_saves=(world, companion)), self.valid)
        sleep.assert_called_once()

    def test_world_selection_is_required_and_exclusive(self):
        script = str(Path(__file__).parents[1] / "verify_registered_summons.py")
        base = [sys.executable, script, "--dotnet", "unused", "--tml", "unused", "--package", "unused.tmod"]
        for options in ([], ["--world", "unused.wld", "--generate-world"]):
            result = subprocess.run(base + options, capture_output=True, text=True)
            self.assertEqual(result.returncode, 2)
            self.assertIn("--generate-world", result.stderr)
            self.assertNotIn("Traceback", result.stderr)

    def test_scope_must_match_explicit_request(self):
        for scope in ("full", "calamity-recipes"):
            runner.validate_scope({**self.valid, "scope": scope}, scope)
            for wrong in (None, "unknown", "calamity-recipes" if scope == "full" else "full"):
                with self.assertRaisesRegex(RuntimeError, "scope mismatch"):
                    runner.validate_scope({**self.valid, "scope": wrong}, scope)

    def test_fishing_scope_requires_both_native_audit_completions(self):
        report = {**self.valid, "scope": "fishing"}
        catch = "native fishing crate audit restores player rewards randomness and world progression"
        inventory = "native crate inventory audit restores player cursor click and recipe state"
        for checks in ([], [catch], [inventory]):
            with self.subTest(checks=checks), self.assertRaisesRegex(RuntimeError, "missing crate catch or inventory"):
                runner.validate_scope({**report, "checks": checks}, "fishing")
        landings = [
            f"native landed {family}FishingCrate in {liquid} opens once for its two intended rewards"
            for family in ("SpiritVein", "Greenwood", "Furnace", "StarAbyss", "Thunder", "Sect", "Heaven", "Moonbone")
            for liquid in ("water", "honey")
            if (family, liquid) != ("SpiritVein", "honey")
        ]
        sales = [
            f"native fishing economy {family}FishingCrate {profile} sealed=80 opened=400 range=300-500"
            for family in ("SpiritVein", "Greenwood", "Furnace", "StarAbyss", "Thunder", "Sect", "Heaven", "Moonbone")
            for profile in ("neutral", "happy", "discount", "unhappy")
        ]
        samples = [
            f"native pond sample {family}FishingCrate honey={honey} checks=4096 calls=3800 "
            f"honeyFlags={1800 if honey else 0} eligible=48 converted=24 unexpected=0"
            for family in ("SpiritVein", "Greenwood", "Furnace", "StarAbyss", "Thunder", "Sect", "Heaven", "Moonbone")
            for honey in (False, True)
        ]
        for hive in (False, True):
            with self.subTest(hive=hive):
                complete = ([catch, inventory] + sales + [check for check in samples if hive or "honey=False" in check]
                            + [check for check in landings if hive or " in water " in check])
                if hive:
                    with self.assertRaisesRegex(RuntimeError, "lacks the fished honey incense ingredients"):
                        runner.validate_scope({**report, "specialWorldFlags": {"NotTheBeesWorld": True}, "checks": complete}, "fishing")
                    complete.insert(2, "native honey angler funds the entire incense from landed crates")
                scoped = {**report, "specialWorldFlags": {"NotTheBeesWorld": hive}}
                summary = runner.validate_scope({**scoped, "checks": complete}, "fishing")
                self.assertEqual(len(summary), 24 if hive else 16)
                self.assertEqual(summary[0], "SpiritVein resale: sealed 80, opened 400, range 300-500 copper")
                self.assertEqual(summary[1], "SpiritVein water: 24/48 eligible rolls replaced (50.0%); 4096 engine checks")
                self.assertEqual(any(" honey:" in row for row in summary), hive)
                with self.assertRaisesRegex(RuntimeError, "lacks one sale result for SpiritVein crate at neutral prices"):
                    runner.validate_scope({**scoped, "checks": [check for check in complete if check != sales[0]]}, "fishing")
                for bad, error in (("opened=unknown", "Invalid"), ("opened=299", "Inconsistent"), ("opened=501", "Inconsistent")):
                    changed = [check.replace("opened=400", bad) if check == sales[0] else check for check in complete]
                    with self.assertRaisesRegex(RuntimeError, error + " fishing sale result"):
                        runner.validate_scope({**scoped, "checks": changed}, "fishing")
                for checks in (complete[:-1], complete + [complete[-1]]):
                    with self.assertRaisesRegex(RuntimeError, "lacks one landed and opened Moonbone crate"):
                        runner.validate_scope({**scoped, "checks": checks}, "fishing")
        with self.assertRaisesRegex(RuntimeError, "missing the world honey flag"):
            runner.validate_scope({**report, "checks": [catch, inventory] + landings}, "fishing")

    def test_fishing_pond_requires_unique_consistent_sample_with_both_outcomes(self):
        valid = ("native pond sample SpiritVeinFishingCrate honey=False checks=32768 calls=18085 "
                 "honeyFlags=0 eligible=68 converted=33 unexpected=0")
        runner.validate_fishing_sample([valid], "SpiritVein", "water")
        for checks in ([], [valid, valid], [valid.replace("converted=33", "converted=x")]):
            with self.assertRaisesRegex(RuntimeError, "lacks one pond sample"):
                runner.validate_fishing_sample(checks, "SpiritVein", "water")
        for old, new in (("converted=33", "converted=4"), ("converted=33", "converted=60"),
                         ("eligible=68 converted=33", "eligible=20 converted=10"),
                         ("unexpected=0", "unexpected=1"), ("honeyFlags=0", "honeyFlags=2"),
                         ("calls=18085", "calls=32769")):
            with self.subTest(change=new), self.assertRaisesRegex(RuntimeError, "outside expected bounds"):
                runner.validate_fishing_sample([valid.replace(old, new)], "SpiritVein", "water")

    def test_town_world_requires_resident_and_paired_world(self):
        script = str(Path(__file__).parents[1] / "verify_registered_summons.py")
        base = [sys.executable, script, "--dotnet", "unused", "--tml", "unused", "--package", "unused.tmod"]
        for options in (
            ["--world", "unused.wld", "--scope", "town-world"],
            ["--vanilla-world", "unused.wld", "--scope", "town-world", "--expect-resident", "HerbSectApprentice"],
            ["--world", "unused.wld", "--expect-resident", "HerbSectApprentice"],
        ):
            with self.subTest(options=options):
                result = subprocess.run(base + options, capture_output=True, text=True)
                self.assertEqual(result.returncode, 2)
                self.assertIn("town-world requires --world and --expect-resident", result.stderr)

    def test_all_town_archives_need_both_nonempty_files(self):
        for name in runner.TOWN_RESIDENTS:
            (self.root / f"{name}.wld").write_bytes(b"world")
            (self.root / f"{name}.twld").write_bytes(b"mod world")
        runner.validate_world_archive_pairs(self.root, runner.TOWN_RESIDENTS)
        (self.root / "ArchiveScrollSpirit.twld").write_bytes(b"")
        with self.assertRaisesRegex(RuntimeError, "Missing world archive pair for ArchiveScrollSpirit"):
            runner.validate_world_archive_pairs(self.root, runner.TOWN_RESIDENTS)

    def test_tide_world_requires_a_paired_world_and_full_scope_to_export(self):
        script = str(Path(__file__).parents[1] / "verify_registered_summons.py")
        base = [sys.executable, script, "--dotnet", "unused", "--tml", "unused", "--package", "unused.tmod"]
        for options, message in (
            (["--vanilla-world", "unused.wld", "--scope", "tide-world"], "--scope tide-world requires --world"),
            (["--world", "unused.wld", "--scope", "tide-world", "--save-tide-archive"],
             "--save-tide-archive requires --scope full and --vanilla-world"),
            (["--world", "unused.wld", "--expect-tide-pending"],
             "--expect-tide-pending requires --scope tide-world"),
            (["--world", "unused.wld", "--expect-tide-settled"],
             "--expect-tide-settled requires --scope tide-world"),
            (["--world", "unused.wld", "--scope", "tide-world", "--expect-tide-pending", "--expect-tide-settled"],
             "not allowed with argument"),
        ):
            with self.subTest(options=options):
                result = subprocess.run(base + options, capture_output=True, text=True)
                self.assertEqual(result.returncode, 2)
                self.assertIn(message, result.stderr)

    def test_all_scopes_validate_the_loaded_calamity_environment(self):
        for scope in ("full", "class-paths", "calamity-recipes"):
            report = {**self.valid, "scope": scope}
            runner.validate_scope(report, scope)
            runner.validate_scope({**report, "calamityVersion": "2.2.4"}, scope, expect_calamity=True)
            missing = {key: value for key, value in report.items() if key != "calamityVersion"}
            for result, expect_calamity in (
                (missing, False),
                (report, True),
                ({**report, "calamityVersion": " "}, True),
                ({**report, "calamityVersion": 224}, True),
                ({**report, "calamityVersion": "2.2.4"}, False),
            ):
                with self.subTest(scope=scope, result=result, expect_calamity=expect_calamity):
                    with self.assertRaisesRegex(RuntimeError, "environment mismatch"):
                        runner.validate_scope(result, scope, expect_calamity=expect_calamity)

    def test_boss_checklist_requires_presence_and_all_registrations(self):
        for scope in ("full", "class-paths", "calamity-recipes"):
            report = {**self.valid, "scope": scope}
            loaded = {**report, "bossChecklistVersion": "2.2.4", "bossChecklistRegistrations": 12}
            runner.validate_scope(report, scope)
            runner.validate_scope(loaded, scope, expect_boss_checklist=True)
            for candidate, expected in (
                (report, True),
                (loaded, False),
                ({**loaded, "bossChecklistRegistrations": 11}, True),
                ({**loaded, "bossChecklistVersion": ""}, True),
                ({**report, "bossChecklistRegistrations": False}, False),
                ({key: value for key, value in report.items() if key != "bossChecklistVersion"}, False),
            ):
                with self.subTest(scope=scope, candidate=candidate, expected=expected):
                    with self.assertRaisesRegex(RuntimeError, "Boss Checklist environment mismatch"):
                        runner.validate_scope(candidate, scope, expect_boss_checklist=expected)

    def test_disabled_hooks_require_loaded_checklist_without_registrations(self):
        for scope in ("full", "class-paths", "calamity-recipes"):
            report = {**self.valid, "scope": scope}
            loaded = {**report, "bossChecklistVersion": "2.2.4"}
            runner.validate_scope(loaded, scope, expect_boss_checklist=True, soft_hooks_enabled=False)
            for candidate in (report, {**loaded, "bossChecklistRegistrations": 12}):
                with self.assertRaisesRegex(RuntimeError, "Boss Checklist environment mismatch"):
                    runner.validate_scope(candidate, scope, expect_boss_checklist=True, soft_hooks_enabled=False)

    def test_config_update_preserves_soft_hooks_on_world_generation_reload(self):
        with tempfile.TemporaryDirectory() as directory:
            save = Path(directory)
            runner.set_mod_config(save, EnableWorldGeneration=False)
            runner.set_mod_config(save, EnableSoftCompatibilityHooks=False)
            runner.set_mod_config(save, EnableWorldGeneration=True)
            config = save / "ModConfigs" / "XianXia_XianXiaConfig.json"
            self.assertEqual(json.loads(config.read_text(encoding="utf-8")),
                             {"EnableWorldGeneration": True, "EnableSoftCompatibilityHooks": False})

    def test_difficulty_settings_and_evidence(self):
        for difficulty in (0, 1, 2, 3):
            with self.subTest(difficulty=difficulty):
                self.assertIn(f"difficulty={difficulty}", runner.generation_settings(1, "seed", difficulty))
                runner.validate_world_difficulty({"worldDifficulty": difficulty}, difficulty)
                for mismatch in ({}, {"worldDifficulty": str(difficulty)}, {"worldDifficulty": False},
                                 {"worldDifficulty": (difficulty + 1) % 4}):
                    with self.assertRaisesRegex(RuntimeError, "World difficulty mismatch"):
                        runner.validate_world_difficulty(mismatch, difficulty)

    def test_language_must_match_requested_server_culture(self):
        for requested, other in (("en-US", "zh-Hans"), ("zh-Hans", "en-US")):
            runner.validate_language({"language": requested}, requested)
            for report in ({}, {"language": other}, {"language": "zh-CN"}, {"language": 7}):
                with self.subTest(requested=requested, report=report):
                    with self.assertRaisesRegex(RuntimeError, "Audit language mismatch"):
                        runner.validate_language(report, requested)

    def write(self, result):
        self.report.write_text(json.dumps(result), encoding="utf-8")

    def worker(self, text, report=None):
        # Readiness is established by the real subprocess writing its own output file.
        script = "import pathlib,sys,time; pathlib.Path(sys.argv[1]).write_text(sys.argv[2]); "
        if report is not None:
            script += "pathlib.Path(sys.argv[3]).write_text(sys.argv[4]); "
        script += "time.sleep(60)"
        process = subprocess.Popen([sys.executable, "-c", script, str(self.output), text, str(self.report), json.dumps(report)])
        def stop():
            if process.poll() is None:
                process.kill()
            process.wait(timeout=5)
        self.addCleanup(stop)
        return process

    def test_live_fatal_server_fails_before_timeout(self):
        process = self.worker("Loading world data: 100%\nLoad failed!  No backup found.\n")
        with self.assertRaisesRegex(RuntimeError, "Server failed"):
            runner.wait_for_report(process, self.report, self.output, 5)
        self.assertIsNone(process.poll())  # Caller still owns cleanup of this confirmed live handle.

    def test_live_success_returns_without_stopping_server(self):
        process = self.worker("World loaded", self.valid)
        self.assertEqual(runner.wait_for_report(process, self.report, self.output, 5), self.valid)
        self.assertIsNone(process.poll())

    def test_fatal_log_cannot_be_hidden_by_pass_report(self):
        self.write(self.valid); self.output.write_text("Main engine crash", encoding="utf-8")
        with self.assertRaisesRegex(RuntimeError, "Server failed"):
            runner.wait_for_report(Mock(poll=lambda: None), self.report, self.output, 5)

    def test_exit_with_partial_report_fails_without_waiting(self):
        self.report.write_text('{"schema":', encoding="utf-8")
        with patch.object(runner.time, "sleep") as sleep, self.assertRaisesRegex(RuntimeError, "exited with code 7"):
            runner.wait_for_report(Mock(poll=lambda: 7), self.report, self.output, 5)
        sleep.assert_not_called()

    def test_live_partial_report_can_finish(self):
        self.report.write_text('{"schema":', encoding="utf-8")
        with patch.object(runner.time, "sleep", side_effect=lambda _: self.write(self.valid)):
            self.assertEqual(runner.wait_for_report(Mock(poll=lambda: None), self.report, self.output, 5), self.valid)

    def test_main_kills_its_fatal_disposable_server(self):
        engine = self.root / "engine"; engine.mkdir()
        (engine / "tModLoader.dll").write_text("import time\nprint('Main engine crash', flush=True)\ntime.sleep(60)\n", encoding="utf-8")
        world = self.root / "source.wld"; world.write_bytes(b"original world")
        companion = world.with_suffix(".twld"); companion.write_bytes(b"original mod world")
        package = self.root / "mod.tmod"; package.write_bytes(b"test package")
        dependency = self.root / "optional.tmod"; dependency.write_bytes(b"optional package")
        real_popen = subprocess.Popen; children = []
        def launch(*args, **kwargs):
            self.assertEqual(kwargs["env"]["XIANXIA_AUDIT_SCOPE"], "calamity-recipes")
            process = real_popen(*args, **kwargs); children.append(process)
            return process
        args = ["verify", "--dotnet", sys.executable, "--tml", str(engine), "--package", str(package), "--world", str(world), "--timeout", "5"]
        args += ["--extra-mod", "Helper=" + str(dependency), "--scope", "calamity-recipes"]
        with patch.object(sys, "argv", args), patch.object(runner, "__file__", str(self.root / "Tools" / "verify.py")), patch.object(runner.subprocess, "Popen", side_effect=launch), patch("builtins.print"):
            with self.assertRaisesRegex(RuntimeError, "Server failed"):
                runner.main()
        self.assertEqual(len(children), 1)
        self.assertIsNotNone(children[0].poll())
        self.assertEqual(world.read_bytes(), b"original world")
        self.assertEqual(companion.read_bytes(), b"original mod world")
        mods = next((self.root / ".tml-test").glob("summons-*/save/Mods"))
        self.assertEqual(json.loads((mods / "enabled.json").read_text()), ["XianXia", "Helper"])
        self.assertEqual((mods / "Helper.tmod").read_bytes(), b"optional package")
        self.assertEqual(dependency.read_bytes(), b"optional package")

    def test_standalone_vanilla_world_is_loaded_only_from_a_copy(self):
        engine = self.root / "engine"
        engine.mkdir()
        world = self.root / "source.wld"
        world.write_bytes(b"standalone world")
        companion = world.with_suffix(".twld")
        package = self.root / "mod.tmod"
        package.write_bytes(b"test package")
        args = ["verify", "--dotnet", sys.executable, "--tml", str(engine), "--package", str(package)]
        def launch(command, **kwargs):
            config = Path(command[command.index("-config") + 1]).read_text()
            save = Path(command[command.index("-tmlsavedirectory") + 1])
            copied = save / "Worlds" / "SummonProbe.wld"
            self.assertNotIn("autocreate=", config)
            self.assertIn("language=zh-Hans", config.splitlines())
            self.assertEqual(copied.read_bytes(), world.read_bytes())
            self.assertFalse(copied.with_suffix(".twld").exists())
            copied.with_suffix(".twld").write_bytes(b"isolated companion")
            audit = save / "XianXia"
            audit.mkdir()
            (audit / "summon-audit.json").write_text(json.dumps({**self.valid, "language": "zh-Hans"}), encoding="utf-8")
            return Mock(poll=lambda: 0)
        with (
            patch.object(runner, "__file__", str(self.root / "Tools" / "verify.py")),
            patch.object(runner.subprocess, "Popen", side_effect=launch) as popen,
            patch("builtins.print"),
        ):
            with patch.object(sys, "argv", args + ["--vanilla-world", str(world), "--language", "zh-Hans"]):
                runner.main()
                self.assertEqual(world.read_bytes(), b"standalone world")
                self.assertFalse(companion.exists())
                companion.write_bytes(b"existing mod data")
                with patch("sys.stderr"), self.assertRaises(SystemExit):
                    runner.main()
            companion.unlink()
            with patch.object(sys, "argv", args + ["--world", str(world)]), patch("sys.stderr"), self.assertRaises(SystemExit):
                runner.main()
            popen.assert_called_once()

    def test_route_archives_accept_a_modded_world_without_touching_its_pair(self):
        engine = self.root / "engine"
        engine.mkdir()
        world = self.root / "source.wld"
        companion = world.with_suffix(".twld")
        world.write_bytes(b"world")
        companion.write_bytes(b"mod world")
        package = self.root / "mod.tmod"
        package.write_bytes(b"package")
        args = ["verify", "--dotnet", sys.executable, "--tml", str(engine), "--package", str(package),
                "--world", str(world), "--save-route-archives"]

        def launch(command, **kwargs):
            self.assertEqual(kwargs["env"]["XIANXIA_AUDIT_ROUTE_ARCHIVES"], "1")
            save = Path(command[command.index("-tmlsavedirectory") + 1])
            copy = save / "Worlds" / "SummonProbe.wld"
            self.assertEqual(copy.read_bytes(), b"world")
            self.assertEqual(copy.with_suffix(".twld").read_bytes(), b"mod world")
            archives = save / "XianXia" / "RouteWorlds"
            archives.mkdir(parents=True)
            for route in runner.ENDGAME_ROUTES:
                for suffix in (".wld", ".twld"):
                    (archives / (route + suffix)).write_bytes(b"archive")
            (archives.parent / "summon-audit.json").write_text(
                json.dumps({**self.valid, "language": "en-US"}), encoding="utf-8"
            )
            return Mock(poll=lambda: 0)

        with (
            patch.object(sys, "argv", args),
            patch.object(runner, "__file__", str(self.root / "Tools" / "verify.py")),
            patch.object(runner.subprocess, "Popen", side_effect=launch) as popen,
            patch("builtins.print"),
        ):
            runner.main()
            popen.assert_called_once()
        self.assertEqual(world.read_bytes(), b"world")
        self.assertEqual(companion.read_bytes(), b"mod world")

    def test_extra_mod_validation(self):
        package = self.root / "optional.tmod"; package.write_bytes(b"optional")
        self.assertEqual(runner.extra_mods(["CalamityMod=" + str(package)]), {"CalamityMod": package.resolve()})
        for name in ("../escape", "XianXia", "CON", "lpt1", "bad/name", ""):
            with self.subTest(name=name), self.assertRaises(ValueError):
                runner.extra_mods([name + "=" + str(package)])
        with self.assertRaises(ValueError):
            runner.extra_mods(["Helper=" + str(package), "helper=" + str(package)])
        with self.assertRaises(ValueError):
            runner.extra_mods([str(package)])
        wrong = self.root / "wrong.txt"; wrong.write_text("test")
        with self.assertRaises(ValueError):
            runner.extra_mods(["Helper=" + str(wrong)])

    def test_partial_utf8_report_can_finish(self):
        self.report.write_bytes(b'{"checks":["' + bytes([0xe4]))
        with patch.object(runner.time, "sleep", side_effect=lambda _: self.write(self.valid)):
            self.assertEqual(runner.wait_for_report(Mock(poll=lambda: None), self.report, self.output, 5), self.valid)

    def test_live_timeout_is_distinct_from_process_exit(self):
        with patch.object(runner.time, "monotonic", side_effect=[10, 15]), self.assertRaisesRegex(RuntimeError, "Timed out.*no report"):
            runner.wait_for_report(Mock(poll=lambda: None), self.report, self.output, 5)

    def test_invalid_evidence_is_not_a_pass(self):
        for change in ({"schema": True}, {"passed": 1}, {"checks": []}, {"checks": [3]}, {"limitations": ""}):
            with self.subTest(change=change), self.assertRaises(RuntimeError):
                runner.validate_report(self.valid | change, self.report)

    def test_log_read_is_bounded_and_ordinary_error_text_is_not_fatal(self):
        self.output.write_text("x" * 70000 + "recoverable error example", encoding="utf-8")
        self.assertLessEqual(len(runner.log_tail(self.output)), 65536)
        self.write(self.valid)
        self.assertEqual(runner.wait_for_report(Mock(poll=lambda: None), self.report, self.output, 5), self.valid)


if __name__ == "__main__":
    unittest.main()
