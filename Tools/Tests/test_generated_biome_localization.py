"""Check localized map and dialogue names against registered content types."""
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


def section(text, name):
    match = re.search(rf"^\t\t{name}: \{{\n(.*?)^\t\t\}}", text, re.MULTILINE | re.DOTALL)
    if match is None:
        raise AssertionError(f"Missing localization section {name}")
    return match.group(1)


class BiomeLocalizationTests(unittest.TestCase):
    def test_every_registered_biome_has_localized_town_dialogue(self):
        expected = {path.stem for path in (ROOT / "Content/Biomes").glob("*Biome.cs")}
        self.assertEqual(len(expected), 8)
        for culture in ("en-US", "zh-Hans"):
            with self.subTest(culture=culture):
                text = (ROOT / "Localization/generated" / f"{culture}.hjson").read_text(encoding="utf-8")
                entries = re.findall(
                    r'^\t\t\t(\w+): \{\n\t{4}DisplayName: ("[^"]+")\n'
                    r'\t{4}TownNPCDialogueName: ("[^"]+")\n\t{3}\}',
                    section(text, "Biomes"), re.MULTILINE,
                )
                self.assertCountEqual([name for name, _, _ in entries], expected)
                for _, display, dialogue in entries:
                    display = json.loads(display)
                    self.assertEqual(json.loads(dialogue), f"the {display} Biome" if culture == "en-US" else display)
                    if culture == "zh-Hans":
                        self.assertRegex(display, r"[\u4e00-\u9fff]")

    def test_furnace_map_label_is_owned_by_wall_namespace(self):
        source = (ROOT / "Content/Tiles/BlackFurnaceWall.cs").read_text(encoding="utf-8")
        self.assertIn("BlackFurnaceWall : ModWall", source)
        self.assertIn("CreateMapEntryName()", source)
        for culture, label in {"en-US": "Black Furnace Wall", "zh-Hans": "玄炉墙"}.items():
            with self.subTest(culture=culture):
                text = (ROOT / "Localization/generated" / f"{culture}.hjson").read_text(encoding="utf-8")
                self.assertIn(f'BlackFurnaceWall: {{\n\t\t\t\tMapEntry: "{label}"', section(text, "Walls"))
                self.assertNotIn("BlackFurnaceWall", section(text, "Tiles"))
                manual = (ROOT / "Localization" / f"{culture}.hjson").read_text(encoding="utf-8")
                self.assertNotIn("BlackFurnaceWall.MapEntry", manual)
