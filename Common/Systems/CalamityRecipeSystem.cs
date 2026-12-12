using Terraria;
using Terraria.ModLoader;
using System.Collections.Generic;
using System.Linq;
using Terraria.Localization;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

// Optional material bridge; no Calamity assembly/type reference is required.
public class CalamityRecipeSystem : ModSystem
{
    public const int StonesPerEssence = 8;
    public static int RegisteredRecipeCount { get; private set; }
    private static readonly List<int> essenceTypes = new();
    public static string GetSourceHint()
    {
        if (essenceTypes.Count == 0) return "";
        string conversion = Language.GetTextValue("Mods.XianXia.SoftCompatibility.SpiritStoneRecipe",
            string.Join(" / ", essenceTypes.Select(type => Lang.GetItemNameValue(type))),
            StonesPerEssence, Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()), CauldronName);
        return Condition.Hardmode.IsMet() ? conversion : conversion + " " + HardmodeHint;
    }
    internal static string HardmodeHint => Language.GetTextValue("Mods.XianXia.SoftCompatibility.EssenceRequiresHardmode");
    internal static string CauldronName => Lang.GetItemNameValue(ModContent.ItemType<AlchemyCauldron>());
    internal static bool IsRegisteredEssence(int type) => essenceTypes.Contains(type);

    public override void AddRecipes()
    {
        RegisteredRecipeCount = 0;
        essenceTypes.Clear();
        if (!ModContent.GetInstance<XianXiaConfig>().EnableSoftCompatibilityHooks
            || !ModLoader.TryGetMod("CalamityMod", out Mod calamity)) return;
        foreach (string name in new[] { "EssenceofEleum", "EssenceofHavoc", "EssenceofSunlight" }) {
            if (!calamity.TryFind<ModItem>(name, out var essence)) {
                Mod.Logger.Warn("Skipping optional Calamity spirit-stone recipe: missing item " + name);
                continue;
            }
            Recipe.Create(ModContent.ItemType<LowGradeSpiritStone>(), StonesPerEssence)
                .AddIngredient(essence.Type).AddTile(ModContent.TileType<AlchemyCauldronTile>())
                .AddCondition(Condition.Hardmode).DisableDecraft().Register();
            RegisteredRecipeCount++;
            essenceTypes.Add(essence.Type);
        }
        Mod.Logger.Info("Registered " + RegisteredRecipeCount + " optional Calamity essence-to-spirit-stone recipes.");
    }
    public override void Unload() { RegisteredRecipeCount = 0; essenceTypes.Clear(); }
}

public class CalamityEssenceTooltips : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (!CalamityRecipeSystem.IsRegisteredEssence(item.type)) return;
        const string prefix = "Mods.XianXia.SoftCompatibility.";
        tooltips.Add(new TooltipLine(Mod, "CalamityEssenceConversion", Language.GetTextValue(prefix + "EssenceConversion",
            CalamityRecipeSystem.StonesPerEssence, Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            CalamityRecipeSystem.CauldronName)));
        if (!Condition.Hardmode.IsMet())
            tooltips.Add(new TooltipLine(Mod, "CalamityEssenceWorldGate", CalamityRecipeSystem.HardmodeHint));
    }
}
