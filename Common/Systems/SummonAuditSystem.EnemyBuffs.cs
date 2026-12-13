using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEnemyBuffs(Action<bool, string> check, List<NPC> owned, List<Projectile> ownedProjectiles)
    {
        Player[] oldPlayers = Main.player.Take(2).ToArray(); var oldClients = (RemoteClient[])Netplay.Clients.Clone();
        int oldMode = Main.netMode, oldLocal = Main.myPlayer; var oldConnection = Netplay.Connection;
        var output = new AuditOutputSocket(true);
        int BuffPackets() => output.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff);
        void ReceiveLast(int buff, int duration) {
            byte[] packet = output.Sent.Last(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff);
            Player authority = Main.player[0];
            try {
                Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = 0; Netplay.Connection = new RemoteServer();
                var receiver = new Player { whoAmI = 0, active = true }; Main.player[0] = receiver;
                byte[] payload = packet.Skip(2).ToArray();
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = new BinaryReader(new MemoryStream(payload)) };
                try { buffer.GetData(0, payload.Length, out int kind); check(kind == MessageID.AddPlayerBuff, "official owner decoder accepts native enemy debuff packet"); }
                finally { buffer.reader.Dispose(); }
                check(receiver.HasBuff(buff) && receiver.buffTime[receiver.FindBuffIndex(buff)] == ExpectedLocalBuffDuration(buff, duration),
                    "official owner receives native enemy debuff with the world's local duration multiplier");
            } finally { Main.player[0] = authority; Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers; Netplay.Connection = oldConnection; }
        }
        try {
            Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i == 0 ? output : new AuditOutputSocket(), State = i == 0 ? 10 : 0, IsActive = i == 0 };
            var actor = new Player { whoAmI = 0, active = true }; var distant = new Player { whoAmI = 1, active = true };
            Main.player[0] = actor; Main.player[1] = distant;
            int mothIndex = NPC.NewNPC(new EntitySource_Misc("XianXiaEnemyBuffAudit"), Main.maxTilesX * 8, 200, ModContent.NPCType<MiasmaFlowerMoth>());
            check(mothIndex >= 0 && mothIndex < Main.maxNPCs, "native registered moth created for poison pulse");
            NPC moth = Main.npc[mothIndex]; owned.Add(moth);
            actor.Center = moth.Center + new Vector2(128, 0); distant.Center = moth.Center + new Vector2(129, 0);
            moth.localAI[0] = 44; moth.ModNPC.PostAI();
            check(actor.HasBuff(BuffID.Poisoned) && actor.buffTime[actor.FindBuffIndex(BuffID.Poisoned)] == 90 && !distant.HasBuff(BuffID.Poisoned) && BuffPackets() == 1,
                "native moth pulse at the exact range boundary sends poison only to the player within range");
            ReceiveLast(BuffID.Poisoned, 90);
            actor.AddBuff(BuffID.Poisoned, 900); moth.localAI[0] = 44; moth.ModNPC.PostAI();
            check(actor.buffTime[actor.FindBuffIndex(BuffID.Poisoned)] == 900 && BuffPackets() == 1, "native moth neither shortens nor resends longer poison");
            actor.ClearBuff(BuffID.Poisoned); actor.buffImmune[BuffID.Poisoned] = true; moth.localAI[0] = 44; moth.ModNPC.PostAI();
            check(!actor.HasBuff(BuffID.Poisoned) && BuffPackets() == 1, "native poison immune player receives no ineffective sync"); actor.buffImmune[BuffID.Poisoned] = false;
            actor.ghost = true;
            try {
                moth.localAI[0] = 44;
                moth.ModNPC.PostAI();
                check(!actor.HasBuff(BuffID.Poisoned) && BuffPackets() == 1,
                    "native moth pulse skips ghost spectators at the poison boundary without sending a buff packet");
            } finally { actor.ghost = false; }
            int wallX = (int)(moth.Center.X + 64) / 16, wallY = (int)moth.Center.Y / 16 - 3;
            var wall = new AuditTileSnapshot[7];
            for (int i = 0; i < wall.Length; i++) wall[i] = AuditTileSnapshot.Capture(Main.tile[wallX, wallY + i]);
            try
            {
                for (int i = 0; i < wall.Length; i++)
                {
                    Tile tile = Main.tile[wallX, wallY + i];
                    tile.ClearEverything();
                    tile.TileType = TileID.Stone;
                    tile.HasTile = true;
                }
                moth.localAI[0] = 44;
                moth.ModNPC.PostAI();
                check(!actor.HasBuff(BuffID.Poisoned) && BuffPackets() == 1,
                    "native solid wall blocks the moth pulse without sending a poison packet");
            }
            finally
            {
                for (int i = 0; i < wall.Length; i++) wall[i].Restore(Main.tile[wallX, wallY + i]);
            }
            moth.localAI[0] = 44;
            moth.ModNPC.PostAI();
            check(actor.HasBuff(BuffID.Poisoned) && BuffPackets() == 2,
                "native removal of the wall restores poison and owner synchronization on the next pulse");
            actor.ClearBuff(BuffID.Poisoned);
            output.Sent.Clear();
            int larvaIndex = NPC.NewNPC(new EntitySource_Misc("XianXiaEnemyBuffAudit"), Main.maxTilesX * 8, 200, ModContent.NPCType<StarAbyssLarva>());
            check(larvaIndex >= 0 && larvaIndex < Main.maxNPCs, "native registered larva created for close slow");
            NPC larva = Main.npc[larvaIndex]; owned.Add(larva); larva.target = 0;
            actor.Center = larva.Center + new Vector2(32, 0);
            AuditEnemyWarningPackets(check, actor, larva, output, windup: 64, warningFrames: 25,
                interrupt: () => actor.Center = larva.Center + new Vector2(261, 0));
            actor.Center = larva.Center + new Vector2(100, 0);
            for (int frame = 0; frame < 65; frame++) larva.ModNPC.PostAI();
            actor.Center = larva.Center - new Vector2(100, 0);
            for (int frame = 0; frame < 24; frame++) larva.ModNPC.PostAI();
            check(larva.localAI[1] == 0 && larva.velocity == Vector2.Zero,
                "native larva waits through its warning when the target changes sides");
            larva.ModNPC.PostAI();
            check(larva.localAI[1] == 90 && larva.velocity == new Vector2(8, -4),
                "native larva starts its slow window with the launch direction shown before the target changed sides");
            actor.Center = larva.Center + new Vector2(20, 0); larva.ModNPC.PostAI();
            check(actor.HasBuff(BuffID.Slow) && actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 30 && !distant.HasBuff(BuffID.Slow) && BuffPackets() == 1,
                "native larva close contact grants thirty-frame slow only to target owner");
            ReceiveLast(BuffID.Slow, 30);
            larva.ModNPC.PostAI(); check(BuffPackets() == 1, "native larva does not broadcast healthy slow every frame");
            actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] = 15; larva.ModNPC.PostAI();
            check(actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 30 && BuffPackets() == 2, "native larva renews slow exactly at fifteen-frame threshold");
            actor.Center = larva.Center + new Vector2(40, 0); actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] = 15; larva.ModNPC.PostAI();
            check(actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 15 && BuffPackets() == 2, "native larva forty-pixel boundary stops slow renewal");
            Vector2 previousLarvaCenter = larva.Center;
            int slowWallX = (int)larva.Center.X / 16, slowWallY = (int)larva.Center.Y / 16;
            var slowWall = new AuditTileSnapshot[3];
            for (int i = 0; i < slowWall.Length; i++) slowWall[i] = AuditTileSnapshot.Capture(Main.tile[slowWallX, slowWallY + i - 1]);
            try
            {
                larva.Center = new Vector2(slowWallX * 16 - 8, slowWallY * 16 + 8);
                actor.Center = larva.Center + new Vector2(32, 0);
                for (int i = 0; i < slowWall.Length; i++)
                {
                    Tile tile = Main.tile[slowWallX, slowWallY + i - 1];
                    tile.ClearEverything();
                    tile.TileType = TileID.Stone;
                    tile.HasTile = true;
                }
                larva.ModNPC.PostAI();
                check(actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 15 && BuffPackets() == 2,
                    "native solid terrain blocks close larva slow and does not resend its buff packet");
                float activeLeap = larva.localAI[1];
                larva.localAI[0] = 89;
                larva.localAI[1] = 0;
                larva.ModNPC.PostAI();
                check(larva.localAI[0] == 0 && larva.localAI[1] == 0,
                    "native solid terrain resets a nearly complete larva windup without launching a leap");
                larva.localAI[1] = activeLeap;
            }
            finally
            {
                for (int i = 0; i < slowWall.Length; i++) slowWall[i].Restore(Main.tile[slowWallX, slowWallY + i - 1]);
                larva.Center = previousLarvaCenter;
            }
            actor.Center = larva.Center + new Vector2(20, 0);
            larva.localAI[1] = 60;
            larva.ModNPC.PostAI();
            check(larva.localAI[1] == 59 && actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 15 && BuffPackets() == 2,
                "native larva recovery neither renews slow nor sends its buff packet");
            larva.localAI[1] = 90;
            actor.Center = larva.Center + new Vector2(20, 0); actor.ClearBuff(BuffID.Slow); actor.buffImmune[BuffID.Slow] = true; larva.ModNPC.PostAI();
            check(!actor.HasBuff(BuffID.Slow) && BuffPackets() == 2, "native larva honors slow immunity without misleading packet"); actor.buffImmune[BuffID.Slow] = false;
            actor.dead = true; moth.localAI[0] = 44; moth.ModNPC.PostAI(); larva.ModNPC.PostAI();
            check(!actor.HasBuff(BuffID.Poisoned) && !actor.HasBuff(BuffID.Slow) && BuffPackets() == 2, "native enemy aura cannot apply buffs to dead owner");
            actor.dead = false; Main.netMode = NetmodeID.MultiplayerClient; moth.localAI[0] = 44; moth.ModNPC.PostAI(); larva.ModNPC.PostAI();
            check(!actor.HasBuff(BuffID.Poisoned) && !actor.HasBuff(BuffID.Slow) && BuffPackets() == 2, "native clients cannot apply or resend authority enemy auras");
            Main.netMode = NetmodeID.SinglePlayer; larva.target = 0; larva.localAI[1] = 90;
            actor.Center = larva.Center + new Vector2(20, 0); larva.ModNPC.PostAI();
            check(actor.HasBuff(BuffID.Slow) && actor.buffTime[actor.FindBuffIndex(BuffID.Slow)] == 2 && BuffPackets() == 2,
                "native singleplayer larva retains two-frame local slow without packets");
            actor.Center = moth.Center + new Vector2(64, 0); moth.localAI[0] = 44; moth.ModNPC.PostAI();
            check(actor.HasBuff(BuffID.Poisoned) && actor.buffTime[actor.FindBuffIndex(BuffID.Poisoned)] == 90 && BuffPackets() == 2,
                "native singleplayer moth retains ninety-frame poison without packets");
            Main.netMode = NetmodeID.Server; actor.Center = larva.Center + new Vector2(20, 0);
            larva.localAI[0] = larva.localAI[1] = 0;
            larva.velocity = Vector2.Zero;
            for (int frame = 0; frame < 89; frame++) larva.ModNPC.PostAI();
            var newLarvaTarget = new Player { whoAmI = 0, active = true, statLife = 100 };
            newLarvaTarget.Center = larva.Center - new Vector2(24, 0);
            try
            {
                Main.player[0] = newLarvaTarget;
                larva.netUpdate = false;
                larva.ModNPC.PostAI();
                check(larva.localAI[0] == 0 && larva.localAI[1] == 0 && larva.velocity == Vector2.Zero && larva.netUpdate,
                    "native larva cancels its prepared leap and synchronizes the warning after slot reuse");
                for (int frame = 0; frame < 90; frame++) larva.ModNPC.PostAI();
                check(larva.localAI[1] == 90 && larva.velocity == new Vector2(-8, -4),
                    "native larva prepares a complete new leap toward the replacement");
                Main.player[0] = actor;
                actor.ClearBuff(BuffID.Slow);
                int priorSlowPackets = BuffPackets();
                larva.ModNPC.PostAI();
                check(larva.localAI[1] == 0 && !actor.HasBuff(BuffID.Slow) && BuffPackets() == priorSlowPackets,
                    "native larva never transfers its in-flight slow window to the next player");
            }
            finally
            {
                Main.player[0] = actor;
            }
            larva.target = -1; larva.netUpdate = false;
            check(EnemyTargeting.TryGetLivingTarget(larva, out var healthyTarget) && ReferenceEquals(healthyTarget, actor) && larva.netUpdate,
                "native ordinary enemy retains healthy-table vanilla target acquisition");
            Main.player[0] = null; larva.target = 0; larva.netUpdate = false;
            check(EnemyTargeting.TryGetLivingTarget(larva, out var replacement) && ReferenceEquals(replacement, distant) && larva.target == 1 && larva.netUpdate,
                "native ordinary enemy safely replaces a missing player slot");
            Main.netMode = NetmodeID.MultiplayerClient; larva.target = 0; larva.netUpdate = false;
            check(!EnemyTargeting.TryGetLivingTarget(larva, out _) && larva.target == 0 && !larva.netUpdate,
                "native client waits for authority when ordinary enemy target slot is missing");
            Main.netMode = NetmodeID.Server; Main.player[0] = actor; actor.Center = new Vector2(float.NaN, 0); larva.target = 0;
            check(EnemyTargeting.TryGetLivingTarget(larva, out replacement) && ReferenceEquals(replacement, distant),
                "native ordinary enemy ignores malformed player position and chooses valid peer");
            Main.player[0] = null; Main.player[1] = null; larva.target = 0;
            check(!EnemyTargeting.TryGetLivingTarget(larva, out _), "native ordinary enemy has no target when all active slots disappear");
            Main.player[0] = actor; actor.Center = larva.Center + new Vector2(20, 0); larva.Center = new Vector2(float.NaN, 0);
            check(!EnemyTargeting.TryGetLivingTarget(larva, out _), "native malformed ordinary enemy cannot acquire target");
            Main.player[0] = actor; Main.player[1] = distant;
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<StarEclipsedCultivator>(), windup: 135);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<MoonboneCultivator>(), windup: 70);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<HeavenTabletGuard>(), windup: 160);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<ArchivedImmortalSoul>(), windup: 95);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<ThunderPatternHawk>(), windup: 140);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<TalismanBat>(), windup: 120);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<HerbGardenVineSpirit>(), windup: 130);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<CelestialPuppet>(), windup: 130);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<IronShardSpirit>(), windup: 75);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<ShatteredJadeWorm>(), windup: 120);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<ObsessedSwordCultivator>(), windup: 120);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<TribulationCloudling>(), windup: 150);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<ScriptureArchiveEcho>(), windup: 105);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<FurnaceAshGolem>(), windup: 0);
            AuditRangedEnemySight(check, actor, owned, ownedProjectiles, output,
                ModContent.NPCType<WanderingSpiritSlime>(), windup: 0);
            foreach (var (bossType, boltDamage, patternDamage, minimumShots) in new[] {
                (ModContent.NPCType<SpiritVeinWyrm>(), 12, 12, 1),
                (ModContent.NPCType<BlackFurnaceIronGolem>(), 18, 18, 4),
                (ModContent.NPCType<TribulationCloudAvatar>(), 18, 18, 4),
                (ModContent.NPCType<ThunderMarshJiao>(), 19, 19, 4),
                (ModContent.NPCType<AbyssalStarWomb>(), 18, 18, 3),
                (ModContent.NPCType<FormlessSwordSoul>(), 24, 18, 3),
                (ModContent.NPCType<GreenwoodMedicineKingEcho>(), 22, 18, 4),
                (ModContent.NPCType<HeavenTabletGuardian>(), 27, 27, 3),
                (ModContent.NPCType<BrokenHeavenInspector>(), 30, 30, 3),
                (ModContent.NPCType<MoonboneImmortal>(), 60, 45, 3),
                (ModContent.NPCType<OldHeavenDaoCore>(), 73, 73, 3) })
            {
                int bossSlot = NPC.NewNPC(new EntitySource_Misc("EarlyBossProjectileAudit"), Main.maxTilesX * 8, 200, bossType);
                check(bossSlot < Main.maxNPCs, "native early boss attack audit allocates its source");
                NPC boss = Main.npc[bossSlot];
                owned.Add(boss);
                boss.target = actor.whoAmI;
                actor.Center = boss.Center + new Vector2(300, 0);
                var priorShots = Main.projectile.Where(shot => shot.active).ToHashSet();
                if (boss.ModNPC is SpiritVeinWyrm wyrm)
                {
                    boss.ai[2] = 179;
                    typeof(SpiritVeinWyrm).GetMethod("FireSpiritBolts", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(wyrm, new object[] { actor, false, false });
                    boss.localAI[3] = 1f;
                    int fullLife = boss.life;
                    Vector2 start = boss.Center;
                    foreach (var (life, interval, duration) in new[] {
                        (boss.lifeMax, 240, 42), (boss.lifeMax / 3, 210, 42), (boss.lifeMax / 5, 180, 54) })
                    {
                        boss.life = life;
                        boss.Center = start;
                        actor.Center = start + new Vector2(300f, 0f);
                        boss.ai[0] = interval - 1;
                        wyrm.AI();
                        check(boss.ai[1] == -SpiritVeinWyrm.DashWarningTicks && boss.velocity == Vector2.Zero
                            && !wyrm.ContactEnabled, "native wyrm starts a harmless full warning");
                        Vector2 warningSize = wyrm.DashWarningSize();
                        boss.ai[3] = MathHelper.PiOver4;
                        check(Math.Abs(wyrm.DashWarningSize().Y - boss.width * MathF.Sqrt(2f)) < 0.01f,
                            "native wyrm diagonal warning projects both hitbox axes");
                        boss.ai[3] = 0f;
                        actor.Center = start - new Vector2(300f, 0f);
                        for (int tick = 0; tick < SpiritVeinWyrm.DashWarningTicks - 1; tick++)
                            wyrm.AI();
                        check(boss.ai[1] == -1f && !wyrm.ContactEnabled, "native wyrm remains harmless through the last warning frame");
                        for (int tick = 0; tick < duration; tick++)
                        {
                            wyrm.AI();
                            if (tick == 0)
                                check(wyrm.ContactEnabled && boss.velocity.X > 0f, "native wyrm releases in the locked direction with contact enabled");
                            boss.Center += boss.velocity;
                        }
                        check(boss.ai[1] == 0f && warningSize.Y == boss.height
                            && Math.Abs(warningSize.X - (boss.Center.X - start.X + boss.width * 0.5f)) < 0.2f,
                            "native wyrm warning matches the full horizontal dash and leading hitbox");
                    }
                    boss.life = fullLife;
                    boss.Center = start;
                    actor.Center = start + new Vector2(300f, 0f);
                    boss.ai[0] = 239f;
                    wyrm.AI();
                    boss.ai[3] = float.NaN;
                    Main.netMode = NetmodeID.MultiplayerClient;
                    try
                    {
                        wyrm.AI();
                        check(!wyrm.ContactEnabled && boss.ai[1] < 0f && boss.velocity == Vector2.Zero,
                            "native wyrm client remains harmless while awaiting malformed warning correction");
                    }
                    finally { Main.netMode = NetmodeID.Server; }
                    wyrm.AI();
                    check(boss.ai[1] == 0f && boss.velocity == Vector2.Zero && boss.netUpdate && !wyrm.ContactEnabled,
                        "native wyrm authority clears malformed warning without launching");
                    boss.ai[0] = 239f;
                    wyrm.AI();
                    boss.ai[1] = -1f;
                    boss.Center += new Vector2(0f, -48f);
                    boss.netUpdate = false;
                    wyrm.AI();
                    check(boss.ai[1] == 0f && boss.velocity == Vector2.Zero && boss.netUpdate && !wyrm.ContactEnabled,
                        "native wyrm displaced at release suppresses contact along the entire chain");
                    wyrm.AI();
                    check(wyrm.ContactEnabled && boss.ai[0] == 1f, "native wyrm resumes ordinary pursuit on the next frame");
                }
                else if (boss.ModNPC is ThunderMarshJiao jiao)
                {
                    boss.ai[2] = 149;
                    boss.localAI[1] = 269;
                    typeof(ThunderMarshJiao).GetMethod("FireLightningPatterns", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(jiao, new object[] { actor, false, false });
                }
                else
                {
                    boss.ai[0] = 149;
                    if (boss.ModNPC is BlackFurnaceIronGolem or TribulationCloudAvatar or GreenwoodMedicineKingEcho)
                        boss.ai[2] = 269;
                    Vector2 savedVelocity = actor.velocity;
                    try
                    {
                        if (boss.ModNPC is GreenwoodMedicineKingEcho) actor.velocity = new Vector2(100f, 75f);
                        boss.ModNPC.AI();
                    }
                    finally { actor.velocity = savedVelocity; }
                }
                var shots = Main.projectile.Where(shot => shot.active && !priorShots.Contains(shot)).ToArray();
                ownedProjectiles.AddRange(shots);
                int boltType = ModContent.ProjectileType<BossSpiritBoltProjectile>();
                check(shots.Length >= minimumShots
                    && shots.All(shot => shot.damage == (shot.type == boltType ? boltDamage : patternDamage)),
                    $"native {boss.ModNPC.Name} uses its normal projectile launch damage in world mode {Main.GameMode}");
                if (boss.ModNPC is GreenwoodMedicineKingEcho)
                {
                    var fields = shots.Where(shot => shot.ModProjectile is BossArrayFieldProjectile).ToArray();
                    check(fields.Length == 1 && Vector2.DistanceSquared(fields[0].Center, actor.Center + new Vector2(256f, 192f)) < 0.01f
                        && fields[0].ModProjectile.CanDamage() == false,
                        "native Medicine King caps field prediction without shortening its warning");
                }
                foreach (Projectile shot in shots)
                    shot.active = false;
                void AuditChargeSnapshot(int warningTicks, int dashTicks, Action update)
                {
                    Main.netMode = NetmodeID.MultiplayerClient;
                    int cooldownSlot = 0;
                    try
                    {
                        boss.ai[1] = -(warningTicks + dashTicks);
                        boss.ai[2] = boss.ai[3] = 0f;
                        update();
                        check(boss.ModNPC.CanHitPlayer(actor, ref cooldownSlot),
                            $"native {boss.ModNPC.Name} retains contact during the last client dash frame");
                        boss.ai[1]--;
                        check(!boss.ModNPC.CanHitPlayer(actor, ref cooldownSlot),
                            $"native {boss.ModNPC.Name} recovery snapshot suppresses stale contact before AI");
                    }
                    finally
                    {
                        Main.netMode = NetmodeID.Server;
                        boss.velocity = Vector2.Zero;
                        boss.ai[1] = 0f;
                    }
                }
                if (boss.ModNPC is BlackFurnaceIronGolem furnace)
                {
                    int cooldownSlot = 0;
                    boss.ai[1] = 179f;
                    furnace.UpdateFurnaceCharge(actor, finalPhase: true);
                    boss.ai[1] = -BlackFurnaceIronGolem.ChargeWarningTicks - 1f;
                    boss.Center += new Vector2(0f, -48f);
                    boss.netUpdate = false;
                    check(furnace.UpdateFurnaceCharge(actor, finalPhase: true) && boss.ai[1] == 0f
                        && boss.velocity == Vector2.Zero && boss.netUpdate && !furnace.ArmorExposed
                        && !furnace.CanHitPlayer(actor, ref cooldownSlot),
                        "native furnace displaced at release cancels without contact or armor exposure");
                    AuditChargeSnapshot(BlackFurnaceIronGolem.ChargeWarningTicks, BlackFurnaceIronGolem.ChargeDashTicks,
                        () => furnace.UpdateFurnaceCharge(actor, finalPhase: true));
                    Vector2 savedFurnace = boss.Center, savedActor = actor.Center;
                    var beforeWave = Main.projectile.Where(shot => shot.active).ToHashSet();
                    var beforeAdds = Main.npc.Where(npc => npc.active).ToHashSet();
                    try
                    {
                        boss.Center = actor.Center = new Vector2(8f, 8f);
                        boss.ai[2] = 209f;
                        furnace.UpdateFurnaceSlam(actor, phaseTwo: true, finalPhase: false);
                        boss.ai[2] = -BlackFurnaceIronGolem.SlamWarningTicks - 1f;
                        furnace.UpdateFurnaceSlam(actor, phaseTwo: true, finalPhase: false);
                        var waves = Main.projectile.Where(shot => shot.active && !beforeWave.Contains(shot)).ToArray();
                        ownedProjectiles.AddRange(waves);
                        check(waves.Length == 1 && waves[0].ModProjectile is FurnaceSlamWaveProjectile
                            && waves[0].Center == new Vector2(32f, 32f), "native furnace corner slam releases from the clamped warning anchor");
                        Projectile wave = waves[0];
                        wave.Update(wave.whoAmI);
                        check(wave.active && wave.timeLeft == 29, "native furnace clamped anchor survives its first update");
                        wave.active = false;
                    }
                    finally
                    {
                        owned.AddRange(Main.npc.Where(npc => npc.active && !beforeAdds.Contains(npc)));
                        boss.Center = savedFurnace;
                        actor.Center = savedActor;
                    }
                }
                if (boss.ModNPC is TribulationCloudAvatar cloud)
                {
                    int cooldownSlot = 0;
                    boss.ai[1] = 209f;
                    cloud.UpdateCloudCharge(actor, finalPhase: true);
                    for (int frame = 1; frame < TribulationCloudAvatar.ChargeWarningTicks; frame++)
                        cloud.UpdateCloudCharge(actor, finalPhase: true);
                    check(boss.ai[1] == -TribulationCloudAvatar.ChargeWarningTicks - 1f
                        && !cloud.CanHitPlayer(actor, ref cooldownSlot), "native cloud is harmless at the last warning frame");
                    boss.Center += new Vector2(0f, -48f);
                    boss.netUpdate = false;
                    check(cloud.UpdateCloudCharge(actor, finalPhase: true) && boss.ai.All(value => value == 0f)
                        && boss.velocity == Vector2.Zero && boss.netUpdate && !cloud.CanHitPlayer(actor, ref cooldownSlot),
                        "native cloud relocation at release cancels the charge without contact damage");
                    check(!cloud.UpdateCloudCharge(actor, finalPhase: true) && boss.ai[1] == 1f,
                        "native cloud relocation starts a full fresh cooldown");
                    check(!cloud.CanHitPlayer(null, ref cooldownSlot)
                        && !cloud.CanHitPlayer(new Player { active = true, Center = new Vector2(float.MaxValue, 0f) }, ref cooldownSlot),
                        "native cloud rejects missing and overflowing victims before wall collision");
                    AuditChargeSnapshot(TribulationCloudAvatar.ChargeWarningTicks, TribulationCloudAvatar.ChargeDashTicks,
                        () => cloud.UpdateCloudCharge(actor, finalPhase: true));
                    Vector2 savedCloud = boss.Center, savedActor = actor.Center;
                    try
                    {
                        boss.life = boss.lifeMax / 5;
                        foreach (float y in new[] { 8f, 40f })
                        {
                            actor.Center = new Vector2(40f, y);
                            boss.Center = new Vector2(104f, 104f);
                            boss.ai[0] = boss.ai[1] = 0f;
                            boss.ai[2] = 149f;
                            var beforeZones = Main.projectile.Where(shot => shot.active).ToHashSet();
                            var beforeAdds = Main.npc.Where(npc => npc.active).ToHashSet();
                            cloud.AI();
                            var zones = Main.projectile.Where(shot => shot.active && !beforeZones.Contains(shot)).ToArray();
                            ownedProjectiles.AddRange(zones);
                            foreach (NPC add in Main.npc.Where(npc => npc.active && !beforeAdds.Contains(npc)))
                            { owned.Add(add); add.active = false; }
                            var warnings = zones.Where(shot => shot.ModProjectile is TribulationWarningLineProjectile).ToArray();
                            var fields = zones.Where(shot => shot.ModProjectile is BossArrayFieldProjectile).ToArray();
                            check(warnings.Select(shot => shot.Center).SequenceEqual(y == 8f
                                ? Array.Empty<Vector2>() : new[] { new Vector2(152f, y), new Vector2(264f, y) }),
                                "native cloud edge keeps only warnings whose original flank markers fit");
                            check(fields.Length == 1 && fields[0].Center == new Vector2(64f, 64f),
                                "native cloud corner field fits its full warning area inside the world");
                            foreach (Projectile zone in zones)
                            {
                                int lifespan = zone.timeLeft;
                                zone.Update(zone.whoAmI);
                                check(zone.active && zone.timeLeft == lifespan - 1 && zone.ModProjectile.CanDamage() == false,
                                    "native cloud corner hazard survives its first harmless frame");
                                zone.active = false;
                            }
                        }
                    }
                    finally
                    {
                        boss.Center = savedCloud;
                        actor.Center = savedActor;
                    }
                }
                if (boss.ModNPC is ThunderMarshJiao divingJiao)
                {
                    AuditChargeSnapshot(ThunderMarshJiao.ChargeWarningTicks, ThunderMarshJiao.ChargeDashTicks,
                        () => divingJiao.UpdateJiaoCharge(actor, 240));
                    Vector2 savedJiao = boss.Center, savedActor = actor.Center;
                    try
                    {
                        boss.localAI[3] = 1f;
                        Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
                        foreach (int side in new[] { -1, 1 })
                        {
                            actor.Center = side < 0 ? new Vector2(8f, 8f) : world - new Vector2(8f, 8f);
                            boss.Center = actor.Center - new Vector2(side * 88f, side * 88f);
                            boss.ai[1] = boss.ai[2] = 0f;
                            boss.localAI[1] = 269f;
                            var previous = Main.projectile.Where(shot => shot.active).ToHashSet();
                            divingJiao.AI();
                            var warnings = Main.projectile.Where(shot => shot.active && !previous.Contains(shot)
                                && shot.ModProjectile is TribulationWarningLineProjectile).ToArray();
                            ownedProjectiles.AddRange(warnings);
                            Vector2 expected = side < 0 ? new Vector2(48f, 24f) : world - new Vector2(48f, 24f);
                            check(warnings.Length == 1 && warnings[0].Center == expected && boss.localAI[1] == 0f,
                                "native jiao early corner pattern locks one fitted warning and consumes its cadence");
                            Projectile warning = warnings[0];
                            for (int tick = 1; tick < TribulationWarningLineProjectile.Lifetime; tick++)
                                warning.Update(warning.whoAmI);
                            check(warning.active && warning.timeLeft == 1 && warning.ModProjectile.CanDamage() == false
                                && !Main.projectile.Any(shot => shot.active && !previous.Contains(shot)
                                    && shot.ModProjectile is TribulationLightningProjectile),
                                "native jiao fitted warning stays harmless until its full lifetime elapses");
                            warning.Update(warning.whoAmI);
                            var strikes = Main.projectile.Where(shot => shot.active && !previous.Contains(shot)
                                && shot.ModProjectile is TribulationLightningProjectile).ToArray();
                            ownedProjectiles.AddRange(strikes);
                            check(strikes.Length == 1 && strikes[0].Center == new Vector2(expected.X, Math.Max(48f, expected.Y - 540f))
                                && strikes[0].ModProjectile.CanDamage() == true,
                                "native jiao fitted warning releases one live bolt in the warned column");
                            foreach (Projectile strike in strikes) strike.active = false;
                        }
                    }
                    finally
                    {
                        boss.Center = savedJiao;
                        actor.Center = savedActor;
                    }
                }
                if (boss.ModNPC is FormlessSwordSoul sword)
                {
                    Vector2 savedCenter = actor.Center;
                    try
                    {
                        actor.Center = new Vector2(40f, 40f);
                        boss.Center = new Vector2(104f, 104f);
                        foreach (bool vertical in new[] { false, true })
                        {
                            var oldLanes = Main.projectile.Where(shot => shot.active).ToHashSet();
                            boss.ai[2] = 255f;
                            for (int tick = 0; tick < FormlessSwordSoul.LaneWarningTicks; tick++)
                                sword.UpdateSwordLanes(actor, phaseTwo: false, finalPhase: false);
                            var laneShots = Main.projectile.Where(shot => shot.active && !oldLanes.Contains(shot)).ToArray();
                            ownedProjectiles.AddRange(laneShots);
                            CheckSwordEndpoint(laneShots, vertical);
                            for (int tick = 0; tick < FormlessSwordSoul.LaneRecoveryTicks; tick++)
                                sword.UpdateSwordLanes(actor, phaseTwo: false, finalPhase: false);
                        }
                    }
                    finally { actor.Center = savedCenter; }

                    void CheckSwordEndpoint(Projectile[] laneShots, bool vertical)
                    {
                        Vector2 expectedCenter = vertical ? new Vector2(152f, 360f) : new Vector2(360f, 152f);
                        Vector2 expectedVelocity = vertical ? new Vector2(0f, -8f) : new Vector2(-8f, 0f);
                        check(laneShots.Length == 1 && laneShots[0].Center == expectedCenter && laneShots[0].velocity == expectedVelocity,
                            "native sword corner releases only its inward endpoint with the central lane clear");
                        Projectile laneShot = laneShots[0];
                        laneShot.Update(laneShot.whoAmI);
                        check(laneShot.active && laneShot.timeLeft == BossSpiritBoltProjectile.Lifetime - 1,
                            "native sword edge bolt survives its first projectile update");
                        laneShot.active = false;
                    }
                }
                void AuditDisplacedRing(int startCooldown, Func<bool> update)
                {
                    boss.ai[2] = startCooldown;
                    update();
                    boss.ai[1] = 1f;
                    boss.Center += new Vector2(0f, -48f);
                    boss.netUpdate = false;
                    var previousNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
                    var previousShots = Main.projectile.Where(shot => shot.active).ToHashSet();
                    bool consumed = update();
                    var addedNpcs = Main.npc.Where(npc => npc.active && !previousNpcs.Contains(npc)).ToArray();
                    var addedShots = Main.projectile.Where(shot => shot.active && !previousShots.Contains(shot)).ToArray();
                    owned.AddRange(addedNpcs);
                    ownedProjectiles.AddRange(addedShots);
                    int hitSlot = 0;
                    check(consumed && boss.ai.All(value => value == 0f) && boss.netUpdate && boss.velocity == Vector2.Zero
                        && addedNpcs.Length == 0 && addedShots.Length == 0 && !boss.ModNPC.CanHitPlayer(actor, ref hitSlot),
                        $"native {boss.ModNPC.Name} relocations on the release frame cancel all attacks and contact");
                    check(!update() && boss.ai[2] == 1f, $"native {boss.ModNPC.Name} ring restarts its full cooldown");
                }
                void AuditRingField(int startCooldown, int warningTicks, Action update)
                {
                    var previousNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
                    var previousShots = Main.projectile.Where(shot => shot.active).ToHashSet();
                    Vector2 savedVelocity = actor.velocity;
                    try
                    {
                        actor.velocity = new Vector2(100f, 75f);
                        boss.ai[2] = startCooldown;
                        for (int frame = 0; frame < warningTicks; frame++) update();
                        var field = Main.projectile.Where(shot => shot.active && !previousShots.Contains(shot)
                            && shot.ModProjectile is BossArrayFieldProjectile).ToArray();
                        check(field.Length == 1 && Vector2.DistanceSquared(field[0].Center, actor.Center + new Vector2(256f, 192f)) < 0.01f
                            && field[0].timeLeft == BossArrayFieldProjectile.Lifetime && field[0].ModProjectile.CanDamage() == false,
                            $"native {boss.ModNPC.Name} caps diagonal field prediction and keeps its own warning");
                    }
                    finally
                    {
                        actor.velocity = savedVelocity;
                        foreach (NPC npc in Main.npc.Where(npc => npc.active && !previousNpcs.Contains(npc)))
                        { owned.Add(npc); npc.active = false; }
                        foreach (Projectile shot in Main.projectile.Where(shot => shot.active && !previousShots.Contains(shot)))
                        { ownedProjectiles.Add(shot); shot.active = false; }
                    }
                }
                if (boss.ModNPC is MoonboneImmortal moon)
                {
                    boss.ai[2] = 225;
                    for (int frame = 0; frame < 45; frame++)
                        moon.UpdateMoonRing(actor, phaseTwo: false, finalPhase: false);
                    var ring = Main.projectile.Where(shot => shot.active && !priorShots.Contains(shot)).ToArray();
                    ownedProjectiles.AddRange(ring);
                    check(ring.Length == 5 && ring.All(shot => shot.type == boltType && shot.damage == patternDamage),
                        "native Moonbone ring launches five bolts at baseline ring damage");
                    foreach (Projectile shot in ring)
                        shot.active = false;
                    AuditDisplacedRing(105, () => moon.UpdateMoonRing(actor, phaseTwo: true, finalPhase: true));
                    AuditRingField(165, MoonboneImmortal.RingWarningTicks, () => moon.UpdateMoonRing(actor, phaseTwo: true, finalPhase: false));
                }
                if (boss.ModNPC is AbyssalStarWomb star)
                {
                    AuditDisplacedRing(120, () => star.UpdateStarRing(actor, phaseTwo: true, finalPhase: true));
                    AuditRingField(180, AbyssalStarWomb.RingWarningTicks, () => star.UpdateStarRing(actor, phaseTwo: true, finalPhase: false));
                    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
                    foreach (Vector2 outside in new[] { new Vector2(-100f, -100f), new Vector2(world.X + 100f, -100f),
                        new Vector2(-100f, world.Y + 100f), world + new Vector2(100f) })
                    {
                        check(BossArrayFieldProjectile.TryFitCenter(outside, out Vector2 fieldCenter),
                            "native array placement fits inside each corner");
                        int fieldIndex = Projectile.NewProjectile(boss.GetSource_FromAI(), fieldCenter,
                            Vector2.Zero, ModContent.ProjectileType<BossArrayFieldProjectile>(), 18, 0f, Main.myPlayer);
                        check(fieldIndex >= 0 && fieldIndex < Main.maxProjectiles, "native edge array fixture is allocated");
                        Projectile field = Main.projectile[fieldIndex];
                        ownedProjectiles.Add(field);
                        field.Update(fieldIndex);
                        check(field.active && field.timeLeft == BossArrayFieldProjectile.Lifetime - 1 && field.Center == fieldCenter
                            && field.Hitbox.Left >= 16 && field.Hitbox.Right <= world.X - 16
                            && field.Hitbox.Top >= 16 && field.Hitbox.Bottom <= world.Y - 16
                            && field.ModProjectile.CanDamage() == false,
                            "native edge array survives its first warning frame with the full body inside");
                        field.active = false;
                    }
                }
                boss.active = false;
            }
            int gardenIndex = NPC.NewNPC(new EntitySource_Misc("XianXiaGardenRetargetAudit"), Main.maxTilesX * 8, 200, ModContent.NPCType<global::XianXia.Content.NPCs.Bosses.GardenWarden>());
            check(gardenIndex >= 0 && gardenIndex < Main.maxNPCs, "registered garden warden created for shared targeting regression");
            NPC garden = Main.npc[gardenIndex]; owned.Add(garden);
            actor.Center = garden.Center + new Vector2(300, 0); distant.Center = garden.Center + new Vector2(400, 0); garden.target = 0;
            var gardenAI = (global::XianXia.Content.NPCs.Bosses.GardenWarden)garden.ModNPC; gardenAI.AI(); int oldHazardSession = gardenAI.HazardSession;
            int gardenCooldown = 0;
            var invalidVictim = new Player { active = true, dead = true, Center = garden.Center };
            check(!gardenAI.CanHitPlayer(invalidVictim, ref gardenCooldown), "native garden chase rejects dead secondary victim");
            invalidVictim.dead = false;
            invalidVictim.Center = new Vector2(float.MaxValue, 0f);
            check(!gardenAI.CanHitPlayer(invalidVictim, ref gardenCooldown), "native garden chase rejects overflowing secondary victim");
            int gardenLife = garden.life;
            garden.life = garden.lifeMax / 5;
            garden.ai[0] = 2f;
            garden.ai[1] = GardenWarden.RecoveryTicks - 1;
            Vector2 gardenActorVelocity = actor.velocity;
            try
            {
                actor.velocity = new Vector2(0f, 3e18f);
                gardenAI.AI();
            }
            finally { actor.velocity = gardenActorVelocity; }
            check(garden.ai[0] == 3f && Math.Abs(garden.ai[2] - garden.Center.X - GardenWarden.DashLineLength) < 0.01f
                && garden.ai[3] == garden.Center.Y, "native Garden Warden aims toward the target after prediction overflow");
            garden.ai[1] = global::XianXia.Content.NPCs.Bosses.GardenWarden.DashWarningTicks - 1;
            garden.ai[2] = float.NaN;
            garden.ai[3] = garden.Center.Y;
            gardenAI.AI();
            check(garden.ai[0] == 5 && garden.velocity == Vector2.Zero && !gardenAI.CanHitPlayer(actor, ref gardenCooldown),
                "native garden invalid warning enters harmless recovery without movement");
            garden.ai[0] = 2f;
            garden.ai[1] = GardenWarden.RecoveryTicks - 1;
            gardenAI.AI();
            garden.ai[1] = GardenWarden.DashWarningTicks - 1;
            Vector2 gardenWarningCenter = garden.Center;
            garden.Center += new Vector2(0f, -48f);
            gardenAI.AI();
            check(garden.ai[0] == 5f && garden.velocity == Vector2.Zero && !gardenAI.CanHitPlayer(actor, ref gardenCooldown),
                "native garden displacement at release enters harmless recovery");
            garden.Center = gardenWarningCenter;
            garden.life = gardenLife;
            garden.ai[0] = 0;
            var existingShots = Main.projectile.Where(shot => shot.active).ToHashSet();
            int gardenContact = garden.damage;
            garden.ai[1] = 179;
            gardenAI.AI();
            Projectile[] gardenShots = Main.projectile.Where(shot => shot.active && !existingShots.Contains(shot)).ToArray();
            ownedProjectiles.AddRange(gardenShots);
            int seedType = ModContent.ProjectileType<BossSpiritBoltProjectile>(), briarType = ModContent.ProjectileType<GardenBriarPatch>();
            check(gardenShots.Count(shot => shot.type == seedType && shot.damage == 9) == 3
                && gardenShots.Count(shot => shot.type == briarType && shot.damage == 9) == 2
                && garden.damage == gardenContact,
                "native garden seeds and briars keep baseline launch damage independently of contact damage");
            Vector2 priorGardenCenter = garden.Center, priorActorCenter = actor.Center;
            Vector2 priorActorVelocity = actor.velocity;
            try
            {
                Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
                garden.life = garden.lifeMax / 5;
                actor.velocity = Vector2.Zero;
                foreach (int side in new[] { -1, 1 })
                {
                    actor.Center = side < 0 ? new Vector2(40f, 8f) : world - new Vector2(40f, 8f);
                    garden.Center = actor.Center - new Vector2(side * 64f, side * 64f);
                    garden.ai[0] = 0f;
                    garden.ai[1] = 109f;
                    var beforeBriars = Main.projectile.Where(shot => shot.active).ToHashSet();
                    gardenAI.AI();
                    var briars = Main.projectile.Where(shot => shot.active && !beforeBriars.Contains(shot)).ToArray();
                    ownedProjectiles.AddRange(briars);
                    float expectedY = side < 0 ? 40f : world.Y - 40f;
                    check(briars.Length == 2 && briars.All(shot => shot.type == briarType && shot.Center.Y == expectedY)
                        && briars.Select(shot => -side * (shot.Center.X - actor.Center.X)).OrderBy(offset => offset)
                            .SequenceEqual(new[] { 112f, 224f }),
                        "native garden corner keeps inward briars and clears the central refuge");
                    foreach (Projectile briar in briars)
                    {
                        briar.Update(briar.whoAmI);
                        check(briar.active && briar.timeLeft == GardenBriarPatch.Lifetime - 1 && briar.ModProjectile.CanDamage() == false,
                            "native garden edge briar survives its first harmless warning frame");
                        briar.active = false;
                    }
                }
            }
            finally
            {
                garden.Center = priorGardenCenter;
                actor.Center = priorActorCenter;
                actor.velocity = priorActorVelocity;
                garden.life = gardenLife;
            }
            actor.Center = new Vector2(float.NaN, 0); gardenAI.AI();
            check(gardenAI.BattleTarget == 1 && gardenAI.HazardSession > 0 && gardenAI.HazardSession != oldHazardSession,
                "native garden warden safely selects valid peer and replaces prior hazard identity");
            distant.Center = new Vector2(float.NaN, 0); gardenAI.AI();
            check(gardenAI.HazardSession == 0, "native garden warden cancels hazards when all targets are malformed");
            check(!BossTargeting.HasLivingTarget(null) && !BossTargeting.TryGetLivingTarget(null, out _), "native boss targeting rejects null NPC");
            actor.Center = garden.Center + new Vector2(200, 0); distant.Center = garden.Center + new Vector2(300, 0);
            garden.target = 0; garden.netUpdate = false; actor.ghost = true;
            try {
                check(!BossTargeting.HasLivingTarget(garden), "native boss contact rejects an active ghost");
                check(BossTargeting.TryGetLivingTarget(garden, out var successor) && ReferenceEquals(successor, distant)
                    && garden.target == 1 && garden.netUpdate, "native boss authority replaces a ghost with the remaining combatant");
            } finally { actor.ghost = false; }
            var fullPlayerTable = Main.player; bool missingTableRejected;
            try {
                Main.player = null;
                missingTableRejected = !BossTargeting.HasLivingTarget(garden) && !BossTargeting.TryGetLivingTarget(garden, out _);
            } finally { Main.player = fullPlayerTable; }
            check(missingTableRejected, "native boss targeting safely rejects absent player table");
            try {
                Main.player = new Player[] { actor, distant }; garden.target = Main.maxPlayers - 1; garden.netUpdate = false;
                check(!BossTargeting.HasLivingTarget(garden), "native boss contact rejects missing index in shortened table");
                check(BossTargeting.TryGetLivingTarget(garden, out var shortTarget) && ReferenceEquals(shortTarget, actor) && garden.target == 0 && garden.netUpdate,
                    "native boss authority chooses nearest existing slot in shortened table");
                Main.netMode = NetmodeID.MultiplayerClient; garden.target = Main.maxPlayers - 1; garden.netUpdate = false;
                check(!BossTargeting.TryGetLivingTarget(garden, out _) && !garden.netUpdate,
                    "native boss client waits rather than selecting from shortened table");
            } finally { Main.player = fullPlayerTable; Main.netMode = NetmodeID.Server; }
            garden.target = 0; distant.active = false;
            actor.Center = garden.Center + new Vector2(4000, 0); check(BossTargeting.HasLivingTarget(garden), "native boss exact four-thousand-pixel contact boundary remains valid");
            actor.Center = garden.Center + new Vector2(4001, 0); check(!BossTargeting.HasLivingTarget(garden) && !BossTargeting.TryGetLivingTarget(garden, out _),
                "native boss still rejects targets beyond four thousand pixels");
            actor.Center = garden.Center + new Vector2(20, 0); actor.velocity = new Vector2(float.MaxValue, 0);
            check(BossTargeting.HasLivingTarget(garden) && BossTargeting.TryGetLivingTarget(garden, out _), "native finite player motion remains eligible for bounded boss-specific prediction");
            actor.velocity = Vector2.Zero; Vector2 ordinaryGardenCenter = garden.Center;
            garden.Center = new Vector2(float.MaxValue, 0); actor.Center = garden.Center;
            bool hugeBossRejected = !BossTargeting.HasLivingTarget(garden) && !BossTargeting.TryGetLivingTarget(garden, out _);
            garden.Center = ordinaryGardenCenter;
            check(hugeBossRejected, "native matching huge boss/player coordinates cannot bypass valid geometry");
        } finally {
            for (int i = 0; i < oldPlayers.Length; i++) Main.player[i] = oldPlayers[i]; oldClients.CopyTo(Netplay.Clients, 0);
            Main.netMode = oldMode; Main.myPlayer = oldLocal; Netplay.Connection = oldConnection;
        }
        check(Main.player.Take(2).SequenceEqual(oldPlayers) && Netplay.Clients.SequenceEqual(oldClients)
            && Main.netMode == oldMode && Main.myPlayer == oldLocal && ReferenceEquals(Netplay.Connection, oldConnection), "native enemy buff audit restores player client and engine contexts");
    }

    private static void AuditRangedEnemySight(Action<bool, string> check, Player actor, List<NPC> owned,
        List<Projectile> ownedProjectiles, AuditOutputSocket output, int type, int windup)
    {
        var source = new EntitySource_Misc("XianXiaRangedEnemySightAudit");
        int slot = NPC.NewNPC(source, Main.maxTilesX * 8, 200, type);
        check(slot >= 0 && slot < Main.maxNPCs, "native ranged enemy sight fixture allocated");
        if (slot < 0 || slot >= Main.maxNPCs) return;
        NPC enemy = Main.npc[slot];
        owned.Add(enemy);
        Vector2 previousCenter = actor.Center;
        Vector2 previousVelocity = actor.velocity;
        actor.Center = enemy.Center + new Vector2(160, 0);
        enemy.target = actor.whoAmI;
        int boltType = enemy.ModNPC switch
        {
            TalismanBat or HerbGardenVineSpirit => ModContent.ProjectileType<EnemySpiritBoltProjectile>(),
            TribulationCloudling => ModContent.ProjectileType<TribulationWarningLineProjectile>(),
            _ => ModContent.ProjectileType<BossSpiritBoltProjectile>(),
        };
        var oldBolts = Main.projectile.Take(Main.maxProjectiles)
            .Where(projectile => projectile.active && projectile.type == boltType).ToHashSet();
        Projectile[] NewBolts() => Main.projectile.Take(Main.maxProjectiles)
            .Where(projectile => projectile.active && projectile.type == boltType && !oldBolts.Contains(projectile)).ToArray();
        int wallOffset = enemy.ModNPC is ObsessedSwordCultivator ? 48 : 80;
        int wallX = (int)(enemy.Center.X + wallOffset) / 16, wallY = (int)enemy.Center.Y / 16 - 3;
        var wall = new AuditTileSnapshot[7];
        for (int i = 0; i < wall.Length; i++) wall[i] = AuditTileSnapshot.Capture(Main.tile[wallX, wallY + i]);
        void PlaceWall()
        {
            for (int i = 0; i < wall.Length; i++)
            {
                Tile tile = Main.tile[wallX, wallY + i];
                tile.ClearEverything();
                tile.TileType = TileID.Stone;
                tile.HasTile = true;
            }
        }
        void RestoreWall()
        {
            for (int i = 0; i < wall.Length; i++) wall[i].Restore(Main.tile[wallX, wallY + i]);
        }
        try
        {
            if (enemy.ModNPC is FurnaceAshGolem or WanderingSpiritSlime)
            {
                enemy.Center = new Vector2(wallX * 16 - enemy.width / 2f, enemy.Center.Y);
                actor.Center = new Vector2(wallX * 16 + 23, enemy.Center.Y);
                int previousMode = Main.netMode;
                try
                {
                    foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
                    {
                        Main.netMode = mode;
                        int cooldownSlot = -1;
                        PlaceWall();
                        check(!enemy.ModNPC.CanHitPlayer(actor, ref cooldownSlot) && cooldownSlot == -1,
                            "native stone wall vetoes contact without changing the cooldown slot: " + enemy.ModNPC.Name);
                        RestoreWall();
                        check(enemy.ModNPC.CanHitPlayer(actor, ref cooldownSlot) && cooldownSlot == -1,
                            "native ordinary hit check resumes after the wall is removed: " + enemy.ModNPC.Name);
                    }
                    AuditOrdinaryEnemyContact(check, enemy, wallX, PlaceWall, RestoreWall);
                }
                finally
                {
                    Main.netMode = previousMode;
                    RestoreWall();
                }
                return;
            }
            if (enemy.ModNPC is ScriptureArchiveEcho)
            {
                int StrikeEcho()
                {
                    int life = enemy.life;
                    try
                    {
                        NPC.HitInfo hit = enemy.CalculateHitInfo(100, hitDirection: 1, damageVariation: false);
                        enemy.StrikeNPC(hit);
                        int lost = life - enemy.life;
                        check(enemy.active && lost == hit.Damage && lost > 0,
                            $"native archive echo loses the calculated life on a real strike: defense={enemy.defense}, damage={lost}");
                        return lost;
                    }
                    finally { enemy.life = life; }
                }
                try
                {
                    int unshieldedDamage = StrikeEcho();
                    for (int frame = 0; frame < 3 * windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.localAI[1] == 2
                        && enemy.localAI[2] == 0 && NewBolts().Length == 6,
                        "native archive echo has fired two volleys and is one frame from the third");
                    PlaceWall();
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.localAI[1] == 2 && enemy.defense == 28
                        && enemy.localAI[2] == 0 && NewBolts().Length == 6,
                        "native wall cancels the third archive volley and prevents its shield");
                    RestoreWall();
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 74, warningFrames: 30,
                        interrupt: PlaceWall);
                    RestoreWall();

                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.localAI[2] == 0 && NewBolts().Length == 6,
                        "native archive echo waits its full volley windup after sight returns");
                    var replacement = new Player { whoAmI = actor.whoAmI, active = true, statLife = 100 };
                    replacement.Center = enemy.Center - new Vector2(160, 0);
                    try
                    {
                        Main.player[actor.whoAmI] = replacement;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 1 && enemy.localAI[1] == 2 && NewBolts().Length == 6,
                            "native archive echo resets its volley windup on slot reuse and retains the shield cycle");
                        for (int frame = 1; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 6,
                            "native archive echo waits the full interval for the replacement");
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[2] == 30 && NewBolts().Count(projectile => projectile.hostile && projectile.velocity.X < 0) == 3,
                            "native archive echo shields on its third completed volley aimed at the replacement");
                    }
                    finally
                    {
                        Main.player[actor.whoAmI] = actor;
                    }
                    enemy.ModNPC.PostAI();
                    Projectile[] volleys = NewBolts();
                    check(enemy.localAI[1] == 0 && enemy.localAI[2] == 29 && enemy.defense == 72
                        && volleys.Length == 9 && volleys.All(projectile => projectile.hostile),
                        "native changing target during shielding preserves the shield and its remaining duration");
                    int shieldedDamage = StrikeEcho();
                    check(unshieldedDamage - shieldedDamage == 22,
                        $"native archive echo shield reduces the same hit: unshielded={unshieldedDamage}, shielded={shieldedDamage}");

                    PlaceWall();
                    for (int frame = 0; frame < 30; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[2] == 0 && enemy.defense == 28 && NewBolts().Length == 9,
                        "native archive shield expires even while a solid wall blocks line of sight");
                    check(StrikeEcho() == unshieldedDamage,
                        "native archive echo takes its original damage once the shield expires");
                }
                finally
                {
                    RestoreWall();
                }
                return;
            }
            if (enemy.ModNPC is TribulationCloudling)
            {
                Vector2 initialCenter = enemy.Center;
                UnifiedRandom previousRandom = Main.rand;
                try
                {
                    Main.rand = new UnifiedRandom(932);
                    PlaceWall();
                    enemy.localAI[0] = windup - 1;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.Center == initialCenter && NewBolts().Length == 0
                        && Main.rand.Next() == new UnifiedRandom(932).Next(),
                        "native wall cancels cloudling teleport and warning before random destination selection");
                    RestoreWall();

                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.Center == initialCenter && NewBolts().Length == 0,
                        "native cloudling requires a full fresh windup after sight returns");
                    enemy.netUpdate = false;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.Center != initialCenter && enemy.netUpdate
                        && !Collision.SolidCollision(enemy.position, enemy.width, enemy.height) && NewBolts().Length == 1,
                        "native cloudling teleports to open terrain and creates one warning on frame 150");
                    enemy.Center = initialCenter;
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    var replacement = new Player { whoAmI = actor.whoAmI, active = true, statLife = 100 };
                    replacement.Center = initialCenter - new Vector2(160, 0);
                    try
                    {
                        Main.player[actor.whoAmI] = replacement;
                        Main.rand = new UnifiedRandom(933);
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 1 && enemy.Center == initialCenter && NewBolts().Length == 1
                            && Main.rand.Next() == new UnifiedRandom(933).Next(),
                            "native cloudling abandons the prepared teleport without a warning or destination roll on slot reuse");
                        for (int frame = 1; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 1,
                            "native cloudling waits a full teleport interval for the replacement");
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && NewBolts().Count(projectile =>
                            Vector2.DistanceSquared(projectile.Center, replacement.Center) < 0.001f) == 1,
                            "native cloudling places its new lightning warning at the replacement player");
                    }
                    finally
                    {
                        Main.player[actor.whoAmI] = actor;
                    }
                    foreach (int side in new[] { -1, 1 })
                    {
                        float right = Main.maxTilesX * 16f;
                        actor.Center = new Vector2(side < 0 ? 80f : right - 80f, 240f);
                        actor.velocity = new Vector2(side * 8f, 0f);
                        enemy.Center = actor.Center - new Vector2(side * 64f, 0f);
                        enemy.ModNPC.PostAI();
                        enemy.localAI[0] = windup - 1;
                        var beforeWarning = NewBolts().ToHashSet();
                        enemy.ModNPC.PostAI();
                        var edgeWarnings = NewBolts().Where(warning => !beforeWarning.Contains(warning)).ToArray();
                        ownedProjectiles.AddRange(edgeWarnings);
                        Vector2 expected = new(side < 0 ? 48f : right - 48f, 240f);
                        check(edgeWarnings.Length == 1 && edgeWarnings[0].Center == expected
                            && !Collision.SolidCollision(enemy.position, enemy.width, enemy.height),
                            "native cloudling edge warning fits its marker while the teleport remains in open terrain");
                        Projectile edgeWarning = edgeWarnings[0];
                        var oldStrikes = Main.projectile.Where(shot => shot.active && shot.ModProjectile is TribulationLightningProjectile).ToHashSet();
                        for (int tick = 1; tick < TribulationWarningLineProjectile.Lifetime; tick++)
                            edgeWarning.Update(edgeWarning.whoAmI);
                        check(edgeWarning.active && edgeWarning.timeLeft == 1 && edgeWarning.ModProjectile.CanDamage() == false,
                            "native cloudling edge marker retains all harmless warning frames");
                        edgeWarning.Update(edgeWarning.whoAmI);
                        var strikes = Main.projectile.Where(shot => shot.active && shot.ModProjectile is TribulationLightningProjectile
                            && !oldStrikes.Contains(shot)).ToArray();
                        ownedProjectiles.AddRange(strikes);
                        check(strikes.Length == 1 && strikes[0].Center == new Vector2(expected.X, 48f)
                            && strikes[0].ModProjectile.CanDamage() == true,
                            "native cloudling edge warning releases one live strike in the warned column");
                        foreach (Projectile strike in strikes) strike.active = false;
                    }
                }
                finally
                {
                    RestoreWall();
                    Main.rand = previousRandom;
                }
                return;
            }
            if (enemy.ModNPC is ObsessedSwordCultivator sword)
            {
                actor.Center = enemy.Center + new Vector2(80, 0);
                var hit = new Projectile { owner = actor.whoAmI };
                sword.OnHitByProjectile(hit, default, 1);
                check(enemy.localAI[1] == 1, "native visible projectile owner arms the sword counter");
                try
                {
                    PlaceWall();
                    enemy.localAI[0] = windup - 1;
                    enemy.justHit = true;
                    Vector2 priorVelocity = enemy.velocity;
                    sword.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.localAI[1] == 0 && enemy.localAI[2] == 0
                        && enemy.velocity == priorVelocity && enemy.damage == enemy.defDamage,
                        "native stone wall cancels the prepared sword counter even on a hit frame");
                    sword.OnHitByProjectile(hit, default, 1);
                    check(enemy.localAI[1] == 0, "native obstructed projectile owner cannot rearm the sword counter");
                }
                finally
                {
                    enemy.justHit = false;
                    RestoreWall();
                }
                for (int frame = 0; frame < windup - 1; frame++) sword.PostAI();
                check(enemy.localAI[0] == windup - 1 && enemy.localAI[1] == 0 && enemy.localAI[2] == 0,
                    "native sword windup restarts without the cancelled counter");
                sword.OnHitByProjectile(hit, default, 1);
                sword.PostAI();
                check(enemy.localAI[0] == 0 && enemy.localAI[2] == 30 && Math.Abs(enemy.velocity.X - 12f) < 0.001f
                    && enemy.damage == (int)(enemy.defDamage * 1.3f),
                    "native sword counter fires on frame 120 after a new visible hit");
                int targetSlot = enemy.target;
                Player original = Main.player[targetSlot];
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(80, 0);
                try
                {
                    sword.OnHitByProjectile(hit, default, 1);
                    enemy.localAI[0] = windup - 1;
                    Main.player[targetSlot] = replacement;
                    enemy.netUpdate = false;
                    enemy.justHit = true;
                    sword.PostAI();
                    check(enemy.localAI[0] == 1 && enemy.localAI[1] == 0 && enemy.localAI[2] == 0
                        && enemy.damage == enemy.defDamage && enemy.netUpdate,
                        "native sword retarget disarms the prepared and active counter even on a previous hit frame");
                    enemy.justHit = false;
                    for (int frame = 1; frame < windup - 1; frame++) sword.PostAI();
                    sword.PostAI();
                    check(enemy.localAI[2] == 0 && Math.Abs(enemy.velocity.X + 9f) < 0.001f,
                        "native sword can only execute a normal dash without a fresh hit from its replacement");
                    sword.OnHitByProjectile(hit, default, 1);
                    for (int frame = 0; frame < windup; frame++) sword.PostAI();
                    check(enemy.localAI[2] == 30 && Math.Abs(enemy.velocity.X + 12f) < 0.001f,
                        "native replacement player can arm an independent sword counter");
                }
                finally
                {
                    Main.player[targetSlot] = original;
                    enemy.justHit = false;
                }
                return;
            }
            if (enemy.ModNPC is ShatteredJadeWorm worm)
            {
                using var packet = new MemoryStream();
                using var writer = new BinaryWriter(packet);
                try
                {
                    PlaceWall();
                    enemy.ai[0] = windup - 1;
                    enemy.netUpdate = false;
                    worm.AI();
                    worm.SendExtraAI(writer);
                    check(enemy.ai[0] == 0 && enemy.velocity.X > 0 && enemy.velocity.X < 3
                        && enemy.velocity.Y == 0 && enemy.netUpdate && packet.ToArray().SequenceEqual(new byte[] { 0, 0 }),
                        "native wall cancels worm dash without a dash event while pursuit continues");
                    enemy.netUpdate = false;
                    worm.AI();
                    check(enemy.ai[0] == 0 && !enemy.netUpdate,
                        "native persistent wall does not repeat the cancellation update");
                }
                finally
                {
                    RestoreWall();
                }
                for (int frame = 0; frame < 95; frame++) worm.AI();
                using (var warning = new MemoryStream())
                {
                    using (var warningWriter = new BinaryWriter(warning, System.Text.Encoding.UTF8, true))
                        worm.SendExtraAI(warningWriter);
                    warning.Position = 0;
                    using var warningReader = new BinaryReader(warning);
                    check(warningReader.ReadByte() == 0 && warningReader.ReadByte() == 25
                        && new Vector2(warningReader.ReadSingle(), warningReader.ReadSingle()) == Vector2.UnitX,
                        "native worm advertises its locked aim and countdown without emitting a dash event");
                }
                for (int frame = 95; frame < windup - 1; frame++) worm.AI();
                check(enemy.ai[0] == windup - 1 && enemy.velocity.X < 3 && enemy.velocity.Y == 0,
                    "native worm completes a fresh windup after sight returns");
                int wormCooldown = -1;
                check(!worm.CanHitPlayer(actor, ref wormCooldown), "native worm contact remains disabled on the last warning frame");
                enemy.netUpdate = false;
                Vector2 beforeWormDash = actor.Center;
                actor.Center = enemy.Center - new Vector2(160, 0);
                try { worm.AI(); }
                finally { actor.Center = beforeWormDash; }
                worm.SendExtraAI(writer);
                check(enemy.ai[0] == 0 && Vector2.DistanceSquared(enemy.velocity, new Vector2(9, -2)) < 0.000001f
                    && enemy.netUpdate && packet.ToArray().SequenceEqual(new byte[] { 0, 0, 1, 0 }),
                    "native worm advances the dash event once on its real firing frame");
                check(worm.CanHitPlayer(actor, ref wormCooldown), "native worm contact resumes when its dash releases");
                for (int frame = 0; frame < windup - 1; frame++) worm.AI();
                int targetSlot = enemy.target;
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(160, 0);
                Player original = Main.player[targetSlot];
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.netUpdate = false;
                    worm.AI();
                    worm.SendExtraAI(writer);
                    check(enemy.ai[0] == 1 && enemy.netUpdate && packet.ToArray().SequenceEqual(new byte[] { 0, 0, 1, 0, 1, 0 }),
                        "native same-slot worm retarget synchronizes windup reset without emitting a dash event");
                    for (int frame = 1; frame < windup; frame++) worm.AI();
                    worm.SendExtraAI(writer);
                    check(enemy.ai[0] == 0 && Vector2.DistanceSquared(enemy.velocity, new Vector2(-9, -2)) < 0.000001f
                        && packet.ToArray().SequenceEqual(new byte[] { 0, 0, 1, 0, 1, 0, 2, 0 }),
                        "native worm dashes toward its replacement only after a fresh 120-frame windup");
                    // Move the original actor into the vacant slot and let vanilla targeting find it.
                    int alternateSlot = targetSlot == 0 ? 1 : 0;
                    Player previousAlternate = Main.player[alternateSlot];
                    int originalActorSlot = actor.whoAmI;
                    try
                    {
                        actor.whoAmI = alternateSlot;
                        Main.player[alternateSlot] = actor;
                        for (int frame = 0; frame < windup - 1; frame++) worm.AI();
                        check(worm.DashWarningTicks == 1 && enemy.target == targetSlot,
                            "native worm warns its living target even with a second player present");
                        replacement.dead = true;
                        enemy.netUpdate = false;
                        worm.AI();
                        check(enemy.target == alternateSlot && enemy.ai[0] == 1 && enemy.netUpdate
                            && worm.DashWarningTicks == 0 && worm.DashSequence == 2,
                            "native worm cancels on its final warning frame and selects the other living player");
                        for (int frame = 1; frame < 94; frame++) worm.AI();
                        check(worm.DashWarningTicks == 0 && worm.DashSequence == 2,
                            "native worm does not recycle a dead target's warning");
                        worm.AI();
                        check(worm.DashWarningTicks == 25 && worm.DashSequence == 2,
                            "native worm grants the newly selected player a full warning");
                        for (int frame = 0; frame < 25; frame++) worm.AI();
                        check(worm.DashSequence == 3 && Vector2.DistanceSquared(enemy.velocity, new Vector2(9, -2)) < 0.000001f,
                            "native worm releases once toward the living player");
                    }
                    finally
                    {
                        Main.player[alternateSlot] = previousAlternate;
                        actor.whoAmI = originalActorSlot;
                    }
                }
                finally
                {
                    Main.player[targetSlot] = original;
                }
                return;
            }
            if (enemy.ModNPC is IronShardSpirit)
            {
                var neighbors = new List<NPC>();
                try
                {
                    for (int i = 0; i < 5; i++)
                    {
                        int neighborSlot = NPC.NewNPC(source, (int)enemy.Center.X - 40 - i * 20, 200, type);
                        check(neighborSlot >= 0 && neighborSlot < Main.maxNPCs, "native iron shard neighbor allocated");
                        if (neighborSlot < 0 || neighborSlot >= Main.maxNPCs) return;
                        NPC neighbor = Main.npc[neighborSlot];
                        owned.Add(neighbor);
                        neighbors.Add(neighbor);
                    }
                    PlaceWall();
                    enemy.localAI[0] = windup - 1;
                    Vector2 priorVelocity = enemy.velocity;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.velocity == priorVelocity,
                        "native stone wall cancels a prepared iron shard swarm dash");
                    RestoreWall();
                    enemy.ModNPC.PostAI();
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 49, warningFrames: 25,
                        interrupt: PlaceWall);
                    RestoreWall();

                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.velocity == priorVelocity,
                        "native iron shard waits the complete dash windup after the wall is removed");
                    int cooldown = -1;
                    check(!enemy.ModNPC.CanHitPlayer(actor, ref cooldown),
                        "native iron shard contact stays disabled on the final warning frame");
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && Math.Abs(enemy.velocity.X - 22f) < 0.001f && enemy.netUpdate,
                        "native visible iron shard swarm dashes on frame 75 at the double-speed cap");
                    check(enemy.ModNPC.CanHitPlayer(actor, ref cooldown),
                        "native iron shard contact resumes when the locked dash releases");
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    int targetSlot = enemy.target;
                    Player original = Main.player[targetSlot];
                    var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                    replacement.Center = enemy.Center - new Vector2(180, 0);
                    try
                    {
                        Main.player[targetSlot] = replacement;
                        enemy.velocity = Vector2.Zero;
                        enemy.netUpdate = false;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 1 && enemy.velocity == Vector2.Zero && enemy.netUpdate,
                            "native iron shard cannot spend a prepared swarm dash against a same-slot replacement");
                        for (int frame = 1; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == windup - 1 && enemy.velocity == Vector2.Zero,
                            "native iron shard waits the full replacement-target windup");
                        foreach (NPC neighbor in neighbors.Skip(1)) neighbor.active = false;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && enemy.netUpdate
                            && Vector2.DistanceSquared(enemy.velocity, new Vector2(-13.75f, 0)) < 0.000001f,
                            "native fresh iron shard dash uses the replacement direction and live swarm count at launch");
                    }
                    finally
                    {
                        Main.player[targetSlot] = original;
                    }
                }
                finally
                {
                    RestoreWall();
                    foreach (NPC neighbor in neighbors) neighbor.active = false;
                }
                return;
            }
            if (enemy.ModNPC is CelestialPuppet)
            {
                Vector2[] expectedMoves = { new(7, 0), new(0, -8), new(10, 0) };
                int expectedBolts = 0;
                for (int phase = 0; phase < expectedMoves.Length; phase++)
                {
                    enemy.velocity = Vector2.Zero;
                    try
                    {
                        PlaceWall();
                        enemy.localAI[0] = windup - 1;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && enemy.localAI[1] == phase
                            && enemy.velocity == Vector2.Zero && NewBolts().Length == expectedBolts,
                            "native stone wall cancels a prepared puppet move without advancing its phase: " + phase);
                    }
                    finally
                    {
                        RestoreWall();
                    }
                    enemy.ModNPC.PostAI(); // Reacquire the target cleared by the preceding wall case.
                    try
                    {
                        AuditEnemyWarningPackets(check, actor, enemy, output, windup: 99, warningFrames: 30,
                            interrupt: PlaceWall);
                    }
                    finally { RestoreWall(); }
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.localAI[1] == phase
                        && enemy.velocity == Vector2.Zero && NewBolts().Length == expectedBolts,
                        "native puppet waits a full windup after sight returns: " + phase);
                    int puppetCooldown = -1;
                    check(!enemy.ModNPC.CanHitPlayer(actor, ref puppetCooldown),
                        "native puppet suppresses contact during the move warning: " + phase);
                    Vector2 originalAim = actor.Center;
                    actor.Center = enemy.Center - new Vector2(160, 0);
                    try { enemy.ModNPC.PostAI(); }
                    finally { actor.Center = originalAim; }
                    if (phase == 1) expectedBolts++;
                    check(enemy.localAI[0] == 0 && enemy.localAI[1] == (phase + 1) % expectedMoves.Length
                        && Vector2.DistanceSquared(enemy.velocity, expectedMoves[phase]) < 0.000001f
                        && NewBolts().Length == expectedBolts,
                        "native puppet executes the preserved move and advances its rotation: " + phase);
                    check(enemy.ModNPC.CanHitPlayer(actor, ref puppetCooldown),
                        "native puppet contact is enabled after releasing the move: " + phase);
                }
                Projectile[] puppetBolts = NewBolts();
                check(puppetBolts.Length == 1 && puppetBolts[0].hostile && puppetBolts[0].velocity.X > 0,
                    "native puppet rotation fires only the hostile aimed bolt from the jumping move");
                enemy.velocity = Vector2.Zero;
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                int targetSlot = enemy.target;
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(120, 0);
                Player original = Main.player[targetSlot];
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 1 && enemy.localAI[1] == 0 && enemy.velocity == Vector2.Zero,
                        "native replacement in the same player slot cannot inherit a prepared puppet dash");
                    for (int frame = 0; frame < windup - 2; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.velocity == Vector2.Zero,
                        "native puppet waits the full windup for the replacement in the same slot");
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[1] == 1 && enemy.velocity == new Vector2(-7, 0) && NewBolts().Length == 1,
                        "native puppet preserves the attack phase and dashes toward the replacement");
                }
                finally
                {
                    Main.player[targetSlot] = original;
                }
                return;
            }
            if (enemy.ModNPC is HerbGardenVineSpirit vine)
            {
                actor.Center = enemy.Center + new Vector2(200, 0);
                try
                {
                    PlaceWall();
                    enemy.life = enemy.lifeMax - 2;
                    enemy.localAI[0] = 89;
                    enemy.localAI[1] = windup - 1;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[1] == 0 && NewBolts().Length == 0 && enemy.life == enemy.lifeMax,
                        "native stone wall resets the vine shot while healing still resolves");
                }
                finally
                {
                    RestoreWall();
                }
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                check(enemy.localAI[1] == windup - 1 && NewBolts().Length == 0,
                    "native vine rebuilds its full windup after the wall is removed");
                using var warning = new MemoryStream();
                using var writer = new BinaryWriter(warning);
                vine.SendExtraAI(writer);
                warning.Position = 13;
                using var reader = new BinaryReader(warning);
                check(reader.ReadByte() == 1 && reader.ReadSingle() > 0,
                    "native vine sends a rightward warning through the final windup frame");
                actor.Center = enemy.Center - new Vector2(200, 0);
                enemy.ModNPC.PostAI();
                Projectile[] vineBolts = NewBolts();
                check(enemy.localAI[1] == 0 && vineBolts.Length == 1 && vineBolts[0].hostile && vineBolts[0].velocity.X > 0,
                    "native vine fires along the warning on frame 130 after the target crosses");
                actor.Center = enemy.Center + new Vector2(200, 0);
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                int targetSlot = enemy.target;
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(200, 0);
                Player original = Main.player[targetSlot];
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.life = enemy.lifeMax - 2;
                    enemy.localAI[0] = 89;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[1] == 1 && NewBolts().Length == 1 && enemy.life == enemy.lifeMax,
                        "native same-slot vine retarget restarts shot windup and still completes its scheduled heal");
                    for (int frame = 0; frame < windup - 2; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[1] == windup - 1 && NewBolts().Length == 1,
                        "native vine waits the full shot windup for its replacement target");
                    enemy.ModNPC.PostAI();
                    check(NewBolts().Length == 2 && NewBolts().Count(bolt => bolt.hostile && bolt.velocity.X < 0) == 1,
                        "native vine fires the fresh hostile bolt toward the replacement target");
                }
                finally
                {
                    Main.player[targetSlot] = original;
                }
                return;
            }
            if (enemy.ModNPC is TalismanBat bat)
            {
                int seed = Enumerable.Range(0, 100).First(candidate => new UnifiedRandom(candidate).NextFloat() < 0.15f);
                UnifiedRandom previousRandom = Main.rand;
                try
                {
                    PlaceWall();
                    Main.rand = new UnifiedRandom(seed);
                    for (int frame = 0; frame < windup; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && NewBolts().Length == 0
                        && Main.rand.Next() == new UnifiedRandom(seed).Next(),
                        "native wall prevents a bat from charging or consuming a chance roll");
                    RestoreWall();

                    Main.rand = new UnifiedRandom(seed);
                    for (int frame = 0; frame < windup - 25; frame++) bat.PostAI();
                    using var warning = new MemoryStream();
                    using var writer = new BinaryWriter(warning);
                    using var reader = new BinaryReader(warning);
                    bat.SendExtraAI(writer);
                    warning.Position = 0;
                    check(reader.ReadByte() == 25 && reader.ReadSingle() > 0,
                        "native bat publishes a 25-frame warning toward the visible target");
                    PlaceWall();
                    bat.PostAI();
                    warning.Position = 0;
                    bat.SendExtraAI(writer);
                    warning.Position = 0;
                    check(reader.ReadByte() == 0 && enemy.localAI[0] == 0 && NewBolts().Length == 0,
                        "native wall cancels an active bat warning");
                    RestoreWall();

                    Main.rand = new UnifiedRandom(seed);
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 0,
                        "native bat waits the full window after sight returns");
                    Vector2 originalCenter = actor.Center;
                    try
                    {
                        actor.Center = enemy.Center - new Vector2(160, 0);
                        enemy.ModNPC.PostAI();
                    }
                    finally { actor.Center = originalCenter; }
                    Projectile[] batBolts = NewBolts();
                    check(enemy.localAI[0] == 0 && batBolts.Length == 1 && batBolts[0].hostile && batBolts[0].velocity.X > 0,
                        "native bat fires a hostile spirit bolt along its warning on frame 120 after the target crosses");
                    Main.rand = new UnifiedRandom(seed);
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    int targetSlot = enemy.target;
                    var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                    replacement.Center = enemy.Center - new Vector2(160, 0);
                    Player original = Main.player[targetSlot];
                    try
                    {
                        Main.player[targetSlot] = replacement;
                        Main.rand = new UnifiedRandom(seed);
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 1 && NewBolts().Length == 1
                            && Main.rand.Next() == new UnifiedRandom(seed).Next(),
                            "native same-slot bat retarget restarts its windup without rolling its shot chance");
                        Main.rand = new UnifiedRandom(seed);
                        for (int frame = 1; frame < windup; frame++) enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && NewBolts().Length == 2
                            && NewBolts().Count(bolt => bolt.hostile && bolt.velocity.X < 0) == 1,
                            "native bat rolls and fires toward the replacement after a fresh 120-frame windup");
                    }
                    finally
                    {
                        Main.player[targetSlot] = original;
                    }
                }
                finally
                {
                    RestoreWall();
                    Main.rand = previousRandom;
                }
                return;
            }
            if (enemy.ModNPC is ThunderPatternHawk)
            {
                try
                {
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 109, warningFrames: 30,
                        interrupt: PlaceWall);
                    enemy.localAI[0] = windup - 1;
                    Vector2 priorVelocity = enemy.velocity;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.localAI[1] == 0 && enemy.velocity == priorVelocity,
                        "native stone wall prevents a prepared hawk dive");
                    RestoreWall();

                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && enemy.localAI[1] == 0,
                        "native hawk restarts the full dive windup after the wall is removed");
                    Vector2 targetCenter = actor.Center;
                    actor.Center = enemy.Center - new Vector2(100, 0);
                    enemy.ModNPC.PostAI();
                    actor.Center = targetCenter;
                    check(enemy.localAI[1] == 1 && Math.Abs(enemy.velocity.X - 15f) < 0.001f,
                        "native hawk launches along its warning on the scheduled frame even if its target changes sides");
                    enemy.velocity = new Vector2(-3, 2);
                    enemy.ModNPC.PostAI();
                    check(enemy.velocity == new Vector2(15, 0) && enemy.localAI[1] == 1,
                        "native hawk flight restores the locked direction after ordinary steering changes its velocity");

                    PlaceWall();
                    enemy.netUpdate = false;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.localAI[1] == 0
                        && Math.Abs(enemy.velocity.X - 4.5f) < 0.001f && enemy.netUpdate,
                        "native stone wall brakes and synchronizes an active hawk dive");
                    RestoreWall();
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    int targetSlot = enemy.target;
                    Player original = Main.player[targetSlot];
                    var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                    replacement.Center = enemy.Center - new Vector2(160, 0);
                    try
                    {
                        Main.player[targetSlot] = replacement;
                        enemy.netUpdate = false;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && enemy.localAI[1] == 0 && enemy.netUpdate,
                            "native hawk cancels the warning when the same slot receives a replacement player");
                        for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == windup - 1 && enemy.localAI[1] == 0,
                            "native replacement waits the full hawk preparation and warning");
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[1] == 1 && Math.Abs(enemy.velocity.X + 15f) < 0.001f,
                            "native hawk dives toward the new player after a fresh warning");
                        Main.player[targetSlot] = original;
                        enemy.ModNPC.PostAI();
                        check(enemy.localAI[0] == 0 && enemy.localAI[1] == 0 && Math.Abs(enemy.velocity.X + 4.5f) < 0.001f,
                            "native swapping targets mid-dive brakes the old attack once");
                    }
                    finally
                    {
                        Main.player[targetSlot] = original;
                    }
                    AuditNativeHawkDive(check, actor, enemy.whoAmI);
                    AuditOrdinaryEnemyContact(check, enemy, wallX, PlaceWall, RestoreWall);
                }
                finally
                {
                    RestoreWall();
                }
                return;
            }
            if (enemy.ModNPC is HeavenTabletGuard)
            {
                Vector2 originalGuardCenter = enemy.Center;
                try
                {
                    PlaceWall();
                    enemy.Center = new Vector2(wallX * 16 - 24, enemy.Center.Y);
                    actor.Center = enemy.Center + new Vector2(47, 0);
                    enemy.localAI[1] = 136;
                    enemy.ModNPC.PostAI();
                    check(NewBolts().Length == 0 && enemy.localAI[1] == 135 && enemy.defense == 82
                        && actor.velocity == previousVelocity,
                        "native stone wall blocks both a scheduled guard pulse and an in-range shove");
                }
                finally
                {
                    RestoreWall();
                    enemy.Center = originalGuardCenter;
                }
                actor.Center = enemy.Center + new Vector2(160, 0);
                for (int frame = 0; frame < 44; frame++) enemy.ModNPC.PostAI();
                check(NewBolts().Length == 0 && enemy.localAI[1] == 91,
                    "native guard does not replay the skipped pulse before the next scheduled frame");
                enemy.ModNPC.PostAI();
                Projectile[] guardBolts = NewBolts();
                check(guardBolts.Length == 1 && guardBolts[0].hostile && enemy.localAI[1] == 90,
                    "native guard fires one pulse on the next visible scheduled frame");
                actor.Center = enemy.Center + new Vector2(47, 0);
                enemy.ModNPC.PostAI();
                check(Vector2.DistanceSquared(actor.velocity, previousVelocity + new Vector2(2, 0)) < 0.000001f
                    && enemy.localAI[1] == 0,
                    "native guard shoves a visible player in range and exits the advance");
                return;
            }
            bool attacksWithDash = enemy.ModNPC is MoonboneCultivator;
            if (enemy.ModNPC is StarEclipsedCultivator)
            {
                bool distantActive = Main.player[1].active;
                try
                {
                    Main.player[1].active = false;
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 104, warningFrames: 30,
                        interrupt: () => actor.dead = true);
                }
                finally
                {
                    actor.dead = false;
                    Main.player[1].active = distantActive;
                }
            }
            try
            {
                if (attacksWithDash)
                {
                    Vector2 inRange = actor.Center;
                    try
                    {
                        AuditEnemyWarningPackets(check, actor, enemy, output, windup: 44, warningFrames: 25,
                            interrupt: () => actor.Center = enemy.Center + new Vector2(641f, 0f));
                        check(enemy.localAI[0] == 0 && enemy.velocity == Vector2.Zero && NewBolts().Length == 0,
                            "native Moonbone range exit cancels both parts of the combo");
                    }
                    finally { actor.Center = inRange; }
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 44, warningFrames: 25,
                        interrupt: PlaceWall);
                    check(enemy.localAI[0] == 0 && NewBolts().Length == 0,
                        "native wall cancels the synchronized Moonbone warning before the combo");
                }
                else PlaceWall();
                enemy.localAI[0] = windup - 1;
                Vector2 priorVelocity = enemy.velocity;
                enemy.ModNPC.PostAI();
                check(enemy.localAI[0] == 0 && NewBolts().Length == 0 && (!attacksWithDash || enemy.velocity == priorVelocity),
                    "native wall cancels the prepared attack before it fires or dashes: " + enemy.ModNPC.Name);
            }
            finally
            {
                RestoreWall();
            }
            for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
            check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 0,
                "native restored sight still requires the complete subsequent shot windup");
            enemy.ModNPC.PostAI();
            Projectile[] bolts = NewBolts();
            check(bolts.Length == 1 && bolts[0].hostile && enemy.localAI[0] == 0
                && bolts[0].velocity.X > 0
                && (!attacksWithDash || System.Math.Abs(enemy.velocity.X - 12f) < 0.001f),
                "native cleared wall allows exactly one hostile bolt with the expected direction on the firing frame");
            if (enemy.ModNPC is MoonboneCultivator)
            {
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                int targetSlot = enemy.target;
                Player previous = Main.player[targetSlot];
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(160, 0);
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.velocity = Vector2.Zero;
                    enemy.netUpdate = false;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 0 && enemy.velocity == Vector2.Zero && NewBolts().Length == 1 && enemy.netUpdate,
                        "native Moonbone Cultivator cancels its warning after same-slot player replacement");
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 1 && enemy.velocity == Vector2.Zero,
                        "native Moonbone Cultivator rebuilds the full warning before acting");
                    enemy.ModNPC.PostAI();
                    check(NewBolts().Length == 2 && NewBolts().Count(bolt => bolt.hostile && bolt.velocity.X < -8f) == 1
                        && Math.Abs(enemy.velocity.X + 12f) < 0.001f, "native Moonbone Cultivator fires and dashes toward the replacement");
                }
                finally
                {
                    Main.player[targetSlot] = previous;
                }
            }
            if (enemy.ModNPC is StarEclipsedCultivator)
            {
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                int targetSlot = enemy.target;
                Player previous = Main.player[targetSlot];
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = enemy.Center - new Vector2(320, 0);
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.life = 1;
                    enemy.localAI[1] = 181;
                    enemy.velocity = Vector2.Zero;
                    enemy.netUpdate = false;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 1 && enemy.localAI[1] == 1 && NewBolts().Length == 1
                        && enemy.velocity == Vector2.Zero && enemy.netUpdate,
                        "native cultivator clears its firing warning and retreat buildup for a same-slot replacement");
                    for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                    check(NewBolts().Length == 2 && NewBolts().Count(bolt => bolt.hostile && bolt.velocity.X < -7f) == 1
                        && enemy.velocity == Vector2.Zero, "native cultivator fires left only after a fresh shot windup");
                    for (int frame = windup; frame < 182; frame++) enemy.ModNPC.PostAI();
                    check(enemy.localAI[1] == 0 && Vector2.DistanceSquared(enemy.velocity, new Vector2(6, 0)) < 0.000001f,
                        "native cultivator retreats away from the new player on its own fresh low-life timer");
                }
                finally
                {
                    Main.player[targetSlot] = previous;
                }
            }
            if (enemy.ModNPC is ArchivedImmortalSoul)
            {
                try
                {
                    AuditEnemyWarningPackets(check, actor, enemy, output, windup: 69, warningFrames: 25,
                        interrupt: PlaceWall);
                }
                finally { RestoreWall(); }
                for (int frame = 0; frame < windup - 1; frame++) enemy.ModNPC.PostAI();
                int targetSlot = enemy.target;
                Player previous = Main.player[targetSlot];
                var replacement = new Player { whoAmI = targetSlot, active = true, statLife = 100 };
                replacement.Center = previous.Center;
                try
                {
                    Main.player[targetSlot] = replacement;
                    enemy.ModNPC.PostAI();
                    check(enemy.localAI[0] == 1 && NewBolts().Length == 1,
                        "native archive soul drops its prepared trajectory when the same slot receives another player");
                    Vector2 expected = Vector2.Zero;
                    for (int frame = 1; frame < windup - 1; frame++)
                    {
                        replacement.Center -= new Vector2(0, 0.125f);
                        enemy.ModNPC.PostAI();
                        if (frame == 69)
                            expected = (replacement.Center - enemy.Center - new Vector2(0, 17 * 0.125f))
                                .SafeNormalize(Vector2.UnitX) * 7f;
                    }
                    check(enemy.localAI[0] == windup - 1 && NewBolts().Length == 1,
                        "native archive soul waits a full tracking interval for the replacement");
                    replacement.Center += new Vector2(0, 60f);
                    enemy.ModNPC.PostAI();
                    check(NewBolts().Length == 2 && NewBolts().Count(bolt => bolt.hostile
                        && Vector2.DistanceSquared(bolt.velocity, expected) < 0.000001f) == 1,
                        "native archive soul preserves its warned lead when the replacement moves off the lane");
                }
                finally
                {
                    Main.player[targetSlot] = previous;
                }
            }
        }
        finally
        {
            foreach (Projectile bolt in NewBolts())
            {
                ownedProjectiles.Add(bolt);
                bolt.active = false;
            }
            enemy.active = false;
            actor.Center = previousCenter;
            actor.velocity = previousVelocity;
        }
    }

    private static void AuditEnemyContactMatrix(Action<bool, string> check)
    {
        int wallX = Main.maxTilesX / 2, wallY = 12, previousMode = Main.netMode;
        UnifiedRandom previousRandom = Main.rand;
        var snapshot = Enumerable.Range(-3, 7)
            .Select(dy => AuditTileSnapshot.Capture(Main.tile[wallX, wallY + dy])).ToArray();
        int[] types = [
            ModContent.NPCType<ShatteredJadeWorm>(), ModContent.NPCType<TalismanBat>(),
            ModContent.NPCType<MiasmaFlowerMoth>(), ModContent.NPCType<StarAbyssLarva>(),
            ModContent.NPCType<StarEclipsedCultivator>(), ModContent.NPCType<ScriptureArchiveEcho>(),
            ModContent.NPCType<HeavenTabletGuard>(), ModContent.NPCType<MoonboneCultivator>(),
            ModContent.NPCType<ArchivedImmortalSoul>(), ModContent.NPCType<CelestialPuppet>(),
            ModContent.NPCType<HerbGardenVineSpirit>(), ModContent.NPCType<ObsessedSwordCultivator>(),
            ModContent.NPCType<IronShardSpirit>(), ModContent.NPCType<TribulationCloudling>()
        ];
        try
        {
            Main.rand = new UnifiedRandom(1832);
            var actor = new Player { active = true, statLife = 100, Center = new Vector2(wallX * 16 + 17, wallY * 16) };
            foreach (int type in types)
            {
                var enemy = new NPC();
                enemy.SetDefaults(type);
                enemy.Center = new Vector2(wallX * 16 - 1, wallY * 16);
                check(enemy.Hitbox.Intersects(actor.Hitbox), $"native contact fixture overlaps across the wall: {enemy.ModNPC.Name}");
                foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
                {
                    Main.netMode = mode;
                    int cooldownSlot = -1;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        Tile tile = Main.tile[wallX, wallY + dy];
                        tile.ClearEverything();
                        tile.HasTile = true;
                        tile.TileType = TileID.Stone;
                    }
                    check(!enemy.ModNPC.CanHitPlayer(actor, ref cooldownSlot) && cooldownSlot == -1,
                        $"native actual tile collision blocks the contact hook: {enemy.ModNPC.Name}/{mode}");
                    for (int dy = -3; dy <= 3; dy++)
                        Main.tile[wallX, wallY + dy].ClearEverything();
                    check(enemy.ModNPC.CanHitPlayer(actor, ref cooldownSlot) && cooldownSlot == -1,
                        $"native contact hook works when the wall is removed: {enemy.ModNPC.Name}/{mode}");
                }
            }
        }
        finally
        {
            for (int dy = -3; dy <= 3; dy++)
                snapshot[dy + 3].Restore(Main.tile[wallX, wallY + dy]);
            Main.rand = previousRandom;
            Main.netMode = previousMode;
        }
    }

    private static void AuditOrdinaryEnemyContact(Action<bool, string> check, NPC enemy, int wallX, Action placeWall, Action restoreWall)
    {
        var collide = typeof(Player).GetMethod("Update_NPCCollision", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        check(collide != null, "native ordinary enemy audit can call the engine NPC collision frame");
        Player previous = Main.player[0];
        Player observer = Main.player[1];
        var context = (Main.netMode, Main.myPlayer, Netplay.Connection);
        var hitText = Main.combatText;
        int oldTarget = enemy.target;
        Vector2 oldCenter = enemy.Center;
        string name = enemy.ModNPC.Name;
        bool burns = enemy.ModNPC is FurnaceAshGolem;
        NPC[] otherNpcs = Main.npc.Where(npc => npc.active && npc != enemy).ToArray();
        try
        {
            foreach (NPC npc in otherNpcs) npc.active = false;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            enemy.target = observer.whoAmI;
            enemy.Center = new Vector2(wallX * 16 - 1, oldCenter.Y);
            Main.myPlayer = 0;
            Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
            {
                Main.netMode = mode;
                var victim = new Player { whoAmI = 0, active = true, statLife = 500, statLifeMax = 500, statLifeMax2 = 500 };
                Main.player[0] = victim;
                victim.Center = enemy.Center + new Vector2(48, 0);
                collide.Invoke(victim, null);
                check(victim.statLife == 500 && !victim.HasBuff(BuffID.OnFire3),
                    $"native {name} applies no contact damage or burn beyond its hitbox in mode {mode}");
                victim.Center = new Vector2(wallX * 16 + 17, enemy.Center.Y);
                check(victim.Hitbox.Intersects(enemy.Hitbox), $"native {name} fixture has overlapping hitboxes across the wall");
                placeWall();
                collide.Invoke(victim, null);
                check(victim.statLife == 500 && !victim.HasBuff(BuffID.OnFire3),
                    $"native {name} collision does not hit through a solid wall in mode {mode}");
                restoreWall();
                collide.Invoke(victim, null);
                int burn = victim.FindBuffIndex(BuffID.OnFire3);
                check(victim.statLife < 500
                    && (burns ? burn >= 0 && victim.buffTime[burn] == ExpectedLocalBuffDuration(BuffID.OnFire3, 180) : burn < 0)
                    && !observer.HasBuff(BuffID.OnFire3),
                    $"native {name} collision hits only the victim and applies its registered contact effect in mode {mode}");
                victim.ClearBuff(BuffID.OnFire3);
                int lifeAfterContact = victim.statLife;
                collide.Invoke(victim, null);
                check(victim.statLife == lifeAfterContact && !victim.HasBuff(BuffID.OnFire3),
                    $"native contact invulnerability prevents another {name} hit in mode {mode}");
            }
        }
        finally
        {
            enemy.target = oldTarget;
            enemy.Center = oldCenter;
            foreach (NPC npc in otherNpcs) npc.active = true;
            Main.player[0] = previous;
            Main.combatText = hitText;
            (Main.netMode, Main.myPlayer, Netplay.Connection) = context;
        }
    }

    private static void AuditNativeHawkDive(Action<bool, string> check, Player actor, int slot)
    {
        int tileX = Main.maxTilesX / 2, tileY = 12;
        const int wallOffset = 8;
        int wallX = (tileX + wallOffset) * 16;
        Vector2 spawn = new(tileX * 16, tileY * 16);
        var saved = new List<(int X, int Y, AuditTileSnapshot Snapshot)>();
        NPC original = Main.npc[slot];
        Vector2 originalCenter = actor.Center;
        Player other = Main.player[1 - actor.whoAmI];
        bool otherActive = other.active;
        UnifiedRandom originalRandom = Main.rand;
        try
        {
            other.active = false;
            Main.rand = new UnifiedRandom(21973);
            for (int x = tileX - 8; x <= tileX + 24; x++)
            for (int y = tileY - 6; y <= tileY + 6; y++)
            {
                Tile tile = Main.tile[x, y];
                saved.Add((x, y, AuditTileSnapshot.Capture(tile)));
                tile.ClearEverything();
            }

            NPC StartDive()
            {
                var hawk = new NPC();
                hawk.SetDefaults(ModContent.NPCType<ThunderPatternHawk>());
                hawk.whoAmI = slot;
                hawk.active = true;
                hawk.target = actor.whoAmI;
                hawk.Center = spawn;
                hawk.oldPosition = hawk.position;
                Main.npc[slot] = hawk;
                actor.Center = spawn + new Vector2(180, 0);
                hawk.localAI[0] = 109;
                for (int frame = 0; frame < 31; frame++)
                    hawk.ModNPC.PostAI();
                check(hawk.localAI[1] == 1 && hawk.velocity == new Vector2(15, 0), "native hawk begins the prepared horizontal dive");
                actor.Center = spawn - new Vector2(96, 0);
                return hawk;
            }

            NPC open = StartDive();
            for (int frame = 0; frame < 10; frame++)
                open.UpdateNPC(slot);
            check(open.active && open.localAI[1] == 1 && Vector2.DistanceSquared(open.Center, spawn + new Vector2(150, 0)) < 1f,
                $"native hawk stays on the warned horizontal path through ten complete NPC updates: {open.Center - spawn}");

            NPC blocked = StartDive();
            for (int row = -4; row <= 4; row++)
            {
                Tile tile = Main.tile[tileX + wallOffset, tileY + row];
                tile.TileType = TileID.Stone;
                tile.HasTile = true;
            }
            bool touchedWall = false, crossedWall = false;
            for (int frame = 0; frame < 20 && blocked.localAI[1] > 0; frame++)
            {
                blocked.UpdateNPC(slot);
                touchedWall |= blocked.collideX && blocked.Hitbox.Right == wallX;
                crossedWall |= blocked.Hitbox.Right > wallX;
            }
            check(blocked.active && touchedWall && !crossedWall && blocked.localAI[1] == 0,
                $"native hawk collides with a wall in its flight path and exits the dive without crossing it: {blocked.Hitbox.Right}/{wallX}");
        }
        finally
        {
            foreach (var tile in saved)
                tile.Snapshot.Restore(Main.tile[tile.X, tile.Y]);
            Main.npc[slot] = original;
            actor.Center = originalCenter;
            other.active = otherActive;
            Main.rand = originalRandom;
        }
    }

    private static void AuditEnemyWarningPackets(Action<bool, string> check, Player actor, NPC authority,
        AuditOutputSocket output, int windup, byte warningFrames, Action interrupt)
    {
        int timerOffset = authority.ModNPC switch
        {
            ScriptureArchiveEcho => 1,
            ArchivedImmortalSoul or CelestialPuppet or IronShardSpirit => 13,
            _ => 0
        };
        int slot = authority.whoAmI;
        var replica = new NPC { whoAmI = slot };
        var previousConnection = Netplay.Connection;
        long previousIdentity = NpcEncounterIdentitySystem.ClientLastSeen[slot];
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        try
        {
            NpcEncounterIdentitySystem.ClientLastSeen[slot] = 0;
            authority.localAI[0] = windup;
            foreach (byte expected in new byte[] { warningFrames, 0 })
            {
                if (expected == 0) interrupt();
                authority.netUpdate = false;
                authority.ModNPC.PostAI();
                check(authority.netUpdate, "native enemy requests synchronization on warning start and cancellation: " + authority.ModNPC.Name);
                NetMessage.SendData(MessageID.SyncNPC, 0, -1, null, slot);
                byte[] payload = output.Sent.Last(packet => packet.Length > 2 && packet[2] == MessageID.SyncNPC)[2..];

                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = actor.whoAmI;
                Netplay.Connection = new RemoteServer();
                Main.npc[slot] = replica;
                using var reader = new BinaryReader(new MemoryStream(payload));
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                buffer.GetData(0, payload.Length, out int kind);
                NPC received = Main.npc[slot];
                using var phase = new MemoryStream();
                using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, leaveOpen: true))
                    received.ModNPC.SendExtraAI(writer);
                using var sentPhase = new MemoryStream();
                using (var writer = new BinaryWriter(sentPhase, System.Text.Encoding.UTF8, leaveOpen: true))
                    authority.ModNPC.SendExtraAI(writer);
                check(kind == MessageID.SyncNPC && received.active && received.type == authority.type
                    && ReferenceEquals(replica, received) && phase.Length > timerOffset && phase.GetBuffer()[timerOffset] == expected
                    && phase.ToArray().SequenceEqual(sentPhase.ToArray()),
                    "native NPC decoder starts and clears the warning timer on the same replica: " + authority.ModNPC.Name);
                if (received.ModNPC is CelestialPuppet or IronShardSpirit && expected > 0)
                {
                    int cooldown = -1;
                    check(!received.ModNPC.CanHitPlayer(actor, ref cooldown),
                        "native replica suppresses contact during the synchronized warning: " + authority.ModNPC.Name);
                }
                if (authority.ModNPC is ThunderPatternHawk && expected > 0)
                {
                    phase.Position = 2;
                    using var warning = new BinaryReader(phase);
                    var direction = new Vector2(warning.ReadSingle(), warning.ReadSingle());
                    check(direction == (actor.Center - authority.Center).SafeNormalize(Vector2.UnitY),
                        "native hawk warning packet carries the actual locked launch direction");
                }
                if (authority.ModNPC is StarAbyssLarva or MoonboneCultivator or ScriptureArchiveEcho or ArchivedImmortalSoul or CelestialPuppet or IronShardSpirit)
                {
                    check(phase.Length == timerOffset + (expected > 0 ? 9 : 1),
                        "native warning sends direction only while active: " + authority.ModNPC.Name);
                    if (expected > 0)
                    {
                        phase.Position = timerOffset + 1;
                        using var warning = new BinaryReader(phase);
                        var direction = new Vector2(warning.ReadSingle(), warning.ReadSingle());
                        check(direction == (actor.Center - authority.Center).SafeNormalize(Vector2.UnitX),
                            "native replica receives the attack direction locked by authority: " + authority.ModNPC.Name);
                    }
                }
                Main.npc[slot] = authority;
                Main.netMode = previousMode;
                Main.myPlayer = previousLocal;
                Netplay.Connection = previousConnection;
            }
        }
        finally
        {
            Main.npc[slot] = authority;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Netplay.Connection = previousConnection;
            NpcEncounterIdentitySystem.ClientLastSeen[slot] = previousIdentity;
        }
    }
}
