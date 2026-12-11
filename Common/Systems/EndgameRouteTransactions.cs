using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public static class EndgameRouteTransactions
{
    private const string CooldownFailure = "Mods.XianXia.Routes.TransactionCoolingDown";
    private const string UnavailablePlayer = "Mods.XianXia.Routes.PlayerUnavailable";
    private const string AlreadyChosen = "Mods.XianXia.Routes.AlreadyChosen";
    internal const string WorldRouteLocked = "Mods.XianXia.Routes.WorldRouteLocked";
    internal const string LockedRewardNeedsCore = "Mods.XianXia.Routes.LockedRewardNeedsCore";

    private static bool CanAct(Player player) => player.active && !player.dead && !player.ghost && !player.noItems && !player.CCed;

    public static DownedBossSystem.EndgameRoute AdjacentPreview(DownedBossSystem.EndgameRoute current, bool previous) =>
        (DownedBossSystem.EndgameRoute)(previous ? current <= DownedBossSystem.EndgameRoute.RebuildHeaven || current > DownedBossSystem.EndgameRoute.AcceptStarAbyss ? 3 : (int)current - 1
            : current < DownedBossSystem.EndgameRoute.RebuildHeaven || current >= DownedBossSystem.EndgameRoute.AcceptStarAbyss ? 1 : (int)current + 1);
    public static string NameKey(DownedBossSystem.EndgameRoute route) => "Mods.XianXia.Routes." + route;
    internal static string PreviewStatusKey(DownedBossSystem.EndgameRoute route, string failure)
    {
        if (failure.Length != 0) return failure;
        return DaoArtifactRules.Normalize((int)route) == DownedBossSystem.EndgameRoute.None
            ? "Mods.XianXia.Routes.ChooseFirst" : "Mods.XianXia.Routes.ReadyToConfirm";
    }
    internal static bool CanConfirmPreview(DownedBossSystem.EndgameRoute route, string failure) =>
        failure.Length == 0 && DaoArtifactRules.Normalize((int)route) != DownedBossSystem.EndgameRoute.None;

    public static bool NearAltar(Player player)
    {
        var center = player.Center.ToTileCoordinates();
        int type = ModContent.TileType<DaoSeveringAltarTile>();
        for (int x = Math.Max(0, center.X - 6); x <= Math.Min(Main.maxTilesX - 1, center.X + 6); x++)
            for (int y = Math.Max(0, center.Y - 4); y <= Math.Min(Main.maxTilesY - 1, center.Y + 4); y++)
                if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type) return true;
        return false;
    }
    public static string RequirementFailure(Player player)
    {
        const string prefix = "Mods.XianXia.Routes.";
        if (DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None) return AlreadyChosen;
        if (!DownedBossSystem.OldHeavenDaoCoreDefeated) return prefix + "NeedCore";
        var stage = player.GetModPlayer<XianXiaPlayer>().cultivationStage;
        if (stage < CultivationStage.Tribulation || stage > CultivationStage.DaoSevering) return prefix + "NeedRealm";
        return NearAltar(player) ? "" : prefix + "NeedAltar";
    }
    internal static string PreviewRequirementFailure(Player player)
    {
        string failure = RequirementFailure(player);
        if (failure == AlreadyChosen)
            return WorldRouteLocked;
        if (failure.Length == 0 && !CanAct(player))
            return UnavailablePlayer;
        if (failure.Length == 0 && player.GetModPlayer<InscriptionPlayer>().LocalTransactionCoolingDown)
            return CooldownFailure;
        return failure;
    }
    public static void Request(Player player, int slot, DownedBossSystem.EndgameRoute route, uint requestId = 0)
    {
        if (slot < 0 || slot >= 58 || player.whoAmI != Main.myPlayer) return;
        if (Main.netMode == NetmodeID.SinglePlayer) { Handle(player, slot, player.inventory[slot].type, (byte)route); return; }
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        var packet = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket();
        packet.Write(requestId == 0 ? (byte)11 : (byte)16);
        packet.Write((byte)slot); packet.Write(player.inventory[slot].type); packet.Write((byte)route);
        if (requestId != 0) packet.Write(requestId);
        packet.Send();
    }
    public static void Handle(Player player, int slot, int type, byte route, uint requestId = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active
            || slot < 0 || slot >= Math.Min(58, player.inventory.Length) || (requestId == 0 && slot != player.selectedItem)
            || (Main.netMode == NetmodeID.Server && !player.GetModPlayer<XianXiaPlayer>().NetworkInitialized)
            || route < 1 || route > 3) return;
        var transactions = player.GetModPlayer<InscriptionPlayer>();
        if (requestId != 0 && DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None)
        {
            if (requestId != transactions.LastAcceptedRouteRequest && transactions.TryReportRouteLocked())
                Reject(player.whoAmI, requestId, AlreadyChosen);
            return;
        }
        if (!CanAct(player))
        {
            if (requestId != 0 && transactions.TryReportRouteUnavailable())
                Reject(player.whoAmI, requestId, UnavailablePlayer);
            return;
        }
        Item item = player.inventory[slot];
        if (slot != player.selectedItem || item == null || item.type != type || type != ModContent.ItemType<RouteMaterial>() || item.stack <= 0)
        {
            if (requestId != 0 && transactions.TryReportRouteMaterialChanged())
                Reject(player.whoAmI, requestId, "Mods.XianXia.Routes.MaterialChanged");
            return;
        }
        string result = RequirementFailure(player);
        if (result.Length != 0)
        {
            if (transactions.TryReportRouteRequirement())
                Reject(player.whoAmI, requestId, result);
            return;
        }
        if (!transactions.BeginTransaction())
        {
            if (requestId != 0 && transactions.TryReportRouteCooldown())
                Reject(player.whoAmI, requestId, CooldownFailure);
            return;
        }
        if (DownedBossSystem.TryChooseRoute((DownedBossSystem.EndgameRoute)route)) {
            transactions.LastAcceptedRouteRequest = requestId;
            item.stack--; if (item.stack == 0) item.TurnToAir();
            if (Main.netMode == NetmodeID.Server) AuthoritativeInventorySync.Send(player, slot);
            BroadcastChoice((DownedBossSystem.EndgameRoute)route);
            return;
        }
        Reject(player.whoAmI, requestId, AlreadyChosen);
    }

    private static void Reject(int player, uint requestId, string result)
    {
        var reason = NetworkText.FromKey(result);
        if (Main.netMode == NetmodeID.Server && requestId != 0)
        {
            using var packet = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket();
            packet.Write((byte)15);
            packet.Write(requestId);
            reason.Serialize(packet);
            packet.Send(player);
        }
        else Reply(player, reason);
    }
    private static void BroadcastChoice(DownedBossSystem.EndgameRoute route)
    {
        NetworkText text = NetworkText.FromKey("Mods.XianXia.Routes.Completed", NetworkText.FromKey(NameKey(route)));
        if (Main.netMode == NetmodeID.SinglePlayer) { Reply(Main.myPlayer, text); return; }
        foreach (Player player in Main.ActivePlayers) Reply(player.whoAmI, text);
    }
    private static void Reply(int player, NetworkText text)
    {
        if (Main.netMode == NetmodeID.SinglePlayer) Main.NewText(text.ToString(), 220, 210, 120);
        else { var packet = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket(); packet.Write((byte)7); text.Serialize(packet); packet.Send(player); }
    }
}
