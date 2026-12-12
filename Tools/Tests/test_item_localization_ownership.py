"""Protect translated item names and descriptions from template overrides."""
from pathlib import Path
import re
import unittest


LOCALIZATION = Path(__file__).resolve().parents[2] / "Localization"


class ItemLocalizationOwnershipTests(unittest.TestCase):
    def test_root_placeholders_do_not_shadow_translated_item_fields(self):
        field_block = re.compile(
            r'(?m)^\s*(\w+): \{\s*(?:// )?DisplayName: *([^\n]+)\n'
            r'[^\S\n]*(?:// )?Tooltip: *([^\n]+)'
        )
        for culture in ("en-US", "zh-Hans"):
            root = (LOCALIZATION / f"{culture}.hjson").read_text(encoding="utf-8")
            root_items = root.split("\t\tItems: {", 1)[1].split("\n\t\t}", 1)[0]
            translated = {
                item
                for path in LOCALIZATION.glob(f"*/{culture}.hjson")
                for item, _, tooltip in field_block.findall(path.read_text(encoding="utf-8"))
                if tooltip.strip() != '""'
            }
            with self.subTest(culture=culture):
                self.assertTrue({
                    "SectLedger", "TribulationGauge", "FoundationPill",
                    "AlchemyCauldron", "SpiritHerbSeeds",
                }.issubset(translated))
                self.assertEqual(sorted(
                    item for item, _, tooltip in field_block.findall(root_items)
                    if item in translated and tooltip.strip() == '""'
                ), [])

    def test_translated_items_have_one_owner_per_language(self):
        items = {
            "CinnabarTalismanFlameItem": ("generated", "Cinnabar Talisman Flame", "朱砂符火"),
            "BrokenDecreeItem": ("missing-materials", "Broken Decree", "破损法旨"),
            "SingingThunderStoneItem": ("missing-materials", "Singing Thunder Stone", "鸣雷石"),
        }
        for culture, language_index in (("en-US", 1), ("zh-Hans", 2)):
            resources = {
                path: path.read_text(encoding="utf-8")
                for path in LOCALIZATION.rglob(f"{culture}.hjson")
            }
            for item, translations in items.items():
                with self.subTest(culture=culture, item=item):
                    owner = LOCALIZATION / translations[0] / f"{culture}.hjson"
                    block = re.compile(rf"(?m)^\s*{item}: \{{([^}}]+)\}}")
                    definitions = [
                        (path, match.group(1))
                        for path, resource in resources.items()
                        for match in block.finditer(resource)
                    ]
                    self.assertEqual([path for path, _ in definitions], [owner])
                    body = definitions[0][1]
                    self.assertIn(f'DisplayName: "{translations[language_index]}"', body)
                    self.assertRegex(body, r'Tooltip: "[^"\s][^"]*"')


if __name__ == "__main__":
    unittest.main()
