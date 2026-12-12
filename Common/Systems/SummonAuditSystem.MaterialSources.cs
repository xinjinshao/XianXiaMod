using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.ItemDropRules;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditMaterialSources(Action<bool,string> check)
    {
        bool hard = Main.hardMode, plant = NPC.downedPlantBoss, golem = NPC.downedGolemBoss, moon = NPC.downedMoonlord;
        var catalog = ModContent.GetInstance<MaterialDropSources>(); var mod = ModLoader.GetMod("XianXia");
        try {
            var enemies = mod.GetContent<ModNPC>().Where(n => EnemySpawnRules.RequiredTier(n.Name) >= 0).ToArray();
            check(enemies.Length == 17,"native material source catalog targets all seventeen ordinary enemy definitions");
            foreach (var enemy in enemies) {
                check(EnemySpawnRules.BiomeName(enemy.Name).Length > 0 && mod.Find<ModBiome>(EnemySpawnRules.BiomeName(enemy.Name)) != null,
                    "native material source enemy resolves a registered exploration biome");
                var drops = new List<DropRateInfo>();
                foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(enemy.Type,false)) rule.ReportDroprates(drops,new DropRateInfoChainFeed(1f));
                check(drops.Count > 0 && drops.Where(d => d.dropRate > 0).All(d => catalog.ForItem(d.itemId).Count(s => s.NpcType == enemy.Type) == 1),
                    "native material source catalog follows actual registered drops once per enemy and item");
            }
            check(catalog.ForItem(ModContent.ItemType<SpiritGel>()).Count == 3 && catalog.ForItem(ModContent.ItemType<LowGradeSpiritStone>()).Count == 2,
                "native material source catalog preserves multiple early enemy sources");
            check(catalog.ForItem(ModContent.ItemType<ArchiveRemnantLight>()).Single().Tier == 4 && catalog.ForItem(ItemID.DirtBlock).Count == 0,
                "native material source catalog identifies late archive material without inventing unrelated drops");
            var crates = mod.GetContent<CultivationFishingCrate>().ToArray();
            int stone = ModContent.ItemType<LowGradeSpiritStone>();
            check(crates.Length == 8 && crates.All(crate => catalog.FishingForItem(crate.BiomeMaterialType).Contains(crate))
                && catalog.FishingForItem(ItemID.DirtBlock).Count == 0,
                "native fishing source catalog indexes all eight registered biome crates and skips unrelated items");
            check(catalog.FishingForItem(stone).SequenceEqual(crates), "native spirit stone sources include every registered cultivation crate");
            var vendors = catalog.SpiritStoneVendors();
            int[] expectedVendors = { ModContent.NPCType<HerbSectApprentice>(), ModContent.NPCType<WanderingArtificer>(),
                ModContent.NPCType<TribulationObserver>(), ModContent.NPCType<ArchiveScrollSpirit>(), ModContent.NPCType<FallenHeavenMessenger>() };
            check(vendors.Count == expectedVendors.Length && expectedVendors.All(vendors.Contains),
                "native spirit stone source catalog finds the five unconditional registered town shops exactly once");
            var materials = mod.GetContent<ModItem>().Select(i => new Item(i.Type))
                .Where(i => catalog.ForItem(i.type).Count > 0 || catalog.FishingForItem(i.type).Count > 0).ToArray();
            int ironShard = ModContent.NPCType<IronShardSpirit>();
            int moth = ModContent.NPCType<MiasmaFlowerMoth>();
            int hawk = ModContent.NPCType<ThunderPatternHawk>();
            var catchBiomes = CultivationFishingRules.CrateSites().ToDictionary(site => site.Crate.Type, site => site.Biome.DisplayName.Value);
            var tideRewards = new Dictionary<int, int>
            {
                [ModContent.ItemType<SpiritTidePearl>()] = 1,
                [stone] = 20,
                [ModContent.ItemType<SpiritHerbSeeds>()] = 5,
                [ModContent.ItemType<QiRecoveryPill>()] = 2
            };
            foreach (var item in materials) for (int flags = 0; flags < 16; flags++) {
                Main.hardMode = (flags & 1) != 0; NPC.downedPlantBoss = (flags & 2) != 0;
                NPC.downedGolemBoss = (flags & 4) != 0; NPC.downedMoonlord = (flags & 8) != 0;
                var sources = catalog.ForItem(item.type); var lines = new List<TooltipLine>();
                check(item.TryGetGlobalItem<MaterialSourceHelp>(out var help),"native source tooltip is attached to actual material instances");
                help.ModifyTooltips(item,lines);
                var fishing = catalog.FishingForItem(item.type);
                bool stoneTooltip = item.type == stone;
                bool tideSource = item.type == ModContent.ItemType<ArtifactBlankShard>() || item.type == ModContent.ItemType<FurnaceSlagIron>();
                bool mothSource = item.type == ModContent.ItemType<HerbDew>() || item.type == ModContent.ItemType<CinnabarPowder>();
                bool hawkSource = item.type == ModContent.ItemType<ThunderPatternFeather>() || item.type == ModContent.ItemType<TribulationCloudDew>();
                check(lines.Count == sources.Count + (sources.Count > 0 ? 1 : 0) + (stoneTooltip ? 3 : fishing.Count)
                    + (tideSource ? 1 : 0) + (mothSource ? 1 : 0) + (hawkSource ? 1 : 0) + (tideRewards.ContainsKey(item.type) ? 1 : 0)
                    && lines.All(l => !l.Text.Contains("Mods.XianXia.") && !l.Text.Contains("{0}")),
                    "native source tooltip resolves all source lines and explicitly limits its scope");
                if (tideSource)
                    check(lines.Single(line => line.Name == "SpiritTideEnemySource" + ironShard).Text
                        == Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideEnemySource", Lang.GetNPCNameValue(ironShard), 2),
                        "native iron shard drops display the localized alternative surface source from tide wave two");
                if (mothSource)
                    check(lines.Single(line => line.Name == "SpiritTideEnemySource" + moth).Text
                        == Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideEnemySource", Lang.GetNPCNameValue(moth), 3),
                        "native moth drops display the localized alternative surface source from tide wave three");
                if (hawkSource)
                    check(lines.Single(line => line.Name == "SpiritTideEnemySource" + hawk).Text
                        == Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideEnemySource", Lang.GetNPCNameValue(hawk), 3),
                        "native hawk drops display the localized alternative surface source from tide wave three");
                foreach (var source in sources) {
                    string line = lines.Single(l => l.Name == "EnemySource" + source.NpcType).Text;
                    bool unlocked = EnemySpawnRules.Allows(source.Enemy,Main.hardMode,NPC.downedPlantBoss,NPC.downedGolemBoss,NPC.downedMoonlord);
                    check(line.Contains(Lang.GetNPCNameValue(source.NpcType)) && line.Contains(mod.Find<ModBiome>(source.Biome).DisplayName.Value)
                        && line.Contains(Language.GetTextValue("Mods.XianXia.MaterialSources." + (unlocked ? "Unlocked" : "Locked"))),
                        "native source tooltip tracks actual world gates while retaining enemy and biome names");
                }
                if (stoneTooltip)
                {
                    int expectedCrates = !Main.hardMode ? 3 : !NPC.downedPlantBoss ? 5 : !NPC.downedGolemBoss ? 6 : !NPC.downedMoonlord ? 7 : 8;
                    string expected = Language.GetTextValue("Mods.XianXia.MaterialSources.FishingStoneSource", 4, 8, expectedCrates, 8);
                    check(lines.Single(l => l.Name == "FishingStoneSource").Text == expected,
                        "native stone tooltip reports the expected unlock count across combinations of world flags");
                    string chest = lines.Single(l => l.Name == "UndergroundChestStoneSource").Text;
                    check(chest == Language.GetTextValue("Mods.XianXia.MaterialSources.UndergroundChestStoneSource",
                        SpiritChestSuppliesSystem.StoneMin, SpiritChestSuppliesSystem.StoneMax) && chest.Contains("4–8"),
                        "native stone tooltip reports the world-generation chest range at every world stage");
                    string shop = lines.Single(l => l.Name == "ShopStoneSource").Text;
                    check(expectedVendors.All(type => shop.Contains(Lang.GetNPCNameValue(type))),
                        "native stone tooltip shows the localized names of all registered sellers");
                    continue;
                }
                foreach (var crate in fishing)
                {
                    string line = lines.Single(l => l.Name == "FishingSource" + crate.Type).Text;
                    check(line.Contains(Lang.GetItemNameValue(crate.Type))
                        && line.Contains($"{CultivationFishingCrate.MaterialMin}–{CultivationFishingCrate.MaterialMax}")
                        && line.Contains(crate.OpeningStatusText()) && line.Contains(catchBiomes[crate.Type]) && !line.Contains("{4}"),
                        "native material tooltip displays its registered fishing crate, catch biome, yield and current world opening gate");
                }
            }
            var previousCulture = Language.ActiveCulture;
            bool previousHive = Main.notTheBeesWorld;
            try
            {
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    string honey = culture == GameCulture.CultureName.English ? "water or honey" : "\u6c34\u4e2d\u6216\u8702\u871c";
                    foreach (bool hive in new[] { false, true, false })
                    {
                        Main.notTheBeesWorld = hive;
                        foreach (var crate in crates)
                        {
                            var material = new Item(crate.BiomeMaterialType);
                            var hints = new List<TooltipLine>();
                            material.GetGlobalItem<MaterialSourceHelp>().ModifyTooltips(material, hints);
                            string text = hints.Single(line => line.Name == "FishingSource" + crate.Type).Text;
                            check(text.Contains(honey) == hive && text.Contains(crate.CatchBiome().DisplayName.Value)
                                && text.Contains(Lang.GetItemNameValue(crate.Type)) && text.Contains("2–4")
                                && text.Contains(crate.OpeningStatusText()) && !text.Contains('{'),
                                $"native fishing material hint tracks liquid for {crate.Name} in {culture}, hive={hive}");
                        }
                        var stoneLines = new List<TooltipLine>();
                        new Item(stone).ModItem.ModifyTooltips(stoneLines);
                        string hint = stoneLines.Single(line => line.Name == "SpiritVeinFishingSource").Text;
                        check(hint.Contains(honey) == hive && hint.Contains(Lang.GetItemNameValue(
                            ModContent.ItemType<global::XianXia.Content.Items.Fishing.SpiritVeinFishingCrate>())),
                            $"native stone fishing hint tracks liquid in {culture}, hive={hive}");
                    }
                    foreach (var (type, stack) in tideRewards.Append(new KeyValuePair<int, int>(ModContent.ItemType<SpiritGel>(), 0)))
                    {
                        var item = new Item(type);
                        var lines = new List<TooltipLine>();
                        item.GetGlobalItem<MaterialSourceHelp>().ModifyTooltips(item, lines);
                        var completion = lines.Where(line => line.Name == "SpiritTideCompletionSource").ToArray();
                        string expected = Language.GetTextValue("Mods.XianXia.MaterialSources.SpiritTideCompletionSource", stack);
                        check(stack == 0 ? completion.Length == 0 : completion.Length == 1
                            && completion[0].Text == expected && !expected.StartsWith("Mods.XianXia."),
                            $"native {item.Name} shows exactly its localized completion quantity when awarded by Spirit Tide");
                    }
                }
            }
            finally
            {
                Main.notTheBeesWorld = previousHive;
                LanguageManager.Instance.SetLanguage(previousCulture);
            }
            var before = catalog.ForItem(stone).ToArray();
            catalog.OnWorldUnload(); check(catalog.ForItem(stone).SequenceEqual(before),"native source cache rebuilds after world unload without duplicate entries");
            catalog.OnWorldLoad(); check(catalog.ForItem(stone).SequenceEqual(before),"native source cache rebuilds after world load");
        } finally { Main.hardMode = hard; NPC.downedPlantBoss = plant; NPC.downedGolemBoss = golem; NPC.downedMoonlord = moon; }
    }

    private static void AuditOrdinaryEnemyLoot(Action<bool, string> check)
    {
        const int samples = 128;
        var mod = ModLoader.GetMod("XianXia");
        var enemies = mod.GetContent<ModNPC>().Where(enemy => EnemySpawnRules.RequiredTier(enemy.Name) >= 0).ToArray();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        int previousMode = Main.GameMode;
        var previousRandom = Main.rand;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(2841);
            var player = new Player { active = true };
            for (int mode = 0; mode < 3; mode++)
            {
                Main.GameMode = mode;
                foreach (var enemy in enemies)
                {
                    var npc = new NPC();
                    npc.SetDefaults(enemy.Type);
                    npc.Center = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8, 400);
                    var rates = new List<DropRateInfo>();
                    foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(enemy.Type, false))
                        rule.ReportDroprates(rates, new DropRateInfoChainFeed(1f));
                    var registered = rates.ToDictionary(rate => rate.itemId);
                    var observed = rates.ToDictionary(rate => rate.itemId, _ => 0);
                    var seen = new HashSet<int>();
                    for (int sample = 0; sample < samples; sample++)
                    {
                        Main.ItemDropSolver.TryDropping(new DropAttemptInfo {
                            npc = npc, player = player, rng = Main.rand,
                            IsExpertMode = mode > 0, IsMasterMode = mode == 2,
                        });
                        seen.Clear();
                        foreach (Item item in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                        {
                            if (item.ModItem?.Mod == mod)
                            {
                                check(registered.TryGetValue(item.type, out var rate) && seen.Add(item.type)
                                    && item.stack >= rate.stackMin && item.stack <= rate.stackMax,
                                    $"native ordinary drop has registered type and stack: {enemy.Name}/{mode}/{item.ModItem.FullName}/{item.stack}");
                                observed[item.type]++;
                            }
                            item.active = false;
                        }
                    }

                    foreach (var rate in rates)
                    {
                        float frequency = observed[rate.itemId] / (float)samples;
                        string itemName = ItemLoader.GetItem(rate.itemId)?.FullName ?? "Terraria/" + ItemID.Search.GetName(rate.itemId);
                        check(frequency > 0f && (rate.dropRate == 1f ? frequency == 1f : Math.Abs(frequency - rate.dropRate) <= 0.17f),
                            $"native ordinary material frequency follows registered loot: {enemy.Name}/{mode}/{itemName}; observed={frequency}; expected={rate.dropRate}");
                    }
                }
            }
        }
        finally
        {
            foreach (Item item in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                item.active = false;
            Main.GameMode = previousMode;
            Main.rand = previousRandom;
        }
    }

    private static void AuditOrdinaryEnemyFatalLoot(Action<bool, string> check)
    {
        int slot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => npc is { active: false });
        check(slot >= 0, "native fatal enemy audit has an NPC slot");
        NPC previousNpc = Main.npc[slot];
        Player previousPlayer = Main.player[0];
        var previousKills = (int[])NPC.killCount.Clone();
        var previousRandom = Main.rand;
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        bool previousItemText = Main.showItemText;
        var previousRecipes = (int[])Main.availableRecipe.Clone();
        int previousRecipeCount = Main.numAvailableRecipes, previousFocusRecipe = Main.focusRecipe;
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(512);
            var npc = new NPC();
            npc.SetDefaults(ModContent.NPCType<WanderingSpiritSlime>());
            npc.whoAmI = slot;
            npc.Center = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8, 400);
            npc.active = true;
            Main.npc[slot] = npc;
            var receiver = new Player { active = true, whoAmI = 0, statLife = 100, Center = npc.Center };
            Main.player[0] = receiver;
            npc.lastInteraction = 0;
            npc.playerInteraction[0] = true;

            int gelType = ModContent.ItemType<SpiritGel>();
            Item[] GelDrops() => Main.item.Where(item => item.active && item.type == gelType && !existingItems.Contains(item)).ToArray();
            int previousLife = npc.life;
            npc.StrikeNPC(new NPC.HitInfo { Damage = 1, HitDirection = 1 });
            check(npc.active && npc.life == previousLife - 1 && GelDrops().Length == 0,
                "native ordinary enemy survives a nonfatal strike without producing gel");

            npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 1, HitDirection = 1 });
            var drops = GelDrops();
            check(!npc.active && drops.Length == 1 && drops[0].stack is >= 1 and <= 3,
                "native fatal slime strike produces one guaranteed gel stack in its registered range");

            npc.StrikeNPC(new NPC.HitInfo { Damage = 100, HitDirection = 1 });
            check(GelDrops().SequenceEqual(drops), "native repeat strike on a dead slime does not spawn another gel stack");

            var grab = typeof(Player).GetMethod("GrabItems",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            Item gel = drops[0];
            int quantity = gel.stack;
            int gelSlot = Array.IndexOf(Main.item, gel);
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.showItemText = false;
            gel.position = receiver.position;
            gel.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            gel.noGrabDelay = 0;
            for (int index = 0; index < 58; index++)
                receiver.inventory[index] = new Item(ItemID.DirtBlock, 9999);

            grab.Invoke(receiver, new object[] { 0 });
            check(Main.item[gelSlot].active && Main.item[gelSlot].stack == quantity
                && !receiver.inventory.Any(item => item.type == gelType),
                "native full backpack leaves the actual slime gel drop in the world");

            var gelStack = new Item(gelType);
            gelStack.stack = gelStack.maxStack - quantity;
            receiver.inventory[0] = gelStack;
            gel.FindOwner(gelSlot);
            grab.Invoke(receiver, new object[] { 0 });
            check(receiver.inventory[0].stack == gelStack.maxStack && !Main.item[gelSlot].active,
                $"native gel pickup fills exact capacity: inventory={receiver.inventory[0].stack}/{gelStack.maxStack}; active={Main.item[gelSlot].active}; remaining={Main.item[gelSlot].stack}; owner={gel.playerIndexTheItemIsReservedFor}; delay={gel.noGrabDelay}");
            grab.Invoke(receiver, new object[] { 0 });
            check(receiver.inventory.Where(item => item.type == gelType).Sum(item => item.stack) == gelStack.maxStack,
                "native repeated pickup after collecting the gel cannot duplicate its quantity");
        }
        finally
        {
            foreach (Item item in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                item.active = false;
            Array.Copy(previousKills, NPC.killCount, previousKills.Length);
            Main.npc[slot] = previousNpc;
            Main.player[0] = previousPlayer;
            Main.rand = previousRandom;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.showItemText = previousItemText;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = previousRecipeCount;
            Main.focusRecipe = previousFocusRecipe;
        }
    }

    private static void AuditShimmerBatchEligibility(Action<bool, string> check)
    {
        int arrow = ModContent.ItemType<global::XianXia.Content.Items.Weapons.CinnabarTalismanArrow>();
        int gel = ModContent.ItemType<SpiritGel>();
        int manual = ModContent.ItemType<global::XianXia.Content.Items.Guides.ClassPathManual>();
        var recipe = Main.recipe.Take(Recipe.numRecipes)
            .Single(candidate => !candidate.Disabled && candidate.createItem.type == arrow);
        check(recipe.createItem.stack == 50 && ItemID.Sets.ShimmerTransformToItem[arrow] < 0,
            "native cinnabar arrow fixture uses the fifty-arrow recipe rather than a direct transformation");
        check(!Main.recipe.Take(Recipe.numRecipes).Any(candidate => !candidate.Disabled && candidate.createItem.type == gel),
            "native gel fixture is a dropped material without a reverse crafting recipe");
        var manualRecipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == manual);
        check(manualRecipe.DecraftDisabled && manualRecipe.HasTile(TileID.WorkBenches)
            && ItemID.Sets.ShimmerTransformToItem[manual] < 0,
            "native Four Paths keeps its early workbench recipe while disabling both shimmer recovery routes");
        int moonbone = ModContent.ItemType<Moonbone>();
        var moonboneRecipe = Main.recipe.Take(Recipe.numRecipes)
            .Single(candidate => !candidate.Disabled && candidate.createItem.type == moonbone);
        check(moonboneRecipe.DecraftDisabled && ItemID.Sets.ShimmerTransformToItem[moonbone] < 0,
            "native Moonbone keeps its fishing conversion recipe without a reverse shimmer path into more valuable dust");
        var shopProducts = new[]
        {
            (ModContent.ItemType<Content.Items.Weapons.BrokenHeavenDecree>(), 3),
            (ModContent.ItemType<Content.Items.Weapons.CloudpiercerFlyingSword>(), 1),
            (ModContent.ItemType<Content.Items.Weapons.FormlessSwordWheel>(), 1),
            (ModContent.ItemType<Content.Items.Weapons.GreenwoodArrayPlate>(), 1),
            (ModContent.ItemType<Content.Items.Weapons.ThunderTalismanArrayPlate>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.BrokenHeavenCrownSeal>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.DaoSeveringRing>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.FurnaceHeartRing>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.LightningWardJade>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.NascentSoulJadeBox>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.QiGatheringPendant>(), 1),
            (ModContent.ItemType<Content.Items.Accessories.SpiritwoodCharm>(), 1),
            (ModContent.ItemType<FoundationPill>(), 2),
            (ModContent.ItemType<QiCondensingPill>(), 1),
            (ModContent.ItemType<TribulationResistingPill>(), 1),
        };
        foreach (var (type, recipeCount) in shopProducts)
        {
            var registered = Main.recipe.Take(Recipe.numRecipes).Where(entry => !entry.Disabled && entry.createItem.type == type).ToArray();
            check(registered.Length == recipeCount && registered.All(entry => entry.DecraftDisabled)
                && ItemID.Sets.ShimmerTransformToItem[type] < 0,
                $"native shop product {type} keeps every crafting variant but cannot refund its ingredients through shimmer");
        }

        var previousWorld = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        try
        {
            foreach (bool lateWorld in new[] { false, true })
            {
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = lateWorld;
                foreach (int count in new[] { 1, 49, 50, 51, 100 })
                {
                    var item = new Item(arrow, count);
                    check(item.CanShimmer() == (count >= recipe.createItem.stack)
                        && item.type == arrow && item.stack == count,
                        $"native shimmer eligibility follows the recipe batch without consuming arrows: {lateWorld}/{count}");
                }

                var material = new Item(gel, 50);
                check(!material.CanShimmer() && material.type == gel && material.stack == 50,
                    $"native uncraftable gel has no shimmer path at either world stage: {lateWorld}");
                var book = new Item(manual);
                check(!book.CanShimmer() && book.type == manual && book.stack == 1,
                    $"native shop-stocked Four Paths manual cannot be converted into fallen stars at either world stage: {lateWorld}");
                var bones = new Item(moonbone, 2);
                check(!bones.CanShimmer() && bones.type == moonbone && bones.stack == 2,
                    $"native Moonbone cannot be decrafted into dust at either world stage: {lateWorld}");
                foreach (var (type, _) in shopProducts)
                {
                    var product = new Item(type);
                    check(!product.CanShimmer() && product.type == type && product.stack == 1,
                        $"native shop product {type} cannot shimmer at either world stage: {lateWorld}");
                }
            }
        }
        finally
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = previousWorld;
        }
    }

    private static void AuditShimmerArrowReturns(Action<bool, string> check)
    {
        int arrow = ModContent.ItemType<global::XianXia.Content.Items.Weapons.CinnabarTalismanArrow>();
        int paper = ModContent.ItemType<TornTalismanPaper>();
        int powder = ModContent.ItemType<CinnabarPowder>();
        var convert = typeof(Item).GetMethod("GetShimmered",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            binder: null, types: Type.EmptyTypes, modifiers: null);
        check(convert != null, "native shimmer conversion entry point is present");
        var testCenter = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8, 400);
        var previousItems = (Item[])Main.item.Clone();
        var previousReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var previousRandom = Main.rand;
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[0];
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1168);
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.player[0] = new Player { whoAmI = 0, active = true, Center = testCenter };

            foreach (int count in new[] { 49, 50, 51, 100 })
            {
                for (int slot = 0; slot < Main.item.Length; slot++)
                    Main.item[slot] = new Item { whoAmI = slot };
                Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                Main.item[0] = new Item(arrow, count) {
                    active = true, whoAmI = 0, playerIndexTheItemIsReservedFor = 0,
                    Center = testCenter,
                };
                Item input = Main.item[0];
                if (input.CanShimmer())
                    convert!.Invoke(input, null);

                var totals = Main.item.Take(Main.maxItems).Where(item => item.active)
                    .GroupBy(item => item.type).ToDictionary(group => group.Key, group => group.Sum(item => item.stack));
                int batches = count / 50;
                check(totals.GetValueOrDefault(arrow) == count % 50
                    && totals.GetValueOrDefault(ItemID.WoodenArrow) == batches * 50
                    && totals.GetValueOrDefault(paper) == batches * 2
                    && totals.GetValueOrDefault(powder) == batches
                    && totals.Keys.All(type => type == arrow || type == ItemID.WoodenArrow || type == paper || type == powder),
                    $"native shimmer conversion returns complete arrow batches and preserves the remainder: {count}; totals={string.Join(",", totals)}");
            }
            AuditMoonboneShimmerPool(check);
        }
        finally
        {
            previousItems.CopyTo(Main.item, 0);
            previousReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.rand = previousRandom;
            Main.player[0] = previousPlayer;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
        }
    }

    private static void AuditMoonboneShimmerPool(Action<bool, string> check)
    {
        int centerX = Main.maxTilesX / 2, centerY = (int)Main.rockLayer + 12;
        var cells = new List<(Tile Tile, AuditTileSnapshot Previous)>();
        bool previousMoonLord = NPC.downedMoonlord;
        var center = new Microsoft.Xna.Framework.Vector2(centerX * 16 + 8, centerY * 16 + 8);
        try
        {
            for (int x = centerX - 3; x <= centerX + 3; x++)
            for (int y = centerY - 3; y <= centerY + 3; y++)
            {
                Tile tile = Main.tile[x, y];
                cells.Add((tile, AuditTileSnapshot.Capture(tile)));
                tile.ClearEverything();
                tile.LiquidType = LiquidID.Shimmer;
                tile.LiquidAmount = byte.MaxValue;
            }

            NPC.downedMoonlord = true;
            int moonbone = ModContent.ItemType<Moonbone>();
            for (int slot = 0; slot < Main.item.Length; slot++)
                Main.item[slot] = new Item { whoAmI = slot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            var bones = new Item(moonbone, 2) { active = true, whoAmI = 0, Center = center, playerIndexTheItemIsReservedFor = 0 };
            Main.item[0] = bones;
            check(Collision.WetCollision(bones.position, bones.width, bones.height) && Collision.shimmer,
                "native Moonbone hitbox intersects Shimmer before world update");
            bones.UpdateItem(0);
            check(bones.wet, "native world item update registers Moonbone as wet in the Shimmer pool");
            for (int tick = 1; tick < 60 && bones.active; tick++)
                bones.UpdateItem(0);
            check(bones.active && bones.type == moonbone && bones.stack == 2
                && Main.item.Take(Main.maxItems).Count(item => item.active) == 1,
                "native Moonbone in a Shimmer pool stays intact and emits no dust or other replacement");
        }
        finally
        {
            NPC.downedMoonlord = previousMoonLord;
            foreach (var (tile, previous) in cells) previous.Restore(tile);
        }
    }
}
