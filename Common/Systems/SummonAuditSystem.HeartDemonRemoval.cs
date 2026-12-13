using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditHeartDemonRemoval(Action<bool,string> check)
    {
        int slot=Enumerable.Range(0,Main.maxNPCs).First(i=>!Main.npc[i].active);
        NPC original=Main.npc[slot];Player previous=Main.player[0], previousObserver=Main.player[1];
        int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;
        var clients=(RemoteClient[])Netplay.Clients.Clone();var connection=Netplay.Connection;
        bool[] broadcast=NetMessage.buffer.Take(2).Select(b=>b.broadcast).ToArray();
        long[] identities=(long[])NpcEncounterIdentitySystem.ClientLastSeen.Clone(),epochs=(long[])TribulationEpochSystem.ClientLastSeen.Clone();
        var outputs=new[] {new AuditOutputSocket(true),new AuditOutputSocket(true)};
        Projectile[] savedProjectiles = Main.projectile;
        void Decode(byte[] packet, int expectedKind = MessageID.SyncNPC) {
            byte[] payload=packet[2..];
            using var reader=new BinaryReader(new MemoryStream(payload));
            var buffer=new MessageBuffer {whoAmI=256,readBuffer=payload,reader=reader};
            buffer.GetData(0,payload.Length,out int kind);
            check(kind == expectedKind, "official heart receiver decodes the actual native synchronization packet");
        }
        try {
            for(int i=0;i<Netplay.Clients.Length;i++)Netplay.Clients[i]=new RemoteClient {Id=i,Socket=i<2?outputs[i]:new AuditOutputSocket(),State=i<2?10:0,IsActive=i<2};
            for(int i=0;i<2;i++)NetMessage.buffer[i].broadcast=true;
            foreach(int stage in new[] {3,5})foreach(int invalid in Enumerable.Range(0,3)) {
                Main.projectile = savedProjectiles.Select(_ => new Projectile()).ToArray();
                Main.netMode=NetmodeID.Server;Main.myPlayer=Main.maxPlayers;Main.rand=new Terraria.Utilities.UnifiedRandom(322);
                var actor=new Player {whoAmI=0,active=true,statLife=100};actor.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX*8,400);Main.player[0]=actor;
                var state=actor.GetModPlayer<XianXiaPlayer>();state.tribulationKind=XianXiaPlayer.TribulationKind.HeartDemon;state.tribulationTimer=120;state.tribulationStage=stage;
                Main.npc[slot]=new NPC {whoAmI=slot};
                typeof(XianXiaPlayer).GetMethod("SpawnHeartDemonEnemy",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(state,null);
                NPC authority=Main.npc[slot];long session=state.TribulationSession;
                var observer = new Player { whoAmI = 1, active = true, statLife = 100, Center = authority.Center };
                Main.player[1] = observer;
                var heart = authority.GetGlobalNPC<HeartDemonStats>();
                check(authority.target == actor.whoAmI, "native heart demon targets its caster on spawn");
                authority.target = observer.whoAmI;
                authority.netUpdate = false;
                check(NPCLoader.PreAI(authority) && authority.target == actor.whoAmI && authority.netUpdate
                    && heart.TryGetLivingOwner(authority, out var bound) && ReferenceEquals(bound, actor),
                    "native heart AI restores the caster even with a closer observer");
                int contactSlot = 0;
                check(NPCLoader.CanHitPlayer(authority, actor, ref contactSlot) && !NPCLoader.CanHitPlayer(authority, observer, ref contactSlot),
                    "native heart contact harms only the player in the owning trial");
                foreach(var output in outputs)output.Sent.Clear();
                for(int peer=0;peer<2;peer++)NetMessage.SendData(MessageID.SyncNPC,peer,-1,null,slot);
                byte[][] live=outputs.Select(o=>o.Sent.Single(p=>p.Length>2&&p[2]==MessageID.SyncNPC)).ToArray();
                check(live[0].SequenceEqual(live[1]),"native active heart NPC sends identical addressed spawn metadata to owner and observer sockets");
                int projectileType = stage == 3 ? ModContent.ProjectileType<TribulationLightningProjectile>()
                    : ModContent.ProjectileType<BossSpiritBoltProjectile>();
                int shot = Projectile.NewProjectile(authority.GetSource_FromAI(), authority.Center, Vector2.Zero,
                    projectileType, 20, 0f, Main.maxPlayers);
                for (int peer = 0; peer < 2; peer++)
                    NetMessage.SendData(MessageID.SyncProjectile, peer, number: shot);
                byte[][] ranged = outputs.Select(output => output.Sent.Last(packet => packet[2] == MessageID.SyncProjectile)).ToArray();
                Projectile authorityShot = Main.projectile[shot];
                byte[][] warningSpawn = null, warningRemoval = null;
                Projectile warning = null;
                if (stage == 3 && invalid == 0)
                {
                    int warningSlot = Projectile.NewProjectile(authority.GetSource_FromAI(), authority.Center, Vector2.Zero,
                        ModContent.ProjectileType<TribulationWarningLineProjectile>(), 20, 0f, Main.maxPlayers);
                    warning = Main.projectile[warningSlot];
                    warning.timeLeft = 1;
                    for (int peer = 0; peer < 2; peer++)
                        NetMessage.SendData(MessageID.SyncProjectile, peer, number: warningSlot);
                    warningSpawn = outputs.Select(output => output.Sent.Last(packet => packet[2] == MessageID.SyncProjectile)).ToArray();
                }
                foreach(var output in outputs)output.Sent.Clear();
                if(invalid==0)state.tribulationTimer=0;
                else if(invalid==1)actor.dead=true;
                else state.ResetNetworkSession();
                check(!NPCLoader.PreAI(authority)&&!authority.active,"native heart cancellation invokes authoritative removal before broadcast validation");
                byte[][] cancelled=outputs.Select(o=>o.Sent.Single(p=>p.Length>2&&p[2]==MessageID.SyncNPC)).ToArray();
                check(cancelled[0].SequenceEqual(cancelled[1]),"native heart cancellation broadcasts identical removal packet to owner and observer sockets");
                NPCLoader.PreAI(authority);
                check(outputs.All(o=>o.Sent.Count(p=>p.Length>2&&p[2]==MessageID.SyncNPC)==1),"native repeated heart cleanup emits exactly one removal per receiver");
                if (warning != null)
                {
                    warning.Update(warning.whoAmI);
                    check(!warning.active && Main.projectile.Count(projectile => projectile.active) == 1,
                        "native final-frame heart warning expires without producing another projectile on the server");
                    warningRemoval = outputs.Select(output => output.Sent.Single(packet => packet[2] == MessageID.KillProjectile)).ToArray();
                    check(warningRemoval[0].SequenceEqual(warningRemoval[1]), "native server sends the same warning removal to both clients");
                    foreach (var output in outputs) output.Sent.RemoveAll(packet => packet[2] == MessageID.SyncProjectile);
                }
                authorityShot.netUpdate = false;
                authorityShot.ModProjectile.AI();
                check(authorityShot.active && authorityShot.netUpdate && authorityShot.timeLeft == 6
                    && authorityShot.ModProjectile.CanDamage() == false,
                    "native orphaned heart projectile marks its harmless six-tick fade for synchronization");
                for (int peer = 0; peer < 2; peer++)
                    NetMessage.SendData(MessageID.SyncProjectile, peer, number: shot);
                byte[][] rangedCancellation = outputs.Select(output => output.Sent.Single(packet => packet[2] == MessageID.SyncProjectile)).ToArray();
                AuditHeartProjectileFade(check, authorityShot);
                for(int peer=0;peer<2;peer++) {
                    Main.netMode=NetmodeID.MultiplayerClient;Main.myPlayer=peer;
                    Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
                    Array.Clear(NpcEncounterIdentitySystem.ClientLastSeen);Array.Clear(TribulationEpochSystem.ClientLastSeen);
                    var receiver=new Player {whoAmI=0,active=true,statLife=100};receiver.Center=actor.Center;Main.player[0]=receiver;
                    var replica=receiver.GetModPlayer<XianXiaPlayer>();replica.tribulationKind=XianXiaPlayer.TribulationKind.HeartDemon;replica.tribulationTimer=120;
                    Main.npc[slot] = new NPC { whoAmI = slot };
                    Decode(ranged[peer], MessageID.SyncProjectile);
                    Projectile rangedReplica = Main.projectile.Single(p => p.active && p.type == projectileType);
                    check(rangedReplica.ModProjectile.CanDamage() == false, "decoded heart projectile waits harmlessly for its NPC source");
                    Decode(live[peer]);NPC npc=Main.npc[slot];int cooldown=0;
                    check(rangedReplica.ModProjectile.CanDamage() == false, "decoded heart projectile waits harmlessly for its trial epoch");
                    AuditDecodedProjectileDamage(check, rangedReplica, peer == 0 ? receiver : observer, expectDamage: false);
                    check(npc.active&&!NPCLoader.CanHitPlayer(npc,receiver,ref cooldown)&&!NPCLoader.PreAI(npc)&&npc.active,"official live heart receiver waits harmlessly for matching trial epoch without despawning");
                    if (peer == 0)
                        AuditHeartDemonContactHealthLoss(check, npc, receiver, observer, NetmodeID.MultiplayerClient, expectCasterDamage: false);
                    check(replica.TryReceiveTribulationEpoch(0,session)&&NPCLoader.CanHitPlayer(npc,receiver,ref cooldown)&&NPCLoader.PreAI(npc),"official heart receiver resumes valid damage after matching epoch arrives");
                    if (warningSpawn != null)
                    {
                        Decode(warningSpawn[peer], MessageID.SyncProjectile);
                        Projectile marker = Main.projectile.Single(p => p.active && p.ModProjectile is TribulationWarningLineProjectile);
                        check(marker.timeLeft == 1 && marker.ModProjectile.CanDamage() == false,
                            "decoded final-frame heart warning remains harmless before server removal arrives");
                        Decode(warningRemoval[peer], MessageID.KillProjectile);
                        Decode(warningRemoval[peer], MessageID.KillProjectile);
                        check(!marker.active && Main.projectile.Where(projectile => projectile.active).SequenceEqual(new[] { rangedReplica }),
                            "both native clients remove the warning idempotently without releasing or removing another attack");
                    }
                    receiver.Center = rangedReplica.Center;
                    check(rangedReplica.ModProjectile.CanDamage() == true && rangedReplica.ModProjectile.CanHitPlayer(receiver)
                        && !rangedReplica.ModProjectile.CanHitPlayer(observer), "decoded ranged attack can only hit the caster after both source records arrive");
                    AuditDecodedProjectileDamage(check, rangedReplica, peer == 0 ? receiver : observer, expectDamage: peer == 0);
                    if (peer == 0 && invalid == 0)
                        AuditDecodedHeartProjectileWall(check, rangedReplica, receiver);
                    Decode(rangedCancellation[peer], MessageID.SyncProjectile);
                    check(npc.active && rangedReplica.active && rangedReplica.timeLeft == 6 && rangedReplica.ModProjectile.CanDamage() == false,
                        "decoded heart projectile cancellation becomes harmless while the matching heart is still active locally");
                    rangedReplica.timeLeft = 3;
                    Decode(ranged[peer], MessageID.SyncProjectile);
                    check(rangedReplica.ModProjectile.CanDamage() == false,
                        "replaying the original SyncProjectile cannot restore damage after cancellation");
                    check(rangedReplica.timeLeft == 3, "old live projectile synchronization cannot extend a fade already in progress");
                    Decode(rangedCancellation[peer], MessageID.SyncProjectile);
                    check(rangedReplica.timeLeft == 3, "duplicate cancellation cannot restart a fade already in progress");
                    rangedReplica.ModProjectile.AI();
                    check(rangedReplica.timeLeft == 3 && rangedReplica.velocity == Vector2.Zero,
                        "decoded cancelled heart projectile keeps its remaining stationary fade after stale updates");
                    AuditDecodedProjectileDamage(check, rangedReplica, peer == 0 ? receiver : observer, expectDamage: false);
                    AuditHeartProjectileFade(check, rangedReplica);
                    // Use a fresh replica for the independent NPC and epoch invalidation checks.
                    Decode(ranged[peer], MessageID.SyncProjectile);
                    rangedReplica = Main.projectile.Single(p => p.active && p.type == projectileType);
                    check(rangedReplica.ModProjectile.CanDamage() == true,
                        "fresh projectile replica can damage before testing independent source invalidation");
                    if (peer == 0)
                    {
                        AuditHeartDemonContactHealthLoss(check, npc, receiver, observer, NetmodeID.MultiplayerClient);
                        check(replica.TryReceiveTribulationEpoch(0, session + 1) && npc.active,
                            "official heart receiver advances to a newer trial before the old NPC removal arrives");
                        Decode(live[peer]);
                        check(!replica.TryReceiveTribulationEpoch(0, session) && replica.TribulationSession == session + 1,
                            "replaying the old heart and trial epoch cannot restore the previous trial session");
                        NPC remnant = Main.npc[slot];
                        check(rangedReplica.ModProjectile.CanDamage() == false, "decoded heart projectile rejects a newer trial before removal arrives");
                        check(remnant.active && !NPCLoader.CanHitPlayer(remnant, receiver, ref cooldown),
                            "decoded stale heart stays harmless even before authoritative removal");
                        AuditHeartDemonContactHealthLoss(check, remnant, receiver, observer, NetmodeID.MultiplayerClient, expectCasterDamage: false);
                    }
                    Decode(cancelled[peer]);Decode(cancelled[peer]);
                    check(rangedReplica.ModProjectile.CanDamage() == false, "decoded heart projectile cannot damage after its NPC is removed");
                    AuditDecodedProjectileDamage(check, rangedReplica, peer == 0 ? receiver : observer, expectDamage: false);
                    rangedReplica.active = false;
                    check(!Main.npc[slot].active&&replica.tribulationTimer==120,"official owner and observer decode removal idempotently even before local trial timer ends");
                }
            }
        } finally {
            Main.projectile = savedProjectiles;
            Main.npc[slot]=original;Main.player[0]=previous;Main.player[1]=previousObserver;Main.netMode=mode;Main.myPlayer=local;Main.rand=random;
            clients.CopyTo(Netplay.Clients,0);Netplay.Connection=connection;
            for(int i=0;i<2;i++)NetMessage.buffer[i].broadcast=broadcast[i];
            identities.CopyTo(NpcEncounterIdentitySystem.ClientLastSeen,0);epochs.CopyTo(TribulationEpochSystem.ClientLastSeen,0);
        }
        check(ReferenceEquals(Main.npc[slot],original)&&ReferenceEquals(Main.player[0],previous)&&identities.SequenceEqual(NpcEncounterIdentitySystem.ClientLastSeen)&&epochs.SequenceEqual(TribulationEpochSystem.ClientLastSeen),"native heart removal audit restores entity slots and both replay histories");
    }

    private static void AuditHeartProjectileFade(Action<bool, string> check, Projectile attack)
    {
        for (int remaining = attack.timeLeft - 1; remaining > 0; remaining--)
        {
            attack.Update(attack.whoAmI);
            check(attack.active && attack.timeLeft == remaining && attack.velocity == Vector2.Zero
                && attack.ModProjectile.CanDamage() == false, "native cancelled heart projectile stays stationary and harmless as its fade counts down");
        }
        attack.Update(attack.whoAmI);
        check(!attack.active && !Main.projectile.Any(projectile => projectile.active),
            "native heart projectile expires on its final fade update without creating another attack");
    }

    private static void AuditDecodedHeartProjectileWall(Action<bool, string> check, Projectile attack, Player caster)
    {
        Vector2 originalCenter = attack.Center;
        int wallX = Main.maxTilesX / 2;
        const int WallY = 12;
        var tiles = Enumerable.Range(WallY - 1, 3).Select(y => Main.tile[wallX, y]).ToArray();
        var saved = tiles.Select(tile => (tile.HasTile, tile.TileType, tile.IsActuated, tile.Slope, tile.IsHalfBlock, tile.WallType)).ToArray();
        try
        {
            attack.Center = new Vector2(wallX * 16 - 1, WallY * 16 + 8);
            Vector2 target = attack.Center + new Vector2(18, 0);
            foreach (Tile tile in tiles) tile.HasTile = false;
            AuditDecodedProjectileDamage(check, attack, caster, expectDamage: true, targetCenter: target);
            foreach (Tile tile in tiles) tile.WallType = WallID.Stone;
            AuditDecodedProjectileDamage(check, attack, caster, expectDamage: true, targetCenter: target);
            foreach (Tile tile in tiles)
            {
                tile.HasTile = true;
                tile.TileType = TileID.Stone;
                tile.IsActuated = false;
                tile.Slope = SlopeType.Solid;
                tile.IsHalfBlock = false;
            }
            AuditDecodedProjectileDamage(check, attack, caster, expectDamage: false, targetCenter: target);
            foreach (Tile tile in tiles) tile.IsActuated = true;
            AuditDecodedProjectileDamage(check, attack, caster, expectDamage: true, targetCenter: target);
            foreach (Tile tile in tiles) tile.IsActuated = false;
            AuditDecodedProjectileDamage(check, attack, caster, expectDamage: false, targetCenter: target);
        }
        finally
        {
            attack.Center = originalCenter;
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = tiles[i];
                (tile.HasTile, tile.TileType, tile.IsActuated, tile.Slope, tile.IsHalfBlock, tile.WallType) = saved[i];
            }
        }
    }

    private static void AuditDecodedProjectileDamage(Action<bool, string> check, Projectile attack, Player local, bool expectDamage,
        Vector2? targetCenter = null, string description = "heart projectile", int? debuffTicks = null)
    {
        var engine = (Main.combatText, Netplay.Connection, attack.penetrate);
        var before = (local.Center, local.velocity, local.statLife, local.statLifeMax2, local.statDefense,
            local.endurance, local.immune, local.immuneTime);
        int[] cooldowns = (int[])local.hurtCooldowns.Clone();
        int[] buffs = (int[])local.buffType.Clone(), buffTimes = (int[])local.buffTime.Clone();
        try
        {
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
            attack.penetrate = -1;
            local.Center = targetCenter ?? attack.Center;
            local.statLife = local.statLifeMax2 = 10000;
            local.statDefense = Player.DefenseStat.Default;
            local.endurance = 0f;
            local.immune = false;
            local.immuneTime = 0;
            Array.Clear(local.hurtCooldowns);
            int debuff = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
            attack.Damage();
            check(expectDamage ? local.statLife < 10000 : local.statLife == 10000,
                $"decoded {description} produces expected local health change (peer {local.whoAmI}, damaging {expectDamage})");
            check(local.HasBuff(debuff) == expectDamage,
                $"decoded {description} applies pressure debuff only on its expected local hit (peer {local.whoAmI}, damaging {expectDamage})");
            if (debuffTicks is int ticks && expectDamage)
                check(local.buffTime[local.FindBuffIndex(debuff)] == ticks,
                    $"decoded {description} applies {ticks} frames of pressure disorder to peer {local.whoAmI}");
        }
        finally
        {
            (Main.combatText, Netplay.Connection, attack.penetrate) = engine;
            (local.Center, local.velocity, local.statLife, local.statLifeMax2, local.statDefense,
                local.endurance, local.immune, local.immuneTime) = before;
            cooldowns.CopyTo(local.hurtCooldowns, 0);
            buffs.CopyTo(local.buffType, 0);
            buffTimes.CopyTo(local.buffTime, 0);
        }
    }
}
