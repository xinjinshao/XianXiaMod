using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Content.Items.Materials;

public class HeavenDaoFragment : ModItem

{

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        string[] sources = CultivationStatusText.HeavenDaoFragmentSources();
        for (int index = 0; index < sources.Length; index++)
            tooltips.Add(new TooltipLine(Mod, "HeavenDaoFragmentSource" + index, sources[index]));
    }

    public override void SetDefaults()

    {

        Item.width = 32;

        Item.height = 32;

        Item.maxStack = 30;

        Item.value = Item.buyPrice(silver: 10);

        Item.rare = ItemRarityID.Yellow;



        Item.useStyle = ItemUseStyleID.DrinkLiquid;

        Item.useTime = 20;

        Item.useAnimation = 20;

        Item.UseSound = SoundID.Item3;

        Item.consumable = true;

    }



    public override bool CanUseItem(Player player)

    {

        return player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>()

            .CanUseBreakthroughItem(global::XianXia.Common.Players.CultivationStage.SpiritSevering);

    }



    public override bool? UseItem(Player player)

    {
        if (global::XianXia.Common.Systems.CultivationItemTransactions.RequestIfMultiplayer(player, Item))
            return true;


        return player.GetModPlayer<XianXiaPlayer>().TryAdvanceCultivation(CultivationStage.SpiritSevering);

    }



}
