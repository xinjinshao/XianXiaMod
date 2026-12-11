"""Behavior checks for registered-price graph analysis, not gameplay mocks."""
import copy
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

spec = importlib.util.spec_from_file_location("audit_economy", Path(__file__).resolve().parents[1] / "audit_economy.py")
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)


def fixture():
    items = [{"id": i, "name": name, "value": value, "material": i == 1}
        for i, name, value in [(1, "XianXia/Material", 100), (2, "XianXia/Product", 1000), (3, "Terraria/Substitute", 10)]]
    return {"schema": 1, "items": items,
        "recipes": [{"id": 1, "output": 2, "quantity": 1,
            "ingredients": [{"id": 1, "quantity": 1}], "groups": [], "stations": [], "conditions": []}],
        "shops": [{"name": "XianXia/Vendor/Shop", "entries": [{"id": 1, "price": 100, "currency": -1}]}],
        "prices": [{"name": name, "items": [{"id": i, "buying": value, "selling": value // 5}
            for i, value in [(1, 100), (2, 1000), (3, 10)]]} for name in ("neutral", "happy", "happy_discount")]}


class EconomyAuditTests(unittest.TestCase):
    def test_alternating_group_recipe_and_shimmer_paths(self):
        data = fixture()
        for i in (4, 5, 6):
            data["items"].append({"id": i, "name": f"Terraria/Item{i}", "value": 50, "material": True})
            for price in data["prices"]:
                price["items"].append({"id": i, "buying": 50, "selling": 10})
        data["fishingCrates"] = [{"id": 2, "rewards": [{"id": 1, "min": 1, "max": 2}]}]
        data["shimmer"] = [{"input": 1, "output": 3}, {"input": 4, "output": 5}]
        recipe = data["recipes"][0]
        recipe.update(ingredients=[{"id": 5, "quantity": 2}, {"id": 1, "quantity": 1}])
        data["recipes"].append(dict(recipe, id=2, output=4, quantity=3,
            ingredients=[{"id": 6, "quantity": 1}], groups=[{"items": [6, 3]}]))
        for row in audit.analyze(data)["crate_sales"]:
            self.assertEqual(row["cost"] * 3, 500)
            self.assertFalse(row["candidate"])
            self.assertIn("recipe 2 -> shimmer Terraria/Item4 -> Terraria/Item5 -> recipe 1", row["route"])
        data["recipes"][1]["groups"].clear()
        self.assertTrue(all(row["cost"] is None for row in audit.analyze(data)["crate_sales"]))

    def test_shimmer_before_crate_crafting_and_reducing_cycle(self):
        data = fixture()
        data["fishingCrates"] = [{"id": 2, "rewards": [{"id": 1, "min": 1, "max": 2}]}]
        data["shimmer"] = [{"input": 1, "output": 3}]
        recipe = data["recipes"][0]
        recipe.update(quantity=3, ingredients=[{"id": 3, "quantity": 1}])
        result = audit.analyze(data)
        for row in result["crate_sales"]:
            self.assertEqual(row["cost"] * 3, 100)
            self.assertTrue(row["candidate"])
            self.assertIn("Terraria/Substitute", row["route"])
            self.assertIn("recipe 1", row["route"])
        for scenario in result["scenarios"]:
            self.assertNotIn(2, scenario["costs"])
        data["shimmer"].append({"input": 2, "output": 1})
        with self.assertRaisesRegex(ValueError, "cost-reducing"):
            audit.analyze(data)
        data["shops"].clear()
        self.assertTrue(all(row["cost"] is None for row in audit.analyze(data)["crate_sales"]))

    def test_crate_chain_keeps_vanilla_edges_and_terminates_on_cycles(self):
        data = fixture()
        data["items"].append({"id": 4, "name": "Terraria/Bridge", "value": 500, "material": False})
        for price in data["prices"]:
            price["items"].append({"id": 4, "buying": 500, "selling": 100})
        data["recipes"].clear()
        data["fishingCrates"] = [{"id": 2, "rewards": [{"id": 1, "min": 4, "max": 6}]}]
        data["shimmer"] = [{"input": 4, "output": 2}, {"input": 3, "output": 4},
                           {"input": 2, "output": 3}, {"input": 1, "output": 3}]
        data["shops"][0]["entries"].append({"id": 4, "currency": -1, "price": 500})
        rows = audit.analyze(data)["crate_sales"]
        self.assertEqual(len(rows), 9)
        for row in rows:
            self.assertEqual(row["cost"], 100)
            self.assertTrue(row["candidate"])
            self.assertIn("XianXia/Material -> Terraria/Substitute -> Terraria/Bridge -> XianXia/Product", row["route"])
        data["shops"].clear()
        self.assertTrue(all(row["cost"] is None for row in audit.analyze(data)["crate_sales"]))

    def test_crate_chain_prefers_shortest_tie_and_cheaper_recipe_batch(self):
        data = fixture()
        data["fishingCrates"] = [{"id": 2, "rewards": [{"id": 1, "min": 1, "max": 2}]}]
        data["shimmer"] = [{"input": 1, "output": 3}, {"input": 3, "output": 2}]
        self.assertTrue(all(row["route"] == "recipe 1" for row in audit.analyze(data)["crate_sales"]))
        data["recipes"][0].update(output=3, quantity=3)
        for row in audit.analyze(data)["crate_sales"]:
            self.assertEqual(row["cost"] * 3, 100)
            self.assertTrue(row["candidate"])
            self.assertIn("recipe 1", row["route"])
            self.assertIn("Terraria/Substitute -> XianXia/Product", row["route"])
        data["shimmer"] = [{"input": 2, "output": 2}]
        self.assertTrue(all(row["cost"] is None for row in audit.analyze(data)["crate_sales"]))

    def test_crate_sale_paths_and_cli(self):
        data = fixture()
        self.assertIsNone(audit.analyze(data)["crate_sales"])
        data.update(engineVersion="test", modVersion="test", shimmer=[],
                    fishingCrates=[{"id": 2, "rewards": [{"id": 1, "min": 2, "max": 5}]}])
        data["recipes"][0]["decraft"] = {"disabled": True, "conditions": [], "customReturns": []}
        for scenario in data["prices"]:
            scenario["items"][1]["selling"] = 10
        rows = audit.analyze(data)["crate_sales"]
        self.assertEqual(len(rows), 9)
        self.assertTrue(all(r["cost"] == r["high"] == 100 and not r["candidate"] for r in rows))
        data["prices"][1]["items"][0]["selling"] = 21
        result = audit.analyze(data)
        self.assertEqual(sum(r["candidate"] for r in result["crate_sales"]), 3)
        self.assertIn("可能盈利", audit.report(data, result))
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "snapshot.json"
            for value, expected in [(21, 1), (20, 0)]:
                data["prices"][1]["items"][0]["selling"] = value
                path.write_text(json.dumps(data), encoding="utf-8")
                run = subprocess.run([sys.executable, audit.__file__, str(path), "--check"], capture_output=True)
                self.assertEqual(run.returncode, expected, run.stderr)
                self.assertIn(b"Fishing crate sales:", run.stdout)
        data["recipes"].clear()
        self.assertTrue(all(r["cost"] is None for r in audit.analyze(data)["crate_sales"]))
        data["shimmer"] = [{"input": 1, "output": 2}]
        data["fishingCrates"][0]["rewards"][0].update(min=6, max=7)
        result = audit.analyze(data)
        self.assertIn("保底盈利", audit.report(data, result))
        self.assertTrue(all(r["candidate"] and "shimmer" in r["route"] for r in result["crate_sales"]))
        data["fishingCrates"][0]["rewards"][0]["min"] = 8
        with self.assertRaisesRegex(ValueError, "crate registration"):
            audit.analyze(data)
        data["items"][1]["name"] = "XianXia/ExampleFishingCrate"
        data["fishingCrates"] = []
        with self.assertRaisesRegex(ValueError, "Missing fishing crate"):
            audit.analyze(data)

    def test_mixed_prices_detect_profit_hidden_in_same_price_checks(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test", shimmer=[])
        data["recipes"][0]["decraft"] = {"disabled": False, "conditions": [],
            "customReturns": [{"id": 1, "quantity": 3}]}
        for scenario in data["prices"][1:]:
            scenario["items"][1]["selling"] = 40
        data["prices"][0]["items"][1]["selling"] = 51
        data["prices"][2]["items"][0].update(buying=50, selling=10)

        result = audit.analyze(data)
        self.assertTrue(all(not s["candidates"] for s in result["scenarios"] + result["decraft_scenarios"]))
        self.assertEqual(len(result["mixed_sales"]), 6)
        flagged = [s for s in result["mixed_sales"] if s["candidates"] or s["decraft_candidates"]]
        self.assertEqual([s["name"] for s in flagged], ["happy_discount -> neutral", "happy_discount -> happy"])
        self.assertEqual(flagged[0]["candidates"][0]["sell"], 51)
        self.assertEqual(flagged[0]["decraft_candidates"][0]["sell"], 60)
        self.assertIn("| happy_discount -> neutral | 1 | 1 |", audit.report(data, result))

        with tempfile.TemporaryDirectory() as directory:
            snapshot = Path(directory) / "economy.json"
            for price, refund, expected in [(51, 16, 1), (50, 20, 1), (50, 16, 0)]:
                data["prices"][0]["items"][1]["selling"] = price
                for scenario in data["prices"][:2]:
                    scenario["items"][0]["selling"] = refund
                snapshot.write_text(json.dumps(data), encoding="utf-8")
                completed = subprocess.run([sys.executable, spec.origin, str(snapshot), "--check"],
                                           capture_output=True, text=True)
                self.assertEqual(completed.returncode, expected, completed.stderr)

    def test_decraft_gate_uses_whole_batch_cost_and_refund(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test", shimmer=[])
        recipe = data["recipes"][0]
        recipe.update(quantity=2, decraft={"disabled": False, "conditions": ["MoonLord"],
            "customReturns": [{"id": 1, "quantity": 6}]})
        for scenario in data["prices"]:
            scenario["items"][1]["selling"] = 50
        result = audit.analyze(data)
        for crafting, decraft in zip(result["scenarios"], result["decraft_scenarios"]):
            self.assertEqual(crafting["candidates"], [])
            self.assertEqual(decraft["candidates"], [
                {"name": "XianXia/Product", "recipe": 1, "cost": 100, "sell": 120}])
        self.assertIn("一批成本 100.00 铜，返还物总卖价 120 铜", audit.report(data, result))

        with tempfile.TemporaryDirectory() as directory:
            snapshot = Path(directory) / "economy.json"
            def execute():
                snapshot.write_text(json.dumps(data), encoding="utf-8")
                return subprocess.run([sys.executable, spec.origin, str(snapshot), "--check"],
                                      capture_output=True, text=True)
            failed = execute()
            self.assertEqual(failed.returncode, 1, failed.stderr)
            self.assertIn("1 potential positive decraft sales", failed.stdout)
            recipe["decraft"]["disabled"] = True
            self.assertEqual(execute().returncode, 0)
            del recipe["decraft"]
            missing = execute()
            self.assertEqual(missing.returncode, 1)
            self.assertIn("No recipe decraft metadata", missing.stdout)

    def test_decraft_ignores_unpriced_products_and_nonpositive_refunds(self):
        data = fixture()
        recipe = data["recipes"][0]
        recipe["decraft"] = {"disabled": False, "conditions": [], "customReturns": None}
        self.assertTrue(all(not s["candidates"] for s in audit.analyze(data)["decraft_scenarios"]))
        recipe["decraft"]["customReturns"] = [{"id": 1, "quantity": 5}]
        self.assertTrue(all(not s["candidates"] for s in audit.analyze(data)["decraft_scenarios"]))
        data["shops"][0]["entries"] = []
        recipe["decraft"]["customReturns"][0]["quantity"] = 100
        self.assertTrue(all(not s["candidates"] for s in audit.analyze(data)["decraft_scenarios"]))

    def test_guide_report_handles_unpriced_wood_and_group_substitution(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test")
        data["items"][1]["name"] = "XianXia/SectLedger"
        data["shops"][0]["entries"] = []
        recipe = data["recipes"][0]
        recipe["quantity"] = 2
        recipe["groups"] = [{"id": 1, "items": [1, 3]}]
        self.assertIn("| XianXia/SectLedger | neutral | 无已知金币路径 |",
                      audit.report(data, audit.analyze(data)))
        data["shops"][0]["entries"].append({"id": 3, "price": 10, "currency": -1})
        self.assertIn("| XianXia/SectLedger | neutral | 5.00 |",
                      audit.report(data, audit.analyze(data)))

    def test_detects_purchase_craft_sell_profit(self):
        result = audit.analyze(fixture())
        for scenario in result["scenarios"]:
            self.assertEqual(scenario["candidates"][0]["name"], "XianXia/Product")
            self.assertEqual(scenario["candidates"][0]["cost"], 100)

    def test_repricing_eliminates_profit(self):
        data = fixture()
        for scenario in data["prices"]:
            scenario["items"][1]["selling"] = 99
        self.assertTrue(all(not s["candidates"] for s in audit.analyze(data)["scenarios"]))

    def test_batch_output_and_multistep_paths(self):
        data = fixture()
        data["recipes"][0]["quantity"] = 2
        data["recipes"].append({"id": 2, "output": 3, "quantity": 1,
            "ingredients": [{"id": 2, "quantity": 3}], "groups": []})
        scenario = audit.analyze(data)["scenarios"][0]
        self.assertEqual(scenario["costs"][2], 50)
        self.assertEqual(scenario["costs"][3], 150)

    def test_group_uses_cheapest_registered_substitute(self):
        data = fixture()
        data["shops"][0]["entries"].append({"id": 3, "price": 10, "currency": -1})
        data["recipes"][0]["groups"] = [{"id": 1, "items": [1, 3]}]
        self.assertEqual(audit.analyze(data)["scenarios"][0]["costs"][2], 10)

    def test_special_currency_and_custom_prices_are_not_guessed(self):
        for modify in (lambda e: e.update(currency=0), lambda e: e.update(price=5)):
            data = fixture()
            modify(data["shops"][0]["entries"][0])
            result = audit.analyze(data)["scenarios"][0]
            self.assertFalse(result["candidates"])
            self.assertEqual(result["excluded"], 1)

    def test_custom_coin_prices_use_the_quote_for_each_shop_entry(self):
        data = fixture()
        entry = data["shops"][0]["entries"][0]
        entry.update(price=300, buying={"neutral": 300, "happy": 225, "happy_discount": 180})
        data["shops"].append({"name": "XianXia/Cheaper/Shop", "entries": [
            dict(entry, price=250, buying={"neutral": 250, "happy": 188, "happy_discount": 150}),
            dict(entry, currency=0, buying=None),
        ]})
        scenarios = audit.analyze(data)["scenarios"]
        self.assertEqual([s["costs"][2] for s in scenarios], [250, 188, 150])
        self.assertEqual(scenarios[1]["routes"][1], "XianXia/Cheaper/Shop")
        self.assertEqual([len(s["candidates"]) for s in scenarios], [0, 1, 1])
        self.assertEqual([s["excluded"] for s in scenarios], [1, 1, 1])
        del entry["buying"]["happy"]
        with self.assertRaisesRegex(ValueError, "shop entry quotes"):
            audit.analyze(data)

    def test_unseeded_cycle_is_not_free(self):
        data = fixture()
        data["shops"][0]["entries"] = []
        data["recipes"].append({"id": 2, "output": 1, "quantity": 1,
            "ingredients": [{"id": 2, "quantity": 1}], "groups": []})
        self.assertEqual(audit.analyze(data)["scenarios"][0]["costs"], {})

    def test_seeded_cost_reducing_cycle_requires_review(self):
        data = fixture()
        data["recipes"].append({"id": 2, "output": 1, "quantity": 2,
            "ingredients": [{"id": 2, "quantity": 1}], "groups": []})
        with self.assertRaisesRegex(ValueError, "cost-reducing"):
            audit.analyze(data)

    def test_conditioned_recipes_remain_potential_candidates(self):
        data = fixture()
        data["recipes"][0]["conditions"] = ["LateProgression"]
        self.assertEqual(len(audit.analyze(data)["scenarios"][0]["candidates"]), 1)

    def test_incomplete_or_ambiguous_snapshot_cannot_pass(self):
        variants = []
        for mutate in (lambda d: d.update(schema=99), lambda d: d["items"].append(copy.deepcopy(d["items"][0])),
            lambda d: d["prices"].pop(), lambda d: d["prices"][0]["items"].pop(),
            lambda d: d["prices"][0]["items"].append(copy.deepcopy(d["prices"][0]["items"][0])),
            lambda d: d["recipes"][0].update(quantity=0), lambda d: d["recipes"][0].update(ingredients=[]),
            lambda d: d["recipes"][0]["ingredients"][0].update(id=999)):
            data = fixture()
            mutate(data)
            variants.append(data)
        for data in variants:
            with self.subTest(data=data), self.assertRaises(ValueError):
                audit.analyze(data)

    def test_shimmer_reports_incoming_and_outgoing_mod_mappings(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test")
        self.assertIsNone(audit.analyze(data)["shimmer"])
        data["shimmer"] = []
        self.assertEqual(audit.analyze(data)["shimmer"], [])
        data["shimmer"] = [{"input": 3, "output": 1}, {"input": 2, "output": 3}]
        result = audit.analyze(data)
        self.assertEqual(result["shimmer"], data["shimmer"])
        report = audit.report(data, result)
        self.assertIn("| Terraria/Substitute | XianXia/Material |", report)
        self.assertIn("| XianXia/Product | Terraria/Substitute |", report)
        self.assertEqual(result["scenarios"], audit.analyze(fixture())["scenarios"])

    def test_unknown_or_duplicate_shimmer_edges_are_rejected(self):
        data = fixture()
        for edges in ([{"input": 1, "output": 999}],
                      [{"input": 1, "output": 2}, {"input": 1, "output": 3}]):
            data["shimmer"] = edges
            with self.assertRaisesRegex(ValueError, "shimmer mapping"):
                audit.analyze(data)

    def test_direct_shimmer_requires_metadata_and_detects_cross_price_profit(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test",
                    shimmer=[{"input": 1, "output": 3}, {"input": 3, "output": 1}])
        data["recipes"][0]["decraft"] = {"disabled": True, "conditions": [], "customReturns": None}
        for scenario in data["prices"]:
            scenario["items"][1]["selling"] = 0
        data["prices"][0]["items"][2]["selling"] = 51
        data["prices"][2]["items"][0].update(buying=50, selling=10)

        result = audit.analyze(data)
        self.assertEqual(len(result["shimmer_sales"]), 9)
        self.assertEqual([s["name"] for s in result["shimmer_sales"] if s["candidates"]],
                         ["happy_discount -> neutral"])
        self.assertIn("候选 XianXia/Material → Terraria/Substitute", audit.report(data, result))
        with tempfile.TemporaryDirectory() as directory:
            snapshot = Path(directory) / "economy.json"
            def execute():
                snapshot.write_text(json.dumps(data), encoding="utf-8")
                return subprocess.run([sys.executable, spec.origin, str(snapshot), "--check"],
                                      capture_output=True, text=True)
            self.assertEqual(execute().returncode, 1)
            data["prices"][0]["items"][2]["selling"] = 50
            self.assertEqual(execute().returncode, 0)
            del data["shimmer"]
            missing = execute()
            self.assertEqual(missing.returncode, 1)
            self.assertIn("No direct shimmer metadata", missing.stdout)

    def test_decraft_reports_default_and_custom_returns_and_conditions(self):
        data = fixture()
        data.update(engineVersion="test", modVersion="test")
        self.assertIsNone(audit.analyze(data)["decraft"])
        registration = {"disabled": False, "conditions": ["MoonLord"], "customReturns": None}
        data["recipes"][0]["decraft"] = registration
        result = audit.analyze(data)
        self.assertEqual(result["decraft"][0]["returns"], [{"id": 1, "quantity": 1}])
        registration.update(disabled=True, customReturns=[{"id": 3, "quantity": 2}])
        result = audit.analyze(data)
        self.assertIn("| 1 | XianXia/Product ×1 | Terraria/Substitute ×2 | 是 | MoonLord |",
                      audit.report(data, result))
        self.assertEqual(result["scenarios"], audit.analyze(fixture())["scenarios"])

    def test_invalid_decraft_returns_and_partial_metadata_are_rejected(self):
        data = fixture()
        data["recipes"][0]["decraft"] = {"disabled": False, "conditions": [],
                                         "customReturns": [{"id": 999, "quantity": 1}]}
        with self.assertRaisesRegex(ValueError, "decraft return"):
            audit.analyze(data)
        data["recipes"][0]["decraft"]["customReturns"] = []
        self.assertEqual(audit.analyze(data)["decraft"][0]["returns"], [])
        data["recipes"].extend(fixture()["recipes"])
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            audit.analyze(data)

    def test_material_usage_and_shop_sources_are_recorded(self):
        usage = audit.analyze(fixture())["usage"][1]
        self.assertEqual(usage["consumers"], ["XianXia/Product"])
        self.assertEqual(usage["shops"], ["XianXia/Vendor/Shop"])


if __name__ == "__main__":
    unittest.main()
