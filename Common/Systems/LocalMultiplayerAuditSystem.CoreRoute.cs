using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool coreRouteSitePlaced, coreRouteReady, coreRouteRequestSent, coreRouteRejected;
    private int coreRouteStable;

    private static DownedBossSystem.EndgameRoute RequestedCoreRoute(int player) => player == 0
        ? DownedBossSystem.EndgameRoute.SeverHeaven : DownedBossSystem.EndgameRoute.RebuildHeaven;

    private static uint CoreRouteRequestId(int player) => (uint)(501 + player);

    private static int RouteMaterialCount(Player player) => player.inventory.Take(58)
        .Where(item => item.type == ModContent.ItemType<RouteMaterial>()).Sum(item => item.stack);

    private void CheckCoreRoute(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, "core-route.enabled"))) return;
        int x = Main.spawnTileX, y = Main.spawnTileY - 16;
        int material = ModContent.ItemType<RouteMaterial>();
        if (server)
        {
            if (!coreRouteSitePlaced)
            {
                int altar = ModContent.TileType<DaoSeveringAltarTile>();
                var data = TileObjectData.GetTileData(altar, 0);
                for (int dx = -4; dx <= data.Width; dx++)
                {
                    for (int dy = -2; dy < data.Height; dy++) Main.tile[x + dx, y + dy].ClearEverything();
                    Main.tile[x + dx, y + data.Height].ResetToType(TileID.Stone);
                }
                WorldGen.PlaceObject(x + data.Origin.X, y + data.Origin.Y, altar, mute: true);
                if (!Main.tile[x, y].HasTile || Main.tile[x, y].TileType != altar)
                {
                    FailWipe("could not place the Core route altar");
                    return;
                }
                NetMessage.SendTileSquare(-1, x - 4, y - 2, data.Width + 5, data.Height + 3);
                foreach (var player in Main.player.Take(2))
                {
                    var state = player.GetModPlayer<XianXiaPlayer>();
                    state.ApplySnapshot(state.CaptureSnapshot() with { Stage = (byte)CultivationStage.Tribulation, Discovered = true });
                    state.SyncPlayer(-1, -1, false);
                }
                coreRouteSitePlaced = true;
            }
            if (!coreRouteReady && Main.player.Take(2).All(player => player.active && RouteMaterialCount(player) == 1
                && EndgameRouteTransactions.NearAltar(player) && player.HeldItem.type == material))
            {
                coreRouteReady = true;
                Report("Loopback Core route ready server");
            }
            var route = DownedBossSystem.ChosenRoute;
            if (route == DownedBossSystem.EndgameRoute.None) return;
            int winner = route == RequestedCoreRoute(0) ? 0 : 1;
            if (route != RequestedCoreRoute(winner) || RouteMaterialCount(Main.player[winner]) != 0 || RouteMaterialCount(Main.player[1 - winner]) != 1
                || Main.player[winner].GetModPlayer<InscriptionPlayer>().LastAcceptedRouteRequest != CoreRouteRequestId(winner)
                || Main.player[1 - winner].GetModPlayer<InscriptionPlayer>().LastAcceptedRouteRequest != 0)
            {
                FailWipe("Core route competition did not accept exactly one request");
                return;
            }
            if (++coreRouteStable >= 60)
            {
                Terraria.IO.WorldFile.SaveWorld(false);
                Report($"Loopback Core route committed server winner=Reader{winner} route={route}");
                role = null;
            }
            return;
        }

        Player local = Main.LocalPlayer;
        local.immune = true;
        local.immuneTime = Math.Max(2, local.immuneTime);
        if (!coreRouteRequestSent)
        {
            local.Center = new Vector2((x - 2) * 16, (y + 1) * 16);
            local.velocity = Vector2.Zero;
            if (!EndgameRouteTransactions.NearAltar(local)
                || local.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.Tribulation) return;
            int slot = Array.FindIndex(local.inventory, 0, 58, item => item.type == material && !item.IsAir);
            if (slot < 0 || RouteMaterialCount(local) != 1) { FailWipe("unexpected route material before submission"); return; }
            local.selectedItem = slot;
            if (!coreRouteReady)
            {
                NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
                coreRouteReady = true;
                Report($"Loopback Core route ready {role}");
            }
            if (!File.Exists(Path.Combine(Main.SavePath, "..", "core-route-submit.enabled"))) return;
            EndgameRouteTransactions.Request(local, slot, RequestedCoreRoute(Main.myPlayer), CoreRouteRequestId(Main.myPlayer));
            coreRouteRequestSent = true;
        }
        var chosen = DownedBossSystem.ChosenRoute;
        if (chosen == DownedBossSystem.EndgameRoute.None) return;
        bool won = chosen == RequestedCoreRoute(Main.myPlayer);
        if (RouteMaterialCount(local) != (won ? 0 : 1) || coreRouteRejected == won)
        {
            coreRouteStable = 0;
            return;
        }
        if (++coreRouteStable >= 60)
        {
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != local
                || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            {
                FailWipe("unexpected Core route character save path");
                return;
            }
            Player.SavePlayer(file);
            Report($"Loopback Core route stable {role} route={chosen} material={RouteMaterialCount(local)} rejected={coreRouteRejected}");
            role = null;
        }
    }

    private void CheckCoreRouteReload(bool server)
    {
        var route = DownedBossSystem.ChosenRoute;
        if (route == DownedBossSystem.EndgameRoute.None || !DownedBossSystem.OldHeavenDaoCoreDefeated) return;
        if (server)
        {
            var players = Main.player.Take(2).ToArray();
            if (players.Any(player => !player.active || !player.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
            string counts = $"{RouteMaterialCount(players[0])}/{RouteMaterialCount(players[1])}";
            if (!coreRouteReady)
            {
                Report($"Loopback Core route reloaded server route={route} material={counts}");
                coreRouteReady = true;
            }
            if (!File.Exists(Path.Combine(Main.SavePath, "core-route-retry-checked.enabled"))) return;
            if (players.Any(player => player.GetModPlayer<InscriptionPlayer>().LastAcceptedRouteRequest != 0))
            {
                FailWipe("restarted server accepted a second Core route");
                return;
            }
            Report($"Loopback Core route retry verified server route={route} material={counts}");
        }
        else
        {
            Player local = Main.LocalPlayer;
            if (!local.active || local.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.Tribulation) return;
            int count = RouteMaterialCount(local);
            if (!coreRouteReady)
            {
                Report($"Loopback Core route reloaded {role} route={route} material={count}");
                coreRouteReady = true;
            }
            if (!File.Exists(Path.Combine(Main.SavePath, "..", "core-route-retry.enabled"))) return;
            if (!coreRouteRequestSent)
            {
                local.Center = new Vector2((Main.spawnTileX - 2) * 16, (Main.spawnTileY - 15) * 16);
                local.velocity = Vector2.Zero;
                if (!EndgameRouteTransactions.NearAltar(local)) return;
                int slot = Array.FindIndex(local.inventory, 0, 58, item => item.ModItem is RouteMaterial && !item.IsAir);
                if (slot >= 0) local.selectedItem = slot;
                NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
                var other = route == RequestedCoreRoute(0) ? RequestedCoreRoute(1) : RequestedCoreRoute(0);
                EndgameRouteTransactions.Request(local, local.selectedItem, other, CoreRouteRequestId(Main.myPlayer) + 100);
                coreRouteRequestSent = true;
            }
            if (!coreRouteRejected || ++coreRouteStable < 60) return;
            Report($"Loopback Core route retry denied {role} route={route} material={count}");
        }
        role = null;
    }
}
