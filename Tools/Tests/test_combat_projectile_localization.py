"""Verify bilingual names for the combat projectiles in the base resources."""
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class CombatProjectileLocalizationTests(unittest.TestCase):
    def test_combat_projectile_names_are_readable_in_both_cultures(self):
        cultures = {}
        for culture in ("en-US", "zh-Hans"):
            text = (ROOT / "Localization" / f"{culture}.hjson").read_text(encoding="utf-8")
            block = re.search(r"(?ms)^\t\tProjectiles: \{\n(.*?)^\t\t\}", text)
            self.assertIsNotNone(block)
            entries = re.findall(r"(?m)^\t{3}(\w+)\.DisplayName: (\S[^\n]*)$", block[1])
            self.assertEqual(len(entries), 18)
            cultures[culture] = dict(entries)
        self.assertEqual(cultures["en-US"].keys(), cultures["zh-Hans"].keys())
        for name, english in cultures["en-US"].items():
            with self.subTest(projectile=name):
                source = ROOT / "Content/Projectiles" / f"{name}.cs"
                self.assertRegex(source.read_text(encoding="utf-8"), rf"\bclass {name}\b")
                self.assertNotRegex(english, r"\bProjectile\b")
                self.assertRegex(cultures["zh-Hans"][name], r"[\u4e00-\u9fff]")
        for names in cultures.values():
            self.assertNotEqual(names["SpiritBolt"], names["SpiritBoltProjectile"])
