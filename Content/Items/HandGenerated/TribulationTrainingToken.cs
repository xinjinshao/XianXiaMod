using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;

namespace XianXia.Content.Items.HandGenerated;

public class TribulationTrainingToken : ModItem
{
    private const int SpiritStoneCost = 6;
    private const int SpiritGelCost = 4;

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        BreakthroughTooltip.AddSource(Mod, tooltips, "TrainingTokenSource", this.GetLocalization("Source").Format(
            SpiritStoneCost, Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            SpiritGelCost, Lang.GetItemNameValue(ModContent.ItemType<SpiritGel>()),
            Lang.GetNPCNameValue(ModContent.NPCType<TribulationObserver>())));
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.UseSound = SoundID.Item4;
        Item.value = Item.buyPrice(gold: 1);
        Item.rare = ItemRarityID.Green;
    }

    public override bool CanUseItem(Player player)
    {
        if (!player.dead && !player.ghost && player.GetModPlayer<XianXiaPlayer>().CanRetryTribulation())
            return true;
        if (Main.myPlayer == player.whoAmI)
            Main.NewText(Language.GetTextValue("Mods.XianXia.Progression.TribulationRetryUnavailable"), 255, 210, 120);
        return false;
    }

    public override bool? UseItem(Player player)
    {
        if (global::XianXia.Common.Systems.CultivationItemTransactions.RequestIfMultiplayer(player, Item))
            return true;
        return player.GetModPlayer<XianXiaPlayer>().TryRetryTribulation();
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<LowGradeSpiritStone>(SpiritStoneCost).AddIngredient<SpiritGel>(SpiritGelCost)
            .AddTile(TileID.WorkBenches).Register();
    }
}
