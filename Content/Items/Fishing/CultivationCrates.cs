using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Content.Items.Fishing;

public class SpiritVeinFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 0;
    protected override int MaterialType => ModContent.ItemType<SpiritGel>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(new TooltipLine(Mod, "QiAwakeningRecipe", this.GetLocalization("QiAwakeningRecipe").Format(
            QiDrawingTalisman.SpiritStoneCost, Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            QiDrawingTalisman.SpiritGelCost, Lang.GetItemNameValue(MaterialType),
            Lang.GetItemNameValue(ItemID.WorkBench), Lang.GetItemNameValue(ModContent.ItemType<QiDrawingTalisman>()))));
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        // Match the guaranteed stones at neutral prices, leaving the gel as the opening bonus.
        Item.value = Terraria.Item.buyPrice(silver: StoneMin);
    }
}

public class GreenwoodFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 0;
    protected override int MaterialType => ModContent.ItemType<GreenwoodRoot>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(ModContent.GetInstance<FoundationPill>().FishingRecipeHint());
    }
}

public class FurnaceFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 0;
    protected override int MaterialType => ModContent.ItemType<FurnaceSlagIron>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(ModContent.GetInstance<FoundationPill>().FishingRecipeHint());
    }
}

public class StarAbyssFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 1;
    protected override int MaterialType => ModContent.ItemType<StarAbyssMembrane>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(ModContent.GetInstance<StarAbyssMembrane>().CraftingHint());
    }
}

public class ThunderFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 1;
    protected override int MaterialType => ModContent.ItemType<ThunderPatternFeather>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(ModContent.GetInstance<ThunderPatternFeather>().CraftingHint());
    }
}

public class SectFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 2;
    protected override int MaterialType => ModContent.ItemType<SectTrialToken>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(SummonCraftingHint(ModContent.ItemType<SummonSectTrialToken>(),
            ModContent.ItemType<SummonSectTrialTokenGreenwoodMedicineKingEcho>()));
    }
}

public class HeavenFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 3;
    protected override int MaterialType => ModContent.ItemType<HeavenTabletRubbing>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(SummonCraftingHint(ModContent.ItemType<SummonHeavenTabletRubbing>(),
            ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>()));
    }
}

public class MoonboneFishingCrate : CultivationFishingCrate
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenCrate}";
    public override int ProgressionTier => 4;
    protected override int MaterialType => ModContent.ItemType<ColdMoonDust>();

    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(new TooltipLine(Mod, "MoonboneConversion", CultivationStatusText.MoonboneConversionHint()));
    }
}
