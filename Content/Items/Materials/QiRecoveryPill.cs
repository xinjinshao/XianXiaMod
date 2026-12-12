using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Buffs;
using XianXia.Content.Tiles.Stations;
namespace XianXia.Content.Items.Materials;
public class QiRecoveryPill : ModItem
{
    public override string Texture => "XianXia/Content/Items/Materials/SpringReturnPill";
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;
    public override void SetDefaults()
    {
        Item.width = Item.height = 24; Item.maxStack = 30;
        Item.value = Item.buyPrice(silver: 8); Item.rare = ItemRarityID.Blue;
        Item.useStyle = ItemUseStyleID.DrinkLiquid; Item.useTime = Item.useAnimation = 20;
        Item.UseSound = SoundID.Item3; Item.consumable = true;
    }
    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "QiRecoveryAmounts", Language.GetTextValue(
            "Mods.XianXia.PillQuality.RecoveryAmounts", PillQualitySystem.Scale(Item, QiRecoveryRules.BaseRecovery),
            PillQualityRules.BonusEnergy(PillQualitySystem.GetQuality(Item)), QiRecoveryRules.PressureCost,
            QiRecoveryRules.CooldownTicks / 60)));
        if (Main.dedServ || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers
            || !InscriptionPlayer.CanTransact(Main.LocalPlayer)) return;
        Player player = Main.LocalPlayer;
        string text = RecoveryBlocker(player) switch
        {
            QiRecoveryRules.Blocker.Undiscovered => Language.GetTextValue("Mods.XianXia.PillQuality.RecoveryBlockedUndiscovered"),
            QiRecoveryRules.Blocker.InvalidPool => Language.GetTextValue("Mods.XianXia.PillQuality.RecoveryBlockedInvalidPool"),
            QiRecoveryRules.Blocker.Full => Language.GetTextValue("Mods.XianXia.PillQuality.RecoveryBlockedFull"),
            QiRecoveryRules.Blocker.Fatigue => PillQualitySystem.FatigueTooltip(player),
            _ => null
        };
        if (text != null) tooltips.Add(new TooltipLine(Mod, "QiRecoveryBlocker", text));
    }

    private static QiRecoveryRules.Blocker RecoveryBlocker(Player player)
    {
        var state = player.GetModPlayer<XianXiaPlayer>();
        return QiRecoveryRules.UseBlocker(state.discoveredSpiritualEnergy,
            state.spiritualEnergy, state.maxSpiritualEnergy, player.HasBuff(ModContent.BuffType<QiRecoveryCooldownBuff>()));
    }
    public override bool CanUseItem(Player player) =>
        InscriptionPlayer.CanTransact(player) && RecoveryBlocker(player) == QiRecoveryRules.Blocker.None;
    public override bool? UseItem(Player player)
    {
        if (CultivationItemTransactions.RequestIfMultiplayer(player, Item)) return true;
        if (!CanUseItem(player)) return false;
        var state = player.GetModPlayer<XianXiaPlayer>();
        state.RestoreSpiritualEnergy(PillQualitySystem.Scale(Item, QiRecoveryRules.BaseRecovery));
        state.spiritPressure = Math.Min(100, state.spiritPressure + QiRecoveryRules.PressureCost);
        player.AddBuff(ModContent.BuffType<QiRecoveryCooldownBuff>(), QiRecoveryRules.CooldownTicks);
        global::XianXia.Common.Systems.PillQualitySystem.ApplySinglePlayerBonus(Item, player);
        return true;
    }
    public override void AddRecipes() => CreateRecipe(2).AddIngredient<GreenwoodRoot>(2)
        .AddIngredient<LowGradeSpiritStone>(4).AddIngredient(ItemID.BottledWater)
        .AddTile(ModContent.TileType<AlchemyCauldronTile>())
        .AddCondition(new Condition(Terraria.Localization.Language.GetText("Mods.XianXia.PillQuality.EmptyCursor"), () => Main.mouseItem.IsAir)).Register();
}
