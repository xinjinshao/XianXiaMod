using System;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCalamityRecipes(Action<bool, string> check)
    {
        AuditSpiritStoneShimmerEligibility(check);
        var ingredientTooltips = ModContent.GetInstance<CalamityEssenceTooltips>();
        if (!ModContent.GetInstance<XianXiaConfig>().EnableSoftCompatibilityHooks || !ModLoader.TryGetMod("CalamityMod", out var calamity)) {
            check(CalamityRecipeSystem.RegisteredRecipeCount == 0, "native standalone or disabled compatibility has no registered Calamity bridge recipes");
            var stone = new Item(); stone.SetDefaults(ModContent.ItemType<LowGradeSpiritStone>());
            var lines = new System.Collections.Generic.List<TooltipLine>(); stone.ModItem.ModifyTooltips(lines);
            check(CalamityRecipeSystem.GetSourceHint().Length == 0 && lines.All(line => line.Name != "CalamitySource"),
                "native standalone spirit stone does not advertise unavailable optional recipes");
            lines.Clear();
            ingredientTooltips.ModifyTooltips(stone, lines);
            check(lines.Count == 0, "native standalone bridge leaves item tooltips alone");
            return;
        }
        int found = 0;
        foreach (string name in new[] { "EssenceofEleum", "EssenceofHavoc", "EssenceofSunlight" }) {
            if (!calamity.TryFind<ModItem>(name, out var item)) continue;
            found++;
            Recipe bridge = Main.recipe.Take(Recipe.numRecipes).SingleOrDefault(recipe => !recipe.Disabled
                && recipe.createItem.type == ModContent.ItemType<LowGradeSpiritStone>() && recipe.createItem.stack == CalamityRecipeSystem.StonesPerEssence
                && recipe.requiredItem.Any(ingredient => ingredient.type == item.Type && ingredient.stack == 1)
                && recipe.requiredTile.Contains(ModContent.TileType<AlchemyCauldronTile>()) && recipe.Conditions.Contains(Condition.Hardmode)
                && recipe.DecraftDisabled);
            check(bridge != null, "native present Calamity material has the expected registered one-way Hardmode bridge recipe");
            AuditCalamityCrafting(check, bridge!, item);
            var lines = new System.Collections.Generic.List<TooltipLine>();
            ingredientTooltips.ModifyTooltips(new Item(item.Type), lines);
            check(lines.Any(line => line.Name == "CalamityEssenceConversion"
                    && line.Text.Contains(Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>())))
                && lines.Any(line => line.Name == "CalamityEssenceWorldGate") == !Condition.Hardmode.IsMet(),
                "native present Calamity material advertises its registered recipe and current Hardmode gate");
        }
        check(CalamityRecipeSystem.RegisteredRecipeCount == found, "native Calamity recipe status matches successfully resolved optional items");
    }

    private static void AuditCalamityCrafting(Action<bool, string> check, Recipe recipe, ModItem essence)
    {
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
            var actor = new Player { whoAmI = 0, active = true };
            Main.player[0] = actor;
            Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.mouseItem = new Item();
            Main.showItemText = false;
            Main.stackSplit = 0;
            Main.rand = new Terraria.Utilities.UnifiedRandom(420);
            actor.inventory[0] = new Item(essence.Type);
            int cauldron = ModContent.TileType<AlchemyCauldronTile>();
            bool IsAvailable()
            {
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
            }

            actor.adjTile[cauldron] = true;
            Main.hardMode = false;
            check(!IsAvailable(), $"native pre-Hardmode cauldron refuses the essence exchange: {essence.Name}");
            Main.hardMode = true;
            actor.adjTile[cauldron] = false;
            check(!IsAvailable(), $"native Hardmode essence exchange requires the cauldron nearby: {essence.Name}");
            actor.adjTile[cauldron] = true;
            check(IsAvailable(), $"native Hardmode cauldron lists the essence exchange: {essence.Name}");
            Main.CraftItem(recipe);
            check(actor.inventory[0].IsAir && Main.mouseItem.type == recipe.createItem.type
                && Main.mouseItem.stack == CalamityRecipeSystem.StonesPerEssence,
                $"native essence exchange consumes one input and creates exactly eight stones: {essence.Name}");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 1);
            check(Main.mouseItem.IsAir && actor.inventory[1].type == recipe.createItem.type
                && actor.inventory[1].stack == CalamityRecipeSystem.StonesPerEssence && !IsAvailable(),
                $"native essence exchange delivers the stones and cannot repeat without another input: {essence.Name}");
        }
        finally
        {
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
