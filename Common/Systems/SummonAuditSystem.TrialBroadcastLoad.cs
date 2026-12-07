using System;
using System.Diagnostics;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditTrialBroadcastLoad(Action<bool, string> check)
    {
        const int ticks = 600;
        var players = Main.player.Take(4).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(4).Select(buffer => buffer.broadcast).ToArray();
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var system = ModContent.GetInstance<TribulationEpochSystem>();
            var trial = new CultivationSnapshot(20, 3, true, 5, 120, 2, 3, 1, 0, 0, 0, 0);
            foreach (int peers in new[] { 2, 4 })
            {
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                var states = new XianXiaPlayer[peers];
                for (int i = 0; i < Netplay.Clients.Length; i++)
                    Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peers ? sockets[i] : new AuditOutputSocket(),
                        State = i < peers ? 10 : 0, IsActive = i < peers };
                for (int i = 0; i < peers; i++)
                {
                    Main.player[i] = new Player { whoAmI = i, active = true, statLife = 100 };
                    NetMessage.buffer[i].broadcast = true;
                    states[i] = Main.player[i].GetModPlayer<XianXiaPlayer>();
                    check(states[i].TryInitializeNetwork(trial), $"native broadcast fixture starts one trial for peer {i}/{peers}");
                }

                int MeasureTransition(bool retired)
                {
                    foreach (var socket in sockets) socket.Sent.Clear();
                    system.PostUpdatePlayers();
                    foreach (var socket in sockets)
                    {
                        check(socket.Sent.Count == peers && socket.Sent.Select((packet, sender) =>
                            packet.Length >= 10 && packet[^10] == 14 && packet[^9] == sender
                            && (retired ? BitConverter.ToInt64(packet, packet.Length - 8) < 0
                                : BitConverter.ToInt64(packet, packet.Length - 8) == states[sender].TribulationSession)).All(valid => valid),
                            $"native trial transition sends one current epoch per source to each peer: peers={peers}; retired={retired}");
                    }
                    return sockets.Sum(socket => socket.Sent.Sum(packet => packet.Length));
                }

                int startingBytes = MeasureTransition(false);
                foreach (var socket in sockets) socket.Sent.Clear();
                var times = new long[ticks];
                for (int i = 0; i < times.Length; i++)
                {
                    long start = Stopwatch.GetTimestamp();
                    system.PostUpdatePlayers();
                    times[i] = Stopwatch.GetTimestamp() - start;
                }
                Array.Sort(times);
                double medianUs = times[ticks / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = times[ticks * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                check(sockets.All(socket => socket.Sent.Count == 0), FormattableString.Invariant(
                    $"native steady trial broadcast scan: peers={peers}; ticks={ticks}; packets=0; medianUs={medianUs:F3}; p95Us={p95Us:F3}"));
                foreach (var state in states) state.tribulationTimer = 0;
                int retiringBytes = MeasureTransition(true);
                check(startingBytes == retiringBytes && startingBytes > 0,
                    $"native trial transition traffic: peers={peers}; packetsPerTransition={peers * peers}; startBytes={startingBytes}; retireBytes={retiringBytes}");
            }
        }
        finally
        {
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcasts.Length; i++) NetMessage.buffer[i].broadcast = broadcasts[i];
            (Main.netMode, Main.myPlayer) = (mode, local);
        }
    }
}
