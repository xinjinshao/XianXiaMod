"""Keep buff and server-setting text in its dedicated localization files."""
from pathlib import Path
import re
import unittest


LOCALIZATION = Path(__file__).resolve().parents[2] / "Localization"


class BuffConfigLocalizationTests(unittest.TestCase):
    def test_buff_and_config_text_have_no_root_placeholders(self):
        for culture in ("en-US", "zh-Hans"):
            with self.subTest(culture=culture):
                root = (LOCALIZATION / f"{culture}.hjson").read_text(encoding="utf-8")
                self.assertNotRegex(root, r"(?m)^\t\t(?:Buffs|Configs)(?:\.|:)")
                for folder, count in (("generated", 7), ("p3-items", 3)):
                    text = (LOCALIZATION / folder / f"{culture}.hjson").read_text(encoding="utf-8")
                    buffs = re.search(r"(?ms)^\t\tBuffs: \{\n(.*?)^\t\t\}", text)
                    self.assertIsNotNone(buffs, folder)
                    descriptions = re.findall(r"(?m)^\t{4}Description: (.+)$", buffs[1])
                    self.assertEqual(len(descriptions), count, folder)
                    for description in descriptions:
                        self.assertNotIn("Mods.XianXia.", description)
                        self.assertTrue(description.strip('" '))

                config = (LOCALIZATION / "config" / f"{culture}.hjson").read_text(encoding="utf-8")
                tooltips = dict(re.findall(
                    r"(?m)^\t{4}(\w+): \{\n\t{5}Label: .+\n\t{5}Tooltip: (.+)$", config,
                ))
                self.assertEqual(set(tooltips), {
                    "EnableWorldGeneration", "PermanentGrowthMultiplier", "DebugDrops", "EnableSoftCompatibilityHooks",
                })
                for tooltip in tooltips.values():
                    self.assertNotIn("Mods.XianXia.", tooltip)
                    self.assertTrue(tooltip.strip('" '))
