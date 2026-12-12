using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.Stations;
using XianXia.Content.NPCs.Town;

namespace XianXia.Content.Items.Materials;

public class FoundationPill : ModItem

{
    public const int GreenwoodRootCost = 4, FurnaceSlagCost = 4, SpiritStoneCost = 10;
    public const int CoreRecipeStoneCost = 6;

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    internal TooltipLine FishingRecipeHint() => new(Mod, "FoundationFishingRecipe",
        $"{DisplayName.Value} · {CultivationStatusText.FoundationRecipeHint()} {CultivationStatusText.FoundationStoneOptions()}");

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        BreakthroughTooltip.AddSource(Mod, tooltips, "FoundationRecipes", CultivationStatusText.FoundationRecipeHint());
        BreakthroughTooltip.AddSource(Mod, tooltips, "FoundationStoneOptions", CultivationStatusText.FoundationStoneOptions());
        BreakthroughTooltip.AddSource(Mod, tooltips, "FoundationCoreSource", CultivationStatusText.FoundationCoreSource());
        BreakthroughTooltip.AddSource(Mod, tooltips, "PillStationRecipe", global::XianXia.Content.Items.Stations.AlchemyCauldron.RecipeHint());
        string vendor = Lang.GetNPCNameValue(ModContent.NPCType<HerbSectApprentice>());
        const string source = "Mods.XianXia.BreakthroughGuide.Sources.";
        string purchase = HerbSectApprentice.CanBuyFoundationPill
            ? Terraria.Localization.Language.GetTextValue(source + "FoundationShopAvailable", vendor)
            : Terraria.Localization.Language.GetTextValue(source + "FoundationShop", vendor,
                CultivationStatusText.StageName(HerbSectApprentice.FoundationPillStage));
        BreakthroughTooltip.AddSource(Mod, tooltips, "PillShopSource", purchase);
    }

    public override void SetDefaults()

    {

        Item.width = 24;

        Item.height = 24;

        Item.maxStack = 30;

        Item.value = Item.buyPrice(silver: 10);

        Item.rare = ItemRarityID.White;



        Item.useStyle = ItemUseStyleID.DrinkLiquid;

        Item.useTime = 20;

        Item.useAnimation = 20;

        Item.UseSound = SoundID.Item3;

        Item.consumable = true;

    }



    public override bool CanUseItem(Player player)

    {

        return player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>()

            .CanUseBreakthroughItem(global::XianXia.Common.Players.CultivationStage.Foundation);

    }



    public override bool? UseItem(Player player)

    {
        if (global::XianXia.Common.Systems.CultivationItemTransactions.RequestIfMultiplayer(player, Item))
            return true;


        global::XianXia.Common.Players.XianXiaPlayer cultivation = player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>();

        if (!cultivation.TryAdvanceCultivation(global::XianXia.Common.Players.CultivationStage.Foundation,
                global::XianXia.Common.Systems.PillQualitySystem.BenefitMultiplier(Item))) return false;
        if (player.HasBuff(ModContent.BuffType<global::XianXia.Content.Buffs.AlchemyInsightBuff>()))
            cultivation.ReduceSpiritPressure(global::XianXia.Common.Systems.PillQualitySystem.Scale(Item, 8));
        global::XianXia.Common.Systems.PillQualitySystem.ApplySinglePlayerBonus(Item, player);
        return true;

    }



    public override void AddRecipes()
    {
        var emptyCursor = Terraria.Localization.Language.GetText("Mods.XianXia.PillQuality.EmptyCursor");
        BaseRecipe().AddIngredient<LowGradeSpiritStone>(SpiritStoneCost)
            .AddCondition(new Condition(emptyCursor, () => Main.mouseItem.IsAir)).Register();
        BaseRecipe().AddIngredient<LowGradeSpiritCore>()
            .AddIngredient<LowGradeSpiritStone>(CoreRecipeStoneCost)
            .AddCondition(new Condition(emptyCursor, () => Main.mouseItem.IsAir)).Register();
    }

    private Recipe BaseRecipe() => CreateRecipe()
        .AddIngredient<GreenwoodRoot>(GreenwoodRootCost)
        .AddIngredient<FurnaceSlagIron>(FurnaceSlagCost)
        .AddTile(ModContent.TileType<AlchemyCauldronTile>());

}
