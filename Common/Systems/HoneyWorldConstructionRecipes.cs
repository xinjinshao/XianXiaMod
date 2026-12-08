using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public class HoneyWorldConstructionRecipes : ModSystem
{
    internal static readonly Condition HoneyWorld = new(
        "Mods.XianXia.ConstructionGuide.HoneyWorld", () => Main.notTheBeesWorld);

    public override void AddRecipes() =>
        Recipe.Create(ItemID.StoneBlock)
            .AddIngredient(ItemID.MudBlock)
            .AddTile(TileID.WorkBenches)
            .AddCondition(HoneyWorld)
            .Register();

    internal static string StoneSource() => Language.GetTextValue(
        "Mods.XianXia.ConstructionGuide.HoneyWorldStoneSource",
        Lang.GetItemNameValue(ItemID.MudBlock), Lang.GetItemNameValue(ItemID.StoneBlock),
        Lang.GetItemNameValue(ItemID.WorkBench));
}
