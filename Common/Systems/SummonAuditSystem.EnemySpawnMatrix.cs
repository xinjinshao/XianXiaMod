using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEnemySpawnMatrix(Action<bool, string> check)
    {
        var biomes = new[] {
            (nameof(ShallowSpiritVeinsBiome), ModContent.TileType<SpiritVeinConstructedTile>(), ShallowSpiritVeinsBiome.RequiredTiles),
            (nameof(GreenwoodHerbGardenBiome), ModContent.TileType<GreenwoodConstructedTile>(), GreenwoodHerbGardenBiome.RequiredTiles),
            (nameof(SunkenFurnaceVeinBiome), ModContent.TileType<FurnaceConstructedTile>(), SunkenFurnaceVeinBiome.RequiredTiles),
            (nameof(ThunderMarshCloudsBiome), ModContent.TileType<ThunderConstructedTile>(), ThunderMarshCloudsBiome.RequiredTiles),
            (nameof(StarAbyssRiftBiome), ModContent.TileType<StarAbyssConstructedTile>(), StarAbyssRiftBiome.RequiredTiles),
            (nameof(TenThousandSectsRuinsBiome), ModContent.TileType<SectRuinConstructedTile>(), TenThousandSectsRuinsBiome.RequiredTiles),
            (nameof(FallenHeavenPalaceBiome), ModContent.TileType<FallenHeavenConstructedTile>(), FallenHeavenPalaceBiome.RequiredTiles),
            (nameof(MoonboneAbyssBiome), ModContent.TileType<MoonboneConstructedTile>(), MoonboneAbyssBiome.RequiredTiles),
        };
        var mod = ModLoader.GetMod("XianXia");
        var enemies = mod.GetContent<ModNPC>().Where(enemy => EnemySpawnRules.RequiredTier(enemy.Name) >= 0).ToArray();
        check(enemies.Length == 17, "native spawn matrix covers all seventeen ordinary enemies");
        int x = Main.maxTilesX / 2 - 10, y = 20;
        int secondX = x + Main.buffScanAreaWidth * 2;
        var cells = new[] { x, secondX }.Select(origin =>
            Enumerable.Range(0, biomes.Max(biome => biome.Item3)).Select(index => {
                int tileX = origin + index % 20, tileY = y + index / 20;
                Tile tile = Main.tile[tileX, tileY];
                return (X: tileX, Y: tileY, tile.HasTile, tile.TileType);
            }).ToArray()).ToArray();
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var previousPlayers = (Main.player[0], Main.player[1]);
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var spawns = new NPCSpawnInfo[2];
            for (int slot = 0; slot < spawns.Length; slot++)
            {
                var actor = new Player { whoAmI = slot, active = true };
                actor.Center = new Vector2((cells[slot][0].X + 10) * 16, (y + 5) * 16);
                Main.player[slot] = actor;
                spawns[slot] = new NPCSpawnInfo { Player = actor };
            }

            for (int pair = 0; pair < biomes.Length; pair++)
            {
                for (int slot = 0; slot < spawns.Length; slot++)
                {
                    var (_, tileType, threshold) = biomes[(pair + slot) % biomes.Length];
                    var patch = cells[slot];
                    for (int index = 0; index < patch.Length; index++)
                    {
                        Tile tile = Main.tile[patch[index].X, patch[index].Y];
                        tile.HasTile = index < threshold;
                        tile.TileType = (ushort)tileType;
                    }
                    Player actor = spawns[slot].Player;
                    actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                    LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                }

                for (int flags = 0; flags < 16; flags++)
                {
                    Main.hardMode = (flags & 1) != 0;
                    NPC.downedPlantBoss = (flags & 2) != 0;
                    NPC.downedGolemBoss = (flags & 4) != 0;
                    NPC.downedMoonlord = (flags & 8) != 0;
                    foreach (var enemy in enemies)
                    {
                        int gateMask = (1 << EnemySpawnRules.RequiredTier(enemy.Name)) - 1;
                        for (int slot = 0; slot < spawns.Length; slot++)
                        {
                            string name = biomes[(pair + slot) % biomes.Length].Item1;
                            bool expected = EnemySpawnRules.BiomeName(enemy.Name) == name && (flags & gateMask) == gateMask;
                            float weight = enemy.SpawnChance(spawns[slot]);
                            check(expected ? float.IsFinite(weight) && weight > 0f : weight == 0f,
                                $"native ordinary spawn weight for player {slot}: {name}/{enemy.Name}/{flags}");
                        }
                    }
                }
            }
        }
        finally
        {
            foreach (var cell in cells.SelectMany(patch => patch))
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.HasTile = cell.HasTile;
                tile.TileType = cell.TileType;
            }
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            (Main.player[0], Main.player[1]) = previousPlayers;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
    private static void AuditOrdinaryGroundEnemyCollision(Action<bool, string> check)
    {
        int[] types = {
            ModContent.NPCType<FurnaceAshGolem>(),
            ModContent.NPCType<CelestialPuppet>(),
            ModContent.NPCType<HeavenTabletGuard>(),
            ModContent.NPCType<MoonboneCultivator>(),
            ModContent.NPCType<ObsessedSwordCultivator>(),
            ModContent.NPCType<StarAbyssLarva>(),
            ModContent.NPCType<StarEclipsedCultivator>(),
        };
        const int width = 48, height = 20, wallColumn = width / 2;
        int x = Main.maxTilesX / 2 - wallColumn, y = 20;
        var original = new AuditTileSnapshot[width, height];
        int npcSlot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, candidate => candidate is { active: false });
        check(npcSlot >= 0, "native terrain pursuit fixture has a free NPC slot");
        NPC previousNpc = Main.npc[npcSlot];
        var previousProjectiles = Main.projectile.Where(projectile => projectile.active).ToHashSet();
        Player[] previousPlayers = Main.player;
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        bool previousDay = Main.dayTime;
        for (int col = 0; col < width; col++)
        for (int row = 0; row < height; row++)
            original[col, row] = AuditTileSnapshot.Capture(Main.tile[x + col, y + row]);

        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.dayTime = false;
            Main.player = Enumerable.Range(0, previousPlayers.Length).Select(slot => new Player { whoAmI = slot }).ToArray();
            Player right = Main.player[0], left = Main.player[1];
            right.active = left.active = true;
            int floorY = (y + 4) * 16;
            float centerX = (x + wallColumn) * 16;
            right.Bottom = new Vector2(centerX + 320, floorY);
            left.Bottom = new Vector2(centerX - 320, floorY);

            for (int col = 0; col < width; col++)
            for (int row = 0; row < height; row++)
            {
                Tile tile = Main.tile[x + col, y + row];
                tile.ClearEverything();
                tile.TileType = TileID.Stone;
                tile.HasTile = row == 4 || (col == wallColumn && row >= height / 2);
            }

            foreach (int type in types)
            {
                var npc = new NPC();
                npc.SetDefaults(type);
                string name = npc.ModNPC.Name;
                check(npc.aiStyle == NPCAIStyleID.Fighter && npc.ModNPC.AIType == NPCID.Zombie
                    && !npc.noGravity && !npc.noTileCollide, $"native ground enemy uses fighter AI and terrain collision: {name}");

                int wallX = (x + wallColumn) * 16;
                foreach (int direction in new[] { -1, 1 })
                {
                    var velocity = new Vector2(direction * 8, 0);
                    float startX = direction > 0 ? wallX - npc.width - 2 : wallX + 18;
                    var blocked = new Vector2(startX, (y + height / 2 + 1) * 16);
                    var clear = new Vector2(startX, (y + 1) * 16);
                    var blockedVelocity = Collision.TileCollision(blocked, velocity, npc.width, npc.height);
                    var clearVelocity = Collision.TileCollision(clear, velocity, npc.width, npc.height);
                    check(Math.Abs(blockedVelocity.X) <= 2f && clearVelocity.X == velocity.X,
                        $"native tile collision blocks a solid wall and permits the open passage: {name}/{direction}");
                }

                npc.active = true;
                npc.target = Main.maxPlayers;
                npc.collideY = true;
                npc.Bottom = new Vector2(centerX, floorY - 1);
                npc.oldPosition = npc.position;
                right.dead = false;
                left.dead = true;
                AdvanceGroundEnemy(npc, 12);
                check(npc.target == right.whoAmI && npc.Center.X > centerX && npc.velocity.X > 0f,
                    $"native fighter advances toward the living player on the right: {name}; slot={npc.target}; direction={npc.direction}; position={npc.Center}; velocity={npc.velocity}");

                float turnX = npc.Center.X;
                right.dead = true;
                left.dead = false;
                AdvanceGroundEnemy(npc, 36);
                check(npc.target == left.whoAmI && npc.Center.X < turnX && npc.velocity.X < 0f,
                    $"native fighter reverses and advances toward the living player after target death: {name}; slot={npc.target}; direction={npc.direction}; position={npc.Center}; velocity={npc.velocity}");
                if (npc.ModNPC is StarEclipsedCultivator)
                {
                    // A nearby visible player should trigger this enemy's ranged retreat.
                    left.Bottom = new Vector2(centerX - 112, floorY);
                    npc.velocity = Vector2.Zero;
                    npc.Bottom = new Vector2(centerX, floorY - 1);
                    npc.oldPosition = npc.position;
                    AdvanceGroundEnemy(npc, 12);
                    check(npc.target == left.whoAmI && npc.Center.X > centerX && npc.velocity.X > 0f,
                        "native Star Eclipsed Cultivator retreats from a nearby visible target");

                    left.Center = npc.Center - new Vector2(721f, 0f);
                    npc.localAI[0] = 134f;
                    npc.localAI[1] = 181f;
                    int previousLife = npc.life;
                    npc.life = 1;
                    Vector2 previousVelocity = npc.velocity;
                    npc.ModNPC.PostAI();
                    check(npc.localAI[0] == 0f && npc.localAI[1] == 0f && npc.velocity == previousVelocity,
                        "native Star Eclipsed Cultivator cancels its shot and retreat outside engagement range");
                    npc.life = previousLife;
                    npc.whoAmI = npcSlot;
                    Main.npc[npcSlot] = npc;
                    int addedWall = (int)(npc.Center.X / 16) - 4;
                    foreach (var (sidestep, blocked) in new[] { (false, false), (true, false), (true, true) })
                    {
                        var beforeShot = Main.projectile.Where(shot => shot.active).ToHashSet();
                        left.Center = npc.Center - new Vector2(112f, 0f);
                        for (int frame = 0; frame < 105; frame++) npc.ModNPC.PostAI();
                        if (sidestep) left.Center = npc.Center - new Vector2(0f, 112f);
                        if (blocked)
                            for (int row = y; row < y + 4; row++) Main.tile[addedWall, row].ResetToType(TileID.Stone);
                        for (int frame = 0; frame < 30; frame++) npc.ModNPC.PostAI();
                        Projectile[] shots = Main.projectile.Where(shot => shot.active && !beforeShot.Contains(shot)).ToArray();
                        check(shots.Length == 1 && shots[0].velocity == new Vector2(-7.5f, 0f)
                            && shots[0].ModProjectile.CanDamage() == true,
                            $"native Star Eclipsed Cultivator fires a live bolt along the warned direction, sidestep={sidestep}, wall={blocked}");

                        Projectile bolt = shots[0];
                        if (blocked) left.Center = npc.Center - new Vector2(112f, 0f);
                        int disorder = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
                        var context = (Main.netMode, Main.myPlayer, Main.combatText);
                        const int fullLife = 500;
                        left.statLife = left.statLifeMax2 = fullLife;
                        left.immune = false;
                        left.immuneTime = 0;
                        Array.Clear(left.hurtCooldowns);
                        left.ClearBuff(disorder);
                        try
                        {
                            Main.netMode = NetmodeID.SinglePlayer;
                            Main.myPlayer = left.whoAmI;
                            Main.combatText = context.combatText.Select(_ => new CombatText { active = true }).ToArray();
                            bolt.owner = left.whoAmI;
                            for (int frame = 0; frame < 20 && bolt.active; frame++) bolt.Update(bolt.whoAmI);
                        }
                        finally { (Main.netMode, Main.myPlayer, Main.combatText) = context; }
                        bool hit = !sidestep && !blocked;
                        int buffIndex = left.FindBuffIndex(disorder);
                        check(hit ? left.statLife < fullLife && buffIndex >= 0 && left.buffTime[buffIndex] == 60
                            : left.statLife == fullLife && buffIndex < 0,
                            $"native Star Eclipsed Cultivator player hit state: sidestep={sidestep}, wall={blocked}, life={left.statLife}, debuff={(buffIndex >= 0 ? left.buffTime[buffIndex] : 0)}");
                        check(blocked ? !bolt.active && bolt.Center.X >= (addedWall + 1) * 16
                            : (hit || bolt.active) && bolt.Center.X < addedWall * 16,
                            $"native Star Eclipsed Cultivator bolt follows real player and tile collision, sidestep={sidestep}, wall={blocked}");
                        left.ClearBuff(disorder);
                        left.velocity = Vector2.Zero;
                        bolt.active = false;
                        if (blocked)
                            for (int row = y; row < y + 4; row++) Main.tile[addedWall, row].ClearTile();
                    }
                    AuditStarCultivatorWarningTransport(check, npc, left);
                    npc.active = false;
                    Main.npc[npcSlot] = previousNpc;
                    npc.velocity = previousVelocity;
                    left.Bottom = new Vector2(centerX - 320, floorY);
                }
            }

            // Raise one tile on the floor after the flat pursuit and wall controls.
            const int stepColumn = wallColumn + 2;
            Tile step = Main.tile[x + stepColumn, y + 3];
            step.HasTile = true;
            float stepRight = (x + stepColumn + 1) * 16;
            right.Bottom = new Vector2(centerX + 360, floorY);
            right.dead = false;
            left.dead = true;
            const int roofStart = stepColumn - 4, roofEnd = stepColumn + 5;
            var ceiling = new Rectangle((x + roofStart) * 16, y * 16, (roofEnd - roofStart) * 16, 16);
            var riser = new Rectangle((x + stepColumn) * 16, (y + 3) * 16, 16, 16);
            void SetRoof(bool present)
            {
                for (int col = roofStart; col < roofEnd; col++)
                {
                    Tile roof = Main.tile[x + col, y];
                    roof.HasTile = present;
                }
            }

            for (int scenario = 0; scenario < 3; scenario++)
            {
                bool lowCeiling = scenario > 0;
                bool removeOnContact = scenario == 2;
                SetRoof(lowCeiling);

                foreach (int type in types)
                {
                    var npc = new NPC();
                    npc.SetDefaults(type);
                    npc.whoAmI = npcSlot;
                    npc.active = true;
                    npc.target = Main.maxPlayers;
                    npc.Bottom = new Vector2(centerX, floorY);
                    npc.oldPosition = npc.position;
                    npc.collideY = true;
                    Main.npc[npcSlot] = npc;
                    bool overlapsObstacle = false;
                    for (int frame = 0; frame < 120 && npc.active && npc.position.X < stepRight; frame++)
                    {
                        npc.UpdateNPC(npcSlot);
                        overlapsObstacle |= lowCeiling && (npc.Hitbox.Intersects(ceiling) || npc.Hitbox.Intersects(riser));
                        if (removeOnContact && npc.collideX)
                            break;
                    }

                    bool expectedPosition = lowCeiling
                        ? npc.Hitbox.Right <= riser.Left && !overlapsObstacle
                        : npc.position.X >= stepRight;
                    check(npc.active && npc.target == right.whoAmI && expectedPosition,
                        $"native fighter respects step clearance: {npc.ModNPC.Name}; lowCeiling={lowCeiling}; position={npc.position}; velocity={npc.velocity}; target={npc.target}; overlap={overlapsObstacle}");

                    if (removeOnContact)
                    {
                        check(npc.collideX && npc.Hitbox.Right == riser.Left,
                            $"native fighter reaches the blocked step before the roof is removed: {npc.ModNPC.Name}; position={npc.position}");
                        SetRoof(false);
                        for (int frame = 0; frame < 120 && npc.active && npc.position.X < stepRight; frame++)
                            npc.UpdateNPC(npcSlot);
                        check(npc.active && npc.target == right.whoAmI && npc.position.X >= stepRight,
                            $"native fighter resumes pursuit after the ceiling is removed: {npc.ModNPC.Name}; position={npc.position}; velocity={npc.velocity}; target={npc.target}");
                        SetRoof(true);
                    }
                }
            }

            AuditNativeWallPursuit(check, x, y, width, height, wallColumn, npcSlot, right);
        }
        finally
        {
            for (int col = 0; col < width; col++)
            for (int row = 0; row < height; row++)
                original[col, row].Restore(Main.tile[x + col, y + row]);
            foreach (Projectile projectile in Main.projectile.Where(projectile => projectile.active && !previousProjectiles.Contains(projectile)))
            {
                projectile.damage = 0;
                projectile.active = false;
            }
            Main.npc[npcSlot] = previousNpc;
            Main.player = previousPlayers;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.dayTime = previousDay;
        }
    }

    private static void AuditNativeWallPursuit(Action<bool, string> check, int x, int y, int width, int height,
        int wallColumn, int npcSlot, Player player)
    {
        const int floorRow = 15;
        for (int col = 0; col < width; col++)
            for (int row = 0; row < height; row++)
            {
                Tile tile = Main.tile[x + col, y + row];
                tile.ClearEverything();
                tile.TileType = TileID.Stone;
                tile.HasTile = row == floorRow;
            }
        int wallX = (x + wallColumn) * 16;
        int floorY = (y + floorRow) * 16;
        player.Bottom = new Vector2(wallX + 112, floorY);
        foreach (int type in new[] { ModContent.NPCType<FurnaceAshGolem>(), ModContent.NPCType<WanderingSpiritSlime>() })
        {
            SetWall(true);
            var npc = new NPC();
            npc.SetDefaults(type);
            npc.whoAmI = npcSlot;
            npc.active = true;
            npc.target = player.whoAmI;
            npc.Bottom = new Vector2(wallX - 72, floorY);
            npc.oldPosition = npc.position;
            npc.collideY = true;
            Main.npc[npcSlot] = npc;
            var wall = new Rectangle(wallX, y * 16, 16, floorRow * 16);
            bool reachedWall = false, crossedWall = false;
            for (int frame = 0; frame < 300 && npc.active && !reachedWall; frame++)
            {
                npc.UpdateNPC(npcSlot);
                reachedWall |= npc.collideX && npc.Hitbox.Right == wall.Left;
                crossedWall |= npc.Hitbox.Right > wall.Left || npc.Hitbox.Intersects(wall);
            }
            check(npc.active && npc.target == player.whoAmI && reachedWall && !crossedWall,
                $"native {npc.ModNPC.Name} pursues the player up to the tall wall without crossing it; position={npc.position}");
            SetWall(false);
            for (int frame = 0; frame < 300 && npc.active && npc.Center.X < wall.Right + 32; frame++)
                npc.UpdateNPC(npcSlot);
            check(npc.active && npc.target == player.whoAmI && npc.Center.X >= wall.Right + 32,
                $"native {npc.ModNPC.Name} resumes pursuit through the opened passage; position={npc.position}; target={npc.target}; active={npc.active}");
            npc.active = false;
        }

        void SetWall(bool present)
        {
            for (int row = 0; row < floorRow; row++)
            {
                Tile tile = Main.tile[x + wallColumn, y + row];
                tile.HasTile = present;
            }
        }
    }
    private static void AuditStarCultivatorWarningTransport(Action<bool, string> check, NPC authority, Player target)
    {
        int slot = authority.whoAmI;
        var context = (Main.myPlayer, Main.netMode, Main.projectile, Netplay.Connection);
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        var broadcasts = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        long previousIdentity = NpcEncounterIdentitySystem.ClientLastSeen[slot];
        var outputs = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
        try
        {
            for (int peer = 0; peer < 2; peer++)
            {
                Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = outputs[peer], State = 10, IsActive = true };
                NetMessage.buffer[peer].broadcast = true;
            }
            Main.projectile = context.projectile.Select(_ => new Projectile()).ToArray();
            target.Center = authority.Center - new Vector2(112f, 0f);
            for (int frame = 0; frame < 105; frame++) authority.ModNPC.PostAI();
            byte[][] warning = Capture(MessageID.SyncNPC, slot);

            target.Center = authority.Center - new Vector2(0f, 112f);
            for (int frame = 0; frame < 30; frame++) authority.ModNPC.PostAI();
            Projectile bolt = Main.projectile.Single(shot => shot.active);
            byte[][] shotPackets = Capture(MessageID.SyncProjectile, bolt.whoAmI);
            byte[][] clearedWarning = Capture(MessageID.SyncNPC, slot);
            check(warning[0].SequenceEqual(warning[1]) && shotPackets[0].SequenceEqual(shotPackets[1]),
                "native Star Eclipsed Cultivator sends the same authoritative aim and bolt to both peers");

            for (int peer = 0; peer < 2; peer++)
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = peer;
                Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
                Main.npc[slot] = new NPC { whoAmI = slot };
                NpcEncounterIdentitySystem.ClientLastSeen[slot] = 0;
                Main.projectile = context.projectile.Select(_ => new Projectile()).ToArray();

                Decode(warning[peer], MessageID.SyncNPC);
                NPC replica = Main.npc[slot];
                using (var state = ReadWarning(replica))
                    check(replica.active && replica.ModNPC is StarEclipsedCultivator && state.ReadByte() == 30
                        && new Vector2(state.ReadSingle(), state.ReadSingle()) == -Vector2.UnitX,
                        $"official NPC synchronization carries the locked warning direction for peer {peer}");

                Decode(shotPackets[peer], MessageID.SyncProjectile);
                Projectile received = Main.projectile.Single(shot => shot.active);
                check(received.type == bolt.type && received.velocity == new Vector2(-7.5f, 0f)
                    && received.ModProjectile.CanDamage() == true,
                    $"official projectile synchronization carries a live bolt on the warned trajectory for peer {peer}");
                Player previousPlayer = Main.player[peer];
                try
                {
                    var local = new Player { active = true, whoAmI = peer };
                    Main.player[peer] = local;
                    AuditDecodedProjectileDamage(check, received, local, expectDamage: false,
                        targetCenter: received.Center + new Vector2(0f, -112f), description: "Star Eclipsed Cultivator bolt");
                    AuditDecodedProjectileDamage(check, received, local, expectDamage: true,
                        description: "Star Eclipsed Cultivator bolt", debuffTicks: 60);
                }
                finally { Main.player[peer] = previousPlayer; }

                Decode(clearedWarning[peer], MessageID.SyncNPC);
                using var cleared = ReadWarning(Main.npc[slot]);
                check(cleared.ReadByte() == 0 && cleared.BaseStream.Position == cleared.BaseStream.Length,
                    $"official NPC synchronization clears the released warning for peer {peer}");
            }
        }
        finally
        {
            Main.npc[slot] = authority;
            (Main.myPlayer, Main.netMode, Main.projectile, Netplay.Connection) = context;
            clients.CopyTo(Netplay.Clients, 0);
            for (int peer = 0; peer < 2; peer++) NetMessage.buffer[peer].broadcast = broadcasts[peer];
            NpcEncounterIdentitySystem.ClientLastSeen[slot] = previousIdentity;
        }

        byte[][] Capture(int kind, int index)
        {
            for (int peer = 0; peer < 2; peer++)
            {
                outputs[peer].Sent.Clear();
                NetMessage.SendData(kind, peer, number: index);
            }
            return outputs.Select(output => output.Sent.Single(packet => packet[2] == kind)).ToArray();
        }

        static BinaryReader ReadWarning(NPC npc)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                npc.ModNPC.SendExtraAI(writer);
            stream.Position = 0;
            return new BinaryReader(stream);
        }

        void Decode(byte[] packet, int expectedKind)
        {
            byte[] payload = packet[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            check(kind == expectedKind, "official Star Eclipsed Cultivator receiver decodes the native synchronization packet");
        }
    }

    private static void AdvanceGroundEnemy(NPC npc, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            npc.AI();
            npc.oldPosition = npc.position;
            var horizontal = new Vector2(npc.velocity.X, 0);
            npc.position += Collision.TileCollision(npc.position, horizontal, npc.width, npc.height);
        }
    }

}
