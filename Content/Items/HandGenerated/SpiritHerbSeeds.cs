using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles;

namespace XianXia.Content.Items.HandGenerated;

public class SpiritHerbSeeds : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<CultivatedSpiritHerbTile>());
        Item.width = 32;
        Item.height = 32;
        Item.maxStack = 999;
        Item.value = Item.buyPrice(silver: 5);
        Item.rare = ItemRarityID.White;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "HarvestYield", Language.GetTextValue("Mods.XianXia.GardeningGuide.Harvest",
            SpiritHerbRules.MatureRoots, Lang.GetItemNameValue(ModContent.ItemType<GreenwoodRoot>()),
            SpiritHerbRules.SeedMin, SpiritHerbRules.MatureSeedMax)));
        tooltips.Add(new TooltipLine(Mod, "SeedSeller", Language.GetTextValue("Mods.XianXia.GardeningGuide.SeedSeller",
            Lang.GetNPCNameValue(ModContent.NPCType<HerbSectApprentice>()))));
    }
}
