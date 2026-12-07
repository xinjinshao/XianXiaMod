using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditWormLoad(Action<bool, string> check)
    {
        var players = Main.player.Take(4).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(4).Select(buffer => buffer.broadcast).ToArray();
        var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var existingShots = Main.projectile.Where(shot => shot.active).ToHashSet();
        int mode = Main.netMode, local = Main.myPlayer;
        var random = Main.rand;
        void ClearFixture()
        {
            foreach (var npc in Main.npc.Where(npc => npc.active && !existingNpcs.Contains(npc))) npc.active = false;
            foreach (var shot in Main.projectile.Where(shot => shot.active && !existingShots.Contains(shot))) shot.active = false;
        }

        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            foreach (int peers in new[] { 2, 4 })
            foreach (bool updateProjectiles in new[] { false, true })
            {
                int ticks = updateProjectiles ? 240 : 120;
                Main.rand = new Terraria.Utilities.UnifiedRandom(762);
                int center = Main.maxTilesX * 8;
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                for (int i = 0; i < Netplay.Clients.Length; i++)
                    Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peers ? sockets[i] : new AuditOutputSocket(),
                        State = i < peers ? 10 : 0, IsActive = i < peers };
                for (int i = 0; i < peers; i++)
                {
                    Main.player[i] = new Player { whoAmI = i, active = true, statLife = 100,
                        Center = new Vector2(center + (i % 2 == 0 ? -1 : 1) * (800 + 160 * i), 500) };
                    NetMessage.buffer[i].broadcast = true;
                }

                int[] heads = {
                    NPC.NewNPC(new EntitySource_Misc("XianXiaWormLoad"), center - 96, 700, ModContent.NPCType<SpiritVeinWyrm>()),
                    NPC.NewNPC(new EntitySource_Misc("XianXiaWormLoad"), center + 96, 700, ModContent.NPCType<ThunderMarshJiao>())
                };
                check(heads.All(slot => slot >= 0 && slot < Main.maxNPCs), $"native worm load allocates both heads: peers={peers}");
                foreach (int slot in heads) Main.npc[slot].UpdateNPC(slot);
                var chain = Main.npc.Where(npc => npc.active && (heads.Contains(npc.whoAmI) || heads.Contains(npc.realLife))).ToArray();
                check(chain.Length == 24 && chain.Count(npc => npc.realLife == heads[0]) == 8
                    && chain.Count(npc => npc.realLife == heads[1]) == 14,
                    $"native worm load creates both complete registered chains: peers={peers}");
                foreach (var socket in sockets) socket.Sent.Clear();

                var times = new long[ticks];
                int peakProjectiles = 0, projectileUpdates = 0;
                for (int tick = 0; tick < ticks; tick++)
                {
                    long start = Stopwatch.GetTimestamp();
                    foreach (NPC npc in chain) npc.UpdateNPC(npc.whoAmI);
                    if (updateProjectiles)
                    {
                        int updated = 0;
                        for (int i = 0; i < Main.maxProjectiles; i++)
                        {
                            Projectile shot = Main.projectile[i];
                            if (!shot.active || existingShots.Contains(shot)) continue;
                            shot.Update(i);
                            updated++;
                        }
                        peakProjectiles = Math.Max(peakProjectiles, updated);
                        projectileUpdates += updated;
                    }
                    times[tick] = Stopwatch.GetTimestamp() - start;
                    check(chain.All(npc => npc.active && float.IsFinite(npc.Center.X) && float.IsFinite(npc.Center.Y)),
                        $"native worm load preserves every chain entity: peers={peers}; updateProjectiles={updateProjectiles}; tick={tick}");
                }

                Array.Sort(times);
                double medianUs = times[ticks / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = times[ticks * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                var packets = sockets.Select(socket => socket.Sent.Where(packet => packet.Length >= 3 && packet[2] == MessageID.SyncNPC).ToArray()).ToArray();
                int packetCount = packets.Sum(batch => batch.Length);
                int bytes = packets.Sum(batch => batch.Sum(packet => packet.Length));
                var projectilePackets = sockets.SelectMany(socket => socket.Sent).Where(packet => packet.Length >= 3
                    && packet[2] is MessageID.SyncProjectile or MessageID.KillProjectile).ToArray();
                int projectileBytes = projectilePackets.Sum(packet => packet.Length);
                check(packetCount > 0 && packets.All(batch => batch.Length > 0)
                    && (!updateProjectiles || (peakProjectiles > 0 && projectilePackets.Length > 0)), FormattableString.Invariant(
                    $"native worm load: peers={peers}; updateProjectiles={updateProjectiles}; chainNpcs={chain.Length}; ticks={ticks}; npcPackets={packetCount}; npcBytes={bytes}; peakProjectiles={peakProjectiles}; projectileUpdates={projectileUpdates}; projectilePackets={projectilePackets.Length}; projectileBytes={projectileBytes}; medianUs={medianUs:F3}; p95Us={p95Us:F3}"));
                ClearFixture();
            }
        }
        finally
        {
            ClearFixture();
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcasts.Length; i++) NetMessage.buffer[i].broadcast = broadcasts[i];
            (Main.netMode, Main.myPlayer, Main.rand) = (mode, local, random);
        }
    }
}
