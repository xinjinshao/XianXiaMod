"""Check localized map and dialogue names against registered content types."""
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


def section(text, name):
    match = re.search(rf"^\t\t{name}: \{{\n(.*?)^\t\t\}}", text, re.MULTILINE | re.DOTALL)
    if match is None:
        raise AssertionError(f"Missing localization section {name}")
    return match.group(1)


class BiomeLocalizationTests(unittest.TestCase):
    def test_crate_static_tooltips_leave_location_and_loot_to_dynamic_lines(self):
        localization = ROOT / "Localization"
        hook = (ROOT / "Common/Systems/CultivationFishingRules.cs").read_text(encoding="utf-8")
        crate_biomes = {
            crate: biome for biome, crate in re.findall(
                r"yield return \(ModContent\.GetInstance<(\w+)>\(\), ModContent\.GetInstance<(\w+)>\(\)\)", hook,
            )
        }
        self.assertEqual(len(crate_biomes), 8)
        for culture in ("en-US", "zh-Hans"):
            source = (localization / "generated" / f"{culture}.hjson").read_text(encoding="utf-8")
            names = dict(re.findall(r'(?m)^\t{3}(\w+): \{\n\t{4}DisplayName: "([^"]+)"', section(source, "Biomes")))
            resource = json.loads((localization / "fishing" / f"{culture}.hjson").read_text(encoding="utf-8"))
            entries = resource["Mods"]["XianXia"]["Items"]
            self.assertEqual(entries.keys(), crate_biomes.keys())
            for crate, biome in crate_biomes.items():
                with self.subTest(culture=culture, crate=crate):
                    lines = entries[crate]["Tooltip"].splitlines()
                    self.assertEqual(len(lines), 1)
                    self.assertNotIn(names[biome], entries[crate]["Tooltip"])
                    for phrase in (("eligible vanilla crate rolls", "in water", "Golden Crates", "enemy catches")
                                   if culture == "en-US" else ("符合条件", "水中原版匣", "金匣", "敌怪钓获")):
                        self.assertIn(phrase, lines[0])
                    self.assertNotRegex(entries[crate]["Tooltip"], r"\d")

    def test_fishing_guide_localizes_the_separator_without_copying_ecology_names(self):
        localization = ROOT / "Localization"
        for culture, separator in (("en-US", ", "), ("zh-Hans", "、")):
            resource = json.loads((localization / "fishing-guide" / f"{culture}.hjson").read_text(encoding="utf-8"))
            guide = resource["Mods"]["XianXia"]["FishingGuide"]
            self.assertCountEqual(re.findall(r"\{(\d+)\}", guide["Guide"]), list("0123456"))
            self.assertEqual(re.findall(r"\{(\d+)\}", guide["CrateCatchSite"]), ["0"])
            requirements = [guide[f"CrateRequirements{tier}"] for tier in range(5)]
            self.assertEqual(len(set(requirements)), 5)
            for tier, phrase in enumerate(
                ("No additional", "Hardmode", "Plantera", "Golem", "Moon Lord")
                if culture == "en-US" else ("无额外", "困难模式", "世纪之花", "石巨人", "月亮领主")
            ):
                self.assertIn(phrase, requirements[tier])
            self.assertEqual(guide["BiomeSeparator"], separator)
            for key in ("WaterOnly", "WaterOrHoney"):
                self.assertIn("honey" if culture == "en-US" else "蜂蜜", guide[key].lower())
            self.assertNotEqual(guide["WaterOnly"], guide["WaterOrHoney"])
            self.assertFalse(any(re.fullmatch(r"(?:Next)?Tier\d+", key) for key in guide))
            for phrase in (("eligible vanilla crate rolls", "Wooden Crate", "Golden Crates")
                           if culture == "en-US" else ("符合条件的原版匣", "木匣", "金匣")):
                self.assertIn(phrase, guide["Guide"])

    def test_chinese_location_references_match_ecology_display_names(self):
        localization = ROOT / "Localization"
        expected = {
            "MoonboneAbyssBiome": ("月骨深渊", "月骸天渊", (
                "boss-checklist", "breakthrough-guide", "generated",
                "generated_bestiary", "guides", "missing-materials",
            )),
            "ShallowSpiritVeinsBiome": ("浅层灵脉", "浅灵脉", ("guides", "worldgen")),
        }
        generated = (localization / "generated/zh-Hans.hjson").read_text(encoding="utf-8")
        for biome, (name, previous, folders) in expected.items():
            self.assertIn(f'{biome}: {{\n\t\t\t\tDisplayName: "{name}"', section(generated, "Biomes"))
            for folder in folders:
                with self.subTest(biome=biome, resource=folder):
                    text = (localization / folder / "zh-Hans.hjson").read_text(encoding="utf-8")
                    if folder == "boss-checklist":
                        self.assertEqual(text.count("{$Mods.XianXia.Biomes." + biome + ".DisplayName}"), 2)
                    else:
                        self.assertIn(name, text)
                    self.assertNotIn(previous, text)

    def test_existing_map_labels_have_one_owner_per_culture(self):
        groups = {
            "": "SpiritOreTile SpiritMossTile",
            "generated": (
                "FallenHeavenJadeTile FurnaceSlagTile GreenwoodSoilTile MoonboneTile SectRuinBrickTile "
                "SpiritHerbTile StarAbyssCrystalTile ThunderCloudTile"
            ),
            "stations": (
                "AlchemyCauldronTile ArtifactForgeTile DaoSeveringAltarTile EarthClayFurnaceTile "
                "HeavenFireFurnaceTile SectTrialAltarTile SimpleTalismanTableTile StarPatternCauldronTile ThunderPatternForgeTile"
            ),
            "p4-items": "ArchiveLightPillarTile BrokenHeavenTabletTile RiftMembraneTile SingingThunderStoneTile SwordTabletTile",
        }
        localization = ROOT / "Localization"
        for culture in ("en-US", "zh-Hans"):
            files = {path: path.read_text(encoding="utf-8") for path in localization.rglob(f"{culture}.hjson")}
            for group, tiles in groups.items():
                for tile in tiles.split():
                    with self.subTest(culture=culture, tile=tile):
                        pattern = rf"^\s*{tile}(?:\.MapEntry:\s*|:\s*\{{\s+MapEntry:\s*)([^\n]+)"
                        owners = [
                            (path, value) for path, text in files.items()
                            for value in re.findall(pattern, text, re.MULTILINE)
                        ]
                        self.assertEqual([path for path, _ in owners], [localization / group / f"{culture}.hjson"])
                        label = owners[0][1].strip().strip('"')
                        self.assertTrue(label)
                        if culture == "zh-Hans":
                            self.assertRegex(label, r"[\u4e00-\u9fff]")

    def test_every_registered_biome_has_localized_town_dialogue(self):
        expected = {path.stem for path in (ROOT / "Content/Biomes").glob("*Biome.cs")}
        self.assertEqual(len(expected), 8)
        for culture in ("en-US", "zh-Hans"):
            with self.subTest(culture=culture):
                text = (ROOT / "Localization/generated" / f"{culture}.hjson").read_text(encoding="utf-8")
                entries = re.findall(
                    r'^\t\t\t(\w+): \{\n\t{4}DisplayName: ("[^"]+")\n'
                    r'\t{4}TownNPCDialogueName: ("[^"]+")\n\t{3}\}',
                    section(text, "Biomes"), re.MULTILINE,
                )
                self.assertCountEqual([name for name, _, _ in entries], expected)
                for _, display, dialogue in entries:
                    display = json.loads(display)
                    self.assertEqual(json.loads(dialogue), f"the {display} Biome" if culture == "en-US" else display)
                    if culture == "zh-Hans":
                        self.assertRegex(display, r"[\u4e00-\u9fff]")

    def test_furnace_map_label_is_owned_by_wall_namespace(self):
        source = (ROOT / "Content/Tiles/BlackFurnaceWall.cs").read_text(encoding="utf-8")
        self.assertIn("BlackFurnaceWall : ModWall", source)
        self.assertIn("CreateMapEntryName()", source)
        for culture, label in {"en-US": "Black Furnace Wall", "zh-Hans": "玄炉墙"}.items():
            with self.subTest(culture=culture):
                text = (ROOT / "Localization/generated" / f"{culture}.hjson").read_text(encoding="utf-8")
                self.assertIn(f'BlackFurnaceWall: {{\n\t\t\t\tMapEntry: "{label}"', section(text, "Walls"))
                self.assertNotIn("BlackFurnaceWall", section(text, "Tiles"))
                manual = (ROOT / "Localization" / f"{culture}.hjson").read_text(encoding="utf-8")
                self.assertNotIn("BlackFurnaceWall.MapEntry", manual)
