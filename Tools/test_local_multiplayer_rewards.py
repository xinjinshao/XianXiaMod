"""Offline checks for the two-client reward log verifier."""
import unittest

from test_local_multiplayer import verify_rewards


class RewardTests(unittest.TestCase):
    def test_reward_bounds_and_isolation(self):
        for boss, low, high in (("wyrm", (12, 20, 1, 12, 1), (18, 35, 1, 18, 1)),
                                ("jiao", (16, 8, 8, 1), (28, 16, 16, 1))):
            def report(event, amounts):
                return f"Loopback {boss} {event} Reader0 rewards=" + ",".join(map(str, amounts)) + "\n"

            for amounts, step in ((low, -1), (high, 1)):
                opened = report("opened", amounts)
                final = report("final inventory", amounts)
                verify_rewards(opened + final, "Reader0", boss)
                for bad in (opened, final, opened + opened + final, opened + final + final,
                            opened + final.replace("Reader0", "Reader1"),
                            opened + report("final inventory", high if amounts == low else low)):
                    with self.assertRaises(RuntimeError):
                        verify_rewards(bad, "Reader0", boss)
                for index in range(len(amounts)):
                    invalid = list(amounts)
                    invalid[index] += step
                    with self.subTest(boss=boss, amounts=invalid), self.assertRaises(RuntimeError):
                        verify_rewards(report("opened", invalid) + report("final inventory", invalid),
                                       "Reader0", boss)


if __name__ == "__main__":
    unittest.main()
