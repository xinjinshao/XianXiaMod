"""Offline checks for the two-client reward log verifier."""
import unittest

from test_local_multiplayer import BAG_RULES, verify_catalog, verify_queue, verify_rewards


class RewardTests(unittest.TestCase):
    def test_catalog_requires_each_bag_and_exclusive_reward(self):
        for edge in (0, 1):
            rows = []
            for bag, (expert, materials) in BAG_RULES.items():
                bounds = {"LowGradeSpiritStone": (8, 16), expert: (1, 1), **materials}
                contents = ",".join(f"{item}={limits[edge]}" for item, limits in bounds.items())
                rows.append(f"Loopback catalog roll Reader0 {bag} {contents}")
            log = "\n".join(rows)
            verify_catalog(log, "Reader0")
            for bad in (log + "\n" + rows[0], log.replace(rows[0], ""),
                        log.replace("AbyssSpiritLens=1", "AbyssSpiritLens=2"),
                        log.replace("AbyssSpiritLens=1", "AbyssSpiritLens=1,JiaoStormStride=1"),
                        log.replace("SilentTabletDecoration=1", "SilentTabletDecoration=0"),
                        log.replace("Reader0", "Reader1", 1)):
                with self.assertRaises(RuntimeError):
                    verify_catalog(bad, "Reader0")

    def test_partial_reload_conservation(self):
        def report(stage, pending, carried):
            return f"Loopback queue {stage} pending={pending} carried={carried}\n"

        all_items = "1:0:12,2:3:1,3:0:6"
        full = report("full", "2:3:1,3:0:6", "1:0:12")
        partial = report("partial", "3:0:6", "1:0:12,2:3:1")
        log = (report("saved", "1:0:2,2:3:1,3:0:6", "1:0:10") + full + partial
               + partial.replace("partial", "resumed") + report("recovered", "", all_items)
               + report("drained", "", all_items))
        verify_queue(log)
        for bad in (log + partial, log.replace(full, ""), log.replace(partial, full.replace("full", "partial")),
                    log.replace("resumed pending=3:0:6", "resumed pending=3:0:5"),
                    log.replace("2:3:1", "2:4:1", 1), log.replace("1:0:12", "1:0:13", 1),
                    log.replace("drained pending= carried=1:0:12,", "drained pending=1:0:12 carried=")):
            with self.assertRaises(RuntimeError):
                verify_queue(bad)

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
