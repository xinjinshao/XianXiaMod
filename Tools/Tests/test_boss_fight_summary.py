import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from summarize_boss_fights import MARKER, summarize


class BossFightSummaryTests(unittest.TestCase):
    def test_environment_filters_do_not_mix_tagged_and_legacy_records(self):
        row = dict(Boss="GardenWarden", Difficulty=2, ForTheWorthy=False, Zenith=False,
                   ActivePlayersAtSpawn=2, CreditedParticipants=2, SpawnLife=9600,
                   SpawnContactDamage=84, ElapsedTicks=7200, Audit=False)
        with TemporaryDirectory() as directory:
            log = Path(directory) / "server.log"
            log.write_text("".join(MARKER + json.dumps(row | extra) + "\n" for extra in (
                {}, {"CalamityVersion": None, "ElapsedTicks": 7000},
                {"CalamityVersion": "2.2.4", "ElapsedTicks": 9000},
            )), encoding="utf-8")
            for environment, ticks in (("legacy", 7200), ("vanilla", 7000), ("calamity", 9000)):
                with self.subTest(environment=environment):
                    samples, skipped = summarize([log], environment=environment)
                    self.assertEqual(samples["GardenWarden", 2, 2], [(ticks, 9600, 84)])
                    self.assertEqual(skipped, 2)
            log.write_text(MARKER + json.dumps(row | {"CalamityVersion": ""}), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "invalid Calamity version"):
                summarize([log], environment="vanilla")

    def test_counts_only_standard_matches_and_retains_repeats(self):
        row = dict(Boss="GardenWarden", Difficulty=2, ForTheWorthy=False, Zenith=False,
                   ActivePlayersAtSpawn=2, CreditedParticipants=2, SpawnLife=9600,
                   SpawnContactDamage=84, ElapsedTicks=7200, Audit=False)
        with TemporaryDirectory() as directory:
            log = Path(directory) / "server.log"
            log.write_text("unrelated log entry\n" + "".join(
                MARKER + json.dumps(row | change) + "\n"
                for change in ({}, {"ElapsedTicks": 9000, "LivingPlayersAtSpawn": 2},
                               {"LivingPlayersAtSpawn": 1}, {"Zenith": True}, {"Audit": True},
                               {"Audit": None}, {"CreditedParticipants": 1}, {"ElapsedTicks": 0},
                               {"ActivePlayersAtSpawn": 3, "CreditedParticipants": 3})
            ), encoding="utf-8")
            samples, skipped = summarize([log], environment="legacy")
        self.assertEqual(len(samples), 108)
        self.assertEqual(samples["GardenWarden", 2, 2], [(7200, 9600, 84), (9000, 9600, 84)])
        self.assertEqual(sum(bool(entries) for entries in samples.values()), 1)
        self.assertEqual(skipped, 7)

    def test_living_player_count_must_fit_the_active_count(self):
        row = dict(Boss="GardenWarden", Difficulty=2, ForTheWorthy=False, Zenith=False,
                   ActivePlayersAtSpawn=2, CreditedParticipants=2, SpawnLife=9600,
                   SpawnContactDamage=84, ElapsedTicks=7200, Audit=False)
        with TemporaryDirectory() as directory:
            log = Path(directory) / "server.log"
            for bad in (-1, 3, False, None):
                with self.subTest(count=bad):
                    log.write_text(MARKER + json.dumps(row | {"LivingPlayersAtSpawn": bad}), encoding="utf-8")
                    with self.assertRaisesRegex(ValueError, "invalid timing record"):
                        summarize([log])

    def test_malformed_record_reports_line(self):
        with TemporaryDirectory() as directory:
            log = Path(directory) / "server.log"
            log.write_text("unrelated\n" + MARKER + "{}\n", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "server.log:2: invalid timing record"):
                summarize([log])


if __name__ == "__main__":
    unittest.main()
