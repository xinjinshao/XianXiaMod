using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Content.Items.Materials;

public class QiCondensingPill : ModItem

{
    public const int GreenwoodRootCost = 3, SpiritStoneCost = 5;

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        string[] sources = CultivationStatusText.QiCondensationSources();
        for (int index = 0; index < sources.Length; index++)
            tooltips.Add(new TooltipLine(Mod, "QiCondensationSource" + index, sources[index]));
        tooltips.Add(new TooltipLine(Mod, "PillStationRecipe", global::XianXia.Content.Items.Stations.EarthClayFurnace.RecipeHint()));
        int vendor = ModContent.NPCType<global::XianXia.Content.NPCs.Town.HerbSectApprentice>();
        tooltips.Add(new TooltipLine(Mod, "PillShopSource", Terraria.Localization.Language.GetTextValue(
            "Mods.XianXia.BreakthroughGuide.Sources.QiCondensationShop", Lang.GetNPCNameValue(vendor))));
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

            .CanUseBreakthroughItem(global::XianXia.Common.Players.CultivationStage.QiCondensation);

    }



    public override bool? UseItem(Player player)

    {
        if (global::XianXia.Common.Systems.CultivationItemTransactions.RequestIfMultiplayer(player, Item))
            return true;


        global::XianXia.Common.Players.XianXiaPlayer cultivation = player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>();

        if (!cultivation.TryAdvanceCultivation(global::XianXia.Common.Players.CultivationStage.QiCondensation,
                global::XianXia.Common.Systems.PillQualitySystem.BenefitMultiplier(Item))) return false;
        if (player.HasBuff(ModContent.BuffType<global::XianXia.Content.Buffs.AlchemyInsightBuff>()))
            cultivation.ReduceSpiritPressure(global::XianXia.Common.Systems.PillQualitySystem.Scale(Item, 6));
        global::XianXia.Common.Systems.PillQualitySystem.ApplySinglePlayerBonus(Item, player);
        return true;

    }



    public override void AddRecipes()

    {

        CreateRecipe()

            .AddIngredient<global::XianXia.Content.Items.Materials.GreenwoodRoot>(GreenwoodRootCost)

            .AddIngredient<global::XianXia.Content.Items.Materials.LowGradeSpiritStone>(SpiritStoneCost)

            .AddTile(ModContent.TileType<global::XianXia.Content.Tiles.Stations.EarthClayFurnaceTile>())

            .AddCondition(new Condition(Terraria.Localization.Language.GetText("Mods.XianXia.PillQuality.EmptyCursor"), () => Main.mouseItem.IsAir))
            .Register();

    }



}
