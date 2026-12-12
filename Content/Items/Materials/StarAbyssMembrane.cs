using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Items.BossSummons;

namespace XianXia.Content.Items.Materials;

public class StarAbyssMembrane : ModItem

{

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    internal TooltipLine CraftingHint() => new(Mod, "StarAbyssMembraneCrafting", Language.GetTextValue(
        "Mods.XianXia.MaterialSources.StarAbyssMembraneCrafting",
        Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
        Lang.GetItemNameValue(ModContent.ItemType<SummonStarAbyssMembrane>()),
        Lang.GetItemNameValue(ModContent.ItemType<StarEclipseCrystal>()),
        Lang.GetItemNameValue(ModContent.ItemType<StarAbyssForbiddenTalisman>())));

    public override void ModifyTooltips(List<TooltipLine> tooltips) => tooltips.Add(CraftingHint());

    public override void SetDefaults()

    {

        Item.width = 32;

        Item.height = 32;

        Item.maxStack = 999;

        Item.value = Item.buyPrice(silver: 10);

        Item.rare = ItemRarityID.LightRed;



    }



}
