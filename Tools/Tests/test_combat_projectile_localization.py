"""Verify bilingual names for concrete projectile types and their variants."""
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class CombatProjectileLocalizationTests(unittest.TestCase):
    def test_combat_projectile_names_are_readable_in_both_cultures(self):
        declarations = {}
        for folder in ("Content/Projectiles", "Common/Projectiles"):
            for path in (ROOT / folder).rglob("*.cs"):
                source = path.read_text(encoding="utf-8")
                for abstract, name, parent in re.findall(
                    r"\b(abstract\s+)?(?:partial\s+)?class (\w+)\s*:\s*(\w+)", source,
                ):
                    declarations[name] = (bool(abstract), parent)
        lineage = {"ModProjectile"}
        while True:
            derived = {name for name, (_, parent) in declarations.items() if parent in lineage} - lineage
            if not derived:
                break
            lineage.update(derived)
        expected = {name for name, (abstract, _) in declarations.items() if name in lineage and not abstract}
        self.assertGreaterEqual(len(expected), 46)

        cultures = {}
        for culture in ("en-US", "zh-Hans"):
            localization = ROOT / "Localization"
            entries = []
            for folder in ("", "progression"):
                text = (localization / folder / f"{culture}.hjson").read_text(encoding="utf-8")
                block = re.search(r"(?ms)^\t\tProjectiles: \{\n(.*?)^\t\t\}", text)
                self.assertIsNotNone(block, folder)
                entries.extend(re.findall(r"(?m)^\t{3}(\w+)\.DisplayName: (\S[^\n]*)$", block[1]))
            pets = json.loads((localization / "boss-pets" / f"{culture}.hjson").read_text(encoding="utf-8"))
            entries.extend((name, entry["DisplayName"]) for name, entry in pets["Mods"]["XianXia"]["Projectiles"].items())
            self.assertCountEqual([name for name, _ in entries], expected)
            cultures[culture] = dict(entries)
        self.assertEqual(cultures["en-US"].keys(), cultures["zh-Hans"].keys())
        for name, english in cultures["en-US"].items():
            with self.subTest(projectile=name):
                self.assertNotRegex(english, r"\bProjectile\b")
                self.assertRegex(cultures["zh-Hans"][name], r"[\u4e00-\u9fff]")
        for names in cultures.values():
            self.assertNotEqual(names["SpiritBolt"], names["SpiritBoltProjectile"])
