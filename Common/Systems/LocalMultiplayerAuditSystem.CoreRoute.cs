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
    private bool coreRouteSitePlaced, coreRouteRequestSent, coreRouteRejected;
    private int coreRouteStable;

    private void CheckCoreRoute(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, "core-route.enabled"))) return;
        const uint requestId = 501;
        const DownedBossSystem.EndgameRoute expected = DownedBossSystem.EndgameRoute.SeverHeaven;
        int x = Main.spawnTileX, y = Main.spawnTileY - 16;
        int material = ModContent.ItemType<RouteMaterial>();
        int Count(Player player) => player.inventory.Take(58).Where(item => item.type == material).Sum(item => item.stack);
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
            if (DownedBossSystem.ChosenRoute == expected && Count(Main.player[0]) == 0 && Count(Main.player[1]) == 1
                && Main.player[0].GetModPlayer<InscriptionPlayer>().LastAcceptedRouteRequest == requestId)
            {
                Report("Loopback Core route committed server winner=Reader0 material=0/1");
                role = null;
            }
            return;
        }

        Player local = Main.LocalPlayer;
        local.immune = true;
        local.immuneTime = Math.Max(2, local.immuneTime);
        if (!coreRouteRequestSent && File.Exists(Path.Combine(Main.SavePath, "core-route-submit.enabled")))
        {
            local.Center = new Vector2((x - 2) * 16, (y + 1) * 16);
            local.velocity = Vector2.Zero;
            if (!EndgameRouteTransactions.NearAltar(local)
                || local.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.Tribulation) return;
            int slot = Array.FindIndex(local.inventory, 0, 58, item => item.type == material && !item.IsAir);
            if (slot < 0 || Count(local) != 1) { FailWipe("unexpected route material before submission"); return; }
            local.selectedItem = slot;
            NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
            EndgameRouteTransactions.Request(local, slot, role == "Reader0" ? expected : DownedBossSystem.EndgameRoute.RebuildHeaven, requestId);
            coreRouteRequestSent = true;
        }
        if (!coreRouteRequestSent || DownedBossSystem.ChosenRoute != expected || Count(local) != (role == "Reader0" ? 0 : 1)
            || role == "Reader1" && !coreRouteRejected) return;
        if (++coreRouteStable >= 60)
        {
            Report($"Loopback Core route stable {role} material={Count(local)} rejected={coreRouteRejected}");
            role = null;
        }
    }
}
