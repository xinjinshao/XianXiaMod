"""Keep the five town NPC happiness reports translated and format-compatible."""
from collections import Counter
from pathlib import Path
import re
import unittest


LOCALIZATION = Path(__file__).resolve().parents[2] / "Localization"


def mood_text(culture):
    text = (LOCALIZATION / f"{culture}.hjson").read_text(encoding="utf-8")
    blocks = re.findall(
        r"(?m)^\t{3}(\w+): \{\n"
        r"\t{4}TownNPCMood: \{\n((?:\t{5}[^\n]+\n)+)\t{4}\}",
        text,
    )
    return {npc: dict(re.findall(r"(?m)^\t{5}(\w+): (.+)$", body)) for npc, body in blocks}


class TownMoodLocalizationTests(unittest.TestCase):
    def test_town_mood_reports_are_translated_with_named_arguments(self):
        english = mood_text("en-US")
        chinese = mood_text("zh-Hans")
        self.assertEqual(set(english), {
            "ArchiveScrollSpirit", "FallenHeavenMessenger", "HerbSectApprentice",
            "TribulationObserver", "WanderingArtificer",
        })
        self.assertEqual(english.keys(), chinese.keys())
        self.assertEqual(sum(map(len, english.values())), 57)
        for npc, reports in english.items():
            self.assertEqual(reports.keys(), chinese[npc].keys())
            for culture, translations in (("en-US", reports), ("zh-Hans", chinese[npc])):
                with self.subTest(npc=npc, culture=culture):
                    self.assertEqual(re.findall(r"\{[^}]+\}", translations["HateBiome"]), ["{BiomeName}"])
            for key, original in reports.items():
                with self.subTest(npc=npc, key=key):
                    translated = chinese[npc][key]
                    self.assertRegex(translated, r"[\u4e00-\u9fff]")
                    self.assertEqual(Counter(re.findall(r"\{[^}]+\}", original)),
                                     Counter(re.findall(r"\{[^}]+\}", translated)))
