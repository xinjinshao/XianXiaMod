using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Items.Guides;

namespace XianXia.Content.Items.HandGenerated;

public class HeavenDaoRouteHint : ModItem
{
    internal static string DescribeRoute(DownedBossSystem.EndgameRoute route)
    {
        string nameKey = EndgameRouteTransactions.NameKey(route);
        return Language.GetTextValue("Mods.XianXia.RouteGuide.RouteEntry",
            Language.GetTextValue(nameKey), Language.GetTextValue(nameKey + "Description"));
    }

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = Item.height = 32; Item.maxStack = 1;
        Item.value = Item.buyPrice(gold: 5); Item.rare = ItemRarityID.Yellow;
        Item.useStyle = ItemUseStyleID.HoldUp; Item.useTime = Item.useAnimation = 30;
        Item.UseSound = SoundID.Item4; Item.consumable = false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers || Main.LocalPlayer is not { active: true } player)
            return;

        string readiness = SectLedger.RouteReadiness(player).TrimStart('\n');
        if (readiness.Length != 0)
            tooltips.Add(new TooltipLine(Mod, "RouteReadiness", readiness));
    }

    public override bool? UseItem(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || !player.active || player.dead) return false;
        string current = Language.GetTextValue(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute));
        Main.NewText(Language.GetTextValue("Mods.XianXia.RouteGuide.Current", current), 220, 210, 120);
        foreach (var route in new[] { DownedBossSystem.EndgameRoute.RebuildHeaven,
            DownedBossSystem.EndgameRoute.SeverHeaven, DownedBossSystem.EndgameRoute.AcceptStarAbyss })
            Main.NewText(DescribeRoute(route), 220, 210, 120);
        Main.NewText(Language.GetTextValue("Mods.XianXia.Routes.Warning"), 220, 210, 120);
        Main.NewText(Language.GetTextValue("Mods.XianXia.RouteGuide.Materials"), 220, 210, 120);
        return true;
    }
}
