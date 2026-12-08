using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCoreLoad(Action<bool, string> check)
    {
        const int ticks = 700;
        var players = Main.player.Take(4).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(4).Select(buffer => buffer.broadcast).ToArray();
        var oldNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var oldShots = Main.projectile.Where(shot => shot.active).ToHashSet();
        var progress = ModContent.GetInstance<DownedBossSystem>();
        var world = new TagCompound();
        progress.SaveWorldData(world);
        var random = Main.rand;
        int mode = Main.netMode, local = Main.myPlayer;
        void ClearFixture()
        {
            foreach (var npc in Main.npc.Where(npc => npc.active && !oldNpcs.Contains(npc))) npc.active = false;
            foreach (var shot in Main.projectile.Where(shot => shot.active && !oldShots.Contains(shot))) shot.active = false;
        }

        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var center = Enumerable.Range(0, 12).Select(i => new Vector2(Main.maxTilesX * 8 + i * 220, 350))
                .FirstOrDefault(point => !Collision.SolidCollision(point - new Vector2(190), 380, 380, true));
            check(center != Vector2.Zero, "native core load finds an open area for the archive shield");
            foreach (int peers in new[] { 2, 4 })
            foreach (var route in Enum.GetValues<DownedBossSystem.EndgameRoute>().Where(route => route != DownedBossSystem.EndgameRoute.None))
            {
                progress.LoadWorldData(new TagCompound { ["chosenRoute"] = (int)route });
                Main.rand = new Terraria.Utilities.UnifiedRandom(1189);
                var sockets = Enumerable.Range(0, peers).Select(_ => new AuditOutputSocket(true)).ToArray();
                for (int i = 0; i < Netplay.Clients.Length; i++)
                    Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peers ? sockets[i] : new AuditOutputSocket(),
                        State = i < peers ? 10 : 0, IsActive = i < peers };
                for (int peer = 0; peer < peers; peer++)
                {
                    Main.player[peer] = new Player { whoAmI = peer, active = true, statLife = 1000, immune = true,
                        Center = center + new Vector2(640 + 64 * peer, 120) };
                    NetMessage.buffer[peer].broadcast = true;
                }

                int slot = NPC.NewNPC(new EntitySource_Misc("XianXiaCoreLoad"), (int)center.X, (int)center.Y,
                    ModContent.NPCType<OldHeavenDaoCore>());
                check(slot >= 0 && slot < Main.maxNPCs, $"native core load allocates final boss: peers={peers}");
                NPC core = Main.npc[slot];
                core.Center = center;
                core.target = 0;
                var coreModule = (OldHeavenDaoCore)core.ModNPC;
                Player firstTarget = Main.player[0];
                core.ai[2] = 270 - OldHeavenDaoCore.ModuleWarningTicks;
                coreModule.AI();
                check(core.ai[1] == OldHeavenDaoCore.ModuleWarningTicks - 1,
                    "native final boss starts a complete warning for its original target");
                for (int frame = 0; frame < OldHeavenDaoCore.ModuleWarningTicks - 2; frame++)
                    coreModule.AI();
                check(core.ai[1] == 1, "native final boss reaches the last warning frame before target replacement");

                var beforeHandoffShots = Main.projectile.Where(shot => shot.active).ToHashSet();
                Main.player[0] = new Player { whoAmI = 0, active = true, Center = firstTarget.Center + new Vector2(0, 32) };
                coreModule.AI();
                check(core.ai[1] == 0 && core.ai[2] == 0 && core.netUpdate
                    && !Main.projectile.Any(shot => shot.active && !beforeHandoffShots.Contains(shot)),
                    "native same-slot replacement cancels the warning on its last frame without releasing an attack");
                core.ai[2] = 270 - OldHeavenDaoCore.ModuleWarningTicks;
                coreModule.AI();
                check(core.ai[1] == OldHeavenDaoCore.ModuleWarningTicks - 1
                    && core.ai[0] == MathF.Floor(Main.player[0].Center.X) && core.ai[3] == MathF.Floor(Main.player[0].Center.Y),
                    "native replacement target receives the full warning at the replacement position");
                Main.player[0] = firstTarget;
                coreModule.AI();
                core.life = core.lifeMax / 4;
                int compression = ModContent.ProjectileType<CoreArchiveCompressionProjectile>();
                int blade = ModContent.ProjectileType<CoreSeveranceBladeProjectile>();
                int peakNpcs = 0, peakShots = 0;
                bool sawCompression = false, sawBlade = false, sawRouteWarning = false;
                int retiredTarget = -1;
                var times = new long[ticks];
                foreach (var socket in sockets) socket.Sent.Clear();
                for (int tick = 0; tick < ticks; tick++)
                {
                    if (tick == ticks / 2)
                    {
                        retiredTarget = core.target;
                        check(retiredTarget >= 0 && retiredTarget < peers && !Main.player[retiredTarget].dead,
                            "native dense core encounter has an active target before the handoff");
                        Main.player[retiredTarget].dead = true;
                    }
                    long start = Stopwatch.GetTimestamp();
                    int activeNpcs = 0, activeShots = 0;
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || oldNpcs.Contains(npc)) continue;
                        npc.UpdateNPC(i);
                        activeNpcs++;
                    }
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile shot = Main.projectile[i];
                        if (!shot.active || oldShots.Contains(shot)) continue;
                        sawCompression |= shot.type == compression;
                        sawBlade |= shot.type == blade;
                        shot.Update(i);
                        activeShots++;
                    }
                    times[tick] = Stopwatch.GetTimestamp() - start;
                    if (tick == ticks / 2)
                        check(core.target != retiredTarget && BossTargeting.HasLivingTarget(core),
                            $"native core reacquires a living target during the dense encounter: peers={peers}; route={route}");
                    peakNpcs = Math.Max(peakNpcs, activeNpcs);
                    peakShots = Math.Max(peakShots, activeShots);
                    if (!sawRouteWarning && core.ai[1] > 0)
                    {
                        using var stream = new MemoryStream();
                        using var writer = new BinaryWriter(stream);
                        core.ModNPC.SendExtraAI(writer);
                        byte[] state = stream.ToArray();
                        if (state[0] == 1)
                        {
                            check(state[3] == (byte)route, $"native core warning captures the chosen route: peers={peers}; route={route}");
                            sawRouteWarning = true;
                        }
                    }
                }

                check(core.active && sawCompression && sawRouteWarning && peakNpcs == 5 && peakShots >= 4
                    && sawBlade == (route == DownedBossSystem.EndgameRoute.SeverHeaven),
                    $"native core load runs the shield and route barrage: peers={peers}; route={route}; peakNpcs={peakNpcs}; peakShots={peakShots}");
                Array.Sort(times);
                double medianUs = times[ticks / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = times[ticks * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                var packets = sockets.SelectMany(socket => socket.Sent).Where(packet => packet.Length >= 3).ToArray();
                var npcPackets = packets.Where(packet => packet[2] == MessageID.SyncNPC).ToArray();
                var shotPackets = packets.Where(packet => packet[2] is MessageID.SyncProjectile or MessageID.KillProjectile).ToArray();
                var perPeer = sockets.Select(socket => (
                    Npcs: socket.Sent.Count(packet => packet.Length >= 3 && packet[2] == MessageID.SyncNPC),
                    Shots: socket.Sent.Count(packet => packet.Length >= 3 && packet[2] is MessageID.SyncProjectile or MessageID.KillProjectile)
                )).ToArray();
                check(perPeer.All(count => count.Npcs == perPeer[0].Npcs && count.Shots == perPeer[0].Shots),
                    $"native core updates reach all observer slots evenly after target handoff: peers={peers}; route={route}");
                check(npcPackets.Length > 0 && shotPackets.Length > 0, FormattableString.Invariant(
                    $"native core load: peers={peers}; route={route}; ticks={ticks}; peakNpcs={peakNpcs}; peakShots={peakShots}; npcPackets={npcPackets.Length}; npcBytes={npcPackets.Sum(packet => packet.Length)}; projectilePackets={shotPackets.Length}; projectileBytes={shotPackets.Sum(packet => packet.Length)}; medianUs={medianUs:F3}; p95Us={p95Us:F3}"));
                ClearFixture();

                int archiveSlot = NPC.NewNPC(new EntitySource_Misc("XianXiaArchiveWarningHandoff"), (int)center.X, (int)center.Y,
                    ModContent.NPCType<OldHeavenDaoCore>());
                check(archiveSlot >= 0 && archiveSlot < Main.maxNPCs, "native archive handoff fixture allocates the boss");
                NPC archiveNpc = Main.npc[archiveSlot];
                archiveNpc.Center = center;
                archiveNpc.target = 0;
                archiveNpc.life = archiveNpc.lifeMax / 4;
                Main.player[0].dead = false;
                var archive = (OldHeavenDaoCore)archiveNpc.ModNPC;
                for (int frame = 0; frame < OldHeavenDaoCore.ArchiveWarningTicks - 1; frame++)
                    archive.AI();
                Main.player[0] = new Player { whoAmI = 0, active = true, Center = Main.player[0].Center + new Vector2(0, 32) };
                archive.AI();
                int OwnedLocks() => Main.npc.Count(npc => npc.active && !oldNpcs.Contains(npc)
                    && npc.ModNPC is Content.NPCs.Enemies.CoreArchiveLockNPC);
                bool HasCompression() => Main.projectile.Any(shot => shot.active && !oldShots.Contains(shot) && shot.type == compression);
                check(!archive.ArchiveShieldActive && OwnedLocks() == 0 && !HasCompression(),
                    "native last-frame archive handoff cancels the first warning without creating locks or compression");
                var activePeers = Main.player.Take(peers).Select(player => player.active).ToArray();
                for (int peer = 0; peer < peers; peer++)
                    Main.player[peer].active = false;
                for (int frame = 0; frame < 3; frame++)
                {
                    archiveNpc.netUpdate = false;
                    archive.AI();
                    check(!archive.ArchiveShieldActive && OwnedLocks() == 0 && !HasCompression()
                        && archiveNpc.timeLeft <= 30 && (frame == 0 || !archiveNpc.netUpdate),
                        "native archive recovery waits for a valid target while the boss retreats without redundant updates");
                }
                for (int peer = 0; peer < peers; peer++)
                    Main.player[peer].active = activePeers[peer];
                for (int frame = 0; frame < OldHeavenDaoCore.ArchiveRecoveryTicks + OldHeavenDaoCore.ArchiveWarningTicks - 1; frame++)
                {
                    archive.AI();
                    check(!archive.ArchiveShieldActive && OwnedLocks() == 0 && !HasCompression(),
                        "native archive replacement remains harmless through recovery and the fresh warning");
                }
                archive.AI();
                check(archive.ArchiveShieldActive && OwnedLocks() == 4 && HasCompression(),
                    "native archive shield starts only after the replacement target receives the complete warning");
                Projectile activeCompression = Main.projectile.Single(shot => shot.active && !oldShots.Contains(shot)
                    && shot.type == compression);
                activeCompression.timeLeft = CoreArchiveCompressionProjectile.Lifetime - CoreArchiveCompressionProjectile.WarningTicks;
                check(activeCompression.ModProjectile.CanDamage() == true,
                    "native compression has finished its own warning and can damage before the retreat");
                var archiveLocks = Main.npc.Where(npc => npc.active && !oldNpcs.Contains(npc)
                    && npc.ModNPC is Content.NPCs.Enemies.CoreArchiveLockNPC).ToArray();
                var itemsBeforeRetreat = Main.item.Where(item => item.active).ToHashSet();
                int[] killsBeforeRetreat = (int[])NPC.killCount.Clone();
                foreach (var socket in sockets) socket.Sent.Clear();
                for (int peer = 0; peer < peers; peer++)
                    Main.player[peer].active = false;
                archive.AI();
                check(!archiveNpc.immortal && !archiveNpc.dontTakeDamage && !archive.ArchiveShieldActive
                    && archiveLocks.All(npc => !npc.active && npc.damage == 0),
                    "native target loss removes the active archive shield and retires all lock NPCs");
                AuditArchiveRemovalPackets(check, sockets, archiveLocks);
                check(activeCompression.ModProjectile.CanDamage() == false,
                    "native orphaned compression cannot deal damage before its next update");
                for (int frame = 0; frame < 8 && activeCompression.active; frame++)
                    activeCompression.Update(activeCompression.whoAmI);
                AuditArchiveCompressionRemoval(check, sockets, activeCompression);
                check(!activeCompression.active && NPC.killCount.SequenceEqual(killsBeforeRetreat)
                    && Main.item.Where(item => item.active).ToHashSet().SetEquals(itemsBeforeRetreat),
                    "native compression fades and archive cleanup grants neither loot nor kill credit");
                for (int peer = 0; peer < peers; peer++)
                    Main.player[peer].active = activePeers[peer];
                ClearFixture();
            }
        }
        finally
        {
            ClearFixture();
            progress.LoadWorldData(world);
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcasts.Length; i++) NetMessage.buffer[i].broadcast = broadcasts[i];
            (Main.netMode, Main.myPlayer, Main.rand) = (mode, local, random);
        }
    }

    private static void AuditArchiveCompressionRemoval(Action<bool, string> check, AuditOutputSocket[] sockets, Projectile compression)
    {
        int slot = compression.whoAmI;
        int mode = Main.netMode, local = Main.myPlayer;
        var connection = Netplay.Connection;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            for (int peer = 0; peer < sockets.Length; peer++)
            {
                byte[][] removals = sockets[peer].Sent.Where(packet => packet.Length >= 6 && packet[2] == MessageID.KillProjectile
                    && BitConverter.ToInt16(packet, 3) == compression.identity && packet[5] == compression.owner).ToArray();
                check(removals.Length == 1, $"native archive cleanup sends one compression removal to observer {peer}");
                Main.myPlayer = peer;
                Netplay.Connection = new RemoteServer();
                var replica = new Projectile { active = true, whoAmI = slot, identity = compression.identity, owner = compression.owner };
                Main.projectile[slot] = replica;
                for (int replay = 0; replay < 2; replay++)
                {
                    foreach (byte[] packet in removals)
                    {
                        byte[] payload = packet[2..];
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        var buffer = new MessageBuffer { whoAmI = Main.maxPlayers + 1, readBuffer = payload, reader = reader };
                        buffer.GetData(0, payload.Length, out int kind);
                        check(kind == MessageID.KillProjectile, "official projectile decoder accepts the compression removal");
                    }
                    check(!replica.active, $"official observer {peer} clears compression after removal packet replay {replay}");
                }
            }
        }
        finally
        {
            Main.projectile[slot] = compression;
            Netplay.Connection = connection;
            (Main.netMode, Main.myPlayer) = (mode, local);
        }
    }

    private static void AuditArchiveRemovalPackets(Action<bool, string> check, AuditOutputSocket[] sockets, NPC[] locks)
    {
        int[] slots = locks.Select(npc => npc.whoAmI).OrderBy(slot => slot).ToArray();
        int mode = Main.netMode, local = Main.myPlayer;
        var connection = Netplay.Connection;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            for (int peer = 0; peer < sockets.Length; peer++)
            {
                byte[][] removals = sockets[peer].Sent.Where(packet => packet.Length >= 5 && packet[2] == MessageID.SyncNPC).ToArray();
                check(removals.Select(packet => (int)BitConverter.ToInt16(packet, 3)).OrderBy(slot => slot).SequenceEqual(slots),
                    $"native archive cleanup sends one packet per lock to observer {peer}");
                Main.myPlayer = peer;
                Netplay.Connection = new RemoteServer();
                foreach (int slot in slots)
                    Main.npc[slot] = new NPC { whoAmI = slot, active = true, life = 1 };
                for (int replay = 0; replay < 2; replay++)
                {
                    foreach (byte[] packet in removals)
                    {
                        byte[] payload = packet[2..];
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        var buffer = new MessageBuffer { whoAmI = Main.maxPlayers + 1, readBuffer = payload, reader = reader };
                        buffer.GetData(0, payload.Length, out int kind);
                        check(kind == MessageID.SyncNPC, "official NPC decoder accepts the archive removal packet");
                    }
                    check(slots.All(slot => !Main.npc[slot].active),
                        $"official observer {peer} clears all retired locks after archive packet replay {replay}");
                }
            }
        }
        finally
        {
            foreach (NPC archive in locks) Main.npc[archive.whoAmI] = archive;
            Netplay.Connection = connection;
            (Main.netMode, Main.myPlayer) = (mode, local);
        }
    }
}
