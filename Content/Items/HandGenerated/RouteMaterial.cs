using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;

namespace XianXia.Content.Items.HandGenerated;

public class RouteMaterial : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = Item.height = 24; Item.maxStack = 1;
        Item.value = Item.buyPrice(gold: 8); Item.rare = ItemRarityID.Purple;
        Item.useStyle = ItemUseStyleID.HoldUp; Item.useTime = Item.useAnimation = 20;
        Item.consumable = false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers || Main.LocalPlayer is not { active: true } player)
            return;

        string failure = EndgameRouteTransactions.PreviewRequirementFailure(player);
        string status = failure.Length == 0 ? "Mods.XianXia.Routes.ReadyToPreview" : failure;
        tooltips.Add(new TooltipLine(Mod, "RouteSelectionStatus", Language.GetTextValue(status)));

        var route = DownedBossSystem.ChosenRoute;
        if (route == DownedBossSystem.EndgameRoute.None)
            return;

        tooltips.Add(new TooltipLine(Mod, "CurrentRoute", HeavenDaoRouteHint.CurrentRouteText(route)));
        if (!DownedBossSystem.OldHeavenDaoCoreDefeated)
            tooltips.Add(new TooltipLine(Mod, "RouteRewardLocked",
                Language.GetTextValue(EndgameRouteTransactions.LockedRewardNeedsCore)));
    }

    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && player.whoAmI == Main.myPlayer)
            ModContent.GetInstance<EndgameRouteUISystem>().Open(player.selectedItem);
        return true;
    }
}
