using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using MonoMod.RuntimeDetour;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria;
using Terraria.ID;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Common.Items;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.Stations;

namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private delegate int StrikeOriginal(NPC target, NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction);
    private delegate int StrikeObserver(StrikeOriginal orig, NPC target, NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction);
    private delegate NPC.HitInfo HitInfoOriginal(ref NPC.HitModifiers modifiers, float damage, bool crit,
        float knockback, bool damageVariation, float luck);
    private delegate NPC.HitInfo HitInfoObserver(HitInfoOriginal orig, ref NPC.HitModifiers modifiers, float damage,
        bool crit, float knockback, bool damageVariation, float luck);
    private enum ClassPathHitMode
    {
        Normal, FixedSeed, FixedSeedAtHit, FixedSeedAtHitWith15PercentVariation, NoCriticals, NoVariation, NoCriticalsOrVariation
    }
    private static readonly CultivationStage[] ClassPathRealms = { CultivationStage.QiAwakening, CultivationStage.QiCondensation,
            CultivationStage.Foundation, CultivationStage.NascentSoul, CultivationStage.SpiritSevering,
            CultivationStage.Tribulation };

    private static void AuditClassPathBossMaterials(Action<bool, string> check)
    {
        var mod = ModLoader.GetMod("XianXia");
        var previousCulture = Language.ActiveCulture;
        int previousMode = Main.GameMode;
        bool previousGoodWorld = Main.getGoodWorld;
        try
        {
            foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(language));
                AuditStarAbyssContractGuidance(check, mod);
                AuditFurnaceContractGuidance(check, mod);
                var sourcePlayer = new Player();
                int spiritCore = mod.Find<ModItem>("LowGradeSpiritCore").Type;
                string spiritCoreName = Lang.GetItemNameValue(spiritCore);
                string wyrmName = Lang.GetNPCNameValue(mod.Find<ModNPC>("SpiritVeinWyrm").Type);
                string wyrmBagName = Lang.GetItemNameValue(mod.Find<ModItem>("SpiritVeinWyrmBag").Type);
                if (previousGoodWorld)
                {
                    Main.getGoodWorld = true;
                    Main.GameMode = GameModeID.Normal;
                    check(Main.expertMode && ClassPathManual.BossMaterialGuidance(sourcePlayer, spiritCore)
                        == Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialBag", spiritCoreName, wyrmBagName, wyrmName),
                        $"native Four Paths follows effective expert drops on a classic For the Worthy world: {language}");
                }
                Main.getGoodWorld = false;
                Main.GameMode = GameModeID.Normal;
                string actual = ClassPathManual.BossMaterialGuidance(sourcePlayer, spiritCore);
                check(actual
                    == Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialDirect", spiritCoreName, wyrmName),
                    $"native Four Paths resolves a registered boss reward beyond the previous item list: {language}; mode={Main.GameMode}, expert={Main.expertMode}, actual={actual ?? "<none>"}");
                Main.GameMode = GameModeID.Expert;
                check(ClassPathManual.BossMaterialGuidance(sourcePlayer, spiritCore)
                    == Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialBag", spiritCoreName, wyrmBagName, wyrmName),
                    $"native Four Paths resolves the matching registered bag beyond the previous item list: {language}");
                check(ClassPathManual.BossMaterialGuidance(sourcePlayer, ItemID.DirtBlock) == null
                    && ClassPathManual.BossMaterialGuidance(sourcePlayer, mod.Find<ModItem>("SpiritVeinWyrmBag").Type) == null,
                    $"native Four Paths omits unpaired and unrelated sources: {language}");
                foreach (var (stage, path, material, boss) in new[]
                {
                    (3, 2, "MedicineKingWoodHeart", "GreenwoodMedicineKingEcho"),
                    (4, 1, "HeavenTabletSeal", "HeavenTabletGuardian"),
                    (5, 1, "StarCalamityCore", "MoonboneImmortal"),
                    (5, 2, "ImperialDecreeItem", "BrokenHeavenInspector")
                })
                {
                    var player = new Player();
                    string materialName = Lang.GetItemNameValue(mod.Find<ModItem>(material).Type);
                    string bossName = Lang.GetNPCNameValue(mod.Find<ModNPC>(boss).Type);
                    var bag = new Item(mod.Find<ModItem>(boss + "Bag").Type);
                    string direct = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialDirect", materialName, bossName);
                    string fromBag = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialBag", materialName, bag.Name, bossName);
                    string carried = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag", materialName, bag.Name);
                    foreach (int mode in new[] { GameModeID.Normal, GameModeID.Expert, GameModeID.Master })
                    {
                        Main.GameMode = mode;
                        string expected = mode == GameModeID.Normal ? direct : fromBag;
                        var hints = ClassPathManual.Guidance(player, stage, path).Where(line => line == direct || line == fromBag || line == carried);
                        check(hints.SequenceEqual(new[] { expected }) && !expected.Contains("Mods.XianXia."),
                            $"native Four Paths names the correct reward source for {material}: {language}/{mode}");
                        var context = (Main.netMode, Main.myPlayer, Main.mouseItem);
                        try
                        {
                            Main.netMode = NetmodeID.MultiplayerClient;
                            Main.myPlayer = player.whoAmI;
                            Main.mouseItem = bag.Clone();
                            string move = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.BreakthroughBagFromCursor",
                                bag.Name, materialName);
                            bool HasMove() => ClassPathManual.Guidance(player, stage, path).Contains(move);
                            check(HasMove() && !hints.Any() && Main.mouseItem.stack == 1 && bag.ModItem.CanRightClick(),
                                $"native Four Paths uses the local cursor bag before farming {material}: {language}/{mode}");
                            Main.myPlayer = (player.whoAmI + 1) % Main.maxPlayers;
                            check(!HasMove() && hints.SequenceEqual(new[] { expected }),
                                $"native remote Four Paths ignores the cursor for {material}: {language}/{mode}");
                            Main.myPlayer = player.whoAmI;
                            Main.netMode = NetmodeID.Server;
                            check(!HasMove() && hints.SequenceEqual(new[] { expected }),
                                $"native server Four Paths ignores the cursor for {material}: {language}/{mode}");
                            Main.netMode = NetmodeID.SinglePlayer;
                            player.inventory[57] = bag;
                            check(!HasMove() && hints.SequenceEqual(new[] { carried }) && Main.mouseItem.stack == 1,
                                $"native carried bag wins over cursor for {material}: {language}/{mode}");
                        }
                        finally { (Main.netMode, Main.myPlayer, Main.mouseItem) = context; }
                        expected = carried;
                        check(hints.SequenceEqual(new[] { expected }) && player.inventory[57] == bag && bag.stack == 1,
                            $"native Four Paths accounts for a carried {boss} bag without consuming it: {language}/{mode}");
                        int materialType = mod.Find<ModItem>(material).Type;
                        int required = Main.recipe.Take(Recipe.numRecipes)
                            .Where(r => !r.Disabled && r.createItem.type == ClassPathManual.Candidate(stage, path))
                            .Max(r => r.requiredItem.Where(i => i.type == materialType).Sum(i => i.stack));
                        player.inventory[0] = new Item(materialType, required);
                        check(!hints.Any() && player.inventory[57] == bag && bag.stack == 1,
                            $"Four Paths omits unnecessary boss and bag advice for stocked {material}: {language}/{mode}");
                        player.inventory[0].stack--;
                        check(hints.SequenceEqual(new[] { expected }) && player.inventory[0].stack == required - 1,
                            $"Four Paths restores exactly one source when one {material} is missing: {language}/{mode}");
                        player.inventory[0] = new Item();
                        player.inventory[57] = new Item();
                    }
                }
            }
        }
        finally
        {
            Main.getGoodWorld = previousGoodWorld;
            Main.GameMode = previousMode;
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }

    private static void AuditFurnaceContractGuidance(Action<bool, string> check, Mod mod)
    {
        var player = new Player { whoAmI = Main.maxPlayers - 1 };
        int ember = mod.Find<ModItem>("OldFurnaceEmber").Type;
        int slag = mod.Find<ModItem>("FurnaceSlagIron").Type;
        int stones = mod.Find<ModItem>("LowGradeSpiritStone").Type;
        string emberName = Lang.GetItemNameValue(ember);
        string slagName = Lang.GetItemNameValue(slag);
        string stoneName = Lang.GetItemNameValue(stones);
        const string prefix = "Mods.XianXia.ClassPaths.";
        string Component(int count, string stock) => Language.GetTextValue(prefix + "Component", emberName, count,
            $"[i:{slag}] {slagName} ×{count * 4}, [i:{stones}] {stoneName} ×{count * 3}",
            Lang.GetItemNameValue(ItemID.WorkBench), stock);
        string[] Plan() => ClassPathManual.ChatLines(player, 1, 3).ToArray();
        string missing = Language.GetTextValue(prefix + "InventoryMissing", $"{slagName} ×8, {stoneName} ×6");
        string complete = Language.GetTextValue(prefix + "InventoryComplete");
        player.adjTile[ModContent.TileType<Content.Tiles.Stations.ArtifactForgeTile>()] = true;
        player.inventory[0] = new Item(slag, 8);
        player.inventory[1] = new Item(stones, 12);
        check(Plan().Contains(Component(2, missing)),
            "native Four Paths reserves furnace slag and stones for the contract before planning both embers");

        player.inventory[0].stack = 12;
        player.inventory[1].stack = 15;
        player.inventory[2] = new Item(ember);
        check(Plan().Contains(Component(1, complete)) && !Plan().Contains(Component(2, missing)),
            "native Four Paths plans only one missing ember and recognizes its exact remaining materials");
        player.inventory[2].stack = 2;
        check(!Plan().Contains(Component(1, complete)) && player.inventory[0].stack == 12 && player.inventory[1].stack == 15,
            "native Four Paths hides ember crafting when stocked and never consumes the reserved materials");
    }

    private static void AuditStarAbyssContractGuidance(Action<bool, string> check, Mod mod)
    {
        var player = new Player { whoAmI = Main.maxPlayers - 1 };
        int crystal = mod.Find<ModItem>("StarEclipseCrystal").Type;
        int membrane = mod.Find<ModItem>("StarAbyssMembrane").Type;
        int stones = mod.Find<ModItem>("LowGradeSpiritStone").Type;
        string crystalName = Lang.GetItemNameValue(crystal);
        string membraneName = Lang.GetItemNameValue(membrane);
        string stoneName = Lang.GetItemNameValue(stones);
        string oldCore = Lang.GetItemNameValue(mod.Find<ModItem>("StarCalamityCore").Type);
        string[] Plan() => ClassPathManual.ChatLines(player, 2, 3).ToArray();
        string Component(int count, string stock) => Language.GetTextValue("Mods.XianXia.ClassPaths.Component",
            membraneName, count, $"[i:{crystal}] {crystalName} ×{count * 4}, [i:{stones}] {stoneName} ×{count * 3}",
            Lang.GetItemNameValue(ItemID.WorkBench), stock);
        string Missing(int crystals, int spiritStones) => Language.GetTextValue("Mods.XianXia.ClassPaths.InventoryMissing",
            $"{crystalName} ×{crystals}, {stoneName} ×{spiritStones}");

        player.inventory[0] = new Item(crystal, 16);
        player.inventory[1] = new Item(stones, 16);
        player.inventory[2] = new Item(ItemID.HellstoneBar, 10);
        player.adjTile[ModContent.TileType<Content.Tiles.Stations.AlchemyCauldronTile>()] = true;
        var empty = Plan();
        check(empty.Any(line => line.Contains($"{crystalName} ×8") && line.Contains($"{membraneName} ×8"))
            && empty.All(line => !line.Contains(oldCore)) && empty.Contains(Component(8, Missing(32, 24))),
            "native Four Paths shows the new recipe and reserves crystals for both the contract and its missing cauldron");

        player.inventory[3] = new Item(membrane, 7);
        check(Plan().Contains(Component(1, Missing(4, 3))),
            "native Four Paths expands only the one missing Star Abyss Membrane");
        player.inventory[3].stack++;
        check(!Plan().Contains(Component(1, Missing(4, 3))) && !Plan().Contains(Component(8, Missing(32, 24)))
            && player.inventory[0].stack == 16 && player.inventory[3].stack == 8,
            "native Four Paths hides the membrane recipe once stocked without consuming any items");

        var bag = new Item(mod.Find<ModItem>("AbyssalStarWombBag").Type);
        string carried = Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag", crystalName, bag.Name);
        string cursor = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.BreakthroughBagFromCursor",
            bag.Name, crystalName);
        player.inventory[0].stack = 7;
        var context = (Main.netMode, Main.myPlayer, Main.mouseItem);
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            Main.mouseItem = bag.Clone();
            string[] remote = Plan();
            string enemy = Lang.GetNPCNameValue(mod.Find<ModNPC>("StarEclipsedCultivator").Type);
            check(remote.Any(line => line.Contains(enemy)) && !remote.Contains(cursor),
                "native Four Paths still recommends a crystal drop and ignores a remote player's cursor");
            Main.myPlayer = player.whoAmI;
            string[] local = Plan();
            check(local.Count(line => line == cursor) == 1 && !local.Any(line => line.Contains(enemy)),
                "native Four Paths prioritizes the local Star Womb cursor bag over farming crystals");
            player.inventory[57] = bag;
            string[] stockedBag = Plan();
            check(stockedBag.Count(line => line == carried) == 1 && !stockedBag.Contains(cursor)
                && !stockedBag.Any(line => line.Contains(enemy)) && bag.stack == 1 && Main.mouseItem.stack == 1,
                "native Four Paths prioritizes the carried Star Womb bag without consuming either bag");
            player.inventory[0].stack = 16;
            check(!Plan().Contains(carried), "native Four Paths omits the bag hint when the direct and station crystal costs are covered");
            player.inventory[3].stack = 7;
            string[] missingComponent = Plan();
            check(missingComponent.Contains(Component(1, Missing(4, 3))) && missingComponent.Count(line => line == carried) == 1,
                "native Four Paths shows the carried bag source when only membrane ingredients require more crystals");
            player.inventory[0].stack = 7;
            check(Plan().Count(line => line == carried) == 1,
                "native Four Paths reports the crystal source once when the contract and membrane both need it");
            player.inventory[0].stack = 20;
            check(!Plan().Contains(carried) && bag.stack == 1,
                "native Four Paths omits the crystal source when all three recipe steps can reserve their crystals");
        }
        finally { (Main.netMode, Main.myPlayer, Main.mouseItem) = context; }
    }

    private static void AuditClassWorld(Action<bool, string> check)
    {
        string requested = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_CLASS_STAGE");
        string directory = Path.Combine(Main.SavePath, "XianXia", "ClassReaders");
        string FileFor(int path) => Path.Combine(directory, $"Reader{path}.plr");
        if (string.IsNullOrEmpty(requested))
        {
            Directory.CreateDirectory(directory);
            for (int path = 0; path < 4; path++)
            {
                var player = new Player { active = true, name = $"Reader{path}" };
                player.inventory[0] = new Item(ModContent.ItemType<ClassPathManual>());
                for (int i = 0; i < path; i++) player.GetModPlayer<ClassPathReader>().Read(true);
                WriteCultivationPlayerFiles(player, FileFor(path));
                check(File.Exists(FileFor(path)) && File.Exists(Path.ChangeExtension(FileFor(path), ".tplr")),
                    $"saved class reader pair {path}");
            }
            var previous = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord, DownedBossSystem.DownedSpiritVeinWyrm);
            try
            {
                for (int stage = 0; stage < 6; stage++)
                {
                    DownedBossSystem.DownedSpiritVeinWyrm = stage >= 1;
                    Main.hardMode = stage >= 2;
                    NPC.downedPlantBoss = stage >= 3;
                    NPC.downedGolemBoss = stage >= 4;
                    NPC.downedMoonlord = stage >= 5;
                    SaveAuditWorldArchive(check, directory, $"Stage{stage}");
                }
            }
            finally
            {
                (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord, DownedBossSystem.DownedSpiritVeinWyrm) = previous;
            }
            return;
        }
        check(int.TryParse(requested, out int expected) && ClassPathManual.CurrentStage() == expected,
            $"cold world restores class stage {requested}");
        for (int path = 0; path < 4; path++)
        {
            var file = Player.LoadPlayer(FileFor(path), false);
            Player actor = file.Player;
            check(file.customDataFail == null && actor.name == $"Reader{path}" && actor.inventory[0].ModItem is ClassPathManual
                && actor.GetModPlayer<ClassPathReader>().Selected == path, $"cold visitor retains class {path} and manual");
            string stage = Language.GetTextValue("Mods.XianXia.ClassPaths.Stage" + expected);
            string candidate = Lang.GetItemNameValue(ClassPathManual.Candidate(expected, path));
            string hint = ClassPathManual.CandidateHint(actor);
            string header = ClassPathManual.ChatLines(actor, ClassPathManual.CurrentStage(), actor.GetModPlayer<ClassPathReader>().Read(false)).First();
            check(hint.Contains(stage) && hint.Contains(candidate) && !hint.Contains("Mods.XianXia.")
                && header.Contains(stage) && header.Contains(candidate), $"cold visitor {path} sees {candidate} in {stage}");
        }
    }

    private static void AuditClassPathPreference(Action<bool, string> check, Item manual)
    {
        var reader = new Player { active = true, whoAmI = 0 };
        var other = new Player { active = true, whoAmI = 1 };
        var state = reader.GetModPlayer<ClassPathReader>();
        var culture = Language.ActiveCulture;
        try
        {
            for (int path = 0; path < 4; path++)
            {
                check(state.Read(false) == path && state.Next == (path + 1) % 4,
                    "reading without switching preserves the selected class");
                reader.inventory[0] = manual.Clone();
                var saved = ReloadEarnedCultivationFiles(check, reader.GetModPlayer<XianXiaPlayer>(), "FourPaths");
                var restored = saved.GetModPlayer<ClassPathReader>();
                saved.inventory[0] = new Item(manual.type);
                foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(language));
                    const string prefix = "Mods.XianXia.ClassPaths.";
                    string current = Language.GetTextValue(prefix + "Path" + path);
                    string next = Language.GetTextValue(prefix + "Path" + ((path + 1) % 4));
                    string hint = ClassPathManual.SelectionHint(saved);
                    check(hint.Contains(current) && hint.Contains(next) && !hint.Contains("Mods.XianXia.")
                        && restored.Selected == path && ClassPathManual.ChatLines(saved, 0, restored.Selected).First().Contains(current)
                        && other.GetModPlayer<ClassPathReader>().Selected == 0,
                        $"saved reading preference follows the character and matches localized guidance: {language}/{path}");
                }
                check(state.Read(true) == (path + 1) % 4 && restored.Selected == path,
                    "switching wraps around independently of the reloaded copy");
            }
            foreach (var tag in new[] { new TagCompound(), new TagCompound { ["selectedPath"] = -1 },
                new TagCompound { ["selectedPath"] = 4 }, new TagCompound { ["selectedPath"] = "1" } })
            {
                state.Read(true);
                state.LoadData(tag);
                check(state.Selected == 0, "legacy or malformed reading preference safely defaults to melee");
            }
        }
        finally { LanguageManager.Instance.SetLanguage(culture); }
    }

    private static void AuditClassPaths(Action<bool,string> check)
    {
        bool hard = Main.hardMode, plant = NPC.downedPlantBoss, golem = NPC.downedGolemBoss, moon = NPC.downedMoonlord;
        bool wyrm = DownedBossSystem.DownedSpiritVeinWyrm;
        int mode = Main.netMode, local = Main.myPlayer; var previous = Main.player[0];
        try {
            var manual = new Item(ModContent.ItemType<ClassPathManual>());
            check(!manual.consumable && manual.maxStack == 1 && manual.ModItem.AltFunctionUse(new Player()) && manual.useTime == 20,
                "native Four Paths manual is reusable with alternate class selection");
            check(ItemIO.Load(ItemIO.Save(manual)).type == manual.type && manual.Clone().type == manual.type,"native Four Paths manual saves and clones");
            var recipe = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled && r.createItem.type == manual.type);
            check(recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.Count == 0 && recipe.acceptedGroups.Contains(RecipeGroupID.Wood)
                && recipe.requiredItem.Any(i => i.type == ItemID.FallenStar && i.stack == 1),"native Four Paths manual is craftable at a workbench before bosses");
            for (int flags = 0; flags < 32; flags++) {
                Main.hardMode = (flags & 1) != 0; NPC.downedPlantBoss = (flags & 2) != 0;
                NPC.downedGolemBoss = (flags & 4) != 0; NPC.downedMoonlord = (flags & 8) != 0;
                DownedBossSystem.DownedSpiritVeinWyrm = (flags & 16) != 0;
                int expected = !Main.hardMode ? DownedBossSystem.DownedSpiritVeinWyrm ? 1 : 0
                    : !NPC.downedPlantBoss ? 2 : !NPC.downedGolemBoss ? 3 : !NPC.downedMoonlord ? 4 : 5;
                check(ClassPathManual.CurrentStage() == expected,"native Four Paths follows this world's prerequisite chain even with inconsistent later flags");
            }
            foreach (int authority in new[] { 0,1,2 }) foreach (int realm in new[] { 0,5,8 })
            for (int stage = 0; stage < 6; stage++) for (int path = 0; path < 4; path++) {
                Main.netMode = authority; Main.myPlayer = 0;
                var actor = new Player { whoAmI = 0, active = true, statLife = 100 }; Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>(); state.cultivationStage = (CultivationStage)realm;
                state.spiritualEnergy = 10; state.spiritPressure = 15; state.spiritualEnergyCostMultiplier = .75f;
                var snapshot = state.CaptureSnapshot(); int health = actor.statLife, active = Main.projectile.Count(p => p.active);
                int type = ClassPathManual.Candidate(stage,path); var item = new Item(type);
                var expectedClass = path == 0 ? DamageClass.Melee : path == 1 ? DamageClass.Ranged : path == 2 ? DamageClass.Magic : DamageClass.Summon;
                check(type > 0 && item.DamageType == expectedClass,"native Four Paths all twenty-four stage candidates retain actual class ownership");
                string[] lines = ClassPathManual.Guidance(actor,stage,path).ToArray(); string joined = string.Join("\n",lines);
                check(lines.Length >= 4 && joined.Contains(Lang.GetItemNameValue(type)) && !joined.Contains("Mods.XianXia.") && !joined.Contains("{0}")
                    && !joined.Contains(Language.GetTextValue("Mods.XianXia.ClassPaths.SpecialStation")),
                    "native Four Paths renders registered item names and resolved guide text");
                foreach (var entry in Main.recipe.Take(Recipe.numRecipes).Where(r => !r.Disabled && r.createItem.type == type)) {
                    check(entry.requiredItem.Where(i => !i.IsAir).All(i => joined.Contains("×" + i.stack))
                        && entry.Conditions.All(c => joined.Contains(c.Description.Value)),"native Four Paths reports registered ingredient quantities and every crafting condition");
                }
                check(joined.Contains(Language.GetTextValue("Mods.XianXia.ClassPaths.Caution")) && state.CaptureSnapshot() == snapshot
                    && actor.statLife == health && Main.projectile.Count(p => p.active) == active && actor.inventory.All(i => i.IsAir),
                    "native Four Paths guidance is read-only and does not claim candidate readiness");
            }
            AuditCarriedClassPaths(check);
            AuditClassPathPreference(check, manual);
            AuditClassPathRecipeText(check, Main.player[0]);
            AuditClassPathBossMaterials(check);
            if (Main.getGoodWorld)
                AuditBossBagReceipt(check, currentWorldOnly: true);
            AuditClassPathSummonBlockers(check);
            AuditClassPathWeaponBlockers(check);
            AuditClassPathCombatBaseline(check);
            AuditClassPathEndurance(check);
            check(ClassPathManual.Candidate(-1,0) == 0 && ClassPathManual.Candidate(6,0) == 0 && ClassPathManual.Candidate(0,4) == 0,
                "native Four Paths invalid selection has no candidate");
        } finally {
            Main.hardMode = hard; NPC.downedPlantBoss = plant; NPC.downedGolemBoss = golem; NPC.downedMoonlord = moon;
            DownedBossSystem.DownedSpiritVeinWyrm = wyrm; Main.netMode = mode; Main.myPlayer = local; Main.player[0] = previous;
        }
    }
    private static void AuditCarriedClassPaths(Action<bool, string> check)
    {
        const string prefix = "Mods.XianXia.ClassPaths.";
        var actor = new Player { active = true };
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.spiritualEnergy = 0;
        for (int stage = 0; stage < 6; stage++)
        for (int path = 0; path < 4; path++)
        {
            var item = new Item(ClassPathManual.Candidate(stage, path));
            actor.inventory[57] = item;
            string[] lines = ClassPathManual.Guidance(actor, stage, path).ToArray();
            check(lines[1] == Language.GetTextValue(prefix + "Carried", 58, item.AffixName())
                && !lines.Contains(Language.GetTextValue(prefix + "Caution"))
                && !lines.Any(line => line.Contains("[i:") || line.Contains("Mods.XianXia."))
                && actor.inventory[57] == item && item.stack == 1 && state.spiritualEnergy == 0,
                $"carried candidate omits crafting and keeps inventory unchanged: {stage}/{path}");
            if (item.ModItem is CultivationWeaponItem weapon)
            {
                int cost = state.GetSpiritualEnergyCost(weapon.GetSpiritCost(actor));
                check(lines.Contains(Language.GetTextValue(prefix + "CarriedSpirit", cost))
                    && lines.Contains(Language.GetTextValue(prefix + "WeaponEnergy", 0, cost)),
                    "carried equipment still reports its actual resource blocker");
            }
            else if (item.useAmmo == AmmoID.Arrow)
                check(lines.Contains(Language.GetTextValue(prefix + "NoArrows")), "carried bow still requires ammunition");
            else check(lines.Contains(Language.GetTextValue(prefix + "Summon", item.mana,
                ContentSamples.ProjectilesByType[item.shoot].minionSlots)), "carried contract retains summon requirements");
            actor.inventory[57] = new Item();
            foreach (var (bank, name) in new[] { (actor.bank, ItemID.PiggyBank), (actor.bank2, ItemID.Safe),
                (actor.bank3, ItemID.DefendersForge), (actor.bank4, ItemID.VoidVault) })
            {
                bank.item[^1] = item;
                string[] bankLines = ClassPathManual.Guidance(actor, stage, path).ToArray();
                check(bankLines[1] == Language.GetTextValue(prefix + "BankEquipment", item.AffixName(),
                    Lang.GetItemNameValue(name), bank.item.Length) && bankLines.Skip(2).SequenceEqual(lines.Skip(2))
                    && bank.item[^1] == item && actor.inventory[57].IsAir, $"personal storage guidance {stage}/{path}/{name}");
                actor.inventory[57] = new Item(item.type);
                check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(lines), "inventory precedes storage");
                actor.inventory[57] = new Item();
                bank.item[^1] = new Item();
            }
            if (path != 3) continue;

            foreach (int page in new[] { 1, 2 })
            foreach (int position in new[] { 3, 9, 13, 19 })
            {
                actor.Loadouts[page].Armor[position] = item;
                actor.bank.item[0] = new Item(item.type);
                string[] other = ClassPathManual.Guidance(actor, stage, path).ToArray();
                check(other[1] == Language.GetTextValue(prefix + "LoadoutContract", item.AffixName(), page + 1)
                    && other.Skip(2).SequenceEqual(lines.Skip(2)) && actor.CurrentLoadoutIndex == 0
                    && actor.Loadouts[page].Armor[position] == item, $"inactive loadout before bank {stage}/{page}/{position}");
                actor.bank.item[0] = new Item();
                actor.Loadouts[page].Armor[position] = new Item();
            }
            actor.armor[3] = item;
            string[] worn = ClassPathManual.Guidance(actor, stage, path).ToArray();
            check(worn[1] == Language.GetTextValue(prefix + "EquippedContract", item.AffixName())
                && worn.Skip(2).SequenceEqual(lines.Skip(2)) && actor.armor[3] == item && actor.inventory[57].IsAir,
                $"equipped contract retains summon guidance without crafting or moving items: {stage}");
            actor.inventory[57] = new Item(item.type);
            check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(lines),
                $"carried contract takes precedence over equipped copy: {stage}");
            actor.inventory[57] = new Item();
            actor.armor[3] = new Item();
            actor.armor[13] = item;
            string[] stored = (string[])worn.Clone();
            stored[1] = Language.GetTextValue(prefix + "StoredContract", item.AffixName());
            check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(stored),
                $"vanity contract is owned but inactive: {stage}");
            actor.armor[13] = new Item();
            actor.armor[9] = item;
            check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(actor.IsItemSlotUnlockedAndUsable(9) ? worn : stored),
                $"contract respects difficulty slot availability: {stage}");
            actor.armor[9] = new Item();

            var extra = ModContent.GetInstance<RouteRewardAuditAccessorySlot>();
            using (new Main.CurrentPlayerOverride(actor))
            {
                var previous = (extra.FunctionalItem, extra.VanityItem, extra.Enabled);
                try
                {
                    extra.VanityItem = item;
                    check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(stored), $"extra vanity contract: {stage}");
                    extra.FunctionalItem = new Item(item.type);
                    extra.Enabled = false;
                    extra.VanityItem = new Item();
                    check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(stored), $"disabled extra contract: {stage}");
                    extra.Enabled = true;
                    actor.armor[13] = item;
                    check(ClassPathManual.Guidance(actor, stage, path).SequenceEqual(worn), $"active extra beats vanity: {stage}");
                }
                finally
                {
                    actor.armor[13] = new Item();
                    (extra.FunctionalItem, extra.VanityItem, extra.Enabled) = previous;
                }
            }
        }
        var upgraded = new Item(ClassPathManual.Candidate(0, 0));
        var refinement = upgraded.GetGlobalItem<RefinedArtifact>();
        refinement.SetLevel(3);
        check(refinement.TryAwaken(), "awakened Four Paths fixture");
        actor.inventory[0] = upgraded;
        actor.inventory[1] = new Item(upgraded.type);
        int actual = state.GetSpiritualEnergyCost(((CultivationWeaponItem)upgraded.ModItem).GetSpiritCost(actor));
        int basic = state.GetSpiritualEnergyCost(((CultivationWeaponItem)actor.inventory[1].ModItem).GetSpiritCost(actor));
        check(actual != basic && ClassPathManual.Guidance(actor, 0, 0).Contains(Language.GetTextValue(prefix + "CarriedSpirit", actual)),
            "first copy uses its awakened cost instead of the fresh duplicate");
        actor.inventory[0] = new Item();
        check(ClassPathManual.Guidance(actor, 0, 0).Contains(Language.GetTextValue(prefix + "CarriedSpirit", basic)),
            "removing first copy selects the remaining copy");
        actor.inventory[1] = new Item();
        actor.inventory[58] = upgraded;
        check(ClassPathManual.Guidance(actor, 0, 0).Contains(Language.GetTextValue(prefix + "Spirit", basic)),
            "cursor copy does not hide the acquisition guide");
    }

    private static void AuditClassPathWeaponBlockers(Action<bool, string> check)
    {
        var flags = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        try
        {
            foreach (var (stage, path, realm) in new[]
            {
                (3, 1, CultivationStage.NascentSoul), (3, 2, CultivationStage.NascentSoul),
                (4, 0, CultivationStage.SpiritSevering), (4, 1, CultivationStage.SpiritSevering),
                (5, 1, CultivationStage.Tribulation), (5, 2, CultivationStage.Tribulation)
            })
            {
                var actor = new Player { active = true };
                var state = actor.GetModPlayer<XianXiaPlayer>();
                var item = new Item(ClassPathManual.Candidate(stage, path));
                var weapon = (CultivationWeaponItem)item.ModItem;
                string[] Hints() => ClassPathManual.Guidance(actor, stage, path).ToArray();
                state.cultivationStage = realm - 1;
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                int cost = state.GetSpiritualEnergyCost(weapon.GetSpiritCost(actor));
                state.spiritualEnergy = cost;
                string realmHint = Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponRealm", CultivationStatusText.StageName(realm));
                check(Hints().Contains(realmHint) && !weapon.CanUseItem(actor),
                    $"native Four Paths identifies the same realm gate as weapon {item.type}");
                state.cultivationStage = realm;
                NPC.downedPlantBoss = stage > 3;
                NPC.downedGolemBoss = stage > 4;
                NPC.downedMoonlord = false;
                string worldKey = stage == 3 ? "BreakthroughRequiresPlantera" : stage == 4 ? "BreakthroughRequiresGolem" : "BreakthroughRequiresMoonLord";
                string worldHint = Language.GetTextValue("Mods.XianXia.Progression." + worldKey);
                check(Hints().Contains(worldHint) && !weapon.CanUseItem(actor),
                    $"native Four Paths identifies the same world gate as weapon {item.type}");
                NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                state.spiritualEnergy = cost - 1;
                string energyHint = Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponEnergy", state.spiritualEnergy, cost);
                check(Hints().Contains(energyHint) && !weapon.CanUseItem(actor) && state.spiritualEnergy == cost - 1,
                    $"native Four Paths identifies the same energy shortage as weapon {item.type}");
                state.spiritualEnergy = cost;
                check(weapon.CanUseItem(actor) && !Hints().Any(line => line == energyHint || line == realmHint || line == worldHint)
                    && state.spiritualEnergy == cost,
                    $"native Four Paths suppresses resolved weapon gates without consuming energy for {item.type}");
                if (weapon.DeploysArray)
                {
                    actor.ownedProjectileCounts[item.shoot] = 1;
                    check(Hints().Contains(Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponArrayActive")) && !weapon.CanUseItem(actor),
                        "native Four Paths reports a live formation blocking redeployment");
                }
            }
            AuditClassPathEarlyWeaponBlockers(check);
        }
        finally
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = flags;
        }
    }

    private static void AuditClassPathEarlyWeaponBlockers(Action<bool, string> check)
    {
        var actor = new Player { active = true };
        var state = actor.GetModPlayer<XianXiaPlayer>();
        var hammer = (CultivationWeaponItem)new Item(ClassPathManual.Candidate(1, 0)).ModItem;
        state.spiritualEnergy = state.GetSpiritualEnergyCost(hammer.GetSpiritCost(actor));
        state.cultivationStage = CultivationStage.QiAwakening;
        string realm = Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponRealm", CultivationStatusText.StageName(CultivationStage.QiCondensation));
        check(ClassPathManual.Guidance(actor, 1, 0).Contains(realm) && !hammer.CanUseItem(actor),
            "native Four Paths identifies the hammer's actual early use realm");
        state.cultivationStage = CultivationStage.QiCondensation;
        check(!ClassPathManual.Guidance(actor, 1, 0).Contains(realm) && hammer.CanUseItem(actor),
            "native Four Paths identifies the hammer's exact realm boundary");
        string noArrows = Language.GetTextValue("Mods.XianXia.ClassPaths.NoArrows");
        check(ClassPathManual.Guidance(actor, 1, 1).Contains(noArrows), "native Four Paths reports missing normal arrows");
        actor.inventory[54] = new Item(ItemID.WoodenArrow);
        check(!ClassPathManual.Guidance(actor, 1, 1).Contains(noArrows) && actor.inventory[54].stack == 1,
            "native Four Paths sees the ammo slot without spending the arrow");
        var array = (CultivationWeaponItem)new Item(ClassPathManual.Candidate(2, 2)).ModItem;
        state.spiritualEnergy = state.GetSpiritualEnergyCost(array.GetSpiritCost(actor));
        state.arrayDeploymentCooldown = 61;
        string cooldown = Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponArrayCooldown", 2);
        string active = Language.GetTextValue("Mods.XianXia.ClassPaths.WeaponArrayActive");
        var cooling = ClassPathManual.Guidance(actor, 2, 2).ToArray();
        check(cooling.Contains(cooldown) && !cooling.Contains(active) && !array.CanUseItem(actor),
            "native Four Paths rounds a cooldown-only array lock up to the next second");
        actor.ownedProjectileCounts[array.Item.shoot] = 1;
        state.arrayDeploymentCooldown = 0;
        var deployed = ClassPathManual.Guidance(actor, 2, 2).ToArray();
        check(deployed.Contains(active) && !deployed.Contains(cooldown) && !array.CanUseItem(actor),
            "native Four Paths separates an active formation from cooldown");
    }

    private static void AuditClassPathSummonBlockers(Action<bool, string> check)
    {
        var flags = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var culture = Language.ActiveCulture;
        try
        {
            foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(language));
                var actor = new Player { whoAmI = 253, active = true, maxMinions = 2, statMana = 100 };
                string[] Hints(int stage) => ClassPathManual.Guidance(actor, stage, 3).ToArray();
                string Text(string key, params object[] args) => Language.GetTextValue("Mods.XianXia.SpiritSummon." + key, args);
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = true;
                NPC.downedMoonlord = false;
                var summon = new Item(ClassPathManual.Candidate(5, 3));
                check(Hints(5).Contains(Text("RequiresMoonLord")) && !summon.ModItem.CanUseItem(actor),
                    $"native Four Paths exposes the archived spirit world lock in {language}");
                NPC.downedMoonlord = true;
                actor.slotsMinions = 1;
                check(Hints(5).Contains(Text("SlotsFull", 2f, 1f)) && !summon.ModItem.CanUseItem(actor),
                    $"native Four Paths exposes the actual two-slot contract requirement in {language}");
                actor.slotsMinions = 0;
                actor.statMana = 0;
                check(Hints(5).Contains(Text("ManaShortage", 0, actor.GetManaCost(summon)))
                    && Hints(0).Contains(Text("ManaShortage", 0, actor.GetManaCost(new Item(ClassPathManual.Candidate(0, 3))))),
                    $"native Four Paths exposes actual current mana costs for contracts and the starter pendant in {language}");
                actor.statMana = 100;
                check(summon.ModItem.CanUseItem(actor) && !Hints(5).Contains(Text("Ready", actor.GetManaCost(summon), 2f))
                    && actor.statMana == 100 && actor.slotsMinions == 0 && actor.inventory.All(item => item.IsAir),
                    $"native Four Paths stays read-only without asserting a candidate is equipped in {language}");
            }
        }
        finally
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = flags;
            LanguageManager.Instance.SetLanguage(culture);
        }
    }

    private static void AuditClassPathRecipeText(Action<bool, string> check, Player viewer)
    {
        var previousCulture = Language.ActiveCulture;
        bool hardMode = Main.hardMode;
        try
        {
            var materialSources = ModContent.GetInstance<MaterialDropSources>();
            foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                Main.hardMode = language == GameCulture.CultureName.English;
                var culture = GameCulture.FromCultureName(language);
                LanguageManager.Instance.SetLanguage(culture);
                check(Language.ActiveCulture == culture, $"native Four Paths uses requested recipe culture: {language}");
                const string prefix = "Mods.XianXia.ClassPaths.";
                string complete = Language.GetTextValue(prefix + "InventoryComplete");
                var manualRecipe = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled
                    && r.createItem.type == ModContent.ItemType<ClassPathManual>() && r.acceptedGroups.Contains(RecipeGroupID.Wood));
                var collector = new Player { active = true };
                collector.inventory[0] = new Item(ItemID.Wood, 4);
                collector.inventory[57] = new Item(ItemID.BorealWood, 5);
                collector.inventory[58] = new Item(ItemID.Wood, 10);
                collector.inventory[1] = new Item(ItemID.FallenStar);
                string wood = RecipeGroup.recipeGroups[RecipeGroupID.Wood].GetText();
                check(ClassPathManual.InventoryGuidance(collector, manualRecipe) == Language.GetTextValue(prefix + "InventoryMissing", wood + " ×1")
                    && collector.inventory[57].stack == 5 && collector.inventory[58].stack == 10,
                    "Four Paths counts mixed wood through slot 57 without using the cursor or changing inventory");
                collector.inventory[57].stack++;
                check(ClassPathManual.InventoryGuidance(collector, manualRecipe) == complete && !complete.Contains("Mods.XianXia."),
                    "Four Paths accepts exact mixed-group inventory coverage");
                collector.inventory[57].stack++;
                collector.inventory[1].TurnToAir();
                check(ClassPathManual.InventoryGuidance(collector, manualRecipe) == Language.GetTextValue(prefix + "InventoryMissing",
                    Lang.GetItemNameValue(ItemID.FallenStar) + " ×1"), "extra wood cannot satisfy a missing star");
                int sourceHints = 0;
                for (int stage = 0; stage < 6; stage++)
                for (int path = 0; path < 4; path++)
                {
                    int candidate = ClassPathManual.Candidate(stage, path);
                    var recipes = Main.recipe.Take(Recipe.numRecipes)
                        .Where(recipe => !recipe.Disabled && recipe.createItem.type == candidate).ToArray();
                    string[] lines = ClassPathManual.Guidance(viewer, stage, path).ToArray();
                    check(recipes.Length > 0, $"native Four Paths candidate has a registered crafting source: {stage}/{path}");
                    var materials = recipes.SelectMany(recipe => recipe.requiredItem.Where(ingredient => !ingredient.IsAir
                        && !recipe.acceptedGroups.Any(id => RecipeGroup.recipeGroups[id].ValidItems.Contains(ingredient.type))))
                        .Select(ingredient => ingredient.type).Distinct();
                    var expectedHints = materials.Select(type => (Type: type, Sources: materialSources.ForItem(type)))
                        .Where(entry => entry.Sources.Count > 0).Select(entry =>
                        {
                            var available = entry.Sources.Where(MaterialDropSources.IsUnlocked).ToArray();
                            var preferred = (available.Length > 0 ? available : entry.Sources)
                                .MinBy(source => (source.Tier, source.NpcType));
                            return Language.GetTextValue("Mods.XianXia.ClassPaths.MaterialDrop", Lang.GetItemNameValue(entry.Type),
                                materialSources.Description(preferred));
                        }).ToArray();
                    sourceHints += expectedHints.Length;
                    string hintPrefix = Language.GetTextValue("Mods.XianXia.ClassPaths.MaterialDrop", "", "").Split(':', '：')[0];
                    check(expectedHints.All(expected => lines.Count(line => line == expected) == 1)
                        && lines.Count(line => line.Contains(hintPrefix, StringComparison.Ordinal)) == expectedHints.Length,
                        $"native Four Paths shows one localized indexed drop per concrete ingredient, prioritizing available enemies: {stage}/{path}/{language}");
                    foreach (Recipe recipe in recipes)
                    {
                        var ingredients = recipe.requiredItem.Where(ingredient => !ingredient.IsAir).Select(ingredient => {
                            int group = recipe.acceptedGroups.FirstOrDefault(id => RecipeGroup.recipeGroups[id].ValidItems.Contains(ingredient.type), -1);
                            string name = group < 0 ? Lang.GetItemNameValue(ingredient.type) : RecipeGroup.recipeGroups[group].GetText();
                            return $"[i:{ingredient.type}] {name} ×{ingredient.stack}";
                        }).ToArray();
                        var stocked = new Player { active = true };
                        int index = 0;
                        foreach (Item requirement in recipe.requiredItem.Where(i => !i.IsAir))
                            stocked.inventory[index++] = requirement.Clone();
                        check(lines.Contains(ClassPathManual.InventoryGuidance(viewer, recipe))
                            && ClassPathManual.InventoryGuidance(viewer, recipe) != complete
                            && ClassPathManual.InventoryGuidance(stocked, recipe) == complete
                            && ClassPathManual.Guidance(stocked, stage, path).Contains(complete),
                            $"Four Paths reports empty and fully stocked inventory per registered recipe: {stage}/{path}/{language}");
                        if (recipes.Length == 1 && expectedHints.Length > 0)
                        {
                            var stockedLines = ClassPathManual.Guidance(stocked, stage, path).ToArray();
                            check(!stockedLines.Intersect(expectedHints).Any(),
                                $"Four Paths skips all stocked enemy drops: {stage}/{path}/{language}");
                            foreach (var requirement in stocked.inventory.Take(index))
                            {
                                var source = materialSources.ForItem(requirement.type)
                                    .OrderByDescending(MaterialDropSources.IsUnlocked).ThenBy(s => s.Tier).ThenBy(s => s.NpcType).FirstOrDefault();
                                if (source.NpcType == 0 || recipe.acceptedGroups.Any(id => RecipeGroup.recipeGroups[id].ValidItems.Contains(requirement.type))) continue;
                                string expected = Language.GetTextValue(prefix + "MaterialDrop", Lang.GetItemNameValue(requirement.type),
                                    materialSources.Description(source));
                                requirement.stack--;
                                check(ClassPathManual.Guidance(stocked, stage, path).Where(expectedHints.Contains).SequenceEqual(new[] { expected }),
                                    $"Four Paths gives only the missing enemy material's source: {stage}/{path}/{language}");
                                requirement.stack++;
                            }
                        }
                        var stations = recipe.requiredTile.Select(tile => ContentSamples.ItemsByType.Values
                            .Where(item => item.createTile == tile).Select(item => Lang.GetItemNameValue(item.type)).ToArray()).ToArray();
                        check(lines.Any(line => ingredients.All(ingredient => line.Contains(ingredient, StringComparison.Ordinal))
                            && (stations.Length == 0
                                ? line.Contains(Language.GetTextValue("Mods.XianXia.ClassPaths.ByHand"), StringComparison.Ordinal)
                                : stations.All(names => names.Any(name => line.Contains(name, StringComparison.Ordinal))))),
                            $"native Four Paths recipe shows each named ingredient with its own quantity and every crafting station: {stage}/{path}/{language}");
                    }
                }
                check(sourceHints > 0, $"native Four Paths verifies non-empty registered drop guidance: {language}");
                var angler = new Player { active = true };
                var slagCrate = ModContent.GetInstance<Content.Items.Fishing.FurnaceFishingCrate>();
                string slagName = Lang.GetItemNameValue(slagCrate.BiomeMaterialType);
                string crateName = Lang.GetItemNameValue(slagCrate.Type);
                const string fishingPrefix = "Mods.XianXia.Items.SectLedger.Guidance.SummonMaterial";
                string fishing = Language.GetTextValue(fishingPrefix + "Crate", slagName, crateName, slagCrate.CatchBiome().DisplayName.Value);
                string openCrate = Language.GetTextValue(fishingPrefix + "CarriedCrate", slagName, crateName);
                string moveCrate = Language.GetTextValue(fishingPrefix + "CursorCrate", slagName, crateName);
                string[] FishPlan(int path) => ClassPathManual.Guidance(angler, 1, path).SelectMany(line => line.Split('\n')).ToArray();
                check(FishPlan(0).Count(line => line == fishing) == 1 && FishPlan(2).Contains(fishing),
                    $"native fishing source covers shared equipment and station slag once and station-only slag: {language}");
                var fishingContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
                try
                {
                    Main.netMode = NetmodeID.SinglePlayer;
                    Main.myPlayer = angler.whoAmI;
                    Main.mouseItem = new Item(slagCrate.Type);
                    check(FishPlan(0).Contains(moveCrate) && !FishPlan(0).Contains(fishing),
                        $"native Four Paths prefers a local cursor crate to fishing: {language}");
                    angler.inventory[57] = new Item(slagCrate.Type);
                    check(FishPlan(2).Contains(openCrate) && !FishPlan(2).Contains(moveCrate) && Main.mouseItem.stack == 1,
                        $"native Four Paths prioritizes carried station crate without consuming it: {language}");
                    angler.inventory[0] = new Item(slagCrate.BiomeMaterialType, 17);
                    // Isolate the forge's slag requirement from the hammer's ember subrecipe.
                    angler.inventory[1] = new Item(ModContent.ItemType<Content.Items.Materials.OldFurnaceEmber>(), 4);
                    check(FishPlan(0).Contains(openCrate), $"native forge still needs slag after equipment reservation: {language}");
                    angler.inventory[0].stack++;
                    check(!FishPlan(0).Contains(openCrate), $"native fully funded forge omits slag crate: {language}");
                }
                finally { (Main.netMode, Main.myPlayer, Main.mouseItem) = fishingContext; }
                var thunder = ModContent.GetInstance<Content.Items.Fishing.ThunderFishingCrate>();
                string feather = Lang.GetItemNameValue(thunder.BiomeMaterialType);
                string thunderName = Lang.GetItemNameValue(thunder.Type);
                string gate = Language.GetTextValue("Mods.XianXia.FishingGuide.RequiresHardmode");
                string future = Language.GetTextValue(prefix + "FutureFishing", feather, thunderName, thunder.CatchBiome().DisplayName.Value, gate);
                string lockedBag = Language.GetTextValue(fishingPrefix + "LockedCrate", feather, thunderName, gate);
                string lockedMouse = Language.GetTextValue(fishingPrefix + "LockedCursorCrate", feather, thunderName, gate);
                string openThunder = Language.GetTextValue(fishingPrefix + "CarriedCrate", feather, thunderName);
                string[] ThunderPlan() => ClassPathManual.Guidance(angler, 2, 0).ToArray();
                var worldContext = (Main.hardMode, Main.netMode, Main.myPlayer, Main.mouseItem);
                try
                {
                    Main.hardMode = false;
                    Main.netMode = NetmodeID.SinglePlayer;
                    Main.myPlayer = angler.whoAmI;
                    Main.mouseItem = new Item();
                    check(ThunderPlan().Contains(future) && future.Contains(gate) && future.Contains(feather),
                        $"native Four Paths describes the future fishing gate and biome: {language}");
                    Main.mouseItem = new Item(thunder.Type);
                    check(ThunderPlan().Contains(lockedMouse) && !ThunderPlan().Contains(future),
                        $"native Four Paths distinguishes a locked cursor crate: {language}");
                    angler.inventory[1] = new Item(thunder.Type);
                    string[] imported = ThunderPlan();
                    string stoneOpen = Language.GetTextValue(fishingPrefix + "CarriedCrate",
                        Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.LowGradeSpiritStone>()), crateName);
                    check(imported.Contains(lockedBag) && !imported.Contains(lockedMouse) && !imported.Contains(openThunder)
                        && imported.Contains(stoneOpen), $"native imported crate keeps the usable stone alternative: {language}");
                    Main.hardMode = true;
                    check(ThunderPlan().Contains(openThunder) && !ThunderPlan().Contains(lockedBag),
                        $"native Hardmode immediately unlocks an imported crate: {language}");
                    Main.hardMode = false;
                    check(ThunderPlan().Contains(lockedBag) && Main.mouseItem.stack == 1 && angler.inventory[1].stack == 1,
                        $"native earlier world relocks without consuming either crate: {language}");
                }
                finally { (Main.hardMode, Main.netMode, Main.myPlayer, Main.mouseItem) = worldContext; }
                var crafter = new Player { active = true };
                string NameOf(int type) => Lang.GetItemNameValue(type);
                foreach (var (level, path, a, b) in new[] {
                    (0, 1, ItemID.IronAnvil, ItemID.LeadAnvil),
                    (2, 0, ItemID.MythrilAnvil, ItemID.OrichalcumAnvil),
                    (4, 1, ItemID.AdamantiteForge, ItemID.TitaniumForge) })
                {
                    string optionA = NameOf(a) + " ×1", optionB = NameOf(b) + " ×1";
                    string[] options = ClassPathManual.Guidance(crafter, level, path).ToArray();
                    string[] chat = ClassPathManual.ChatLines(crafter, level, path).ToArray();
                    string Label(int route, int step) => Language.GetTextValue(prefix + "OptionStep", route, step, "");
                    int steps = level == 4 ? 1 : 2;
                    var routes = chat.Where(line => line.StartsWith(Label(1, 1)) || line.StartsWith(Label(2, 1))
                        || line.StartsWith(Label(1, 2)) || line.StartsWith(Label(2, 2))).ToArray();
                    check(options.Any(block => block.Contains(optionA) && block.Contains(optionB))
                        && routes.Length == 2 * steps && routes[steps - 1].Contains(optionA) && routes[^1].Contains(optionB)
                        && routes.Select((line, i) => line.StartsWith(Label(i / steps + 1, i % steps + 1))).All(value => value),
                        $"station chat labels each alternative and orders smelting before assembly: {level}/{language}");
                    check(chat.All(line => !string.IsNullOrWhiteSpace(line) && !line.Contains('\n') && !line.Contains("Mods.XianXia.")
                        && line.Count(c => c == '[') == line.Count(c => c == ']')),
                        "Four Paths chat messages preserve complete item links and omit empty lines");
                    crafter.inventory[0] = new Item(a == ItemID.IronAnvil ? ItemID.IronBar :
                        a == ItemID.MythrilAnvil ? ItemID.MythrilBar : ItemID.AdamantiteOre, 99);
                    var shortened = ClassPathManual.ChatLines(crafter, level, path).ToArray();
                    check(shortened.Any(line => line.StartsWith(Label(1, 1)) && line.Contains(optionA))
                        && !shortened.Any(line => line.StartsWith(Label(1, 2)))
                        && shortened.Any(line => line.StartsWith(Label(2, steps)) && line.Contains(optionB)),
                        "a stocked first route starts at assembly without skipping steps in the alternative");
                    crafter.inventory[0] = new Item();
                    foreach (int carried in new[] { a, b })
                    {
                        crafter.inventory[57] = new Item(carried);
                        check(!ClassPathManual.Guidance(crafter, level, path).Any(line => line.Contains(optionA) && line.Contains(optionB))
                            && crafter.inventory[57].stack == 1, "either carried station component suppresses both alternatives");
                    }
                    crafter.inventory[57] = new Item();
                }
                foreach (var (level, path, anvil, metal, mineral) in new[] {
                    (0, 1, ItemID.IronAnvil, ItemID.IronBar, ItemID.IronOre),
                    (0, 1, ItemID.LeadAnvil, ItemID.LeadBar, ItemID.LeadOre),
                    (2, 0, ItemID.MythrilAnvil, ItemID.MythrilBar, ItemID.MythrilOre),
                    (2, 0, ItemID.OrichalcumAnvil, ItemID.OrichalcumBar, ItemID.OrichalcumOre) })
                {
                    int Cost(int output, int ingredient) => Main.recipe.Take(Recipe.numRecipes)
                        .First(r => !r.Disabled && r.createItem.type == output && r.requiredItem.Any(i => i.type == ingredient))
                        .requiredItem.Single(i => i.type == ingredient).stack;
                    int bars = Cost(anvil, metal), orePerBar = Cost(metal, mineral);
                    // A group label such as "Iron or Lead Anvil" also ends in "Lead Anvil ×1".
                    string step = Language.GetTextValue(prefix + "Component", NameOf(anvil), 1, "#", "#", "#").Split('#')[0];
                    string OreLine() => ClassPathManual.Guidance(crafter, level, path)
                        .Single(line => line.Contains(step));
                    string oreIcon = $"[i:{mineral}]";
                    string empty = OreLine();
                    check(empty.Contains($"{oreIcon} {NameOf(mineral)} ×{bars * orePerBar}")
                        && empty.IndexOf(oreIcon, StringComparison.Ordinal) < empty.IndexOf(step, StringComparison.Ordinal),
                        $"Four Paths puts the full smelting cost before the anvil: {metal}/{language}");
                    crafter.inventory[0] = new Item(metal, bars - 2);
                    crafter.inventory[57] = new Item(mineral, orePerBar * 2 - 1);
                    string partial = OreLine();
                    check(partial.Contains($"{oreIcon} {NameOf(mineral)} ×{orePerBar * 2}")
                        && partial.Contains(Language.GetTextValue(prefix + "InventoryMissing", NameOf(mineral) + " ×1")),
                        $"Four Paths subtracts carried bars and ore from the chosen branch: {metal}/{language}");
                    crafter.inventory[57].stack++;
                    check(!OreLine().Contains(Language.GetTextValue(prefix + "InventoryMissing", NameOf(mineral) + " ×1"))
                        && crafter.inventory[0].stack == bars - 2 && crafter.inventory[57].stack == orePerBar * 2,
                        "exact ore coverage clears its shortage without consuming the inventory");
                    crafter.inventory[0].stack = bars;
                    check(!OreLine().Contains(oreIcon), "a full set of bars suppresses that anvil's smelting step");
                    crafter.inventory[0] = new Item();
                    crafter.inventory[57] = new Item();
                }
                crafter.inventory[0] = new Item(ItemID.HellstoneBar, 7);
                crafter.inventory[1] = new Item(ItemID.Hellstone, 8);
                crafter.inventory[2] = new Item(ItemID.Obsidian, 3);
                string ore = NameOf(ItemID.Hellstone);
                string bar = NameOf(ItemID.HellstoneBar);
                check(ClassPathManual.Guidance(crafter, 2, 1).Any(line => line.Contains(bar + " ×3")
                    && line.Contains(ore + " ×9") && line.Contains(NameOf(ItemID.Obsidian) + " ×3")
                    && line.Contains(Language.GetTextValue(prefix + "InventoryMissing", ore + " ×1"))),
                    "three missing Hellstone Bars use three batches and report one missing ore");
                crafter.inventory[0].stack = 10;
                check(!ClassPathManual.Guidance(crafter, 2, 1).Any(line => line.Contains(ore + " ×9"))
                    && crafter.inventory[1].stack == 8 && crafter.inventory[2].stack == 3,
                    "sufficient bars suppress smelting guidance without consuming ingredients");
                crafter.inventory[0] = new Item();
                crafter.inventory[1] = new Item();
                crafter.inventory[2] = new Item();
                var furnace = new Item(ModContent.ItemType<HeavenFireFurnace>());
                var altar = new Item(ModContent.ItemType<DaoSeveringAltar>());
                string furnaceName = Lang.GetItemNameValue(furnace.type);
                string altarName = Lang.GetItemNameValue(altar.type);
                string[] fullChain = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                crafter.adjTile[furnace.createTile] = true;
                string[] nearFurnace = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                crafter.adjTile[altar.createTile] = true;
                string[] nearAltar = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                crafter.adjTile[furnace.createTile] = crafter.adjTile[altar.createTile] = false;
                check(fullChain.Except(nearFurnace).Count() == 1 && nearFurnace.Except(nearAltar).Count() == 1
                    && fullChain.Except(nearAltar).First().Contains(furnaceName)
                    && fullChain.Except(nearAltar).Last().Contains(altarName),
                    $"native Four Paths lists the furnace before the altar and stops at nearby stations: {language}");
                string StationDrop(string material)
                {
                    int type = ModLoader.GetMod("XianXia").Find<ModItem>(material).Type;
                    var source = materialSources.ForItem(type).OrderByDescending(MaterialDropSources.IsUnlocked)
                        .ThenBy(entry => entry.Tier).ThenBy(entry => entry.NpcType).First();
                    return Language.GetTextValue(prefix + "StationDrop", Lang.GetItemNameValue(type), materialSources.Description(source));
                }
                string fragment = StationDrop("HeavenDaoFragment"), dust = StationDrop("DaoSeveringDust");
                check(fullChain.Single(line => line.Contains(fragment)).Contains(furnaceName)
                    && fullChain.Single(line => line.Contains(dust)).Contains(altarName)
                    && !fullChain.Any(line => line.Contains(StationDrop("Moonbone")))
                    && !nearFurnace.Any(line => line.Contains(fragment)) && nearFurnace.Any(line => line.Contains(dust))
                    && !nearAltar.Any(line => line.Contains(dust)), "Four Paths shows sources only for missing station steps and avoids shared equipment materials");
                int fragmentType = ModLoader.GetMod("XianXia").Find<ModItem>("HeavenDaoFragment").Type;
                crafter.inventory[57] = new Item(fragmentType, 11);
                check(ClassPathManual.Guidance(crafter, 5, 1).Count(line => line.Contains(fragment)) == 1,
                    "a one-unit station shortfall keeps its source");
                crafter.inventory[57].stack++;
                var supplied = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                check(!supplied.Any(line => line.Contains(fragment)) && supplied.Any(line => line.Contains(dust))
                    && crafter.inventory[57].stack == 12, "stocking one station ingredient hides only its own source");
                crafter.inventory[57] = new Item();
                int moonbone = ModLoader.GetMod("XianXia").Find<ModItem>("Moonbone").Type;
                int dustType = ModLoader.GetMod("XianXia").Find<ModItem>("DaoSeveringDust").Type;
                string moonName = Lang.GetItemNameValue(moonbone);
                string moonSource = StationDrop("Moonbone");
                crafter.inventory[1] = new Item(dustType, 12);
                crafter.inventory[2] = new Item(moonbone, 16);
                foreach (int extra in new[] { 0, 7, 8, 9 })
                {
                    crafter.inventory[57] = extra == 0 ? new Item() : new Item(moonbone, extra);
                    var plan = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                    string status = extra < 8 ? Language.GetTextValue(prefix + "StationMissing", $"{moonName} ×{8 - extra}") : complete;
                    check(plan.Any(line => line.Contains(altarName) && line.EndsWith(status))
                        && plan.Count(line => line.Contains(moonSource)) == (extra < 8 ? 1 : 0)
                        && crafter.inventory[2].stack == 16 && crafter.inventory[57].stack == extra,
                        $"Four Paths reserves sixteen Moonbone for equipment before counting the altar: {extra}/{language}");
                }
                crafter.inventory[57] = new Item();
                crafter.inventory[3] = altar;
                check(!ClassPathManual.Guidance(crafter, 5, 1).Any(line => line.Contains(moonSource)),
                    "a carried altar does not require a second allocation of Moonbone");
                crafter.inventory[3] = new Item();
                crafter.adjTile[altar.createTile] = true;
                check(!ClassPathManual.Guidance(crafter, 5, 1).Any(line => line.Contains(moonSource)),
                    "a nearby altar does not require a second allocation of Moonbone");
                crafter.adjTile[altar.createTile] = false;
                crafter.inventory[1] = new Item();
                crafter.inventory[2] = new Item();
                crafter.inventory[0] = furnace;
                string furnacePlacement = Language.GetTextValue("Mods.XianXia.ClassPaths.PlaceStation", furnaceName);
                string[] carriedFurnace = ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                check(carriedFurnace.Except(nearFurnace).SequenceEqual(new[] { furnacePlacement })
                    && carriedFurnace.Length == fullChain.Length && crafter.inventory[0].stack == 1,
                    $"native Four Paths stops at a carried prerequisite and keeps the dependent station recipe: {language}");
                crafter.inventory[0] = altar;
                string altarPlacement = Language.GetTextValue("Mods.XianXia.ClassPaths.PlaceStation", altarName);
                check(ClassPathManual.Guidance(crafter, 5, 1).Except(nearAltar).SequenceEqual(new[] { altarPlacement }),
                    $"native Four Paths skips the entire prerequisite chain when the final station is carried: {language}");
                crafter.inventory[0] = new Item();
                var cursorContext = (Main.netMode, Main.myPlayer, Main.mouseItem);
                try
                {
                    string[] Plan() => ClassPathManual.Guidance(crafter, 5, 1).ToArray();
                    string cursorFurnace = Language.GetTextValue(prefix + "PlaceCursorStation", furnaceName);
                    string cursorAltar = Language.GetTextValue(prefix + "PlaceCursorStation", altarName);
                    Main.netMode = NetmodeID.SinglePlayer;
                    Main.myPlayer = crafter.whoAmI;
                    Main.mouseItem = furnace.Clone();
                    check(Plan().SequenceEqual(carriedFurnace.Select(line => line == furnacePlacement ? cursorFurnace : line))
                        && cursorFurnace.Contains(furnaceName) && Main.mouseItem.stack == 1,
                        $"native cursor furnace keeps the dependent altar recipe without rebuilding the furnace: {language}");
                    Main.mouseItem = altar.Clone();
                    Main.netMode = NetmodeID.MultiplayerClient;
                    check(Plan().Except(nearAltar).SequenceEqual(new[] { cursorAltar }) && cursorAltar.Contains(altarName),
                        $"native cursor altar suppresses the full station chain: {language}");
                    crafter.inventory[57] = altar;
                    check(Plan().Except(nearAltar).SequenceEqual(new[] { altarPlacement }),
                        $"native carried altar takes precedence over a cursor copy: {language}");
                    crafter.inventory[57] = new Item();
                    crafter.adjTile[altar.createTile] = true;
                    check(Plan().SequenceEqual(nearAltar), $"native nearby altar suppresses cursor advice: {language}");
                    crafter.adjTile[altar.createTile] = false;
                    Main.myPlayer = (crafter.whoAmI + 1) % Main.maxPlayers;
                    check(Plan().SequenceEqual(fullChain), $"native remote station plan ignores local cursor: {language}");
                    Main.myPlayer = crafter.whoAmI;
                    Main.netMode = NetmodeID.Server;
                    check(Plan().SequenceEqual(fullChain) && Main.mouseItem.stack == 1,
                        $"native server station plan ignores local cursor: {language}");
                }
                finally { (Main.netMode, Main.myPlayer, Main.mouseItem) = cursorContext; }
                foreach (var (stage, name) in new[] { (4, "HeavenFireFurnace"), (5, "DaoSeveringAltar") })
                {
                    crafter.adjTile[furnace.createTile] = stage == 5;
                    int stationType = ModLoader.GetMod("XianXia").Find<ModItem>(name).Type;
                    var station = new Item(stationType);
                    string stationName = Lang.GetItemNameValue(stationType);
                    Recipe stationRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                        && recipe.createItem.type == stationType);
                    string placement = Language.GetTextValue("Mods.XianXia.ClassPaths.PlaceStation", stationName);
                    string[] missing = ClassPathManual.Guidance(crafter, stage, 1).ToArray();
                    string stationSupplies = Language.GetTextValue(prefix + "StationMissing", string.Join(", ",
                        stationRecipe.requiredItem.Where(i => !i.IsAir).OrderBy(i => stationRecipe.acceptedGroups.Any(id =>
                            RecipeGroup.recipeGroups[id].ValidItems.Contains(i.type))).Select(i =>
                            (stationRecipe.ProcessGroupsForText(i.type, out string group) ? group : Lang.GetItemNameValue(i.type)) + " ×" + i.stack)));
                    crafter.inventory[0] = station;
                    string[] carried = ClassPathManual.Guidance(crafter, stage, 1).ToArray();
                    string[] acquisition = missing.Except(carried).ToArray();
                    check(acquisition.Length == 1 && acquisition[0].Contains(stationName) && acquisition[0].EndsWith(stationSupplies)
                        && stationRecipe.requiredItem.All(item => acquisition[0].Contains($"×{item.stack}"))
                        && !acquisition[0].Contains("Mods.XianXia.") && !acquisition[0].Contains("{0}"),
                        $"native Four Paths shows one localized station recipe for a missing {name}: {language}");
                    check(carried.Contains(placement) && carried.Length == missing.Length,
                        $"native Four Paths replaces the acquisition hint with placement for carried {name}: {language}");
                    crafter.adjTile[station.createTile] = true;
                    string[] nearby = ClassPathManual.Guidance(crafter, stage, 1).ToArray();
                    check(!nearby.Contains(placement) && nearby.Length == carried.Length - 1 && crafter.inventory[0].stack == 1,
                        $"native Four Paths omits station acquisition when already in range of {name}: {language}");
                    crafter.adjTile[station.createTile] = false;
                    crafter.inventory[0] = new Item();
                }
            }
        }
        finally
        {
            Main.hardMode = hardMode;
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }


    private static void AuditClassPathCombatBaseline(Action<bool, string> check)
    {
        string environment = ModLoader.HasMod("CalamityMod") ? "Calamity" : "Vanilla";

        Main.netMode = NetmodeID.SinglePlayer;
        Main.myPlayer = 0;
        for (int stage = 0; stage < ClassPathRealms.Length; stage++)
        {
            var viewer = new Player { active = true, whoAmI = 0, statLife = 100 };
            Main.player[0] = viewer;
            var cultivation = viewer.GetModPlayer<XianXiaPlayer>();
            cultivation.discoveredSpiritualEnergy = true;
            cultivation.cultivationStage = ClassPathRealms[stage];
            viewer.ResetEffects();
            PlayerLoader.ResetEffects(viewer);
            viewer.UpdateEquips(0);
            viewer.UpdateArmorSets(0);
            var snapshot = cultivation.CaptureSnapshot();
            for (int path = 0; path < 4; path++)
            {
                var item = new Item(ClassPathManual.Candidate(stage, path));
                int damage = viewer.GetWeaponDamage(item);
                int mana = viewer.GetManaCost(item);
                var weapon = item.ModItem as CultivationWeaponItem;
                int spirits = weapon == null ? 0 : cultivation.GetSpiritualEnergyCost(weapon.GetSpiritCost(viewer));
                float slots = path == 3 ? ItemID.Sets.StaffMinionSlotsRequired[item.type] : 0f;
                check(damage > 0 && item.useTime > 0 && item.useAnimation > 0 && mana >= 0 && spirits >= 0
                    && (path != 3 || slots > 0f) && cultivation.CaptureSnapshot() == snapshot
                    && viewer.inventory.All(entry => entry.IsAir),
                    FormattableString.Invariant($"four-path combat baseline [{environment}] stage={stage}; realm={ClassPathRealms[stage]}; path={path}; item={item.ModItem.Name}; damage={damage}; useTime={item.useTime}; useAnimation={item.useAnimation}; mana={mana}; spirit={spirits}; ammo={item.useAmmo}; minionSlots={slots}; deploysArray={weapon?.DeploysArray == true}"));
            }
            AuditClassPathEquipmentTradeoff(check, viewer, stage);
        }
    }

    private static void AuditClassPathEquipmentTradeoff(Action<bool, string> check, Player unarmored, int stage)
    {
        var equipped = new Player { active = true, whoAmI = 0, statLife = 100 };
        var baseline = unarmored.GetModPlayer<XianXiaPlayer>();
        var state = equipped.GetModPlayer<XianXiaPlayer>();
        state.discoveredSpiritualEnergy = true;
        state.cultivationStage = baseline.cultivationStage;
        bool summonSet = stage == ClassPathRealms.Length - 1;
        equipped.armor[0] = new Item(summonSet ? ModContent.ItemType<MoonbonePactCrown>() : ModContent.ItemType<SpiritweaveHood>());
        equipped.armor[1] = new Item(summonSet ? ModContent.ItemType<MoonbonePactRobe>() : ModContent.ItemType<SpiritweaveRobe>());
        equipped.armor[2] = new Item(summonSet ? ModContent.ItemType<MoonbonePactLeggings>() : ModContent.ItemType<SpiritweaveLeggings>());
        var magic = new Item(ClassPathManual.Candidate(stage, 2));
        var summon = new Item(ClassPathManual.Candidate(stage, 3));
        int baselineMagicDamage = unarmored.GetWeaponDamage(magic);
        int baselineSummonDamage = unarmored.GetWeaponDamage(summon);
        var weapon = (CultivationWeaponItem)magic.ModItem;
        int baselineCost = baseline.GetSpiritualEnergyCost(weapon.GetSpiritCost(unarmored));
        int baselineSlots = unarmored.maxMinions;
        try
        {
            Main.player[0] = equipped;
            equipped.ResetEffects();
            PlayerLoader.ResetEffects(equipped);
            equipped.UpdateEquips(0);
            equipped.UpdateArmorSets(0);
            int magicDamage = equipped.GetWeaponDamage(magic);
            int summonDamage = equipped.GetWeaponDamage(summon);
            int cost = state.GetSpiritualEnergyCost(weapon.GetSpiritCost(equipped));
            bool tradeoff = summonSet
                ? summonDamage > baselineSummonDamage && equipped.maxMinions > baselineSlots && cost > baselineCost
                : magicDamage < baselineMagicDamage && cost <= baselineCost
                    && state.spiritualEnergyRegenBonus > baseline.spiritualEnergyRegenBonus;
            check(tradeoff && !string.IsNullOrEmpty(equipped.setBonus),
                $"native class path equipment tradeoff; stage={stage}; armor={equipped.armor[0].ModItem.Name}; magicDamage={baselineMagicDamage}->{magicDamage}; summonDamage={baselineSummonDamage}->{summonDamage}; spiritCost={baselineCost}->{cost}; slots={baselineSlots}->{equipped.maxMinions}; regen={baseline.spiritualEnergyRegenBonus}->{state.spiritualEnergyRegenBonus}");
        }
        finally
        {
            Main.player[0] = unarmored;
        }
    }

    private static void AuditClassPathDamageVariation(Action<bool, string> check, int defaultPercent)
    {
        var originalRandom = Main.rand;
        const int sampleCount = 256;
        const float baseDamage = 1000f;
        int[] Sample(int percent, float luck)
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1799);
            return Enumerable.Range(0, sampleCount).Select(_ => Main.DamageVar(baseDamage, percent, luck)).ToArray();
        }
        try
        {
            bool hasCalamity = ModLoader.TryGetMod("CalamityMod", out Mod calamity);
            bool knownPolicy = !hasCalamity || calamity.Version.ToString() == "2.2.4";
            foreach (int percent in new[] { defaultPercent, 10 })
            {
                int[] neutral = Sample(percent, 0f);
                int[] lucky = Sample(percent, 1f);
                int[] unlucky = Sample(percent, -1f);
                int cap = hasCalamity && percent == defaultPercent ? 5 : percent;
                check(!knownPolicy || (neutral.Min() == baseDamage - cap * 10 && neutral.Max() == baseDamage + cap * 10),
                    $"class path engine variation bounds; requested={percent}; samples={sampleCount}; min={neutral.Min()}; max={neutral.Max()}");
                check(!knownPolicy || (hasCalamity
                    ? neutral.SequenceEqual(lucky) && neutral.SequenceEqual(unlucky)
                    : lucky.Sum() > neutral.Sum() && neutral.Sum() > unlucky.Sum()),
                    $"class path engine variation luck; requested={percent}; unluckySum={unlucky.Sum()}; neutralSum={neutral.Sum()}; luckySum={lucky.Sum()}");
            }
        }
        finally
        {
            Main.rand = originalRandom;
        }
    }

    private static void AuditClassPathEndurance(Action<bool, string> check)
    {
        const int frames = 600, starterEnergy = 12, initialArrows = 5, fixtureWidth = 24, fixtureHeight = 12;
        var existing = Main.projectile.Where(projectile => projectile.active).ToHashSet();
        int npcSlot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => npc is { active: false });
        int secondNpcSlot = Array.FindLastIndex(Main.npc, Main.maxNPCs - 1, Main.maxNPCs, npc => npc is { active: false });
        check(npcSlot >= 0 && secondNpcSlot > npcSlot, "native class path combat fixture has two free target slots");
        NPC previousSecondNpc = Main.npc[secondNpcSlot];
        NPC previousNpc = Main.npc[npcSlot];
        var previousRandom = Main.rand;
        var previousText = Main.combatText;
        int x = Main.maxTilesX / 2, y = 24;
        var tiles = new AuditTileSnapshot[fixtureWidth, fixtureHeight];
        for (int col = 0; col < fixtureWidth; col++)
        for (int row = 0; row < fixtureHeight; row++)
            tiles[col, row] = AuditTileSnapshot.Capture(Main.tile[x + col, y + row]);
        Main.netMode = NetmodeID.SinglePlayer;
        Main.myPlayer = 0;
        NPC tracedTarget = null;
        var woodgrainStrikes = new List<(int Frame, int Damage, bool Crit)>();
        int tracedFrame = 0;
        ClassPathHitMode activeHitMode = ClassPathHitMode.Normal;
        int controlledHits = 0;
        int controlledCrits = 0;
        int variationHits = 0;
        var variationInputs = new HashSet<(float Scale, float Luck)>();
        NPC.HitInfo ConvertHit(HitInfoOriginal orig, ref NPC.HitModifiers modifiers, float damage,
            bool crit, float knockback, bool damageVariation, float luck)
        {
            bool noCriticals = activeHitMode is ClassPathHitMode.NoCriticals or ClassPathHitMode.NoCriticalsOrVariation;
            bool noVariation = activeHitMode is ClassPathHitMode.NoVariation or ClassPathHitMode.NoCriticalsOrVariation;
            bool normalizeVariation = activeHitMode == ClassPathHitMode.FixedSeedAtHitWith15PercentVariation;
            bool seedAtHit = normalizeVariation || activeHitMode == ClassPathHitMode.FixedSeedAtHit;
            if (!noCriticals && !noVariation && !seedAtHit)
                return orig(ref modifiers, damage, crit, knockback, damageVariation, luck);

            if (noCriticals)
                modifiers.DisableCrit();
            NPC.HitInfo hit;
            if (seedAtHit)
            {
                var incomingRandom = Main.rand;
                int incomingVariation = Main.DefaultDamageVariationPercent;
                variationInputs.Add((modifiers.DamageVariationScale.Value, luck));
                Main.rand = new Terraria.Utilities.UnifiedRandom(1798 + controlledHits);
                if (normalizeVariation)
                    Main.DefaultDamageVariationPercent = 15;
                try { hit = orig(ref modifiers, damage, crit, knockback, damageVariation, luck); }
                finally
                {
                    Main.rand = incomingRandom;
                    Main.DefaultDamageVariationPercent = incomingVariation;
                }
            }
            else
                hit = orig(ref modifiers, damage, !noCriticals && crit, knockback, !noVariation && damageVariation, luck);
            controlledHits++;
            if (hit.Crit)
                controlledCrits++;
            if (damageVariation && !noVariation)
                variationHits++;
            return hit;
        }
        int RecordStrike(StrikeOriginal orig, NPC target, NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction)
        {
            if (ReferenceEquals(target, tracedTarget))
                woodgrainStrikes.Add((tracedFrame, hit.Damage, hit.Crit));
            return orig(target, hit, fromNet, noPlayerInteraction);
        }
        using var strikeHook = new Hook(typeof(NPC).GetMethod(nameof(NPC.StrikeNPC),
            new[] { typeof(NPC.HitInfo), typeof(bool), typeof(bool) }), (StrikeObserver)RecordStrike);
        using var conversionHook = new Hook(typeof(NPC.HitModifiers).GetMethod(nameof(NPC.HitModifiers.ToHitInfo),
            new[] { typeof(float), typeof(bool), typeof(float), typeof(bool), typeof(float) }), (HitInfoObserver)ConvertHit);
        try
        {
            for (int col = 0; col < fixtureWidth; col++)
            for (int row = 0; row < fixtureHeight; row++)
            {
                Tile tile = Main.tile[x + col, y + row];
                tile.ClearEverything();
            }
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            int worldVariation = Main.DefaultDamageVariationPercent;
            AuditClassPathDamageVariation(check, worldVariation);
            // Defense values from Spirit Vein Wyrm, Black Furnace Iron Golem, Abyssal Star Womb,
            // Formless Sword Soul, Heaven Tablet Guardian and Moonbone Immortal.
            int[] bossDefenseByStage = { 6, 18, 30, 38, 48, 80 };
            var unarmoredMovingDamage = new int[ClassPathRealms.Length, 4];
            var lowEnergyOpeningCasts = new int[ClassPathRealms.Length, 4];
            foreach (var (moving, armored, grouped, fullEnergy, hitMode) in new[]
            {
                (false, false, false, false, ClassPathHitMode.Normal), (true, false, false, false, ClassPathHitMode.Normal),
                (true, true, false, false, ClassPathHitMode.Normal), (false, false, true, false, ClassPathHitMode.Normal),
                (false, false, false, true, ClassPathHitMode.Normal), (false, false, false, false, ClassPathHitMode.FixedSeed),
                (false, false, false, false, ClassPathHitMode.FixedSeedAtHit),
                (false, false, false, false, ClassPathHitMode.FixedSeedAtHitWith15PercentVariation),
                (false, false, false, false, ClassPathHitMode.NoCriticals), (false, false, false, false, ClassPathHitMode.NoVariation),
                (false, false, false, false, ClassPathHitMode.NoCriticalsOrVariation)
            })
            for (int stage = 0; stage < ClassPathRealms.Length; stage++)
            for (int path = 0; path < 4; path++)
            {
                bool fixedRolls = hitMode != ClassPathHitMode.Normal;
                Main.hardMode = stage >= 2;
                NPC.downedPlantBoss = stage >= 3;
                NPC.downedGolemBoss = stage >= 4;
                NPC.downedMoonlord = stage >= 5;
                DownedBossSystem.DownedSpiritVeinWyrm = stage >= 1;
                Item item = new(ClassPathManual.Candidate(stage, path));
                if (fullEnergy && item.ModItem is not CultivationWeaponItem)
                    continue;
                int minionCapacity = Math.Max(1, (int)ItemID.Sets.StaffMinionSlotsRequired[item.type]);
                var actor = new Player { active = true, whoAmI = 0, selectedItem = 0, maxMinions = minionCapacity, statLife = 100,
                    Center = new Vector2((x + 2) * 16, (y + fixtureHeight / 2) * 16) };
                Main.player[0] = actor;
                Main.rand = new Terraria.Utilities.UnifiedRandom(1125);
                var target = new NPC();
                target.SetDefaults(NPCID.Zombie);
                target.whoAmI = npcSlot;
                // The two-shot fan straddles the aim point at its steady attack distance.
                if (stage == 3 && path == 3)
                    target.height = 80;
                bool archiveOrb = stage == 5 && path == 2;
                int targetDistance = archiveOrb ? 200 : path == 2 && item.shootSpeed == 0f ? 16 : 96;
                Vector2 targetOrigin = actor.Center + new Vector2(targetDistance, 0);
                target.Center = targetOrigin;
                target.life = target.lifeMax = 100000;
                int defense = armored ? bossDefenseByStage[stage] : 0;
                target.defense = defense;
                target.active = true;
                Main.npc[npcSlot] = target;
                NPC secondary = null;
                if (grouped)
                {
                    secondary = new NPC();
                    secondary.SetDefaults(NPCID.Zombie);
                    secondary.whoAmI = secondNpcSlot;
                    int spacing = path == 2 && item.shootSpeed == 0f ? 8 : 22;
                    secondary.Center = target.Center + new Vector2(spacing, 0);
                    secondary.life = secondary.lifeMax = target.lifeMax;
                    secondary.defense = defense;
                    secondary.active = true;
                    Main.npc[secondNpcSlot] = secondary;
                }
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.discoveredSpiritualEnergy = true;
                state.cultivationStage = ClassPathRealms[stage];
                state.ResetEffects();
                actor.inventory[0] = item;
                var weapon = item.ModItem as CultivationWeaponItem;
                var source = new EntitySource_ItemUse_WithAmmo(actor, item, 0);
                int paidCost = weapon == null ? 0 : state.GetSpiritualEnergyCost(weapon.GetSpiritCost(actor));
                int initialEnergy = fullEnergy ? state.maxSpiritualEnergy : Math.Max(starterEnergy, paidCost);
                state.spiritualEnergy = initialEnergy;
                bool usesArrows = item.useAmmo == AmmoID.Arrow;
                if (usesArrows)
                    actor.inventory[54] = new Item(ItemID.WoodenArrow, initialArrows);
                int cadence = CombinedHooks.TotalUseTime(item.useTime, actor, item);
                int manaCost = 0;
                Projectile summoned = null;
                if (path == 3)
                {
                    manaCost = actor.GetManaCost(item);
                    actor.statMana = manaCost;
                    check(manaCost > 0 && item.ModItem.CanUseItem(actor) && actor.CheckMana(item, pay: true, blockQuickMana: true),
                        "native starter summon pays its adjusted mana cost at exact capacity");
                    item.ModItem.Shoot(actor, source, actor.Center, Vector2.Zero, item.shoot, actor.GetWeaponDamage(item), item.knockBack);
                    check(actor.HasBuff(item.buffType) && !item.ModItem.CanUseItem(actor),
                        "native starter summon starts its buff and refuses another instance");
                    summoned = Main.projectile.Single(shot => shot.active && shot.owner == actor.whoAmI
                        && shot.type == item.shoot && !existing.Contains(shot));
                }
                else if (!usesArrows)
                    check(cadence > 0 && paidCost > 0, $"native class path endurance has a positive cadence and spirit cost: stage={stage}; weapon={weapon.Name}");
                bool deploysArray = weapon?.DeploysArray == true;
                int accepted = 0, refused = 0, spent = 0, regenerated = 0, openingCasts = 0, openingDamage = 0;
                int damagingUpdates = 0, updateDamage = 0;
                controlledHits = controlledCrits = variationHits = 0;
                variationInputs.Clear();
                List<(int Frame, int Damage, int CritChance, int LifeLost)> woodgrainDamage = stage == 0 && path == 0
                    && !moving && !grouped && !fullEnergy && !armored ? new() : null;
                if (woodgrainDamage != null)
                    woodgrainStrikes.Clear();
                for (int frame = 0; frame < frames; frame++)
                {
                    if (moving)
                    {
                        float offset = 48f * MathF.Sin(frame * MathHelper.TwoPi / 120f);
                        Vector2 center = targetOrigin + new Vector2(0, offset);
                        target.velocity = center - target.Center;
                        target.Center = center;
                    }

                    if (path != 3 && frame % cadence == 0)
                    {
                        if (deploysArray)
                            actor.ownedProjectileCounts[item.shoot] = Main.projectile.Count(shot =>
                                shot.active && shot.owner == actor.whoAmI && shot.type == item.shoot);
                        int beforeShot = state.spiritualEnergy;
                        Vector2 aim = (target.Center - actor.Center).SafeNormalize(Vector2.UnitX);
                        bool fired = usesArrows
                            ? FireClassPathArrow(actor, item, aim)
                            : weapon.CanUseItem(actor) && WeaponShotTransactions.FirePrepared(actor, weapon, source,
                                actor.Center, aim * item.shootSpeed, item.shoot, actor.GetWeaponDamage(item), item.knockBack, false);
                        int cost = beforeShot - state.spiritualEnergy;
                        if (cost != (fired ? paidCost : 0))
                            check(false, $"class path endurance shot cost mismatch; moving={moving}; grouped={grouped}; fullEnergy={fullEnergy}; defense={defense}; stage={stage}; weapon={item.ModItem.Name}; frame={frame}; fired={fired}; cost={cost}; expected={paidCost}");
                        spent += cost;
                        if (fired)
                        {
                            accepted++;
                            if (frame < 120)
                                openingCasts++;
                            if (deploysArray)
                                check(state.arrayDeploymentCooldown == 480,
                                    $"class path array starts its deployment cooldown; stage={stage}; weapon={weapon.Name}");
                        }
                        else refused++;
                    }
                    if (summoned != null)
                    {
                        actor.ownedProjectileCounts[item.shoot] = summoned.active ? 1 : 0;
                        actor.UpdateBuffs(actor.whoAmI);
                        // Rebuild occupied minion slots during each simulated player tick.
                        actor.slotsMinions = 0;
                    }
                    if (target.immune[actor.whoAmI] > 0)
                        target.immune[actor.whoAmI]--;
                    if (secondary != null && secondary.immune[actor.whoAmI] > 0)
                        secondary.immune[actor.whoAmI]--;

                    int beforeRecovery = state.spiritualEnergy;
                    foreach (Projectile shot in Main.ActiveProjectiles)
                        if (shot.owner == actor.whoAmI && !existing.Contains(shot))
                        {
                            int lifeBeforeUpdate = target.life;
                            int projectileDamage = shot.damage;
                            int critChance = woodgrainDamage != null ? shot.CritChance : 0;
                            tracedTarget = woodgrainDamage != null ? target : null;
                            tracedFrame = frame;
                            if (fixedRolls)
                            {
                                var ongoingRandom = Main.rand;
                                Main.rand = new Terraria.Utilities.UnifiedRandom(1125 + frame);
                                activeHitMode = hitMode;
                                try { shot.Update(shot.whoAmI); }
                                finally { activeHitMode = ClassPathHitMode.Normal; Main.rand = ongoingRandom; }
                            }
                            else
                                shot.Update(shot.whoAmI);
                            tracedTarget = null;
                            int damageThisUpdate = lifeBeforeUpdate - target.life;
                            if (damageThisUpdate > 0)
                            {
                                damagingUpdates++;
                                updateDamage += damageThisUpdate;
                                woodgrainDamage?.Add((frame, projectileDamage, critChance, damageThisUpdate));
                            }
                        }

                    if (summoned != null && (!summoned.active || !actor.HasBuff(item.buffType)))
                        check(false, $"native starter spirit lost its lease: frame={frame}; active={summoned.active}; timeLeft={summoned.timeLeft}; buff={actor.HasBuff(item.buffType)}; owned={actor.ownedProjectileCounts[item.shoot]}; playerDead={actor.dead}");


                    if (!moving && archiveOrb && frame == 16)
                        check(target.life == target.lifeMax, "native Archive Star Codex deals no damage before its orb arms");

                    if (frame == 119)
                        openingDamage = target.lifeMax - target.life;

                    state.PostUpdate();
                    regenerated += state.spiritualEnergy - beforeRecovery;
                }

                if (path == 3)
                {
                    int activeSpirits = Main.projectile.Count(shot => shot.active && shot.owner == actor.whoAmI
                        && shot.type == item.shoot && !existing.Contains(shot));
                    check(activeSpirits == 1 && actor.HasBuff(item.buffType) && actor.statMana == 0
                        && actor.slotsMinions == ItemID.Sets.StaffMinionSlotsRequired[item.type]
                        && state.spiritualEnergy == initialEnergy + regenerated,
                        $"class path summoning endurance; moving={moving}; grouped={grouped}; fullEnergy={fullEnergy}; defense={defense}; stage={stage}; weapon={item.ModItem.Name}; frames={frames}; manaSpent={manaCost}; activeSpirits={activeSpirits}; slots={actor.slotsMinions}; regenerated={regenerated}");
                }
                else if (usesArrows)
                    check(accepted == initialArrows && refused > 0 && actor.inventory[54].IsAir && spent == 0
                        && state.spiritualEnergy == initialEnergy + regenerated,
                        $"class path arrow endurance; moving={moving}; grouped={grouped}; fullEnergy={fullEnergy}; defense={defense}; stage={stage}; weapon={item.ModItem.Name}; fired={accepted}; refused={refused}");
                else
                    check(accepted > 0 && (fullEnergy || refused > 0) && spent == accepted * paidCost && regenerated > 0
                        && state.spiritualEnergy == initialEnergy + regenerated - spent && state.spiritualEnergy >= 0,
                        $"class path spirit endurance; moving={moving}; grouped={grouped}; fullEnergy={fullEnergy}; defense={defense}; stage={stage}; weapon={weapon.Name}; frames={frames}; cadence={cadence}; initial={initialEnergy}; accepted={accepted}; refused={refused}; openingCasts={openingCasts}; spent={spent}; regenerated={regenerated}; remaining={state.spiritualEnergy}");
                if (weapon != null && !moving && !grouped && !fixedRolls)
                {
                    if (!fullEnergy)
                        lowEnergyOpeningCasts[stage, path] = openingCasts;
                    else
                        check(openingCasts >= lowEnergyOpeningCasts[stage, path],
                            $"class path full energy supports at least the same opening casts; stage={stage}; weapon={weapon.Name}; casts={openingCasts}; lowEnergyCasts={lowEnergyOpeningCasts[stage, path]}");
                }

                int targetDamage = target.lifeMax - target.life;
                if (moving && !armored)
                    unarmoredMovingDamage[stage, path] = targetDamage;
                if (armored)
                    check(targetDamage <= unarmoredMovingDamage[stage, path],
                        $"class path armor comparison; stage={stage}; weapon={item.ModItem.Name}; defense={defense}; damage={targetDamage}; unarmored={unarmoredMovingDamage[stage, path]}");
                check(target.active && targetDamage > 0 && damagingUpdates > 0 && updateDamage <= targetDamage,
                    FormattableString.Invariant($"class path target damage; moving={moving}; grouped={grouped}; fullEnergy={fullEnergy}; defense={defense}; stage={stage}; weapon={item.ModItem.Name}; update=projectile; frames={frames}; openingDamage={openingDamage}; damage={targetDamage}; dps={targetDamage * 60d / frames:F2}; damagingUpdates={damagingUpdates}; updateDamage={updateDamage}; hitMode={hitMode}"));
                if (hitMode is ClassPathHitMode.NoCriticals or ClassPathHitMode.NoVariation or ClassPathHitMode.NoCriticalsOrVariation)
                    check(controlledHits >= damagingUpdates && (hitMode == ClassPathHitMode.NoVariation || controlledCrits == 0),
                        $"class path controlled hit conversion; stage={stage}; weapon={item.ModItem.Name}; hitMode={hitMode}; conversions={controlledHits}; criticalHits={controlledCrits}");
                if (hitMode is ClassPathHitMode.FixedSeedAtHit or ClassPathHitMode.FixedSeedAtHitWith15PercentVariation)
                    check(controlledHits >= damagingUpdates && variationHits > 0 && variationInputs.Count > 0
                        && Main.DefaultDamageVariationPercent == worldVariation,
                        $"class path seeded hit conversion; stage={stage}; weapon={item.ModItem.Name}; hitMode={hitMode}; conversions={controlledHits}; criticalHits={controlledCrits}; variationHits={variationHits}; scaleLuck={string.Join(",", variationInputs.OrderBy(input => input.Scale).ThenBy(input => input.Luck).Select(input => FormattableString.Invariant($"{input.Scale}/{input.Luck}")))}");
                if (woodgrainDamage != null)
                {
                    check(woodgrainDamage.Count == damagingUpdates && woodgrainDamage.Sum(entry => entry.LifeLost) == targetDamage,
                        "woodgrain damage trace (frame/projectile damage/crit chance/life lost): " + string.Join(", ",
                            woodgrainDamage.Select(entry => $"{entry.Frame}/{entry.Damage}/{entry.CritChance}/{entry.LifeLost}")));
                    check(woodgrainStrikes.Count > 0 && woodgrainStrikes.Sum(hit => hit.Damage) == targetDamage,
                        $"woodgrain strike trace (hitMode={hitMode}; frame/damage/crit): " + string.Join(", ",
                            woodgrainStrikes.Select(hit => $"{hit.Frame}/{hit.Damage}/{hit.Crit}")));
                }
                if (secondary != null)
                {
                    int secondaryDamage = secondary.lifeMax - secondary.life;
                    bool requiresSecondaryDamage = stage == 4 && path == 2;
                    check(secondary.active && (requiresSecondaryDamage ? secondaryDamage > 0 : secondaryDamage >= 0),
                        FormattableString.Invariant($"class path group damage; stage={stage}; weapon={item.ModItem.Name}; primary={targetDamage}; secondary={secondaryDamage}; totalDps={(targetDamage + secondaryDamage) * 60d / frames:F2}"));
                    Main.npc[secondNpcSlot] = previousSecondNpc;
                }

                if (summoned != null)
                {
                    actor.ClearBuff(item.buffType);
                    int lifeBeforeCancellation = target.life;
                    summoned.Center = target.Center;
                    summoned.localNPCImmunity[npcSlot] = 0;
                    target.immune[actor.whoAmI] = 0;
                    actor.slotsMinions = 0;
                    summoned.Update(summoned.whoAmI);
                    check(!summoned.active && !actor.HasBuff(item.buffType) && target.life == lifeBeforeCancellation,
                        "native starter summon expires without contact damage when its buff is cancelled after endurance");

                    actor.slotsMinions = 0;
                    actor.ownedProjectileCounts[item.shoot] = 0;
                    check(!actor.CheckMana(item, pay: true, blockQuickMana: true) && actor.statMana == 0,
                        "native starter summon cannot pay for another cast from its depleted mana pool");

                    actor.statMana = manaCost;
                    check(item.ModItem.CanUseItem(actor) && actor.CheckMana(item, pay: true, blockQuickMana: true),
                        "native starter summon can pay for another cast at exact mana capacity after cancellation");
                    item.ModItem.Shoot(actor, source, actor.Center, Vector2.Zero, item.shoot, actor.GetWeaponDamage(item), item.knockBack);
                    check(actor.statMana == 0 && actor.HasBuff(item.buffType)
                        && Main.projectile.Count(shot => shot.active && shot.owner == actor.whoAmI && shot.type == item.shoot) == 1,
                        "native starter summon restores exactly one spirit and consumes its recast mana");
                }

                foreach (Projectile projectile in Main.projectile.Where(projectile => projectile.active && !existing.Contains(projectile)))
                    projectile.active = false;
                if (!moving && !grouped && stage == 0 && summoned != null)
                    ObserveStarterSummonUpdates(check, actor, item, target);
            }
        }
        finally
        {
            Main.npc[npcSlot] = previousNpc;
            Main.npc[secondNpcSlot] = previousSecondNpc;
            Main.rand = previousRandom;
            Main.combatText = previousText;
            for (int col = 0; col < fixtureWidth; col++)
            for (int row = 0; row < fixtureHeight; row++)
                tiles[col, row].Restore(Main.tile[x + col, y + row]);
            foreach (Projectile projectile in Main.projectile.Where(projectile => projectile.active && !existing.Contains(projectile)))
            {
                projectile.damage = 0;
                projectile.active = false;
            }
        }
    }
    private static bool FireClassPathArrow(Player actor, Item item, Vector2 aim)
    {
        if (!item.ModItem.CanUseItem(actor)
            || !actor.PickAmmo(item, out int type, out float speed, out int damage, out float knockback, out int ammo, false))
            return false;

        var source = new EntitySource_ItemUse_WithAmmo(actor, item, ammo);
        Vector2 velocity = aim * speed;
        if (!item.ModItem.Shoot(actor, source, actor.Center, velocity, type, damage, knockback))
            return false;

        int index = Projectile.NewProjectile(source, actor.Center, velocity, type, damage, knockback, actor.whoAmI);
        return index < Main.maxProjectiles;
    }

    private static void ObserveStarterSummonUpdates(Action<bool, string> check, Player owner, Item item, NPC target)
    {
        float previousSlots = owner.slotsMinions;
        bool previousTarget = target.active;
        try
        {
            foreach (var (hasTarget, resetSlots) in new[] { (true, false), (true, true), (false, true) })
            {
                target.active = hasTarget;
                owner.slotsMinions = 0;
                owner.ClearBuff(item.buffType);
                check(item.ModItem.CanUseItem(owner),
                    $"native summon observation can create a fresh spirit: target={hasTarget}; resetSlots={resetSlots}");
                var source = new EntitySource_ItemUse_WithAmmo(owner, item, 0);
                item.ModItem.Shoot(owner, source, owner.Center, Vector2.Zero, item.shoot, owner.GetWeaponDamage(item), item.knockBack);
                var spirit = Main.projectile.Single(shot => shot.active && shot.owner == owner.whoAmI && shot.type == item.shoot);
                var observations = new string[4];
                for (int frame = 0; frame < observations.Length; frame++)
                {
                    owner.ownedProjectileCounts[item.shoot] = spirit.active ? 1 : 0;
                    owner.UpdateBuffs(owner.whoAmI);
                    if (resetSlots)
                        owner.slotsMinions = 0;
                    if (spirit.active)
                        spirit.Update(spirit.whoAmI);
                    observations[frame] = $"{frame}:active={spirit.active},time={spirit.timeLeft},buff={owner.HasBuff(item.buffType)},friendly={spirit.friendly},slots={owner.slotsMinions},position={spirit.Center}";
                }
                check(owner.active && !owner.dead,
                    $"starter summon full-update observation; target={hasTarget}; resetSlots={resetSlots}; {string.Join(" | ", observations)}");
                spirit.active = false;
            }
        }
        finally
        {
            target.active = previousTarget;
            owner.slotsMinions = previousSlots;
        }
    }

}
