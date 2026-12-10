using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Systems;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Content.Tiles.BossDecorations;

public class EndgameRouteFrameTile : MasterBossMonumentTile
{
    public override string Texture => "XianXia/Content/Tiles/SwordTabletTile";
    protected override int MonumentItem => ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.EndgameRouteFrame>();
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults(); Main.tileLighted[Type] = true;
    }

    protected override void RegisterMapEntry(Color color) =>
        AddMapEntry(color, CreateMapEntryName(), (name, _, _) => GetMapLabel(name));

    internal static string GetMapLabel(string name) => name + " · " + Language.GetTextValue(
        EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute));

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = MonumentItem;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        (r, g, b) = DownedBossSystem.ChosenRoute switch
        {
            DownedBossSystem.EndgameRoute.RebuildHeaven => (0.12f, 0.3f, 0.18f),
            DownedBossSystem.EndgameRoute.SeverHeaven => (0.32f, 0.08f, 0.06f),
            DownedBossSystem.EndgameRoute.AcceptStarAbyss => (0.18f, 0.1f, 0.35f),
            _ => (0.08f, 0.08f, 0.08f)
        };
    }
    public override bool RightClick(int i, int j)
    {
        if (Main.dedServ) return true;
        var route = DownedBossSystem.ChosenRoute;
        string name = Language.GetTextValue(EndgameRouteTransactions.NameKey(route));
        Main.NewText(Language.GetTextValue("Mods.XianXia.RouteGuide.Current", name), 220, 210, 120);
        foreach (string line in InteractionDetail(Main.LocalPlayer, route).Split('\n', System.StringSplitOptions.RemoveEmptyEntries))
            Main.NewText(line, 220, 210, 120);
        return true;
    }

    internal static string InteractionDetail(Player player, DownedBossSystem.EndgameRoute route)
    {
        Player viewer = player is { active: true, dead: false } ? player : null;
        if (route != DownedBossSystem.EndgameRoute.None)
        {
            string description = Language.GetTextValue(EndgameRouteTransactions.NameKey(route) + "Description");
            if (!DownedBossSystem.OldHeavenDaoCoreDefeated)
                return description + "\n" + Language.GetTextValue(EndgameRouteTransactions.LockedRewardNeedsCore);
            return description + SectLedger.RouteRewardGuidance(route, viewer);
        }
        return viewer != null ? HeavenDaoRouteHint.CurrentPreparation(viewer) : "";
    }
}
