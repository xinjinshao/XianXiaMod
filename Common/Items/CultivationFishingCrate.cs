using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Items;

public abstract class CultivationFishingCrate : ModItem
{
    public const int StoneMin = 4, StoneMax = 8, MaterialMin = 2, MaterialMax = 4;
    public abstract int ProgressionTier { get; }
    protected abstract int MaterialType { get; }
    internal int BiomeMaterialType => MaterialType;
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 10;
        ItemID.Sets.IsFishingCrate[Type] = true;
        ItemID.Sets.IsFishingCrateHardmode[Type] = ProgressionTier > 0;
    }
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = true;
        Item.value = Item.buyPrice(silver: 20);
        Item.rare = ProgressionTier == 0 ? ItemRarityID.Green : ItemRarityID.LightRed;
    }
    // Recheck the current world on opening, including crates brought from another world.
    public override bool CanRightClick() => CultivationFishingRules.Allows(ProgressionTier,
        Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "WorldOpeningStatus", OpeningStatusText()) {
            OverrideColor = CanRightClick() ? new Color(140, 230, 175) : new Color(255, 185, 100)
        });
        tooltips.Add(new TooltipLine(Mod, "CrateContents", ContentsText()));
        if (ProgressionTier is >= 0 and <= 4)
            tooltips.Add(new TooltipLine(Mod, "CrateRequirements", RequirementsText()));
        var biome = CatchBiome();
        if (biome != null)
            tooltips.Add(new TooltipLine(Mod, "CrateCatchSite", Terraria.Localization.Language.GetTextValue(
                CultivationFishingRules.AllowsHoney ? "Mods.XianXia.FishingGuide.HoneyCrateCatchSite"
                    : "Mods.XianXia.FishingGuide.CrateCatchSite", biome.DisplayName.Value)));
    }

    internal ModBiome CatchBiome()
    {
        foreach (var (biome, crate) in CultivationFishingRules.CrateSites())
            if (crate.Type == Type)
                return biome;
        return null;
    }

    protected TooltipLine SummonCraftingHint(int firstSummon, int secondSummon) => new(Mod, "CrateSummonCrafting",
        Language.GetTextValue("Mods.XianXia.FishingGuide.CrateSummonCrafting",
            Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            Lang.GetItemNameValue(firstSummon), Lang.GetItemNameValue(secondSummon)));

    internal string OpeningStatusText()
    {
        string failure = CultivationFishingRules.OpeningFailure(ProgressionTier,
            Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        return Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide." + (failure.Length == 0 ? "Ready" : failure));
    }

    internal string ContentsText() => Terraria.Localization.Language.GetTextValue(
            "Mods.XianXia.FishingGuide.CrateContents", Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            StoneMin, StoneMax, Lang.GetItemNameValue(MaterialType), MaterialMin, MaterialMax);

    internal string RequirementsText() => ProgressionTier is >= 0 and <= 4
        ? Language.GetTextValue($"Mods.XianXia.FishingGuide.CrateRequirements{ProgressionTier}")
        : Language.GetTextValue("Mods.XianXia.FishingGuide.Unavailable");

    public override void ModifyItemLoot(ItemLoot itemLoot)
    {
        // Direct engine and modded opening paths can resolve loot without the inventory hook.
        var opening = new WorldOpeningCondition(this);
        itemLoot.Add(ItemDropRule.ByCondition(opening, ModContent.ItemType<LowGradeSpiritStone>(), 1, StoneMin, StoneMax));
        itemLoot.Add(ItemDropRule.ByCondition(opening, MaterialType, 1, MaterialMin, MaterialMax));
    }

    private sealed class WorldOpeningCondition(CultivationFishingCrate crate) : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) => crate.CanRightClick();
        public bool CanShowItemDropInUI() => true;
        public string GetConditionDescription() => crate.RequirementsText();
    }
}
