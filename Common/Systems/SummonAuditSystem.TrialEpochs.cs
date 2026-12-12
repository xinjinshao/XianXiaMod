using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSnapshotDelivery(Action<bool, string> check, AuditOutputSocket[] sockets,
        XianXiaPlayer authority, Func<byte[], int> decode)
    {
        var original = authority.CaptureSnapshot();
        var player = Main.player[0];
        var connection = Netplay.Connection;
        var context = (Main.netMode, Main.myPlayer, CultivationNetworkingSystem.ClientSnapshots[0]);
        try
        {
            byte[] Send(int destination, int energy)
            {
                int[] before = sockets.Select(socket => socket.Sent.Count).ToArray();
                authority.spiritualEnergy = energy;
                authority.SyncPlayer(destination, -1, false);
                byte[] frame = sockets[Math.Max(destination, 0)].Sent.Last();
                for (int peer = 0; peer < sockets.Length; peer++)
                {
                    bool receives = destination == -1 || destination == peer;
                    check(sockets[peer].Sent.Count == before[peer] + (receives ? 1 : 0)
                        && (!receives || sockets[peer].Sent.Last().SequenceEqual(frame)),
                        $"native cultivation snapshot reaches only intended clients: {destination}/{peer}");
                }
                return frame;
            }

            byte[] first = Send(-1, 21);
            byte[] directed = Send(2, 22);
            byte[] latest = Send(-1, 23);
            long Order(byte[] frame) => BitConverter.ToInt64(frame, frame.Length - sizeof(long));
            check(Order(first) > 0 && Order(first) < Order(directed) && Order(directed) < Order(latest),
                "native directed and broadcast snapshots share increasing delivery order");
            foreach (int peer in new[] { 0, 1, 2 })
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = peer;
                Netplay.Connection = new RemoteServer();
                CultivationNetworkingSystem.ClientSnapshots[0] = 0;
                XianXiaPlayer Replica()
                {
                    Main.player[0] = new Player { whoAmI = 0, active = true, statLife = 100 };
                    var copy = Main.player[0].GetModPlayer<XianXiaPlayer>();
                    copy.ApplySnapshot(original);
                    return copy;
                }
                var replica = Replica();
                byte[] start = peer == 2 ? directed : first;
                check(decode(start) == MessageID.ModPacket
                    && replica.CaptureSnapshot() == (original with { Energy = peer == 2 ? 22 : 21 }),
                    $"native snapshot decoder accepts first delivery for peer {peer}");
                check(decode(latest) == MessageID.ModPacket
                    && replica.CaptureSnapshot() == (original with { Energy = 23 }),
                    $"native snapshot decoder accepts a newer broadcast across sequence gaps for peer {peer}");
                decode(start);
                check(replica.CaptureSnapshot() == (original with { Energy = 23 }),
                    $"native delayed snapshot cannot roll back peer {peer}");
                var replacement = Replica();
                decode(latest);
                decode(first);
                check(replacement.CaptureSnapshot() == original
                    && CultivationNetworkingSystem.ClientSnapshots[0] == Order(latest),
                    $"native duplicate and delayed packets cannot overwrite a replacement slot for peer {peer}");
            }
        }
        finally
        {
            (Main.netMode, Main.myPlayer, CultivationNetworkingSystem.ClientSnapshots[0]) = context;
            Main.player[0] = player;
            Netplay.Connection = connection;
            authority.ApplySnapshot(original);
        }
    }

    private static void AuditTrialEpochs(Action<bool,string> check)
    {
        Player previous = Main.player[0]; int mode = Main.netMode, local = Main.myPlayer;
        var connection = Netplay.Connection;
        var clients = (RemoteClient[])Netplay.Clients.Clone(); var broadcast = NetMessage.buffer.Take(3).Select(b => b.broadcast).ToArray();
        long snapshotHistory = CultivationNetworkingSystem.ClientSnapshots[0];
        long[] history = (long[])TribulationEpochSystem.ClientLastSeen.Clone(); var shots = new List<Projectile>();
        var mod = ModContent.GetInstance<global::XianXia.XianXia>();
        byte[] LastEpoch(AuditOutputSocket output) => output.Sent.Last(packet =>
            packet.Length >= 13 && packet[2] == MessageID.ModPacket && packet[^10] == 14 && packet[^9] == 0);
        void Deliver(byte[] payload,int sender = 256) { using var stream = new MemoryStream(payload); mod.HandlePacket(new BinaryReader(stream),sender); }
        int Decode(byte[] packet)
        {
            check(BitConverter.ToUInt16(packet, 0) == packet.Length, "native trial packet has a matching frame length");
            byte[] payload = packet[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = Main.maxPlayers + 1, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            return kind;
        }
        byte[] ShotWire(Projectile shot) { using var stream = new MemoryStream(); shot.ModProjectile.SendExtraAI(new BinaryWriter(stream)); return stream.ToArray(); }
        void ReadShot(Projectile shot,byte[] payload) { using var stream = new MemoryStream(payload); shot.ModProjectile.ReceiveExtraAI(new BinaryReader(stream)); }
        Projectile Spawn(IEntitySource source) {
            int index = Projectile.NewProjectile(source,new Vector2(Main.maxTilesX * 8,400),Vector2.Zero,ModContent.ProjectileType<BossArrayFieldProjectile>(),10,0,Main.maxPlayers);
            if (index < 0 || index >= Main.maxProjectiles) throw new InvalidOperationException("No native trial epoch projectile slot");
            Projectile shot = Main.projectile[index]; shot.timeLeft = 50; shots.Add(shot); return shot;
        }
        try {
            Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
            var outputs = Enumerable.Range(0,3).Select(_ => new AuditOutputSocket(true)).ToArray();
            for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < 3 ? outputs[i] : new AuditOutputSocket(), State = i < 3 ? 10 : 0, IsActive = i < 3 };
            for (int i = 0; i < 3; i++) NetMessage.buffer[i].broadcast = true;
            var authority = new Player { whoAmI = 0, active = true, statLife = 100 }; authority.Center = new Vector2(Main.maxTilesX * 8,400); Main.player[0] = authority;
            var state = authority.GetModPlayer<XianXiaPlayer>();
            var active = new CultivationSnapshot(20,3,true,5,120,2,3,1,0,0,0,0);
            check(state.TryInitializeNetwork(active),"native trial epoch fixture imports actual active trial state");
            AuditSnapshotDelivery(check, outputs, state, Decode);
            long firstSession = state.TribulationSession; var system = new TribulationEpochSystem(); system.PostUpdatePlayers();
            byte[] first = LastEpoch(outputs[0]);
            check(BitConverter.ToInt64(first,first.Length - 8) == firstSession && firstSession > 0,
                "native trial authority emits ten-byte opcode14 matching hostile source session to captured socket");
            check(LastEpoch(outputs[1]).SequenceEqual(first) && LastEpoch(outputs[2]).SequenceEqual(first),"native trial epoch broadcasts identical source identity to owner observers and joining peer");
            int[] counts = outputs.Select(o => o.Sent.Count).ToArray(); system.PostUpdatePlayers(); system.PostUpdatePlayers();
            check(outputs.Select(o => o.Sent.Count).SequenceEqual(counts),"native unchanged trial epoch is not broadcast every update");
            authority.GetModPlayer<TribulationEpochSyncPlayer>().SyncPlayer(2,-1,false);
            check(outputs[2].Sent.Count == counts[2] + 1 && outputs[0].Sent.Count == counts[0] && LastEpoch(outputs[2]).SequenceEqual(first),
                "native registered late-join sync resends current trial identity only to requested peer");
            Projectile firstShot = Spawn(authority.GetSource_FromThis()); byte[] firstShotWire = ShotWire(firstShot);
            check(firstShot.ModProjectile.CanDamage() == true && BitConverter.ToInt64(firstShotWire,11) == firstSession,"native trial hazard captures the same authority identity as synchronization");
            for (int peer = 0; peer < outputs.Length; peer++)
                NetMessage.SendData(MessageID.SyncProjectile, remoteClient: peer, number: firstShot.whoAmI);
            state.tribulationTimer = 0; system.PostUpdatePlayers(); byte[] retired = LastEpoch(outputs[0]);
            check(BitConverter.ToInt64(retired,retired.Length - 8) < -firstSession && firstShot.ModProjectile.CanDamage() == false,"native trial retirement advances identity and immediately stops old authority hazards");
            check(state.TryRetryTribulation(),"native actual trial retry starts another session");
            long secondSession = state.TribulationSession; system.PostUpdatePlayers(); byte[] retry = LastEpoch(outputs[0]);
            check(secondSession > Math.Abs(BitConverter.ToInt64(retired,retired.Length - 8))
                && BitConverter.ToInt64(retry,retry.Length - 8) == secondSession,"native actual retry emits a new active identity beyond retired session");
            Projectile nextShot = Spawn(authority.GetSource_FromThis()); byte[] nextWire = ShotWire(nextShot);
            for (int peer = 0; peer < outputs.Length; peer++)
                NetMessage.SendData(MessageID.SyncProjectile, remoteClient: peer, number: nextShot.whoAmI);
            var expectedShots = new[] { (firstShot.identity, firstShot.owner, firstShot.type, Damaging: false),
                (nextShot.identity, nextShot.owner, nextShot.type, Damaging: true) };
            state.SyncPlayer(1, -1, false);
            byte[] beforeDeactivate = outputs[1].Sent.Last();
            NetMessage.SendData(MessageID.PlayerActive, remoteClient: 1, number: 0, number2: 0);
            byte[] deactivate = outputs[1].Sent.Last(packet => packet[2] == MessageID.PlayerActive);
            NetMessage.SendData(MessageID.PlayerActive, remoteClient: 1, number: 0, number2: 1);
            byte[] activate = outputs[1].Sent.Last(packet => packet[2] == MessageID.PlayerActive);
            firstShot.active = nextShot.active = false;
            foreach (int localClient in new[] { 0,1 }) {
                Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = localClient; Array.Clear(TribulationEpochSystem.ClientLastSeen);
                Netplay.Connection = new RemoteServer();
                var client = new Player { whoAmI = 0, active = true, statLife = 100 }; client.Center = authority.Center; Main.player[0] = client;
                var replica = client.GetModPlayer<XianXiaPlayer>(); replica.ApplySnapshot(active);
                Projectile receiver = Spawn(new EntitySource_Misc("TrialEpochReceiver"));
                ReadShot(receiver,firstShotWire);
                check(receiver.ModProjectile.CanDamage() == false,"native owner/observer trial hazard waits for source identity even with active snapshot");
                Deliver(first[^10..],0); check(replica.TribulationSession == 0,"native trial metadata rejects non-server sender");
                Main.player[0] = null;
                check(Decode(first) == MessageID.ModPacket, "official client decoder accepts trial metadata before player installation");
                Main.player[0] = client;
                system.PostUpdatePlayers();
                check(replica.TribulationSession == firstSession && receiver.ModProjectile.CanDamage() == true,
                    "native deferred trial identity restores matching hazard damage for owner and observer");
                check(Decode(first) == MessageID.ModPacket, "official client decoder accepts active trial metadata");
                check(replica.TribulationSession == firstSession && receiver.ModProjectile.CanDamage() == true && replica.CaptureSnapshot() == active,
                    "native actual mod dispatcher installs matching owner/observer identity without changing resources");
                for (int length = 0; length < 10; length++) { Deliver(retired[^10..][..length]); check(replica.TribulationSession == firstSession && replica.CaptureSnapshot() == active,"native all truncated trial metadata prefixes preserve identity and resources"); }
                check(Decode(retired) == MessageID.ModPacket, "official client decoder accepts trial retirement");
                check(replica.TribulationSession == 0 && receiver.ModProjectile.CanDamage() == false && replica.CaptureSnapshot() == active,
                    "native retirement cancels owner/observer old hazard while older active resource snapshot remains");
                Decode(first); check(receiver.ModProjectile.CanDamage() == false,"native old active trial packet cannot replay after retirement");
                check(Decode(retry) == MessageID.ModPacket, "official client decoder accepts trial retry");
                check(replica.TribulationSession == secondSession && receiver.ModProjectile.CanDamage() == false,"native new trial identity cannot take over old trial projectile");
                ReadShot(receiver,nextWire);
                check(receiver.ModProjectile.CanDamage() == false, "native conflicting trial snapshot cannot bind the old projectile to a new session");
                receiver = Spawn(new EntitySource_Misc("TrialEpochRetryReceiver"));
                ReadShot(receiver,nextWire); check(receiver.ModProjectile.CanDamage() == true,"native matching current trial projectile remains damaging");
                var output = outputs[localClient];
                byte[][] sync = expectedShots.Select(source => output.Sent.LastOrDefault(packet => packet.Length >= 5
                    && packet[2] == MessageID.SyncProjectile && BitConverter.ToInt16(packet, 3) == source.identity)).ToArray();
                check(sync.All(packet => packet != null),
                    $"native trial observer {localClient} receives both projectile identities ({string.Join(",", output.Sent.Select(packet => packet[2]))})");
                foreach (byte[] packet in sync)
                {
                    check(Decode(packet) == MessageID.SyncProjectile, "official trial projectile decoder accepts authority packet");
                }
                foreach (var source in expectedShots)
                {
                    var decoded = Main.projectile.Where(shot => shot.active && shot.type == source.type && shot.owner == source.owner
                        && shot.identity == source.identity).ToArray();
                    check(decoded.Length == 1 && decoded[0].ModProjectile.CanDamage() == source.Damaging,
                        $"native observer {localClient} permits only matching trial projectiles after retry");
                    foreach (Projectile shot in decoded) { shots.Add(shot); shot.active = false; }
                }
                replica.OnEnterWorld(); Decode(retry);
                check(replica.TribulationSession == 0 && receiver.ModProjectile.CanDamage() == false,"native world entry invalidates trial replica and rejects previous identity replay");
                Array.Clear(TribulationEpochSystem.ClientLastSeen); Decode(retry);
                check(replica.TribulationSession == secondSession && receiver.ModProjectile.CanDamage() == true,
                    "native active client replica accepts the current session before slot inactivity");
                system.PostUpdatePlayers();
                client.active = false;
                system.PostUpdatePlayers();
                client.active = true;
                check(replica.TribulationSession == 0 && receiver.ModProjectile.CanDamage() == false,
                    "native inactive client slot clears its session before reuse even without a retirement packet");
                Decode(retry);
                check(replica.TribulationSession == 0 && receiver.ModProjectile.CanDamage() == false && replica.CaptureSnapshot() == active,
                    "native reused client slot rejects the old session while keeping its cultivation snapshot");
                Array.Clear(TribulationEpochSystem.ClientLastSeen); Decode(retry);
                replica.UpdateDead(); client.dead = false;
                Decode(retry); check(replica.TribulationSession == 0 && receiver.ModProjectile.CanDamage() == false,"native death clears local trial source and refuses prior active identity after revival");
                Main.player[0] = new Player { whoAmI = 0, active = true }; Main.player[0].GetModPlayer<XianXiaPlayer>().ApplySnapshot(active);
                Decode(retry); check(Main.player[0].GetModPlayer<XianXiaPlayer>().TribulationSession == 0,"native replacement player in same slot refuses previous occupant identity replay");
                if (localClient == 1)
                {
                    var slotReplica = Main.player[0].GetModPlayer<XianXiaPlayer>();
                    Main.player[0].Center = authority.Center;
                    Main.player[0].statLife = 100;
                    Array.Clear(TribulationEpochSystem.ClientLastSeen);
                    Decode(retry);
                    check(receiver.ModProjectile.CanDamage() == true, "native observer initially sees active trial before slot packet transition");
                    var installed = Main.player[0];
                    Main.player[0] = null;
                    CultivationNetworkingSystem.ClientSnapshots[0] = 0;
                    Decode(beforeDeactivate);
                    Main.player[0] = installed;
                    check(Decode(deactivate) == MessageID.PlayerActive && !Main.player[0].active && slotReplica.TribulationSession == 0,
                        "native slot deactivation clears trial metadata immediately and vanilla still marks the slot inactive");
                    check(Decode(activate) == MessageID.PlayerActive && Main.player[0].active,
                        "native slot activation still reaches vanilla in the same update");
                    var replacement = Main.player[0].GetModPlayer<XianXiaPlayer>();
                    var fresh = active with { Energy = 7 };
                    replacement.ApplySnapshot(fresh);
                    new CultivationNetworkingSystem().PostUpdatePlayers();
                    Decode(beforeDeactivate);
                    check(replacement.CaptureSnapshot() == fresh && CultivationNetworkingSystem.ClientSnapshots[0]
                        == BitConverter.ToInt64(beforeDeactivate, beforeDeactivate.Length - sizeof(long)),
                        "native vanilla disconnect drops pending cultivation state and rejects its replay on immediate slot reuse");
                    Decode(retry);
                    check(receiver.ModProjectile.CanDamage() == false, "native same-update slot reuse rejects the old trial before the next world tick");
                }
            }
            Main.netMode = NetmodeID.Server; Main.player[0] = authority;
            using var forged = new MemoryStream(); using (var writer = new BinaryWriter(forged,System.Text.Encoding.UTF8,true)) { writer.Write((byte)14); writer.Write((byte)0); writer.Write(long.MaxValue); }
            Deliver(forged.ToArray(),0); check(state.TribulationSession == secondSession,"native server ignores client-forged trial epoch");
            var networking = new CultivationNetworkingSystem();
            networking.PostUpdatePlayers();
            state.SyncPlayer(1, -1, false);
            byte[] delayedSnapshot = outputs[1].Sent.Last();
            counts = outputs.Select(output => output.Sent.Count).ToArray();
            authority.active = false;
            networking.PostUpdatePlayers();
            byte[] released = outputs[1].Sent.Last();
            check(outputs[1].Sent.Count == counts[1] + 2 && outputs[2].Sent.Last().SequenceEqual(released),
                "native disconnect broadcasts one snapshot barrier in addition to trial retirement");
            byte[] disconnect = LastEpoch(outputs[1]);
            long disconnectEpoch = BitConverter.ToInt64(disconnect, disconnect.Length - sizeof(long));
            check(disconnectEpoch < -secondSession && LastEpoch(outputs[2]).SequenceEqual(disconnect)
                && outputs[0].Sent.Count == counts[0] && !state.NetworkInitialized,
                "native disconnect retires the last trial for remaining observers before clearing authority state");
            counts = outputs.Select(output => output.Sent.Count).ToArray();
            networking.PostUpdatePlayers();
            check(outputs.Select(output => output.Sent.Count).SequenceEqual(counts), "native inactive source does not repeatedly send retirement");
            authority.active = true;
            check(state.TryInitializeNetwork(active), "native same-slot reconnect accepts its trial snapshot");
            state.SyncPlayer(1, -1, false);
            byte[] freshSnapshot = outputs[1].Sent.Last();
            long reconnectSession = state.TribulationSession;
            counts = outputs.Select(output => output.Sent.Count).ToArray();
            authority.GetModPlayer<TribulationEpochSyncPlayer>().SyncPlayer(1, -1, true);
            byte[] reconnect = LastEpoch(outputs[1]);
            check(reconnectSession > -disconnectEpoch && BitConverter.ToInt64(reconnect, reconnect.Length - sizeof(long)) == reconnectSession
                && outputs[1].Sent.Count == counts[1] + 1 && outputs[0].Sent.Count == counts[0] && outputs[2].Sent.Count == counts[2],
                "native reconnect session advances past prior retirement and reaches only the joining client before broadcast");
            networking.PostUpdatePlayers();
            authority.active = false;
            networking.PostUpdatePlayers();
            byte[] directedRetirement = LastEpoch(outputs[1]);
            check(BitConverter.ToInt64(directedRetirement, directedRetirement.Length - sizeof(long)) < -reconnectSession
                && LastEpoch(outputs[2]).SequenceEqual(directedRetirement),
                "native disconnect retires an active session sent only to a joining client before its first broadcast");

            Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = 1;
            Array.Clear(TribulationEpochSystem.ClientLastSeen);
            var stale = new Player { whoAmI = 0, active = true, statLife = 100 };
            stale.Center = authority.Center;
            Main.player[0] = stale;
            var staleState = stale.GetModPlayer<XianXiaPlayer>();
            staleState.ApplySnapshot(active);
            CultivationNetworkingSystem.ClientSnapshots[0] = 0;
            Decode(released);
            Decode(delayedSnapshot);
            check(staleState.CaptureSnapshot() == default, "native slot release rejects an unseen delayed cultivation packet");
            Decode(freshSnapshot);
            Decode(released);
            check(staleState.CaptureSnapshot() == active, "native delayed release cannot erase a reconnected player");
            Projectile staleReceiver = Spawn(new EntitySource_Misc("TrialEpochStaleReceiver"));
            ReadShot(staleReceiver, nextWire);
            Decode(retry);
            check(staleReceiver.ModProjectile.CanDamage() == true, "native stale observer first sees the prior trial as active");
            Decode(disconnect);
            Decode(retry);
            check(staleState.TribulationSession == 0 && staleState.CaptureSnapshot() == active && staleReceiver.ModProjectile.CanDamage() == false,
                "native disconnect packet stops stale trial damage before player activity or resources synchronize");
            Decode(reconnect);
            Decode(disconnect);
            check(staleState.TribulationSession == reconnectSession && staleReceiver.ModProjectile.CanDamage() == false,
                "native delayed disconnect does not clear a newer session or rearm the old projectile");
            var pending = new Player { whoAmI = 0, statLife = 100 };
            pending.Center = authority.Center;
            Main.player[0] = pending;
            var pendingState = pending.GetModPlayer<XianXiaPlayer>();
            pendingState.ApplySnapshot(active);
            Array.Clear(TribulationEpochSystem.ClientLastSeen);
            Decode(reconnect);
            system.PostUpdatePlayers();
            pending.active = true;
            check(pendingState.TribulationSession == reconnectSession,
                "native initially inactive slot retains fresh metadata sent before activation");
            Main.player[0] = stale;
            Decode(directedRetirement);
            Decode(reconnect);
            check(staleState.TribulationSession == 0 && staleState.CaptureSnapshot() == active,
                "native joining client retires directed trial metadata and rejects a delayed copy");
        } finally {
            CultivationNetworkingSystem.ClientSnapshots[0] = snapshotHistory;
            foreach (Projectile shot in shots) { shot.damage = 0; shot.active = false; }
            Main.player[0] = previous; Main.netMode = mode; Main.myPlayer = local; clients.CopyTo(Netplay.Clients,0);
            Netplay.Connection = connection;
            for (int i = 0; i < 3; i++) NetMessage.buffer[i].broadcast = broadcast[i]; history.CopyTo(TribulationEpochSystem.ClientLastSeen,0);
        }
        check(ReferenceEquals(Main.player[0],previous) && shots.All(p => !p.active) && history.SequenceEqual(TribulationEpochSystem.ClientLastSeen),"native trial epoch audit restores player projectile and replay context");
    }
}
