using System;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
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
            check(Main.recipe.Take(Recipe.numRecipes).Any(recipe => !recipe.Disabled
                && recipe.createItem.type == ModContent.ItemType<LowGradeSpiritStone>() && recipe.createItem.stack == CalamityRecipeSystem.StonesPerEssence
                && recipe.requiredItem.Any(ingredient => ingredient.type == item.Type && ingredient.stack == 1)
                && recipe.requiredTile.Contains(ModContent.TileType<AlchemyCauldronTile>()) && recipe.Conditions.Contains(Condition.Hardmode)
                && recipe.DecraftDisabled),
                "native present Calamity material has the expected registered one-way Hardmode bridge recipe");
            var lines = new System.Collections.Generic.List<TooltipLine>();
            ingredientTooltips.ModifyTooltips(new Item(item.Type), lines);
            check(lines.Any(line => line.Name == "CalamityEssenceConversion"
                    && line.Text.Contains(Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>())))
                && lines.Any(line => line.Name == "CalamityEssenceWorldGate") == !Condition.Hardmode.IsMet(),
                "native present Calamity material advertises its registered recipe and current Hardmode gate");
        }
        check(CalamityRecipeSystem.RegisteredRecipeCount == found, "native Calamity recipe status matches successfully resolved optional items");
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
