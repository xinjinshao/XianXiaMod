using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditArrayLoad(Action<bool, string> check)
    {
        const int fieldsPerPeer = 8;
        const int retirementTick = 60;
        var players = Main.player.Take(4).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(4).Select(buffer => buffer.broadcast).ToArray();
        var fields = new List<Projectile>();
        int mode = Main.netMode, local = Main.myPlayer;
        var random = Main.rand;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var trial = new CultivationSnapshot(20, 3, true, 5, 120, 2, 3, 1, 0, 0, 0, 0);
            int type = ModContent.ProjectileType<BossArrayFieldProjectile>();
            foreach (int peers in new[] { 2, 4 })
            foreach (bool retireSources in new[] { false, true })
            {
                Main.rand = new Terraria.Utilities.UnifiedRandom(541);
                fields.Clear();
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                for (int i = 0; i < Netplay.Clients.Length; i++)
                    Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peers ? sockets[i] : new AuditOutputSocket(),
                        State = i < peers ? 10 : 0, IsActive = i < peers };
                for (int peer = 0; peer < peers; peer++)
                {
                    var actor = new Player { whoAmI = peer, active = true, statLife = 100, Center = new Vector2(Main.maxTilesX * 8 + 480, 400) };
                    Main.player[peer] = actor;
                    NetMessage.buffer[peer].broadcast = true;
                    check(actor.GetModPlayer<XianXiaPlayer>().TryInitializeNetwork(trial), $"array load starts trial source: {peer}/{peers}");
                    for (int i = 0; i < fieldsPerPeer; i++)
                    {
                        var center = new Vector2(Main.maxTilesX * 8 + 64 * i, 700 + 64 * peer);
                        int slot = Projectile.NewProjectile(actor.GetSource_FromThis(), center, Vector2.Zero, type, 10, 0f, Main.maxPlayers);
                        check(slot >= 0 && slot < Main.maxProjectiles, $"native array load allocates projectile: {peers}/{peer}/{i}");
                        fields.Add(Main.projectile[slot]);
                    }
                }

                foreach (var socket in sockets) socket.Sent.Clear();
                int fadeStart = retireSources ? retirementTick : BossArrayFieldProjectile.Lifetime - BossArrayFieldProjectile.FadeTicks;
                var times = new long[fadeStart + BossArrayFieldProjectile.FadeTicks];
                int totalPackets = 0, totalBytes = 0, peakBytes = 0;
                for (int tick = 0; tick < times.Length; tick++)
                {
                    if (retireSources && tick == retirementTick)
                        for (int peer = 0; peer < peers; peer++)
                            Main.player[peer].GetModPlayer<XianXiaPlayer>().tribulationTimer = 0;

                    bool damaging = tick >= BossArrayFieldProjectile.WarningTicks && tick < fadeStart;
                    int remaining = tick <= fadeStart ? BossArrayFieldProjectile.Lifetime - tick : times.Length - tick;
                    check(fields.All(field => field.active && field.timeLeft == remaining && field.ModProjectile.CanDamage() == damaging),
                        $"native concurrent arrays stay in the expected lifetime and damage phase: peers={peers}; retired={retireSources}; tick={tick}");
                    long start = Stopwatch.GetTimestamp();
                    foreach (var field in fields) field.Update(field.whoAmI);
                    times[tick] = Stopwatch.GetTimestamp() - start;

                    bool transition = tick == BossArrayFieldProjectile.WarningTicks || tick == fadeStart;
                    bool expiry = tick == times.Length - 1;
                    int frameBytes = 0;
                    foreach (var socket in sockets)
                    {
                        int sync = 0, kill = 0;
                        foreach (byte[] packet in socket.Sent)
                        {
                            if (packet.Length < 3) continue;
                            switch (packet[2])
                            {
                                case MessageID.SyncProjectile: sync++; break;
                                case MessageID.KillProjectile: kill++; break;
                                default: continue;
                            }
                            frameBytes += packet.Length;
                        }
                        check(sync == (transition ? fields.Count : 0) && kill == (expiry ? fields.Count : 0),
                            $"native array traffic follows phase boundaries: peers={peers}; retired={retireSources}; tick={tick}; sync={sync}; kill={kill}");
                        totalPackets += sync + kill;
                        socket.Sent.Clear();
                    }
                    totalBytes += frameBytes;
                    peakBytes = Math.Max(peakBytes, frameBytes);
                }
                check(fields.All(field => !field.active) && Main.player.Take(peers).All(actor => actor.statLife == 100),
                    $"native array load expires every projectile and leaves the distant test players unharmed: {peers}");
                Array.Sort(times);
                double medianUs = times[times.Length / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = times[times.Length * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                check(totalPackets == fields.Count * peers * 3 && peakBytes > 0,
                    FormattableString.Invariant($"native array load: peers={peers}; retired={retireSources}; peakFields={fields.Count}; ticks={times.Length}; projectilePackets={totalPackets}; projectileBytes={totalBytes}; peakTickBytes={peakBytes}; medianUs={medianUs:F3}; p95Us={p95Us:F3}"));
            }
        }
        finally
        {
            foreach (var field in fields) field.active = false;
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcasts.Length; i++) NetMessage.buffer[i].broadcast = broadcasts[i];
            (Main.netMode, Main.myPlayer, Main.rand) = (mode, local, random);
        }
    }
}
