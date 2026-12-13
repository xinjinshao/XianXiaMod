using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private void AuditBossScaling(Action<bool, string> check)
    {
        const int referenceDamage = 100;
        var loadedWorld = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld);
        var rows = new List<object>();
        var specialSeedRows = new List<object>();
        string[] bosses = { "SpiritVeinWyrm", "GardenWarden", "BlackFurnaceIronGolem", "TribulationCloudAvatar",
            "ThunderMarshJiao", "AbyssalStarWomb", "FormlessSwordSoul", "GreenwoodMedicineKingEcho",
            "HeavenTabletGuardian", "BrokenHeavenInspector", "MoonboneImmortal", "OldHeavenDaoCore" };
        try {
            Main.getGoodWorld = false;
            Main.zenithWorld = false;
            foreach (string name in bosses) {
                int previousModeLife = 0;
                foreach (int mode in new[] { 0, 1, 2 }) {
                    Main.GameMode = mode;
                    int previousLife = 0, singleDamage = 0, singleIncomingDamage = 0, previousReferenceHits = 0;
                    foreach (int players in new[] { 1, 2, 4 }) {
                        var npc = new NPC();
                        npc.SetDefaults(Mod.Find<ModNPC>(name).Type, new NPCSpawnParams {
                            playerCountForMultiplayerDifficultyOverride = players });
                        check(npc.ModNPC?.Name == name && npc.boss && npc.lifeMax > 0 && npc.damage > 0,
                            "native scaling creates registered boss with positive final combat values");
                        check(npc.damage == BossStatRules.Get(name).Damage * (mode + 1),
                            "native contact damage receives exactly one normal expert or master difficulty multiplier");
                        if (players == 1) {
                            singleDamage = npc.damage;
                            check(npc.lifeMax > previousModeLife, "native boss single-player life increases across difficulty modes");
                            previousModeLife = npc.lifeMax;
                        } else {
                            check(mode == 0 ? npc.lifeMax == previousLife : npc.lifeMax > previousLife,
                                "native normal life stays fixed and expert/master life grows with player count");
                            check(npc.damage == singleDamage, "native multiplayer life scaling does not also multiply contact damage");
                        }
                        if (mode == 0) {
                            var basis = BossStatRules.Get(name);
                            check(npc.lifeMax == basis.Life && npc.damage == basis.Damage,
                                "native normal defaults match the centralized boss baseline");
                        }
                        int incomingDamage = npc.CalculateHitInfo(referenceDamage, hitDirection: 1).Damage;
                        int referenceHits = 1 + (npc.lifeMax - 1) / incomingDamage;
                        if (players == 1)
                            singleIncomingDamage = incomingDamage;
                        check(incomingDamage > 0 && incomingDamage <= referenceDamage && incomingDamage == singleIncomingDamage
                            && (players == 1 || (mode == 0 ? referenceHits == previousReferenceHits : referenceHits > previousReferenceHits)),
                            $"native {name} scales the reference hit count without changing incoming damage at difficulty {mode} with {players} players");
                        rows.Add(new { boss = name, mode, players, life = npc.lifeMax, damage = npc.damage, defense = npc.defense,
                            incomingDamage, referenceHits });
                        previousLife = npc.lifeMax;
                        previousReferenceHits = referenceHits;
                    }
                }
            }
        } finally { (Main.GameMode, Main.getGoodWorld, Main.zenithWorld) = loadedWorld; }
        check((Main.GameMode, Main.getGoodWorld, Main.zenithWorld) == loadedWorld && rows.Count == 108,
            "native scaling audit restores difficulty and seed flags after all 108 standard cases");
        if (loadedWorld.getGoodWorld || loadedWorld.zenithWorld)
        {
            foreach (string name in bosses)
            {
                int previousLife = 0, singleDamage = 0;
                foreach (int players in new[] { 1, 2, 4 })
                {
                    var npc = new NPC();
                    npc.SetDefaults(Mod.Find<ModNPC>(name).Type, new NPCSpawnParams {
                        playerCountForMultiplayerDifficultyOverride = players });
                    if (players == 1)
                        singleDamage = npc.damage;
                    check(npc.ModNPC?.Name == name && npc.boss && npc.damage > 0 && npc.damage == singleDamage
                        && npc.lifeMax > previousLife,
                        $"native special-seed {name} increases life without stacking contact damage for {players} players");
                    specialSeedRows.Add(new { boss = name, mode = Main.GameMode, players, life = npc.lifeMax,
                        damage = npc.damage, defense = npc.defense, goodWorld = Main.getGoodWorld, zenithWorld = Main.zenithWorld });
                    previousLife = npc.lifeMax;
                }
            }
        }
        string directory = Path.Combine(Main.SavePath, "XianXia");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "boss-scaling-audit.json"), JsonSerializer.Serialize(new {
            schema = 2, referenceDamage, rows, specialSeedRows,
            limitations = "Registered NPC.SetDefaults with native player-count override. Standard rows use CalculateHitInfo for a fixed noncritical hit, with no strikes applied. Reference hit counts are life divided by opening-state damage, rounded up. They omit combat AI, phase changes, uptime, and live players. Extra rows use the loaded special seed and difficulty."
        }, new JsonSerializerOptions { WriteIndented = true }));
        AuditBossFightTiming(check);
    }

    private static void AuditBossFightTiming(Action<bool, string> check)
    {
        int previousMode = Main.netMode;
        Player[] previousPlayers = Main.player.Take(3).ToArray();
        var boss = new NPC();
        boss.SetDefaults(ModContent.NPCType<Content.NPCs.Bosses.GardenWarden>());
        var timing = boss.GetGlobalNPC<BossFightTiming>();
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            timing.Begin(boss, 10);
            Main.netMode = NetmodeID.Server;
            check(timing.Complete(boss, 20) == null, "native boss timing ignores client-only spawns");
            int life = boss.lifeMax, damage = boss.damage;
            Main.player[0] = new Player { active = true, statLife = 100 };
            Main.player[1] = new Player { active = true, statLife = 100, ghost = true };
            Main.player[2] = new Player { active = true, statLife = 0, dead = true };
            timing.Begin(boss, uint.MaxValue - 29);
            Main.player[1].ghost = false;
            boss.playerInteraction[0] = boss.playerInteraction[2] = true;
            boss.damage = 0;
            var sample = timing.Complete(boss, 30);
            check(BossFightTiming.IsAuditRun(null, new[] { "tModLoader.dll", "-xianxia-loopback" })
                && BossFightTiming.IsAuditRun("1", new[] { "tModLoader.dll", "-server" })
                && !BossFightTiming.IsAuditRun("0", new[] { "tModLoader.dll", "-server", "collision-xianxia-loopback" }),
                "native boss timing classifies headless and loopback audits without matching argument substrings");
            check(sample is { Boss: "GardenWarden", ElapsedTicks: 60, CreditedParticipants: 2 }
                && sample.Value.SpawnLife == life && sample.Value.SpawnContactDamage == damage
                && sample.Value.Audit == (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SUMMONS") == "1"),
                "native timing retains spawn stats, counts credited slots and handles tick wraparound");
            check(sample is { ActivePlayersAtSpawn: 3, LivingPlayersAtSpawn: 1 },
                "native boss timing separates spectators and dead players from living players at spawn");
            check(sample.Value.CalamityVersion == (ModLoader.TryGetMod("CalamityMod", out Mod calamity)
                    ? calamity.Version.ToString() : null),
                "native boss timing records actual Calamity presence and version");
            check(timing.Complete(boss, 31) == null, "native timing reports each defeat at most once");
            timing.Begin(boss, 50);
            timing.SetDefaults(boss);
            check(timing.Complete(boss, 60) == null, "native timing discards an unfinished attempt when the NPC is reset");
        }
        finally
        {
            for (int slot = 0; slot < previousPlayers.Length; slot++)
                Main.player[slot] = previousPlayers[slot];
            Main.netMode = previousMode;
        }
    }

    private static void AuditHostileProjectileHealthLoss(Action<bool, string> check, Projectile projectile,
        Player victim, Vector2 hitPoint, int launchDamage, string attack, Vector2? missPoint = null)
    {
        var previousWorld = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.rand);
        var previousPlayer = (victim.statDefense, victim.endurance, victim.statLife, victim.Center,
            victim.velocity, victim.immune, victim.immuneTime, victim.statLifeMax2);
        var previousHitContext = (Main.netMode, Main.myPlayer, Main.combatText, projectile.owner);
        int previousPenetration = projectile.penetrate;
        int[] previousCooldowns = (int[])victim.hurtCooldowns.Clone();
        int[] previousBuffTypes = (int[])victim.buffType.Clone(), previousBuffTimes = (int[])victim.buffTime.Clone();
        try
        {
            Main.getGoodWorld = Main.zenithWorld = false;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = projectile.owner = victim.whoAmI;
            // Sample the same launch in all three modes without consuming a one-hit projectile.
            projectile.penetrate = -1;
            // Occupy the combat text slots so the headless engine does not need client fonts.
            Main.combatText = new CombatText[100];
            for (int slot = 0; slot < Main.combatText.Length; slot++)
                Main.combatText[slot] = new CombatText { active = true };
            victim.statLifeMax2 = 10000;
            victim.statDefense = Player.DefenseStat.Default;
            victim.endurance = 0f;
            int[] losses = new int[3];
            for (int difficulty = 0; difficulty < losses.Length; difficulty++)
            {
                Main.GameMode = difficulty;
                Main.rand = new Terraria.Utilities.UnifiedRandom(1769);
                victim.statLife = victim.statLifeMax2;
                victim.Center = hitPoint;
                victim.velocity = Vector2.Zero;
                victim.immune = false;
                victim.immuneTime = 0;
                Array.Clear(victim.hurtCooldowns);
                if (missPoint is Vector2 dodgePoint)
                {
                    victim.Center = dodgePoint;
                    projectile.Damage();
                    check(victim.statLife == victim.statLifeMax2,
                        $"native {attack} misses a player adjacent to the hitbox in difficulty {difficulty}");
                    victim.Center = hitPoint;
                }
                projectile.Damage();
                losses[difficulty] = victim.statLifeMax2 - victim.statLife;
            }
            check(losses[0] > 0 && Math.Abs(losses[1] - 2 * losses[0]) <= 3
                && Math.Abs(losses[2] - 3 * losses[0]) <= 4 && projectile.damage == launchDamage,
                $"native {attack} scales actual health loss once: {string.Join("/", losses)}");
        }
        finally
        {
            (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.rand) = previousWorld;
            (victim.statDefense, victim.endurance, victim.statLife, victim.Center,
                victim.velocity, victim.immune, victim.immuneTime, victim.statLifeMax2) = previousPlayer;
            (Main.netMode, Main.myPlayer, Main.combatText, projectile.owner) = previousHitContext;
            projectile.penetrate = previousPenetration;
            previousCooldowns.CopyTo(victim.hurtCooldowns, 0);
            previousBuffTypes.CopyTo(victim.buffType, 0);
            previousBuffTimes.CopyTo(victim.buffTime, 0);
        }
    }

    private static void AuditCloudlingStrikeReplica(Action<bool, string> check, Projectile cancelledStrike,
        byte[] activePacket, NPC boss, NPC cloudling)
    {
        using var cancelledPacket = new MemoryStream();
        cancelledStrike.ModProjectile.SendExtraAI(new BinaryWriter(cancelledPacket));
        var original = (Main.netMode, Main.myPlayer, boss.active, boss.target);
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            boss.active = true;
            var replica = new Projectile();
            replica.SetDefaults(cancelledStrike.type);
            replica.Center = cancelledStrike.Center;
            replica.velocity = Vector2.UnitY * 11f;
            using var active = new MemoryStream(activePacket);
            using var activeReader = new BinaryReader(active);
            void ReceiveActive()
            {
                active.Position = 0;
                replica.ModProjectile.ReceiveExtraAI(activeReader);
            }
            ReceiveActive();
            check(replica.ModProjectile.CanDamage() == true, "native cloudling replica starts with a valid boss source");

            boss.target = Main.maxPlayers;
            check(cloudling.active && replica.ModProjectile.CanDamage() == false,
                "native cloudling replica rejects an attack when the boss loses its target");
            boss.target = original.target;
            boss.active = false;
            ReceiveActive();
            replica.ModProjectile.AI();
            check(replica.ModProjectile.CanDamage() == false && replica.velocity == Vector2.Zero
                && replica.timeLeft == TribulationLightningProjectile.Lifetime,
                "native cloudling replica stops on source loss despite an active replay and does not retire itself");

            cancelledPacket.Position = 0;
            using var retirement = new BinaryReader(cancelledPacket);
            replica.ModProjectile.ReceiveExtraAI(retirement);
            boss.active = true;
            ReceiveActive();
            check(replica.ModProjectile.CanDamage() == false
                && replica.timeLeft == TribulationLightningProjectile.CancellationFade,
                "native cloudling replica retains server cancellation after active replay and source restoration");
        }
        finally { (Main.netMode, Main.myPlayer, boss.active, boss.target) = original; }
    }

    private static Projectile AuditSummonedSoulShot(Action<bool, string> check, NPC parent, ArchivedImmortalSoul soul,
        Player target, List<Projectile> ownedProjectiles)
    {
        var original = (soul.NPC.Center, target.Center);
        var existing = Main.projectile.Where(p => p.active).ToHashSet();
        Projectile[] NewBolts() => Main.projectile.Where(p => p.active && !existing.Contains(p)
            && p.ModProjectile is BossSpiritBoltProjectile).ToArray();
        try
        {
            soul.NPC.Center = parent.Center;
            target.Center = soul.NPC.Center + Vector2.UnitX * 200f;
            for (int frame = 0; frame < 70; frame++) soul.PostAI();
            using var snapshot = new MemoryStream();
            soul.SendExtraAI(new BinaryWriter(snapshot));
            snapshot.Position = 13;
            using var reader = new BinaryReader(snapshot);
            check(reader.ReadByte() == 25 && reader.ReadSingle() > 0f,
                "native summoned soul publishes a rightward 25-frame warning");
            target.Center = soul.NPC.Center - Vector2.UnitX * 200f;
            for (int frame = 70; frame < 94; frame++) soul.PostAI();
            check(NewBolts().Length == 0, "native summoned soul waits through the full warning");
            soul.PostAI();
            Projectile[] bolts = NewBolts();
            ownedProjectiles.AddRange(bolts);
            check(bolts.Length == 1 && bolts[0].velocity.X > 6.9f && bolts[0].damage == 50,
                "native summoned soul fires in the warned direction on frame 95 after the target crosses");
            return bolts[0];
        }
        finally { (soul.NPC.Center, target.Center) = original; }
    }

    private static void AuditSummonedPuppetWarning(Action<bool, string> check, NPC inspector, CelestialPuppet puppet,
        Player target, List<Projectile> ownedProjectiles)
    {
        NPC npc = puppet.NPC;
        var original = (npc.Center, npc.velocity, target.Center);
        var existing = Main.projectile.Where(p => p.active).ToHashSet();
        Projectile[] NewBolts() => Main.projectile.Where(p => p.active && !existing.Contains(p)
            && p.ModProjectile is BossSpiritBoltProjectile).ToArray();
        try
        {
            npc.Center = inspector.Center;
            npc.velocity = Vector2.Zero;
            target.Center = npc.Center + Vector2.UnitX * 200f;
            check(puppet.HasValidSummonTargetForShot, "summoned puppet warning fixture stays in range of its live inspector and target");
            for (int tick = 0; tick < 100; tick++) puppet.PostAI();
            int cooldown = -1;
            using var snapshot = new MemoryStream();
            puppet.SendExtraAI(new BinaryWriter(snapshot));
            snapshot.Position = 13;
            using var reader = new BinaryReader(snapshot);
            check(reader.ReadByte() == 30 && reader.ReadSingle() > 0f
                && !puppet.CanHitPlayer(target, ref cooldown), "summoned puppet syncs its opening warning and blocks contact");
            target.Center = npc.Center - Vector2.UnitX * 200f;
            for (int tick = 100; tick < 129; tick++) puppet.PostAI();
            check(npc.velocity == Vector2.Zero && !puppet.CanHitPlayer(target, ref cooldown),
                "summoned puppet cannot rush or deal contact damage on its last warning tick");
            puppet.PostAI();
            check(npc.velocity.X == 7f && puppet.CanHitPlayer(target, ref cooldown),
                "summoned puppet releases toward its original aim and restores contact");
            npc.velocity = Vector2.Zero;
            for (int tick = 0; tick < 100; tick++) puppet.PostAI();
            target.Center = npc.Center + Vector2.UnitX * 200f;
            for (int tick = 100; tick < 129; tick++) puppet.PostAI();
            check(NewBolts().Length == 0, "summoned puppet cannot fire early in its jump-shot warning");
            puppet.PostAI();
            Projectile[] bolts = NewBolts();
            ownedProjectiles.AddRange(bolts);
            check(bolts.Length == 1 && bolts[0].velocity.X < -6.9f && npc.velocity.Y == -8f,
                "summoned puppet jumps and fires along its original aim");
        }
        finally { (npc.Center, npc.velocity, target.Center) = original; }
    }

    private static void AuditSummonedShardDash(Action<bool, string> check, NPC furnace, NPC[] formation, Player target)
    {
        NPC shard = formation[0];
        var original = (target.Center, shard.velocity);
        Vector2[] centers = formation.Select(npc => npc.Center).ToArray();
        try
        {
            // Keep the test formation within its source range and away from the other spawned shards.
            Vector2 origin = furnace.Center + Vector2.UnitX * 400f;
            for (int i = 0; i < formation.Length; i++) formation[i].Center = origin + Vector2.UnitY * (i * 40f);
            shard.velocity = Vector2.Zero;
            target.Center = origin + Vector2.UnitX * 160f;
            for (int tick = 0; tick < 50; tick++) shard.ModNPC.PostAI();
            using var snapshot = new MemoryStream();
            shard.ModNPC.SendExtraAI(new BinaryWriter(snapshot));
            snapshot.Position = 13;
            using var reader = new BinaryReader(snapshot);
            int cooldown = -1;
            check(reader.ReadByte() == 25 && reader.ReadSingle() > 0f
                && !shard.ModNPC.CanHitPlayer(target, ref cooldown) && !shard.ModNPC.CanHitNPC(new NPC()),
                "summoned shard warns in the locked direction and suppresses contact");
            target.Center = origin - Vector2.UnitX * 160f;
            for (int tick = 50; tick < 74; tick++) shard.ModNPC.PostAI();
            check(shard.velocity == Vector2.Zero && !shard.ModNPC.CanHitPlayer(target, ref cooldown),
                "summoned shard remains harmless through the final warning tick");
            shard.ModNPC.PostAI();
            check(shard.velocity == Vector2.UnitX * 16.5f && shard.ModNPC.CanHitPlayer(target, ref cooldown),
                "summoned shard releases along its warning with the two-neighbor swarm bonus");
        }
        finally
        {
            (target.Center, shard.velocity) = original;
            for (int i = 0; i < formation.Length; i++) formation[i].Center = centers[i];
        }
    }

    private static void AuditEnemyRangedDamage(Action<bool, string> check, NPC enemy, Player target,
        List<Projectile> ownedProjectiles, string name, int contactDamage, int launchDamage, int windup, int shotCount)
    {
        var original = (enemy.Center, enemy.damage, target.velocity, Main.rand);
        var corridor = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        try
        {
            enemy.damage = contactDamage * 3;
            enemy.Center = target.Center - new Vector2(208f, 0f);
            target.velocity = Vector2.Zero;
            int seed = enemy.ModNPC is TalismanBat
                ? Enumerable.Range(0, 100).First(candidate => new Terraria.Utilities.UnifiedRandom(candidate).NextFloat() < 0.15f)
                : 1785;
            Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
            int tileX = (int)target.Center.X / 16;
            int tileY = (int)target.Center.Y / 16;
            int topRow = Math.Max(0, tileY - (enemy.ModNPC is TribulationCloudling ? 38 : 13));
            for (int x = tileX - 17; x <= tileX + 10; x++)
            for (int y = topRow; y <= tileY + 4; y++)
            {
                Tile tile = Main.tile[x, y];
                corridor.Add((x, y, AuditTileSnapshot.Capture(tile)));
                tile.ClearEverything();
            }
            var existing = Main.projectile.Where(projectile => projectile.active).ToHashSet();
            for (int frame = 0; frame < windup; frame++)
                enemy.ModNPC.PostAI();
            Projectile[] shots = Main.projectile.Where(projectile => projectile.active && !existing.Contains(projectile)).ToArray();
            ownedProjectiles.AddRange(shots);
            check(shots.Length == shotCount && shots.All(shot => shot.damage == launchDamage)
                && enemy.damage == contactDamage * 3, $"native {name} launches {shotCount} baseline shots without changing contact damage");
            // For the archive echo's fan, track the central shot aimed directly at the target.
            Projectile sample = shots.OrderByDescending(shot => Vector2.Dot(shot.velocity, target.Center - shot.Center)).First();
            if (sample.ModProjectile is TribulationWarningLineProjectile)
            {
                for (int frame = 0; frame < TribulationWarningLineProjectile.Lifetime; frame++)
                    sample.Update(sample.whoAmI);
                var strike = Main.projectile.Single(projectile => projectile.active && !existing.Contains(projectile)
                    && projectile.ModProjectile is TribulationLightningProjectile);
                ownedProjectiles.Add(strike);
                sample = strike;
            }
            Rectangle targetHitbox = target.Hitbox;
            Vector2 launchPoint = sample.Center;
            Vector2 launchVelocity = sample.velocity;
            int flightTicks = AdvanceEnemyShot(sample, targetHitbox);
            check(sample.active && flightTicks > 0 && sample.Hitbox.Intersects(targetHitbox),
                $"native {name} reaches the stationary target after {flightTicks} flight ticks");
            AuditHostileProjectileHealthLoss(check, sample, target, target.Center, launchDamage, name);
            int replaySlot = Projectile.NewProjectile(enemy.GetSource_FromAI(), launchPoint, launchVelocity,
                sample.type, sample.damage, sample.knockBack, sample.owner);
            check(replaySlot >= 0 && replaySlot < Main.maxProjectiles, $"native {name} can replay the launch for terrain collision");
            Projectile replay = Main.projectile[replaySlot];
            ownedProjectiles.Add(replay);
            bool falls = replay.ModProjectile is TribulationLightningProjectile;
            Vector2 midpoint = (launchPoint + target.Center) * 0.5f;
            int barrierX = (int)midpoint.X / 16;
            int barrierY = (int)midpoint.Y / 16;
            for (int offset = -3; offset <= 3; offset++)
            {
                Tile stone = Main.tile[barrierX + (falls ? offset : 0), barrierY + (falls ? 0 : offset)];
                stone.TileType = TileID.Stone;
                stone.HasTile = true;
            }
            int blockedTicks = AdvanceEnemyShot(replay, targetHitbox);
            int projectileEdge = falls ? replay.Hitbox.Bottom : replay.Hitbox.Right;
            int barrierEdge = (falls ? barrierY : barrierX) * 16;
            check(!replay.active && !replay.Hitbox.Intersects(targetHitbox) && blockedTicks > 0 && blockedTicks < flightTicks
                && Math.Abs(projectileEdge - barrierEdge) <= 20,
                $"native terrain blocks {name} after {blockedTicks} ticks versus {flightTicks} in open air");
            foreach (Projectile shot in shots)
                shot.active = false;
            sample.active = false;
        }
        finally
        {
            (enemy.Center, enemy.damage, target.velocity, Main.rand) = original;
            foreach (var (x, y, tile) in corridor)
                tile.Restore(Main.tile[x, y]);
        }
    }

    private static int AdvanceEnemyShot(Projectile shot, Rectangle targetHitbox)
    {
        int ticks = 0;
        while (shot.active && !shot.Hitbox.Intersects(targetHitbox) && ticks < 90)
        {
            shot.Update(shot.whoAmI);
            ticks++;
        }
        return ticks;
    }

    private static void AuditJiaoFlankWorldEdges(Action<bool, string> check, ThunderMarshJiao jiao,
        Player target, Action tickJiao)
    {
        const int warningFitsAt = 208, arrayFitsAt = 320;
        int right = Main.maxTilesX * 16;
        int bottom = Main.maxTilesY * 16;
        Vector2 targetCenter = target.Center;
        Vector2 bossCenter = jiao.NPC.Center;
        Projectile[] SpawnFlanks(Vector2 center)
        {
            target.Center = center;
            jiao.NPC.Center = center - new Vector2(0f, 96f);
            jiao.NPC.ai[1] = 149f;
            var existing = Main.projectile.Where(projectile => projectile.active).ToHashSet();
            tickJiao();
            return Main.projectile.Where(projectile => projectile.active && !existing.Contains(projectile)).ToArray();
        }
        try
        {
            foreach (int direction in new[] { -1, 1 })
            foreach (int distance in new[] { 192, warningFitsAt - 1, warningFitsAt, 304, arrayFitsAt - 1, arrayFitsAt })
            {
                float center = direction < 0 ? distance : right - distance;
                Projectile[] zones = SpawnFlanks(new Vector2(center, targetCenter.Y));
                var warnings = zones.Where(zone => zone.ModProjectile is TribulationWarningLineProjectile).ToArray();
                var arrays = zones.Where(zone => zone.ModProjectile is BossArrayFieldProjectile).ToArray();
                check(warnings.Length == (distance >= warningFitsAt ? 2 : 1)
                    && arrays.Length == (distance >= arrayFitsAt ? 2 : 1) && zones.Length == warnings.Length + arrays.Length,
                    $"native jiao spawns only usable flank zones {distance} pixels from edge {direction}");
                check(zones.All(zone => zone.Hitbox.Left >= 16 && zone.Hitbox.Right <= right - 16 && zone.Center.Y == target.Center.Y)
                    && warnings.Any(zone => zone.Center.X == center - direction * 160f)
                    && arrays.Any(zone => zone.Center.X == center - direction * 256f),
                    "native jiao keeps registered hitboxes inside the map and preserves inward flank spacing");
                foreach (Projectile zone in zones)
                {
                    int previousLifetime = zone.timeLeft;
                    zone.Update(zone.whoAmI);
                    check(zone.active && zone.timeLeft == previousLifetime - 1 && zone.ModProjectile.CanDamage() == false,
                        "native horizontal flank starts its harmless warning inside the world");
                    zone.active = false;
                }
            }
            foreach (bool bottomEdge in new[] { false, true })
            foreach (var (distance, warningCount, arrayCount) in new[] { (8, 0, 0), (23, 0, 0), (24, 2, 0),
                (48, 2, 0), (63, 2, 0), (64, 2, 2) })
            {
                float centerY = bottomEdge ? bottom - distance : distance;
                Projectile[] zones = SpawnFlanks(new Vector2(right / 2f, centerY));
                check(zones.Length == warningCount + arrayCount
                    && zones.Count(zone => zone.ModProjectile is TribulationWarningLineProjectile) == warningCount
                    && zones.Count(zone => zone.ModProjectile is BossArrayFieldProjectile) == arrayCount,
                    $"native jiao spawns only usable flanks {distance} pixels from the {(bottomEdge ? "bottom" : "top")}");
                check(zones.All(zone => zone.Hitbox.Top >= 16 && zone.Hitbox.Bottom <= bottom - 16 && zone.Center.Y == centerY),
                    "native jiao preserves flank height with the actual hitbox inside the map");
                foreach (Projectile zone in zones)
                {
                    int previousLifetime = zone.timeLeft;
                    zone.Update(zone.whoAmI);
                    check(zone.active && zone.timeLeft == previousLifetime - 1 && zone.ModProjectile.CanDamage() == false,
                        "native vertical flank starts its harmless warning inside the world");
                    zone.active = false;
                }
            }
        }
        finally
        {
            target.Center = targetCenter;
            jiao.NPC.Center = bossCenter;
        }
    }

    private static void AuditJiaoLightningFlight(Action<bool, string> check, Projectile lightning,
        Player victim, Vector2 strikePoint, bool obstructed)
    {
        const int dropHeight = 540;
        float startY = Math.Max(48f, strikePoint.Y - dropHeight);
        check(lightning.Center == new Vector2(strikePoint.X, startY) && startY < strikePoint.Y,
            $"native jiao strike starts inside the map with a {strikePoint.Y - startY}-pixel drop");
        int tileX = (int)strikePoint.X / 16;
        int firstRow = ((int)lightning.Center.Y - 48) / 16;
        int lastRow = ((int)strikePoint.Y + 48) / 16;
        int barrierRow = ((int)strikePoint.Y - 160) / 16;
        var corridor = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        try
        {
            for (int x = tileX - 2; x <= tileX + 2; x++)
                for (int y = firstRow; y <= lastRow; y++)
                {
                    Tile tile = Main.tile[x, y];
                    corridor.Add((x, y, AuditTileSnapshot.Capture(tile)));
                    tile.ClearEverything();
                    if (obstructed && y == barrierRow)
                    {
                        tile.TileType = TileID.Stone;
                        tile.HasTile = true;
                    }
                }

            var hitbox = new Rectangle((int)strikePoint.X - victim.width / 2,
                (int)strikePoint.Y - victim.height / 2, victim.width, victim.height);
            int flightTicks = 0;
            while (lightning.active && !lightning.Hitbox.Intersects(hitbox) && flightTicks < 60)
            {
                float previousY = lightning.Center.Y;
                lightning.Update(lightning.whoAmI);
                flightTicks++;
                check(lightning.Center.X == strikePoint.X && (!lightning.active || lightning.Center.Y > previousY),
                    "native jiao strike travels downward along the warned column");
            }
            if (obstructed)
            {
                check(!lightning.active && !lightning.Hitbox.Intersects(hitbox) && flightTicks < 60
                    && Math.Abs(lightning.Hitbox.Bottom - barrierRow * 16) <= 20,
                    $"native solid terrain stops the jiao strike after {flightTicks} flight ticks before it can reach the player");
                return;
            }
            check(lightning.active && lightning.Hitbox.Intersects(hitbox) && flightTicks > 0,
                $"native jiao strike reaches the warned hitbox after {flightTicks} flight ticks");
            // Place the player's left edge at the strike's exclusive right edge.
            Vector2 dodgePoint = new(lightning.Hitbox.Right + victim.width / 2f, strikePoint.Y);
            AuditHostileProjectileHealthLoss(check, lightning, victim, strikePoint, 19, "jiao lightning", dodgePoint);
        }
        finally
        {
            foreach (var (x, y, tile) in corridor)
                tile.Restore(Main.tile[x, y]);
        }
    }
}
