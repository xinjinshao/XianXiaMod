using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCalamityRecipes(Action<bool, string> check, bool requireAllEssences = false)
    {
        AuditSpiritStoneShimmerEligibility(check);
        var ingredientTooltips = ModContent.GetInstance<CalamityEssenceTooltips>();
        string[] essenceNames = ["EssenceofEleum", "EssenceofHavoc", "EssenceofSunlight"];
        bool calamityLoaded = ModLoader.TryGetMod("CalamityMod", out var calamity);
        if (requireAllEssences)
        {
            foreach (string name in essenceNames)
                check(calamityLoaded && calamity.TryFind<ModItem>(name, out _),
                    $"native Calamity recipe matrix has the required ingredient: {name}");
        }
        int stoneType = ModContent.ItemType<LowGradeSpiritStone>();
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled).ToArray();
        foreach (var (output, station, material, materialCount, stoneCount) in new[] {
            (ModContent.ItemType<QiDrawingTalisman>(), TileID.WorkBenches, ModContent.ItemType<SpiritGel>(),
                QiDrawingTalisman.SpiritGelCost, QiDrawingTalisman.SpiritStoneCost),
            (ModContent.ItemType<QiCondensingPill>(), ModContent.TileType<EarthClayFurnaceTile>(),
                ModContent.ItemType<GreenwoodRoot>(), QiCondensingPill.GreenwoodRootCost, QiCondensingPill.SpiritStoneCost),
        }) {
            check(recipes.Any(recipe => recipe.createItem.type == output && recipe.requiredTile.Contains(station)
                && recipe.requiredItem.Count == 2
                && recipe.requiredItem.Any(ingredient => ingredient.type == stoneType && ingredient.stack == stoneCount)
                && recipe.requiredItem.Any(ingredient => ingredient.type == material && ingredient.stack == materialCount)),
                $"native standalone progression recipe remains registered in this compatibility mode: {ItemLoader.GetItem(output).Name}");
        }
        var sourceLines = new System.Collections.Generic.List<TooltipLine>();
        new Item(stoneType).ModItem.ModifyTooltips(sourceLines);
        string crateName = Lang.GetItemNameValue(ModContent.ItemType<global::XianXia.Content.Items.Fishing.SpiritVeinFishingCrate>());
        check(sourceLines.Count(line => line.Name == "SpiritVeinFishingSource"
            && line.Text.Contains(crateName) && !line.Text.Contains("Mods.XianXia.") && !line.Text.Contains("{0}")) == 1,
            "native spirit stone names the registered fishing crate through the localized source tooltip");
        if (!ModContent.GetInstance<XianXiaConfig>().EnableSoftCompatibilityHooks || !calamityLoaded) {
            check(CalamityRecipeSystem.RegisteredRecipeCount == 0, "native standalone or disabled compatibility has no registered Calamity bridge recipes");
            var stone = new Item(stoneType);
            var lines = new System.Collections.Generic.List<TooltipLine>(); stone.ModItem.ModifyTooltips(lines);
            check(CalamityRecipeSystem.GetSourceHint().Length == 0 && lines.All(line => line.Name != "CalamitySource"),
                "native standalone spirit stone does not advertise unavailable optional recipes");
            lines.Clear();
            ingredientTooltips.ModifyTooltips(stone, lines);
            check(lines.Count == 0, "native standalone bridge leaves item tooltips alone");
            if (calamityLoaded)
            {
                int resolved = 0;
                foreach (string name in essenceNames)
                {
                    if (!calamity.TryFind<ModItem>(name, out var essence)) continue;
                    resolved++;
                    check(!Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled
                        && recipe.createItem.type == stoneType && recipe.requiredItem.Any(item => item.type == essence.Type)),
                        $"native disabled compatibility has no active conversion from {name} to spirit stones");
                    lines.Clear();
                    ingredientTooltips.ModifyTooltips(new Item(essence.Type), lines);
                    check(lines.Count == 0, $"native disabled compatibility hides the XianXia conversion tooltip on {name}");
                }
                check(resolved > 0, "native disabled compatibility was tested with a supported Calamity ingredient");
            }
            return;
        }
        int found = 0;
        foreach (string name in essenceNames) {
            if (!calamity.TryFind<ModItem>(name, out var item)) continue;
            found++;
            Recipe bridge = Main.recipe.Take(Recipe.numRecipes).SingleOrDefault(recipe => !recipe.Disabled
                && recipe.createItem.type == stoneType && recipe.createItem.stack == CalamityRecipeSystem.StonesPerEssence
                && recipe.requiredItem.Count == 1
                && recipe.requiredItem[0].type == item.Type && recipe.requiredItem[0].stack == 1
                && recipe.requiredTile.Count == 1 && recipe.requiredTile[0] == ModContent.TileType<AlchemyCauldronTile>()
                && recipe.Conditions.Count == 1 && recipe.Conditions.Contains(Condition.Hardmode)
                && recipe.DecraftDisabled);
            check(bridge != null, "native present Calamity material has the expected registered one-way Hardmode bridge recipe");
            AuditCalamityCrafting(check, bridge!, item);
            var lines = new System.Collections.Generic.List<TooltipLine>();
            ingredientTooltips.ModifyTooltips(new Item(item.Type), lines);
            string cauldronName = Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Stations.AlchemyCauldron>());
            check(lines.Any(line => line.Name == "CalamityEssenceConversion"
                    && line.Text.Contains(Lang.GetItemNameValue(bridge!.createItem.type)) && line.Text.Contains(cauldronName))
                && lines.Any(line => line.Name == "CalamityEssenceWorldGate") == !Condition.Hardmode.IsMet(),
                "native present Calamity material advertises its registered recipe and current Hardmode gate");
            string source = CalamityRecipeSystem.GetSourceHint();
            check(source.EndsWith(CalamityRecipeSystem.HardmodeHint, StringComparison.Ordinal) == !Condition.Hardmode.IsMet(),
                "native spirit stone source matches the current Hardmode lock");
            check(source.Contains(Lang.GetItemNameValue(item.Type)) && source.Contains(cauldronName)
                && source.Contains(Lang.GetItemNameValue(bridge!.createItem.type)),
                "native spirit stone source names the registered essence, output and station");
        }
        check(CalamityRecipeSystem.RegisteredRecipeCount == found, "native Calamity recipe status matches successfully resolved optional items");
    }

    private static void AuditCalamityCrafting(Action<bool, string> check, Recipe recipe, ModItem essence)
    {
        int x = Main.maxTilesX / 2;
        const int y = 30;
        var tiles = new AuditTileSnapshot[11, 7];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 5, y + dy - 4]);
        Player player = Main.player[0];
        Item cursor = Main.mouseItem;
        var available = (int[])Main.availableRecipe.Clone();
        int count = Main.numAvailableRecipes, focus = Main.focusRecipe, mode = Main.netMode, local = Main.myPlayer;
        int stackSplit = Main.stackSplit;
        bool showItemText = Main.showItemText;
        var random = Main.rand;
        bool hardmode = Main.hardMode, mouseLeft = Main.mouseLeft, mouseLeftRelease = Main.mouseLeftRelease;
        try
        {
            var actor = new Player { whoAmI = 0, active = true, Center = new Vector2(x * 16, y * 16) };
            Main.player[0] = actor;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.mouseItem = new Item();
            Main.showItemText = false;
            Main.stackSplit = 0;
            Main.rand = new Terraria.Utilities.UnifiedRandom(420);
            actor.inventory[0] = new Item(essence.Type);
            var station = ModContent.GetInstance<AlchemyCauldronTile>();
            int cauldron = station.Type;
            bool IsAvailable()
            {
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
            }

            for (int dx = 0; dx < tiles.GetLength(0); dx++)
                for (int dy = 0; dy < tiles.GetLength(1); dy++)
                    Main.tile[x + dx - 5, y + dy - 4].ClearEverything();
            for (int dx = 0; dx < 2; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            Main.hardMode = true;
            actor.AdjTiles();
            check(!actor.adjTile[cauldron] && !IsAvailable(), $"native Hardmode essence exchange requires the cauldron nearby: {essence.Name}");

            WorldGen.PlaceObject(x, y, cauldron);
            actor.AdjTiles();
            check(actor.adjTile[cauldron] && Enumerable.Range(0, 2).All(dx => Enumerable.Range(0, 2).All(dy =>
            {
                int tileX = x + dx, tileY = y - 1 + dy;
                Tile cell = Main.tile[tileX, tileY];
                int width = 16, offset = 0, height = 16;
                short frameX = cell.TileFrameX, frameY = cell.TileFrameY;
                station.SetDrawPositions(tileX, tileY, ref width, ref offset, ref height, ref frameX, ref frameY);
                return cell.HasTile && cell.TileType == cauldron && cell.TileFrameX == dx * 18 && cell.TileFrameY == dy * 18
                    && frameX == dx * 16 && frameY == dy * 16;
            })), $"native cauldron retains stored frames, maps the texture and registers adjacency: {essence.Name}");
            Main.hardMode = false;
            check(!IsAvailable() && CalamityRecipeSystem.GetSourceHint().EndsWith(CalamityRecipeSystem.HardmodeHint, StringComparison.Ordinal),
                $"native pre-Hardmode cauldron refuses the essence exchange and shows the lock: {essence.Name}");
            Main.hardMode = true;
            check(!CalamityRecipeSystem.GetSourceHint().EndsWith(CalamityRecipeSystem.HardmodeHint, StringComparison.Ordinal),
                $"native Hardmode spirit stone no longer displays the locked hint: {essence.Name}");
            check(IsAvailable(), $"native Hardmode cauldron lists the essence exchange: {essence.Name}");
            actor.inventory[0] = new Item(ItemID.DirtBlock, 1);
            check(!IsAvailable(), $"native essence exchange does not accept an unrelated item at the cauldron: {essence.Name}");
            actor.inventory[0] = new Item(essence.Type);
            check(IsAvailable(), $"native essence exchange returns when the correct input is restored: {essence.Name}");
            Main.CraftItem(recipe);
            check(actor.inventory[0].IsAir && Main.mouseItem.type == recipe.createItem.type
                && Main.mouseItem.stack == CalamityRecipeSystem.StonesPerEssence,
                $"native essence exchange consumes one input and creates exactly eight stones: {essence.Name}");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 1);
            check(Main.mouseItem.IsAir && actor.inventory[1].type == recipe.createItem.type
                && actor.inventory[1].stack == CalamityRecipeSystem.StonesPerEssence && !IsAvailable(),
                $"native essence exchange delivers the stones and cannot repeat without another input: {essence.Name}");
            actor.inventory[0] = new Item(essence.Type);
            WorldGen.KillTile(x + 1, y - 1, noItem: true);
            actor.AdjTiles();
            check(!actor.adjTile[cauldron] && !IsAvailable() && actor.inventory[0].stack == 1,
                $"native cauldron removal hides the exchange despite having another essence: {essence.Name}");
            AuditCalamityResale(check, actor, essence.Name);
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
                for (int dy = 0; dy < tiles.GetLength(1); dy++)
                    tiles[dx, dy].Restore(Main.tile[x + dx - 5, y + dy - 4]);
            Main.player[0] = player;
            Main.mouseItem = cursor;
            Main.showItemText = showItemText;
            Main.stackSplit = stackSplit;
            Main.rand = random;
            available.CopyTo(Main.availableRecipe, 0);
            (Main.numAvailableRecipes, Main.focusRecipe, Main.netMode, Main.myPlayer) = (count, focus, mode, local);
            (Main.hardMode, Main.mouseLeft, Main.mouseLeftRelease) = (hardmode, mouseLeft, mouseLeftRelease);
        }
    }

    private static void AuditCalamityResale(Action<bool, string> check, Player actor, string essenceName)
    {
        int slot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC previousNpc = Main.npc[slot];
        var previousShops = Main.instance.shop;
        var previousSellback = Main.shopSellbackHelper;
        int previousShop = Main.npcShop, previousOldShop = Main.oldNPCShop;
        var existingDrops = Main.item.Where(item => item.active).ToHashSet();
        Item essence = actor.inventory[0], crafted = actor.inventory[1];
        try
        {
            var merchant = new NPC { whoAmI = slot };
            merchant.SetDefaults(ModContent.NPCType<HerbSectApprentice>());
            merchant.Center = actor.Center;
            merchant.active = true;
            Main.npc[slot] = merchant;
            actor.SetTalkNPC(slot, false);
            Main.instance.shop = new Chest[100];
            Main.SetNPCShopIndex(1);
            var shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                .Single(candidate => candidate.FullName == "XianXia/HerbSectApprentice/Shop");
            foreach (double adjustment in new[] { 0.75, 1.0, 1.5 })
            {
                actor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = adjustment };
                Main.shopSellbackHelper = new ItemShopSellbackHelper();
                var rows = new System.Collections.Generic.List<Item>();
                shop.FillShop(rows, merchant);
                var chest = new Chest();
                rows.CopyTo(chest.item, 0);
                NPCLoader.ModifyActiveShop(merchant, "Shop", chest.item);
                Main.instance.shop[1] = chest;
                actor.inventory[0] = adjustment == 1.5 ? essence : essence.Clone();
                actor.inventory[1] = adjustment == 1.5 ? crafted : crafted.Clone();

                long Sell(int index)
                {
                    Item stock = actor.inventory[index];
                    actor.GetItemExpectedPrice(stock, out long value, out _);
                    long quote = (value > 0 ? Math.Max(1, value / 5) : 0) * stock.stack;
                    long before = CountAuditCoins(actor);
                    ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, index);
                    long paid = CountAuditCoins(actor) - before;
                    check(actor.inventory[index].IsAir && paid > 0 && paid == quote,
                        $"native sale clears stock and pays the quote: {essenceName}; slot={index}; adjustment={adjustment}; paid={paid}; quote={quote}");
                    ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, index);
                    check(CountAuditCoins(actor) == before + paid
                        && existingDrops.SetEquals(Main.item.Where(item => item.active)),
                        $"native repeat sale pays no extra coins or drops: {essenceName}; slot={index}; adjustment={adjustment}");
                    return paid;
                }

                long input = Sell(0), output = Sell(1);
                check(output <= input,
                    $"native essence exchange does not improve settled resale: {essenceName}; adjustment={adjustment}; input={input}; output={output}");
            }
        }
        finally
        {
            Main.npc[slot] = previousNpc;
            Main.instance.shop = previousShops;
            Main.shopSellbackHelper = previousSellback;
            Main.SetNPCShopIndex(previousShop);
            Main.oldNPCShop = previousOldShop;
            foreach (Item drop in Main.item.Where(item => item.active && !existingDrops.Contains(item)))
                drop.active = false;
        }
    }

    private static void AuditSpiritStoneShimmerEligibility(Action<bool, string> check)
    {
        int type = ModContent.ItemType<LowGradeSpiritStone>();
        int batch = CalamityRecipeSystem.StonesPerEssence;
        bool originalHardmode = Main.hardMode;
        try
        {
            foreach (bool hardmode in new[] { false, true })
            {
                Main.hardMode = hardmode;
                foreach (int count in new[] { batch - 1, batch, batch + 1, batch * 2 })
                {
                    var stones = new Item(type, count);
                    check(!stones.CanShimmer() && stones.type == type && stones.stack == count,
                        $"native Shimmer rejects spirit stones without consuming them: hardmode={hardmode}; stack={count}");
                }
            }
        }
        finally
        {
            Main.hardMode = originalHardmode;
        }
    }
}
