using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditStationBuffs(Action<bool, string> check)
    {
        AuditStationBuffs(check, 2);
        AuditStationBuffs(check, 4);
    }

    private static void AuditStationBuffs(Action<bool, string> check, int nearbyCount)
    {
        int playerCount = nearbyCount + 1;
        var players = Main.player.Take(playerCount).ToArray(); var clients = (RemoteClient[])Netplay.Clients.Clone();
        int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        int x = Main.maxTilesX / 2, y = 12;
        var oldTiles = new AuditTileSnapshot[12, 7];
        for (int dx = 0; dx < oldTiles.GetLength(0); dx++)
            for (int dy = 0; dy < oldTiles.GetLength(1); dy++)
                oldTiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 3, y + dy - 4]);
        try {
            int alchemy = ModContent.BuffType<AlchemyInsightBuff>(), forge = ModContent.BuffType<ArtifactResonanceBuff>();
            int alchemyTile = ModContent.TileType<AlchemyCauldronTile>(), forgeTile = ModContent.TileType<ArtifactForgeTile>();
            Main.netMode = NetmodeID.SinglePlayer;
            for (int dx = 0; dx < oldTiles.GetLength(0); dx++)
                for (int dy = 0; dy < oldTiles.GetLength(1); dy++)
                    Main.tile[x + dx - 3, y + dy - 4].ClearEverything();
            for (int dx = 0; dx < 5; dx++)
            {
                Tile support = Main.tile[x + dx, y + 1];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            WorldGen.PlaceObject(x, y, alchemyTile);
            WorldGen.PlaceObject(x + 3, y, forgeTile);
            var cells = (from station in new[] { (X: x, Height: 2, Type: alchemyTile), (X: x + 3, Height: 3, Type: forgeTile) }
                         from dx in Enumerable.Range(0, 2)
                         from dy in Enumerable.Range(0, station.Height)
                         select (X: station.X + dx, Y: y + 1 - station.Height + dy, station.Type)).ToArray();
            check(cells.All(cell => Main.tile[cell.X, cell.Y].HasTile && Main.tile[cell.X, cell.Y].TileType == cell.Type),
                "native station buff fixture places complete cauldron and forge objects");
            Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < playerCount; i++) {
                bool inRange = i < nearbyCount;
                var socket = new AuditOutputSocket(true); Netplay.Clients[i] = new RemoteClient { Id = i, Socket = socket, State = 10, IsActive = true };
                var actor = new Player { whoAmI = i, active = true }; Main.player[i] = actor;
                actor.Center = new Vector2((x + (inRange ? i : 100)) * 16, y * 16);
                var effects = actor.GetModPlayer<BiomeObjectEffectsPlayer>(); effects.PostUpdateEquips();
                check(actor.HasBuff(alchemy) == inRange && actor.HasBuff(forge) == inRange, "native independent station buffs affect nearby players and exclude a distant player");
                check(socket.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == (inRange ? 2 : 0), "native authority sends each station buff to its actual owner");
                AuditStationBuffReceiver(check, i, inRange, alchemy, forge, socket);
                effects.PostUpdateEquips();
                check(socket.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == (inRange ? 2 : 0), "native healthy station leases do not broadcast every frame");
                if (inRange) {
                    int slot = actor.FindBuffIndex(alchemy); actor.buffTime[slot] = 15; effects.PostUpdateEquips();
                    check(actor.buffTime[slot] == 30 && socket.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 3,
                        "native station lease renews at fifteen frames without renewing healthy second buff");
                    actor.ClearBuff(alchemy); actor.ClearBuff(forge); actor.dead = true; effects.PostUpdateEquips();
                    check(!actor.HasBuff(alchemy) && !actor.HasBuff(forge), "native dead player does not receive station buffs");
                    actor.dead = false; Main.netMode = NetmodeID.MultiplayerClient; effects.PostUpdateEquips();
                    check(!actor.HasBuff(alchemy) && !actor.HasBuff(forge), "native client scan does not grant station buffs independently");
                    Main.netMode = NetmodeID.Server;
                }
            }

            var nearby = Main.player[0];
            var cache = nearby.GetModPlayer<BiomeObjectEffectsPlayer>();
            var output = (AuditOutputSocket)Netplay.Clients[0].Socket;
            int messages = output.Sent.Count;
            foreach (var cell in cells)
            {
                Tile station = Main.tile[cell.X, cell.Y];
                station.IsActuated = true;
            }
            cache.ResetScan();
            cache.PostUpdateEquips();
            check(!nearby.HasBuff(alchemy) && !nearby.HasBuff(forge) && output.Sent.Count == messages,
                "native actuated stations grant neither a buff nor an owner packet");
            foreach (var cell in cells.Where(cell => cell.Type == alchemyTile))
            {
                Tile station = Main.tile[cell.X, cell.Y];
                station.IsActuated = false;
            }
            nearby.Center += new Vector2(16, 0);
            cache.PostUpdateEquips();
            check(nearby.HasBuff(alchemy) && !nearby.HasBuff(forge)
                && output.Sent.Skip(messages).Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 1,
                "native moving near one reactivated station refreshes its owner effect only");
            int leaseSlot = nearby.FindBuffIndex(alchemy);
            nearby.buffTime[leaseSlot] = BiomeObjectEffectsPlayer.SwordBuffRefreshThreshold;
            nearby.Center += new Vector2(1600, 0);
            messages = output.Sent.Count;
            cache.PostUpdateEquips();
            check(nearby.buffTime[leaseSlot] == BiomeObjectEffectsPlayer.SwordBuffRefreshThreshold && output.Sent.Count == messages,
                "native stepping outside the station range immediately stops renewing its existing lease");

            nearby.Center -= new Vector2(1600, 0);
            foreach (var cell in cells)
            {
                Tile station = Main.tile[cell.X, cell.Y];
                station.IsActuated = false;
            }
            const int samples = 32;
            var installed = cells.Select(cell => AuditTileSnapshot.Capture(Main.tile[cell.X, cell.Y])).ToArray();
            foreach (var (tileType, buff) in new[] { (alchemyTile, alchemy), (forgeTile, forge) })
            {
                var frame = cells.Last(cell => cell.Type == tileType);
                var timings = new long[samples];
                bool intactBeforeMining = true, removed = true, unchangedLeases = true;
                int newBuffMessages = 0;
                for (int sample = 0; sample < samples; sample++)
                {
                    for (int cell = 0; cell < cells.Length; cell++)
                        installed[cell].Restore(Main.tile[cells[cell].X, cells[cell].Y]);

                    for (int i = 0; i < nearbyCount; i++)
                    {
                        var stationary = Main.player[i];
                        var effects = stationary.GetModPlayer<BiomeObjectEffectsPlayer>();
                        stationary.ClearBuff(alchemy);
                        stationary.ClearBuff(forge);
                        effects.ResetScan();
                        effects.PostUpdateEquips();
                        intactBeforeMining &= stationary.HasBuff(alchemy) && stationary.HasBuff(forge);
                        stationary.buffTime[stationary.FindBuffIndex(buff)] = BiomeObjectEffectsPlayer.SwordBuffRefreshThreshold;
                        ((AuditOutputSocket)Netplay.Clients[i].Socket).Sent.Clear();
                    }

                    long started = Stopwatch.GetTimestamp();
                    WorldGen.KillTile(frame.X, frame.Y, noItem: true);
                    for (int i = 0; i < nearbyCount; i++)
                        Main.player[i].GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
                    timings[sample] = Stopwatch.GetTimestamp() - started;

                    removed &= cells.Where(cell => cell.Type == tileType).All(cell => !Main.tile[cell.X, cell.Y].HasTile);
                    for (int i = 0; i < nearbyCount; i++)
                    {
                        var stationary = Main.player[i];
                        int slot = stationary.FindBuffIndex(buff);
                        unchangedLeases &= slot >= 0 && stationary.buffTime[slot] == BiomeObjectEffectsPlayer.SwordBuffRefreshThreshold;
                        var receiver = (AuditOutputSocket)Netplay.Clients[i].Socket;
                        newBuffMessages += receiver.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff);
                    }
                }

                Array.Sort(timings);
                double microseconds = 1_000_000d / Stopwatch.Frequency;
                double median = (timings[samples / 2 - 1] + timings[samples / 2]) / 2d * microseconds;
                double p95 = timings[(int)Math.Ceiling(samples * 0.95) - 1] * microseconds;
                check(intactBeforeMining && removed && unchangedLeases && newBuffMessages == 0, FormattableString.Invariant(
                    $"native station removal load: nearby_players={nearbyCount}; station={TileLoader.GetTile(tileType).Name}; samples={samples}; median_us={median:F2}; p95_us={p95:F2}; renewal_packets={newBuffMessages}"));
            }
        } finally {
            for (int dx = 0; dx < oldTiles.GetLength(0); dx++)
                for (int dy = 0; dy < oldTiles.GetLength(1); dy++)
                    oldTiles[dx, dy].Restore(Main.tile[x + dx - 3, y + dy - 4]);
            for (int i = 0; i < playerCount; i++) Main.player[i] = players[i];
            clients.CopyTo(Netplay.Clients, 0); Main.netMode = oldMode; Main.myPlayer = oldLocal;
        }
        check(Main.player.Take(playerCount).SequenceEqual(players) && Netplay.Clients.SequenceEqual(clients) && Main.netMode == oldMode && Main.myPlayer == oldLocal,
            "native station audit restores player network and engine contexts");
    }

    private static void AuditStationBuffReceiver(Action<bool, string> check, int owner, bool nearby, int alchemy, int forge, AuditOutputSocket output)
    {
        Player authority = Main.player[owner];
        RemoteServer connection = Netplay.Connection;
        int mode = Main.netMode, localPlayer = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = owner;
            Netplay.Connection = new RemoteServer();
            var receiver = new Player { whoAmI = owner, active = true, Center = authority.Center };
            Main.player[owner] = receiver;
            foreach (byte[] packet in output.Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff))
            {
                byte[] payload = packet[2..];
                using var reader = new BinaryReader(new MemoryStream(payload));
                var buffer = new MessageBuffer { whoAmI = Main.maxPlayers + 1, readBuffer = payload, reader = reader };
                buffer.GetData(0, payload.Length, out int kind);
                check(kind == MessageID.AddPlayerBuff, "official station owner decodes the actual authority packet");
            }

            int alchemySlot = receiver.FindBuffIndex(alchemy), forgeSlot = receiver.FindBuffIndex(forge);
            check(nearby ? alchemySlot >= 0 && forgeSlot >= 0 && receiver.buffTime[alchemySlot] == 30 && receiver.buffTime[forgeSlot] == 30
                         : alchemySlot < 0 && forgeSlot < 0,
                "official station receiver installs both thirty-frame leases only on nearby owners");
            if (alchemySlot >= 0)
                BuffLoader.Update(alchemy, receiver, ref alchemySlot);
            if (forgeSlot >= 0)
                BuffLoader.Update(forge, receiver, ref forgeSlot);
            var cultivation = receiver.GetModPlayer<XianXiaPlayer>();
            check(cultivation.spiritualEnergyRegenBonus == (nearby ? 1 : 0)
                && cultivation.spiritualEnergyCostMultiplier == (nearby ? 0.92f : 1f),
                "registered station buffs apply the actual recovery and cost modifiers on the receiving player");
        }
        finally
        {
            Main.player[owner] = authority;
            Netplay.Connection = connection;
            Main.netMode = mode;
            Main.myPlayer = localPlayer;
        }
    }
}
