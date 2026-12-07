using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Buffs;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCompanionLoad(Action<bool, string> check)
    {
        const int ticks = 120, spiritsPerPeer = 2;
        var players = Main.player.Take(4).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(4).Select(buffer => buffer.broadcast).ToArray();
        var spirits = new List<Projectile>();
        var npcs = (NPC[])Main.npc.Clone();
        int mode = Main.netMode, local = Main.myPlayer;
        var random = Main.rand;
        int targetSlot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        check(targetSlot >= 0, "native companion load has a free NPC slot");
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var center = new Vector2(Main.maxTilesX * 8 + 1400, 160);
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active)
                    Main.npc[i] = new NPC { whoAmI = i, Center = center - new Vector2(64, 0) };
            Main.npc[targetSlot] = new NPC();
            NPC target = Main.npc[targetSlot];
            target.SetDefaults(NPCID.BlueSlime);
            target.whoAmI = targetSlot;
            target.active = true;
            target.life = target.lifeMax = 1000;
            target.Center = center + new Vector2(430, 0);
            int type = ModContent.ProjectileType<ArchivedSoulSpirit>();
            int buff = ModContent.BuffType<ArchivedSoulSpiritBuff>();
            foreach (int peers in new[] { 2, 4 })
            foreach (bool assignedTarget in new[] { true, false })
            {
                Main.rand = new Terraria.Utilities.UnifiedRandom(912);
                spirits.Clear();
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                for (int i = 0; i < Netplay.Clients.Length; i++)
                    Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peers ? sockets[i] : new AuditOutputSocket(),
                        State = i < peers ? 10 : 0, IsActive = i < peers };
                for (int peer = 0; peer < peers; peer++)
                {
                    var actor = new Player { whoAmI = peer, active = true, maxMinions = 4,
                        MinionAttackTargetNPC = assignedTarget ? targetSlot : -1, Center = center + new Vector2(0, peer * 24) };
                    Main.player[peer] = actor;
                    NetMessage.buffer[peer].broadcast = true;
                    actor.AddBuff(buff, ticks + 30);
                    for (int i = 0; i < spiritsPerPeer; i++)
                    {
                        int slot = Projectile.NewProjectile(new EntitySource_Misc("XianXiaCompanionLoad"), actor.Center,
                            Vector2.Zero, type, 10, 0, peer);
                        check(slot >= 0 && slot < Main.maxProjectiles, $"native companion load allocates spirit: {peers}/{peer}/{i}");
                        Projectile spirit = Main.projectile[slot];
                        check(target.CanBeChasedBy(spirit) && Collision.CanHitLine(spirit.position, spirit.width, spirit.height,
                            target.position, target.width, target.height), $"native companion load has a visible target: {peers}/{peer}/{i}");
                        spirit.ModProjectile.AI();
                        check(spirit.velocity.X > 0, $"native companion AI steers toward the visible target: peers={peers}; assigned={assignedTarget}; owner={peer}; spirit={i}");
                        spirits.Add(spirit);
                    }
                }

                foreach (var socket in sockets) socket.Sent.Clear();
                var times = new long[ticks];
                for (int tick = 0; tick < ticks; tick++)
                {
                    for (int peer = 0; peer < peers; peer++) Main.player[peer].slotsMinions = 0;
                    long start = Stopwatch.GetTimestamp();
                    foreach (var spirit in spirits) spirit.Update(spirit.whoAmI);
                    times[tick] = Stopwatch.GetTimestamp() - start;
                    check(spirits.All(spirit => spirit.active && ((ArchivedSoulSpirit)spirit.ModProjectile).CanAct
                        && float.IsFinite(spirit.Center.X) && float.IsFinite(spirit.Center.Y)),
                        $"native dedicated companion updates preserve every bonded spirit: {peers}/{tick}");
                }

                Array.Sort(times);
                double medianUs = times[ticks / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = times[ticks * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                var packets = sockets.SelectMany(socket => socket.Sent).Where(packet => packet.Length >= 3
                    && packet[2] is MessageID.SyncProjectile or MessageID.KillProjectile).ToArray();
                check(packets.Length == 0
                    && !Main.projectile.Any(shot => shot.active && shot.type == ModContent.ProjectileType<ContractSpiritBolt>()
                        && shot.owner >= 0 && shot.owner < peers), FormattableString.Invariant(
                    $"native companion load: peers={peers}; assignedTarget={assignedTarget}; spirits={spirits.Count}; ticks={ticks}; projectilePackets={packets.Length}; projectileBytes={packets.Sum(packet => packet.Length)}; medianUs={medianUs:F3}; p95Us={p95Us:F3}"));
                if (assignedTarget)
                    AuditCompanionVolleyTransport(check, spirits, peers);
                foreach (var spirit in spirits) spirit.active = false;
            }
        }
        finally
        {
            foreach (var spirit in spirits) spirit.active = false;
            npcs.CopyTo(Main.npc, 0);
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcasts.Length; i++) NetMessage.buffer[i].broadcast = broadcasts[i];
            (Main.netMode, Main.myPlayer, Main.rand) = (mode, local, random);
        }
    }

    private static void AuditCompanionVolleyTransport(Action<bool, string> check, List<Projectile> spirits, int peers)
    {
        var previous = Main.projectile.Where(shot => shot.active).ToHashSet();
        var connection = Netplay.Connection;
        int mode = Main.netMode, local = Main.myPlayer;
        int boltType = ModContent.ProjectileType<ContractSpiritBolt>();
        IEnumerable<Projectile> Bolts(int owner) => Main.projectile.Where(shot =>
            shot.active && !previous.Contains(shot) && shot.type == boltType && shot.owner == owner);
        int emittedPackets = 0, emittedBytes = 0;
        try
        {
            for (int peer = 0; peer < peers; peer++)
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = peer;
                var outgoing = new AuditOutputSocket(true);
                Netplay.Connection = new RemoteServer { Socket = outgoing };
                Projectile spirit = spirits.First(shot => shot.owner == peer);
                spirit.ai[0] = 89;
                spirit.ModProjectile.AI();
                Projectile[] issued = Bolts(peer).ToArray();
                check(issued.Length == 3 && issued.Select(shot => shot.identity).Distinct().Count() == 3,
                    $"native companion owner fires three distinct bolts: {peers}/{peer}");
                var expected = issued.ToDictionary(shot => shot.identity, shot => (shot.damage, shot.velocity));
                outgoing.Sent.Clear();
                foreach (Projectile shot in issued)
                    NetMessage.SendData(MessageID.SyncProjectile, number: shot.whoAmI);
                byte[][] packets = outgoing.Sent.Where(packet => packet.Length >= 3 && packet[2] == MessageID.SyncProjectile).ToArray();
                check(packets.Length == 3, $"native companion volley encodes three projectile packets: {peers}/{peer}");
                emittedPackets += packets.Length;
                emittedBytes += packets.Sum(packet => packet.Length);
                foreach (Projectile shot in issued) shot.active = false;

                Main.netMode = NetmodeID.Server;
                Main.myPlayer = Main.maxPlayers;
                for (int replay = 0; replay < 2; replay++)
                {
                    foreach (byte[] packet in packets)
                    {
                        byte[] payload = packet[2..];
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        var buffer = new MessageBuffer { whoAmI = peer, readBuffer = payload, reader = reader };
                        buffer.GetData(0, payload.Length, out int kind);
                        check(kind == MessageID.SyncProjectile, $"native server decodes owner companion bolt: {peers}/{peer}/{replay}");
                    }
                    var received = Bolts(peer).ToArray();
                    check(received.Length == 3 && received.All(shot => expected.TryGetValue(shot.identity, out var original)
                        && shot.damage == original.damage && shot.velocity == original.velocity && shot.DamageType == DamageClass.Summon),
                        $"native companion volley retains owner, damage and spread without duplicate slots: {peers}/{peer}/{replay}");
                }
            }
            check(Main.projectile.Count(shot => shot.active && !previous.Contains(shot) && shot.type == boltType) == peers * 3,
                $"native companion volley transport: peers={peers}; bolts={peers * 3}; clientPackets={emittedPackets}; clientBytes={emittedBytes}");
        }
        finally
        {
            foreach (Projectile shot in Main.projectile.Where(shot => shot.active && !previous.Contains(shot))) shot.active = false;
            (Main.netMode, Main.myPlayer, Netplay.Connection) = (mode, local, connection);
        }
    }
}
