"""Offline checks for the two-client reward log verifier."""
import unittest
from test_local_multiplayer import verify_cave_walk, verify_tide, verify_session_reload, verify_ammo, verify_paid_skills, verify_skill_denials, verify_commissions, verify_recovery
from test_local_multiplayer import verify_cast_trace, verify_array_exit, verify_array_handoff, verify_moonbone_chest, verify_star_rope, verify_thunder_landing, verify_loopback_mods

from test_local_multiplayer import verify_casts, verify_summons, BAG_RULES, verify_warning_pixels, verify_ambient, verify_boss_history, verify_catalog, verify_monuments, verify_queue, verify_rewards, verify_trial_history, verify_late_timers


class RewardTests(unittest.TestCase):
    def test_optional_loopback_mods(self):
        calamity = "Loopback optional mod CalamityMod version=2.2.4"
        music = "Loopback optional mod CalamityModMusic version=2.0.5"
        expected = ("CalamityMod", "CalamityModMusic")
        versions = verify_loopback_mods("\n".join((calamity, music)), expected)
        self.assertEqual(verify_loopback_mods("\n".join((music, calamity)), expected, versions), versions)
        with self.assertRaisesRegex(RuntimeError, "version mismatch"):
            verify_loopback_mods("\n".join((calamity, music.replace("2.0.5", "2.1"))), expected, versions)
        for lines in ((calamity,), (calamity, calamity), (calamity, music, music)):
            with self.assertRaises(RuntimeError):
                verify_loopback_mods("\n".join(lines), expected)

    def test_skill_denials(self):
        logs = {"server": "Loopback denial complete server count=0"}
        for owner, reasons in enumerate((("NeedArtifact", "NeedSpiritSevering"), ("NeedWard", "NeedTribulation"))):
            reasons += ("BreakthroughRequiresHardmode", "BreakthroughRequiresPlantera", "BreakthroughRequiresGolem",
                        "BreakthroughRequiresMoonLord" if owner else "NeedEnergy", "NeedEnergy", "Success", "CoolingDown")
            role = f"Reader{1-owner}"
            lines = [f"Loopback input {role} step=0 available=True owner={owner}"]
            lines.extend(f"Loopback denial {role} owner={owner} index={i} reason={reason}"
                         for i, reason in enumerate(reasons))
            lines.append(f"Loopback denial complete {role} count=9")
            logs[role] = "\n".join(lines)
        verify_skill_denials(logs)
        for old, new in (("NeedWard", "NeedArtifact"), ("NeedTribulation", "NeedSpiritSevering"),
                         ("BreakthroughRequiresMoonLord", "NeedEnergy"), ("NeedEnergy", "BreakthroughRequiresMoonLord"),
                         ("BreakthroughRequiresGolem", "BreakthroughRequiresPlantera"),
                         ("index=1", "index=0"), ("count=9", "count=8"), ("CoolingDown", "Success"), ("owner=1", "owner=0"),
                         ("Loopback denial Reader0", "missing")):
            with self.subTest(new=new), self.assertRaises(RuntimeError):
                verify_skill_denials({**logs, "Reader0": logs["Reader0"].replace(old, new)})
        for role, log in logs.items():
            with self.assertRaises(RuntimeError):
                verify_skill_denials({**logs, role: log + "\n" + log})

    def test_thunder_landing(self):
        logs = {"server": "Loopback Thunder shrine server descent=192",
                "Reader0": "Loopback Thunder shrine Reader0 landed distance=192 ticks=42",
                "Reader1": "Loopback Thunder shrine Reader1 landed distance=191 ticks=41"}
        verify_thunder_landing(logs)
        for invalid in ("", logs["Reader1"].replace("distance=191", "distance=112"),
                        logs["Reader1"].replace("ticks=41", "ticks=181")):
            with self.assertRaises(RuntimeError):
                verify_thunder_landing({**logs, "Reader1": invalid})

    def test_star_rope(self):
        logs = {"server": "Loopback Star rope server drop=6",
                "Reader0": "Loopback Star rope Reader0 climbed rise=55 ticks=21\nLoopback Star rope Reader0 landed ticks=40\n"
                           "Loopback Star rope Reader0 returned ticks=53 attached=True",
                "Reader1": "Loopback Star rope Reader1 climbed rise=56 ticks=22\nLoopback Star rope Reader1 landed ticks=41\n"
                           "Loopback Star rope Reader1 returned ticks=54 attached=True"}
        verify_star_rope(logs)
        stocked = {**logs, "server": logs["server"] + "\nLoopback Star rope server chest exclusive owner=Reader0\n"
                                                  "Loopback Star rope server chest emptied, released and saved",
                   "server-reload": "Loopback Star rope server reloaded empty chest",
                   "Reader0": logs["Reader0"].replace("attached=True", "attached=False").replace("Loopback Star rope Reader0 returned",
                                                      "Loopback Star rope Reader0 collected 40/20/1\nLoopback Star rope Reader0 returned"),
                   "Reader1": logs["Reader1"].replace("Loopback Star rope Reader1 returned",
                                                      "Loopback Star rope Reader1 opened empty\nLoopback Star rope Reader1 returned")}
        hint = "Loopback Star rope Reader1 read ledger hint for empty chest\n"
        stocked["Reader1-reload"] = stocked["Reader1"].replace("Loopback Star rope Reader1 opened empty", hint + "Loopback Star rope Reader1 opened empty")
        for role in ("Reader0", "Reader1"):
            marker = f"Loopback Star rope {role} "
            outcome = "collected" if role == "Reader0" else "opened"
            stocked[role] = stocked[role].replace(marker + outcome,
                marker + "chest ready\n" + marker + "chest requested\n" + marker + outcome)
        verify_star_rope(stocked, chest=True)
        with self.assertRaises(RuntimeError):
            verify_star_rope({**stocked, "Reader1-reload": stocked["Reader1-reload"].replace(hint, "")}, chest=True)
        for invalid in ({**stocked, "server": logs["server"]}, {**stocked, "Reader1": logs["Reader1"]},
                        {**stocked, "server-reload": ""}, {**stocked, "Reader1-reload": logs["Reader1"]},
                        {**stocked, "Reader1": stocked["Reader1"].replace("opened empty", "collected 40/20/1")},
                        {**stocked, "Reader0": stocked["Reader0"].replace("40/20/1", "39/20/1")}):
            with self.assertRaises(RuntimeError):
                verify_star_rope(invalid, chest=True)
        short = {"server": "Loopback Star rope server drop=2",
                 "Reader0": "Loopback Star rope Reader0 jumped from short drop\nLoopback Star rope Reader0 landed ticks=35\n"
                            "Loopback Star rope Reader0 returned ticks=15 attached=False",
                 "Reader1": "Loopback Star rope Reader1 jumped from short drop\nLoopback Star rope Reader1 landed ticks=36\n"
                            "Loopback Star rope Reader1 returned ticks=16 attached=False"}
        verify_star_rope(short)
        one_tile = {**short, "server": "Loopback Star rope server drop=1"}
        verify_star_rope(one_tile)
        with self.assertRaises(RuntimeError):
            verify_star_rope({**one_tile, "Reader0": one_tile["Reader0"].replace("landed ticks=35", "landed on roof")})
        short_chest = {**stocked, "server": stocked["server"].replace("drop=6", "drop=2").replace("owner=Reader0", "owner=Reader1")}
        for role, log_name in (("Reader0", "Reader0"), ("Reader1", "Reader1"), ("Reader1", "Reader1-reload")):
            entry, landing, returned = short[role].splitlines()
            events = stocked[log_name].splitlines()[2:-1]
            if log_name == "Reader0":
                events[-1] = events[-1].replace("collected 40/20/1", "opened empty")
            elif log_name == "Reader1":
                events[-1] = events[-1].replace("opened empty", "collected 40/20/1")
            short_chest[log_name] = "\n".join([entry, landing, *events, returned])
        verify_star_rope(short_chest, chest=True)
        with self.assertRaises(RuntimeError):
            verify_star_rope({**short_chest, "Reader1-reload": short_chest["Reader1-reload"].replace(
                "opened empty", "collected 40/20/1")}, chest=True)
        with self.assertRaises(RuntimeError):
            verify_star_rope({**short, "Reader1": short["Reader1"].splitlines()[1]})
        with self.assertRaises(RuntimeError):
            verify_star_rope({**short, "server": "Loopback Star rope server drop=0"})
        for invalid in ("", logs["Reader1"].replace("rise=56", "rise=53"),
                        logs["Reader1"].replace("ticks=22", "ticks=1"),
                        logs["Reader1"].replace("returned ticks=54", "returned ticks=241"),
                        logs["Reader1"].replace("attached=True", "attached=False"),
                        "\n".join(logs["Reader1"].splitlines()[:2]),
                        "\n".join(reversed(logs["Reader1"].splitlines()))):
            with self.assertRaises(RuntimeError):
                verify_star_rope({**logs, "Reader1": invalid})

    def test_moonbone_walk(self):
        logs = {"server": "Loopback moonbone route distance=202",
                "Reader0": "Loopback moonbone walk Reader0 leg=in distance=203 ticks=105\n"
                           "Loopback moonbone walk Reader0 leg=out distance=202 ticks=105",
                "Reader1": "Loopback moonbone walk Reader1 leg=in distance=202 ticks=110\n"
                           "Loopback moonbone walk Reader1 leg=out distance=202 ticks=110"}
        verify_cave_walk(logs)
        court_logs = {name: log.replace("moonbone", "heaven court") for name, log in logs.items()}
        verify_cave_walk(court_logs, "heaven court")
        selected = {**court_logs, "server": court_logs["server"] + "\nLoopback heaven court selected=2 at=3211,1434"}
        verify_cave_walk(selected, "heaven court", 2)
        with self.assertRaises(RuntimeError):
            verify_cave_walk(selected, "heaven court", 1)
        with self.assertRaises(RuntimeError):
            verify_cave_walk(court_logs, "heaven court", 2)
        with self.assertRaises(RuntimeError):
            verify_cave_walk({**court_logs, "Reader1": logs["Reader1"]}, "heaven court")
        for change in ("distance=201 ticks=110", "distance=255 ticks=110", "distance=202 ticks=1"):
            with self.assertRaises(RuntimeError):
                verify_cave_walk({**logs, "Reader1": logs["Reader1"].replace(
                    "leg=out distance=202 ticks=110", "leg=out " + change)})
        with self.assertRaises(RuntimeError):
            verify_cave_walk({**logs, "Reader1": logs["Reader1"].replace("leg=out", "leg=in")})

    def test_moonbone_chest(self):
        logs = {"server": "Loopback Moonbone chest server exclusive owner=Reader0\n"
                          "Loopback Moonbone chest server emptied, released and saved",
                "Reader0": "Loopback Moonbone chest Reader0 ready\nLoopback Moonbone chest Reader0 requested\n"
                           "Loopback Moonbone chest Reader0 collected 2/12/30",
                "Reader1": "Loopback Moonbone chest Reader1 ready\nLoopback Moonbone chest Reader1 requested\n"
                           "Loopback Moonbone chest Reader1 opened empty",
                "server-reload": "Loopback Moonbone chest server reloaded empty",
                "Reader1-reload": "Loopback Moonbone chest Reader1 read ledger hint for empty chest\n"
                                  "Loopback Moonbone chest Reader1 opened empty"}
        verify_moonbone_chest(logs)
        for hint in ("", "Loopback Moonbone chest Reader1 read ledger hint for empty chest\n"
                         "Loopback Moonbone chest Reader1 read ledger hint for empty chest"):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**logs, "Reader1-reload": logs["Reader1-reload"].replace(
                    "Loopback Moonbone chest Reader1 read ledger hint for empty chest", hint)})
        for role, line in logs.items():
            for invalid in ("", line + "\n" + line):
                with self.subTest(role=role, invalid=invalid), self.assertRaises(RuntimeError):
                    verify_moonbone_chest({**logs, role: invalid})
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**logs, "Reader0": logs["Reader0"].replace("2/12/30", "2/12/29")})
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**logs, "Reader1": logs["Reader1"].replace("opened empty", "collected 2/12/30")})
        verify_moonbone_chest({**logs, "server": logs["server"].replace("Reader0", "Reader1"),
                               "Reader0": logs["Reader0"].replace("collected 2/12/30", "opened empty"),
                               "Reader1": logs["Reader1"].replace("opened empty", "collected 2/12/30")})
        walked = {**logs, "server": "Loopback Moonbone chest server approach distance=218\n" + logs["server"]}
        for role in ("Reader0", "Reader1"):
            walked[role] = f"Loopback Moonbone chest {role} walked distance=219 ticks=96\n" + logs[role]
        verify_moonbone_chest(walked, walk=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**walked, "Reader0": walked["Reader0"].replace(
                "Loopback Moonbone chest Reader0 walked distance=219 ticks=96",
                "Loopback failure: wipe Reader0 Loopback Moonbone chest approach tiles did not load")},
                walk=True)
        court = {role: log.replace("Moonbone", "Heaven court").replace("2/12/30", "2/20/2")
                 for role, log in walked.items()}
        verify_moonbone_chest(court, walk=True, structure="Heaven court")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**court, "Reader1-reload": court["Reader1-reload"].replace("Heaven court", "Moonbone", 1)},
                                  walk=True, structure="Heaven court")
        furnace = {role: log.replace("Heaven court", "Furnace workshop").replace("2/20/2", "9/10/1")
                   for role, log in court.items()}
        furnace_hint = "Loopback Furnace workshop chest Reader1 read ledger hint for empty chest"
        verify_moonbone_chest(furnace, walk=True, structure="Furnace workshop")
        selected = {**furnace, "server": "Loopback Furnace workshop chest server selected workshop=2\n" + furnace["server"]}
        verify_moonbone_chest(selected, walk=True, structure="Furnace workshop", furnace_index=2)
        for result in (selected, furnace):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest(result, walk=True, structure="Furnace workshop", furnace_index=3)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**furnace, "Reader1-reload": furnace["Reader1-reload"].replace(furnace_hint, "")},
                                  walk=True, structure="Furnace workshop")
        inventory = "bars=3 ore=0 wood=10 recall=1"
        saved_workshop = "Loopback Furnace workshop chest Reader0 saved workshop inventory " + inventory
        reloaded_workshop = "Loopback Furnace workshop chest Reader0 reloaded workshop inventory " + inventory
        smelted = {**furnace, "Reader0": furnace["Reader0"] + "\n" + saved_workshop,
                   "smelter-reload": furnace["Reader1-reload"].replace("Reader1", "Reader0") + "\n" + reloaded_workshop}
        verify_moonbone_chest(smelted, walk=True, structure="Furnace workshop", smelt=True)
        forged = {role: log.replace(inventory, "bars=2 ore=0 wood=10 recall=1 chain=15")
                  for role, log in smelted.items()}
        verify_moonbone_chest(forged, walk=True, structure="Furnace workshop", smelt=True, smith=True)
        for wrong in ("bars=3 ore=0 wood=10 recall=1 chain=15", "bars=2 ore=0 wood=10 recall=1 chain=14", inventory):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**forged, "smelter-reload": forged["smelter-reload"].replace(
                    "bars=2 ore=0 wood=10 recall=1 chain=15", wrong)},
                    walk=True, structure="Furnace workshop", smelt=True, smith=True)
        for incorrect in ("bars=2", "ore=3", "wood=9", "recall=0"):
            field = incorrect.split("=")[0]
            original = next(entry for entry in inventory.split() if entry.startswith(field + "="))
            wrong = smelted["smelter-reload"].replace(original, incorrect)
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**smelted, "smelter-reload": wrong},
                                      walk=True, structure="Furnace workshop", smelt=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**furnace, "Reader0": furnace["Reader0"].replace("9/10/1", "8/10/1")},
                                  walk=True, structure="Furnace workshop")
        sect = {role: log.replace("Heaven court", "Sect ruin").replace("2/20/2", "10/2/2/10")
                for role, log in court.items()}
        sect_hint = "Loopback Sect ruin chest Reader1 read ledger hint for empty chest"
        sect["server"] = "Loopback Sect ruin chest server bundle=10/2/2/10\n" + sect["server"]
        verify_moonbone_chest(sect, walk=True, structure="Sect ruin")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**sect, "Reader1-reload": sect["Reader1-reload"].replace(sect_hint, "")},
                                  walk=True, structure="Sect ruin")
        restored = "Loopback Sect ruin chest Reader0 reloaded sect inventory 10/2/2/10"
        sect_stock = {**sect, "Reader0": sect["Reader0"] + "\nLoopback Sect ruin chest Reader0 saved sect inventory 10/2/2/10",
                      "sect-reload": sect["Reader1-reload"].replace("Reader1", "Reader0") + "\n" + restored}
        verify_moonbone_chest(sect_stock, walk=True, structure="Sect ruin", sect_stock=True)
        for wrong in ("", restored.replace("Reader0", "Reader1"), restored.replace("10/2/2/10", "9/2/2/10")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**sect_stock, "sect-reload": sect_stock["sect-reload"].replace(restored, wrong)},
                                      walk=True, structure="Sect ruin", sect_stock=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({role: log.replace("10/2/2/10", "11/2/2/10") for role, log in sect.items()},
                                  walk=True, structure="Sect ruin")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**sect, "Reader0": sect["Reader0"].replace("10/2/2/10", "6/2/2/10")},
                                  walk=True, structure="Sect ruin")
        garden = {role: log.replace("Heaven court", "Greenwood garden").replace("2/20/2", "2/2/2")
                  for role, log in court.items()}
        hint = "Loopback Greenwood garden chest Reader1 read ledger hint for empty chest"
        verify_moonbone_chest(garden, walk=True, structure="Greenwood garden")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**garden, "Reader1-reload": garden["Reader1-reload"].replace(hint, "")},
                                  walk=True, structure="Greenwood garden")
        unwalked = garden["Reader0"].split("\n", 1)[1]
        with self.assertRaisesRegex(RuntimeError, "Invalid Moonbone chest walk on Reader0"):
            verify_moonbone_chest({**garden, "Reader0": unwalked}, walk=True, structure="Greenwood garden")
        brewed = "Loopback Greenwood garden chest Reader0 brewed 2 regeneration potions at bottle station"
        saved = "Loopback Greenwood garden chest Reader0 saved brewing inventory"
        reloaded = "Loopback Greenwood garden chest Reader0 reloaded brewing inventory potions=2 ingredients=0"
        brewing = {**garden, "Reader0": "\n".join((garden["Reader0"], brewed, saved)),
                   "brewer-reload": garden["Reader1-reload"].replace("Reader1", "Reader0") + "\n" + reloaded}
        verify_moonbone_chest(brewing, walk=True, structure="Greenwood garden", brew=True)
        right = {**brewing, "server": "Loopback Greenwood garden chest server entrance=right\n" + brewing["server"]}
        verify_moonbone_chest(right, walk=True, structure="Greenwood garden", brew=True, greenwood_right=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest(brewing, walk=True, structure="Greenwood garden", brew=True, greenwood_right=True)
        for wrong in ("", brewed.replace("2 regeneration", "3 regeneration")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**brewing, "Reader0": "\n".join((garden["Reader0"], wrong, saved))},
                                      walk=True, structure="Greenwood garden", brew=True)
        for wrong in ("", reloaded.replace("potions=2", "potions=1"),
                      reloaded.replace("ingredients=0", "ingredients=1"), reloaded.replace("Reader0", "Reader1")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**brewing, "brewer-reload": brewing["brewer-reload"].replace(reloaded, wrong)},
                                      walk=True, structure="Greenwood garden", brew=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**garden, "Reader0": garden["Reader0"].replace("2/2/2", "2/2/1")},
                                  walk=True, structure="Greenwood garden")
        shallow = {role: log.replace("Heaven court", "Shallow chamber").replace("2/20/2", "12/25/1")
                   for role, log in court.items()}
        shallow_hint = "Loopback Shallow chamber chest Reader1 read ledger hint for empty chest"
        verify_moonbone_chest(shallow, walk=True, structure="Shallow chamber")
        contest = {**shallow, "server": shallow["server"].replace("emptied, released and saved",
                                                                  "confirmed one mined cell and empty chest")
                   + "\nLoopback Shallow chamber chest server emptied, released and saved",
                   "server-reload": shallow["server-reload"] + "\nLoopback Shallow chamber chest server reloaded mined cell"}
        for name, stones in (("Reader0", 0), ("Reader1", 1)):
            prefix = f"Loopback Shallow chamber chest {name}"
            contest[name] += (f"\n{prefix} mine ready\n{prefix} struck intact ore\n{prefix} contested stones={stones}"
                              f"\n{prefix} saved mining inventory stones={stones}")
            contest[name + "-reload"] = (f"{prefix} read ledger hint for empty chest\n"
                                          f"{prefix} opened empty\n{prefix} confirmed mined cell after restart"
                                          f"\n{prefix} reloaded mining inventory stones={stones}")
        verify_moonbone_chest(contest, walk=True, structure="Shallow chamber", contest=True, mine=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**contest, "Reader1-reload": contest["Reader1-reload"].replace(shallow_hint + "\n", "")},
                                  walk=True, structure="Shallow chamber", contest=True, mine=True)
        for altered in (contest["Reader0"].replace("stones=0", "stones=1"),
                        contest["Reader0"].replace("struck intact ore", "missing strike")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**contest, "Reader0": altered}, walk=True, structure="Shallow chamber", contest=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**contest, "Reader0-reload": contest["Reader0-reload"].replace("stones=0", "stones=1")},
                                  walk=True, structure="Shallow chamber", contest=True, mine=True)
        mined = {**shallow, "Reader0": shallow["Reader0"] + "\nLoopback Shallow chamber chest Reader0 mined and picked up 1 stone",
                 "server-reload": shallow["server-reload"] + "\nLoopback Shallow chamber chest server reloaded mined cell",
                 "miner-reload": "Loopback Shallow chamber chest Reader0 read ledger hint for empty chest\n"
                                 "Loopback Shallow chamber chest Reader0 opened empty\n"
                                 "Loopback Shallow chamber chest Reader0 confirmed mined cell after restart\n"
                                 "Loopback Shallow chamber chest Reader0 reloaded mining inventory stones=1"}
        mined["Reader0"] += "\nLoopback Shallow chamber chest Reader0 saved mining inventory stones=1"
        verify_moonbone_chest(mined, walk=True, structure="Shallow chamber", mine=True)
        right = {**mined, "server": "Loopback Shallow chamber chest server entrance=right\n" + mined["server"]}
        verify_moonbone_chest(right, walk=True, structure="Shallow chamber", mine=True, shallow_right=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest(mined, walk=True, structure="Shallow chamber", mine=True, shallow_right=True)
        for missing in ("Reader0", "server-reload"):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**mined, missing: shallow[missing]}, walk=True, structure="Shallow chamber", mine=True)
        for invalid in (mined["miner-reload"].replace("Reader0", "Reader1"),
                        mined["miner-reload"].replace("stones=1", "stones=0")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**mined, "miner-reload": invalid}, walk=True, structure="Shallow chamber", mine=True)
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**shallow, "Reader0": shallow["Reader0"].replace("12/25/1", "12/25/2")},
                                  walk=True, structure="Shallow chamber")
        thunder = {role: log.replace("Heaven court", "Thunder shrine").replace("2/20/2", "2/2/30")
                   for role, log in court.items()}
        for name in ("Reader0", "Reader1"):
            thunder[name] = f"Loopback Thunder shrine chest {name} landed distance=192 ticks=34\n" + thunder[name]
        verify_moonbone_chest(thunder, walk=True, structure="Thunder shrine")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**thunder, "Reader1": thunder["Reader1"].replace("landed distance=192", "landed distance=112")},
                                  walk=True, structure="Thunder shrine")
        with self.assertRaises(RuntimeError):
            verify_moonbone_chest({**court, "Reader0": court["Reader0"].replace("2/20/2", "2/12/30")},
                                  walk=True, structure="Heaven court")
        verify_moonbone_chest({role: log.replace("distance=218", "distance=682")
                               .replace("distance=219 ticks=96", "distance=683 ticks=330")
                               for role, log in walked.items()}, walk=True)
        for invalid in (logs["Reader1"], walked["Reader1"].replace("distance=219", "distance=217"),
                        walked["Reader1"].replace("ticks=96", "ticks=1")):
            with self.assertRaises(RuntimeError):
                verify_moonbone_chest({**walked, "Reader1": invalid}, walk=True)

    def test_tide(self):
        logs = {}
        for role in ("server", "Reader0", "Reader1"):
            lines = []
            for step, wave in enumerate((1, 1, 1, 1, 2, 3, 0, 1, 0)):
                kills = 5 if step in (1, 2, 3) else 0
                lines.append(f"Loopback tide {role} step={step} wave={wave} kills={kills} "
                             f"paused={step == 2} pearls={int(step == 8)} seeds={5 if step == 8 else 0} pills={2 if step == 8 else 0} stoneReward={20 if step == 8 else 0}")
            logs[role] = "\n".join(lines)
            logs[role] += f"\nLoopback tide natural spawn {role}"
            logs[role] += "\n" + f"Loopback tide pickup {role} collector=1,5,2,20 observer=0,0,0,0 slots=2,4,5,7"
        natural_kills = "".join(f"\nLoopback tide natural kill server count={i}" for i in range(1, 85))
        logs["server"] += natural_kills
        natural_logs = {}
        for role, content in logs.items():
            final = f"Loopback tide {role} step=8"
            before = f"Loopback tide {role} step=8 wave=3 kills=23 paused=False pearls=0 seeds=0 pills=0 stoneReward=0"
            natural_logs[role] = content.replace(final, before + "\n" + final.replace("step=8", "step=9"))
        natural_logs["server"] += "\nLoopback tide full run ticks=6000 kills=53"
        verify_tide(natural_logs, natural=True)
        with self.assertRaises(RuntimeError):
            verify_tide({**natural_logs, "server": natural_logs["server"].replace("ticks=6000", "ticks=14401")}, natural=True)
        with self.assertRaises(RuntimeError):
            verify_tide({**natural_logs, "server": natural_logs["server"].replace("count=84", "count=83")}, natural=True)
        verify_tide({role: text.replace(f"\nLoopback tide natural spawn {role}", "").replace(natural_kills, "") for role, text in logs.items()})
        for old, new in (("paused=True", "paused=False"), ("natural spawn", "missing spawn"), ("kills=5", "kills=6"),
                         ("step=6 wave=0", "step=6 wave=3"), ("step=7", "missing"),
                         ("seeds=5", "seeds=10"), ("pills=2", "pills=0"), ("stoneReward=20", "stoneReward=40"), ("slots=2,4,5,7", "slots=2,4,5,8"), ("slots=2,4,5,7", "slots=2,4,5,5"), ("observer=0,0,0,0", "observer=1,0,0,0"), ("pearls=1", "pearls=2"), ("pearls=0", "pearls=1")):
            with self.subTest(new=new), self.assertRaises(RuntimeError):
                verify_tide({**natural_logs, "Reader0": natural_logs["Reader0"].replace(old, new)}, natural=True)
        with self.assertRaises(RuntimeError):
            verify_tide({**natural_logs, "server": natural_logs["server"] * 2}, natural=True)

    def test_session_reload(self):
        logs = {"Reader1": "Loopback session saved skill=1170 array=450 weakness=3570 ward=150 revision=17"}
        for name in ("server", "Reader0", "Reader1"):
            logs["return" if name == "Reader1" else name] = (
                f"Loopback session restored {name} skill=1140 array=420 weakness=3540 ward=0 revision=0")
        verify_session_reload(logs)
        delayed = logs["Reader0"].replace("1140 array=420 weakness=3540", "851 array=132 weakness=3270")
        verify_session_reload({**logs, "Reader0": delayed})
        for role, old, new in (("server", "1140", "1171"), ("Reader0", "420", "0"),
                               ("Reader0", "1140", "1100"), ("server", "420", "400"),
                               ("return", "3540", "0"), ("return", "ward=0", "ward=1"),
                               ("server", "revision=0", "revision=17"), ("Reader1", "ward=150", "ward=0")):
            with self.subTest(role=role, new=new), self.assertRaises(RuntimeError):
                verify_session_reload({**logs, role: logs[role].replace(old, new)})
        for role in logs:
            for invalid in ("", logs[role] * 2):
                with self.assertRaises(RuntimeError):
                    verify_session_reload({**logs, role: invalid})

    def test_paid_skills(self):
        logs = {role: f"Loopback paid {role} ids=0,1,2,0,1,2"
                for role in ("server", "Reader0", "Reader1")}
        for owner, energy in enumerate((491, 482)):
            role = f"Reader{owner}"
            logs[role] += (f"\nLoopback input {role} step=0 available=True owner={owner}"
                           f"\nLoopback payment {role} owner={owner} energy={energy} cooldown=1200")
        verify_paid_skills(logs)
        for old, new in (("491", "482"), ("491", "492"), ("1200", "1199"), ("0,1,2", "0,0,2"),
                         ("0,1,2", "0,1,3"), ("0,1,2", "0,1"), ("payment", "missing")):
            with self.subTest(new=new), self.assertRaises(RuntimeError):
                verify_paid_skills({**logs, "Reader0": logs["Reader0"].replace(old, new)})
        with self.assertRaises(RuntimeError):
            verify_paid_skills({**logs, "Reader1": logs["Reader1"] + "\n" + logs["Reader1"]})

    def test_native_ammo(self):
        logs = {}
        for role in ("server", "Reader0", "Reader1"):
            lines = []
            for step, ids in enumerate(("0,1", "2,3", "-1,4", "-1,-1")):
                if role != "server":
                    lines.append(f"Loopback input {role} step={step} available={step < 2 + int(role[-1])} owner={role[-1]}")
                wood = "1,0" if step == 0 else "0,0"
                lines.append(f"Loopback ammo result {role} step={step} ids={ids} wood={wood}")
            logs[role] = "\n".join(lines)
        verify_ammo(logs)
        verify_ammo({"server": logs["server"],
                     "Reader0": logs["Reader1"].replace("Reader1", "Reader0"),
                     "Reader1": logs["Reader0"].replace("Reader0", "Reader1")})
        first = logs["Reader1"].splitlines()[0]
        for old, new in (("ids=0,1", "ids=-1,1"), ("ids=2,3", "ids=2,4"),
                         ("ids=-1,-1", "ids=-1,0"), ("wood=1,0", "wood=0,1"),
                         ("ids=-1,4", "ids=4,-1"), ("owner=1", "owner=0"),
                         ("result Reader1 step=1", "missing"), ("available=False", "available=True"),
                         (first, first + "\n" + first)):
            with self.subTest(new=new), self.assertRaises(RuntimeError):
                verify_ammo({**logs, "Reader1": logs["Reader1"].replace(old, new)})

    def test_commission_recovery(self):
        for loaded, partial, drained, owner, amounts in (
                (False, False, False, 1, "0,0"), (True, False, False, 0, "10,3"),
                (False, True, False, 1, "4,0"), (True, True, False, 0, "10,3"),
                (True, True, True, 1, "10,3")):
            logs = {name: f"Loopback recovery ready {name} owner={owner}\n"
                          f"Loopback recovery complete {name} owner={owner} rewards={amounts} rep=18"
                    for name in ("server", "Reader0", "Reader1")}
            previews = {role: f"Loopback recovery preview {role} shown={visible}"
                        for role, visible in (("Reader0", False), ("Reader1", not drained))}
            if loaded:
                for role, preview in previews.items():
                    logs[role] += "\n" + preview
            verify_recovery(logs, loaded, partial, drained)
            for old, new in ((f"owner={owner}", f"owner={1-owner}"), ("rep=18", "rep=26"),
                             (f"rewards={amounts}", "rewards=10,2"), (f"rewards={amounts}", "rewards=14,3"),
                             (f"rewards={amounts}", "rewards=6,3"), ("complete", "missing")):
                with self.subTest(loaded=loaded, new=new), self.assertRaises(RuntimeError):
                    verify_recovery({**logs, "Reader1": logs["Reader1"].replace(old, new)}, loaded, partial, drained)
            with self.assertRaises(RuntimeError):
                verify_recovery({**logs, "server": logs["server"] * 2}, loaded, partial, drained)
            for role in ("Reader0", "Reader1", "server"):
                visible = role == "Reader1" and not drained
                preview = f"Loopback recovery preview {role} shown={visible}"
                invalid = [logs[role] + "\n" + preview]
                if loaded and role != "server":
                    invalid.extend((logs[role].replace(preview, ""),
                                    logs[role].replace(preview, f"Loopback recovery preview {role} shown={not visible}")))
                for report in invalid:
                    with self.subTest(loaded=loaded, drained=drained, role=role, report=report), self.assertRaises(RuntimeError):
                        verify_recovery({**logs, role: report}, loaded, partial, drained)

    def test_commission_race(self):
        contracts = [("HerbSectApprentice", 8, "10,3"), ("WanderingArtificer", 8, "10,3"),
                     ("TribulationObserver", 12, "8,3"), ("ArchiveScrollSpirit", 16, "2,1"),
                     ("FallenHeavenMessenger", 24, "6,1"), ("HerbSectApprentice", 12, "5,3"),
                     ("WanderingArtificer", 16, "2,6"), ("TribulationObserver", 18, "3,4"),
                     ("ArchiveScrollSpirit", 24, "4,6"), ("FallenHeavenMessenger", 30, "8,6")]
        bosses = ("garden_warden", "black_furnace_iron_golem", "thunder_marsh_jiao", "formless_sword_soul",
                  "heaven_tablet_guardian", "greenwood_medicine_king_echo", "formless_sword_soul",
                  "broken_heaven_inspector", "moonbone_immortal", "old_heaven_dao_core")
        before = (10, 28, 54, 90, 142, 190, 202, 254, 332, 436)
        logs = {}
        for role in ("server", "Reader0", "Reader1"):
            rows = []
            for i, (name, gain, reward) in enumerate(contracts):
                pair = f"{reward}/0,0" if i % 2 == 0 else f"0,0/{reward}"
                rows.append(f"Loopback visit {role} step={i} npc={10+i}")
                if i >= 5:
                    stage = (5, 5, 6, 7, 7)[i - 5]
                    rows.append(f"Loopback blocked {role} step={i} stage={stage-1}")
                    rows.append(f"Loopback unlocked {role} step={i} stage={stage}")
                prior = before[i-1] + contracts[i-1][1] if i else 0
                rows.append(f"Loopback gate {role} step={i} boss={bosses[i]} shared={i == 6} rep={prior}")
                rows.append(f"Loopback defeated {role} step={i} rep={before[i]}")
                if role != "server":
                    rows.append(f"Loopback settled {role} step={i}")
                rows.append(f"Loopback commission {role} step={i} contact={name} rep={before[i]},{before[i]+gain} rewards={pair}")
            logs[role] = "\n".join(rows)
        verify_commissions(logs)
        for old, new in (("rep=10,18", "rep=10,26"), ("10,3/0,0", "10,3/10,3"),
                         ("shared=True", "shared=False"), ("boss=garden_warden", "boss=wrong"),
                         ("step=6 rep=202", "step=6 rep=226"), ("step=7 boss", "missing"),
                         ("shared=False rep=18", "shared=False rep=19"),
                         ("0,0/10,3", "0,3/10,0"), ("6,1/0,0", "0,0/0,0"),
                         ("step=5 stage=4", "step=5 stage=5"), ("step=9 stage=7", "step=9 stage=8"),
                         ("step=7 stage=5", "missing"), ("0,0/8,6", "8,6/8,6"), ("rep=436,466", "rep=436,496"),
                         ("step=3 contact", "step=2 contact"), ("step=4 npc", "missing")):
            with self.subTest(new=new), self.assertRaises(RuntimeError):
                verify_commissions({k: v.replace(old, new, 1) for k, v in logs.items()})
        for old, new in (("npc=11", "npc=12"), ("10,3/0,0", "0,0/10,3"), ("settled Reader1 step=2", "missing")):
            with self.assertRaises(RuntimeError):
                verify_commissions({**logs, "Reader1": logs["Reader1"].replace(old, new, 1)})

    def test_array_handoff(self):
        logs = {key: "" for key in ("server", "Reader0", "Reader1", "Reader2", "return")}
        for i, item in enumerate(("GreenwoodMedicineCauldron", "ThunderTalismanArrayPlate", "GreenwoodArrayPlate")):
            peer = "Reader2" if i == 1 else "Reader1"
            for name in ("server", "Reader0", peer):
                key = "return" if i == 2 and name == peer else name
                logs[key] += f"Loopback clean array {name} step={i} slot=1 peer={peer}\n"
                logs[key] += f"Loopback cast {name} step={i} item={item} ids=3,4 cost={0 if name == 'server' else 6} array=True\n"
                if i < 2 and name != peer:
                    logs[key] += f"Loopback departure {name} step={i} owner=1 disconnect=True delta=0 survivor=3\n"
            for owner in range(2):
                logs["server"] += f"Loopback observed server {item} owner={owner} pos=X step={i} id={3+owner} type={100+i}\n"
                logs["server"] += f"Loopback trace server step={i} event=spawn owner={owner} id={3+owner} type={100+i}\n"
        verify_array_handoff(logs)
        with self.assertRaises(RuntimeError):
            verify_array_handoff({**logs, "server": logs["server"] +
                                  "Loopback trace server step=1 event=spawn owner=0 id=3 type=100\n"})
        for key, old, new in (("return", "slot=1", "slot=0"), ("Reader2", "peer=Reader2", "peer=Reader1"),
                              ("Reader0", "survivor=3", "survivor=4"), ("server", "delta=0", "delta=16"),
                              ("Reader1", "cost=6", "cost=0"), ("return", "ids=3,4", "ids=4,3"),
                              ("server", "owner=1", "owner=0"), ("Reader2", "step=1", "step=2")):
            with self.subTest(key=key, new=new), self.assertRaises(RuntimeError):
                verify_array_handoff({**logs, key: logs[key].replace(old, new, 1)})

    def test_array_departures(self):
        logs = {}
        for role in ("server", "Reader0", "Reader1"):
            rows = []
            for i, name in enumerate(("GreenwoodArrayPlate", "GreenwoodMedicineCauldron",
                                      "ThunderTalismanArrayPlate", "GreenwoodArrayPlate")):
                rows.append(f"Loopback cast {role} step={i} item={name} ids=2,5 cost={0 if role == 'server' else 8} array=True")
                if role != "Reader1" or i != 3:
                    rows.append(f"Loopback departure {role} step={i} owner={i % 2} disconnect={i == 3} "
                                f"delta={-1 if role == 'Reader0' else 1} survivor={2 if i % 2 else 5}")
                if i < 3:
                    rows.append(f"Loopback clocks {role} step={i} dead=600 skill=1100,470 weak=1790,1760 ward=0")
                    rows.append(f"Loopback recovered {role} step={i} owner={i % 2} frozen=400 elapsed=401")
            logs[role] = "\n".join(rows)
        verify_array_exit(logs)
        for role, old, new in (("server", "delta=1", "delta=16"), ("Reader0", "delta=-1", "delta=-16"),
                               ("server", "1100,470", "1100,1100"), ("Reader1", "ward=0", "ward=30"),
                               ("server", "1790,1760", "1790,1160"), ("Reader0", "clocks Reader0 step=1", "missing"),
                               ("server", "elapsed=401", "elapsed=402"), ("Reader0", "elapsed=401", "elapsed=436"),
                               ("Reader1", "frozen=400", "frozen=0"), ("server", "recovered server step=2", "missing"),
                               ("Reader1", "frozen=400 elapsed=401", "frozen=300 elapsed=301"),
                               ("Reader1", "owner=0", "owner=1"), ("Reader0", "disconnect=True", "disconnect=False"),
                               ("Reader1", "cost=8", "cost=0"), ("server", "survivor=5", "survivor=2"),
                               ("Reader0", "departure Reader0 step=3", "missing"), ("Reader1", "ids=2,5", "ids=5,2")):
            with self.subTest(role=role, new=new), self.assertRaises(RuntimeError):
                verify_array_exit({**logs, role: logs[role].replace(old, new, 1)})

    def test_cast_trace(self):
        logs = {role: "\n".join(
            f"Loopback observed {role} Test owner={i} pos={{X:1 Y:2}} step=0 id={i} type=7 tick={tick}"
            for i in range(2)) for role, tick in (("server", 20), ("Reader0", 4), ("Reader1", 6))}
        spawn = "Loopback trace server step=0 event=spawn owner=0 id=0 type=7 tick=20"
        logs["server"] += "\n" + spawn + "\n" + spawn.replace("owner=0 id=0", "owner=1 id=1")
        logs["server"] += "\nLoopback cast server step=0 item=Test ids=0,1 cost=0 array=False"
        verify_cast_trace(logs)
        for role, old, new in (("server", spawn, ""), ("server", spawn, spawn + "\n" + spawn),
                               ("server", spawn, spawn.replace("tick=20", "tick=21")),
                               ("server", "ids=0,1", "ids=1,0"), ("Reader0", "type=7", "type=8"),
                               ("Reader1", "owner=1", "owner=0"), ("Reader1", "id=0", "id=1")):
            with self.subTest(role=role, new=new), self.assertRaises(RuntimeError):
                verify_cast_trace({**logs, role: logs[role].replace(old, new, 1)})

    def test_array_cycles(self):
        items = ["GreenwoodArrayPlate", "GreenwoodMedicineCauldron", "ThunderTalismanArrayPlate"] * 2
        logs = {}
        for role in ("server", "Reader0", "Reader1"):
            logs[role] = "\n".join(
                f"Loopback field {role} step={i} lifetime={life},{life} cooldown=480\n"
                f"Loopback cast {role} step={i} item={name} ids=1,2 cost={0 if role == 'server' else 13} array=True"
                for i, (name, life) in enumerate(zip(items, [300, 300, 240] * 2)))
        logs["server"] += "".join(f"\nLoopback replay rejected step={i} owners=2" for i in range(6))
        for role, identity in (("Reader0", 1), ("Reader1", 2)):
            logs[role] += "".join(f"\nLoopback removal probe {role} step={i} id={identity}" for i in range(6))
        verify_casts(logs, arrays=True)
        for bad in ("step=4 id=1", "step=5 id=2", "missing"):
            with self.assertRaises(RuntimeError):
                verify_casts({**logs, "Reader0": logs["Reader0"].replace("step=5 id=1", bad)}, arrays=True)
        for bad in ("owners=1", "owners=0"):
            with self.assertRaises(RuntimeError):
                verify_casts({**logs, "server": logs["server"].replace("owners=2", bad, 1)}, arrays=True)
        departures = {}
        for role, log in logs.items():
            for i, life in enumerate([300, 300, 240] * 2):
                pair = (120, life) if i % 2 == 0 else (life, 120)
                log = log.replace(f"step={i} lifetime={life},{life}", f"step={i} lifetime={pair[0]},{pair[1]}")
                if role == "server":
                    log += f"\nLoopback range step={i} owner={i % 2} distance=1800"
            departures[role] = log
        verify_casts(departures, arrays=True, array_range=True)
        for role, old, new in (("server", "distance=1800", "distance=1600"), ("server", "owner=1", "owner=0"),
                               ("server", "range step=5", "range step=4"), ("Reader0", "120,300", "300,120"),
                               ("Reader1", "240,120", "120,120"), ("Reader1", "120,300", "146,300")):
            with self.subTest(role=role, new=new), self.assertRaises(RuntimeError):
                verify_casts({**departures, role: departures[role].replace(old, new, 1)}, arrays=True, array_range=True)
        for old, new in (("300,300", "298,300"), ("240,240", "240,300"), ("480", "350"),
                         ("array=True", "array=False"), ("step=5", "step=4"), (items[0], items[1])):
            with self.assertRaises(RuntimeError):
                verify_casts({**logs, "server": logs["server"].replace(old, new, 1)}, arrays=True)

    def test_concurrent_spirit_casts(self):
        logs = {role: "\n".join(f"Loopback cast {role} step={i} item=Cast{i} ids=2,3 "
                                f"cost={0 if role == 'server' else 5} array={i < 3}" for i in range(18))
                for role in ("server", "Reader0", "Reader1")}
        verify_casts(logs)
        repeated = {role: "\n".join(line.replace(f"step={i} ", f"step={i + offset} ")
                                    for offset in (0, 18, 36) for i, line in enumerate(log.splitlines()))
                    for role, log in logs.items()}
        verify_casts(repeated, stress=True)
        for old, new in (("step=18 ", "step=0 "), ("step=36 item=Cast0", "step=36 item=Cast1"),
                         ("step=53 ", ""), ("array=True", "array=False")):
            with self.assertRaises(RuntimeError):
                verify_casts({role: log.replace(old, new, 1) for role, log in repeated.items()}, stress=True)
        for old, new in (("step=0 ", "step=1 "), ("ids=2,3", "ids=3,2"), ("cost=5", "cost=0"),
                         ("array=True", "array=False"), ("item=Cast0 ", "item=Cast2 "), ("step=0 ", "")):
            with self.assertRaises(RuntimeError):
                verify_casts({**logs, "Reader1": logs["Reader1"].replace(old, new, 1)})

    def test_contested_summons(self):
        from pathlib import Path
        items = sorted(p.stem for p in (Path(__file__).resolve().parents[1] / "Content/Items/BossSummons").glob("Summon*.cs"))
        items.append("SpiritVeinIncense")
        for winner in ("1,2", "2,1"):
            logs = {role: "\n".join(f"Loopback summons {role} step={i} item={item} "
                                    f"stacks={winner if i == 11 else '2,2'} bosses={int(i == 11)}"
                                    for i, item in enumerate(items))
                    for role in ("server", "Reader0", "Reader1")}
            verify_summons(logs)
            unlocked = {k: v.replace("2,2 bosses=0", winner + " bosses=1") for k, v in logs.items()}
            verify_summons(unlocked, unlocked=True)
            final = {role: "\n".join(line.replace(winner, "0,1" if i % 2 == 0 else "1,0")
                                      for i, line in enumerate(log.splitlines()))
                     for role, log in unlocked.items()}
            verify_summons(final, unlocked=True, last=True)
            for wrong in ("0,0", "1,1", "1,0", "1,2"):
                with self.assertRaises(RuntimeError):
                    verify_summons({k: v.replace("0,1", wrong, 1) for k, v in final.items()},
                                   unlocked=True, last=True)
            with self.assertRaises(RuntimeError):
                verify_summons(final, unlocked=True)
            with self.assertRaises(RuntimeError):
                verify_summons(logs, unlocked=True)
            with self.assertRaises(RuntimeError):
                verify_summons(unlocked)
            with self.assertRaises(RuntimeError):
                verify_summons({**unlocked, "Reader0": unlocked["Reader0"].replace(winner, "1,1", 1)}, unlocked=True)
            for old, new in (("step=0 ", "step=1 "), ("2,2", "1,2"), ("bosses=1", "bosses=2"),
                             (winner, winner[::-1]), (winner, "1,1"), (items[0], items[1])):
                with self.assertRaises(RuntimeError):
                    verify_summons({**logs, "Reader0": logs["Reader0"].replace(old, new)})

    def test_warning_frame_edges(self):
        for zoom in (1, 2):
            def sample(center, half):
                return lambda pos: (40, 180, 180) if center - half <= pos[0] < center + half else (65, 140, 145)
            self.assertEqual(verify_warning_pixels(sample(200, 9 * zoom), 200, 300, zoom), 18 * zoom)
            for center, half in ((200, 0), (210, 9 * zoom), (200, 7 * zoom), (200, 11 * zoom)):
                with self.assertRaises(RuntimeError):
                    verify_warning_pixels(sample(center, half), 200, 300, zoom)

    def test_offscreen_warning(self):
        for zoom in (1, 2):
            def sample(height):
                return lambda p: ((0, 89, 89) if 200 - 9 * zoom <= p[0] < 200 + 9 * zoom
                                  and p[1] >= 720 - height * zoom else (0, 0, 0))
            self.assertEqual(verify_warning_pixels(sample(32), 200, 720, zoom, edge_view=True), 18 * zoom)
            for height in (0, 29, 35, 100):
                with self.assertRaises(RuntimeError):
                    verify_warning_pixels(sample(height), 200, 720, zoom, edge_view=True)

    def test_ambient_warning_and_strike(self):
        logs = {role: (f"Loopback ambient warning {role} id=0 owner=0 x=300.5 life=35\n"
                       f"Loopback ambient bolt {role} id=1 delay=35\n"
                       f"Loopback ambient complete {role} loss={80 if role == 'Reader1' else 0}")
                for role in ("server", "Reader0", "Reader1")}
        verify_ambient(logs)
        covered = {role: log.replace("loss=80", "loss=0") +
                   f"\nLoopback ambient roof {role} gap={18 if role == 'server' else 54}"
                   for role, log in logs.items()}
        verify_ambient(covered, roof=True)
        for role, old, new in (("server", "gap=18", "gap=19"), ("Reader0", "gap=54", "gap=55"),
                               ("Reader1", "gap=54", "gap=-1"), ("Reader1", "loss=0", "loss=1"),
                               ("Reader0", "roof", "missing")):
            with self.assertRaises(RuntimeError):
                verify_ambient({**covered, role: covered[role].replace(old, new)}, roof=True)
        for role, old, new in (("Reader0", "loss=0", "loss=10"), ("Reader1", "loss=80", "loss=0"),
                               ("Reader1", "300.5", "301.5"), ("server", "delay=35", "delay=34"),
                               ("Reader0", "id=1", "id=2"), ("Reader1", "life=35", "life=0")):
            with self.assertRaises(RuntimeError):
                verify_ambient({**logs, role: logs[role].replace(old, new)})

    def test_late_trial_needs_three_live_synchronized_timers(self):
        verify_late_timers([3203, 3212, 3212])
        verify_late_timers([1, 61, 60])
        for duration in (1560, 2520, 3300, 4680):
            verify_late_timers([duration - 1] * 3, duration)
            with self.assertRaises(RuntimeError):
                verify_late_timers([duration - 1, duration, duration - 1], duration)
        for samples in ([], [30, 30], [0, 1, 1], [4680, 4679, 4678], [120, 120, 181]):
            with self.assertRaises(RuntimeError):
                verify_late_timers(samples)

    def test_trial_progress_and_server_clock(self):
        log = "\n".join(f"Loopback progression cleared server stage={stage} masks={mask},{mask} ticks={ticks}"
                        for stage, (mask, ticks) in enumerate(zip((8, 24, 56, 120, 248, 504),
                                                                  (1560, 1800, 2520, 3300, 4440, 4680)), 3))
        for ticks in (4395, 4485):
            verify_trial_history(log.replace("4440", str(ticks)), "server")
        for bad in (log.replace("4440", "4394"), log.replace("4440", "4486"),
                    log.replace("504,504", "504,248"), log.replace("stage=6", "stage=7"),
                    log.split("\n", 1)[1], log + "\n" + log):
            with self.assertRaises(RuntimeError):
                verify_trial_history(bad, "server")

    def test_master_monument_is_shared(self):
        def reports(role, amounts):
            return "\n".join(f"Loopback monument {role} Boss {attempt} held={held}"
                             for attempt, held in zip(("both", "solo0", "solo1"), amounts))

        def check(left, right, master=True):
            verify_monuments({"Reader0": reports("Reader0", left), "Reader1": reports("Reader1", right)},
                             ["Boss"], master)

        check([1, 1, 2], [0, 1, 1])
        check([0, 0, 0], [1, 2, 3])
        check([0, 0, 0], [0, 0, 0], False)
        for left, right, master in (([1, 1, 2], [1, 1, 1], True), ([0, 1, 1], [0, 1, 2], True),
                                    ([1, 0, 1], [0, 2, 2], True), ([1, 2], [0, 0, 1], True),
                                    ([0, 0, 1], [0, 0, 0], False)):
            with self.assertRaises(RuntimeError):
                check(left, right, master)

    def test_repeat_kills_and_spectator_exclusion(self):
        bosses = [f"Boss{i}" for i in range(12)]
        reputations = (5, 15, 25, 37, 55, 73, 97, 121, 157, 193, 253, 333)
        for role in ("server", "Reader0", "Reader1"):
            rows = []
            for i, reputation in enumerate(reputations):
                for attempt, bags in (("both", 1), ("solo0", 2 if role == "Reader0" else 1), ("solo1", 2)):
                    held = 0 if role == "server" else 2 * i + bags
                    rows.append(f"Loopback defeated {role} Boss{i} {attempt} count={i + 1} bags={held} reputation={reputation}")
            log = "\n".join(rows)
            verify_boss_history(log, role, bosses, reputations)
            if role != "server":
                spectated = 2 if role == "Reader0" else 1
                extra_bag = 3 if role == "Reader0" else 2
                invalid = rows[spectated].replace(f"bags={extra_bag - 1}", f"bags={extra_bag}")
                with self.assertRaises(RuntimeError):
                    verify_boss_history(log.replace(rows[spectated], invalid), role, bosses, reputations)
            for bad in (log + "\n" + rows[0], log.replace(rows[2], ""), log.replace("solo0", "solo1", 1),
                        log.replace("reputation=333", "reputation=413"), log.replace("bags=", "bags=9", 2)):
                with self.assertRaises(RuntimeError):
                    verify_boss_history(bad, role, bosses, reputations)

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
                        log.replace("AbyssSpiritLens=1", "AbyssSpiritLens=1,AbyssalStarWombMonument=1"),
                        log.replace("AbyssSpiritLens=1", "AbyssSpiritLens=1,OldHeavenDaoCoreMonument=1"),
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
