using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Items;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Content.Items.Materials;

public class Moonbone : ModItem

{
    internal const int ColdMoonDustCost = 2;

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<ColdMoonDust>(ColdMoonDustCost)
        .AddTile(TileID.WorkBenches)
        .AddCondition(Condition.DownedMoonLord)
        .DisableDecraft()
        .Register();

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        BreakthroughTooltip.AddCatalogSources(this, tooltips, "MoonboneSource", CultivationStatusText.MoonboneSources());
    }

    public override void SetDefaults()

    {

        Item.width = 36;

        Item.height = 36;

        Item.maxStack = 30;

        Item.value = Item.buyPrice(silver: 10);

        Item.rare = ItemRarityID.Red;



        Item.useStyle = ItemUseStyleID.DrinkLiquid;

        Item.useTime = 20;

        Item.useAnimation = 20;

        Item.UseSound = SoundID.Item3;

        Item.consumable = true;

    }



    public override bool CanUseItem(Player player)

    {

        return player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>()

            .CanUseBreakthroughItem(global::XianXia.Common.Players.CultivationStage.Tribulation);

    }



    public override bool? UseItem(Player player)

    {
        if (global::XianXia.Common.Systems.CultivationItemTransactions.RequestIfMultiplayer(player, Item))
            return true;


        return player.GetModPlayer<XianXiaPlayer>().TryAdvanceCultivation(CultivationStage.Tribulation);

    }



}
