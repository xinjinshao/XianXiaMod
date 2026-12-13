using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Content.Items.Materials;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Stations;
using XianXia.Content.Tiles.Construction;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private const int FishedFoundationRouteStoneReserve = StarAbyssAuditStoneCost + SwordSoulAuditStoneCost
        + GuardianAuditStoneCost + InspectorAuditStoneCost + FurnaceAuditStoneCost + EarlyFishedTrialStoneCost;
    private const int CloudAuditStoneCost = 19;
    private const int EarlyFishedTrialStoneCost = WyrmAuditStoneCost + GardenAuditStoneCost + 2 * CloudAuditStoneCost
        + QiDrawingTalisman.SpiritStoneCost + QiCondensingPill.SpiritStoneCost;

    private static void AuditFishingCrates(Action<bool,string> check)
    {
        var specs=new[] { ("SpiritVeinFishingCrate",0,"SpiritGel"),("GreenwoodFishingCrate",0,"GreenwoodRoot"),("FurnaceFishingCrate",0,"FurnaceSlagIron"),("StarAbyssFishingCrate",1,"StarAbyssMembrane"),("ThunderFishingCrate",1,"ThunderPatternFeather"),("SectFishingCrate",2,"SectTrialToken"),("HeavenFishingCrate",3,"HeavenTabletRubbing"),("MoonboneFishingCrate",4,"ColdMoonDust") };
        var mod=ModContent.GetInstance<global::XianXia.XianXia>();
        Player previous=Main.player[0]; int mode=Main.netMode,local=Main.myPlayer;
        bool hard=Main.hardMode,plant=NPC.downedPlantBoss,golem=NPC.downedGolemBoss,moon=NPC.downedMoonlord; var random=Main.rand;
        var existing=Main.item.Where(i => i.active).ToHashSet();
        try {
            Main.netMode=NetmodeID.SinglePlayer;Main.myPlayer=0;Main.rand=new Terraria.Utilities.UnifiedRandom(314);
            var actor=new Player { whoAmI=0,active=true,statLife=100 };actor.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8,100);Main.player[0]=actor;
            int stone=mod.Find<ModItem>("LowGradeSpiritStone").Type;
            AuditFishingGuideText(check, stone);
            bool chinese = Language.ActiveCulture == GameCulture.FromCultureName(GameCulture.CultureName.Chinese);
            int foundationPill = ModContent.ItemType<FoundationPill>();
            int root = ModContent.ItemType<GreenwoodRoot>(), slag = ModContent.ItemType<FurnaceSlagIron>();
            int core = ModContent.ItemType<Content.Items.HandGenerated.LowGradeSpiritCore>();
            var foundationRecipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled
                && recipe.createItem.type == foundationPill).ToArray();
            check(foundationRecipes.Length == 2 && foundationRecipes.All(recipe =>
                    recipe.requiredTile.Contains(ModContent.TileType<AlchemyCauldronTile>())
                    && recipe.requiredItem.Any(item => item.type == root && item.stack == 4)
                    && recipe.requiredItem.Any(item => item.type == slag && item.stack == 4))
                && foundationRecipes.Any(recipe => recipe.requiredItem.Any(item => item.type == stone && item.stack == 10))
                && foundationRecipes.Any(recipe => recipe.requiredItem.Any(item => item.type == stone && item.stack == 6)
                    && recipe.requiredItem.Any(item => item.type == core && item.stack == 1)),
                "native paired starter crate materials contribute to both registered Foundation Pill recipes");
            check(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.HandGenerated.ColdMoonDust>())
                == (chinese ? "寒月尘" : "Cold Moon Dust"),
                "native Cold Moon Dust display name matches the localized Moonbone crafting guide terminology");
            foreach(var spec in specs) {
                int type=mod.Find<ModItem>(spec.Item1).Type,material=mod.Find<ModItem>(spec.Item3).Type;var original=new Item(type);
                check(ItemID.Sets.IsFishingCrate[type] && ItemID.Sets.IsFishingCrateHardmode[type]==(spec.Item2>0) && original.consumable,"native registered fishing crate has actual crate tier and consumable flags: "+spec.Item1);
                var tooltips = new System.Collections.Generic.List<TooltipLine>();
                original.ModItem.ModifyTooltips(tooltips);
                string stoneName = Lang.GetItemNameValue(stone), materialName = Lang.GetItemNameValue(material);
                string contents = chinese ? $"内含4–8枚{stoneName}和2–4份{materialName}。"
                    : $"Contains 4–8 × {stoneName} and 2–4 × {materialName}.";
                check(tooltips.Single(line => line.Name == "CrateContents").Text == contents,
                    "native registered crate tooltip resolves reward names, ranges and units: " + spec.Item1);
                var crate = (CultivationFishingCrate)original.ModItem;
                if (crate is SpiritVeinFishingCrate)
                {
                    int talisman = ModContent.ItemType<QiDrawingTalisman>();
                    var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled
                        && entry.createItem.type == talisman);
                    int stones = recipe.requiredItem.Single(item => item.type == stone).stack;
                    int gel = recipe.requiredItem.Single(item => item.type == material).stack;
                    check(recipe.requiredItem.Count == 2 && recipe.requiredTile.SequenceEqual(new int[] { TileID.WorkBenches })
                        && stones <= CultivationFishingCrate.StoneMin && gel <= CultivationFishingCrate.MaterialMin,
                        "native minimum Spirit Vein Crate rewards cover the complete registered talisman recipe at a Work Bench");
                    string bench = Lang.GetItemNameValue(ItemID.WorkBench);
                    string talismanName = Lang.GetItemNameValue(talisman);
                    string expectedHint = chinese
                        ? $"在{bench}用{stones}枚{stoneName}和{gel}份{materialName}制作{talismanName}，使用后即可引气。"
                        : $"Combine {stones} × {stoneName} and {gel} × {materialName} at a {bench} to craft a {talismanName}. Use it to awaken your Qi.";
                    check(tooltips.Count(line => line.Name == "QiAwakeningRecipe" && line.Text == expectedHint) == 1
                        && tooltips.Any(line => line.Name == "WorldOpeningStatus" && line.Text == crate.OpeningStatusText()),
                        "native Spirit Vein Crate explains the localized talisman recipe and use alongside opening status");
                }
                if (crate is GreenwoodFishingCrate or FurnaceFishingCrate)
                {
                    string hint = tooltips.Single(line => line.Name == "FoundationFishingRecipe").Text;
                    check(hint.Contains(Lang.GetItemNameValue(foundationPill), StringComparison.Ordinal)
                        && hint.Contains(CultivationStatusText.FoundationRecipeHint(), StringComparison.Ordinal)
                        && hint.Contains(CultivationStatusText.FoundationStoneOptions(), StringComparison.Ordinal)
                        && !hint.Contains("Mods.XianXia.") && !hint.Contains("{")
                        && tooltips.Any(line => line.Name == "WorldOpeningStatus"),
                        "native starter crate retains opening status and explains both Foundation Pill routes");
                }
                if (crate is SectFishingCrate)
                    AuditCrateSummonCrafting(check, tooltips, stone, material,
                        (ModContent.ItemType<SummonSectTrialToken>(), 25),
                        (ModContent.ItemType<SummonSectTrialTokenGreenwoodMedicineKingEcho>(), 28));
                if (crate is HeavenFishingCrate)
                    AuditCrateSummonCrafting(check, tooltips, stone, material,
                        (ModContent.ItemType<SummonHeavenTabletRubbing>(), 31),
                        (ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>(), 34));
                Item[] variants={ original,original.Clone(),ItemIO.Load(ItemIO.Save(original)) };
                for(int flags=0;flags<16;flags++) {
                    Main.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
                    bool expected=(spec.Item2==0||Main.hardMode)&&(spec.Item2<2||NPC.downedPlantBoss)&&(spec.Item2<3||NPC.downedGolemBoss)&&(spec.Item2<4||NPC.downedMoonlord);
                    check(variants.All(i => ItemLoader.CanRightClick(i)==expected),"native right-click gate rechecks current world progression for original clone and saved crate: "+spec.Item1+"/"+flags);
                    if ((flags is 0 or 1) && crate is StarAbyssFishingCrate)
                    {
                        var crateLines = new List<TooltipLine>();
                        var materialLines = new List<TooltipLine>();
                        crate.ModifyTooltips(crateLines);
                        new Item(material).ModItem.ModifyTooltips(materialLines);
                        string hint = crateLines.Single(line => line.Name == "StarAbyssMembraneCrafting").Text;
                        int[] hintedItems = { stone, ModContent.ItemType<StarEclipseCrystal>(),
                            ModContent.ItemType<SummonStarAbyssMembrane>(), ModContent.ItemType<StarAbyssForbiddenTalisman>() };
                        check(hint == materialLines.Single(line => line.Name == "StarAbyssMembraneCrafting").Text
                            && hintedItems.All(item => hint.Contains(Lang.GetItemNameValue(item), StringComparison.Ordinal))
                            && !hint.Contains("Mods.XianXia.") && !hint.Contains("{")
                            && crateLines.Single(line => line.Name == "WorldOpeningStatus").Text == Language.GetTextValue(
                                "Mods.XianXia.FishingGuide." + (expected ? "Ready" : "RequiresHardmode")),
                            "native Star Abyss crate and membrane share both localized altar recipes while retaining the world gate");
                    }
                    if ((flags is 0 or 1) && crate is ThunderFishingCrate)
                    {
                        var crateLines = new List<TooltipLine>();
                        var featherLines = new List<TooltipLine>();
                        crate.ModifyTooltips(crateLines);
                        new Item(material).ModItem.ModifyTooltips(featherLines);
                        string hint = crateLines.Single(line => line.Name == "ThunderFeatherCrafting").Text;
                        check(hint == featherLines.Single(line => line.Name == "ThunderFeatherCrafting").Text
                            && hint.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Stations.ThunderPatternForge>()), StringComparison.Ordinal)
                            && hint.Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Bosses.ThunderMarshJiao>()), StringComparison.Ordinal)
                            && hint.Contains(Lang.GetItemNameValue(ItemID.MythrilAnvil), StringComparison.Ordinal)
                            && hint.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.HandGenerated.ThunderMarshJiaoWing>()), StringComparison.Ordinal)
                            && !hint.Contains("Mods.XianXia.") && !hint.Contains("{")
                            && crateLines.Single(line => line.Name == "WorldOpeningStatus").Text == Language.GetTextValue(
                                "Mods.XianXia.FishingGuide." + (expected ? "Ready" : "RequiresHardmode")),
                            "native Thunder crate and feather share localized equipment uses while preserving the crate gate");
                    }
                    if (flags == (1 << spec.Item2) - 1)
                    {
                        var openingLines = new List<TooltipLine>();
                        crate.ModifyTooltips(openingLines);
                        check(openingLines.Single(line => line.Name == "WorldOpeningStatus").Text
                            == Language.GetTextValue("Mods.XianXia.FishingGuide.Ready"),
                            $"native crate tooltip becomes ready at its earliest eligible progression: {spec.Item1}");
                        actor.OpenFishingCrate(type);
                        Item[] firstDrops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                        check(firstDrops.Length == 2
                            && firstDrops.Count(item => item.type == stone && item.stack is >= 4 and <= 8) == 1
                            && firstDrops.Count(item => item.type == material && item.stack is >= 2 and <= 4) == 1,
                            $"native crate pays both rewards at its earliest eligible progression: {spec.Item1}");
                        foreach (Item drop in firstDrops)
                            drop.active = false;
                    }
                    if ((flags is 0 or 15) && original.ModItem is MoonboneFishingCrate moonCrate)
                    {
                        var lines = new List<TooltipLine>();
                        moonCrate.ModifyTooltips(lines);
                        string conversion = CultivationStatusText.MoonboneConversionHint();
                        check(lines.Single(line => line.Name == "MoonboneConversion").Text == conversion
                            && conversion.Contains(Lang.GetItemNameValue(material), StringComparison.Ordinal)
                            && conversion.Contains(Lang.GetItemNameValue(ModContent.ItemType<Moonbone>()), StringComparison.Ordinal)
                            && !conversion.Contains("Mods.XianXia.") && !conversion.Contains("{")
                            && lines.Single(line => line.Name == "WorldOpeningStatus").Text == moonCrate.OpeningStatusText(),
                            "native Moonbone crate describes converting its dust while retaining the actual opening status");
                    }
                    if (!expected)
                    {
                        actor.OpenFishingCrate(type);
                        check(!Main.item.Any(item => item.active && !existing.Contains(item)),
                            $"native direct opening emits no loot for locked {spec.Item1}/{flags}");
                    }
                }
                Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
                for(int sample=0;sample<8;sample++) {
                    actor.OpenFishingCrate(type);Item[] drops=Main.item.Where(i => i.active&&!existing.Contains(i)).ToArray();
                    int Count(int id)=>drops.Where(i => i.type==id).Sum(i => i.stack);
                    check(Count(stone) is >=4 and <=8,"native actual fishing crate opening yields advertised spirit stone range: "+spec.Item1);
                    check(Count(material) is >=2 and <=4,"native actual fishing crate opening yields independent expected biome material range: "+spec.Item1);
                    check(drops.Length==2&&drops.All(i => i.type==stone||i.type==material),"native actual fishing crate opening emits exactly two intended rewards without extra rare progression loot: "+spec.Item1);
                    if (sample == 0 && original.ModItem is MoonboneFishingCrate)
                        AuditFishedMoonboneRecipe(check, actor, drops.Single(item => item.type == material));
                    foreach(var drop in drops)drop.active=false;
                }
            }
            AuditProtectedFishingCatches(check, actor);
            AuditConstructedBiomeCrateCatches(check, actor);
            AuditFishingPond<ShallowSpiritVeinsBiome, SpiritVeinConstructedTile, SpiritVeinFishingCrate>(check, actor,
                ShallowSpiritVeinsBiome.RequiredTiles);
            var foundationIngredients = new Dictionary<int, TagCompound>();
            AuditFishingPond<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(check, actor,
                GreenwoodHerbGardenBiome.RequiredTiles, foundationIngredients);
            AuditFishingPond<SunkenFurnaceVeinBiome, FurnaceConstructedTile, FurnaceFishingCrate>(check, actor,
                SunkenFurnaceVeinBiome.RequiredTiles, foundationIngredients);
            AuditFishingPond<ThunderMarshCloudsBiome, ThunderConstructedTile, ThunderFishingCrate>(check, actor,
                ThunderMarshCloudsBiome.RequiredTiles);
            var carriedRouteIngredients = new Dictionary<int, TagCompound>();
            AuditFishingPond<StarAbyssRiftBiome, StarAbyssConstructedTile, StarAbyssFishingCrate>(check, actor,
                StarAbyssRiftBiome.RequiredTiles, carriedRouteIngredients);
            AuditFishingPond<TenThousandSectsRuinsBiome, SectRuinConstructedTile, SectFishingCrate>(check, actor,
                TenThousandSectsRuinsBiome.RequiredTiles);
            AuditFishingPond<MoonboneAbyssBiome, MoonboneConstructedTile, MoonboneFishingCrate>(check, actor,
                MoonboneAbyssBiome.RequiredTiles, carriedRouteIngredients);
            AuditFishingPond<FallenHeavenPalaceBiome, FallenHeavenConstructedTile, HeavenFishingCrate>(check, actor,
                FallenHeavenPalaceBiome.RequiredTiles, carriedRouteIngredients);
        } finally {
            foreach(var item in Main.item.Where(i => i.active&&!existing.Contains(i)))item.active=false;
            Main.player[0]=previous;Main.netMode=mode;Main.myPlayer=local;Main.rand=random;Main.hardMode=hard;NPC.downedPlantBoss=plant;NPC.downedGolemBoss=golem;NPC.downedMoonlord=moon;
        }
        check(ReferenceEquals(Main.player[0],previous)&&Main.item.Where(i => i.active).ToHashSet().SetEquals(existing)&&Main.hardMode==hard&&NPC.downedPlantBoss==plant&&NPC.downedGolemBoss==golem&&NPC.downedMoonlord==moon,"native fishing crate audit restores player rewards randomness and world progression");
    }

    private static void AuditCrateSummonCrafting(Action<bool, string> check, List<TooltipLine> lines, int stone, int material,
        params (int Type, int Stones)[] summons)
    {
        string hint = lines.Single(line => line.Name == "CrateSummonCrafting").Text;
        check(hint.Contains(Lang.GetItemNameValue(stone), StringComparison.Ordinal)
            && !hint.Contains("Mods.XianXia.") && !hint.Contains("{")
            && lines.Any(line => line.Name == "WorldOpeningStatus"),
            "native summon crate tooltip resolves the supplemental ingredient and retains the opening status");
        foreach (var (summon, cost) in summons)
        {
            var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == summon);
            check(hint.Contains(Lang.GetItemNameValue(summon), StringComparison.Ordinal)
                && recipe.requiredTile.Contains(TileID.DemonAltar)
                && recipe.requiredItem.Count(item => !item.IsAir) == 2
                && recipe.requiredItem.Any(item => item.type == material && item.stack == 1)
                && recipe.requiredItem.Any(item => item.type == stone && item.stack == cost),
                "native crate tooltip identifies a summon craftable from its material and spirit stones at an evil altar");
        }
    }

    private static Item AuditFishedMoonboneRecipe(Action<bool, string> check, Player actor, Item dust)
    {
        int moonbone = ModContent.ItemType<Moonbone>();
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => entry.createItem.type == moonbone && !entry.Disabled);
        var previous = (NPC.downedMoonlord, actor.adjTile[TileID.WorkBenches], actor.inventory[0], Main.mouseItem,
            Main.numAvailableRecipes, Main.focusRecipe, Main.showItemText);
        int[] recipes = (int[])Main.availableRecipe.Clone();
        bool Available()
        {
            Recipe.FindRecipes();
            return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
        }
        try
        {
            Main.mouseItem = new Item();
            Main.showItemText = false;
            actor.inventory[0] = dust.Clone();
            actor.adjTile[TileID.WorkBenches] = true;
            NPC.downedMoonlord = false;
            check(!Available(), "native carried Cold Moon Dust cannot craft Moonbone before Moon Lord");
            NPC.downedMoonlord = true;
            actor.adjTile[TileID.WorkBenches] = false;
            check(!Available(), "native fishing-to-Moonbone recipe requires the Work Bench");
            actor.adjTile[TileID.WorkBenches] = true;
            check(Available(), "native opened Moonbone crate supplies enough dust for the registered conversion");
            Main.CraftItem(recipe);
            check(Main.mouseItem.type == moonbone && Main.mouseItem.stack == 1
                && actor.inventory[0].stack == dust.stack - 2,
                "native crafting spends exactly two crate dust and delivers one Moonbone to the cursor");
            return Main.mouseItem.Clone();
        }
        finally
        {
            (NPC.downedMoonlord, actor.adjTile[TileID.WorkBenches], actor.inventory[0], Main.mouseItem,
                Main.numAvailableRecipes, Main.focusRecipe, Main.showItemText) = previous;
            recipes.CopyTo(Main.availableRecipe, 0);
        }
    }

    private static void AuditFishingGuideText(Action<bool, string> check, int stone)
    {
        const string prefix = "Mods.XianXia.FishingGuide.";
        string[] gates = { "RequiresHardmode", "RequiresPlantera", "RequiresGolem", "RequiresMoonLord" };
        var expectedSites = new (string Name, int Tier)[]
        {
            (nameof(ShallowSpiritVeinsBiome), 0), (nameof(GreenwoodHerbGardenBiome), 0), (nameof(SunkenFurnaceVeinBiome), 0),
            (nameof(StarAbyssRiftBiome), 1), (nameof(ThunderMarshCloudsBiome), 1), (nameof(TenThousandSectsRuinsBiome), 2),
            (nameof(FallenHeavenPalaceBiome), 3), (nameof(MoonboneAbyssBiome), 4)
        };
        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                AuditEarlyPillStoneSources(check, ModContent.GetInstance<SectLedger>());
                string stoneName = Lang.GetItemNameValue(stone);
                var beginner = new Player();
                int gel = ModContent.ItemType<SpiritGel>();
                string slime = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.SpiritGelSource").Format(
                    Lang.GetItemNameValue(gel), Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Enemies.WanderingSpiritSlime>()));
                string ore = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.TalismanStoneMining").Format(
                    Language.GetTextValue("Mods.XianXia.Tiles.SpiritOreTile.MapEntry"),
                    ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value, Lang.GetItemNameValue(ItemID.CopperPickaxe));
                beginner.inventory[0] = new Item(stone, QiDrawingTalisman.SpiritStoneCost);
                string[] gelOnly = SectLedger.GetPreparation(beginner).Split('\n');
                check(gelOnly.Contains(slime) && !slime.Contains("Mods.XianXia.") && !gelOnly.Contains(ore),
                    $"native {culture} talisman preparation names the slime when only gel is missing");
                beginner.inventory[0] = new Item(gel, QiDrawingTalisman.SpiritGelCost);
                string[] stonesOnly = SectLedger.GetPreparation(beginner).Split('\n');
                check(!stonesOnly.Contains(slime),
                    $"native {culture} talisman preparation omits the slime after collecting enough gel");
                check(stonesOnly.Contains(ore) && !ore.Contains("Mods.XianXia.")
                    && new Item(ItemID.CopperPickaxe).pick >= ModContent.GetInstance<Content.Tiles.SpiritOreTile>().MinPick,
                    $"native {culture} talisman preparation shows mineable natural ore when only stones are missing");
                string separator = Language.GetTextValue(prefix + "BiomeSeparator");
                string BiomeList(Func<int, bool> include) => string.Join(separator, expectedSites.Where(site => include(site.Tier))
                    .Select(site => Language.GetTextValue($"Mods.XianXia.Biomes.{site.Name}.DisplayName")));
                for (int flags = 0; flags < 16; flags++)
                {
                    bool hardmode = (flags & 1) != 0, plantera = (flags & 2) != 0;
                    bool golem = (flags & 4) != 0, moonLord = (flags & 8) != 0;
                    int tier = !hardmode ? 0 : !plantera ? 1 : !golem ? 2 : !moonLord ? 3 : 4;
                    string[] lines = CultivationFishingRules.GetGuidance(hardmode, plantera, golem, moonLord).Split('\n');
                    check(lines.Length == (tier == 4 ? 1 : 2) &&
                        lines[0].Contains(BiomeList(siteTier => siteTier <= tier)) &&
                        lines[0].Contains(stoneName) && lines[0].Contains("4–8") && lines[0].Contains("2–4") &&
                        lines.All(line => !line.Contains("Mods.XianXia.") && !line.Contains('{')),
                        $"native {culture} fishing guide resolves the current biome list and registered reward at flags {flags}");
                    if (tier == 4 || lines.Length != 2)
                        continue;

                    string nextBiomes = BiomeList(siteTier => siteTier == tier + 1);
                    string gate = Language.GetTextValue(prefix + gates[tier]);
                    check(lines[1] == Language.GetTextValue(prefix + "NextUnlock", nextBiomes, gate),
                        $"native {culture} fishing guide reports the next biomes and first unmet gate at flags {flags}");
                }
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }

    private static void AuditProtectedFishingCatches(Action<bool, string> check, Player actor)
    {
        int x = Main.maxTilesX / 2, y = 12;
        const int width = 18, height = 10;
        bool previousHardmode = Main.hardMode;
        var original = new AuditTileSnapshot[width, height];
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
                original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.hardMode = false;
            actor.Center = new Vector2(x * 16, y * 16);
            int starCrate = ModContent.ItemType<StarAbyssFishingCrate>();
            var hook = actor.GetModPlayer<CultivationFishingPlayer>();
            var attempt = new FishingAttempt { crate = true, rare = true };
            for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    tile.ClearEverything();
                    if (dx < 14)
                    {
                        tile.TileType = (ushort)ModContent.TileType<StarAbyssConstructedTile>();
                        tile.HasTile = true;
                    }
                }
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<StarAbyssRiftBiome>() && hook.GetLocalCrateGuidance() ==
                Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate", Lang.GetItemNameValue(starCrate),
                    ModContent.GetInstance<StarAbyssRiftBiome>().DisplayName.Value)
                + " " + Language.GetTextValue("Mods.XianXia.FishingGuide.RequiresHardmode")
                + " " + ModContent.GetInstance<StarAbyssFishingCrate>().ContentsText()
                + " " + Language.GetTextValue("Mods.XianXia.FishingGuide.CrateRequirements1"),
                "native constructed Star Abyss reports its exact fishing gate and reward before Hardmode");

            for (int dx = 14; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    tile.TileType = (ushort)ModContent.TileType<SpiritVeinConstructedTile>();
                    tile.HasTile = true;
                }
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<ShallowSpiritVeinsBiome>(), "native constructed spirit veins qualify the isolated fishing actor");

            int modCrate = ModContent.ItemType<SpiritVeinFishingCrate>();
            int seed = Enumerable.Range(0, 100).First(i => new Terraria.Utilities.UnifiedRandom(i).NextBool());
            Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
            check(hook.GetLocalCrateGuidance().Contains(Lang.GetItemNameValue(modCrate)),
                "native overlap prefers the unlocked Spirit Vein crate before Hardmode");
            foreach (int item in new[] { ItemID.Bass, ItemID.GoldenCrate, ItemID.GoldenCrateHard, modCrate, int.MaxValue })
                check(Catch(item) == item, "native crate attempt flags cannot replace a non-crate, golden crate or modded catch");
            check(Catch(ItemID.WoodenCrate) == modCrate, "native eligible vanilla crate is replaced on the winning roll without prior excluded rolls consuming RNG");
            bool honeyWorld = Main.notTheBeesWorld;
            try
            {
                foreach (bool hive in new[] { false, true, false })
                {
                    Main.notTheBeesWorld = hive;
                    const string key = "Mods.XianXia.FishingGuide.";
                    var lines = new System.Collections.Generic.List<TooltipLine>();
                    new Item(modCrate).ModItem.ModifyTooltips(lines);
                    string biome = ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value;
                    check(CultivationFishingRules.GetGuidance(false, false, false, false)
                            .Contains(Language.GetTextValue(key + (hive ? "WaterOrHoney" : "WaterOnly")))
                        && hook.GetLocalCrateGuidance().StartsWith(Language.GetTextValue(key + (hive ? "HoneyLocalCrate" : "LocalCrate"),
                            Lang.GetItemNameValue(modCrate), biome), StringComparison.Ordinal)
                        && lines.Any(line => line.Text == Language.GetTextValue(key + (hive ? "HoneyCrateCatchSite" : "CrateCatchSite"), biome)),
                        $"native fishing ledger and crate tooltip follow hive world changes: {hive}");
                }
                attempt.inHoney = true;
                Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                Main.notTheBeesWorld = false;
                check(Catch(ItemID.WoodenCrate) == ItemID.WoodenCrate,
                    "native ordinary world does not replace a crate attempt in honey");
                Main.notTheBeesWorld = true;
                check(Catch(ItemID.Bass) == ItemID.Bass && Catch(ItemID.GoldenCrate) == ItemID.GoldenCrate
                    && Catch(ItemID.WoodenCrate) == modCrate,
                    "native hive world only converts the eligible crate caught in honey");
            }
            finally
            {
                attempt.inHoney = false;
                Main.notTheBeesWorld = honeyWorld;
            }
            var importedStarCrate = new Item(starCrate);
            check(!ItemLoader.CanRightClick(importedStarCrate),
                "native imported Star Abyss crate cannot open in the pre-Hardmode overlap");
            Main.hardMode = true;
            Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
            string starGuidance = hook.GetLocalCrateGuidance();
            check(!starGuidance.Contains('\n') && starGuidance.Contains(Lang.GetItemNameValue(starCrate))
                && starGuidance.Contains(ModContent.GetInstance<StarAbyssRiftBiome>().DisplayName.Value)
                && starGuidance.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.StarAbyssMembrane>()))
                && Catch(ItemID.WoodenCrate) == starCrate && ItemLoader.CanRightClick(importedStarCrate),
                "native Hardmode unlock switches guidance, catch and the imported crate's opening gate together");
            var ledger = ModContent.GetInstance<SectLedger>();
            string overlapHint = ledger.GetLocalization("Guidance.SpiritVeinFishingOverlap").Format(
                Lang.GetItemNameValue(starCrate), Lang.GetItemNameValue(modCrate),
                ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value);
            check(SectLedger.GetPreparation(actor).Contains(overlapHint, StringComparison.Ordinal)
                && !overlapHint.Contains("Mods.XianXia.", StringComparison.Ordinal),
                "native beginner ledger avoids directing the angler to cast in an overlap with a higher-priority crate");
            int incense = ModContent.ItemType<SpiritVeinIncense>();
            string gelFishingHint = ledger.GetLocalization(Main.notTheBeesWorld
                ? "Guidance.SpiritGelHoneyFishingSource" : "Guidance.SpiritGelFishingSource").Format(
                    Lang.GetItemNameValue(modCrate), ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value);
            string incenseGuide = SectLedger.RecipeGuidance(incense, actor);
            check(incenseGuide.Contains(overlapHint, StringComparison.Ordinal)
                && !incenseGuide.Contains(gelFishingHint, StringComparison.Ordinal),
                "native incense recipe identifies the competing crate instead of directing the player to fish locally");

            Main.hardMode = false;
            Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
            string relockedGuidance = hook.GetLocalCrateGuidance();
            check(actor.InModBiome<StarAbyssRiftBiome>() && actor.InModBiome<ShallowSpiritVeinsBiome>()
                && relockedGuidance.Contains(Lang.GetItemNameValue(modCrate))
                && !relockedGuidance.Split('\n')[0].Contains(Lang.GetItemNameValue(starCrate))
                && relockedGuidance.EndsWith("\n" + Language.GetTextValue("Mods.XianXia.FishingGuide.NextLocalCrate",
                    Lang.GetItemNameValue(starCrate), ModContent.GetInstance<StarAbyssRiftBiome>().DisplayName.Value,
                    Language.GetTextValue("Mods.XianXia.FishingGuide.CrateRequirements1")), StringComparison.Ordinal)
                && Catch(ItemID.WoodenCrate) == modCrate && !ItemLoader.CanRightClick(importedStarCrate),
                "native return to pre-Hardmode rechecks fishing and opening without refreshing overlapping biome flags");
            check(!SectLedger.GetPreparation(actor).Contains(overlapHint, StringComparison.Ordinal),
                "native beginner ledger stops warning when the competing crate is locked again");
            check(SectLedger.RecipeGuidance(incense, actor).Contains(gelFishingHint, StringComparison.Ordinal),
                "native incense recipe restores the direct gel fishing hint after relocking the competing crate");

            int Catch(int item)
            {
                int npc = 0;
                AdvancedPopupRequest sonar = default;
                Vector2 position = default;
                hook.CatchFish(attempt, ref item, ref npc, ref sonar, ref position);
                return item;
            }
        }
        finally
        {
            Main.hardMode = previousHardmode;
            for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                    original[dx, dy].Restore(Main.tile[x + dx, y + dy]);
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
        }
    }

    private static void AuditConstructedBiomeCrateCatches(Action<bool, string> check, Player actor)
    {
        const int width = 20, height = 10, samples = 256, seed = 468;
        var cases = new[]
        {
            (ModContent.TileType<SpiritVeinConstructedTile>(), ModContent.ItemType<SpiritVeinFishingCrate>(), 0),
            (ModContent.TileType<GreenwoodConstructedTile>(), ModContent.ItemType<GreenwoodFishingCrate>(), 0),
            (ModContent.TileType<FurnaceConstructedTile>(), ModContent.ItemType<FurnaceFishingCrate>(), 0),
            (ModContent.TileType<ThunderConstructedTile>(), ModContent.ItemType<ThunderFishingCrate>(), 1),
            (ModContent.TileType<StarAbyssConstructedTile>(), ModContent.ItemType<StarAbyssFishingCrate>(), 1),
            (ModContent.TileType<SectRuinConstructedTile>(), ModContent.ItemType<SectFishingCrate>(), 2),
            (ModContent.TileType<FallenHeavenConstructedTile>(), ModContent.ItemType<HeavenFishingCrate>(), 3),
            (ModContent.TileType<MoonboneConstructedTile>(), ModContent.ItemType<MoonboneFishingCrate>(), 4)
        };
        int x = Main.maxTilesX / 2, y = 12;
        var original = new AuditTileSnapshot[width, height];
        for (int dx = 0; dx < width; dx++)
        for (int dy = 0; dy < height; dy++)
            original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);

        var config = ModContent.GetInstance<XianXiaConfig>();
        bool generationEnabled = config.EnableWorldGeneration;
        var random = Main.rand;
        var hook = actor.GetModPlayer<CultivationFishingPlayer>();
        var attempt = new FishingAttempt { crate = true, rare = true };
        int Catch(int originalItem)
        {
            int npc = 0;
            AdvancedPopupRequest sonar = default;
            Vector2 position = default;
            PlayerLoader.CatchFish(actor, attempt, ref originalItem, ref npc, ref sonar, ref position);
            return originalItem;
        }

        void SetTier(int tier)
        {
            Main.hardMode = tier >= 1;
            NPC.downedPlantBoss = tier >= 2;
            NPC.downedGolemBoss = tier >= 3;
            NPC.downedMoonlord = tier >= 4;
        }

        try
        {
            config.EnableWorldGeneration = false;
            foreach (var (tileType, crateType, tier) in cases)
            {
                for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    tile.ClearEverything();
                    tile.HasTile = true;
                    tile.TileType = (ushort)tileType;
                }
                actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                if (tier > 0)
                {
                    SetTier(tier - 1);
                    Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                    check(Catch(ItemID.WoodenCrate) == ItemID.WoodenCrate
                        && Main.rand.Next() == new Terraria.Utilities.UnifiedRandom(seed).Next(),
                        $"native constructed biome crate {crateType} leaves a locked catch and its random roll untouched");
                }

                SetTier(tier);
                actor.ghost = true;
                try {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                    check(Catch(ItemID.WoodenCrate) == ItemID.WoodenCrate
                        && Main.rand.Next() == new Terraria.Utilities.UnifiedRandom(seed).Next(),
                        $"native ghost skips constructed biome crate {crateType} without consuming a random roll");
                } finally { actor.ghost = false; }
                Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                var expectedRandom = new Terraria.Utilities.UnifiedRandom(seed);
                int replacements = 0;
                bool matches = true;
                for (int sample = 0; sample < samples; sample++)
                {
                    bool expectedReplacement = expectedRandom.NextBool();
                    int caught = Catch(ItemID.WoodenCrate);
                    matches &= caught == (expectedReplacement ? crateType : ItemID.WoodenCrate);
                    if (caught == crateType) replacements++;
                }
                check(matches && replacements > 0 && replacements < samples
                    && hook.GetLocalCrateGuidance().Contains(Lang.GetItemNameValue(crateType), StringComparison.Ordinal),
                    $"native constructed biome crate matches registered half-roll and guide; crate={crateType}; tier={tier}; replaced={replacements}/{samples}");
            }
        }
        finally
        {
            for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
                original[dx, dy].Restore(Main.tile[x + dx, y + dy]);
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            config.EnableWorldGeneration = generationEnabled;
            Main.rand = random;
        }
    }

    private delegate void FishingRoll(CultivationFishingPlayer self, FishingAttempt attempt, ref int item,
        ref int npc, ref AdvancedPopupRequest sonar, ref Vector2 position);
    private delegate void ObserveFishingRoll(FishingRoll original, CultivationFishingPlayer self, FishingAttempt attempt,
        ref int item, ref int npc, ref AdvancedPopupRequest sonar, ref Vector2 position);

    private static void AuditPondRolls(Action<bool, string> check, Player actor, Projectile bobber,
        CultivationFishingCrate crate, bool honey, bool useCarriedStarterGear = false)
    {
        int samples = actor.cratePotion ? 4096 : 32768;
        int calls = 0, eligible = 0, converted = 0, ordinaryConverted = 0, unexpected = 0, honeyFlags = 0;
        void Observe(FishingRoll original, CultivationFishingPlayer self, FishingAttempt attempt,
            ref int item, ref int npc, ref AdvancedPopupRequest sonar, ref Vector2 position)
        {
            int before = item, enemy = npc;
            original(self, attempt, ref item, ref npc, ref sonar, ref position);
            if (self.Player != actor) return;
            calls++;
            if (attempt.inHoney) honeyFlags++;
            bool candidate = enemy <= 0 && before > 0 && before < ItemID.Count && ItemID.Sets.IsFishingCrate[before]
                && before != ItemID.GoldenCrate && before != ItemID.GoldenCrateHard
                && attempt.crate && !attempt.veryrare && !attempt.legendary
                && (attempt.rare || (crate is SpiritVeinFishingCrate or GreenwoodFishingCrate
                    && before is ItemID.WoodenCrate or ItemID.WoodenCrateHard))
                && !attempt.inLava && (!attempt.inHoney || Main.notTheBeesWorld);
            if (candidate) eligible++;
            if (candidate && item == crate.Type)
            {
                converted++;
                if (!attempt.rare) ordinaryConverted++;
            }
            else if (item != before) unexpected++;
            if (npc != enemy) unexpected++;
        }

        var random = Main.rand;
        try
        {
            using var observer = new MonoMod.RuntimeDetour.Hook(
                typeof(CultivationFishingPlayer).GetMethod(nameof(CultivationFishingPlayer.CatchFish))!,
                (ObserveFishingRoll)Observe);
            Main.rand = new Terraria.Utilities.UnifiedRandom(1986);
            bobber.wet = true;
            bobber.honeyWet = honey;
            for (int i = 0; i < samples; i++)
            {
                Array.Clear(bobber.ai);
                Array.Clear(bobber.localAI);
                bobber.FishingCheck();
            }
            string sampleName = useCarriedStarterGear ? "native basic tackle pond sample" : "native pond sample";
            check(calls > 0 && eligible > 0 && converted > 0 && converted < eligible && unexpected == 0,
                $"{sampleName} {crate.Name} honey={honey} checks={samples} calls={calls} honeyFlags={honeyFlags} eligible={eligible} converted={converted} ordinaryConverted={ordinaryConverted} unexpected={unexpected}");
            if (useCarriedStarterGear && crate is GreenwoodFishingCrate)
                check(ordinaryConverted > 0, "native basic Greenwood tackle actually converts ordinary vanilla crates");
        }
        finally { Main.rand = random; }
    }

    private static void AuditFishingPond<TBiome, TTile, TCrate>(Action<bool, string> check, Player actor, int requiredTiles,
        Dictionary<int, TagCompound> carriedRouteIngredients = null)
        where TBiome : ModBiome
        where TTile : ModTile
        where TCrate : CultivationFishingCrate
    {
        bool honeyFirst = Main.notTheBeesWorld && Environment.GetEnvironmentVariable("XIANXIA_AUDIT_HONEY_FIRST") == "1";
        void RunPond(bool honey, Dictionary<int, TagCompound> ingredients)
        {
            // Fishing and crafting may leave item-use timers or advance the angler's realm.
            var angler = new Player { whoAmI = actor.whoAmI, active = true, statLife = 100, Center = actor.Center };
            Main.player[actor.whoAmI] = angler;
            try { AuditFishingLiquid<TBiome, TTile, TCrate>(check, angler, requiredTiles, ingredients, honey); }
            finally { Main.player[actor.whoAmI] = actor; }
        }

        void RunFreshwater()
        {
            if (typeof(TCrate) == typeof(SpiritVeinFishingCrate))
                RunPond(false, carriedRouteIngredients);
            else
                AuditFishingLiquid<TBiome, TTile, TCrate>(check, actor, requiredTiles, carriedRouteIngredients, false);
        }

        if (!honeyFirst) RunFreshwater();
        if (Main.notTheBeesWorld) RunPond(true, null);
        if (honeyFirst) RunFreshwater();
    }

    private static void AuditFishingLiquid<TBiome, TTile, TCrate>(Action<bool, string> check, Player actor, int requiredTiles,
        Dictionary<int, TagCompound> carriedRouteIngredients, bool honey, (int Material, int Stones)? starterFunding = null)
        where TBiome : ModBiome
        where TTile : ModTile
        where TCrate : CultivationFishingCrate
    {
        int pondWidth = honey ? 43 : 24;
        int pondHeight = honey ? 17 : 16;
        int width = 14 + pondWidth, height = 4 + pondHeight;
        string liquidName = honey ? "honey" : "water";
        int x = Main.maxTilesX / 2, y = 60;
        var tiles = new AuditTileSnapshot[width, height];
        for (int dx = 0; dx < width; dx++)
        for (int dy = 0; dy < height; dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);

        int previousMode = Main.netMode;
        var previousRandom = Main.rand;
        Item[] previousInventory = actor.inventory.Select(item => item.Clone()).ToArray();
        Item[] previousWorldItems = (Item[])Main.item.Clone();
        int[] previousItemReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int projectileSlot = Array.FindIndex(Main.projectile, 0, Main.maxProjectiles, shot => !shot.active);
        check(projectileSlot >= 0, "native fishing fixture has a free bobber slot");
        Projectile previousProjectile = Main.projectile[projectileSlot];
        var existingProjectiles = Main.projectile.Where(shot => shot.active).ToHashSet();
        Item previousAccessory = actor.armor[3];
        bool previousCratePotion = actor.cratePotion, previousFishingLine = actor.accFishingLine;
        bool previousItemText = Main.showItemText, previousMenu = Main.gameMenu, previousInventoryUI = Main.playerInventory;
        Item previousMouseItem = Main.mouseItem;
        Vector2 previousScreen = Main.screenPosition;
        int previousMouseX = Main.mouseX, previousMouseY = Main.mouseY;
        int previousStackSplit = Main.stackSplit, previousRecipeCount = Main.numAvailableRecipes, previousFocusRecipe = Main.focusRecipe;
        bool previousMouseRight = Main.mouseRight, previousMouseRightRelease = Main.mouseRightRelease;
        bool previousMouseLeft = Main.mouseLeft, previousMouseLeftRelease = Main.mouseLeftRelease;
        int previousSelectedItem = actor.selectedItem;
        int[] previousRecipes = (int[])Main.availableRecipe.Clone();
        bool[] previousAdjacency = (bool[])actor.adjTile.Clone();
        Vector2 previousCenter = actor.Center;
        var crate = ModContent.GetInstance<TCrate>();
        int crateType = crate.Type;
        bool starterGear = crateType == ModContent.ItemType<SpiritVeinFishingCrate>();
        bool useCarriedStarterGear = starterFunding.HasValue;
        bool basicTackle = starterGear || useCarriedStarterGear;
        int fishingFrameLimit = useCarriedStarterGear ? 2400000 : starterGear ? 360000 : 120000;
        int tileType = ModContent.TileType<TTile>();
        var previousProgress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var config = ModContent.GetInstance<XianXiaConfig>();
        bool previousWorldGeneration = config.EnableWorldGeneration;
        bool RolledCrate(Projectile bobber) =>
            bobber.ai.Contains((float)crateType) || bobber.localAI.Contains((float)crateType);
        void SetTier(int tier)
        {
            Main.hardMode = tier >= 1;
            NPC.downedPlantBoss = tier >= 2;
            NPC.downedGolemBoss = tier >= 3;
            NPC.downedMoonlord = tier >= 4;
        }

        try
        {
            // Earlier scripted loot can leave active items and reuse timers without a world tick.
            for (int slot = 0; slot < Main.item.Length; slot++)
                Main.item[slot] = new Item { whoAmI = slot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            config.EnableWorldGeneration = false;
            SetTier(crate.ProgressionTier);
            for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                Tile tile = Main.tile[x + dx, y + dy];
                tile.ClearEverything();
                if (!starterGear && dx < 10 && dy * 10 + dx < requiredTiles)
                {
                    tile.HasTile = true;
                    tile.TileType = (ushort)tileType;
                }
            }
            actor.Center = basicTackle
                ? new Vector2((x + 11) * 16, (y + 1) * 16)
                : new Vector2((x + 10) * 16, (y + 2) * 16);
            if (starterGear)
                BuildStarterFishingHabitat<TBiome>(check, actor, x, y, tileType, requiredTiles);
            Main.netMode = NetmodeID.Server;
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<TBiome>() && crate.CanRightClick(),
                $"native pond activates the constructed biome and unlocks its crate with world generation disabled: {crate.Name}");
            if (crate is StarAbyssFishingCrate)
            {
                var enemy = ModContent.GetInstance<Content.NPCs.Enemies.StarEclipsedCultivator>();
                var spawn = new NPCSpawnInfo { Player = actor };
                Tile edge = Main.tile[x + 9, y + (requiredTiles - 1) / 10];
                bool originalHardMode = Main.hardMode;
                try
                {
                    Main.hardMode = false;
                    check(enemy.SpawnChance(spawn) == 0f && !crate.CanRightClick(),
                        "native Star Abyss pond cannot yield its enemy or open its crate before Hardmode");
                    Main.hardMode = true;
                    check(!NPC.downedPlantBoss && enemy.SpawnChance(spawn) > 0f && crate.CanRightClick(),
                        "native Hardmode pond admits the Star Eclipsed Cultivator and its fishing crate before Plantera");

                    edge.ClearTile();
                    actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                    LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                    check(!actor.InModBiome<StarAbyssRiftBiome>() && enemy.SpawnChance(spawn) == 0f,
                        "native Star Abyss pond one tile below the threshold cannot spawn the crystal source");

                    edge.ResetToType((ushort)ModContent.TileType<Content.Tiles.StarAbyssCrystalTile>());
                    actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                    LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                    check(actor.InModBiome<StarAbyssRiftBiome>() && enemy.SpawnChance(spawn) > 0f,
                        "native mixed natural and constructed Star Abyss tiles restore the crystal source at the threshold");
                }
                finally
                {
                    Main.hardMode = originalHardMode;
                    edge.ResetToType((ushort)tileType);
                    actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                    LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                }
            }
            if (starterGear)
                AuditStarterFishingHabitatRecovery<TBiome>(check, actor, x, y, tileType, crateType);
            Main.netMode = NetmodeID.SinglePlayer;
            int rodType = basicTackle ? ItemID.WoodFishingPole : ItemID.GoldenFishingRod;
            int baitType = basicTackle ? ItemID.Worm : ItemID.MasterBait;
            var instruments = typeof(Player).GetMethod("ItemCheck_PlayInstruments", BindingFlags.Instance | BindingFlags.NonPublic)!;
            using var audio = new MonoMod.RuntimeDetour.Hook(instruments,
                (Action<Action<Player, Item>, Player, Item>)((original, player, item) => { }));
            var starterHarvestSites = new HashSet<Point>();
            if (starterGear)
            {
                actor.selectedItem = CraftStarterFishingPole(check, actor, x + 10, y + 3, starterHarvestSites);
                int benchSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == ItemID.WorkBench && !item.IsAir);
                check(benchSlot >= 0, "native starter angler has recovered the crafted workbench before buying tackle");
                Item bench = actor.inventory[benchSlot];
                CatchStarterFishingBait(check, actor);
                check(ReferenceEquals(actor.inventory[benchSlot], bench) && bench.type == ItemID.WorkBench && bench.stack == 1,
                    "native Merchant purchase and bait pickup preserve the original workbench in its occupied slot");
            }
            else if (useCarriedStarterGear)
            {
                int rodSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == rodType && !item.IsAir);
                check(rodSlot >= 0, "native Greenwood angler equips the original crafted wooden pole from carried inventory");
                actor.selectedItem = rodSlot;
            }
            else
            {
                actor.inventory[0] = new Item(rodType);
                actor.inventory[1] = new Item(baitType, 99);
            }
            actor.armor[3] = basicTackle ? new Item() : new Item(ItemID.HighTestFishingLine);
            actor.accFishingLine = false;
            actor.UpdateEquips(0);
            actor.cratePotion = !basicTackle;
            check(actor.HeldItem.type == rodType && actor.inventory.Any(item => item.type == baitType && item.stack > 0)
                && actor.accFishingLine == !basicTackle && actor.cratePotion == !basicTackle,
                basicTackle ? "native pond uses a wooden pole and caught worms without line protection or a crate potion"
                    : "native advanced pond equips the line that prevents an ordinary snap and uses a crate potion");
            Main.rand = new Terraria.Utilities.UnifiedRandom(464);
            var dryBobber = new Projectile();
            dryBobber.SetDefaults(actor.HeldItem.shoot);
            dryBobber.owner = actor.whoAmI;
            dryBobber.Center = new Vector2((x + 22) * 16 + 8, (y + 3) * 16 + 8);
            dryBobber.FishingCheck();
            check(!RolledCrate(dryBobber), $"native bobber cannot catch {crate.Name} in the empty pond");

            for (int dx = 12; dx < 12 + pondWidth; dx++)
            for (int dy = 3; dy < 3 + pondHeight; dy++)
            {
                Tile tile = Main.tile[x + dx, y + dy];
                tile.LiquidType = honey ? LiquidID.Honey : LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }
            Main.showItemText = Main.gameMenu = Main.playerInventory = false;
            Main.mouseItem = new Item();
            if (starterGear)
            {
                var ledger = ModContent.GetInstance<SectLedger>();
                string castHint = ledger.GetLocalization("Guidance.TalismanFishingCastAndReel").Format(actor.HeldItem.Name);
                int baitSlot = Array.FindIndex(actor.inventory, item => item.type == baitType && item.stack > 0);
                Item bait = actor.inventory[baitSlot];
                actor.inventory[baitSlot] = new Item();
                check(!SectLedger.GetPreparation(actor).Contains(castHint),
                    "native starter pond omits the casting guide while caught bait is absent from inventory");
                actor.inventory[baitSlot] = bait;
                int rodSlot = actor.selectedItem;
                Item rod = actor.inventory[rodSlot];
                check(SectLedger.GetPreparation(actor).Contains(castHint)
                    && !castHint.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                    && actor.inventory[baitSlot] == bait && actor.inventory[rodSlot] == rod,
                    "native starter pond names the crafted hotbar rod and explains casting and reeling before actual rod input");
            }
            Main.screenPosition = actor.Center - new Vector2(400, 300);
            var aim = new Vector2((x + 18) * 16, (y + 8) * 16);
            Main.mouseX = (int)(aim.X - Main.screenPosition.X);
            Main.mouseY = (int)(aim.Y - Main.screenPosition.Y);
            void UseRod()
            {
                actor.itemAnimation = actor.itemTime = 0;
                actor.controlUseItem = actor.releaseUseItem = true;
                actor.ItemCheck();
                actor.controlUseItem = false;
            }

            Projectile CastIntoPond()
            {
                int bobberType = actor.HeldItem.shoot;
                actor.ownedProjectileCounts[bobberType] = 0;
                UseRod();
                Projectile bobber = Main.projectile[projectileSlot];
                check(bobber.active && bobber.owner == actor.whoAmI && bobber.type == bobberType && bobber.bobber,
                    "native fishing rod input creates the registered bobber");
                actor.ownedProjectileCounts[bobberType] = 1;
                for (int frame = 0; frame < 120 && bobber.active && !bobber.wet; frame++)
                    bobber.Update(projectileSlot);

                Point landing = bobber.Center.ToTileCoordinates();
                check(bobber.active && bobber.wet && new Rectangle(x + 12, y + 3, pondWidth, pondHeight).Contains(landing)
                    && Main.tile[landing.X, landing.Y].LiquidType == (honey ? LiquidID.Honey : LiquidID.Water),
                    $"native cast bobber enters the {liquidName} pond; active={bobber.active}; position={bobber.Center}; velocity={bobber.velocity}");
                return bobber;
            }

            int CountCrates() => actor.inventory.Where(item => item.type == crateType).Sum(item => item.stack);
            // Only hive worlds run both liquids. Preserve the single-pond baseline in ordinary worlds.
            bool pairedStarter = (starterGear && Main.notTheBeesWorld) || useCarriedStarterGear;
            int firstBiteSeed = 464;
            if (useCarriedStarterGear
                && int.TryParse(Environment.GetEnvironmentVariable("XIANXIA_AUDIT_GREENWOOD_SEED"), out int alternateSeed)
                && alternateSeed is >= 0 and <= 1000000)
                firstBiteSeed = alternateSeed;
            int fishingAttempt = 0;
            int totalHookFrames = 0;
            int LandCrateAttempt(out string retraction)
            {
                if (useCarriedStarterGear && !actor.inventory.Any(item => item.type == ItemID.Worm && !item.IsAir))
                {
                    check(actor.HasItem(ItemID.BugNet), "native original angler can replenish depleted bait with the original bug net");
                    CatchStarterFishingBait(check, actor);
                }
                Main.projectile[projectileSlot] = new Projectile { whoAmI = projectileSlot };
                Projectile caught = CastIntoPond();
                // Honey requires repeated catches for incense. Keep each roll stream independent of prior openings.
                int biteSeed = honey || pairedStarter ? firstBiteSeed + fishingAttempt++ : firstBiteSeed;
                if (honey || pairedStarter) Main.rand = new Terraria.Utilities.UnifiedRandom(biteSeed);
                check(actor.inventory.Any(item => item.type == baitType && item.stack > 0)
                    && actor.InModBiome<TBiome>() && crate.CanRightClick(),
                    $"native {liquidName} fishing attempt has bait and eligible {crate.Name}, seed={biteSeed}");
                int elapsedFrames = 0, bites = 0, casts = 1, dryRecasts = 0;
                bool biting = false;
                while (elapsedFrames < fishingFrameLimit && !(caught.active && caught.wet && biting && RolledCrate(caught)))
                {
                    if (!caught.active || !caught.wet)
                    {
                        // A live bobber can leave the fixture pond and never roll another catch.
                        if (caught.active)
                        {
                            caught.active = false;
                            dryRecasts++;
                        }
                        caught = CastIntoPond();
                        biting = false;
                        casts++;
                    }
                    elapsedFrames++;
                    caught.Update(projectileSlot);
                    bool nowBiting = caught.active && caught.ai[1] < 0;
                    if (nowBiting && !biting) bites++;
                    // Start each new bite window independently of previous drift and missed bites.
                    if (pairedStarter && !useCarriedStarterGear && biting && !nowBiting)
                        Main.rand = new Terraria.Utilities.UnifiedRandom(biteSeed + 1009 * bites);
                    biting = nowBiting;
                }
                check(caught.active && caught.wet && biting && RolledCrate(caught),
                    $"native cast bobber hooks {crate.Name} on its own update in {liquidName}; seed={biteSeed}; frames={elapsedFrames}; bites={bites}; casts={casts}; dryRecasts={dryRecasts}; active={caught.active}; wet={caught.wet}");
                totalHookFrames += elapsedFrames;
                string BobberState() =>
                    $"active={caught.active}, wet={caught.wet}, ai={string.Join("/", caught.ai)}, localAI={string.Join("/", caught.localAI)}";
                string beforeInput = BobberState();
                UseRod();
                string afterInput = BobberState();
                actor.controlUseItem = false;

                string firstRetractionTick = "inactive after input";
                for (int frame = 0; frame < 180 && caught.active; frame++)
                {
                    caught.Update(projectileSlot);
                    if (frame == 0) firstRetractionTick = BobberState();
                }

                int delivered = CountCrates();
                retraction = $"before={beforeInput}; afterInput={afterInput}; firstTick={firstRetractionTick}; final={BobberState()}; inventoryCrates={delivered}";
                // An unprotected line can break after a valid bite, leaving the starter angler with no catch.
                if (basicTackle && !actor.accFishingLine && !caught.active && delivered == 0)
                    return -1;
                check(!caught.active && delivered == 1,
                    $"native fishing retraction delivers exactly one {crate.Name}; {retraction}");
                int crateSlot = Array.FindIndex(actor.inventory, item => item.type == crateType && item.stack == 1);
                check(crateSlot >= 0, "native opening uses the inventory slot of the actual landed crate");
                return crateSlot;
            }

            int LandCrate()
            {
                const int maxAttempts = 4;
                string lastRetraction = "";
                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    int slot = LandCrateAttempt(out lastRetraction);
                    if (slot < 0)
                        continue;
                    if (attempt > 1)
                        check(CountCrates() == 1 && !actor.accFishingLine,
                            $"native starter angler lands exactly one {crate.Name} after {attempt - 1} unsuccessful retractions without line protection");
                    return slot;
                }
                throw new InvalidOperationException($"Native starter angler failed to land {crate.Name} in {maxAttempts} attempts; {lastRetraction}");
            }

            Main.rand = new Terraria.Utilities.UnifiedRandom(464);
            AuditPondRolls(check, actor, dryBobber, crate, honey, useCarriedStarterGear);
            int crateSlot = LandCrate();
            var landedHints = new List<TooltipLine>();
            actor.inventory[crateSlot].ModItem.ModifyTooltips(landedHints);
            var materialItem = ContentSamples.ItemsByType[crate.BiomeMaterialType];
            var sourceHints = new List<TooltipLine>();
            materialItem.GetGlobalItem<MaterialSourceHelp>().ModifyTooltips(materialItem, sourceHints);
            string biomeName = ModContent.GetInstance<TBiome>().DisplayName.Value;
            string landedName = actor.inventory[crateSlot].Name;
            string locationKey = Main.notTheBeesWorld ? "HoneyCrateCatchSite" : "CrateCatchSite";
            string sourceKey = Main.notTheBeesWorld ? "HoneyFishingSourceAtBiome" : "FishingSourceAtBiome";
            string localKey = Main.notTheBeesWorld ? "HoneyLocalCrate" : "LocalCrate";
            check(landedHints.Single(line => line.Name == "CrateCatchSite").Text ==
                    Language.GetTextValue("Mods.XianXia.FishingGuide." + locationKey, biomeName)
                && sourceHints.Single(line => line.Name == "FishingSource" + crateType).Text ==
                    Language.GetTextValue("Mods.XianXia.MaterialSources." + sourceKey, landedName, 2, 4, crate.OpeningStatusText(), biomeName)
                && actor.GetModPlayer<CultivationFishingPlayer>().GetLocalCrateGuidance().StartsWith(
                    Language.GetTextValue("Mods.XianXia.FishingGuide." + localKey, landedName, biomeName), StringComparison.Ordinal),
                $"native landed source agreement {crate.Name} in {liquidName}, hive={Main.notTheBeesWorld}");
            if (honey && starterGear)
            {
                AuditHoneyFishedIncense(check, actor, LandCrate, crateSlot, x + 4, y + 6);
                return;
            }
            int summon = useCarriedStarterGear ? 0 : crate switch
            {
                StarAbyssFishingCrate => ModContent.ItemType<SummonStarAbyssMembrane>(),
                HeavenFishingCrate => ModContent.ItemType<SummonHeavenTabletRubbing>(),
                _ => 0
            };
            string materialName = Lang.GetItemNameValue(crate.BiomeMaterialType);
            string crateName = Lang.GetItemNameValue(crateType);
            var guidance = ModContent.GetInstance<SectLedger>();
            string carryHint = guidance.GetLocalization("Guidance.SummonMaterialCarriedCrate").Format(materialName, crateName);
            string catchHint = guidance.GetLocalization("Guidance.SummonMaterialCrate").Format(
                materialName, crateName, ModContent.GetInstance<TBiome>().DisplayName.Value);
            if (summon != 0)
            {
                string landed = SectLedger.RecipeGuidance(summon, actor);
                check(landed.Contains(carryHint) && !landed.Contains(catchHint),
                    $"native {crate.Name} catch switches its summon guidance from fishing to opening");
            }
            if (starterGear)
            {
                var ledger = ModContent.GetInstance<SectLedger>();
                check(SectLedger.GetPreparation(actor).Contains(ledger.GetLocalization("Guidance.TalismanOpenCarriedCrate")
                    .Format(Lang.GetItemNameValue(crateType))),
                    "native ledger recognizes the actual landed crate before the starter angler opens it");
            }
            var existingItems = Main.item.Where(item => item.active).ToHashSet();
            Item[] Rewards() => Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
            Main.mouseItem = new Item();
            void RightClickCrateSlot()
            {
                Main.mouseRight = Main.mouseRightRelease = true;
                Main.stackSplit = 0;
                ItemSlot.RightClick(actor.inventory, ItemSlot.Context.InventoryItem, crateSlot);
            }

            if (crate.ProgressionTier > 0)
            {
                Item carried = ItemIO.Load(ItemIO.Save(actor.inventory[crateSlot]));
                actor.inventory[crateSlot] = carried;
                SetTier(crate.ProgressionTier - 1);
                check(carried.type == crateType && carried.stack == 1 && !ItemLoader.CanRightClick(carried),
                    $"native caught {crate.Name} retains its identity and stays locked one world tier below its opening requirement");
                if (summon != 0)
                {
                    string lockedHint = guidance.GetLocalization("Guidance.SummonMaterialLockedCrate")
                        .Format(materialName, crateName, crate.OpeningStatusText());
                    string locked = SectLedger.RecipeGuidance(summon, actor);
                    check(locked.Contains(lockedHint) && !locked.Contains(carryHint) && !locked.Contains(catchHint)
                        && ReferenceEquals(actor.inventory[crateSlot], carried) && carried.stack == 1,
                        $"native carried {crate.Name} shows its current opening gate without consuming it");
                    actor.inventory[crateSlot] = new Item();
                    try
                    {
                        string withoutCrate = SectLedger.RecipeGuidance(summon, actor);
                        check(!withoutCrate.Contains(lockedHint) && !withoutCrate.Contains(catchHint),
                            $"native locked {crate.Name} is not advertised as a source with no crate in the backpack");
                    }
                    finally { actor.inventory[crateSlot] = carried; }
                }
                RightClickCrateSlot();
                check(actor.inventory[crateSlot].IsAir && CountCrates() == 0 && Main.mouseItem.type == crateType
                    && Main.mouseItem.stack == 1 && Rewards().Length == 0,
                    $"native right-click moves locked {crate.Name} to the cursor without consuming it or granting rewards");
                bool left = Main.mouseLeft, leftRelease = Main.mouseLeftRelease;
                try
                {
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, crateSlot);
                    check(Main.mouseItem.IsAir && actor.inventory[crateSlot].type == crateType && CountCrates() == 1,
                        $"native left-click returns the unopened {crate.Name} to the backpack");
                }
                finally
                {
                    Main.mouseLeft = left;
                    Main.mouseLeftRelease = leftRelease;
                }
                SetTier(crate.ProgressionTier);
            }

            RightClickCrateSlot();
            Item[] rewards = Rewards();
            int SpiritStones() => rewards.Where(item => item.type == ModContent.ItemType<LowGradeSpiritStone>()).Sum(item => item.stack);
            int Materials() => rewards.Where(item => item.type == crate.BiomeMaterialType).Sum(item => item.stack);
            check(actor.inventory[crateSlot].IsAir && CountCrates() == 0 && rewards.Length == 2
                && SpiritStones() is >= CultivationFishingCrate.StoneMin and <= CultivationFishingCrate.StoneMax
                && Materials() is >= CultivationFishingCrate.MaterialMin and <= CultivationFishingCrate.MaterialMax,
                $"{(useCarriedStarterGear ? "native starter landed" : "native landed")} {crate.Name} in {liquidName} opens once for its two intended rewards; stones={SpiritStones()}; materials={Materials()}");

            RightClickCrateSlot();
            check(CountCrates() == 0 && Rewards().SequenceEqual(rewards),
                "native fresh right-click on the consumed landed crate slot creates no duplicate loot");
            if (honey) return; // The water run continues into crafting and route progression.
            if (carriedRouteIngredients != null
                && (starterFunding.HasValue || crate is GreenwoodFishingCrate or FurnaceFishingCrate))
            {
                void Carry(Item reward)
                {
                    Item carried = reward.Clone();
                    if (carriedRouteIngredients.TryGetValue(carried.type, out var saved))
                        carried.stack += ItemIO.Load(saved).stack;
                    carriedRouteIngredients[carried.type] = ItemIO.Save(carried);
                    reward.active = false;
                }
                foreach (Item reward in rewards) Carry(reward);
                void LandAndCarry()
                {
                    crateSlot = LandCrate();
                    RightClickCrateSlot();
                    Item[] additionalRewards = Rewards();
                    check(actor.inventory[crateSlot].IsAir && CountCrates() == 0 && additionalRewards.Length == 2
                        && additionalRewards.Any(item => item.type == crate.BiomeMaterialType && item.stack is >= 2 and <= 4)
                        && additionalRewards.Any(item => item.type == ModContent.ItemType<LowGradeSpiritStone>() && item.stack is >= 4 and <= 8),
                        $"native additional landed {crate.Name} supplies another actual pair of progression ingredients");
                    foreach (Item reward in additionalRewards) Carry(reward);
                }
                if (starterFunding is { } funding)
                {
                    int material = crate.BiomeMaterialType, stones = ModContent.ItemType<LowGradeSpiritStone>();
                    int CountCarried(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
                    int MaterialTotal() => CountCarried(material) + ItemIO.Load(carriedRouteIngredients[material]).stack;
                    int StoneTotal() => CountCarried(stones) + ItemIO.Load(carriedRouteIngredients[stones]).stack;
                    int maxCrates = Math.Max(
                        (Math.Max(0, funding.Material - CountCarried(material)) + CultivationFishingCrate.MaterialMin - 1) / CultivationFishingCrate.MaterialMin,
                        (Math.Max(0, funding.Stones - CountCarried(stones)) + CultivationFishingCrate.StoneMin - 1) / CultivationFishingCrate.StoneMin);
                    int opened = 1;
                    while (opened < maxCrates && (MaterialTotal() < funding.Material || StoneTotal() < funding.Stones))
                    {
                        LandAndCarry();
                        opened++;
                    }
                    check(opened <= maxCrates && MaterialTotal() >= funding.Material && StoneTotal() >= funding.Stones && CountCrates() == 0,
                        $"native {crate.Name} trip stops at target material={funding.Material} stones={funding.Stones}; seed={firstBiteSeed}; opened={opened}; attempts={fishingAttempt}; hook frames={totalHookFrames}; material={MaterialTotal()}; stones={StoneTotal()}");
                }
                else if (crate is GreenwoodFishingCrate)
                {
                    int roots = ModContent.ItemType<GreenwoodRoot>();
                    LandAndCarry();
                    while (ItemIO.Load(carriedRouteIngredients[roots]).stack < FoundationPill.GreenwoodRootCost
                        + GardenAuditRootCost + QiCondensingPill.GreenwoodRootCost + AlchemyCauldron.GreenwoodRootCost)
                        LandAndCarry();
                }
                else if (crate is FurnaceFishingCrate)
                {
                    int stone = ModContent.ItemType<LowGradeSpiritStone>();
                    int required = FoundationPill.SpiritStoneCost + AlchemyCauldron.SpiritStoneCost + FishedFoundationRouteStoneReserve;
                    LandAndCarry();
                    while (ItemIO.Load(carriedRouteIngredients[stone]).stack < required)
                        LandAndCarry();
                    AuditFreshwaterFishedFoundationPill(check, actor, carriedRouteIngredients, x + 4, y + 3);
                }
            }
            if (crate is MoonboneFishingCrate && carriedRouteIngredients != null)
            {
                Item crafted = AuditFishedMoonboneRecipe(check, actor, rewards.Single(item => item.type == crate.BiomeMaterialType));
                carriedRouteIngredients[crafted.type] = ItemIO.Save(crafted);
            }
            if (crateType == ModContent.ItemType<SpiritVeinFishingCrate>())
                AuditFishedTalisman(check, actor, rewards, x + 4, y + 6, starterHarvestSites);
            if (summon != 0)
            {
                string opened = SectLedger.RecipeGuidance(summon, actor);
                check(!opened.Contains(carryHint) && opened.Contains(catchHint),
                    $"native {crate.Name} guidance still needs the material while it lies on the ground");
                Item reward = rewards.Single(item => item.type == crate.BiomeMaterialType);
                check(actor.GetItem(actor.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    $"native {crate.Name} component is picked up from actual opening rewards");
                string pickedUp = SectLedger.RecipeGuidance(summon, actor);
                check(!pickedUp.Contains(carryHint) && !pickedUp.Contains(catchHint) && pickedUp.Contains(materialName + " 1/1"),
                    $"native {crate.Name} reward fulfills the registered summon component requirement");

                int stone = ModContent.ItemType<LowGradeSpiritStone>();
                Item stoneReward = rewards.Single(item => item.type == stone);
                check(actor.GetItem(actor.whoAmI, stoneReward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    $"native {crate.Name} spirit stones enter the angler's inventory");
                var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == summon);
                int cost = recipe.requiredItem.Single(item => item.type == stone).stack;
                int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
                int stonesBefore = Count(stone);
                int componentBefore = Count(crate.BiomeMaterialType);
                int reserveSlot = Array.FindIndex(actor.inventory, 10, 40, item => item.IsAir);
                actor.inventory[reserveSlot] = new Item(stone, cost - stonesBefore - 1);
                int altarX = x + 7, altarY = y + 2;
                var altarTiles = new AuditTileSnapshot[5, 3];
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                        altarTiles[dx + 2, dy + 1] = AuditTileSnapshot.Capture(Main.tile[altarX + dx, altarY + dy]);
                    Main.tile[altarX + dx, altarY - 1].ClearEverything();
                    Main.tile[altarX + dx, altarY].ClearEverything();
                    Tile ground = Main.tile[altarX + dx, altarY + 1];
                    ground.ClearEverything();
                    ground.HasTile = true;
                    ground.TileType = TileID.Stone;
                }
                WorldGen.PlaceObject(altarX, altarY, TileID.DemonAltar);
                actor.AdjTiles();
                Recipe.FindRecipes();
                string nearAltar = guidance.GetLocalization("Guidance.SummonMaterialsAtStation")
                    .Format(Lang.GetItemNameValue(summon), guidance.GetLocalization("Guidance.DemonAltar").Value);
                check(actor.adjTile[TileID.DemonAltar] && !Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
                    $"native {crate.Name} summon recipe stays unavailable with one spirit stone missing at the altar");
                check(!SectLedger.RecipeGuidance(summon, actor).Contains(nearAltar),
                    $"native {crate.Name} summon guidance stays unready with one material missing");
                actor.inventory[reserveSlot].stack++;
                check(SectLedger.RecipeGuidance(summon, actor).Contains(nearAltar),
                    $"native {crate.Name} summon guidance confirms the materials and nearby altar");
                int summonSlot = CraftProgressionAuditItem(check, actor, summon);
                check(Count(crate.BiomeMaterialType) == componentBefore - 1 && Count(stone) == 0,
                    $"native {crate.Name} summon craft consumes one fished component and the exact spirit stone cost");
                for (int dx = -2; dx <= 2; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    altarTiles[dx + 2, dy + 1].Restore(Main.tile[altarX + dx, altarY + dy]);
                AuditUseFishedSummon(check, actor, summonSlot, crate is StarAbyssFishingCrate, altarX, altarY, carriedRouteIngredients);
            }
            foreach (Item reward in rewards)
                reward.active = false;
        }
        finally
        {
            previousWorldItems.CopyTo(Main.item, 0);
            previousItemReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
                tiles[dx, dy].Restore(Main.tile[x + dx, y + dy]);
            actor.Center = previousCenter;
            foreach (Projectile shot in Main.ActiveProjectiles)
                if (shot.owner == actor.whoAmI && !existingProjectiles.Contains(shot))
                    shot.active = false;
            Main.projectile[projectileSlot] = previousProjectile;
            if (useCarriedStarterGear)
            {
                for (int slot = 0; slot < previousInventory.Length; slot++)
                {
                    if (previousInventory[slot].type == ItemID.Worm
                        || (previousInventory[slot].IsAir && actor.inventory[slot].type == ItemID.Worm))
                        previousInventory[slot] = actor.inventory[slot].type == ItemID.Worm
                            ? actor.inventory[slot].Clone() : new Item();
                }
            }
            previousInventory.CopyTo(actor.inventory, 0);
            actor.armor[3] = previousAccessory;
            actor.accFishingLine = previousFishingLine;
            actor.cratePotion = previousCratePotion;
            Main.showItemText = previousItemText;
            Main.gameMenu = previousMenu;
            Main.playerInventory = previousInventoryUI;
            Main.mouseItem = previousMouseItem;
            Main.screenPosition = previousScreen;
            Main.mouseX = previousMouseX;
            Main.mouseY = previousMouseY;
            Main.mouseRight = previousMouseRight;
            Main.mouseRightRelease = previousMouseRightRelease;
            Main.mouseLeft = previousMouseLeft;
            Main.mouseLeftRelease = previousMouseLeftRelease;
            actor.selectedItem = previousSelectedItem;
            Main.stackSplit = previousStackSplit;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            previousAdjacency.CopyTo(actor.adjTile, 0);
            Main.numAvailableRecipes = previousRecipeCount;
            Main.focusRecipe = previousFocusRecipe;
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            Main.netMode = previousMode;
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = previousProgress;
            config.EnableWorldGeneration = previousWorldGeneration;
            Main.rand = previousRandom;
        }
    }

    private static void AuditHoneyFishedIncense(Action<bool, string> check, Player angler, Func<int> landCrate, int crateSlot, int x, int y)
    {
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        int incense = ModContent.ItemType<SpiritVeinIncense>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == incense);
        int stoneCost = recipe.requiredItem.Single(item => item.type == stone).stack;
        int gelCost = recipe.requiredItem.Single(item => item.type == gel).stack;
        int Count(int type) => angler.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        bool Funded() => Count(stone) >= stoneCost && Count(gel) >= gelCost;
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var progression = ModContent.GetInstance<DownedBossSystem>();
        var savedProgress = new TagCompound();
        progression.SaveWorldData(savedProgress);
        int difficulty = Main.GameMode;
        int[] killCounts = (int[])NPC.killCount.Clone();
        var combatText = Main.combatText;
        int poleSlot = angler.selectedItem;
        check(Count(stone) == 0 && Count(gel) == 0, "native honey angler starts with no incense ingredients");
        try
        {
            int guaranteedCrates = Math.Max(
                (stoneCost + CultivationFishingCrate.StoneMin - 1) / CultivationFishingCrate.StoneMin,
                (gelCost + CultivationFishingCrate.MaterialMin - 1) / CultivationFishingCrate.MaterialMin);
            for (int opened = 0; opened < guaranteedCrates && !Funded(); opened++)
            {
                if (opened > 0)
                    crateSlot = landCrate();
                Main.mouseRight = Main.mouseRightRelease = true;
                Main.stackSplit = 0;
                ItemSlot.RightClick(angler.inventory, ItemSlot.Context.InventoryItem, crateSlot);
                Item[] drops = Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
                check(angler.inventory[crateSlot].IsAir && drops.Length == 2
                    && drops.Any(item => item.type == gel) && drops.Any(item => item.type == stone),
                    $"native honey angler opens fished crate {opened + 1} for both incense ingredients");
                foreach (Item drop in drops)
                {
                    check(angler.GetItem(angler.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native honey angler picks up the fished incense ingredient");
                    drop.TurnToAir();
                }
            }
            check(Funded(), "native honey angler funds the entire incense from landed crates");
            int stones = Count(stone), gels = Count(gel);
            for (int dx = 0; dx < 2; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            WorldGen.PlaceObject(x, y, TileID.WorkBenches);
            angler.Center = new Vector2((x + 3) * 16, y * 16);
            angler.AdjTiles();
            int slot = CraftProgressionAuditItem(check, angler, incense);
            check(Count(stone) == stones - stoneCost && Count(gel) == gels - gelCost,
                "native first incense consumes only the required fished ingredients");
            var summon = (CultivationBossSummonItem)angler.inventory[slot].ModItem;
            Main.GameMode = GameModeID.Expert;
            DownedBossSystem.DownedBosses.Remove("spirit_vein_wyrm");
            angler.selectedItem = slot;
            angler.itemAnimation = angler.itemTime = 0;
            angler.controlUseItem = angler.releaseUseItem = true;
            angler.ItemCheck();
            NPC[] spawned = Main.npc.Where(npc =>
                npc.active && npc.type == summon.BossType && !existingNpcs.Contains(npc)).ToArray();
            check(angler.inventory[slot].IsAir && spawned.Length == 1,
                "native incense made entirely from honey fishing summons one Spirit Vein Wyrm");
            Main.combatText = Enumerable.Range(0, combatText.Length).Select(_ => new CombatText { active = true }).ToArray();
            AuditHoneyFishedWyrmReward(check, angler, spawned.Single(), existingItems);
            AuditHoneyFishedFoundationPill(check, angler, x + 4, y);
        }
        finally
        {
            angler.selectedItem = poleSlot;
            angler.controlUseItem = false;
            Main.GameMode = difficulty;
            Main.combatText = combatText;
            killCounts.CopyTo(NPC.killCount, 0);
            progression.LoadWorldData(savedProgress);
            foreach (NPC npc in Main.npc)
                if (npc.active && !existingNpcs.Contains(npc))
                    npc.active = false;
            foreach (Item item in Main.item)
                if (item.active && !existingItems.Contains(item))
                    item.TurnToAir();
        }
    }

    private static void AuditHoneyFishedWyrmReward(Action<bool, string> check, Player angler, NPC wyrm, HashSet<Item> existingItems)
    {
        const string bossId = "spirit_vein_wyrm";
        int bagType = ModContent.ItemType<Content.Items.TreasureBags.SpiritVeinWyrmBag>();
        int coreType = ModContent.ItemType<Content.Items.HandGenerated.LowGradeSpiritCore>();
        Item[] Drops() => Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
        int CountCores() => angler.inventory.Take(58).Where(item => item.type == coreType).Sum(item => item.stack);
        check(wyrm.life == wyrm.lifeMax && !DownedBossSystem.DownedBosses.Contains(bossId),
            "native honey-funded expert encounter starts at full health without a victory flag");
        angler.ApplyDamageToNPC(wyrm, wyrm.lifeMax / 8, 0f, 1, false, DamageClass.Generic);
        check(wyrm.active && wyrm.life < wyrm.lifeMax && wyrm.life > 0
            && !DownedBossSystem.DownedBosses.Contains(bossId) && Drops().All(item => item.type != bagType),
            "native nonlethal honey-funded wyrm hit yields no bag and no victory");
        angler.ApplyDamageToNPC(wyrm, wyrm.lifeMax * 2, 0f, 1, false, DamageClass.Generic);
        Item[] drops = Drops();
        check(!wyrm.active && DownedBossSystem.DownedBosses.Contains(bossId)
            && drops.Count(item => item.type == bagType && item.stack == 1) == 1
            && drops.All(item => item.type != coreType),
            "native expert honey-funded wyrm defeat grants progression and one bag with no loose core");
        Item bag = drops.Single(item => item.type == bagType);
        check(angler.GetItem(angler.whoAmI, bag.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
            "native honey-funded expert bag enters the angler's inventory");
        int bagSlot = Array.FindIndex(angler.inventory, 0, 58, item => item.type == bagType && item.stack == 1);
        check(bagSlot >= 0, "native honey-funded expert bag occupies one inventory slot");
        foreach (Item item in drops)
            item.TurnToAir();
        angler.itemAnimation = angler.itemTime = 0;
        angler.controlUseItem = false;
        Main.mouseItem = new Item();
        Main.mouseRight = Main.mouseRightRelease = true;
        Main.stackSplit = 0;
        ItemSlot.RightClick(angler.inventory, ItemSlot.Context.InventoryItem, bagSlot);
        Item[] cores = Drops().Where(item => item.type == coreType).ToArray();
        check(angler.inventory[bagSlot].IsAir && cores.Length == 1 && cores[0].stack == 1,
            $"native opening consumes the honey-funded expert bag and releases one spirit core; slot={angler.inventory[bagSlot].type}; core stacks={cores.Length}; drops={string.Join(",", Drops().Select(item => item.type))}");
        int before = CountCores();
        check(angler.GetItem(angler.whoAmI, cores[0].Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir
            && CountCores() == before + 1, "native honey-funded expert spirit core reaches the angler's inventory");
        Item stones = Drops().Single(item => item.type == ModContent.ItemType<LowGradeSpiritStone>());
        check(angler.GetItem(angler.whoAmI, stones.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
            "native honey-funded expert spirit stones enter the angler's inventory");
    }

    private static void AuditFreshwaterFishedFoundationPill(Action<bool, string> check, Player angler,
        Dictionary<int, TagCompound> ingredients, int x, int y)
    {
        int pill = ModContent.ItemType<FoundationPill>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int tile = ModContent.TileType<AlchemyCauldronTile>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == pill
            && entry.requiredItem.Any(item => item.type == stone && item.stack == FoundationPill.SpiritStoneCost));
        var inputs = recipe.requiredItem.Where(item => !item.IsAir).ToArray();
        int Count(int type) => angler.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        bool Available()
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
        }

        foreach (Item input in inputs)
        {
            Item stock = ItemIO.Load(ingredients[input.type]);
            check(Count(input.type) == 0 && stock.stack >= input.stack
                && angler.GetItem(angler.whoAmI, stock, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                $"native Foundation Pill input comes only from the two fished crate types: {stock.type}");
        }
        foreach (int dx in new[] { 0, 1 })
        {
            Main.tile[x + dx, y].ClearEverything();
            Main.tile[x + dx, y - 1].ClearEverything();
            Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
            Main.tile[x + dx + 4, y].ClearEverything();
            Main.tile[x + dx + 4, y + 1].ResetToType(TileID.Stone);
        }
        angler.Center = new Vector2((x + 2) * 16, y * 16);
        const int workbenchWoodCost = 10;
        check(Count(ItemID.WorkBench) == 0 && Count(ItemID.Wood) == 0,
            "native freshwater route starts without a workbench or its wood");
        var harvestedSites = new HashSet<Point>();
        int harvestedWood = AuditHarvestVanillaWood(check, angler, workbenchWoodCost, harvestedSites);
        CraftProgressionAuditItem(check, angler, ItemID.WorkBench);
        check(Count(ItemID.Wood) == harvestedWood - workbenchWoodCost,
            "native workbench crafting spends ten gathered wood");
        AuditPlaceCarriedWorkbench(check, angler, x + 4, y);
        check(!Available(), "native fished Foundation Pill recipe needs a placed cauldron");
        int root = ModContent.ItemType<GreenwoodRoot>();
        int rootBefore = Count(root), stonesBefore = Count(stone);
        check(Count(ItemID.Bottle) == 0 && angler.adjTile[TileID.WorkBenches],
            "native freshwater alchemy station craft starts with the placed bench and no bottle");
        int bottles = AuditCraftFishedAlchemyBottles(check, angler, x + 8, y, harvestedSites);
        int cauldronSlot = CraftProgressionAuditItem(check, angler, ModContent.ItemType<AlchemyCauldron>());
        check(Count(root) == rootBefore - AlchemyCauldron.GreenwoodRootCost
            && Count(stone) == stonesBefore - AlchemyCauldron.SpiritStoneCost && Count(ItemID.Bottle) == bottles - 1,
            "native crafted alchemy cauldron spends exact fished roots and stones plus a bottle");
        UseCraftedArenaPlaceable(angler, cauldronSlot, x, y);
        angler.AdjTiles();
        check(angler.inventory[cauldronSlot].IsAir && angler.adjTile[tile] && Available(),
            "native placement spends the crafted cauldron and unlocks the fished Foundation Pill recipe");
        foreach (Item required in inputs)
        {
            Item stock = angler.inventory.Take(58).Single(item => item.type == required.type);
            int previous = stock.stack;
            stock.stack = required.stack - 1;
            check(!Available(), $"native fished Foundation Pill rejects a one-unit shortage: {required.type}");
            stock.stack = previous;
        }
        var before = inputs.ToDictionary(item => item.type, item => Count(item.type));
        int slot = CraftProgressionAuditItem(check, angler, pill);
        check(angler.inventory[slot].type == pill && Count(pill) == 1
            && inputs.All(item => Count(item.type) == before[item.type] - item.stack),
            "native Foundation Pill consumes exact amounts from landed Greenwood and Furnace crate rewards");
        AuditRecoverCarriedWorkbench(check, angler, x + 4, y);
        var originalPlayer = Main.player[angler.whoAmI];
        var world = ModContent.GetInstance<DownedBossSystem>();
        var previousProgress = new TagCompound();
        world.SaveWorldData(previousProgress);
        var previousItems = Main.item.Where(item => item.active).ToHashSet();
        var previousNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        int[] earlyBossTypes = { ModContent.GetInstance<SpiritVeinIncense>().BossType,
            ModContent.GetInstance<SummonGardenBrokenKey>().BossType, ModContent.GetInstance<SummonThunderCallingJade>().BossType };
        var previousEarlyBosses = Main.npc.Take(Main.maxNPCs).Select((npc, index) => (Npc: npc, Slot: index))
            .Where(entry => entry.Npc.active && earlyBossTypes.Contains(entry.Npc.type)).ToArray();
        var previousCombatText = Main.combatText;
        var trialAngler = new Player { whoAmI = angler.whoAmI, active = true, statLife = 100, Center = angler.Center };
        trialAngler.inventory[0] = angler.inventory[slot];
        Item replayPill = trialAngler.inventory[0].Clone();
        angler.inventory[slot] = new Item();
        var expectedMaterials = inputs.ToDictionary(item => item.type, item => before[item.type] - item.stack);
        int carrySlot = 1;
        for (int index = 0; index < 58; index++)
        {
            Item remainder = angler.inventory[index];
            if (remainder.IsAir || (!expectedMaterials.ContainsKey(remainder.type) && remainder.type != ItemID.WorkBench)) continue;
            trialAngler.inventory[carrySlot++] = remainder;
            angler.inventory[index] = new Item();
        }
        Main.player[angler.whoAmI] = trialAngler;
        try
        {
            foreach (var (npc, index) in previousEarlyBosses)
                Main.npc[index] = new NPC { whoAmI = index };
            Main.combatText = Enumerable.Range(0, previousCombatText.Length)
                .Select(_ => new CombatText { active = true }).ToArray();
            AuditFishedGardenPrerequisite(check, trialAngler, x, y + 22, harvestedSites);
            expectedMaterials[stone] -= EarlyFishedTrialStoneCost;
            expectedMaterials[ModContent.ItemType<GreenwoodRoot>()] -= GardenAuditRootCost + QiCondensingPill.GreenwoodRootCost;
            var state = AuditFishedFoundationTrial(check, trialAngler, 0, x, y + 22, earnedGardenPrerequisite: true);
            check(state.cultivationStage == CultivationStage.Foundation && !state.CanRetryTribulation()
                && trialAngler.inventory[0].IsAir,
                "native freshwater crate-funded Foundation Pill completes the minor tribulation without restoring the spent pill");
            string directory = Path.Combine(Main.SavePath, "XianXia", "FreshwaterFoundationCharacter");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "FreshwaterFoundation-" + Guid.NewGuid().ToString("N") + ".plr");
            WriteCultivationPlayerFiles(trialAngler, path);
            var saved = Player.LoadPlayer(path, false);
            check(saved?.Player != null && saved.customDataFail == null,
                "native freshwater crate-funded character reloads from its actual player files");
            Player reloaded = saved.Player;
            var reloadedState = reloaded.GetModPlayer<XianXiaPlayer>();
            var completed = state.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
            check(reloadedState.CaptureSnapshot() == completed && reloadedState.TribulationSession == 0
                && !reloadedState.CanRetryTribulation() && reloadedState.maxSpiritualEnergy == state.maxSpiritualEnergy
                && !CombinedHooks.CanUseItem(reloaded, replayPill),
                "native freshwater crate-funded character keeps its completed breakthrough and rejects a repeat pill after reload");
            int jade = ModContent.ItemType<SummonThunderCallingJade>();
            check(expectedMaterials.All(entry => reloaded.inventory.Take(58).Where(item => item.type == entry.Key).Sum(item => item.stack) == entry.Value)
                && reloaded.inventory.Take(58).Where(item => item.type == jade).Sum(item => item.stack) == 1
                && reloaded.inventory.Take(58).Where(item => item.type == ItemID.WorkBench).Sum(item => item.stack) == 1
                && !reloaded.inventory.Any(item => !item.IsAir && item.type == pill),
                "native freshwater Foundation save preserves fished material remainders and the unused summon without restoring the spent pill");
            reloaded.whoAmI = trialAngler.whoAmI;
            reloaded.active = true;
            reloaded.Center = trialAngler.Center;
            check(expectedMaterials[stone] >= FishedFoundationRouteStoneReserve - EarlyFishedTrialStoneCost,
                "native freshwater crate-funded character carries enough fished stones for Star Abyss through Inspector crafting without a fixture grant");
            AuditReloadedGoldenCore(check, reloaded, earnFurnaceVictory: true);
            var goldenCore = reloadedState.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
            check(reloadedState.cultivationStage == CultivationStage.GoldenCore && !reloadedState.CanRetryTribulation()
                && goldenCore.Comprehension == completed.Comprehension + 1,
                "native freshwater Foundation character completes the next realm without losing its first trial reward");

            int crystal = ModContent.ItemType<StarEclipseCrystal>();
            int crystalsLeft = reloaded.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack);
            expectedMaterials[stone] -= FurnaceAuditStoneCost + StarAbyssAuditStoneCost;
            expectedMaterials[ModContent.ItemType<FurnaceSlagIron>()] -= FurnaceAuditSlagCost;
            string goldenPath = Path.Combine(directory, "FreshwaterGoldenCore-" + Guid.NewGuid().ToString("N") + ".plr");
            WriteCultivationPlayerFiles(reloaded, goldenPath);
            var goldenSave = Player.LoadPlayer(goldenPath, false);
            check(goldenSave?.Player != null && goldenSave.customDataFail == null,
                "native freshwater successor realm reloads from its own player files");
            Player goldenPlayer = goldenSave.Player;
            var goldenState = goldenPlayer.GetModPlayer<XianXiaPlayer>();
            check(goldenState.CaptureSnapshot() == goldenCore && goldenState.TribulationSession == 0
                && goldenState.maxSpiritualEnergy == reloadedState.maxSpiritualEnergy && !goldenState.CanRetryTribulation(),
                "native freshwater successor save retains both completed trials, comprehension and capacity");
            check(expectedMaterials.All(entry => goldenPlayer.inventory.Take(58).Where(item => item.type == entry.Key).Sum(item => item.stack) == entry.Value)
                && goldenPlayer.inventory.Take(58).Where(item => item.type == jade).Sum(item => item.stack) == 1
                && goldenPlayer.inventory.Take(58).Where(item => item.type == ItemID.WorkBench).Sum(item => item.stack) == 1
                && goldenPlayer.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack) == crystalsLeft
                && !goldenPlayer.inventory.Any(item => !item.IsAir && item.type == pill),
                "native freshwater successor save preserves fished leftovers after Star Abyss crafting and the earned crystal remainder");
        }
        finally
        {
            Main.combatText = previousCombatText;
            Main.player[angler.whoAmI] = originalPlayer;
            world.LoadWorldData(previousProgress);
            foreach (var item in Main.item.Where(item => item.active && !previousItems.Contains(item))) item.active = false;
            foreach (var npc in Main.npc.Where(npc => npc.active && !previousNpcs.Contains(npc))) npc.active = false;
            foreach (var (npc, index) in previousEarlyBosses)
                Main.npc[index] = npc;
        }
    }

    private static void AuditHoneyFishedFoundationPill(Action<bool, string> check, Player angler, int x, int y)
    {
        int pill = ModContent.ItemType<FoundationPill>();
        int core = ModContent.ItemType<Content.Items.HandGenerated.LowGradeSpiritCore>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int root = ModContent.ItemType<GreenwoodRoot>();
        int slag = ModContent.ItemType<FurnaceSlagIron>();
        int tile = ModContent.TileType<AlchemyCauldronTile>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled
            && entry.createItem.type == pill && entry.requiredItem.Any(item => item.type == core));
        int Count(int type) => angler.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int stones = Count(stone);
        check(Count(core) == 1 && stones >= FoundationPill.CoreRecipeStoneCost,
            "native honey-funded angler brings the earned core and stones to the alchemy station");
        angler.inventory[30] = new Item(root, FoundationPill.GreenwoodRootCost);
        angler.inventory[31] = new Item(slag, FoundationPill.FurnaceSlagCost);
        for (int dx = 0; dx < 2; dx++)
        {
            Tile ground = Main.tile[x + dx, y + 1];
            ground.HasTile = true;
            ground.TileType = TileID.Stone;
        }
        WorldGen.PlaceObject(x, y, tile);
        angler.Center = new Vector2((x + 2) * 16, y * 16);
        angler.AdjTiles();
        Main.mouseItem = new Item();
        Recipe.FindRecipes();
        check(angler.adjTile[tile] && Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
            "native alchemy station exposes the Foundation Pill recipe using the earned core");
        Main.CraftItem(recipe);
        check(Main.mouseItem.type == pill && Main.mouseItem.stack == 1
            && Count(core) == 0 && Count(stone) == stones - FoundationPill.CoreRecipeStoneCost
            && Count(root) == 0 && Count(slag) == 0,
            "native Foundation Pill consumes the actual honey-funded wyrm core and the reduced stone cost");
        int pillSlot = Array.FindIndex(angler.inventory, 0, 58, item => item.IsAir);
        check(pillSlot >= 0, "native honey-funded character has inventory space for the crafted pill");
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(angler.inventory, ItemSlot.Context.InventoryItem, pillSlot);
        check(Main.mouseItem.IsAir && angler.inventory[pillSlot].type == pill && Count(pill) == 1,
            "native honey-funded Foundation Pill transfers directly from crafting into inventory");

        var state = AuditFishedFoundationTrial(check, angler, pillSlot, x, y + 22);
        var completed = state.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        string directory = Path.Combine(Main.SavePath, "XianXia", "HoneyFoundationCharacter");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "HoneyFoundation-" + Guid.NewGuid().ToString("N") + ".plr");
        WriteCultivationPlayerFiles(angler, path);
        var saved = Player.LoadPlayer(path, false);
        check(saved?.Player != null && saved.customDataFail == null,
            "native honey-funded Foundation character files load without errors");
        Player reloaded = saved.Player;
        var reloadedState = reloaded.GetModPlayer<XianXiaPlayer>();
        check(reloadedState.CaptureSnapshot() == completed && reloadedState.TribulationSession == 0
            && !reloadedState.CanRetryTribulation() && reloadedState.maxSpiritualEnergy == state.maxSpiritualEnergy,
            "native honey-funded Foundation character reloads with its completed trial and capacity");
        int jade = ModContent.ItemType<SummonThunderCallingJade>();
        int incense = ModContent.ItemType<SpiritVeinIncense>();
        check(reloaded.inventory.All(item => item.IsAir || (item.type != pill && item.type != core && item.type != incense)),
            "native honey-funded Foundation save does not restore the consumed pill, spirit core or incense");
        check(Count(jade) == 1 && reloaded.inventory.Take(58).Where(item => item.type == jade).Sum(item => item.stack) == 1,
            "native honey-funded Foundation save preserves exactly the unspent cloud summon from the original stack");
        reloaded.whoAmI = angler.whoAmI;
        reloaded.active = true;
        reloaded.Center = angler.Center;
        AuditReloadedGoldenCore(check, reloaded);
        check(reloadedState.cultivationStage == CultivationStage.GoldenCore
            && reloadedState.CaptureSnapshot().Comprehension == completed.Comprehension + 1
            && !reloadedState.CanRetryTribulation(),
            "native honey-funded character earns its second completed realm after reloading Foundation");
    }

    private static XianXiaPlayer AuditFishedFoundationTrial(Action<bool, string> check, Player angler, int pillSlot, int x, int y,
        bool earnedGardenPrerequisite = false)
    {
        int pill = ModContent.ItemType<FoundationPill>();
        int Count(int type) => angler.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        var state = angler.GetModPlayer<XianXiaPlayer>();
        Item replay = angler.inventory[pillSlot].Clone();
        void UsePill()
        {
            angler.selectedItem = pillSlot;
            angler.itemAnimation = angler.itemTime = 0;
            angler.controlUseItem = angler.releaseUseItem = true;
            angler.ItemCheck();
            angler.controlUseItem = false;
        }

        var initial = state.CaptureSnapshot();
        UsePill();
        check(state.CaptureSnapshot() == initial && Count(pill) == 1,
            "native use of the earned Foundation Pill at a lower realm leaves the pill and progress intact");
        if (earnedGardenPrerequisite)
        {
            int condensing = ModContent.ItemType<QiCondensingPill>();
            int slot = Array.FindIndex(angler.inventory, 0, 58, item => item.type == condensing && item.stack == 1);
            check(slot >= 0, "native freshwater attunement carries the crafted Qi Condensing Pill");
            AuditUseEarlyFishedBreakthrough(check, angler, slot, CultivationStage.QiCondensation);
        }
        else
            state.cultivationStage = CultivationStage.QiCondensation;
        const string trial = "tribulation_cloud_avatar";
        DownedBossSystem.DownedBosses.Remove(trial);
        var beforeTrial = state.CaptureSnapshot();
        UsePill();
        check(state.CaptureSnapshot() == beforeTrial && Count(pill) == 1,
            "native use of the earned Foundation Pill before defeating the cloud avatar leaves inventory and progress intact");

        AuditFishedCloudTrial(check, angler, x, y, earnedGardenPrerequisite);
        UsePill();
        check(state.cultivationStage == CultivationStage.Foundation && state.tribulationTimer > 0
            && Count(pill) == 0 && angler.inventory[pillSlot].type == ItemID.None,
            "native use consumes the earned Foundation Pill and starts the Foundation tribulation");
        var after = state.CaptureSnapshot();
        check(!CombinedHooks.CanUseItem(angler, replay) && state.CaptureSnapshot() == after,
            "native a second Foundation Pill cannot restart the active tribulation or repeat the breakthrough");

        AuditFullMinorTrial(check, state, CultivationStage.Foundation);
        return state;
    }

    private static void AuditFishedGardenPrerequisite(Action<bool, string> check, Player actor, int x, int y, HashSet<Point> harvestedSites)
    {
        const string garden = "garden_warden";
        const int width = 12;
        var tiles = new AuditTileSnapshot[GreenwoodHerbGardenBiome.RequiredTiles];
        var benchTiles = new AuditTileSnapshot[2, 2];
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), root = ModContent.ItemType<GreenwoodRoot>();
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int stonesBefore = Count(stone), rootsBefore = Count(root);
        Vector2 center = actor.Center;
        int mode = Main.netMode;
        var adjacency = (bool[])actor.adjTile.Clone();
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        for (int index = 0; index < tiles.Length; index++)
        {
            Tile tile = Main.tile[x + index % width, y + index / width];
            tiles[index] = AuditTileSnapshot.Capture(tile);
            tile.ResetToType((ushort)ModContent.TileType<GreenwoodConstructedTile>());
        }
        for (int dx = 0; dx < 2; dx++)
        for (int dy = 0; dy < 2; dy++)
            benchTiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + 4 + dx, y - 2 + dy]);
        try
        {
            for (int dx = 0; dx < 2; dx++)
            {
                Main.tile[x + 4 + dx, y - 2].ClearEverything();
                Main.tile[x + 4 + dx, y - 1].ResetToType(TileID.Stone);
            }
            actor.Center = new Vector2((x + 6) * 16, (y - 2) * 16);
            AuditPlaceCarriedWorkbench(check, actor, x + 4, y - 2);
            Main.netMode = NetmodeID.Server;
            scan.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            Main.netMode = mode;
            actor.AdjTiles();
            check(actor.InModBiome<GreenwoodHerbGardenBiome>() && actor.adjTile[TileID.WorkBenches],
                "native freshwater angler finds the placed workbench inside the constructed garden");
            AuditFishedWyrmPrerequisite(check, actor);
            DownedBossSystem.DownedBosses.Remove(garden);
            CraftProgressionAuditItem(check, actor, ModContent.ItemType<GardenBrokenKey>());
            var summon = ModContent.GetInstance<SummonGardenBrokenKey>();
            int slot = CraftProgressionAuditItem(check, actor, summon.Type);
            check(Count(stone) == stonesBefore - WyrmAuditStoneCost - GardenAuditStoneCost - QiDrawingTalisman.SpiritStoneCost
                && Count(root) == rootsBefore - GardenAuditRootCost,
                "native garden prerequisite uses the exact fished roots and spirit stones");
            AuditUseEarlyFishedSummon(check, actor, slot, summon, garden);

            int gel = ModContent.ItemType<SpiritGel>();
            const int cloudCost = 8, gelCost = 3;
            int gelShortfall = Math.Max(0, 2 * gelCost - Count(gel));
            AuditCollectIncenseGel(check, actor, gelShortfall, Main.item.Where(item => item.active).ToHashSet());
            int gelBefore = Count(gel);
            check(Count(ItemID.Cloud) == 0, "native freshwater character starts with no cloud blocks");
            AuditMineVanillaMaterial(check, actor, x + width + 2, y - 2, TileID.Cloud, ItemID.Cloud, 2 * cloudCost, harvestedSites);
            check(Count(ItemID.Cloud) == 2 * cloudCost, "native cloud mining and pickup supplies both summon recipes");
            int summonType = ModContent.ItemType<SummonThunderCallingJade>();
            CraftProgressionAuditItem(check, actor, ModContent.ItemType<ThunderCallingJade>());
            int first = CraftProgressionAuditItem(check, actor, summonType);
            CraftProgressionAuditItem(check, actor, ModContent.ItemType<ThunderCallingJade>());
            int second = CraftProgressionAuditItem(check, actor, summonType);
            ItemLoader.TryStackItems(actor.inventory[first], actor.inventory[second], out int moved, false);
            check(moved == 1 && actor.inventory[first].stack == 2 && actor.inventory[second].IsAir && Count(ItemID.Cloud) == 0
                && Count(gel) == gelBefore - 2 * gelCost
                && Count(stone) == stonesBefore - EarlyFishedTrialStoneCost + QiCondensingPill.SpiritStoneCost,
                "native two cloud trial summons consume exact fished stones and slime gel at the placed workbench");
            actor.inventory[second].TurnToAir();
            AuditCraftFishedCondensingPill(check, actor, x + 8, y - 2, harvestedSites);
            check(Count(stone) == stonesBefore - EarlyFishedTrialStoneCost
                && Count(root) == rootsBefore - GardenAuditRootCost - QiCondensingPill.GreenwoodRootCost,
                "native early fishing progression spends exactly the earned stone and root budget");
            AuditRecoverCarriedWorkbench(check, actor, x + 4, y - 2);
        }
        finally
        {
            for (int index = 0; index < tiles.Length; index++)
                tiles[index].Restore(Main.tile[x + index % width, y + index / width]);
            for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
                benchTiles[dx, dy].Restore(Main.tile[x + 4 + dx, y - 2 + dy]);
            actor.Center = center;
            adjacency.CopyTo(actor.adjTile, 0);
            scan.ResetScan();
            Main.netMode = mode;
        }
    }

    private static void AuditPlaceCarriedWorkbench(Action<bool, string> check, Player actor, int x, int y)
    {
        int slot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == ItemID.WorkBench && item.stack == 1);
        check(slot >= 0, "native freshwater character carries the crafted workbench to the next site");
        UseCraftedArenaPlaceable(actor, slot, x, y);
        actor.AdjTiles();
        check(actor.inventory[slot].IsAir && actor.adjTile[TileID.WorkBenches]
            && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.WorkBenches,
            "native item placement consumes the carried workbench and registers its adjacency");
    }

    private static void AuditRecoverCarriedWorkbench(Action<bool, string> check, Player actor, int x, int y)
    {
        var existing = Main.item.Where(item => item.active).ToHashSet();
        WorldGen.KillTile(x, y);
        Item[] drops = Main.item.Where(item => item.active && item.type == ItemID.WorkBench && !existing.Contains(item)).ToArray();
        check(!Main.tile[x, y].HasTile && !Main.tile[x + 1, y].HasTile && drops.Length == 1 && drops[0].stack == 1,
            "native workbench removal clears both tiles and returns a single item");
        Item drop = drops.Single();
        check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir
            && actor.inventory.Take(58).Where(item => item.type == ItemID.WorkBench).Sum(item => item.stack) == 1,
            "native pickup returns the removed workbench to the freshwater character");
        drop.TurnToAir();
        actor.AdjTiles();
    }

    private static void AuditUseEarlyFishedBreakthrough(Action<bool, string> check, Player actor, int slot, CultivationStage target)
    {
        actor.selectedItem = slot;
        actor.itemAnimation = actor.itemTime = 0;
        actor.controlUseItem = actor.releaseUseItem = true;
        actor.ItemCheck();
        actor.controlUseItem = false;
        actor.itemAnimation = actor.itemTime = 0;
        check(actor.GetModPlayer<XianXiaPlayer>().cultivationStage == target && actor.inventory[slot].IsAir,
            $"native freshwater progression consumes the crafted item to enter {target}");
    }

    private static int AuditCraftClayFurnace(Action<bool, string> check, Player actor, int x, int y, HashSet<Point> harvestedSites)
    {
        int CountWood() => actor.inventory.Take(58).Where(item => item.type == ItemID.Wood).Sum(item => item.stack);
        int wood = CountWood();
        check(!actor.HasItem(ItemID.ClayBlock) && !actor.HasItem(ItemID.StoneBlock),
            "native freshwater clay furnace starts without clay or stone");
        AuditMineVanillaMaterial(check, actor, x + 6, y - 2, TileID.ClayBlock, ItemID.ClayBlock, EarthClayFurnace.ClayCost, harvestedSites);
        AuditMineVanillaMaterial(check, actor, x + 6, y + 5, TileID.Stone, ItemID.StoneBlock, EarthClayFurnace.StoneCost, harvestedSites);
        int harvest = AuditHarvestVanillaWood(check, actor, Math.Max(0, EarthClayFurnace.WoodCost - wood), harvestedSites);
        int furnaceSlot = CraftProgressionAuditItem(check, actor, ModContent.ItemType<EarthClayFurnace>());
        check(!actor.HasItem(ItemID.ClayBlock) && !actor.HasItem(ItemID.StoneBlock)
            && CountWood() == wood + harvest - EarthClayFurnace.WoodCost,
            "native crafted clay furnace consumes the exact vanilla material stacks");
        return furnaceSlot;
    }

    private static void AuditCraftFishedCondensingPill(Action<bool, string> check, Player actor, int x, int y, HashSet<Point> harvestedSites)
    {
        var tiles = new AuditTileSnapshot[3, 4];
        Vector2 center = actor.Center;
        var adjacency = (bool[])actor.adjTile.Clone();
        for (int dx = 0; dx < 3; dx++)
        for (int dy = -2; dy <= 1; dy++)
            tiles[dx, dy + 2] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);
        try
        {
            check(!actor.HasItem(ItemID.Wood), "native freshwater condensing route starts without wood for the clay furnace");
            int furnaceSlot = AuditCraftClayFurnace(check, actor, x, y, harvestedSites);
            AuditPlaceClayFurnace(check, actor, furnaceSlot, x, y);
            CraftProgressionAuditItem(check, actor, ModContent.ItemType<QiCondensingPill>());
        }
        finally
        {
            for (int dx = 0; dx < 3; dx++)
            for (int dy = -2; dy <= 1; dy++)
                tiles[dx, dy + 2].Restore(Main.tile[x + dx, y + dy]);
            actor.Center = center;
            adjacency.CopyTo(actor.adjTile, 0);
        }
    }

    private static void AuditPlaceClayFurnace(Action<bool, string> check, Player actor, int furnaceSlot, int x, int y)
    {
        for (int dx = 0; dx < 3; dx++)
        {
            for (int dy = -2; dy <= 0; dy++) Main.tile[x + dx, y + dy].ClearEverything();
            Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        }
        UseCraftedArenaPlaceable(actor, furnaceSlot, x, y);
        actor.Center = new Vector2((x + 1) * 16, y * 16 - 16);
        actor.AdjTiles();
        check(actor.inventory[furnaceSlot].IsAir && actor.adjTile[ModContent.TileType<EarthClayFurnaceTile>()],
            "native placement consumes one crafted clay furnace and registers its adjacency");
    }

    private static int AuditCraftFishedAlchemyBottles(Action<bool, string> check, Player actor, int x, int y, HashSet<Point> harvestedSites)
    {
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        var tiles = new AuditTileSnapshot[3, 3];
        var adjacency = (bool[])actor.adjTile.Clone();
        Vector2 center = actor.Center;
        for (int dx = 0; dx < 3; dx++)
        for (int dy = -1; dy <= 1; dy++)
            tiles[dx, dy + 1] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);
        try
        {
            check(Count(ItemID.SandBlock) == 0 && Count(ItemID.Glass) == 0, "native alchemy bottle route starts without sand or glass");
            AuditMineVanillaMaterial(check, actor, x + 6, y, TileID.Sand, ItemID.SandBlock, 2, harvestedSites);
            const int stoneCost = 20, furnaceWoodCost = 4, torchWoodCost = 1, torchCost = 3;
            int stoneBefore = Count(ItemID.StoneBlock);
            AuditMineVanillaMaterial(check, actor, x + 6, y + 4, TileID.Stone, ItemID.StoneBlock, stoneCost, harvestedSites);
            int woodBefore = Count(ItemID.Wood);
            int harvested = AuditHarvestVanillaWood(check, actor, furnaceWoodCost + torchWoodCost, harvestedSites);
            int gelBefore = Count(ItemID.Gel);
            var combatText = Main.combatText;
            try
            {
                Main.combatText = combatText.Select(_ => new CombatText { active = true }).ToArray();
                AuditCollectSlimeGel(check, actor, 1, Main.item.Where(item => item.active).ToHashSet(), NPCID.BlueSlime, ItemID.Gel);
            }
            finally { Main.combatText = combatText; }
            int gelAvailable = Count(ItemID.Gel);
            check(gelAvailable > gelBefore, "native vanilla slime supplies gel for the furnace torches");
            CraftProgressionAuditItem(check, actor, ItemID.Torch, expectedStack: torchCost);
            check(Count(ItemID.Gel) == gelAvailable - 1, "native torch crafting consumes one acquired gel");
            int furnaceSlot = CraftProgressionAuditItem(check, actor, ItemID.Furnace);
            check(Count(ItemID.StoneBlock) == stoneBefore && Count(ItemID.Torch) == 0
                && Count(ItemID.Wood) == woodBefore + harvested - furnaceWoodCost - torchWoodCost,
                "native crafted vanilla furnace consumes mined stone, harvested wood and crafted torches");
            for (int dx = 0; dx < 3; dx++)
            {
                Main.tile[x + dx, y - 1].ClearEverything();
                Main.tile[x + dx, y].ClearEverything();
                Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
            }
            var furnace = Terraria.ObjectData.TileObjectData.GetTileData(TileID.Furnaces, 0);
            UseCraftedArenaPlaceable(actor, furnaceSlot, x + furnace.Origin.X, y - 1 + furnace.Origin.Y);
            actor.Center = new Vector2((x + 1) * 16, y * 16 - 16);
            actor.AdjTiles();
            check(actor.inventory[furnaceSlot].IsAir && Main.tile[x, y].HasTile
                && Main.tile[x, y].TileType == TileID.Furnaces && actor.adjTile[TileID.Furnaces],
                "native alchemy bottle route places and consumes the crafted vanilla furnace");
            CraftProgressionAuditItem(check, actor, ItemID.Glass);
            check(Count(ItemID.SandBlock) == 0 && Count(ItemID.Glass) == 1,
                "native vanilla furnace turns the two mined sand blocks into one glass block");

            Recipe.FindRecipes();
            var bottles = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(recipe => recipe.createItem.type == ItemID.Bottle && recipe.createItem.stack == 2
                    && recipe.requiredItem.Any(item => item.type == ItemID.Glass && item.stack == 1));
            check(bottles != null, "native vanilla furnace exposes the two-bottle glass recipe");
            Main.CraftItem(bottles!);
            int slot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
            check(slot >= 0, "native bottle crafting has a free inventory slot");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, slot);
            check(Main.mouseItem.IsAir && Count(ItemID.Bottle) == 2 && Count(ItemID.Glass) == 0,
                "native glass crafting delivers two bottles for the alchemy cauldron route");
            return Count(ItemID.Bottle);
        }
        finally
        {
            actor.Center = center;
            adjacency.CopyTo(actor.adjTile, 0);
            for (int dx = 0; dx < 3; dx++)
            for (int dy = -1; dy <= 1; dy++)
                tiles[dx, dy + 1].Restore(Main.tile[x + dx, y + dy]);
        }
    }

    private static int AuditHarvestVanillaWood(Action<bool, string> check, Player actor, int required, HashSet<Point> harvestedSites)
    {
        const int halfWidth = 4, treeHeight = 40;
        int woodBefore = actor.inventory.Take(58).Where(item => item.type == ItemID.Wood).Sum(item => item.stack);
        int total = 0;
        int bottom = Math.Min((int)Main.worldSurface + 60, Main.maxTilesY - 12);
        for (int y = treeHeight + 12; y < bottom && total < required; y++)
        for (int x = 12; x < Main.maxTilesX - 12 && total < required; x++)
        {
            Tile trunk = Main.tile[x, y], ground = Main.tile[x, y + 1];
            if (harvestedSites.Contains(new Point(x, y)) || !trunk.HasTile || trunk.TileType != TileID.Trees || !ground.HasTile || ground.TileType != TileID.Grass)
                continue;

            var cells = new AuditTileSnapshot[2 * halfWidth + 1, treeHeight + 2];
            for (int dx = -halfWidth; dx <= halfWidth; dx++)
            for (int dy = -treeHeight; dy <= 1; dy++)
            {
                var cell = new Point(x + dx, y + dy);
                Tile tile = Main.tile[cell.X, cell.Y];
                cells[dx + halfWidth, dy + treeHeight] = AuditTileSnapshot.Capture(tile);
                if (tile.HasTile && tile.TileType == TileID.Trees) harvestedSites.Add(cell);
            }
            var existing = Main.item.Where(item => item.active).ToHashSet();
            try
            {
                WorldGen.KillTile(x, y);
                check(!trunk.HasTile, "native timber harvest breaks the loaded forest tree trunk");
                foreach (Item wood in Main.item.Where(item => item.active && item.type == ItemID.Wood && !existing.Contains(item)))
                {
                    total += wood.stack;
                    check(actor.GetItem(actor.whoAmI, wood.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native inventory accepts harvested forest wood");
                }
            }
            finally
            {
                foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item))) drop.TurnToAir();
                for (int dx = -halfWidth; dx <= halfWidth; dx++)
                for (int dy = -treeHeight; dy <= 1; dy++)
                    cells[dx + halfWidth, dy + treeHeight].Restore(Main.tile[x + dx, y + dy]);
            }
        }

        int harvested = total;
        if (total < required)
        {
            var shortfall = new Item(ItemID.Wood, required - total);
            total = required;
            check(actor.GetItem(actor.whoAmI, shortfall, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native inventory accepts the furnace audit shortfall in worlds without enough forest trees");
        }
        check(actor.inventory.Take(58).Where(item => item.type == ItemID.Wood).Sum(item => item.stack) == woodBefore + total,
            $"native furnace wood supplies: harvested={harvested}, fixture={total - harvested}");
        return total;
    }

    private static void AuditMineVanillaMaterial(Action<bool, string> check, Player actor, int x, int y,
        ushort tileType, int itemType, int required, HashSet<Point> harvestedSites)
    {
        var sources = new List<Point>();
        bool cloud = tileType == TileID.Cloud;
        int searchBottom = Math.Min((int)(cloud ? Main.worldSurface : Main.rockLayer + 60), Main.maxTilesY - 12);
        for (int row = 12; row < searchBottom && sources.Count < required; row++)
        for (int column = 12; column < Main.maxTilesX - 12 && sources.Count < required; column++)
        {
            Tile source = Main.tile[column, row];
            if (!source.HasTile || source.TileType != tileType || harvestedSites.Contains(new Point(column, row))) continue;
            if (tileType == TileID.Sand && Main.tile[column, row - 1].HasTile) continue;
            // Keep tile framing and drops away from furniture in the loaded world.
            bool isolated = true;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                Tile nearby = Main.tile[column + dx, row + dy];
                isolated &= !nearby.HasTile || nearby.TileType == tileType
                    || !cloud && nearby.TileType is TileID.Dirt or TileID.Stone or TileID.ClayBlock;
            }
            if (isolated) sources.Add(new Point(column, row));
        }
        bool loadedTerrain = sources.Count == required;
        if (!loadedTerrain)
        {
            const int width = 4;
            sources.Clear();
            for (int index = 0; index < required; index++)
                sources.Add(new Point(x + index % width, y + index / width));
        }
        var tiles = new Dictionary<Point, AuditTileSnapshot>();
        foreach (Point source in sources)
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            var cell = new Point(source.X + dx, source.Y + dy);
            if (!tiles.ContainsKey(cell)) tiles.Add(cell, AuditTileSnapshot.Capture(Main.tile[cell.X, cell.Y]));
        }
        var existing = Main.item.Where(item => item.active).ToHashSet();
        Vector2 previousCenter = actor.Center;
        try
        {
            if (!loadedTerrain)
            foreach (Point source in sources)
            {
                Tile fixture = Main.tile[source.X, source.Y];
                fixture.ClearEverything();
                fixture.ResetToType(tileType);
            }

            int pickPower = new Item(ItemID.CopperPickaxe).pick;
            foreach (Point source in sources)
            {
                if (loadedTerrain)
                    check(harvestedSites.Add(source), "native progression mines each loaded-world position only once per fresh character");
                actor.Center = new Vector2(source.X * 16, (source.Y - 2) * 16);
                Tile mined = Main.tile[source.X, source.Y];
                for (int hit = 0; hit < 10 && mined.HasTile; hit++)
                    actor.PickTile(source.X, source.Y, pickPower);
                check(!mined.HasTile, $"native copper pick breaks a tile for material {itemType}");
            }
            Item[] drops = Main.item.Where(item => item.active && item.type == itemType && !existing.Contains(item)).ToArray();
            check(drops.Sum(item => item.stack) == required,
                $"native mining source used {(loadedTerrain ? "loaded world" : "temporary fixture")} and produced {required} × {Lang.GetItemNameValue(itemType)}");
            foreach (Item drop in drops)
                check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    $"native inventory accepts a mined drop of material {itemType}");
        }
        finally
        {
            actor.Center = previousCenter;
            foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item))) drop.TurnToAir();
            foreach (var (cell, original) in tiles) original.Restore(Main.tile[cell.X, cell.Y]);
        }
    }

    private static void AuditFishedCloudTrial(Action<bool, string> check, Player angler, int x, int y, bool earnedGardenPrerequisite)
    {
        const int width = 10;
        var tiles = new AuditTileSnapshot[ThunderMarshCloudsBiome.RequiredTiles];
        for (int index = 0; index < tiles.Length; index++)
            tiles[index] = AuditTileSnapshot.Capture(Main.tile[x + index % width, y + index / width]);
        int mode = Main.netMode;
        Vector2 center = angler.Center;
        var scan = angler.GetModPlayer<ServerBiomePlayer>();
        var loader = LoaderManager.Get<BiomeLoader>();
        var previousNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        try
        {
            int thunderTile = ModContent.TileType<ThunderConstructedTile>();
            for (int index = 0; index < tiles.Length; index++)
            {
                Tile tile = Main.tile[x + index % width, y + index / width];
                tile.ClearEverything();
                tile.HasTile = true;
                tile.TileType = (ushort)thunderTile;
            }
            angler.Center = new Vector2((x + width / 2) * 16, (y - 2) * 16);
            Main.netMode = NetmodeID.Server;
            scan.ResetScan();
            loader.UpdateBiomes(angler);
            Main.netMode = mode;
            check(angler.InModBiome<ThunderMarshCloudsBiome>(), "native fishing-funded angler enters a constructed thunder arena");

            if (earnedGardenPrerequisite)
                check(DownedBossSystem.DownedBosses.Contains("garden_warden"), "native cloud trial uses the earned garden victory");
            else
                DownedBossSystem.DownedBosses.Add("garden_warden");
            int jadeType = ModContent.ItemType<SummonThunderCallingJade>();
            int slot = Array.FindIndex(angler.inventory, 0, 58, item => earnedGardenPrerequisite
                ? item.type == jadeType && item.stack == 2 : item.IsAir);
            check(slot >= 0, "native fishing-funded angler carries the trial summons");
            if (!earnedGardenPrerequisite)
                angler.inventory[slot] = new Item(jadeType, 2);
            angler.GetModPlayer<XianXiaPlayer>().BossSummonCooldown = 0;
            angler.selectedItem = slot;
            angler.itemAnimation = angler.itemTime = 0;
            angler.controlUseItem = angler.releaseUseItem = true;
            angler.ItemCheck();
            angler.controlUseItem = false;
            int avatarType = ModContent.NPCType<Content.NPCs.Bosses.TribulationCloudAvatar>();
            NPC[] avatars = Main.npc.Where(npc => npc.active && npc.type == avatarType && !previousNpcs.Contains(npc)).ToArray();
            check(avatars.Length == 1 && angler.inventory[slot].type == jadeType && angler.inventory[slot].stack == 1,
                "native fishing-funded angler spends only one of two summons to start the cloud avatar trial");
            angler.itemAnimation = angler.itemTime = 0;
            angler.controlUseItem = angler.releaseUseItem = true;
            angler.ItemCheck();
            angler.controlUseItem = false;
            check(angler.inventory[slot].type == jadeType && angler.inventory[slot].stack == 1
                && Main.npc.Count(npc => npc.active && npc.type == avatarType && !previousNpcs.Contains(npc)) == 1,
                "native second cloud summon is retained while the first avatar is active");
            NPC avatar = avatars.Single();
            angler.ApplyDamageToNPC(avatar, avatar.lifeMax * 2, 0f, 1, false, DamageClass.Generic);
            check(!avatar.active && DownedBossSystem.DownedBosses.Contains("tribulation_cloud_avatar")
                && angler.GetModPlayer<XianXiaPlayer>().CanAdvanceCultivation(CultivationStage.Foundation),
                "native cloud avatar defeat writes the world record and unlocks the earned Foundation Pill");
        }
        finally
        {
            for (int index = 0; index < tiles.Length; index++)
                tiles[index].Restore(Main.tile[x + index % width, y + index / width]);
            angler.Center = center;
            Main.netMode = NetmodeID.Server;
            scan.ResetScan();
            loader.UpdateBiomes(angler);
            Main.netMode = mode;
        }
    }

    private static void AuditUseFishedSummon(Action<bool, string> check, Player angler, int slot, bool star, int stationX, int stationY,
        Dictionary<int, TagCompound> carriedRouteIngredients)
    {
        var actor = new Player { whoAmI = angler.whoAmI, active = true, statLife = 100, Center = angler.Center };
        var state = actor.GetModPlayer<XianXiaPlayer>();
        int previousMode = Main.netMode;
        int previousDifficulty = Main.GameMode;
        bool previousDay = Main.dayTime, previousMoonLord = NPC.downedMoonlord;
        string prerequisite = star ? "black_furnace_iron_golem" : "formless_sword_soul";
        string bossId = star ? "abyssal_star_womb" : "heaven_tablet_guardian";
        var worldProgress = ModContent.GetInstance<DownedBossSystem>();
        var savedProgress = new TagCompound();
        worldProgress.SaveWorldData(savedProgress);
        Item crafted = angler.inventory[slot];
        var summon = (CultivationBossSummonItem)crafted.ModItem;
        int bossType = summon.BossType;
        int inspectorType = ModContent.NPCType<Content.NPCs.Bosses.BrokenHeavenInspector>();
        var existing = Main.npc.Where(npc => npc.active).ToHashSet();
        var savedItems = (Item[])Main.item.Clone();
        var savedReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var existingItems = new HashSet<Item>();
        var killCounts = (int[])NPC.killCount.Clone();
        var previousCombatText = Main.combatText;
        try
        {
            // Keep drops from the pond and loaded world outside the boss progression scenario.
            for (int itemSlot = 0; itemSlot < Main.item.Length; itemSlot++)
                Main.item[itemSlot] = new Item { whoAmI = itemSlot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            DownedBossSystem.DownedBosses.Remove(prerequisite);
            DownedBossSystem.DownedBosses.Remove(bossId);
            Main.player[actor.whoAmI] = actor;
            actor.inventory[slot] = crafted;
            angler.inventory[slot] = new Item();
            Main.netMode = NetmodeID.Server;
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            Main.netMode = NetmodeID.SinglePlayer;
            if (!Main.getGoodWorld && !Main.zenithWorld)
                Main.GameMode = GameModeID.Normal;
            bool bagDifficulty = Main.expertMode;
            if (bagDifficulty)
                Main.combatText = Enumerable.Range(0, previousCombatText.Length).Select(_ => new CombatText { active = true }).ToArray();
            state.cultivationStage = star ? CultivationStage.Foundation : CultivationStage.NascentSoul;
            Main.dayTime = false;
            var failure = BossSummonTransactions.PreviewEligibilityFailure(actor, summon);
            check(failure != null && crafted.stack == 1, "native fished summon remains intact when the prerequisite boss is missing");
            DownedBossSystem.DownedBosses.Add(prerequisite);
            if (star)
            {
                Main.dayTime = true;
                check(BossSummonTransactions.PreviewEligibilityFailure(actor, summon) != null,
                    "native fished Star Abyss summon still requires night");
                Main.dayTime = false;
            }
            failure = BossSummonTransactions.PreviewEligibilityFailure(actor, summon);
            check(failure == null, $"native fished summon meets its world and arena gates: {failure}");
            actor.selectedItem = slot;
            actor.controlUseItem = actor.releaseUseItem = true;
            actor.ItemCheck();
            var spawned = Main.npc.Where(npc => npc.active && npc.type == bossType && !existing.Contains(npc)).ToArray();
            check(actor.inventory[slot].IsAir && spawned.Length == 1,
                "native use consumes the crafted fishing-funded summon and creates the expected boss");
            NPC boss = spawned.Single();
            boss.life = 1;
            if (!bagDifficulty)
                Main.netMode = NetmodeID.Server;
            actor.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            Main.netMode = NetmodeID.SinglePlayer;
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                $"native defeat of the fishing-funded {bossId} records its world progression");
            int material = star ? ModContent.ItemType<StarEclipseCrystal>() : ModContent.ItemType<HeavenDaoFragment>();
            if (bagDifficulty)
            {
                int bag = star ? ModContent.ItemType<Content.Items.TreasureBags.AbyssalStarWombBag>()
                    : ModContent.ItemType<Content.Items.TreasureBags.HeavenTabletGuardianBag>();
                AuditOpenEarnedBossBag(check, actor, existingItems, bag, material);
            }
            var drops = Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
            var materials = drops.Where(item => item.type == material).ToArray();
            int count = materials.Sum(item => item.stack);
            check(count is >= 24 and <= 44 && (star || drops.Any(item =>
                    item.type == ModContent.ItemType<Content.Items.HandGenerated.HeavenTabletSeal>() && item.stack == 1)),
                $"native {(bagDifficulty ? "boss bag" : "classic loot")} includes progression materials from the fishing-funded {bossId}");
            foreach (Item drop in materials)
                check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    $"native inventory accepts the actual {bossId} material drop");
            check(actor.inventory.Where(item => item.type == material).Sum(item => item.stack) == count,
                $"native pickup preserves the full {bossId} material stack total");
            if (star)
            {
                Item carried = angler.inventory.First(item => item.type == ModContent.ItemType<StarAbyssMembrane>());
                Item oneMembrane = carried.Clone();
                oneMembrane.stack = 1;
                check(actor.GetItem(actor.whoAmI, oneMembrane, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native forbidden talisman prep reuses a membrane from the same fishing crate");
                if (--carried.stack == 0) carried.TurnToAir();
            }
            int followupSlot = AuditCraftWithFishedBossLoot(check, actor, star, material, drops, stationX, stationY);
            actor.selectedItem = followupSlot;
            actor.controlUseItem = actor.releaseUseItem = true;
            if (star)
            {
                state.spiritualEnergy = state.maxSpiritualEnergy = 100;
                state.spiritPressure = 55;
                actor.ItemCheck();
                check(actor.inventory[followupSlot].stack == 1 && state.spiritualEnergy == 100 && state.spiritPressure == 55,
                    "native crafted forbidden talisman stays intact when spiritual energy is already full");
                state.spiritualEnergy = 40;
                actor.controlUseItem = actor.releaseUseItem = true;
                actor.ItemCheck();
                check(actor.inventory[followupSlot].IsAir && state.spiritualEnergy == 100 && state.spiritPressure == 80
                    && actor.HasBuff(ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>()),
                    "native crafted forbidden talisman restores energy to its cap, reaches the disorder threshold and is consumed");
                Item[] crystalStacks = actor.inventory.Take(58).Where(item => item.type == material && !item.IsAir).ToArray();
                Item crystals = crystalStacks.First();
                foreach (Item other in crystalStacks.Skip(1))
                    ItemLoader.TryStackItems(crystals, other, out _, false);
                check(crystals.stack >= 12, "native Star Abyss boss rewards leave enough crystals for its endgame route accessory");
                carriedRouteIngredients[material] = ItemIO.Save(crystals);
            }
            else
            {
                int sealType = ModContent.ItemType<Content.Items.HandGenerated.HeavenTabletSeal>();
                Item seal = drops.Single(item => item.type == sealType);
                check(actor.GetItem(actor.whoAmI, seal.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native fishing-funded Guardian kill provides the actual seal for the Rebuild Heaven route");
                Item furnace = AuditCraftHeavenFireFurnace(check, actor);
                int furnaceSlot = Array.FindIndex(actor.inventory, 10, 40, item => item.IsAir);
                actor.inventory[furnaceSlot] = furnace;
                Main.netMode = NetmodeID.Server;
                actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                Main.netMode = NetmodeID.SinglePlayer;
                actor.ItemCheck();
                var inspectors = Main.npc.Where(npc => npc.active && npc.type == inspectorType && !existing.Contains(npc)).ToArray();
                check(actor.inventory[followupSlot].IsAir && inspectors.Length == 1,
                    "native guardian victory enables the actually crafted inspector summon and consumes it once");
                actor.controlUseItem = false;
                int remainingUse = Math.Max(actor.itemAnimation, actor.itemTime);
                for (int tick = 0; tick <= remainingUse && actor.inventory[followupSlot].type != ItemID.None; tick++)
                    actor.ItemCheck();
                check(actor.inventory[followupSlot].type == ItemID.None,
                    "native completed Inspector summon animation clears the consumed item before saving");
                AuditFishedInspectorBreakthrough(check, actor, inspectors.Single(), carriedRouteIngredients);
            }
        }
        finally
        {
            foreach (NPC npc in Main.ActiveNPCs)
                if (!existing.Contains(npc) && (npc.type == bossType || npc.type == inspectorType)) npc.active = false;
            Main.combatText = previousCombatText;
            savedItems.CopyTo(Main.item, 0);
            savedReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            killCounts.CopyTo(NPC.killCount, 0);
            worldProgress.LoadWorldData(savedProgress);
            Main.player[actor.whoAmI] = angler;
            Main.netMode = previousMode;
            Main.GameMode = previousDifficulty;
            Main.dayTime = previousDay;
            NPC.downedMoonlord = previousMoonLord;
        }
        check(Main.item.SequenceEqual(savedItems) && Main.timeItemSlotCannotBeReusedFor.SequenceEqual(savedReuse),
            "native fishing-funded boss progression restores the pond and loaded world item slots and reuse timers");
    }

    private static void AuditFishedInspectorBreakthrough(Action<bool, string> check, Player actor, NPC inspector,
        Dictionary<int, TagCompound> carriedRouteIngredients)
    {
        const string inspectorId = "broken_heaven_inspector";
        DownedBossSystem.DownedBosses.Remove(inspectorId);
        DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.LoadData(new TagCompound
        {
            ["cultivationStage"] = (int)CultivationStage.SpiritSevering,
            ["clearedTribulationStages"] = new List<int> { (int)CultivationStage.SpiritSevering }
        });
        Vector2 arenaCenter = actor.Center;
        int moonbone = ModContent.ItemType<Moonbone>();
        int reserveSlot;
        try
        {
            Main.netMode = NetmodeID.Server;
            actor.Center = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 32);
            reserveSlot = AuditPreInspectorMoonbone(check, actor, moonbone);
        }
        finally
        {
            actor.Center = arenaCenter;
            Main.netMode = NetmodeID.SinglePlayer;
        }
        int reserveCount = actor.inventory[reserveSlot].stack;
        int slot = Array.FindIndex(actor.inventory, 0, 10, item => item.IsAir);
        check(slot >= 0 && carriedRouteIngredients.ContainsKey(moonbone),
            "native fishing-funded breakthrough has an empty hotbar slot and an actually fished and crafted Moonbone");
        actor.inventory[slot] = ItemIO.Load(carriedRouteIngredients[moonbone]);
        check(actor.inventory[slot].type == moonbone && actor.inventory[slot].stack == 1,
            "native fishing-funded breakthrough restores the single crafted Moonbone");
        check(state.GetBreakthroughFailure(CultivationStage.Tribulation) == "BreakthroughRequiresTrial",
            "native post-Moon Lord character still needs the actually summoned Inspector defeat");

        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        inspector.life = 1;
        bool bagDifficulty = Main.expertMode;
        if (!bagDifficulty)
            Main.netMode = NetmodeID.Server;
        actor.ApplyDamageToNPC(inspector, 100, 0f, 1, false, DamageClass.Generic);
        Main.netMode = NetmodeID.SinglePlayer;
        check(!inspector.active && DownedBossSystem.DownedBosses.Contains(inspectorId)
            && state.GetBreakthroughFailure(CultivationStage.Tribulation).Length == 0,
            "native Inspector defeat unlocks the Tribulation breakthrough");
        int decreeType = ModContent.ItemType<Content.Items.HandGenerated.ImperialDecreeItem>();
        if (bagDifficulty)
            AuditOpenEarnedBossBag(check, actor, existingItems,
                ModContent.ItemType<Content.Items.TreasureBags.BrokenHeavenInspectorBag>(), decreeType);
        var decrees = Main.item.Where(item => item.active && item.type == decreeType && !existingItems.Contains(item)).ToArray();
        check(decrees.Length == 1 && decrees[0].stack == 1
            && actor.GetItem(actor.whoAmI, decrees[0].Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
            "native Inspector defeat drops one decree that this character can collect");
        actor.selectedItem = slot;
        actor.itemAnimation = actor.itemTime = 0;
        actor.controlUseItem = actor.releaseUseItem = true;
        actor.ItemCheck();
        check(actor.inventory[slot].IsAir && actor.inventory[reserveSlot].type == moonbone && actor.inventory[reserveSlot].stack == reserveCount
            && state.cultivationStage == CultivationStage.Tribulation
            && state.TribulationSession > 0 && state.tribulationKind == XianXiaPlayer.TribulationKind.DaoSevering
            && actor.inventory.Count(item => item.type == decreeType && item.stack == 1) == 1,
            "native using the fishing-funded Moonbone after Inspector defeat starts the trial and preserves the separate reserve and decree");
        Main.netMode = NetmodeID.Server;
        AuditEarnedFieldTrial(check, state, CultivationStage.Tribulation);

        int decreeSlot = Array.FindIndex(actor.inventory, item => item.type == decreeType && item.stack == 1);
        int furnaceType = ModContent.ItemType<Content.Items.Stations.HeavenFireFurnace>();
        int furnaceSlot = Array.FindIndex(actor.inventory, item => item.type == furnaceType && item.stack == 1);
        check(furnaceSlot >= 0, "native fishing-funded Guardian fragments supply the furnace after Inspector defeat");
        Player reloaded = ReloadEarnedCultivationFiles(check, state, "Tribulation");
        var loadedState = reloaded.GetModPlayer<XianXiaPlayer>();
        int fragmentType = ModContent.ItemType<HeavenDaoFragment>();
        int sealType = ModContent.ItemType<Content.Items.HandGenerated.HeavenTabletSeal>();
        var routeIngredients = new Dictionary<int, TagCompound>(carriedRouteIngredients)
        {
            [decreeType] = ItemIO.Save(reloaded.inventory[decreeSlot])
        };
        foreach (int type in new[] { fragmentType, sealType })
        {
            int ingredientSlot = Array.FindIndex(actor.inventory, item => item.type == type && !item.IsAir);
            Item ingredient = actor.inventory[ingredientSlot];
            Item loaded = reloaded.inventory[ingredientSlot];
            check(loaded.type == type && loaded.stack == ingredient.stack && loaded.stack >= (type == fragmentType ? 8 : 1),
                "native Tribulation reload preserves the actual Guardian ingredients for the Rebuild Heaven route");
            routeIngredients[type] = ItemIO.Save(loaded);
        }
        var expected = state.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(loadedState.CaptureSnapshot() == expected && loadedState.maxSpiritualEnergy == state.maxSpiritualEnergy
            && loadedState.TribulationSession == 0 && !loadedState.CanRetryTribulation(),
            "native character reload preserves the earned Tribulation completion and cannot replay it");
        check(reloaded.inventory[decreeSlot].type == decreeType && reloaded.inventory[decreeSlot].stack == 1
            && reloaded.inventory[furnaceSlot].type == furnaceType && reloaded.inventory[furnaceSlot].stack == 1
            && reloaded.inventory[slot].IsAir && reloaded.inventory[reserveSlot].type == moonbone && reloaded.inventory[reserveSlot].stack == reserveCount
            && loadedState.GetBreakthroughFailure(CultivationStage.DaoSevering) == "BreakthroughRequiresTrial",
            "native reloaded player keeps the earned furnace, Inspector decree and unspent moonbone and still needs the final boss");
        // The terminal route audit uses the same spawn-area construction site as the normal progression audit.
        reloaded.Center = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 32);
        int previousLocal = Main.myPlayer;
        RemoteClient previousClient = Netplay.Clients[reloaded.whoAmI];
        try
        {
            Main.myPlayer = Main.maxPlayers;
            Netplay.Clients[reloaded.whoAmI] = new RemoteClient
            {
                Id = reloaded.whoAmI, Socket = new AuditOutputSocket(false), State = 10, IsActive = true
            };
            AuditEarnedTribulationReconnect(check, state, reloaded, routeIngredients);
        }
        finally
        {
            Main.myPlayer = previousLocal;
            Netplay.Clients[reloaded.whoAmI] = previousClient;
        }
    }

    private static int AuditCraftWithFishedBossLoot(Action<bool, string> check, Player actor, bool star, int material,
        Item[] drops, int x, int y)
    {
        actor.controlUseItem = false;
        actor.itemAnimation = actor.itemTime = 0;
        Main.stackSplit = 0;
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int component = star ? ModContent.ItemType<StarAbyssMembrane>() : ModContent.ItemType<HeavenTabletRubbing>();
        int target = star ? ModContent.ItemType<StarAbyssForbiddenTalisman>() : ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>();
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        foreach (Item reward in drops.Where(item => item.type == stone))
            check(actor.GetItem(actor.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native angler picks up spirit stones from the actual boss defeat");

        int materialsBefore = Count(material);
        int stonesRequired = star ? 15 : 37;
        int excessStones = Math.Max(0, Count(stone) - stonesRequired);
        if (Count(stone) < stonesRequired)
        {
            int reserveSlot = Array.FindIndex(actor.inventory, 10, 40, item => item.IsAir);
            actor.inventory[reserveSlot] = new Item(stone, stonesRequired - Count(stone));
        }
        var stationTiles = new AuditTileSnapshot[5, 3];
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
                stationTiles[dx + 2, dy + 1] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);
            Main.tile[x + dx, y - 1].ClearEverything();
            Main.tile[x + dx, y].ClearEverything();
            Tile ground = Main.tile[x + dx, y + 1];
            ground.ClearEverything();
            ground.HasTile = true;
            ground.TileType = TileID.Stone;
        }
        WorldGen.PlaceObject(x, y, TileID.WorkBenches);
        actor.AdjTiles();
        int componentsRequired = star ? 2 : 1;
        int toCraft = componentsRequired - Count(component);
        for (int i = 0; i < toCraft; i++)
            CraftProgressionAuditItem(check, actor, component);
        check(Count(component) == componentsRequired && Count(material) == materialsBefore - 4 * toCraft,
            "native work bench converts the fished boss's actual material rewards into both recipes' components");

        WorldGen.KillTile(x, y, noItem: true);
        WorldGen.KillTile(x + 1, y, noItem: true);
        WorldGen.PlaceObject(x, y, TileID.DemonAltar);
        actor.AdjTiles();
        int slot = CraftProgressionAuditItem(check, actor, target);
        check(Count(component) == 0 && Count(stone) == excessStones && Count(material) == materialsBefore - (star ? 10 : 4),
            "native altar craft spends the exact component, material and spirit stone amounts");
        for (int dx = -2; dx <= 2; dx++)
        for (int dy = -1; dy <= 1; dy++)
            stationTiles[dx + 2, dy + 1].Restore(Main.tile[x + dx, y + dy]);
        return slot;
    }

    private static void AuditStarterFishingHabitatRecovery<TBiome>(
        Action<bool, string> check, Player angler, int x, int y, int tileType, int crateType) where TBiome : ModBiome
    {
        var scans = angler.GetModPlayer<ServerBiomePlayer>();
        var biomes = LoaderManager.Get<BiomeLoader>();
        var fishing = angler.GetModPlayer<CultivationFishingPlayer>();
        var random = Main.rand;
        uint originalTick = Main.GameUpdateCount;
        const uint startTick = uint.MaxValue - 30;
        var clock = typeof(Main).GetField("_gameUpdateCount", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        Vector2 home = angler.Center;
        int block = ModContent.ItemType<SpiritVeinBiomeBlock>();
        var ledger = ModContent.GetInstance<SectLedger>();
        string crateName = Lang.GetItemNameValue(crateType), veinName = ModContent.GetInstance<TBiome>().DisplayName.Value;
        string localFishing = ledger.GetLocalization(Main.notTheBeesWorld
            ? "Guidance.TalismanLocalHoneyFishing" : "Guidance.TalismanLocalFishing").Format(crateName, veinName);
        string findFishing = ledger.GetLocalization(Main.notTheBeesWorld
            ? "Guidance.TalismanHoneyFishingSource" : "Guidance.TalismanFishingSource").Format(crateName, veinName);

        void UpdateAt(uint offset)
        {
            clock.SetValue(null, unchecked(startTick + offset));
            biomes.UpdateBiomes(angler);
        }

        int OrdinaryCrateCatch()
        {
            int item = ItemID.WoodenCrate, npc = 0;
            AdvancedPopupRequest sonar = default;
            Vector2 position = default;
            PlayerLoader.CatchFish(angler, new FishingAttempt { crate = true, rare = true },
                ref item, ref npc, ref sonar, ref position);
            return item;
        }

        try
        {
            scans.ResetScan();
            UpdateAt(0);
            AuditPlacedItemRecovery(check, angler, x, y, block);
            string noLocalCrate = Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate");
            UpdateAt(1);
            check(angler.InModBiome<TBiome>() && fishing.GetLocalCrateGuidance() != noLocalCrate,
                "native stationary pond does not rescan prematurely when its deadline crosses clock rollover");
            UpdateAt(59);
            check(angler.Center == home && angler.InModBiome<TBiome>() && fishing.GetLocalCrateGuidance() != noLocalCrate,
                "native stationary starter pond keeps its cached crate eligibility through tick 59 across clock rollover");
            UpdateAt(60);
            Main.rand = new Terraria.Utilities.UnifiedRandom(464);
            check(!angler.InModBiome<TBiome>() && fishing.GetLocalCrateGuidance() == noLocalCrate
                && Enumerable.Range(0, 16).All(_ => OrdinaryCrateCatch() == ItemID.WoodenCrate),
                "native starter pond loses its local crate guidance and replacement roll after a recovered block is removed");
            string afterRemoval = SectLedger.GetPreparation(angler);
            check(afterRemoval.Contains(findFishing) && !afterRemoval.Contains(localFishing),
                "native novice ledger returns to habitat guidance when the constructed pond falls below its threshold");

            Item recovered = angler.inventory.Single(item => item.type == block && item.stack == 1);
            check(WorldGen.PlaceTile(x, y, recovered.createTile, mute: true)
                && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == tileType,
                "native starter pond rebuilds with the exact recovered block");
            recovered.TurnToAir();
            UpdateAt(119);
            check(angler.Center == home && !angler.InModBiome<TBiome>() && fishing.GetLocalCrateGuidance() == noLocalCrate
                && OrdinaryCrateCatch() == ItemID.WoodenCrate,
                "native stationary starter pond keeps the ineligible cache through tick 59 after rebuilding");
            UpdateAt(120);
            Main.rand = new Terraria.Utilities.UnifiedRandom(464);
            check(angler.InModBiome<TBiome>() && fishing.GetLocalCrateGuidance().Contains(Lang.GetItemNameValue(crateType))
                && Enumerable.Range(0, 16).Any(_ => OrdinaryCrateCatch() == crateType),
                "native rebuilt starter habitat restores both guidance and the actual mod crate replacement");
            string afterRebuild = SectLedger.GetPreparation(angler);
            check(afterRebuild.Contains(localFishing) && !afterRebuild.Contains(findFishing)
                && !localFishing.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                "native novice ledger points to a local pond once the rebuilt habitat qualifies again");
        }
        finally
        {
            clock.SetValue(null, originalTick);
            scans.ResetScan();
            Main.rand = random;
        }
    }

    private static void BuildStarterFishingHabitat<TBiome>(
        Action<bool, string> check, Player angler, int x, int y, int tileType, int requiredTiles) where TBiome : ModBiome
    {
        Main.netMode = NetmodeID.SinglePlayer;
        int blockType = ModContent.ItemType<SpiritVeinBiomeBlock>();
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == blockType);
        angler.inventory[0] = new Item(ItemID.StoneBlock, recipe.createItem.stack);
        angler.inventory[1] = new Item(ItemID.FallenStar);
        Main.mouseItem = new Item();
        Main.showItemText = false;
        for (int dx = 10; dx < 12; dx++)
        {
            var support = Main.tile[x + dx, y + 4];
            support.HasTile = true;
            support.TileType = TileID.Stone;
        }
        WorldGen.PlaceObject(x + 10, y + 3, TileID.WorkBenches);
        angler.AdjTiles();
        Recipe.FindRecipes();
        check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
            "native starter habitat recipe is available in the initial world stage with exact materials");
        Main.CraftItem(recipe);
        check(angler.inventory[0].IsAir && angler.inventory[1].IsAir && Main.mouseItem.type == blockType
            && Main.mouseItem.stack == requiredTiles && Main.mouseItem.createTile == tileType,
            "native starter habitat recipe spends the stone and star and yields one full activation batch");
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(angler.inventory, ItemSlot.Context.InventoryItem, 0);
        Item crafted = angler.inventory[0];
        check(Main.mouseItem.IsAir && crafted.type == blockType && crafted.stack == requiredTiles,
            "native starter habitat batch moves into the angler's inventory");
        WorldGen.KillTile(x + 10, y + 3, noItem: true);
        for (int dx = 0; dx < 12; dx++) Main.tile[x + dx, y + 4].ClearEverything();
        angler.AdjTiles();

        for (int dx = 0; dx < 10; dx++)
        {
            var ground = Main.tile[x + dx, y + 4];
            ground.HasTile = true;
            ground.TileType = TileID.Stone;
        }
        for (int index = requiredTiles - 1; index >= 0; index--)
        {
            int tx = x + index % 10, ty = y + index / 10;
            if (index == 0)
            {
                Main.netMode = NetmodeID.Server;
                angler.GetModPlayer<ServerBiomePlayer>().ResetScan();
                LoaderManager.Get<BiomeLoader>().UpdateBiomes(angler);
                check(!angler.InModBiome<TBiome>() && crafted.stack == 1,
                    "native starter fishing habitat stays inactive one crafted block below its threshold");
                Main.netMode = NetmodeID.SinglePlayer;
            }
            check(WorldGen.PlaceTile(tx, ty, crafted.createTile, mute: true)
                && Main.tile[tx, ty].HasTile && Main.tile[tx, ty].TileType == tileType,
                "native starter habitat places the crafted tile at the pond bank");
            // WorldGen places terrain only, so account for the item spent by each placement.
            crafted.stack--;
        }
        check(crafted.stack == 0, "the full crafted habitat batch was spent on the pond bank");
        crafted.TurnToAir();
    }

    private static void CatchStarterFishingBait(Action<bool, string> check, Player angler)
    {
        int slot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        NPC previousNpc = Main.npc[slot];
        Item[] previousItems = (Item[])Main.item.Clone();
        int[] previousReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int CountBait() => angler.inventory.Where(item => item.type == ItemID.Worm).Sum(item => item.stack);
        Item net = angler.inventory.Take(58).FirstOrDefault(item => item.type == ItemID.BugNet && !item.IsAir)
            ?? BuyStarterBugNet(check, angler, slot);
        try
        {
            for (int i = 0; i < Main.item.Length; i++)
                Main.item[i] = new Item { whoAmI = i };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);

            for (int i = 0; i < 8; i++)
            {
                var worm = new NPC { whoAmI = slot };
                worm.SetDefaults(NPCID.Worm);
                worm.active = true;
                worm.Center = angler.Center;
                Main.npc[slot] = worm;
                if (i == 0)
                {
                    Rectangle miss = worm.Hitbox;
                    miss.Offset(64, 0);
                    check(!NPC.CheckCatchNPC(worm, miss, net, angler) && worm.active
                        && CountBait() == 0 && !Main.item.Any(item => item.active),
                        "native bug net miss leaves the worm active and produces no bait");
                }

                bool caught = NPC.CheckCatchNPC(worm, worm.Hitbox, net, angler);
                foreach (Item drop in Main.item.Where(item => item.active && item.type == ItemID.Worm))
                {
                    if (angler.GetItem(angler.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir)
                        drop.TurnToAir();
                }
                check(caught && !worm.active && CountBait() == i + 1,
                    $"native bug net capture supplies exactly one real worm as starter bait ({i + 1})");
            }
        }
        finally
        {
            Main.npc[slot] = previousNpc;
            previousItems.CopyTo(Main.item, 0);
            previousReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
        }
    }

    private static Item BuyStarterBugNet(Action<bool, string> check, Player angler, int npcSlot)
    {
        NPC previousNpc = Main.npc[npcSlot];
        int previousShop = Main.npcShop, previousOldShop = Main.oldNPCShop, previousSplit = Main.stackSplit;
        int previousTalk = angler.talkNPC;
        bool previousLeft = Main.mouseLeft, previousRelease = Main.mouseLeftRelease;
        var previousShopping = angler.currentShoppingSettings;
        var previousShops = Main.instance.shop;
        var previousSellback = Main.shopSellbackHelper;
        Item previousMouse = Main.mouseItem;
        Item previousCoins = angler.inventory[50];
        try
        {
            var merchant = new NPC { whoAmI = npcSlot };
            merchant.SetDefaults(NPCID.Merchant);
            merchant.active = true;
            merchant.Center = angler.Center;
            Main.npc[npcSlot] = merchant;
            angler.SetTalkNPC(npcSlot, false);
            angler.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1 };
            Main.instance.shop = new Chest[100];
            Main.shopSellbackHelper = new ItemShopSellbackHelper();
            Main.SetNPCShopIndex(1);
            var shop = NPCShopDatabase.AllShops.OfType<NPCShop>().Single(entry => entry.NpcType == NPCID.Merchant);
            var rows = new List<Item>();
            shop.FillShop(rows, merchant);
            var chest = new Chest();
            rows.CopyTo(chest.item, 0);
            NPCLoader.ModifyActiveShop(merchant, "Shop", chest.item);
            Main.instance.shop[1] = chest;
            int index = Array.FindIndex(chest.item, item => item?.type == ItemID.BugNet);
            check(index >= 0, "native vanilla Merchant shop offers the starter bug net");
            angler.GetItemExpectedPrice(chest.item[index], out _, out long price);
            check(price == 25 * 100, "native Merchant starter bug net costs 25 silver at neutral prices");

            void Purchase()
            {
                Main.mouseItem = new Item();
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Main.stackSplit = 0;
                ItemSlot.LeftClick(chest.item, ItemSlot.Context.ShopItem, index);
            }

            angler.inventory[50] = new Item(ItemID.CopperCoin, (int)price - 1);
            Purchase();
            check(Main.mouseItem.IsAir && angler.inventory[50].stack == price - 1,
                "native Merchant refuses a starter wallet one copper short");
            angler.inventory[50] = new Item(ItemID.SilverCoin, (int)price / 100);
            Purchase();
            check(Main.mouseItem.type == ItemID.BugNet && Main.mouseItem.stack == 1 && angler.inventory[50].IsAir,
                "native Merchant delivers one bug net and deducts the exact price");
            check(angler.GetItem(angler.whoAmI, Main.mouseItem, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native inventory accepts the purchased bug net without replacing occupied slots");
            return angler.inventory.Take(58).Single(item => item.type == ItemID.BugNet && !item.IsAir);
        }
        finally
        {
            angler.inventory[50] = previousCoins;
            angler.currentShoppingSettings = previousShopping;
            angler.SetTalkNPC(previousTalk, false);
            Main.npc[npcSlot] = previousNpc;
            Main.instance.shop = previousShops;
            Main.shopSellbackHelper = previousSellback;
            Main.SetNPCShopIndex(previousShop);
            Main.oldNPCShop = previousOldShop;
            Main.stackSplit = previousSplit;
            Main.mouseItem = previousMouse;
            Main.mouseLeft = previousLeft;
            Main.mouseLeftRelease = previousRelease;
        }
    }

    private static int CraftStarterFishingPole(Action<bool, string> check, Player angler, int x, int y, HashSet<Point> harvestedSites)
    {
        int pole = ItemID.WoodFishingPole;
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == pole);
        var wood = recipe.requiredItem.Single();
        var benchRecipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled
            && candidate.createItem.type == ItemID.WorkBench);
        int benchWood = benchRecipe.requiredItem.Single(item => item.type == ItemID.Wood).stack;
        int CountWood() => angler.inventory.Take(58).Where(item => item.type == ItemID.Wood).Sum(item => item.stack);
        check(CountWood() == 0 && angler.inventory.Take(58).All(item => item.type != ItemID.WorkBench),
            "native starter angler begins without wood or a workbench");
        int gathered = AuditHarvestVanillaWood(check, angler, benchWood + wood.stack, harvestedSites);
        CraftProgressionAuditItem(check, angler, ItemID.WorkBench);
        check(CountWood() == gathered - benchWood,
            "native starter workbench consumes its registered wood cost");
        Main.mouseItem = new Item();
        Main.showItemText = false;
        angler.AdjTiles();
        Recipe.FindRecipes();
        check(!angler.adjTile[TileID.WorkBenches] && !Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
            "native wooden fishing pole recipe needs a nearby Work Bench even with exact wood");
        for (int dx = 0; dx < 2; dx++)
        {
            var ground = Main.tile[x + dx, y + 1];
            ground.HasTile = true;
            ground.TileType = TileID.Stone;
        }
        AuditPlaceCarriedWorkbench(check, angler, x, y);
        int rodSlot = CraftProgressionAuditItem(check, angler, pole);
        check(angler.inventory[rodSlot].type == pole && CountWood() == gathered - benchWood - wood.stack,
            "native starter pole consumes its exact wood and enters the fishing hotbar");
        AuditRecoverCarriedWorkbench(check, angler, x, y);
        for (int dx = 0; dx < 2; dx++) Main.tile[x + dx, y + 1].ClearEverything();
        angler.AdjTiles();
        return rodSlot;
    }

    private static void AuditFishedTalisman(Action<bool, string> check, Player learner, Item[] rewards, int x, int y,
        HashSet<Point> harvestedSites)
    {
        bool oldLeft = Main.mouseLeft, oldRelease = Main.mouseLeftRelease;
        var oldCenter = learner.Center;
        learner.Center = new Vector2((x + 3) * 16, y * 16);
        try
        {
            int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
            int talisman = ModContent.ItemType<QiDrawingTalisman>();
            int Count(int type) => learner.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
            check(Count(stone) == 0 && Count(gel) == 0 && Count(ItemID.WorkBench) == 1
                && Count(ItemID.WoodFishingPole) == 1,
                $"native starter angler brings the original crafted rod and bench and has no talisman materials before pickup; "
                + $"stone={Count(stone)}, gel={Count(gel)}, bench={Count(ItemID.WorkBench)}, pole={Count(ItemID.WoodFishingPole)}");
            foreach (Item reward in rewards)
                check(learner.GetItem(learner.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native fresh inventory accepts an actual landed crate reward");
            int stones = Count(stone), gels = Count(gel);
            var state = learner.GetModPlayer<XianXiaPlayer>();
            check(state.cultivationStage == CultivationStage.None && stones >= QiDrawingTalisman.SpiritStoneCost
                && gels >= QiDrawingTalisman.SpiritGelCost, "native one landed vein crate supplies all materials for a fresh character's talisman");

            var ledger = ModContent.GetInstance<SectLedger>();
            string bench = Lang.GetItemNameValue(ItemID.WorkBench), name = Lang.GetItemNameValue(talisman);
            learner.AdjTiles();
            check(!learner.adjTile[TileID.WorkBenches] && SectLedger.GetPreparation(learner)
                .Contains(ledger.GetLocalization("Guidance.TalismanPlaceWorkbench").Format(bench, name)),
                "native ledger directs the crate-funded angler to place the workbench already in the inventory");
            for (int dx = 0; dx < 2; dx++)
            {
                var ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            AuditPlaceCarriedWorkbench(check, learner, x, y);
            check(learner.adjTile[TileID.WorkBenches] && SectLedger.GetPreparation(learner)
                .Contains(ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(bench, name)),
                "native placed workbench changes crate-funded talisman guidance to ready");
            int slot = CraftProgressionAuditItem(check, learner, talisman);
            check(Count(stone) == stones - QiDrawingTalisman.SpiritStoneCost && Count(gel) == gels - QiDrawingTalisman.SpiritGelCost,
                "native crafting spends only the registered quantities of the crate materials");
            learner.selectedItem = slot;
            learner.itemAnimation = learner.itemTime = 0;
            learner.controlUseItem = learner.releaseUseItem = true;
            learner.ItemCheck();
            check(state.cultivationStage == CultivationStage.QiAwakening && state.discoveredSpiritualEnergy
                && Count(talisman) == 0, "native fresh character uses and consumes the crate-funded talisman to awaken qi");
            AuditRecoverCarriedWorkbench(check, learner, x, y);

            string directory = Path.Combine(Main.SavePath, "XianXia", "FreshwaterAwakeningCharacter");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "FreshwaterAwakening-" + Guid.NewGuid().ToString("N") + ".plr");
            WriteCultivationPlayerFiles(learner, path);
            var saved = Player.LoadPlayer(path, false);
            check(saved?.Player != null && saved.customDataFail == null,
                "native freshwater angler reloads the player and mod data files after first awakening");
            Player reloaded = saved.Player;
            var reloadedState = reloaded.GetModPlayer<XianXiaPlayer>();
            check(reloadedState.CaptureSnapshot() == (state.CaptureSnapshot() with { Revision = 0, WardTimer = 0 })
                && reloadedState.maxSpiritualEnergy == state.maxSpiritualEnergy,
                "native reloaded freshwater angler keeps the awakened realm, awareness, and spiritual energy");
            int ReloadedCount(int type) => reloaded.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
            check(ReloadedCount(stone) == stones - QiDrawingTalisman.SpiritStoneCost
                && ReloadedCount(gel) == gels - QiDrawingTalisman.SpiritGelCost
                && ReloadedCount(ItemID.WorkBench) == 1 && ReloadedCount(ItemID.WoodFishingPole) == 1
                && ReloadedCount(talisman) == 0 && ReloadedCount(ModContent.ItemType<SpiritVeinFishingCrate>()) == 0,
                "native reloaded freshwater angler keeps original gear and exact loot remainders without restoring spent items");
            reloaded.whoAmI = learner.whoAmI;
            reloaded.active = true;
            reloaded.Center = learner.Center;
            Main.player[learner.whoAmI] = reloaded;
            try
            {
                var before = reloadedState.CaptureSnapshot();
                var spentTalisman = new Item(talisman);
                check(!CombinedHooks.CanUseItem(reloaded, spentTalisman)
                    && spentTalisman.ModItem.UseItem(reloaded) is false
                    && reloadedState.CaptureSnapshot() == before,
                    "native reloaded starter cannot resume or repeat the completed awakening");
                string next = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
                    CultivationStatusText.StageName(CultivationStage.QiCondensation),
                    Lang.GetItemNameValue(ModContent.ItemType<QiCondensingPill>()));
                string preparation = SectLedger.GetPreparation(reloaded);
                check(preparation.StartsWith(next, StringComparison.Ordinal)
                    && preparation.Contains(CultivationStatusText.BreakthroughSource(CultivationStage.QiCondensation),
                        StringComparison.Ordinal)
                    && !preparation.Contains(CultivationStatusText.BreakthroughSource(CultivationStage.QiAwakening),
                        StringComparison.Ordinal)
                    && reloadedState.CaptureSnapshot() == before,
                    "native reloaded freshwater ledger advances to condensation preparation without mutating the saved progress");
                AuditPlaceCarriedWorkbench(check, reloaded, x, y);
                int furnaceSlot = AuditCraftClayFurnace(check, reloaded, x, y, harvestedSites);
                check(reloaded.inventory[furnaceSlot].type == ModContent.ItemType<EarthClayFurnace>()
                    && reloaded.inventory[furnaceSlot].stack == 1 && reloadedState.CaptureSnapshot() == before,
                    "native reloaded angler crafts the condensation station using the original workbench without changing realm");
                AuditRecoverCarriedWorkbench(check, reloaded, x, y);
                AuditPlaceClayFurnace(check, reloaded, furnaceSlot, x, y);
                Recipe.FindRecipes();
                int pillType = ModContent.ItemType<QiCondensingPill>();
                string pillName = Lang.GetItemNameValue(pillType);
                string furnaceName = Lang.GetItemNameValue(ModContent.ItemType<EarthClayFurnace>());
                int root = ModContent.ItemType<GreenwoodRoot>();
                string atFurnace = SectLedger.GetPreparation(reloaded);
                string materials = $"{Lang.GetItemNameValue(root)} 0/{QiCondensingPill.GreenwoodRootCost}, "
                    + $"{Lang.GetItemNameValue(stone)} {Math.Min(ReloadedCount(stone), QiCondensingPill.SpiritStoneCost)}/{QiCondensingPill.SpiritStoneCost}";
                check(ReloadedCount(root) == 0 && atFurnace.Contains(ledger.GetLocalization("Guidance.NearbyAlchemyStation").Format(furnaceName, pillName))
                    && atFurnace.Contains(ledger.GetLocalization("Guidance.PillMaterials").Format(pillName, materials))
                    && !atFurnace.Contains(ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(furnaceName, pillName))
                    && Main.availableRecipe.Take(Main.numAvailableRecipes).All(index => Main.recipe[index].createItem.type != pillType)
                    && reloadedState.CaptureSnapshot() == before,
                    "native reloaded starter sees the nearby furnace and exact missing pill ingredients without a premature craft");

                var fishedIngredients = new Dictionary<int, TagCompound>();
                int baitBefore = ReloadedCount(ItemID.Worm);
                AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                    check, reloaded, GreenwoodHerbGardenBiome.RequiredTiles, fishedIngredients, honey: false,
                    starterFunding: (QiCondensingPill.GreenwoodRootCost, QiCondensingPill.SpiritStoneCost));
                check(baitBefore > 0 && ReloadedCount(ItemID.Worm) <= baitBefore && ReloadedCount(ItemID.WoodFishingPole) == 1,
                    "native Greenwood trip preserves the crafted pole without replenishing any consumed worms");
                foreach (int ingredient in new[] { root, stone })
                {
                    Item caught = ItemIO.Load(fishedIngredients[ingredient]);
                    check(reloaded.GetItem(reloaded.whoAmI, caught, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        $"native reloaded angler takes home the landed Greenwood Crate ingredient: {Lang.GetItemNameValue(ingredient)}");
                }
                int rootsBefore = ReloadedCount(root), stonesBefore = ReloadedCount(stone);
                reloaded.AdjTiles();
                check(SectLedger.GetPreparation(reloaded).Contains(
                        ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(furnaceName, pillName)),
                    "native returned angler sees the condensing pill ready at the original furnace");
                int pillSlot = CraftProgressionAuditItem(check, reloaded, pillType);
                check(ReloadedCount(root) == rootsBefore - QiCondensingPill.GreenwoodRootCost
                    && ReloadedCount(stone) == stonesBefore - QiCondensingPill.SpiritStoneCost,
                    "native first condensing pill consumes the registered quantities from actual crate ingredients");
                AuditUseEarlyFishedBreakthrough(check, reloaded, pillSlot, CultivationStage.QiCondensation);
                string condensationPath = Path.ChangeExtension(path, null) + "-Condensed.plr";
                WriteCultivationPlayerFiles(reloaded, condensationPath);
                var condensedFile = Player.LoadPlayer(condensationPath, false);
                check(condensedFile?.Player != null && condensedFile.customDataFail == null,
                    "native freshwater angler reloads the player and mod data files after condensation");
                Player condensed = condensedFile.Player;
                var condensedState = condensed.GetModPlayer<XianXiaPlayer>();
                var condensedProgress = reloadedState.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
                check(condensedState.CaptureSnapshot() == condensedProgress
                    && condensedState.maxSpiritualEnergy == reloadedState.maxSpiritualEnergy,
                    "native condensation save preserves completed realm, energy, and capacity");
                int CondensedCount(int type) => condensed.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
                check(new[] { root, stone, gel, ItemID.Worm, ItemID.WoodFishingPole, ItemID.WorkBench }
                    .All(type => CondensedCount(type) == ReloadedCount(type))
                    && CondensedCount(pillType) == 0 && CondensedCount(talisman) == 0
                    && CondensedCount(ModContent.ItemType<GreenwoodFishingCrate>()) == 0,
                    "native condensation save keeps exact remaining ingredients, bait and gear without restoring spent items");

                condensed.whoAmI = reloaded.whoAmI;
                condensed.active = true;
                Main.player[condensed.whoAmI] = condensed;
                int nextPill = ModContent.ItemType<FoundationPill>();
                string foundationTarget = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
                    CultivationStatusText.StageName(CultivationStage.Foundation), Lang.GetItemNameValue(nextPill));
                string foundationPreparation = SectLedger.GetPreparation(condensed);
                check(foundationPreparation.StartsWith(foundationTarget, StringComparison.Ordinal)
                    && foundationPreparation.Contains(CultivationStatusText.BreakthroughSource(CultivationStage.Foundation), StringComparison.Ordinal)
                    && !CombinedHooks.CanUseItem(condensed, new Item(pillType))
                    && condensedState.CaptureSnapshot() == condensedProgress,
                    "native reloaded condensation ledger advances to foundation and a duplicate condensing pill is ineligible");

                int benchX = x + 4;
                for (int dx = 0; dx < 2; dx++)
                {
                    Main.tile[benchX + dx, y].ClearEverything();
                    Main.tile[benchX + dx, y - 1].ClearEverything();
                    Main.tile[benchX + dx, y + 1].ResetToType(TileID.Stone);
                }
                condensed.Center = new Vector2((benchX + 2) * 16, y * 16);
                AuditPlaceCarriedWorkbench(check, condensed, benchX, y);
                int bottles = AuditCraftFishedAlchemyBottles(check, condensed, benchX + 4, y, harvestedSites);
                check(bottles == 2 && CondensedCount(ItemID.Bottle) == 2 && condensed.adjTile[TileID.WorkBenches]
                    && CondensedCount(root) == ReloadedCount(root) && CondensedCount(stone) == ReloadedCount(stone)
                    && condensedState.CaptureSnapshot() == condensedProgress,
                    "native reloaded condensation angler prepares two bottles for the alchemy cauldron without spending cultivation ingredients");
                if (CondensedCount(root) < AlchemyCauldron.GreenwoodRootCost || CondensedCount(stone) < AlchemyCauldron.SpiritStoneCost)
                {
                    var cauldronIngredients = new Dictionary<int, TagCompound>();
                    AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                        check, condensed, GreenwoodHerbGardenBiome.RequiredTiles, cauldronIngredients, honey: false,
                        starterFunding: (AlchemyCauldron.GreenwoodRootCost, AlchemyCauldron.SpiritStoneCost));
                    foreach (int ingredient in new[] { root, stone })
                        check(condensed.GetItem(condensed.whoAmI, ItemIO.Load(cauldronIngredients[ingredient]),
                            GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native condensed angler returns with fished cauldron ingredients");
                }
                int cauldronRoots = CondensedCount(root), cauldronStones = CondensedCount(stone);
                condensed.AdjTiles();
                int cauldronSlot = CraftProgressionAuditItem(check, condensed, ModContent.ItemType<AlchemyCauldron>());
                check(CondensedCount(root) == cauldronRoots - AlchemyCauldron.GreenwoodRootCost
                    && CondensedCount(stone) == cauldronStones - AlchemyCauldron.SpiritStoneCost
                    && CondensedCount(ItemID.Bottle) == 1,
                    "native condensed angler crafts the cauldron using the exact fished ingredients and one glass bottle");
                AuditRecoverCarriedWorkbench(check, condensed, benchX, y);
                for (int dx = 0; dx < 2; dx++)
                {
                    Main.tile[benchX + dx, y].ClearEverything();
                    Main.tile[benchX + dx, y - 1].ClearEverything();
                    Main.tile[benchX + dx, y + 1].ResetToType(TileID.Stone);
                }
                UseCraftedArenaPlaceable(condensed, cauldronSlot, benchX, y);
                condensed.AdjTiles();
                check(condensed.inventory[cauldronSlot].IsAir && condensed.adjTile[ModContent.TileType<AlchemyCauldronTile>()]
                    && CondensedCount(ItemID.WorkBench) == 1 && condensedState.CaptureSnapshot() == condensedProgress,
                    "native condensed angler places the crafted alchemy cauldron and carries the original workbench onward");

                void BringHome(Player recipient, Dictionary<int, TagCompound> haul)
                {
                    foreach (TagCompound reward in haul.Values)
                        check(recipient.GetItem(recipient.whoAmI, ItemIO.Load(reward),
                            GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native original angler picks up the fished progression ingredient");
                }
                if (CondensedCount(root) < FoundationPill.GreenwoodRootCost)
                {
                    var greenwood = new Dictionary<int, TagCompound>();
                    AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                        check, condensed, GreenwoodHerbGardenBiome.RequiredTiles, greenwood, honey: false,
                        starterFunding: (FoundationPill.GreenwoodRootCost, 0));
                    BringHome(condensed, greenwood);
                }
                var furnace = new Dictionary<int, TagCompound>();
                AuditFishingLiquid<SunkenFurnaceVeinBiome, FurnaceConstructedTile, FurnaceFishingCrate>(
                    check, condensed, SunkenFurnaceVeinBiome.RequiredTiles, furnace, honey: false,
                    starterFunding: (FoundationPill.FurnaceSlagCost, FoundationPill.SpiritStoneCost));
                BringHome(condensed, furnace);
                int slag = ModContent.ItemType<FurnaceSlagIron>();
                int pillRoots = CondensedCount(root), pillStones = CondensedCount(stone), pillSlag = CondensedCount(slag);
                condensed.AdjTiles();
                var regularPill = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                    && recipe.createItem.type == nextPill
                    && !recipe.HasIngredient(ModContent.ItemType<Content.Items.HandGenerated.LowGradeSpiritCore>()));
                Recipe.FindRecipes();
                check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(regularPill.RecipeIndex),
                    "native condensed angler sees the regular Foundation Pill recipe at the original alchemy cauldron");
                check(CondensedCount(ModContent.ItemType<Content.Items.HandGenerated.LowGradeSpiritCore>()) == 0,
                    "native condensed angler has no boss core for the alternative recipe");
                int foundationSlot = CraftProgressionAuditItem(check, condensed, nextPill);
                check(condensed.inventory[foundationSlot].type == nextPill && CondensedCount(nextPill) == 1
                    && CondensedCount(root) == pillRoots - FoundationPill.GreenwoodRootCost
                    && CondensedCount(stone) == pillStones - FoundationPill.SpiritStoneCost
                    && CondensedCount(slag) == pillSlag - FoundationPill.FurnaceSlagCost
                    && condensedState.CaptureSnapshot() == condensedProgress,
                    "native condensed angler crafts the Foundation Pill from exact fished materials without changing realm");
                const string cloud = "tribulation_cloud_avatar";
                bool previouslyDowned = DownedBossSystem.DownedBosses.Remove(cloud);
                try
                {
                    var pill = condensed.inventory[foundationSlot];
                    check(!CombinedHooks.CanUseItem(condensed, pill) && pill.ModItem.UseItem(condensed) is false
                        && pill.stack == 1 && condensedState.CaptureSnapshot() == condensedProgress,
                        "native newly crafted Foundation Pill remains intact until the cloud avatar victory");
                }
                finally
                {
                    if (previouslyDowned) DownedBossSystem.DownedBosses.Add(cloud);
                }

                const string wyrm = "spirit_vein_wyrm";
                var worldProgress = ModContent.GetInstance<DownedBossSystem>();
                var savedProgress = new TagCompound();
                worldProgress.SaveWorldData(savedProgress);
                var oldItems = Main.item.Where(item => item.active).ToHashSet();
                var oldNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
                int gardenBossType = ModContent.GetInstance<SummonGardenBrokenKey>().BossType;
                var cloudSummon = ModContent.GetInstance<SummonThunderCallingJade>();
                int furnaceBossType = ModContent.GetInstance<SummonOldFurnaceEmber>().BossType;
                var starSummon = ModContent.GetInstance<SummonStarAbyssMembrane>();
                var jiaoSummon = ModContent.GetInstance<SummonThunderCallingJadeThunderMarshJiao>();
                var swordSummon = ModContent.GetInstance<SummonSectTrialToken>();
                var guardianSummon = ModContent.GetInstance<SummonHeavenTabletRubbing>();
                var inspectorSummon = ModContent.GetInstance<SummonHeavenTabletRubbingBrokenHeavenInspector>();
                var immortalSummon = ModContent.GetInstance<SummonMoonboneRitualTalisman>();
                var coreSummon = ModContent.GetInstance<SummonMoonboneRitualTalismanOldHeavenDaoCore>();
                var priorBosses = Main.npc.Take(Main.maxNPCs).Select((npc, index) => (Npc: npc, Slot: index))
                    .Where(entry => entry.Npc.active
                        && (entry.Npc.type == gardenBossType || entry.Npc.type == cloudSummon.BossType
                            || entry.Npc.type == furnaceBossType || entry.Npc.type == starSummon.BossType
                            || entry.Npc.type == jiaoSummon.BossType || entry.Npc.type == swordSummon.BossType
                            || entry.Npc.type == guardianSummon.BossType || entry.Npc.type == inspectorSummon.BossType
                            || entry.Npc.type == immortalSummon.BossType || entry.Npc.type == coreSummon.BossType)).ToArray();
                var oldProjectiles = Main.projectile.Where(projectile => projectile.active).ToHashSet();
                var killCounts = (int[])NPC.killCount.Clone();
                var combatText = Main.combatText;
                var oldWorldTime = (Main.hardMode, Main.dayTime, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
                try
                {
                    Main.combatText = combatText.Select(_ => new CombatText { active = true }).ToArray();
                    var incense = ModContent.GetInstance<SpiritVeinIncense>();
                    var incenseRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                        && recipe.createItem.type == incense.Type);
                    int incenseGel = incenseRecipe.requiredItem.Single(item => item.type == gel).stack;
                    int incenseStones = incenseRecipe.requiredItem.Single(item => item.type == stone).stack;
                    AuditCollectIncenseGel(check, condensed, Math.Max(0, incenseGel - CondensedCount(gel)), oldItems);
                    int gelBeforeIncense = CondensedCount(gel), stonesBeforeIncense = CondensedCount(stone);
                    int incenseBenchX = benchX + 3;
                    for (int dx = 0; dx < 2; dx++)
                    {
                        Main.tile[incenseBenchX + dx, y].ClearEverything();
                        Main.tile[incenseBenchX + dx, y + 1].ResetToType(TileID.Stone);
                    }
                    condensed.Center = new Vector2((incenseBenchX + 2) * 16, y * 16);
                    AuditPlaceCarriedWorkbench(check, condensed, incenseBenchX, y);
                    int incenseSlot = CraftProgressionAuditItem(check, condensed, incense.Type);
                    check(CondensedCount(gel) == gelBeforeIncense - incenseGel
                        && CondensedCount(stone) == stonesBeforeIncense - incenseStones,
                        "native condensed angler spends remaining fished stones and gathered gel on wyrm incense");
                    AuditRecoverCarriedWorkbench(check, condensed, incenseBenchX, y);
                    DownedBossSystem.DownedBosses.Remove(wyrm);
                    AuditUseEarlyFishedSummon(check, condensed, incenseSlot, incense, wyrm);
                    check(CondensedCount(nextPill) == 1 && condensedState.cultivationStage == CultivationStage.QiCondensation
                        && DownedBossSystem.DownedBosses.Contains(wyrm) && CondensedCount(ItemID.WorkBench) == 1,
                        "native original angler earns the wyrm victory while carrying the unused Foundation Pill and original workbench");

                    if (CondensedCount(root) < GardenAuditRootCost || CondensedCount(stone) < GardenAuditStoneCost)
                    {
                        var gardenIngredients = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                            check, condensed, GreenwoodHerbGardenBiome.RequiredTiles, gardenIngredients, honey: false,
                            starterFunding: (GardenAuditRootCost, GardenAuditStoneCost));
                        BringHome(condensed, gardenIngredients);
                    }
                    int gardenRoots = CondensedCount(root), gardenStones = CondensedCount(stone);
                    const int gardenWidth = 12;
                    int gardenTile = ModContent.TileType<GreenwoodConstructedTile>();
                    for (int index = 0; index < GreenwoodHerbGardenBiome.RequiredTiles; index++)
                        Main.tile[x + index % gardenWidth, y + 2 + index / gardenWidth].ResetToType((ushort)gardenTile);
                    var gardenScan = condensed.GetModPlayer<ServerBiomePlayer>();
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        gardenScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(condensed);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(condensed.InModBiome<GreenwoodHerbGardenBiome>() && DownedBossSystem.DownedBosses.Contains(wyrm),
                        "native original angler arrives at the constructed garden with the earned wyrm prerequisite");
                    AuditPlaceCarriedWorkbench(check, condensed, incenseBenchX, y);
                    CraftProgressionAuditItem(check, condensed, ModContent.ItemType<GardenBrokenKey>());
                    var gardenSummon = ModContent.GetInstance<SummonGardenBrokenKey>();
                    int gardenSlot = CraftProgressionAuditItem(check, condensed, gardenSummon.Type);
                    check(CondensedCount(root) == gardenRoots - GardenAuditRootCost
                        && CondensedCount(stone) == gardenStones - GardenAuditStoneCost,
                        "native condensed angler spends exact fished roots and stones to craft the garden summon");
                    AuditRecoverCarriedWorkbench(check, condensed, incenseBenchX, y);
                    const string garden = "garden_warden";
                    foreach (var (npc, index) in priorBosses)
                        Main.npc[index] = new NPC { whoAmI = index };
                    DownedBossSystem.DownedBosses.Remove(garden);
                    AuditUseEarlyFishedSummon(check, condensed, gardenSlot, gardenSummon, garden);
                    check(DownedBossSystem.DownedBosses.Contains(wyrm) && DownedBossSystem.DownedBosses.Contains(garden)
                        && CondensedCount(nextPill) == 1 && CondensedCount(ItemID.WorkBench) == 1
                        && condensedState.cultivationStage == CultivationStage.QiCondensation,
                        "native original angler earns both early boss records while retaining the Foundation Pill");

                    if (CondensedCount(stone) < CloudAuditStoneCost)
                    {
                        var cloudIngredients = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                            check, condensed, GreenwoodHerbGardenBiome.RequiredTiles, cloudIngredients, honey: false,
                            starterFunding: (0, CloudAuditStoneCost));
                        BringHome(condensed, cloudIngredients);
                    }
                    const int cloudCost = 8, cloudGelCost = 3;
                    var existingCloudInputs = Main.item.Where(item => item.active).ToHashSet();
                    AuditCollectIncenseGel(check, condensed, Math.Max(0, cloudGelCost - CondensedCount(gel)), existingCloudInputs);
                    int cloudStones = CondensedCount(stone), cloudGel = CondensedCount(gel);
                    check(CondensedCount(ItemID.Cloud) == 0, "native original angler starts the cloud summon without cloud blocks");
                    AuditMineVanillaMaterial(check, condensed, x + 6, y, TileID.Cloud, ItemID.Cloud, cloudCost, harvestedSites);
                    AuditPlaceCarriedWorkbench(check, condensed, incenseBenchX, y);
                    CraftProgressionAuditItem(check, condensed, ModContent.ItemType<ThunderCallingJade>());
                    int cloudSlot = CraftProgressionAuditItem(check, condensed, cloudSummon.Type);
                    check(CondensedCount(stone) == cloudStones - CloudAuditStoneCost
                        && CondensedCount(gel) == cloudGel - cloudGelCost && CondensedCount(ItemID.Cloud) == 0,
                        "native original angler crafts the cloud summon from exact earned stones, gel and cloud blocks");
                    AuditRecoverCarriedWorkbench(check, condensed, incenseBenchX, y);
                    int thunderTile = ModContent.TileType<ThunderConstructedTile>();
                    for (int index = 0; index < ThunderMarshCloudsBiome.RequiredTiles; index++)
                        Main.tile[x + index % gardenWidth, y + 2 + index / gardenWidth].ResetToType((ushort)thunderTile);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        gardenScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(condensed);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(condensed.InModBiome<ThunderMarshCloudsBiome>() && DownedBossSystem.DownedBosses.Contains(garden),
                        "native original angler enters the thunder biome using the earned garden victory");
                    DownedBossSystem.DownedBosses.Remove(cloud);
                    AuditUseEarlyFishedSummon(check, condensed, cloudSlot, cloudSummon, cloud);
                    AuditUseEarlyFishedBreakthrough(check, condensed, foundationSlot, CultivationStage.Foundation);
                    AuditFullMinorTrial(check, condensedState, CultivationStage.Foundation);
                    check(condensedState.cultivationStage == CultivationStage.Foundation && !condensedState.CanRetryTribulation()
                        && CondensedCount(nextPill) == 0 && CondensedCount(ItemID.WorkBench) == 1,
                        "native original angler completes Foundation with the fished pill and retains the original workbench");

                    string foundationPath = Path.ChangeExtension(path, null) + "-Foundation.plr";
                    WriteCultivationPlayerFiles(condensed, foundationPath);
                    var foundationFile = Player.LoadPlayer(foundationPath, false);
                    check(foundationFile?.Player != null && foundationFile.customDataFail == null,
                        "native original angler loads its completed Foundation player and mod data");
                    Player founded = foundationFile.Player;
                    var foundedState = founded.GetModPlayer<XianXiaPlayer>();
                    var completed = condensedState.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
                    check(foundedState.CaptureSnapshot() == completed
                        && foundedState.maxSpiritualEnergy == condensedState.maxSpiritualEnergy
                        && (completed.ClearedStages & (1 << (int)CultivationStage.Foundation)) != 0
                        && foundedState.TribulationSession == 0 && !foundedState.CanRetryTribulation(),
                        "native original angler retains completed Foundation, its reward, and no active trial after reload");
                    int FoundedCount(int type) => founded.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
                    check(new[] { root, stone, gel, slag, ItemID.Bottle, ItemID.WorkBench, ItemID.WoodFishingPole, ItemID.Worm }
                        .All(type => FoundedCount(type) == CondensedCount(type))
                        && new[] { nextPill, incense.Type, gardenSummon.Type, cloudSummon.Type }.All(type => FoundedCount(type) == 0),
                        "native Foundation save preserves earned gear and inventory without restoring any consumed breakthrough or summon item");

                    var earnedWorld = new TagCompound();
                    worldProgress.SaveWorldData(earnedWorld);
                    string worldDataPath = Path.ChangeExtension(foundationPath, ".progress.dat");
                    TagIO.ToFile(earnedWorld, worldDataPath);
                    var earnedBosses = DownedBossSystem.DownedBosses.ToHashSet();
                    int earnedReputation = DownedBossSystem.SectReputation;
                    worldProgress.ClearWorld();
                    worldProgress.LoadWorldData(TagIO.FromFile(worldDataPath));
                    check(new[] { wyrm, garden, cloud }.All(DownedBossSystem.DownedBosses.Contains)
                        && DownedBossSystem.DownedBosses.SetEquals(earnedBosses)
                        && DownedBossSystem.SectReputation == earnedReputation,
                        "native world progression data restores the original angler's three earned boss flags and reputation");
                    founded.whoAmI = condensed.whoAmI;
                    founded.active = true;
                    Main.player[founded.whoAmI] = founded;
                    string goldenTarget = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
                        CultivationStatusText.StageName(CultivationStage.GoldenCore),
                        Lang.GetItemNameValue(ModContent.ItemType<StarEclipseCrystal>()));
                    check(SectLedger.GetPreparation(founded).StartsWith(goldenTarget, StringComparison.Ordinal)
                        && !CombinedHooks.CanUseItem(founded, new Item(nextPill))
                        && foundedState.CaptureSnapshot() == completed,
                        "native reloaded Foundation angler sees Golden Core preparation and cannot repeat the spent breakthrough");
                    founded.Center = condensed.Center;
                    if (FoundedCount(slag) < FurnaceAuditSlagCost || FoundedCount(stone) < FurnaceAuditStoneCost)
                    {
                        var furnaceSummonInputs = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<SunkenFurnaceVeinBiome, FurnaceConstructedTile, FurnaceFishingCrate>(
                            check, founded, SunkenFurnaceVeinBiome.RequiredTiles, furnaceSummonInputs, honey: false,
                            starterFunding: (FurnaceAuditSlagCost, FurnaceAuditStoneCost));
                        BringHome(founded, furnaceSummonInputs);
                    }
                    const string furnaceGolem = "black_furnace_iron_golem";
                    AuditFishedFurnaceVictory(check, founded, furnaceGolem);
                    check(DownedBossSystem.DownedBosses.Contains(furnaceGolem) && FoundedCount(ItemID.WorkBench) == 1
                        && foundedState.CaptureSnapshot() == completed,
                        "native original Foundation angler earns the furnace victory and carries the original workbench toward Star Abyss");

                    Main.hardMode = true;
                    const int summonStoneCost = 22;
                    var starInputs = new Dictionary<int, TagCompound>();
                    AuditFishingLiquid<StarAbyssRiftBiome, StarAbyssConstructedTile, StarAbyssFishingCrate>(
                        check, founded, StarAbyssRiftBiome.RequiredTiles, starInputs, honey: false,
                        starterFunding: (1, summonStoneCost));
                    BringHome(founded, starInputs);
                    int membrane = ModContent.ItemType<StarAbyssMembrane>();
                    int membranes = FoundedCount(membrane), starStones = FoundedCount(stone);
                    Point? altar = null;
                    for (int row = (int)Main.worldSurface; row < Main.maxTilesY - 10 && altar == null; row++)
                    for (int column = 10; column < Main.maxTilesX - 10 && altar == null; column++)
                        if (Main.tile[column, row].HasTile && Main.tile[column, row].TileType == TileID.DemonAltar)
                            altar = new Point(column, row);
                    check(altar.HasValue, "native original Foundation angler can find an altar in the loaded world");
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    check(founded.adjTile[TileID.DemonAltar], "native world altar supplies adjacency for the fished Star Abyss summon");
                    int starSlot = CraftProgressionAuditItem(check, founded, starSummon.Type);
                    check(FoundedCount(membrane) == membranes - 1 && FoundedCount(stone) == starStones - summonStoneCost,
                        "native altar crafting spends one fished membrane and twenty-two earned spirit stones");

                    for (int index = 0; index < StarAbyssRiftBiome.RequiredTiles; index++)
                        Main.tile[x + index % 14, y + 2 + index / 14].ResetToType((ushort)ModContent.TileType<StarAbyssConstructedTile>());
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    var starScan = founded.GetModPlayer<ServerBiomePlayer>();
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    Main.dayTime = false;
                    const string starBoss = "abyssal_star_womb";
                    DownedBossSystem.DownedBosses.Remove(starBoss);
                    int crystal = ModContent.ItemType<StarEclipseCrystal>();
                    check(FoundedCount(crystal) == 0, "native original angler reaches the Star Abyss fight without a crystal");
                    var beforeStarLoot = Main.item.Where(item => item.active).ToHashSet();
                    AuditUseEarlyFishedSummon(check, founded, starSlot, starSummon, starBoss,
                        boss => AuditDefeatForProgressionLoot(check, founded, boss, beforeStarLoot,
                            ModContent.ItemType<Content.Items.TreasureBags.AbyssalStarWombBag>(), crystal));
                    check(DownedBossSystem.DownedBosses.Contains(starBoss) && foundedState.CaptureSnapshot() == completed,
                        "native original Foundation angler earns the Star Abyss victory using its fished altar summon");
                    Item[] crystalDrops = Main.item.Where(item => item.active && item.type == crystal
                        && !beforeStarLoot.Contains(item)).ToArray();
                    int rewardCrystals = crystalDrops.Sum(item => item.stack);
                    check(rewardCrystals > 0, "native original angler's Star Abyss victory releases its registered crystal reward");
                    foreach (Item drop in crystalDrops)
                    {
                        check(founded.GetItem(founded.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native boss crystal reward enters the original angler's inventory");
                        drop.TurnToAir();
                    }
                    int crystalSlot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == crystal && !item.IsAir);
                    check(crystalSlot >= 0 && FoundedCount(crystal) == rewardCrystals
                        && CombinedHooks.CanUseItem(founded, founded.inventory[crystalSlot]),
                        "native earned crystal can start Golden Core after the saved Foundation trial and Star Abyss victory");
                    founded.selectedItem = crystalSlot;
                    founded.itemAnimation = founded.itemTime = 0;
                    founded.controlUseItem = founded.releaseUseItem = true;
                    founded.ItemCheck();
                    founded.controlUseItem = false;
                    check(FoundedCount(crystal) == rewardCrystals - 1
                        && foundedState.cultivationStage == CultivationStage.GoldenCore,
                        "native original angler consumes exactly one earned crystal to enter Golden Core");
                    AuditFullMinorTrial(check, foundedState, CultivationStage.GoldenCore);
                    var golden = foundedState.CaptureSnapshot();
                    check(golden.Comprehension == completed.Comprehension + 1
                        && (golden.ClearedStages & completed.ClearedStages) == completed.ClearedStages
                        && !foundedState.CanRetryTribulation() && FoundedCount(ItemID.WorkBench) == 1,
                        "native original angler completes Golden Core while retaining the Foundation reward and original workbench");

                    int jiaoStoneCost = Main.recipe.Take(Recipe.numRecipes)
                        .Single(recipe => !recipe.Disabled && recipe.createItem.type == jiaoSummon.Type)
                        .requiredItem.Single(item => item.type == stone).stack + 3;
                    if (FoundedCount(stone) < jiaoStoneCost)
                    {
                        var jiaoInputs = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                            check, founded, GreenwoodHerbGardenBiome.RequiredTiles, jiaoInputs, honey: false,
                            starterFunding: (0, jiaoStoneCost));
                        BringHome(founded, jiaoInputs);
                    }
                    AuditCollectIncenseGel(check, founded, Math.Max(0, cloudGelCost - FoundedCount(gel)),
                        Main.item.Where(item => item.active).ToHashSet());
                    int jiaoStones = FoundedCount(stone), jiaoGel = FoundedCount(gel);
                    AuditMineVanillaMaterial(check, founded, x + 6, y, TileID.Cloud, ItemID.Cloud, cloudCost, harvestedSites);
                    founded.Center = new Vector2((incenseBenchX + 2) * 16, y * 16);
                    AuditPlaceCarriedWorkbench(check, founded, incenseBenchX, y);
                    CraftProgressionAuditItem(check, founded, ModContent.ItemType<ThunderCallingJade>());
                    AuditRecoverCarriedWorkbench(check, founded, incenseBenchX, y);
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    int jiaoSlot = CraftProgressionAuditItem(check, founded, jiaoSummon.Type);
                    check(founded.adjTile[TileID.DemonAltar] && FoundedCount(stone) == jiaoStones - jiaoStoneCost
                        && FoundedCount(gel) == jiaoGel - cloudGelCost && FoundedCount(ItemID.Cloud) == 0,
                        "native original Golden Core angler crafts the jiao summon at the world altar with exact earned inputs");
                    for (int index = 0; index < ThunderMarshCloudsBiome.RequiredTiles; index++)
                        Main.tile[x + index % gardenWidth, y + 2 + index / gardenWidth].ResetToType((ushort)thunderTile);
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(founded.InModBiome<ThunderMarshCloudsBiome>() && DownedBossSystem.DownedBosses.Contains(cloud),
                        "native original Golden Core angler reaches the thunder site with the earned cloud victory");
                    const string jiao = "thunder_marsh_jiao";
                    DownedBossSystem.DownedBosses.Remove(jiao);
                    AuditUseEarlyFishedSummon(check, founded, jiaoSlot, jiaoSummon, jiao);
                    check(foundedState.CaptureSnapshot() == golden && FoundedCount(ItemID.WorkBench) == 1,
                        "native original angler earns the thunder jiao prerequisite without losing the Golden Core trial reward");

                    NPC.downedPlantBoss = true;
                    var swordInputs = new Dictionary<int, TagCompound>();
                    AuditFishingLiquid<TenThousandSectsRuinsBiome, SectRuinConstructedTile, SectFishingCrate>(
                        check, founded, TenThousandSectsRuinsBiome.RequiredTiles, swordInputs, honey: false,
                        starterFunding: (1, SwordSoulAuditStoneCost));
                    BringHome(founded, swordInputs);
                    int token = ModContent.ItemType<SectTrialToken>();
                    int swordTokens = FoundedCount(token), swordStones = FoundedCount(stone);
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    int swordSlot = CraftProgressionAuditItem(check, founded, swordSummon.Type);
                    check(founded.adjTile[TileID.DemonAltar] && FoundedCount(token) == swordTokens - 1
                        && FoundedCount(stone) == swordStones - SwordSoulAuditStoneCost,
                        "native original Golden Core angler uses the world altar and exact fished inputs to craft the Sword Soul summon");
                    const int ruinsWidth = 18;
                    ushort ruinsTile = (ushort)ModContent.TileType<SectRuinConstructedTile>();
                    for (int index = 0; index < TenThousandSectsRuinsBiome.RequiredTiles; index++)
                        Main.tile[x + index % ruinsWidth, y + 2 + index / ruinsWidth].ResetToType(ruinsTile);
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(founded.InModBiome<TenThousandSectsRuinsBiome>() && DownedBossSystem.DownedBosses.Contains(jiao),
                        "native original Golden Core angler enters the sect ruins with the earned thunder jiao victory");
                    const string swordSoul = "formless_sword_soul";
                    DownedBossSystem.DownedBosses.Remove(swordSoul);
                    AuditUseEarlyFishedSummon(check, founded, swordSlot, swordSummon, swordSoul);
                    check(DownedBossSystem.DownedBosses.Contains(swordSoul) && FoundedCount(ItemID.WorkBench) == 1
                        && foundedState.CaptureSnapshot() == golden,
                        "native original Golden Core angler earns the Sword Soul prerequisite and preserves the saved route gear");

                    int scroll = ModContent.ItemType<Content.Items.Weapons.OldHeavenDaoScroll>();
                    const string archiveCommission = "archive_scroll_spirit_trial";
                    int archivistSlot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
                    check(archivistSlot >= 0, "native original angler has an available slot for the archive resident");
                    NPC priorResident = Main.npc[archivistSlot];
                    int priorTalk = founded.talkNPC;
                    try
                    {
                        var resident = new NPC { whoAmI = archivistSlot };
                        resident.SetDefaults(ModContent.NPCType<Content.NPCs.Town.ArchiveScrollSpirit>());
                        resident.active = true;
                        resident.Center = founded.Center;
                        Main.npc[archivistSlot] = resident;
                        founded.SetTalkNPC(archivistSlot);
                        var archivist = (Content.NPCs.Town.ArchiveScrollSpirit)resident.ModNPC;
                        DownedBossSystem.ClaimedCommissions.Remove(archiveCommission);
                        int reputation = DownedBossSystem.SectReputation, tokensBeforeClaim = FoundedCount(token);
                        check(FoundedCount(scroll) == 0 && archivist.CanTownNPCSpawn(0),
                            "native original Golden Core angler qualifies the archivist to move in and has no scroll before claiming");
                        archivist.ClaimCommissionOnServer(founded);
                        archivist.ClaimCommissionOnServer(founded);
                        check(DownedBossSystem.ClaimedCommissions.Contains(archiveCommission)
                            && DownedBossSystem.SectReputation == reputation + 16
                            && FoundedCount(scroll) == 1 && FoundedCount(token) == tokensBeforeClaim + 2,
                            "native original angler claims exactly one commissioned scroll and the reputation reward once");
                    }
                    finally
                    {
                        founded.SetTalkNPC(priorTalk);
                        Main.npc[archivistSlot] = priorResident;
                    }
                    int scrollSlot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == scroll && item.stack == 1);
                    check(scrollSlot >= 0 && CombinedHooks.CanUseItem(founded, founded.inventory[scrollSlot]),
                        "native original Golden Core angler can use the claimed archive scroll");
                    AuditUseEarlyFishedBreakthrough(check, founded, scrollSlot, CultivationStage.NascentSoul);
                    AuditEarnedNascentSoulTrial(check, foundedState);
                    var nascent = foundedState.CaptureSnapshot();
                    check(FoundedCount(scroll) == 0 && FoundedCount(ItemID.WorkBench) == 1
                        && nascent.Comprehension == golden.Comprehension + 1
                        && (nascent.ClearedStages & golden.ClearedStages) == golden.ClearedStages,
                        "native original angler consumes the commissioned scroll and completes Nascent Soul with both prior rewards");

                    NPC.downedGolemBoss = true;
                    const int guardianStoneCost = 31;
                    var guardianInputs = new Dictionary<int, TagCompound>();
                    AuditFishingLiquid<FallenHeavenPalaceBiome, FallenHeavenConstructedTile, HeavenFishingCrate>(
                        check, founded, FallenHeavenPalaceBiome.RequiredTiles, guardianInputs, honey: false,
                        starterFunding: (1, guardianStoneCost));
                    BringHome(founded, guardianInputs);
                    int rubbing = ModContent.ItemType<HeavenTabletRubbing>();
                    int guardianRubbings = FoundedCount(rubbing), guardianStones = FoundedCount(stone);
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    int guardianSlot = CraftProgressionAuditItem(check, founded, guardianSummon.Type);
                    check(founded.adjTile[TileID.DemonAltar] && FoundedCount(rubbing) == guardianRubbings - 1
                        && FoundedCount(stone) == guardianStones - guardianStoneCost,
                        "native original Nascent Soul angler crafts the Guardian summon with its fished rubbing and correct stones");
                    const int palaceWidth = 16;
                    ushort palaceTile = (ushort)ModContent.TileType<FallenHeavenConstructedTile>();
                    for (int index = 0; index < FallenHeavenPalaceBiome.RequiredTiles; index++)
                        Main.tile[x + index % palaceWidth, y + 2 + index / palaceWidth].ResetToType(palaceTile);
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(founded.InModBiome<FallenHeavenPalaceBiome>() && DownedBossSystem.DownedBosses.Contains(swordSoul),
                        "native original Nascent Soul angler arrives at the palace with the earned Sword Soul victory");
                    const string guardian = "heaven_tablet_guardian";
                    DownedBossSystem.DownedBosses.Remove(guardian);
                    int fragment = ModContent.ItemType<HeavenDaoFragment>();
                    check(FoundedCount(fragment) == 0, "native original angler has no Heaven Dao fragment before the Guardian fight");
                    var beforeGuardianLoot = Main.item.Where(item => item.active).ToHashSet();
                    AuditUseEarlyFishedSummon(check, founded, guardianSlot, guardianSummon, guardian,
                        boss => AuditDefeatForProgressionLoot(check, founded, boss, beforeGuardianLoot,
                            ModContent.ItemType<Content.Items.TreasureBags.HeavenTabletGuardianBag>(), fragment));
                    Item[] fragmentDrops = Main.item.Where(item => item.active && item.type == fragment
                        && !beforeGuardianLoot.Contains(item)).ToArray();
                    int fragments = fragmentDrops.Sum(item => item.stack);
                    check(fragments > 0, "native original angler's Guardian victory awards Heaven Dao fragments");
                    foreach (Item drop in fragmentDrops)
                    {
                        check(founded.GetItem(founded.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native actual Guardian fragment enters the original angler's inventory");
                        drop.TurnToAir();
                    }
                    int fragmentSlot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == fragment && !item.IsAir);
                    check(fragmentSlot >= 0 && CombinedHooks.CanUseItem(founded, founded.inventory[fragmentSlot]),
                        "native Guardian reward enables Spirit Severing after the earned Nascent Soul trial");
                    founded.selectedItem = fragmentSlot;
                    founded.itemAnimation = founded.itemTime = 0;
                    founded.controlUseItem = founded.releaseUseItem = true;
                    founded.ItemCheck();
                    founded.controlUseItem = false;
                    check(FoundedCount(fragment) == fragments - 1 && foundedState.cultivationStage == CultivationStage.SpiritSevering,
                        "native original angler consumes exactly one Guardian fragment to start Spirit Severing");
                    AuditEarnedFieldTrial(check, foundedState, CultivationStage.SpiritSevering);
                    var severing = foundedState.CaptureSnapshot();
                    check(severing.Comprehension == nascent.Comprehension + 1 && FoundedCount(ItemID.WorkBench) == 1
                        && (severing.ClearedStages & nascent.ClearedStages) == nascent.ClearedStages,
                        "native original angler completes Spirit Severing while retaining earlier trial rewards and the original bench");

                    const int inspectorStoneCost = 34;
                    if (FoundedCount(rubbing) == 0 || FoundedCount(stone) < inspectorStoneCost)
                    {
                        var inspectorInputs = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<FallenHeavenPalaceBiome, FallenHeavenConstructedTile, HeavenFishingCrate>(
                            check, founded, FallenHeavenPalaceBiome.RequiredTiles, inspectorInputs, honey: false,
                            starterFunding: (1, inspectorStoneCost));
                        BringHome(founded, inspectorInputs);
                    }
                    int inspectorRubbings = FoundedCount(rubbing), inspectorStones = FoundedCount(stone);
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    int inspectorSlot = CraftProgressionAuditItem(check, founded, inspectorSummon.Type);
                    check(FoundedCount(rubbing) == inspectorRubbings - 1 && FoundedCount(stone) == inspectorStones - inspectorStoneCost,
                        "native original Spirit Severing angler crafts the Inspector summon with its fished altar inputs");

                    const string inspector = "broken_heaven_inspector";
                    DownedBossSystem.DownedBosses.Remove(inspector);
                    int moonbone = ModContent.ItemType<Moonbone>();
                    founded.Center = new Vector2((Main.spawnTileX - 14) * 16, Main.spawnTileY * 16);
                    Main.netMode = NetmodeID.Server;
                    int moonboneSlot;
                    try { moonboneSlot = AuditPreInspectorMoonbone(check, founded, moonbone, inspectorSlot); }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    int moonboneBefore = FoundedCount(moonbone);
                    check(!CombinedHooks.CanUseItem(founded, founded.inventory[moonboneSlot])
                        && foundedState.CaptureSnapshot() == severing,
                        "native acquired Moonbone cannot advance the original angler before the Inspector victory");
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    check(founded.InModBiome<FallenHeavenPalaceBiome>() && DownedBossSystem.DownedBosses.Contains(guardian),
                        "native original angler returns to the palace with the earned Guardian victory");
                    AuditUseEarlyFishedSummon(check, founded, inspectorSlot, inspectorSummon, inspector);
                    founded.selectedItem = moonboneSlot;
                    founded.itemAnimation = founded.itemTime = 0;
                    founded.controlUseItem = founded.releaseUseItem = true;
                    founded.ItemCheck();
                    founded.controlUseItem = false;
                    check(FoundedCount(moonbone) == moonboneBefore - 1 && foundedState.cultivationStage == CultivationStage.Tribulation,
                        "native original angler consumes one earned Moonbone after the Inspector victory to start Tribulation");
                    AuditEarnedFieldTrial(check, foundedState, CultivationStage.Tribulation);
                    var tribulation = foundedState.CaptureSnapshot();
                    check(tribulation.Comprehension == severing.Comprehension + 1 && FoundedCount(ItemID.WorkBench) == 1
                        && (tribulation.ClearedStages & severing.ClearedStages) == severing.ClearedStages,
                        "native original angler completes Tribulation while keeping prior rewards and the original workbench");

                    const int ritualStoneCost = 3, immortalStoneCost = 37, coreStoneCost = 40;
                    const int finalSummonStones = 2 * ritualStoneCost + immortalStoneCost + coreStoneCost;
                    if (FoundedCount(stone) < finalSummonStones)
                    {
                        var finalSummonInputs = new Dictionary<int, TagCompound>();
                        AuditFishingLiquid<GreenwoodHerbGardenBiome, GreenwoodConstructedTile, GreenwoodFishingCrate>(
                            check, founded, GreenwoodHerbGardenBiome.RequiredTiles, finalSummonInputs, honey: false,
                            starterFunding: (0, finalSummonStones));
                        BringHome(founded, finalSummonInputs);
                    }
                    int ritual = ModContent.ItemType<MoonboneRitualTalisman>();
                    int finalMoonboneBefore = FoundedCount(moonbone), finalStonesBefore = FoundedCount(stone);
                    founded.Center = new Vector2((incenseBenchX + 2) * 16, y * 16);
                    AuditPlaceCarriedWorkbench(check, founded, incenseBenchX, y);
                    CraftProgressionAuditItem(check, founded, ritual);
                    CraftProgressionAuditItem(check, founded, ritual);
                    AuditRecoverCarriedWorkbench(check, founded, incenseBenchX, y);
                    founded.Center = altar.Value.ToWorldCoordinates();
                    founded.AdjTiles();
                    int immortalSlot = CraftProgressionAuditItem(check, founded, immortalSummon.Type);
                    int coreSlot = CraftProgressionAuditItem(check, founded, coreSummon.Type);
                    check(FoundedCount(moonbone) == finalMoonboneBefore - 8 && FoundedCount(ritual) == 0
                        && FoundedCount(stone) == finalStonesBefore - finalSummonStones,
                        "native original angler crafts both final summons with exact fished stones and earned Moonbone");

                    const int abyssWidth = 20;
                    ushort abyssTile = (ushort)ModContent.TileType<MoonboneConstructedTile>();
                    for (int index = 0; index < MoonboneAbyssBiome.RequiredTiles; index++)
                        Main.tile[x + index % abyssWidth, y + 2 + index / abyssWidth].ResetToType(abyssTile);
                    founded.Center = new Vector2((x + 7) * 16, y * 16);
                    Main.netMode = NetmodeID.Server;
                    try
                    {
                        starScan.ResetScan();
                        LoaderManager.Get<BiomeLoader>().UpdateBiomes(founded);
                    }
                    finally { Main.netMode = NetmodeID.SinglePlayer; }
                    Main.dayTime = false;
                    check(founded.InModBiome<MoonboneAbyssBiome>() && DownedBossSystem.DownedBosses.Contains(inspector),
                        "native original Tribulation angler enters the Moonbone Abyss with the earned Inspector victory");
                    const string immortal = "moonbone_immortal", core = "old_heaven_dao_core";
                    DownedBossSystem.DownedBosses.Remove(immortal);
                    DownedBossSystem.DownedBosses.Remove(core);
                    check(BossSummonTransactions.PreviewEligibilityFailure(founded, coreSummon) != null
                        && founded.inventory[coreSlot].type == coreSummon.Type && founded.inventory[coreSlot].stack == 1,
                        "native original angler retains the Core summon while the Immortal victory is missing");
                    AuditUseEarlyFishedSummon(check, founded, immortalSlot, immortalSummon, immortal);
                    int dust = ModContent.ItemType<DaoSeveringDust>();
                    int routeMaterial = ModContent.ItemType<Content.Items.HandGenerated.RouteMaterial>();
                    Item[] itemsBeforeCore = (Item[])Main.item.Clone();
                    int[] reuseBeforeCore = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
                    int dustReward;
                    try
                    {
                        // Earlier fixture steps create drops without running world item updates.
                        for (int i = 0; i < Main.item.Length; i++)
                            Main.item[i] = new Item { whoAmI = i };
                        Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                        AuditUseEarlyFishedSummon(check, founded, coreSlot, coreSummon, core,
                            boss => AuditDefeatForProgressionLoot(check, founded, boss, new HashSet<Item>(),
                                ModContent.ItemType<Content.Items.TreasureBags.OldHeavenDaoCoreBag>(), dust, routeMaterial));
                        var finalDrops = Main.item.Where(item => item.active && (item.type == dust || item.type == routeMaterial)).ToArray();
                        dustReward = finalDrops.Where(item => item.type == dust).Sum(item => item.stack);
                        int routeReward = finalDrops.Where(item => item.type == routeMaterial).Sum(item => item.stack);
                        check(dustReward > 0 && routeReward == 1,
                            $"native original angler's Core victory drops Dao dust and one route material; dust={dustReward}, route={routeReward}");
                        foreach (Item drop in finalDrops)
                            check(founded.GetItem(founded.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                                "native original angler picks up the Core's actual final reward");
                    }
                    finally
                    {
                        itemsBeforeCore.CopyTo(Main.item, 0);
                        reuseBeforeCore.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
                    }
                    check(Main.item.SequenceEqual(itemsBeforeCore) && Main.timeItemSlotCannotBeReusedFor.SequenceEqual(reuseBeforeCore),
                        "native Core drop audit restores ground items and their slot cooldowns");
                    int dustSlot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == dust && !item.IsAir);
                    check(dustSlot >= 0 && CombinedHooks.CanUseItem(founded, founded.inventory[dustSlot]),
                        "native actual Core dust is usable after the completed Tribulation trial");
                    founded.selectedItem = dustSlot;
                    founded.itemAnimation = founded.itemTime = 0;
                    founded.controlUseItem = founded.releaseUseItem = true;
                    founded.ItemCheck();
                    founded.controlUseItem = false;
                    check(FoundedCount(dust) == dustReward - 1 && foundedState.cultivationStage == CultivationStage.DaoSevering,
                        "native original angler consumes one earned Dao dust to enter Dao Severing");
                    AuditEarnedFieldTrial(check, foundedState, CultivationStage.DaoSevering);
                    var dao = foundedState.CaptureSnapshot();
                    check(dao.Comprehension == tribulation.Comprehension + 1 && FoundedCount(ItemID.WorkBench) == 1
                        && FoundedCount(routeMaterial) == 1 && (dao.ClearedStages & tribulation.ClearedStages) == tribulation.ClearedStages,
                        "native original angler completes Dao Severing with earlier rewards and the earned route material");

                    int routeSlot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == routeMaterial && !item.IsAir);
                    founded.selectedItem = routeSlot;
                    var chosenRoute = DownedBossSystem.EndgameRoute.SeverHeaven;
                    check(routeSlot >= 0 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None
                        && EndgameRouteTransactions.RequirementFailure(founded) == "Mods.XianXia.Routes.NeedAltar",
                        "native original angler needs a placed route altar before committing the earned material");
                    EndgameRouteTransactions.Request(founded, routeSlot, chosenRoute);
                    check(FoundedCount(routeMaterial) == 1 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                        "native route request without an altar keeps the original earned material");

                    void PrepareStationFloor(int left, int width, int height)
                    {
                        for (int dx = 0; dx < width; dx++)
                        {
                            for (int dy = 1 - height; dy <= 0; dy++) Main.tile[left + dx, y + dy].ClearEverything();
                            Main.tile[left + dx, y + 1].ResetToType(TileID.Stone);
                        }
                    }
                    int anvilX = x + 12;
                    PrepareStationFloor(anvilX, 2, 1);
                    WorldGen.PlaceObject(anvilX, y, TileID.MythrilAnvil);
                    founded.Center = new Vector2((anvilX + 1) * 16, y * 16);
                    founded.AdjTiles();
                    check(founded.adjTile[TileID.MythrilAnvil] && FoundedCount(ItemID.AdamantiteForge) == 0
                        && FoundedCount(fragment) >= 12,
                        "native route furnace recipe has a fixture anvil and enough of the original Guardian fragments");
                    check(founded.GetItem(founded.whoAmI, new Item(ItemID.AdamantiteForge),
                        GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native route furnace audit supplies the vanilla forge prerequisite");
                    int routeFragments = FoundedCount(fragment);
                    int CraftRouteStation(int type)
                    {
                        Main.mouseItem = new Item();
                        Recipe.FindRecipes();
                        Recipe recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                            .Single(candidate => candidate.createItem.type == type);
                        Main.CraftItem(recipe);
                        check(Main.mouseItem.type == type && Main.mouseItem.stack == 1,
                            "native route station craft produces exactly one item on the cursor");
                        Main.mouseItem = founded.GetItem(founded.whoAmI, Main.mouseItem,
                            GetItemSettings.InventoryEntityToPlayerInventorySettings);
                        int slot = Array.FindIndex(founded.inventory, 0, 58, item => item.type == type && item.stack == 1);
                        check(slot >= 0 && Main.mouseItem.IsAir, "native route station enters the original angler's backpack");
                        return slot;
                    }
                    int skyFurnaceSlot = CraftRouteStation(ModContent.ItemType<HeavenFireFurnace>());
                    check(FoundedCount(fragment) == routeFragments - 12 && FoundedCount(ItemID.AdamantiteForge) == 0,
                        "native original angler crafts the Heaven Fire Furnace using twelve earned Guardian fragments");
                    int skyFurnaceX = x + 16;
                    PrepareStationFloor(skyFurnaceX, 4, 4);
                    UseCraftedArenaPlaceable(founded, skyFurnaceSlot, skyFurnaceX, y);
                    founded.Center = new Vector2((skyFurnaceX + 2) * 16, y * 16);
                    founded.AdjTiles();
                    check(founded.inventory[skyFurnaceSlot].IsAir && founded.adjTile[ModContent.TileType<HeavenFireFurnaceTile>()],
                        "native original angler places its crafted Heaven Fire Furnace and gets real adjacency");
                    int routeDust = FoundedCount(dust), routeMoonbone = FoundedCount(moonbone);
                    int daoAltarSlot = CraftRouteStation(ModContent.ItemType<DaoSeveringAltar>());
                    check(FoundedCount(dust) == routeDust - 12 && FoundedCount(moonbone) == routeMoonbone - 8,
                        "native route altar crafting spends earned Core dust and Moonbone");
                    int daoAltarX = x + 22;
                    PrepareStationFloor(daoAltarX, 5, 3);
                    UseCraftedArenaPlaceable(founded, daoAltarSlot, daoAltarX, y);
                    founded.Center = new Vector2((daoAltarX + 2) * 16, y * 16);
                    founded.selectedItem = routeSlot;
                    check(founded.inventory[daoAltarSlot].IsAir && EndgameRouteTransactions.RequirementFailure(founded).Length == 0,
                        "native placed Dao Severing Altar enables the original angler's earned route material");
                    EndgameRouteTransactions.Request(founded, routeSlot, chosenRoute);
                    check(DownedBossSystem.ChosenRoute == chosenRoute && FoundedCount(routeMaterial) == 0,
                        "native original angler commits Sever Heaven and consumes exactly one Core route material");
                    EndgameRouteTransactions.Request(founded, routeSlot, DownedBossSystem.EndgameRoute.RebuildHeaven);
                    check(DownedBossSystem.ChosenRoute == chosenRoute && FoundedCount(routeMaterial) == 0
                        && foundedState.CaptureSnapshot() == dao,
                        "native spent slot cannot switch the committed route or mutate the completed cultivation state");
                    var routeWorldData = new TagCompound();
                    worldProgress.SaveWorldData(routeWorldData);
                    string finalPath = Path.ChangeExtension(path, null) + "-DaoSevering.plr";
                    founded.name = "Freshwater Angler";
                    WriteCultivationPlayerFiles(founded, finalPath);
                    string routeWorldPath = Path.ChangeExtension(finalPath, ".progress.dat");
                    TagIO.ToFile(routeWorldData, routeWorldPath);
                    worldProgress.ClearWorld();
                    worldProgress.LoadWorldData(TagIO.FromFile(routeWorldPath));
                    var finalFile = Player.LoadPlayer(finalPath, false);
                    check(finalFile?.Player != null && finalFile.customDataFail == null && finalFile.Player.name == founded.name
                        && finalFile.Player.GetModPlayer<XianXiaPlayer>().CaptureSnapshot() == (dao with { Revision = 0, WardTimer = 0 })
                        && finalFile.Player.inventory.All(item => item.IsAir || item.type != routeMaterial)
                        && DownedBossSystem.ChosenRoute == chosenRoute && DownedBossSystem.DownedBosses.Contains(core),
                        "native original angler reloads completed Dao Severing and the committed route without restoring the spent Core material");
                    if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SAVE_ANGLER_WORLD") == "1")
                    {
                        var spawn = (Main.spawnTileX, Main.spawnTileY);
                        try
                        {
                            Main.spawnTileX = daoAltarX - 5;
                            Main.spawnTileY = y - 2;
                            SaveAuditWorldArchive(check, directory, "OriginalAnglerSeverHeaven");
                        }
                        finally { (Main.spawnTileX, Main.spawnTileY) = spawn; }
                    }
                }
                finally
                {
                    foreach (Item item in Main.item.Where(item => item.active && !oldItems.Contains(item))) item.TurnToAir();
                    foreach (NPC npc in Main.npc.Where(npc => npc.active && !oldNpcs.Contains(npc))) npc.active = false;
                    foreach (var (npc, index) in priorBosses)
                        Main.npc[index] = npc;
                    foreach (Projectile projectile in Main.projectile.Where(projectile => projectile.active && !oldProjectiles.Contains(projectile)))
                        projectile.active = false;
                    worldProgress.LoadWorldData(savedProgress);
                    (Main.hardMode, Main.dayTime, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = oldWorldTime;
                    killCounts.CopyTo(NPC.killCount, 0);
                    Main.combatText = combatText;
                }
            }
            finally { Main.player[learner.whoAmI] = learner; }
        }
        finally
        {
            learner.Center = oldCenter;
            (Main.mouseLeft, Main.mouseLeftRelease) = (oldLeft, oldRelease);
        }
    }
}
