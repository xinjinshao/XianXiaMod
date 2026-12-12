"""Verify generated player-facing summon realms against manual cultures and real item rules."""
import json
from pathlib import Path
import re
import sys
import tempfile
import unittest
from unittest.mock import patch
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import generate_tmod_content as generator

ROOT = generator.ROOT

class SummonTextTests(unittest.TestCase):
    def test_generated_npc_names_do_not_compete_with_base_defaults(self):
        localization = ROOT / "Localization"
        for culture in ("en-US", "zh-Hans"):
            generated = (localization / "generated" / f"{culture}.hjson").read_text(encoding="utf-8")
            base = (localization / f"{culture}.hjson").read_text(encoding="utf-8")
            npc_block = re.search(r"(?ms)^\t{2}NPCs: \{\n(.*?)^\t{2}\}", generated)
            self.assertIsNotNone(npc_block)
            names = re.findall(r'(?m)^\t{3}(\w+): \{\n\t{4}DisplayName: "[^"]+"', npc_block[1])
            self.assertEqual(len(set(names)), 30)
            for npc in names:
                with self.subTest(culture=culture, npc=npc):
                    self.assertNotRegex(base, rf"(?m)^\t{{3}}(?:{npc}\.DisplayName:|{npc}: \{{\n\s*DisplayName:)")
            for npc in ("SpiritVeinWyrm", "WanderingSpiritSlime", "TalismanBat"):
                self.assertRegex(base, rf"(?m)^\t{{3}}{npc}\.DisplayName: \S")

    def test_trial_feedback_names_match_boss_display_names(self):
        localization = ROOT / "Localization"
        for culture in ("en-US", "zh-Hans"):
            rules = (localization / "cultivation-rules" / f"{culture}.hjson").read_text(encoding="utf-8")
            block = re.search(r"(?s)TrialNames: \{(.*?)\}", rules)
            self.assertIsNotNone(block)
            names = dict(re.findall(r'(\w+): "([^"]+)"', block[1]))
            self.assertEqual(set(names), {*generator.BOSS_STAGE_REQUIREMENTS, "spirit_vein_wyrm"})
            generated = (localization / "generated" / f"{culture}.hjson").read_text(encoding="utf-8")
            base = (localization / f"{culture}.hjson").read_text(encoding="utf-8")
            bags = json.loads((localization / "boss-bags" / f"{culture}.hjson").read_text(encoding="utf-8"))["Mods"]["XianXia"]["Items"]
            monuments = json.loads((localization / "master-monuments" / f"{culture}.hjson").read_text(encoding="utf-8"))["Mods"]["XianXia"]
            bag_suffix, monument_suffix = ("宝藏袋", "大师纪念碑") if culture == "zh-Hans" else (" Treasure Bag", " Master Monument")
            for boss_id, name in names.items():
                with self.subTest(culture=culture, boss=boss_id):
                    boss = generator.pascal(boss_id)
                    if boss_id == "spirit_vein_wyrm":
                        self.assertIn(f"SpiritVeinWyrm.DisplayName: {name}\n", base)
                    else:
                        self.assertIn(f'{boss}: {{\n\t\t\t\tDisplayName: "{name}"', generated)
                    self.assertEqual(bags[f"{boss}Bag"]["DisplayName"], name + bag_suffix)
                    self.assertEqual(monuments["Items"][f"{boss}Monument"]["DisplayName"], name + monument_suffix)
                    self.assertEqual(monuments["Tiles"][f"{boss}MonumentTile"]["MapEntry"], name + monument_suffix)
        checklist = json.loads((localization / "boss-checklist" / "zh-Hans.hjson").read_text(encoding="utf-8"))
        core = checklist["Mods"]["XianXia"]["BossChecklistIntegration"]["OldHeavenDaoCore"]["SpawnInfo"]
        self.assertIn("{$Mods.XianXia.NPCs.MoonboneImmortal.DisplayName}", core)
        self.assertNotIn("月骸仙人", core)
        refinement = (localization / "refinement" / "zh-Hans.hjson").read_text(encoding="utf-8")
        self.assertIn("月骨仙君", refinement)
        self.assertNotIn("月骸仙人", refinement)

    def test_generated_summon_names_and_tooltips_have_one_owner(self):
        names = {path.stem for path in (ROOT / "Content/Items/BossSummons").glob("Summon*.cs")}
        self.assertEqual(len(names), 11)
        for culture in ("en-US", "zh-Hans"):
            localization = ROOT / "Localization"
            files = {path: path.read_text(encoding="utf-8") for path in localization.rglob(f"{culture}.hjson")}
            for name in names:
                with self.subTest(culture=culture, summon=name):
                    pattern = rf"(?m)^\t{{3}}{name}: \{{\n\t{{4}}DisplayName: (.+)\n\t{{4}}Tooltip: (.+)$"
                    matches = [(path, display, tooltip) for path, text in files.items()
                               for display, tooltip in re.findall(pattern, text)]
                    self.assertEqual([path for path, _, _ in matches], [localization / "generated" / f"{culture}.hjson"])
                    _, display, tooltip = matches[0]
                    self.assertTrue(json.loads(display).strip())
                    self.assertTrue(json.loads(tooltip).strip())
            self.assertRegex(files[localization / f"{culture}.hjson"], r"(?m)^\t{3}SpiritVeinIncense: \{")

    def capture(self):
        output = {}
        with patch.object(generator, "write", side_effect=lambda path, text: output.update({path.name + "/" + path.parent.name: text})):
            generator.generate_localization()
        return output

    def test_all_eleven_summons_use_canonical_readable_realms(self):
        output = self.capture()
        self.assertEqual(len(generator.BOSS_STAGE_REQUIREMENTS), 11)
        for culture in ("zh-Hans", "en-US"):
            names = json.loads((ROOT / "Localization/cultivation-status" / f"{culture}.hjson").read_text(encoding="utf-8"))["Mods"]["XianXia"]["CultivationStatus"]["Realms"]
            text = output[f"{culture}.hjson/generated"]
            for stage in set(generator.BOSS_STAGE_REQUIREMENTS.values()):
                self.assertIn(names[stage], text)
            tooltips = re.findall(r'Tooltip: ("(?:\\.|[^"\\])*")', text)
            self.assertGreaterEqual(len(tooltips), 11)
            for value in tooltips:
                displayed = json.loads(value)
                for stage in generator.BOSS_STAGE_REQUIREMENTS.values():
                    if names[stage] != stage:
                        self.assertNotIn(stage, displayed)

    def test_generated_requirements_match_actual_summon_sources(self):
        files = list((ROOT / "Content/Items/BossSummons").glob("*.cs"))
        for boss_id, required in generator.BOSS_STAGE_REQUIREMENTS.items():
            npc_name = generator.pascal(boss_id)
            matching = [path for path in files if f"NPCs.Bosses.{npc_name}>" in path.read_text(encoding="utf-8")]
            self.assertEqual(len(matching), 1, boss_id)
            source = matching[0].read_text(encoding="utf-8")
            stages = re.findall(r'CultivationStage\.(\w+)', source)
            self.assertEqual(stages, [required], matching[0].name)

    def test_summons_have_distinct_names_and_ledger_points_to_actual_items(self):
        output = self.capture()
        files = list((ROOT / "Content/Items/BossSummons").glob("*.cs"))
        guide_keys = {"GardenWarden":"GardenWarden", "BlackFurnace":"BlackFurnaceIronGolem", "TribulationCloud":"TribulationCloudAvatar", "ThunderJiao":"ThunderMarshJiao", "StarWomb":"AbyssalStarWomb", "SwordSoul":"FormlessSwordSoul", "MedicineKing":"GreenwoodMedicineKingEcho", "HeavenTablet":"HeavenTabletGuardian", "BrokenInspector":"BrokenHeavenInspector", "MoonboneImmortal":"MoonboneImmortal", "OldHeavenCore":"OldHeavenDaoCore"}
        for culture in ("zh-Hans", "en-US"):
            generated = output[f"{culture}.hjson/generated"]
            names = []
            for path in files:
                match = re.search(r'\b' + re.escape(path.stem) + r':\s*\{\s*DisplayName: ("(?:\\.|[^"\\])*")', generated)
                if match:
                    names.append(json.loads(match.group(1)))
            self.assertEqual(len(names), 11)
            self.assertEqual(len(set(names)), 11)
            guide = (ROOT / "Localization/guides" / f"{culture}.hjson").read_text(encoding="utf-8")
            for key, boss in guide_keys.items():
                match = re.search(r'^\s*' + key + r':.*\[i:XianXia/(\w+)\]', guide, re.MULTILINE)
                self.assertIsNotNone(match, key)
                summon = ROOT / "Content/Items/BossSummons" / (match.group(1) + ".cs")
                self.assertTrue(summon.is_file(), key)
                self.assertIn("NPCs.Bosses." + boss + ">", summon.read_text(encoding="utf-8"), key)

    def test_heaven_tablet_name_is_consistent_in_generated_labels(self):
        output = self.capture()
        self.assertNotIn("天碑守尽", output["zh-Hans.hjson/generated"])
        self.assertNotIn("天碑守尽", output["zh-Hans.hjson/generated_bestiary"])
        self.assertIn("天碑守御", output["zh-Hans.hjson/generated"])

    def test_bestiary_distinguishes_first_victory_from_repeatable_loot(self):
        output = self.capture()
        for culture, first_victory, rewards, possible_drop in (
            ("zh-Hans", "本世界首次击败时提升宗门声望", "战利品包括", "可掉落"),
            ("en-US", "The first victory in this world raises sect reputation", "Its rewards include", "can drop"),
        ):
            bestiary = output[f"{culture}.hjson/generated_bestiary"]
            for asset_id in generator.BOSS_DATA:
                self.assertRegex(bestiary, rf"{generator.pascal(asset_id)}:\s*\{{\s*Text: \"[^\"]+{first_victory}[^\"]+{rewards}")
            for asset_id in generator.ENEMY_DATA:
                self.assertRegex(bestiary, rf"{generator.pascal(asset_id)}:\s*\{{\s*Text: \"[^\"]+{possible_drop}")

    def test_missing_manual_culture_fails_before_any_write(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(generator, "ROOT", Path(temp)), patch.object(generator, "write") as writer:
            with self.assertRaises(FileNotFoundError): generator.generate_localization()
            writer.assert_not_called()

    def test_unknown_requirement_fails_before_any_write(self):
        with patch.dict(generator.BOSS_STAGE_REQUIREMENTS, {"garden_warden": "UnknownRealm"}), patch.object(generator, "write") as writer:
            with self.assertRaisesRegex(ValueError, "Missing readable"): generator.generate_localization()
            writer.assert_not_called()

    def test_manual_name_change_is_read_without_mutating_inputs(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            before = {}
            for culture in ("zh-Hans", "en-US"):
                path = root / "Localization/cultivation-status" / f"{culture}.hjson"
                path.parent.mkdir(parents=True, exist_ok=True)
                data = json.loads((ROOT / "Localization/cultivation-status" / f"{culture}.hjson").read_text(encoding="utf-8"))
                data["Mods"]["XianXia"]["CultivationStatus"]["Realms"]["QiAwakening"] = "Updated readable realm " + culture
                path.write_text(json.dumps(data), encoding="utf-8")
                before[path] = path.read_bytes()
                material = root / "Localization/missing-materials" / f"{culture}.hjson"
                material.parent.mkdir(parents=True, exist_ok=True)
                text = (ROOT / "Localization/missing-materials" / material.name).read_text(encoding="utf-8")
                text = re.sub(r'(HerbDew: \{ DisplayName: )"[^"]+"', r'\1"Updated Dew"', text)
                material.write_text(text, encoding="utf-8")
                before[material] = material.read_bytes()
            with patch.object(generator, "ROOT", root), patch.object(generator, "manifest_rows", return_value=[]):
                output = self.capture()
            for culture in ("zh-Hans", "en-US"):
                self.assertIn("Updated readable realm " + culture, output[f"{culture}.hjson/generated"])
                self.assertIn("Updated Dew", output[f"{culture}.hjson/generated_bestiary"])
                self.assertNotIn("HerbDew", output[f"{culture}.hjson/generated_bestiary"])
            self.assertEqual({path: path.read_bytes() for path in before}, before)

if __name__ == "__main__": unittest.main()
