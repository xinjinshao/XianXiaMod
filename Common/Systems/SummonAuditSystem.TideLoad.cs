using System;
using System.Diagnostics;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditTideAttackLoad(SpiritTideSystem system, Action<bool, string> check)
    {
        const int count = 48, samples = 240;
        int[] types = { ModContent.NPCType<WanderingSpiritSlime>(), ModContent.NPCType<ShatteredJadeWorm>(),
            ModContent.NPCType<TalismanBat>(), ModContent.NPCType<IronShardSpirit>(),
            ModContent.NPCType<MiasmaFlowerMoth>(), ModContent.NPCType<ThunderPatternHawk>() };
        var slots = Enumerable.Range(0, Main.maxNPCs).Where(i => !Main.npc[i].active).Take(count).ToArray();
        if (slots.Length != count) throw new InvalidOperationException("Insufficient NPC slots for tide load");
        var originals = slots.Select(i => Main.npc[i]).ToArray();
        var clients = Netplay.Clients.Take(4).ToArray();
        var targets = Enumerable.Range(0, 4).Select(i => new Player { whoAmI = i, active = true, statLife = 100 }).ToArray();
        var enemies = new SpiritTideEnemies[count];
        try
        {
            for (int i = 0; i < count; i++)
            {
                var npc = Main.npc[slots[i]] = new NPC { whoAmI = slots[i] };
                npc.SetDefaults(types[i % types.Length]);
                npc.active = true;
                npc.Center = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8 + i * 16, 100);
                enemies[i] = npc.GetGlobalNPC<SpiritTideEnemies>();
                int life = npc.lifeMax;
                enemies[i].OnSpawn(npc, new EntitySource_SpawnNPC());
                check(npc.lifeMax == life * 4, $"native tide load tags wave three enemy {i}");
            }
            foreach (int peers in new[] { 2, 4 })
            {
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                for (int peer = 0; peer < peers; peer++)
                {
                    Netplay.Clients[peer] = new RemoteClient { Id = peer, State = 10, IsActive = true, Socket = sockets[peer] };
                    foreach (int slot in slots) NetMessage.SendData(MessageID.SyncNPC, peer, -1, null, slot);
                }
                var packets = sockets.Select(s => s.Sent.Where(p => p.Length > 2 && p[2] == MessageID.SyncNPC).ToArray()).ToArray();
                int bytes = packets.Sum(batch => batch.Sum(packet => packet.Length));
                check(packets.All(batch => batch.Length == count && batch.Sum(p => p.Length) * peers == bytes),
                    $"native tide snapshot: peers={peers}; npcs={count}; packets={packets.Sum(b => b.Length)}; bytes={bytes}");

                var times = new[] { new long[samples], new long[samples] };
                int accepted = 0, cooldown = 0;
                // Alternate order and discard warmup. Only the shared path enters the NPC update scope.
                for (int tick = -32; tick < samples; tick++)
                for (int pass = 0; pass < 2; pass++)
                {
                    int shared = (tick + pass) & 1;
                    long start = Stopwatch.GetTimestamp();
                    if (shared == 1) system.PreUpdateNPCs();
                    for (int i = 0; i < count; i++)
                    for (int peer = 0; peer < peers; peer++)
                        if (enemies[i].CanHitPlayer(Main.npc[slots[i]], targets[peer], ref cooldown)) accepted++;
                    if (shared == 1) system.PostUpdateNPCs();
                    if (tick >= 0) times[shared][tick] = Stopwatch.GetTimestamp() - start;
                }
                check(accepted == (samples + 32) * 2 * count * peers, $"native tide load preserves contact decisions for {peers} peers");
                for (int shared = 0; shared < 2; shared++)
                {
                    var values = times[shared];
                    Array.Sort(values);
                    double us = 1_000_000d / Stopwatch.Frequency;
                    check(values[0] >= 0, FormattableString.Invariant(
                        $"native tide contact load: peers={peers}; shared={shared}; npcs={count}; samples={samples}; medianUs={values[samples / 2] * us:F3}; p95Us={values[samples * 95 / 100 - 1] * us:F3}"));
                }
            }
        }
        finally
        {
            system.PostUpdateNPCs();
            for (int i = 0; i < count; i++) Main.npc[slots[i]] = originals[i];
            clients.CopyTo(Netplay.Clients, 0);
        }
    }
}
