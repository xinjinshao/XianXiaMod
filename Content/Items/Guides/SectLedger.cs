using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Content.Items.Guides;

public class SectLedger : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 20;
        Item.useAnimation = 20;
        Item.UseSound = SoundID.Item4;
        Item.value = Item.buyPrice(silver: 20);
        Item.rare = ItemRarityID.Green;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && Main.myPlayer == player.whoAmI && player.active && !player.dead)
        {
            if (player.altFunctionUse == 2) {
                Main.NewText(player.GetModPlayer<CultivationFishingPlayer>().GetLocalCrateGuidance(), 120, 245, 220);
                Main.NewText(CultivationFishingRules.GetGuidance(Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord), 120, 245, 220);
                string supplies = NearbySupplyGuide.Find(player.Center.ToTileCoordinates());
                if (supplies.Length > 0) Main.NewText(supplies, 245, 211, 127);
                return true;
            }
            Main.NewText(CultivationStatusText.Summary(player.GetModPlayer<XianXiaPlayer>()), 120, 245, 220);
            Main.NewText(GetNextGuidance(player, includeRetryDetails: false), 120, 245, 220);
            Main.NewText(SpiritTideSystem.GetGuidance(player), 120, 245, 220);
            foreach (string line in GetPreparation(player).Split('\n', System.StringSplitOptions.RemoveEmptyEntries))
                Main.NewText(line, 120, 245, 220);
        }

        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.Wood, 10)
            .AddIngredient(ItemID.FallenStar)
            .AddTile(TileID.WorkBenches)
            .Register();
        CreateRecipe()
            .AddIngredient<SectTrialToken>()
            .AddIngredient<LowGradeSpiritStone>(5)
            .AddTile(ModContent.TileType<global::XianXia.Content.Tiles.Stations.ArtifactForgeTile>())
            .Register();
    }

    internal static string GetPreparation(Player player) => PreparationForNextRealm(player) + EquippedRouteRewardGuidance(player);

    private static string EquippedRouteRewardGuidance(Player player)
    {
        string guidance = "";
        for (int slot = 3; slot < 10; slot++)
        {
            if (player.IsItemSlotUnlockedAndUsable(slot))
                AppendInactiveReward(player.armor[slot]);
        }

        using var playerContext = new Main.CurrentPlayerOverride(player);
        var loader = LoaderManager.Get<AccessorySlotLoader>();
        foreach (ModAccessorySlot slot in ModContent.GetContent<ModAccessorySlot>())
        {
            if (loader.ModdedIsSpecificItemSlotUnlockedAndUsable(slot.Type, player, vanity: false))
                AppendInactiveReward(slot.FunctionalItem);
        }
        return guidance;

        void AppendInactiveReward(Item accessory)
        {
            if (!accessory.IsAir && accessory.ModItem is EndgameRouteReward reward
                && reward.InactiveStatus() is string reason)
                guidance += "\n" + Guidance("EquippedRouteRewardInactive").Format(accessory.Name, reason);
        }
    }

    private static string PreparationForNextRealm(Player player)
    {
        var cultivation = player.GetModPlayer<XianXiaPlayer>();
        if (cultivation.cultivationStage >= CultivationStage.DaoSevering)
            return Language.GetTextValue("Mods.XianXia.BreakthroughGuide.FinalRealm");
        var target = (CultivationStage)((int)cultivation.cultivationStage + 1);
        int item = target switch
        {
            CultivationStage.QiAwakening => ModContent.ItemType<QiDrawingTalisman>(),
            CultivationStage.QiCondensation => ModContent.ItemType<QiCondensingPill>(),
            CultivationStage.Foundation => ModContent.ItemType<FoundationPill>(),
            CultivationStage.GoldenCore => ModContent.ItemType<StarEclipseCrystal>(),
            CultivationStage.NascentSoul => ModContent.ItemType<OldHeavenDaoScroll>(),
            CultivationStage.SpiritSevering => ModContent.ItemType<HeavenDaoFragment>(),
            CultivationStage.Tribulation => ModContent.ItemType<Moonbone>(),
            CultivationStage.DaoSevering => ModContent.ItemType<DaoSeveringDust>(),
            _ => 0
        };
        if (item == 0) return Language.GetTextValue("Mods.XianXia.Progression.InvalidBreakthroughItem");
        string failure = cultivation.GetBreakthroughFailure(target);
        string availability = failure.Length == 0
            ? Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Ready")
            : BreakthroughFailureText.Format(target, failure);
        string source = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
            CultivationStatusText.StageName(target), Lang.GetItemNameValue(item))
            + "\n" + availability + "\n" + CultivationStatusText.BreakthroughSource(target);
        if (failure == "TribulationUnfinished" && cultivation.CanRetryTribulation())
            source += "\n" + RetryTokenGuidance(player, includeRecipe: true);
        if (CarriedCount(player, item, 1) > 0)
        {
            string hint = target == CultivationStage.QiAwakening ? "UseCarriedTalisman" : "CarriedBreakthroughItem";
            return source + "\n" + Guidance(hint).Format(Lang.GetItemNameValue(item));
        }
        bool local = Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer;
        if (local && !Main.mouseItem.IsAir && Main.mouseItem.type == item)
            return source + "\n" + Guidance("MoveBreakthroughItemFromCursor").Format(Lang.GetItemNameValue(item));
        return source + (target switch
        {
            CultivationStage.QiAwakening => FirstTalismanPreparation(player, item, local),
            CultivationStage.QiCondensation or CultivationStage.Foundation => EarlyPillPreparation(player, target, item, local)
                + PillSellerGuidance(player, item),
            CultivationStage.NascentSoul => BreakthroughSellerGuidance(player, item, ModContent.GetInstance<ArchiveScrollSpirit>()),
            CultivationStage.SpiritSevering => BreakthroughBagPreparation(player, item, local) is { Length: > 0 } bagHint
                ? bagHint : BreakthroughSellerGuidance(player, item, ModContent.GetInstance<FallenHeavenMessenger>()),
            _ => BreakthroughBagPreparation(player, item, local)
        });
    }

    private static string PillSellerGuidance(Player player, int item)
    {
        var apprentice = ModContent.GetInstance<HerbSectApprentice>();
        int seller = apprentice.Type;
        string location = TownLocation(player, seller);
        return location == null
            ? "\n" + Guidance("PillShop").Format(Lang.GetNPCNameValue(seller), Lang.GetItemNameValue(item))
                + "\n" + CommissionHousing(apprentice, player)
            : "\n" + Guidance("ScrollShop").Format(Lang.GetNPCNameValue(seller), location, Lang.GetItemNameValue(item));
    }

    private static string BreakthroughSellerGuidance(Player player, int item, CultivationTownNPC seller)
    {
        int type = seller.Type;
        string location = TownLocation(player, type);
        if (location == null) return "\n" + CommissionHousing(seller, player);
        string key = CultivationTownNPC.InitialCommissionReady(seller.Name) ? "ScrollCommission" : "ScrollShop";
        return "\n" + Guidance(key).Format(Lang.GetNPCNameValue(type), location, Lang.GetItemNameValue(item));
    }

    private static string BreakthroughBagPreparation(Player player, int item, bool local)
    {
        var bags = ModContent.GetInstance<BossRewardSources>().ForItem(item)
            .Where(source => source.BagType > 0 && source.Conditions.Length == 0)
            .Select(source => source.BagType).Distinct();
        int carriedBag = bags.FirstOrDefault(bag => CarriedCount(player, bag, 1) > 0);
        if (carriedBag > 0)
            return "\n" + Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag",
                Lang.GetItemNameValue(item), Lang.GetItemNameValue(carriedBag));
        if (local && !Main.mouseItem.IsAir && bags.Contains(Main.mouseItem.type))
            return "\n" + Guidance("BreakthroughBagFromCursor").Format(Main.mouseItem.Name, Lang.GetItemNameValue(item));
        return "";
    }

    private static string FirstTalismanPreparation(Player player, int talisman, bool local)
    {
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int gel = ModContent.ItemType<SpiritGel>();
        int stones = CarriedCount(player, stone, QiDrawingTalisman.SpiritStoneCost);
        int gels = CarriedCount(player, gel, QiDrawingTalisman.SpiritGelCost);
        string materials = "\n" + Guidance("TalismanMaterials").Format(
            Lang.GetItemNameValue(stone), stones, QiDrawingTalisman.SpiritStoneCost,
            Lang.GetItemNameValue(gel), gels, QiDrawingTalisman.SpiritGelCost);
        if (stones == QiDrawingTalisman.SpiritStoneCost && gels == QiDrawingTalisman.SpiritGelCost)
        {
            string workbench = Lang.GetItemNameValue(ItemID.WorkBench);
            if (!player.adjTile[TileID.WorkBenches])
            {
                string talismanName = Lang.GetItemNameValue(talisman);
                string placement = WorkbenchPlacementGuidance(player, talismanName);
                if (placement.Length > 0) return materials + placement;

                string preparation = materials + "\n" + Guidance("TalismanNeedsWorkbench").Format(workbench, talismanName);
                return preparation + WorkbenchRecipeGuidance(player, null, out _);
            }
            string instruction = local && !Main.mouseItem.IsAir ? "ClearCursorAtWorkbench" : "ReadyToCraftAtStation";
            return materials + "\n" + Guidance(instruction).Format(workbench, Lang.GetItemNameValue(talisman));
        }

        int crate = ModContent.ItemType<SpiritVeinFishingCrate>();
        string crateName = Lang.GetItemNameValue(crate);
        if (CarriedCount(player, crate, 1) > 0)
            return materials + "\n" + Guidance("TalismanOpenCarriedCrate").Format(crateName);
        if (local && !Main.mouseItem.IsAir && Main.mouseItem.type == crate)
            return materials + "\n" + Guidance("TalismanOpenCrateFromCursor").Format(crateName);
        if (local && !Main.mouseItem.IsAir &&
            ((Main.mouseItem.type == stone && stones < QiDrawingTalisman.SpiritStoneCost)
                || (Main.mouseItem.type == gel && gels < QiDrawingTalisman.SpiritGelCost)))
            return materials + "\n" + Guidance("TalismanMaterialFromCursor").Format(Main.mouseItem.Name);

        bool inVeins = player.InModBiome<ShallowSpiritVeinsBiome>();
        string overlap = SpiritVeinFishingOverlap(player, crate);
        bool otherCrateTakesPriority = overlap.Length > 0;
        string fishingKey = inVeins
            ? (Main.notTheBeesWorld ? "TalismanLocalHoneyFishing" : "TalismanLocalFishing")
            : (Main.notTheBeesWorld ? "TalismanHoneyFishingSource" : "TalismanFishingSource");
        string fishing = Guidance(fishingKey).Format(
            crateName,
            ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value);
        if (otherCrateTakesPriority) fishing = overlap;
        int poleSlot = System.Array.FindIndex(player.inventory, 0, 58, item => !item.IsAir && item.fishingPole > 0);
        if (poleSlot < 0)
            fishing += FishingPolePreparation(player, local);
        else if (poleSlot >= 10)
            fishing += "\n" + Guidance("TalismanFishingPoleFromInventory").Format(player.inventory[poleSlot].Name);
        bool hasBait = player.inventory.Take(58).Any(item => !item.IsAir && item.bait > 0);
        if (inVeins && !otherCrateTakesPriority && poleSlot is >= 0 and < 10 && hasBait)
            fishing += "\n" + Guidance("TalismanFishingCastAndReel").Format(player.inventory[poleSlot].Name);
        if (!hasBait)
        {
            if (local && !Main.mouseItem.IsAir && Main.mouseItem.bait > 0)
                fishing += "\n" + Guidance("TalismanFishingBaitFromCursor").Format(Main.mouseItem.Name);
            else
            {
                string worm = Lang.GetNPCNameValue(NPCID.Worm);
                int netSlot = System.Array.FindIndex(player.inventory, 0, 58,
                    item => !item.IsAir && ItemID.Sets.CatchingTool[item.type]);
                fishing += "\n" + (netSlot >= 0
                    ? Guidance(netSlot < 10 ? "TalismanFishingCatchBait" : "TalismanFishingNetFromInventory")
                        .Format(player.inventory[netSlot].Name, worm)
                    : local && !Main.mouseItem.IsAir && ItemID.Sets.CatchingTool[Main.mouseItem.type]
                        ? Guidance("TalismanFishingNetFromCursor").Format(Main.mouseItem.Name, worm)
                        : Guidance("TalismanFishingBait").Format(Lang.GetItemNameValue(ItemID.BugNet), Lang.GetNPCNameValue(NPCID.Merchant), worm,
                            ContentSamples.ItemsByType[ItemID.BugNet].value / Item.buyPrice(silver: 1)));
            }
        }
        string stoneSources = stones < QiDrawingTalisman.SpiritStoneCost
            ? "\n" + SpiritStoneMiningHint() + "\n" + MaterialDropSources.UndergroundChestStoneHint()
            : "";
        string slime = gels < QiDrawingTalisman.SpiritGelCost ? "\n" + SpiritGelSourceHint(gel) : "";
        return materials + stoneSources + slime + "\n" + fishing + ArenaRecipeGuidance(ModContent.ItemType<SpiritVeinIncense>(), player);
    }

    private static string SpiritStoneMiningHint() => Guidance("TalismanStoneMining").Format(
        Language.GetTextValue("Mods.XianXia.Tiles.SpiritOreTile.MapEntry"),
        ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value,
        Lang.GetItemNameValue(ItemID.CopperPickaxe));

    private static string SpiritGelSourceHint(int gel) => Guidance("SpiritGelSource").Format(
        Lang.GetItemNameValue(gel),
        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.WanderingSpiritSlime>()));

    private static string SpiritVeinFishingOverlap(Player player, int crate)
    {
        if (!player.InModBiome<ShallowSpiritVeinsBiome>()) return "";
        var localCrate = player.GetModPlayer<CultivationFishingPlayer>().CurrentCrateSite().Crate;
        if (localCrate == null || localCrate.Type == crate) return "";
        return Guidance("SpiritVeinFishingOverlap").Format(Lang.GetItemNameValue(localCrate.Type),
            Lang.GetItemNameValue(crate), ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value);
    }

    private static string FishingPolePreparation(Player player, bool local)
    {
        if (local && !Main.mouseItem.IsAir && Main.mouseItem.fishingPole > 0)
            return "\n" + Guidance("TalismanFishingPoleFromCursor").Format(Main.mouseItem.Name);
        const int pole = ItemID.WoodFishingPole;
        string name = Lang.GetItemNameValue(pole), bench = Lang.GetItemNameValue(ItemID.WorkBench);
        string hint = "\n" + Guidance("TalismanFishingPole").Format(name, bench);
        var recipe = Main.recipe.Take(Recipe.numRecipes).FirstOrDefault(candidate => !candidate.Disabled
            && candidate.createItem.type == pole && candidate.HasTile(TileID.WorkBenches) && candidate.requiredTile.Count == 1
            && candidate.Conditions.Count == 0 && candidate.requiredItem.Count == 1 && candidate.HasIngredient(ItemID.Wood));
        if (recipe == null) return hint;

        Item wood = recipe.requiredItem[0];
        var group = recipe.acceptedGroups.Select(id => RecipeGroup.recipeGroups[id])
            .FirstOrDefault(candidate => candidate.ValidItems.Contains(wood.type));
        bool PoleWood(int type) => type == wood.type || group?.ValidItems.Contains(type) == true;
        int available = player.inventory.Take(58).Where(item => !item.IsAir && PoleWood(item.type)).Sum(item => item.stack);
        int carried = System.Math.Min(wood.stack, available);
        if (carried == wood.stack && player.adjTile[TileID.WorkBenches])
        {
            string instruction = local && !Main.mouseItem.IsAir ? "ClearCursorAtWorkbench" : "ReadyToCraftAtStation";
            return "\n" + Guidance(instruction).Format(bench, name);
        }
        string progress = "\n" + Guidance("TalismanFishingPoleMaterials").Format(group?.GetText() ?? Lang.GetItemNameValue(wood.type), carried, wood.stack);
        if (player.adjTile[TileID.WorkBenches]) return hint + progress;
        string placement = WorkbenchPlacementGuidance(player, name, "FishingPolePlaceWorkbench");
        if (placement.Length > 0) return placement + progress;
        string crafting = WorkbenchRecipeGuidance(player, PoleWood, out int reserved);
        if (reserved == 0) return hint + progress + crafting;
        return hint + crafting + "\n" + Guidance("PoleWoodAfterWorkbench").Format(
            group?.GetText() ?? wood.Name, System.Math.Min(wood.stack, available - reserved), wood.stack);
    }

    private static string WorkbenchRecipeGuidance(Player player, System.Func<int, bool> poleWood, out int reserved)
    {
        reserved = 0;
        var woods = RecipeGroup.recipeGroups[RecipeGroupID.Wood].ValidItems;
        Recipe best = null;
        int bestCount = 0;
        for (int i = 0; i < Recipe.numRecipes; i++)
        {
            Recipe recipe = Main.recipe[i];
            if (recipe.Disabled || recipe.createItem.createTile != TileID.WorkBenches
                || recipe.requiredTile.Count != 0 || recipe.Conditions.Count != 0 || recipe.requiredItem.Count != 1)
                continue;
            Item wood = recipe.requiredItem[0];
            if (!woods.Contains(wood.type)) continue;
            int count = 0, overlap = 0;
            foreach (Item item in player.inventory.Take(58))
            {
                if (item.IsAir || (item.type != wood.type && !recipe.acceptedGroups.Any(id =>
                    RecipeGroup.recipeGroups[id].ValidItems.Contains(wood.type)
                    && RecipeGroup.recipeGroups[id].ValidItems.Contains(item.type)))) continue;
                int used = System.Math.Min(item.stack, wood.stack - count);
                count += used;
                if (poleWood?.Invoke(item.type) == true) overlap += used;
                if (count == wood.stack) break;
            }
            if (count == 0 && recipe.createItem.type != ItemID.WorkBench) continue;
            if (best != null && wood.stack - count >= best.requiredItem[0].stack - bestCount && bestCount > 0) continue;
            if (count == 0 && bestCount > 0) continue;
            best = recipe;
            bestCount = count;
            reserved = overlap;
            if (count == wood.stack) break;
        }
        if (best == null) return "";
        Item ingredient = best.requiredItem[0];
        string hint = "\n" + Guidance("TalismanCraftWorkbench").Format(best.createItem.Name, FormatIngredient(best, ingredient, 1));
        if (bestCount == 0) return hint;
        string material = best.ProcessGroupsForText(ingredient.type, out string group) ? group : ingredient.Name;
        return hint + "\n" + Guidance("WorkbenchMaterials").Format(material, bestCount, ingredient.stack);
    }

    private static int CarriedCount(Player player, int type, int required) => System.Math.Min(required,
        player.inventory.Take(58).Where(item => item.type == type && item.stack > 0).Sum(item => System.Math.Min(required, item.stack)));

    private static string FurnacePreparation(Player player, bool local, string output)
    {
        if (player.adjTile[TileID.Furnaces]) return "";
        static bool IsFurnace(Item item) => !item.IsAir && item.createTile == TileID.Furnaces;
        Item carried = player.inventory.Take(58).FirstOrDefault(IsFurnace);
        if (carried != null)
            return "\n" + Guidance("PlaceCarriedRouteFurnace").Format(carried.Name, output);
        if (local && IsFurnace(Main.mouseItem))
            return "\n" + Guidance("PlaceWorkbenchFromCursor").Format(Main.mouseItem.Name, output);
        string recipe = FormatRecipe(ItemID.Furnace, out Recipe build,
            stationOverride: (TileID.WorkBenches, GuidanceValue("WorkBench")));
        return build == null ? "" : recipe + AlchemyStationPreparation(player, build, local);
    }

    private static string BottlePreparation(Player player, bool local)
    {
        if (CarriedCount(player, ItemID.Bottle, 1) > 0 || (local && HasLocalItemOnCursor(player, ItemID.Bottle))) return "";
        Recipe Smelt(int output, int input) => Main.recipe.Take(Recipe.numRecipes).FirstOrDefault(r =>
            !r.Disabled && r.createItem.type == output && r.requiredTile.Count == 1 && r.HasTile(TileID.Furnaces)
            && r.requiredItem.Count == 1 && r.HasIngredient(input) && r.Conditions.Count == 0);
        Recipe bottles = Smelt(ItemID.Bottle, ItemID.Glass);
        if (bottles == null) return "";
        string furnace = Lang.GetItemNameValue(ItemID.Furnace);
        string Step(Recipe r, int batches) => "\n" + Guidance("SmeltForAlchemy").Format(furnace,
            FormatIngredient(r, r.requiredItem[0], batches), r.createItem.Name, r.createItem.stack * batches);
        int needed = bottles.requiredItem[0].stack;
        int missing = needed - CarriedCount(player, ItemID.Glass, needed);
        string steps = Step(bottles, 1);
        string output = bottles.createItem.Name;
        if (missing > 0)
        {
            if (local && HasLocalItemOnCursor(player, ItemID.Glass) && Main.mouseItem.stack >= missing)
                return "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name, output)
                    + FurnacePreparation(player, local, output) + steps;
            Recipe glass = Smelt(ItemID.Glass, ItemID.SandBlock);
            if (glass != null)
            {
                output = glass.createItem.Name;
                steps = Step(glass, (missing + glass.createItem.stack - 1) / glass.createItem.stack) + steps;
            }
        }
        return FurnacePreparation(player, local, output) + steps;
    }

    private static string AlchemyStationPreparation(Player player, Recipe recipe, bool local)
    {
        string station = recipe.createItem.Name;
        bool ready = true, withCursor = local && !Main.mouseItem.IsAir;
        var materials = new List<string>();
        foreach (Item input in recipe.requiredItem)
        {
            var group = recipe.acceptedGroups.Select(id => RecipeGroup.recipeGroups[id])
                .FirstOrDefault(g => g.ValidItems.Contains(input.type));
            bool Matches(Item item) => !item.IsAir && (item.type == input.type || group?.ValidItems.Contains(item.type) == true);
            int count = player.inventory.Take(58).Where(Matches).Sum(i => i.stack);
            materials.Add($"{group?.GetText() ?? input.Name} {System.Math.Min(count, input.stack)}/{input.stack}");
            if (count >= input.stack) continue;
            ready = false;
            withCursor = withCursor && Matches(Main.mouseItem) && Main.mouseItem.stack >= input.stack - count;
        }

        string progress = "\n" + Guidance("StationInventory").Format(station, string.Join(", ", materials));
        if (!ready)
            return withCursor ? progress + "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name, station) : progress;
        if (recipe.requiredTile.Count != 1 || !recipe.HasTile(TileID.WorkBenches)) return progress;
        string placement = WorkbenchPlacementGuidance(player, station);
        if (placement.Length > 0) return progress + placement;
        string key = !player.adjTile[TileID.WorkBenches] ? "TalismanNeedsWorkbench"
            : local && !Main.mouseItem.IsAir ? "ClearCursorAtWorkbench" : "ReadyToCraftAtStation";
        return progress + "\n" + Guidance(key).Format(Lang.GetItemNameValue(ItemID.WorkBench), station);
    }

    private static string EarlyPillPreparation(Player player, CultivationStage target, int pill, bool local)
    {
        string name = Lang.GetItemNameValue(pill);

        var (station, stationTile) = target == CultivationStage.QiCondensation
            ? (ModContent.ItemType<EarthClayFurnace>(), ModContent.TileType<EarthClayFurnaceTile>())
            : (ModContent.ItemType<AlchemyCauldron>(), ModContent.TileType<AlchemyCauldronTile>());
        string stationHint = "NearbyAlchemyStation";
        string cursorIngredient = "";
        Recipe[] readyRecipes = System.Array.Empty<Recipe>();
        if (local && player.adjTile[stationTile])
        {
            Recipe[] candidates = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled && recipe.createItem.type == pill
                && recipe.HasTile(stationTile) && recipe.requiredTile.All(tile => player.adjTile[tile])
                && recipe.Conditions.All(condition => condition.Description.Key == "Mods.XianXia.PillQuality.EmptyCursor" || condition.IsMet()))
                .ToArray();
            readyRecipes = candidates.Where(recipe => recipe.requiredItem.All(ingredient =>
                CarriedCount(player, ingredient.type, ingredient.stack) == ingredient.stack)).ToArray();
            if (readyRecipes.Length > 0)
                stationHint = Main.mouseItem.IsAir ? "ReadyToCraftAtStation" : "ClearCursorAtAlchemyStation";
            else if (!Main.mouseItem.IsAir && candidates.Any(recipe => recipe.requiredItem.All(ingredient =>
                CarriedCount(player, ingredient.type, ingredient.stack)
                    + (Main.mouseItem.type == ingredient.type ? Main.mouseItem.stack : 0) >= ingredient.stack)))
                cursorIngredient = "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name, name);
        }
        Recipe stationRecipe = null;
        string stationPreparation = player.adjTile[stationTile]
            ? "\n" + Guidance(stationHint).Format(Lang.GetItemNameValue(station), name)
            : CarriedCount(player, station, 1) > 0
                ? "\n" + Guidance("PlaceCarriedAlchemyStation").Format(Lang.GetItemNameValue(station))
                : local && !Main.mouseItem.IsAir && Main.mouseItem.type == station
                    ? "\n" + Guidance("PlaceAlchemyStationFromCursor").Format(Main.mouseItem.Name)
                    : FormatRecipe(station, out stationRecipe);
        if (stationRecipe != null)
        {
            stationPreparation += AlchemyStationPreparation(player, stationRecipe, local);
            if (stationRecipe.HasIngredient(ItemID.Bottle))
                stationPreparation += BottlePreparation(player, local);
        }
        int root = ModContent.ItemType<GreenwoodRoot>(), stone = ModContent.ItemType<LowGradeSpiritStone>();
        string Ingredient(int type, int required) => $"{Lang.GetItemNameValue(type)} {CarriedCount(player, type, required)}/{required}";
        int CursorCount(int type) => HasLocalItemOnCursor(player, type) ? Main.mouseItem.stack : 0;
        int Missing(int type, int required) => required - CarriedCount(player, type, required);
        string StoneSources(int required) => Missing(stone, required) > CursorCount(stone)
            ? "\n" + SpiritStoneMiningHint() + string.Concat(ModContent.GetInstance<MaterialDropSources>()
                .SpiritStoneSourceHints().Select(hint => "\n" + hint.Text))
            : "";
        string CursorHint(int type, int required)
        {
            int count = System.Math.Min(Missing(type, required), CursorCount(type));
            return count > 0 && cursorIngredient.Length == 0
                ? "\n" + Guidance("PillCursorSupply").Format(Lang.GetItemNameValue(type), count) : "";
        }
        string IngredientSource(int type, int required)
        {
            if (Missing(type, required) <= CursorCount(type))
                return "";
            var sources = ModContent.GetInstance<MaterialDropSources>();
            string material = Lang.GetItemNameValue(type);
            var crates = sources.FishingForItem(type).Where(candidate => candidate.CanRightClick()).ToArray();
            var carried = crates.FirstOrDefault(candidate => CarriedCount(player, candidate.Type, 1) > 0);
            if (carried != null)
                return "\n" + Guidance("SummonMaterialCarriedCrate").Format(material, Lang.GetItemNameValue(carried.Type));
            var cursor = crates.FirstOrDefault(candidate => HasLocalItemOnCursor(player, candidate.Type));
            if (cursor != null)
                return "\n" + Guidance("SummonMaterialCursorCrate").Format(material, Lang.GetItemNameValue(cursor.Type));
            string fishing = "";
            foreach (var crate in crates)
                if (crate.CatchBiome() is { } biome)
                    fishing += "\n" + Guidance("SummonMaterialCrate").Format(material, Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value);
            return fishing + string.Concat(sources.ForItem(type).Where(MaterialDropSources.IsUnlocked)
                .Select(source => "\n" + Guidance("RouteRewardMaterialSource").Format(material, sources.Description(source))));
        }
        if (target == CultivationStage.QiCondensation)
        {
            return stationPreparation + "\n" + Guidance("PillMaterials").Format(name, string.Join(", ",
                Ingredient(root, QiCondensingPill.GreenwoodRootCost), Ingredient(stone, QiCondensingPill.SpiritStoneCost)))
                + cursorIngredient + CursorHint(root, QiCondensingPill.GreenwoodRootCost)
                + CursorHint(stone, QiCondensingPill.SpiritStoneCost) + StoneSources(QiCondensingPill.SpiritStoneCost)
                + IngredientSource(root, QiCondensingPill.GreenwoodRootCost);
        }
        int slag = ModContent.ItemType<FurnaceSlagIron>();
        int StationCost(int type) => stationRecipe?.requiredItem.FirstOrDefault(i => i.type == type)?.stack ?? 0;
        int roots = FoundationPill.GreenwoodRootCost + StationCost(root);
        int stones = FoundationPill.SpiritStoneCost + StationCost(stone);
        int alternativeStones = FoundationPill.CoreRecipeStoneCost + StationCost(stone);
        string shared = string.Join(", ", Ingredient(root, roots),
            Ingredient(slag, FoundationPill.FurnaceSlagCost));
        int core = ModContent.ItemType<LowGradeSpiritCore>();
        string readyChoice = "";
        if (stationHint == "ReadyToCraftAtStation" && readyRecipes.Any(recipe => recipe.HasIngredient(core)))
        {
            var regular = readyRecipes.FirstOrDefault(recipe => !recipe.HasIngredient(core) && recipe.HasIngredient(stone));
            readyChoice = regular == null
                ? "\n" + Guidance("FoundationReadyWithCore").Format(Lang.GetItemNameValue(core))
                : "\n" + Guidance("FoundationReadyKeepCore").Format(
                    regular.requiredItem.First(item => item.type == stone).stack, Lang.GetItemNameValue(stone), Lang.GetItemNameValue(core));
        }
        string coreSource = "";
        bool needsCoreOption = Missing(stone, stones) > CursorCount(stone);
        bool hasCore = Missing(core, 1) <= CursorCount(core);
        int neededStones = hasCore ? alternativeStones : stones;
        if (needsCoreOption && !hasCore
            && ClassPathManual.BossMaterialGuidance(player, core) is string hint)
            coreSource = "\n" + hint;
        return stationPreparation + "\n" + Guidance(stationRecipe == null ? "PillMaterials" : "PillWithStation").Format(name, shared + ", " + Ingredient(stone, stones))
            + "\n" + Guidance(stationRecipe == null ? "PillAlternativeMaterials" : "CorePillWithStation").Format(shared + ", " + Ingredient(stone, alternativeStones)
                + ", " + Ingredient(core, 1)) + readyChoice + cursorIngredient
            + CursorHint(root, roots) + CursorHint(slag, FoundationPill.FurnaceSlagCost) + CursorHint(stone, neededStones)
            + (needsCoreOption ? CursorHint(core, 1) : "") + coreSource + StoneSources(neededStones)
            + IngredientSource(root, roots) + IngredientSource(slag, FoundationPill.FurnaceSlagCost);
    }

    internal static string RetryTokenGuidance(Player player, bool includeRecipe)
    {
        int token = ModContent.ItemType<TribulationTrainingToken>();
        if (CarriedCount(player, token, 1) > 0)
            return Guidance("RetryWithCarriedToken").Format(Lang.GetItemNameValue(token));
        if (HasLocalItemOnCursor(player, token))
            return Guidance("RetryWithCursorToken").Format(Lang.GetItemNameValue(token));

        if (!includeRecipe)
            return GuidanceValue("RetryTribulation");

        var observer = ModContent.GetInstance<TribulationObserver>();
        string tokenName = Lang.GetItemNameValue(token);
        string seller = TownLocation(player, observer.Type) is string location
            ? Guidance("ScrollShop").Format(Lang.GetNPCNameValue(observer.Type), location, tokenName)
            : CommissionHousing(observer, player);
        return Guidance("RetryCraftToken").Format(tokenName) + RecipeGuidance(token, player) + "\n" + seller;
    }

    internal static string GetNextGuidance(Player player, bool includeRetryDetails = true)
    {
        XianXiaPlayer cultivation = player.GetModPlayer<XianXiaPlayer>();
        string reputation = Guidance("SectReputation").Format(DownedBossSystem.SectReputation);

        if (cultivation.tribulationTimer > 0)
            return WithCommission(player, $"{reputation} {GuidanceValue("ActiveTribulation")}"
                + CultivationStatusText.ActiveTrialAdviceSuffix(cultivation));
        if (cultivation.CanRetryTribulation())
            return WithCommission(player, includeRetryDetails || cultivation.cultivationStage == CultivationStage.DaoSevering
                ? $"{reputation} {RetryTokenGuidance(player, includeRecipe: true)}" : reputation);
        if (cultivation.cultivationStage < CultivationStage.QiAwakening)
        {
            return WithCommission(player, $"{reputation} {GuidanceValue("AwakenQi")}");
        }

        if (!DownedBossSystem.DownedSpiritVeinWyrm)
        {
            return WithCommission(player, SummonGuidance<SpiritVeinIncense>(player, reputation, "SpiritVeinWyrm"));
        }

        if (cultivation.cultivationStage < CultivationStage.QiCondensation)
        {
            return WithCommission(player, $"{reputation} {GuidanceValue("QiCondensation")}");
        }

        if (!DownedBossSystem.DownedBosses.Contains("garden_warden"))
        {
            return WithCommission(player, SummonGuidance<SummonGardenBrokenKey>(player, reputation, "GardenWarden"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("black_furnace_iron_golem"))
        {
            return WithCommission(player, SummonGuidance<SummonOldFurnaceEmber>(player, reputation, "BlackFurnace"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("tribulation_cloud_avatar"))
        {
            return WithCommission(player, SummonGuidance<SummonThunderCallingJade>(player, reputation, "TribulationCloud"));
        }

        if (cultivation.cultivationStage < CultivationStage.Foundation)
            return WithCommission(player, $"{reputation} {GuidanceValue("Foundation")}");

        string worldFailure = CultivationRules.GetWorldFailure(CultivationStage.GoldenCore, Main.hardMode,
            NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length > 0)
            return WithCommission(player, $"{reputation} {Language.GetTextValue($"Mods.XianXia.Progression.{worldFailure}")}");

        if (!DownedBossSystem.DownedBosses.Contains("thunder_marsh_jiao"))
        {
            return WithCommission(player, SummonGuidance<SummonThunderCallingJadeThunderMarshJiao>(player, reputation, "ThunderJiao"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("abyssal_star_womb"))
        {
            return WithCommission(player, SummonGuidance<SummonStarAbyssMembrane>(player, reputation, "StarWomb"));
        }

        if (cultivation.cultivationStage < CultivationStage.GoldenCore)
        {
            return WithCommission(player, $"{reputation} {GuidanceValue("GoldenCore")}");
        }

        worldFailure = CultivationRules.GetWorldFailure(CultivationStage.NascentSoul, Main.hardMode,
            NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length > 0)
            return WithCommission(player, $"{reputation} {Language.GetTextValue($"Mods.XianXia.Progression.{worldFailure}")}");

        if (!DownedBossSystem.DownedBosses.Contains("formless_sword_soul"))
        {
            return WithCommission(player, SummonGuidance<SummonSectTrialToken>(player, reputation, "SwordSoul"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("greenwood_medicine_king_echo"))
        {
            return WithCommission(player, SummonGuidance<SummonSectTrialTokenGreenwoodMedicineKingEcho>(player, reputation, "MedicineKing"));
        }

        if (cultivation.cultivationStage < CultivationStage.NascentSoul)
        {
            return WithCommission(player, $"{reputation} {GuidanceValue("NascentSoul")}");
        }

        worldFailure = CultivationRules.GetWorldFailure(CultivationStage.SpiritSevering, Main.hardMode,
            NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length > 0)
            return WithCommission(player, $"{reputation} {Language.GetTextValue($"Mods.XianXia.Progression.{worldFailure}")}");

        if (!DownedBossSystem.DownedBosses.Contains("heaven_tablet_guardian"))
        {
            return WithCommission(player, SummonGuidance<SummonHeavenTabletRubbing>(player, reputation, "HeavenTablet"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("broken_heaven_inspector"))
        {
            return WithCommission(player, SummonGuidance<SummonHeavenTabletRubbingBrokenHeavenInspector>(player, reputation, "BrokenInspector"));
        }

        if (cultivation.cultivationStage < CultivationStage.SpiritSevering)
            return WithCommission(player, $"{reputation} {GuidanceValue("SpiritSevering")}");

        worldFailure = CultivationRules.GetWorldFailure(CultivationStage.Tribulation, Main.hardMode,
            NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length > 0)
            return WithCommission(player, $"{reputation} {Language.GetTextValue($"Mods.XianXia.Progression.{worldFailure}")}");

        if (cultivation.cultivationStage < CultivationStage.Tribulation)
        {
            return WithCommission(player, $"{reputation} {GuidanceValue("TribulationStage")}");
        }

        if (!DownedBossSystem.DownedBosses.Contains("moonbone_immortal"))
        {
            return WithCommission(player, SummonGuidance<SummonMoonboneRitualTalisman>(player, reputation, "MoonboneImmortal"));
        }

        if (!DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"))
        {
            return WithCommission(player, SummonGuidance<SummonMoonboneRitualTalismanOldHeavenDaoCore>(player, reputation, "OldHeavenCore"));
        }

        string objective = GuidanceValue(cultivation.cultivationStage < CultivationStage.DaoSevering ? "DaoSevering" : "Endgame");
        return WithCommission(player, $"{reputation} {objective}{RouteReadiness(player)}{RouteGuidance(DownedBossSystem.ChosenRoute, player)}");
    }

    internal static string RouteReadiness(Player player)
    {
        if (DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None) return "";
        string failure = EndgameRouteTransactions.PreviewRequirementFailure(player);
        if (failure.Length != 0) return "\n" + Language.GetTextValue(failure);

        int material = ModContent.ItemType<RouteMaterial>();
        bool IsRouteMaterial(Item item) => item != null && item.type == material && item.stack > 0;
        string hint = player.inventory.Take(10).Any(IsRouteMaterial) ? "RouteReady"
            : player.inventory.Skip(10).Take(48).Any(IsRouteMaterial) ? "RouteMoveMaterial"
            : HasLocalItemOnCursor(player, material) ? "RouteMaterialFromCursor" : "RouteNeedMaterial";
        return "\n" + Guidance(hint).Format(Lang.GetItemNameValue(material));
    }

    private static bool HasLocalItemOnCursor(Player player, int material) =>
        Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer
        && !Main.mouseItem.IsAir && Main.mouseItem.type == material;

    internal static string RouteMaterialSourceHint(Player player)
    {
        int material = ModContent.ItemType<RouteMaterial>();
        if (CarriedCount(player, material, 1) > 0 || HasLocalItemOnCursor(player, material))
            return "";
        string source = ClassPathManual.BossMaterialGuidance(player, material);
        return string.IsNullOrEmpty(source) ? "" : "\n" + source;
    }

    internal static string RouteGuidance(DownedBossSystem.EndgameRoute route, Player player = null)
    {
        if (route != DownedBossSystem.EndgameRoute.None)
            return "\n" + Guidance("CurrentRoute").Format(Language.GetTextValue(EndgameRouteTransactions.NameKey(route)))
                + RouteRewardGuidance(route, player);

        int altar = ModContent.ItemType<DaoSeveringAltar>();
        string altarName = Lang.GetItemNameValue(altar);
        int material = ModContent.ItemType<RouteMaterial>();
        string materialName = Lang.GetItemNameValue(material);
        string guidance = "\n";
        if (player == null || (CarriedCount(player, material, 1) == 0 && !HasLocalItemOnCursor(player, material)))
        {
            string specificSource = player == null ? "" : RouteMaterialSourceHint(player).TrimStart('\n');
            string source = specificSource.Length > 0 ? specificSource : Guidance("RouteMaterialSource").Format(materialName,
                Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>()),
                Lang.GetItemNameValue(ModContent.ItemType<OldHeavenDaoCoreBag>()));
            guidance += source + " ";
        }
        guidance += Guidance("ChooseRoute").Format(materialName, altarName);
        if (player != null && EndgameRouteTransactions.NearAltar(player))
            return guidance;
        if (player != null && CarriedCount(player, altar, 1) > 0)
            return guidance + "\n" + Guidance("PlaceCarriedRouteAltar").Format(altarName);

        return guidance + RouteAltarRecipeGuidance(player, altar, altarName);
    }

    private static bool HasSlottedRouteReward(Player player, int reward)
    {
        bool Matches(Item item) => !item.IsAir && item.type == reward;

        if (player.armor.Any(Matches))
            return true;

        using var playerContext = new Main.CurrentPlayerOverride(player);
        return ModContent.GetContent<ModAccessorySlot>()
            .Any(slot => Matches(slot.FunctionalItem) || Matches(slot.VanityItem));
    }

    internal static string RouteRewardGuidance(DownedBossSystem.EndgameRoute route, Player player)
    {
        if (player == null || route != DownedBossSystem.ChosenRoute)
            return "";

        int reward = route switch
        {
            DownedBossSystem.EndgameRoute.RebuildHeaven => ModContent.ItemType<RebuiltHeavenHeart>(),
            DownedBossSystem.EndgameRoute.SeverHeaven => ModContent.ItemType<SeveredHeavenEdge>(),
            DownedBossSystem.EndgameRoute.AcceptStarAbyss => ModContent.ItemType<StarAbyssPact>(),
            _ => 0
        };
        if (reward == 0 || CarriedCount(player, reward, 1) > 0 || HasSlottedRouteReward(player, reward))
            return "";
        if (!DownedBossSystem.OldHeavenDaoCoreDefeated)
            return "\n" + Guidance("RouteRewardCraftNeedsCore").Format(Lang.GetItemNameValue(reward),
                Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>()));
        if (HasLocalItemOnCursor(player, reward))
            return "\n" + Guidance("RouteRewardFromCursor").Format(Main.mouseItem.Name);

        int rewardStation = ModContent.TileType<DaoSeveringAltarTile>();
        int rewardStationItem = ModContent.ItemType<DaoSeveringAltar>();
        string rewardStationName = Lang.GetItemNameValue(rewardStationItem);
        string recipeText = FormatRecipe(reward, out Recipe rewardRecipe, allowMetConditions: true, stationOverride:
            (rewardStation, rewardStationName));
        if (rewardRecipe == null)
            return "";

        var requirements = rewardRecipe.requiredItem.GroupBy(item => item.type)
            .Select(group => (Type: group.Key, Count: group.Sum(item => item.stack))).ToArray();
        string progress = string.Join(", ", requirements.Select(group =>
            MaterialProgress(player, group.Type, group.Count)));
        string rewardName = Lang.GetItemNameValue(reward);
        string materials = recipeText + "\n" + Guidance("SummonMaterials").Format(rewardName, progress);
        string readiness = "";
        bool funded = requirements.All(group => CarriedCount(player, group.Type, group.Count) == group.Count);
        if (rewardRecipe.requiredTile.Count == 1 && funded)
        {
            bool nearby = player.adjTile[rewardStation];
            readiness = !nearby && CarriedCount(player, rewardStationItem, 1) > 0
                ? "\n" + Guidance("PlaceCarriedRewardAltar").Format(rewardName, rewardStationName)
                : CraftingStationGuidance(nearby, rewardName, rewardStationName);
            if (!nearby && CarriedCount(player, rewardStationItem, 1) == 0)
                readiness += RouteAltarRecipeGuidance(player, rewardStationItem, rewardStationName);
        }
        else if (!funded && requirements.Any(group => HasLocalItemOnCursor(player, group.Type))
            && requirements.All(group => CarriedCount(player, group.Type, group.Count)
                + (Main.mouseItem.type == group.Type ? Main.mouseItem.stack : 0) >= group.Count))
            return materials + "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name, rewardName);
        var bossSources = ModContent.GetInstance<BossRewardSources>();
        var enemySources = ModContent.GetInstance<MaterialDropSources>();
        string sources = "";
        foreach (var (type, count) in requirements)
        {
            if (CarriedCount(player, type, count) == count) continue;
            string name = Lang.GetItemNameValue(type);
            var bossDrops = bossSources.ForItem(type);
            foreach (int bag in bossDrops.Select(source => source.BagType).Where(bag => bag > 0).Distinct())
            {
                if (CarriedCount(player, bag, 1) > 0)
                    sources += "\n" + Guidance("RouteRewardCarriedBag").Format(name, Lang.GetItemNameValue(bag));
                else if (HasLocalItemOnCursor(player, bag))
                    sources += "\n" + Guidance("RouteRewardBagFromCursor").Format(name, Main.mouseItem.Name);
            }
            foreach (string source in bossDrops.Select(bossSources.Description)
                .Concat(enemySources.ForItem(type).Select(enemySources.Description)).Distinct())
                sources += "\n" + Guidance("RouteRewardMaterialSource").Format(name, source);
        }
        return materials + readiness + sources;
    }

    private static string RouteAltarRecipeGuidance(Player player, int altar, string altarName)
    {
        int furnace = ModContent.ItemType<HeavenFireFurnace>();
        int furnaceTile = ModContent.TileType<HeavenFireFurnaceTile>();
        string furnaceName = Lang.GetItemNameValue(furnace);
        string guidance = FormatRecipe(altar, out _, stationOverride: (furnaceTile, furnaceName));
        if (player != null && player.adjTile[furnaceTile])
            return guidance;
        if (player != null && CarriedCount(player, furnace, 1) > 0)
            return guidance + "\n" + Guidance("PlaceCarriedRouteFurnace").Format(furnaceName, altarName);

        return guidance
            + FormatRecipe(furnace, out _, stationOverride: (TileID.MythrilAnvil, Language.GetTextValue("Mods.XianXia.RecipeGroups.HardmodeAnvil")));
    }

    private static string SummonGuidance<T>(Player player, string reputation, string objective) where T : CultivationBossSummonItem
    {
        var summon = ModContent.GetInstance<T>();
        var failure = BossSummonTransactions.PreviewEligibilityFailure(player, summon, out bool encounterActive);
        if (encounterActive)
            return $"{reputation} {Lang.GetNPCNameValue(summon.BossType)}\n{failure}";

        string requirement = $"{reputation} {GuidanceValue(objective)}" + (failure == null ? "" : "\n" + failure);
        bool carried = CarriedCount(player, summon.Type, 1) > 0;
        bool onCursor = !carried && HasLocalItemOnCursor(player, summon.Type);
        if (!carried && !onCursor)
            return requirement + RecipeGuidance(summon.Type, player);
        string hint = onCursor ? "SummonFromCursor"
            : player.inventory.Take(10).Any(item => !item.IsAir && item.type == summon.Type) ? "CarriedSummon" : "MoveCarriedSummon";
        return requirement + "\n" + Guidance(hint).Format(Lang.GetItemNameValue(summon.Type))
            + (failure == null ? "" : ArenaRecipeGuidance(summon.Type, player));
    }

    internal static string RecipeGuidance(int itemType, Player player = null)
    {
        string result = FormatRecipe(itemType, out Recipe recipe);
        if (recipe == null) return result;
        bool showMaterials = player != null && recipe.createItem.ModItem is (CultivationBossSummonItem or TribulationTrainingToken)
            && !recipe.acceptedGroups.Any();
        var materials = recipe.requiredItem.Select(item => (Type: item.type, Count: item.stack));
        Item component = recipe.requiredItem.FirstOrDefault(item => BossSummonMaterialRecipes.IsCraftableComponent(item.type));
        int missingComponentType = 0;
        bool componentOnCursor = false;
        Recipe nextRecipe = recipe;
        if (component != null)
        {
            string componentGuide = FormatRecipe(component.type, out Recipe componentRecipe);
            int required = recipe.requiredItem.Where(item => item.type == component.type).Sum(item => item.stack);
            int missing = showMaterials ? required - CarriedCount(player, component.type, required) : required;
            componentOnCursor = showMaterials && missing > 0 && HasLocalItemOnCursor(player, component.type)
                && Main.mouseItem.stack >= missing;
            if (componentOnCursor)
                result += "\n" + Guidance("SummonComponentFromCursor").Format(Main.mouseItem.Name, Lang.GetItemNameValue(itemType));
            else if (missing > 0)
                result += componentGuide;
            if (showMaterials && !componentOnCursor && componentRecipe != null && componentRecipe.createItem.stack > 0
                && !componentRecipe.acceptedGroups.Any() && missing > 0)
            {
                missingComponentType = component.type;
                nextRecipe = componentRecipe;
                int batches = 1 + (missing - 1) / componentRecipe.createItem.stack;
                result += "\n" + Guidance("SummonComponentBatches").Format(
                    Lang.GetItemNameValue(component.type), required - missing, required, batches);
                materials = materials.Where(material => material.Type != component.type).Concat(
                    componentRecipe.requiredItem.Select(item => (Type: item.type, Count: item.stack * batches)));
            }
        }
        if (showMaterials)
        {
            var requirements = materials.GroupBy(ingredient => ingredient.Type).ToArray();
            string progress = string.Join(", ", requirements.Select(group =>
                MaterialProgress(player, group.Key, group.Sum(ingredient => ingredient.Count))));
            result += "\n" + Guidance("SummonMaterials").Format(Lang.GetItemNameValue(itemType), progress);
            int cursorType = Main.mouseItem.type;
            if (!componentOnCursor && HasLocalItemOnCursor(player, cursorType))
            {
                var deficits = requirements.Select(group =>
                {
                    int required = group.Sum(ingredient => ingredient.Count);
                    return (Type: group.Key, Count: required - CarriedCount(player, group.Key, required));
                }).Where(group => group.Count > 0).ToArray();
                if (deficits.Length == 1 && deficits[0].Type == cursorType && deficits[0].Count <= Main.mouseItem.stack)
                    return result + "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name,
                        Lang.GetItemNameValue(nextRecipe.createItem.type)) + ArenaRecipeGuidance(itemType, player);
            }
            var missingMaterials = new HashSet<int>();
            foreach (var group in requirements)
            {
                int required = group.Sum(ingredient => ingredient.Count);
                if (CarriedCount(player, group.Key, required) == required) continue;
                missingMaterials.Add(group.Key);
                if (group.Key == ModContent.ItemType<LowGradeSpiritStone>())
                    foreach (var (_, text) in ModContent.GetInstance<MaterialDropSources>().SpiritStoneSourceHints())
                        result += "\n" + text;
                else if (group.Key == ModContent.ItemType<SpiritGel>())
                {
                    result += "\n" + SpiritGelSourceHint(group.Key);
                    int crate = ModContent.ItemType<SpiritVeinFishingCrate>();
                    if (CarriedCount(player, crate, 1) > 0)
                        result += "\n" + Guidance("SpiritGelOpenCrate").Format(Lang.GetItemNameValue(crate), Lang.GetItemNameValue(group.Key));
                    else if (!HasLocalItemOnCursor(player, crate))
                    {
                        string overlap = SpiritVeinFishingOverlap(player, crate);
                        result += "\n" + (overlap.Length > 0 ? overlap
                            : Guidance(Main.notTheBeesWorld ? "SpiritGelHoneyFishingSource" : "SpiritGelFishingSource").Format(
                                Lang.GetItemNameValue(crate), ModContent.GetInstance<ShallowSpiritVeinsBiome>().DisplayName.Value));
                    }
                }
                else if (group.Key == ItemID.Cloud)
                    result += "\n" + Guidance("CloudSource").Format(Lang.GetItemNameValue(group.Key));
                else if (group.Key == ModContent.ItemType<GreenwoodRoot>())
                    result += "\n" + Guidance("GreenwoodRootSource").Format(Lang.GetItemNameValue(group.Key),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.HerbGardenVineSpirit>()));
                else if (group.Key == ModContent.ItemType<FurnaceSlagIron>())
                    result += "\n" + Guidance("FurnaceSlagSource").Format(Lang.GetItemNameValue(group.Key),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.FurnaceAshGolem>()),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.IronShardSpirit>()));
                else if (group.Key == ModContent.ItemType<StarEclipseCrystal>())
                    result += "\n" + Guidance("StarCrystalSource").Format(Lang.GetItemNameValue(group.Key),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.StarEclipsedCultivator>()),
                        CultivationStatusText.NaturalTileName<global::XianXia.Content.Tiles.StarAbyssCrystalTile>());
                else if (group.Key == ModContent.ItemType<HeavenDaoFragment>())
                    result += "\n" + Guidance("HeavenFragmentSource").Format(Lang.GetItemNameValue(group.Key),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.CelestialPuppet>()),
                        CultivationStatusText.NaturalTileName<global::XianXia.Content.Tiles.FallenHeavenJadeTile>());
                else if (group.Key == ModContent.ItemType<Moonbone>())
                    result += "\n" + Guidance("MoonboneSource").Format(Lang.GetItemNameValue(group.Key),
                        Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.MoonboneCultivator>()),
                        CultivationStatusText.NaturalTileName<global::XianXia.Content.Tiles.MoonboneTile>())
                        + "\n" + CultivationStatusText.MoonboneFishingHint();
            }
            if (missingMaterials.Count == 0 && nextRecipe.requiredTile.Count == 1)
            {
                int tile = nextRecipe.requiredTile[0];
                string station = GuidanceValue(tile == TileID.WorkBenches ? "WorkBench" : "DemonAltar");
                string nextItem = Lang.GetItemNameValue(nextRecipe.createItem.type);
                string placement = tile == TileID.WorkBenches ? WorkbenchPlacementGuidance(player, nextItem) : "";
                result += placement.Length != 0 ? placement : CraftingStationGuidance(player.adjTile[tile], nextItem, station);
            }
            foreach (var (biome, crate) in CultivationFishingRules.CrateSites())
            {
                int material = crate.BiomeMaterialType;
                if (material != missingComponentType && !missingMaterials.Contains(material))
                    continue;
                string materialName = Lang.GetItemNameValue(material);
                string crateName = Lang.GetItemNameValue(crate.Type);
                bool carried = CarriedCount(player, crate.Type, 1) > 0;
                bool onCursor = !carried && HasLocalItemOnCursor(player, crate.Type);
                if (!crate.CanRightClick())
                {
                    if (carried || onCursor)
                        result += "\n" + Guidance(onCursor ? "SummonMaterialLockedCursorCrate" : "SummonMaterialLockedCrate")
                            .Format(materialName, crateName, crate.OpeningStatusText());
                    continue;
                }
                result += "\n" + (carried
                    ? Guidance("SummonMaterialCarriedCrate").Format(materialName, crateName)
                    : onCursor ? Guidance("SummonMaterialCursorCrate").Format(materialName, crateName)
                    : Guidance("SummonMaterialCrate").Format(materialName, crateName, biome.DisplayName.Value));
            }
            int trialToken = ModContent.ItemType<SectTrialToken>();
            if (recipe.requiredItem.Any(ingredient => ingredient.type == trialToken) && CarriedCount(player, trialToken, 1) == 0)
            {
                result += "\n" + Guidance("TrialTokenSources").Format(
                    Lang.GetItemNameValue(trialToken),
                    Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Town.ArchiveScrollSpirit>()),
                    CultivationStatusText.StageName(CultivationStage.GoldenCore),
                    Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.ScriptureArchiveEcho>()),
                    Lang.GetNPCNameValue(ModContent.NPCType<global::XianXia.Content.NPCs.Enemies.ObsessedSwordCultivator>()));
            }
        }
        return result + ArenaRecipeGuidance(itemType, player);
    }

    internal static string ArenaRecipeGuidance(int summonType, Player player = null)
    {
        (int Block, int Tiles, bool AlreadyInBiome, System.Func<Player, int> CountNearby) arena = summonType switch
        {
            var id when id == ModContent.ItemType<SpiritVeinIncense>() =>
                (ModContent.ItemType<SpiritVeinBiomeBlock>(), ShallowSpiritVeinsBiome.RequiredTiles, player?.InModBiome<ShallowSpiritVeinsBiome>() == true, ShallowSpiritVeinsBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonGardenBrokenKey>() || id == ModContent.ItemType<SummonSectTrialTokenGreenwoodMedicineKingEcho>() =>
                (ModContent.ItemType<GreenwoodBiomeBlock>(), GreenwoodHerbGardenBiome.RequiredTiles, player?.InModBiome<GreenwoodHerbGardenBiome>() == true, GreenwoodHerbGardenBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonOldFurnaceEmber>() =>
                (ModContent.ItemType<FurnaceBiomeBlock>(), SunkenFurnaceVeinBiome.RequiredTiles, player?.InModBiome<SunkenFurnaceVeinBiome>() == true, SunkenFurnaceVeinBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonThunderCallingJade>() || id == ModContent.ItemType<SummonThunderCallingJadeThunderMarshJiao>() =>
                (ModContent.ItemType<ThunderBiomeBlock>(), ThunderMarshCloudsBiome.RequiredTiles, player?.InModBiome<ThunderMarshCloudsBiome>() == true, ThunderMarshCloudsBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonStarAbyssMembrane>() =>
                (ModContent.ItemType<StarAbyssBiomeBlock>(), StarAbyssRiftBiome.RequiredTiles, player?.InModBiome<StarAbyssRiftBiome>() == true, StarAbyssRiftBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonSectTrialToken>() =>
                (ModContent.ItemType<SectRuinBiomeBlock>(), TenThousandSectsRuinsBiome.RequiredTiles, player?.InModBiome<TenThousandSectsRuinsBiome>() == true, TenThousandSectsRuinsBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonHeavenTabletRubbing>() || id == ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>() =>
                (ModContent.ItemType<FallenHeavenBiomeBlock>(), FallenHeavenPalaceBiome.RequiredTiles, player?.InModBiome<FallenHeavenPalaceBiome>() == true, FallenHeavenPalaceBiome.CountNearbyTiles),
            var id when id == ModContent.ItemType<SummonMoonboneRitualTalisman>() || id == ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>() =>
                (ModContent.ItemType<MoonboneBiomeBlock>(), MoonboneAbyssBiome.RequiredTiles, player?.InModBiome<MoonboneAbyssBiome>() == true, MoonboneAbyssBiome.CountNearbyTiles),
            _ => (0, 0, false, null)
        };
        var (block, tiles, alreadyInBiome, countNearby) = arena;
        bool canReadCounts = player != null && (Main.netMode == NetmodeID.Server || player.whoAmI == Main.myPlayer);
        if (block == 0 || alreadyInBiome && !canReadCounts) return "";
        string name = Lang.GetItemNameValue(block);
        int nearby = canReadCounts ? countNearby(player) : 0;
        if (nearby >= tiles) return "";
        int needed = tiles - nearby;
        int carried = player == null ? 0 : CarriedCount(player, block, needed);
        string siteProgress = nearby > 0
            ? "\n" + Guidance("ArtificialArenaNearby").Format(nearby, tiles, needed, name) : "";
        if (carried == needed)
            return siteProgress + "\n" + (nearby > 0
                ? Guidance("ArtificialArenaFinish").Format(name, needed)
                : Guidance("ArtificialArenaCarried").Format(name, tiles));
        int cursorBlocks = player != null && HasLocalItemOnCursor(player, block) ? Main.mouseItem.stack : 0;
        if (cursorBlocks >= needed - carried)
            return siteProgress + "\n" + Guidance("ArtificialArenaBlocksFromCursor").Format(name, needed);
        if (cursorBlocks > 0)
        {
            carried += cursorBlocks;
            siteProgress += "\n" + Guidance("ArtificialArenaMovePartial").Format(name, cursorBlocks);
        }

        string recipe = FormatRecipe(block, out Recipe found, allowMetConditions: true);
        if (found == null)
            return ItemLoader.GetItem(block) is ConstructedBiomeBlock { UnmetCraftingGate: { } gate }
                ? siteProgress + "\n" + Guidance("ArtificialArenaRecipeLocked").Format(name, gate.Description.Value)
                : cursorBlocks > 0 ? siteProgress : "";
        int amount = found.createItem.stack;
        int batches = (needed - carried + amount - 1) / amount;
        string hint = nearby > 0
            ? Guidance("ArtificialArenaNearbyCraft").Format(carried, batches, amount)
            : carried == 0 ? Guidance("ArtificialArena").Format(name, tiles, batches, amount)
            : Guidance("ArtificialArenaPartial").Format(name, tiles, carried, batches, amount);
        string total = batches > 1
            ? "\n" + Guidance("ArtificialArenaMaterials").Format(string.Join(", ",
                found.requiredItem.Select(item => FormatIngredient(found, item, batches))))
            : "";
        string inventory = "";
        if (player != null && !found.acceptedGroups.Any())
        {
            var needs = found.requiredItem.GroupBy(item => item.type)
                .Select(group => (Type: group.Key, Required: group.Sum(item => item.stack) * batches))
                .Select(entry => (entry.Type, entry.Required, Carried: CarriedCount(player, entry.Type, entry.Required)))
                .ToArray();
            var missing = needs.Where(entry => entry.Carried < entry.Required).ToArray();
            if (missing.Length > 0)
            {
                inventory = "\n" + Guidance("ArtificialArenaInventory").Format(string.Join(", ", missing.Select(entry =>
                    $"{Lang.GetItemNameValue(entry.Type)} {entry.Carried}/{entry.Required}")));
                if (missing.Length == 1 && HasLocalItemOnCursor(player, missing[0].Type)
                    && Main.mouseItem.stack >= missing[0].Required - missing[0].Carried)
                    inventory += "\n" + Guidance("RecipeIngredientFromCursor").Format(Main.mouseItem.Name, name);
                else if (Main.notTheBeesWorld && missing.Any(entry => entry.Type == ItemID.StoneBlock))
                    inventory += "\n" + HoneyWorldConstructionRecipes.StoneSource();
            }
            else
            {
                bool workBench = found.HasTile(TileID.WorkBenches);
                int tile = workBench ? TileID.WorkBenches : TileID.DemonAltar;
                string station = GuidanceValue(workBench ? "WorkBench" : "DemonAltar");
                string readiness = player.adjTile[tile] ? "ReadyToCraftAtStation" : "ArtificialArenaNeedsStation";
                string placement = workBench ? WorkbenchPlacementGuidance(player, name) : "";
                inventory = placement.Length != 0 ? placement : "\n" + Guidance(readiness).Format(station, name);
            }
        }
        return siteProgress + "\n" + hint + recipe + total + inventory;
    }

    private static string FormatRecipe(int itemType, out Recipe found, bool allowMetConditions = false,
        (int Tile, string Name)? stationOverride = null)
    {
        found = null;
        for (int i = 0; i < Recipe.numRecipes; i++) {
            Recipe recipe = Main.recipe[i];
            if (recipe.Disabled || recipe.createItem.type != itemType
                || (recipe.Conditions.Count != 0 && (!allowMetConditions || !recipe.Conditions.All(condition => condition.IsMet())))) continue;
            string station;
            if (stationOverride is { } requested) {
                if (!recipe.HasTile(requested.Tile)) continue;
                station = requested.Name;
            }
            else if (recipe.HasTile(TileID.WorkBenches)) station = GuidanceValue("WorkBench");
            else if (recipe.HasTile(TileID.DemonAltar)) station = GuidanceValue("DemonAltar");
            else continue;
            found = recipe;
            var ingredients = recipe.requiredItem.Select(item => FormatIngredient(recipe, item, 1));
            return "\n" + Guidance("Recipe").Format(Lang.GetItemNameValue(itemType), string.Join(", ", ingredients), station);
        }
        return "";
    }

    private static string MaterialProgress(Player player, int type, int required) =>
        $"{Lang.GetItemNameValue(type)} {CarriedCount(player, type, required)}/{required}";

    private static string WorkbenchPlacementGuidance(Player player, string itemName, string placementKey = "TalismanPlaceWorkbench")
    {
        if (player.adjTile[TileID.WorkBenches]) return "";

        static bool IsWorkbench(Item item) => !item.IsAir && item.createTile == TileID.WorkBenches;
        Item carried = player.inventory.Take(58).FirstOrDefault(IsWorkbench);
        if (carried != null)
            return "\n" + Guidance(placementKey).Format(carried.Name, itemName);
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer && IsWorkbench(Main.mouseItem))
            return "\n" + Guidance("PlaceWorkbenchFromCursor").Format(Main.mouseItem.Name, itemName);
        return "";
    }

    private static string CraftingStationGuidance(bool nearby, string itemName, string stationName) =>
        "\n" + Guidance(nearby ? "SummonMaterialsAtStation" : "SummonMaterialsNeedStation").Format(itemName, stationName);

    private static string FormatIngredient(Recipe recipe, Item item, int batches)
    {
        string name = recipe.ProcessGroupsForText(item.type, out string groupName)
            ? groupName : Lang.GetItemNameValue(item.type);
        return $"{name} ×{item.stack * batches}";
    }

    private static string WithCommission(Player player, string guidance)
    {
        return $"{guidance} {GetCommissionGuidance(player)}";
    }

    private static string TownLocation(Player player, int type)
    {
        static bool InWorld(Vector2 center) => center.X >= 0f && center.X < Main.maxTilesX * 16f
            && center.Y >= 0f && center.Y < Main.maxTilesY * 16f;

        if (player == null || !InWorld(player.Center) || Main.npc is not { } residents) return null;
        NPC contact = null;
        float bestDistance = float.PositiveInfinity;
        for (int slot = 0; slot < Main.maxNPCs && slot < residents.Length; slot++) {
            if (residents[slot] is not { active: true, townNPC: true, life: > 0 } resident
                || resident.type != type || !InWorld(resident.Center)) continue;
            float distance = Vector2.DistanceSquared(player.Center, resident.Center);
            if (distance >= bestDistance) continue;
            contact = resident;
            bestDistance = distance;
        }
        return contact == null ? null : NearbySupplyGuide.RelativeLocation(
            player.Center.ToTileCoordinates(), contact.Center.ToTileCoordinates());
    }

    internal static string CommissionHousing(ModNPC town, Player viewer = null)
    {
        if (town is not CultivationTownNPC resident) return "";
        string name = Lang.GetNPCNameValue(town.Type);
        if (viewer != null && (resident.CanMoveInFor(viewer) || resident.CanTownNPCSpawn(0)))
            return Guidance("CommissionHousingReady").Format(name);
        var (stage, item, boss) = resident.MoveInRequirements;
        if (boss == null)
            return Guidance("CommissionStageOrItem").Format(name, CultivationStatusText.StageName(stage.Value),
                Lang.GetItemNameValue(item));
        string bossName = Language.GetTextValue(CultivationBossNames.DisplayKey(boss));
        return stage.HasValue
            ? Guidance("CommissionStageOrBoss").Format(name, CultivationStatusText.StageName(stage.Value), bossName)
            : Guidance("CommissionBossOrItem").Format(name, bossName, Lang.GetItemNameValue(item));
    }

    private static string GetCommissionGuidance(Player player)
    {
        var (claimed, total) = DownedBossSystem.CommissionProgress;
        string pending = PendingCommissionGuidance(player);
        if (claimed == total)
            return Guidance("CommissionAllClaimed").Format(total) + pending;

        string next = CultivationTownNPC.InitialCommissionLedgerGuidance(player, out string contact);
        string blockedFollowup = null;
        if (next.Length == 0)
            next = FollowupCommissions.LedgerGuidance(player, out contact, out blockedFollowup);
        if (next.Length == 0)
            next = GuidanceValue("CommissionNoneReady");
        if (contact == null)
        {
            string locked = CultivationTownNPC.NextLockedInitialCommission(player, out contact);
            if (locked.Length > 0)
                next += "\n" + locked;
            else
                contact = blockedFollowup;
        }
        if (contact != null && ModContent.GetInstance<SectLedger>().Mod.TryFind<ModNPC>(contact, out var town))
            next += "\n" + (TownLocation(player, town.Type) is string location
                ? Guidance("CommissionLocation").Format(Lang.GetNPCNameValue(town.Type), location)
                : CommissionHousing(town, player));
        return Guidance("CommissionProgress").Format(claimed, total) + "\n" + next + pending;
    }

    private static string PendingCommissionGuidance(Player player)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player is not { active: true, dead: false, ghost: false }
            || player.whoAmI != Main.myPlayer)
            return "";
        var rewards = player.GetModPlayer<CommissionRewardPlayer>().PendingRewards;
        return rewards.Count == 0 ? "" : "\n" + Guidance("CommissionPendingInventory").Format(
            CommissionRewards.Describe(rewards.Select(item => (item.type, item.stack)).ToArray()).ToString());
    }

    private static LocalizedText Guidance(string key)
    {
        return ModContent.GetInstance<SectLedger>().GetLocalization($"Guidance.{key}");
    }

    private static string GuidanceValue(string key)
    {
        string boss = key switch {
            "SpiritVeinWyrm" => "SpiritVeinWyrm", "GardenWarden" => "GardenWarden",
            "BlackFurnace" => "BlackFurnaceIronGolem", "TribulationCloud" => "TribulationCloudAvatar",
            "ThunderJiao" => "ThunderMarshJiao", "StarWomb" => "AbyssalStarWomb",
            "SwordSoul" => "FormlessSwordSoul", "MedicineKing" => "GreenwoodMedicineKingEcho",
            "HeavenTablet" => "HeavenTabletGuardian", "BrokenInspector" => "BrokenHeavenInspector",
            "MoonboneImmortal" => "MoonboneImmortal", "OldHeavenCore" => "OldHeavenDaoCore", _ => null
        };
        return boss == null ? Guidance(key).Value : Guidance(key).Format(Language.GetTextValue("Mods.XianXia.NPCs." + boss + ".DisplayName"));
    }
}
