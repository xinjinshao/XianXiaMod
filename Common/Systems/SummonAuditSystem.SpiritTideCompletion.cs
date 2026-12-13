using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.NetModules;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Net;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSpiritTideCompletion(Action<bool,string> check)
    {
        int slot = Enumerable.Range(0,Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC original = Main.npc[slot]; int mode=Main.netMode,local=Main.myPlayer; bool day=Main.dayTime, hard=Main.hardMode;
        int heldSlot=Enumerable.Range(0,Main.maxNPCs).First(i => i!=slot && !Main.npc[i].active); NPC heldOriginal=Main.npc[heldSlot];
        var previousShots = Main.projectile;
        Player originalPlayer=Main.player[0]; bool blood=Main.bloodMoon,pumpkin=Main.pumpkinMoon,snow=Main.snowMoon,slimeRain=Main.slimeRain; int invasion=Main.invasionType;
        bool armyOngoing = DD2Event.Ongoing;
        var bosses=Main.npc.Where(n => n.active && n.boss).ToArray();
        var random=Main.rand; var clients=(RemoteClient[])Netplay.Clients.Clone(); var existing=Main.item.Where(i => i.active).ToHashSet();
        bool[] oldBroadcast = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        var fields=typeof(SpiritTideSystem).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => !f.IsLiteral && !f.IsInitOnly).Select(f => (Field:f,Value:f.GetValue(null))).ToArray();
        var system=ModContent.GetInstance<SpiritTideSystem>();
        var instanceFields=typeof(SpiritTideSystem).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Select(f => (Field:f,Value:f.GetValue(system))).ToArray();
        int[] types={ModContent.NPCType<WanderingSpiritSlime>(),ModContent.NPCType<ShatteredJadeWorm>(),ModContent.NPCType<TalismanBat>()};
        NPC Spawn(int type,IEntitySource source,int y=100) {
            Main.npc[slot]=new NPC { whoAmI=slot };
            int actual=NPC.NewNPC(source,Main.maxTilesX * 8,y,type,Start:slot);
            if(actual!=slot) throw new InvalidOperationException($"Tide completion fixture requested NPC slot {slot} but generated {actual}");
            return Main.npc[slot];
        }
        int RewardCount(int type) => Main.item.Where(i => i.active && !existing.Contains(i) && i.type==type).Sum(i => i.stack);
        void CheckSyncedGuidance(string status)
        {
            using var payload = new MemoryStream();
            using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true))
                system.NetSend(writer);
            payload.Position = 0;
            int authority = Main.netMode;
            var previousCulture = Language.ActiveCulture;
            var activeItems = Main.item.Where(item => item.active).ToArray();
            try
            {
                Main.netMode = NetmodeID.MultiplayerClient;
                using var reader = new BinaryReader(payload);
                system.NetReceive(reader);
                check(payload.Length == 3 && payload.Position == payload.Length && !SpiritTideSystem.Active
                    && SpiritTideSystem.Wave == 0 && SpiritTideSystem.Kills == 0,
                    "native Spirit Tide reward snapshot keeps the three-byte inactive world update");
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    string expected = Language.GetTextValue("Mods.XianXia.SpiritTide." + status);
                    check(!expected.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                        && SpiritTideSystem.GetGuidance().StartsWith(expected + "\n", StringComparison.Ordinal),
                        "native synchronized Spirit Tide state produces the matching localized ledger status");
                    string bundle = string.Join(culture == GameCulture.CultureName.English ? ", " : "、", new[]
                    {
                        (ModContent.ItemType<SpiritTidePearl>(), 1), (ModContent.ItemType<LowGradeSpiritStone>(), 20),
                        (ModContent.ItemType<SpiritHerbSeeds>(), 5), (ModContent.ItemType<QiRecoveryPill>(), 2)
                    }.Select(reward => $"{Lang.GetItemNameValue(reward.Item1)} ×{reward.Item2}"));
                    check(SpiritTideSystem.GetGuidance().EndsWith(Language.GetTextValue("Mods.XianXia.SpiritTide.RewardGuide", bundle),
                        StringComparison.Ordinal), "native synchronized Spirit Tide ledger describes all four registered rewards in each language");
                    string hud = system.HudText();
                    check(status == "RewardPending"
                        ? hud == Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPendingHud") && !hud.StartsWith("Mods.XianXia.")
                        : hud == null, "native synchronized pending reward shows a localized HUD label and delivery clears it");
                }
                system.PostUpdateWorld();
                check(Main.item.Where(item => item.active).SequenceEqual(activeItems),
                    "native clients reading the queued or delivered state do not spawn rewards");
            }
            finally
            {
                Main.netMode = authority;
                LanguageManager.Instance.SetLanguage(previousCulture);
            }
        }
        try {
            Main.netMode=NetmodeID.Server; Main.myPlayer=Main.maxPlayers; Main.dayTime=false; Main.hardMode=true; Main.rand=new Terraria.Utilities.UnifiedRandom(313);
            Main.bloodMoon = Main.pumpkinMoon = Main.snowMoon = false;
            Main.slimeRain = false;
            DD2Event.Ongoing = false;
            Main.invasionType = 0;
            Main.player[0] = new Player { whoAmI = 0, active = true, statLife = 100 };
            foreach (var boss in bosses) boss.active = false;
            for(int i=0;i<Netplay.Clients.Length;i++) Netplay.Clients[i]=new RemoteClient { Id=i,Socket=new AuditOutputSocket(),State=0,IsActive=false };
            system.LoadWorldData(new TagCompound { ["spiritTideActive"]=true,["spiritTideWave"]=1,["spiritTideKills"]=0 });
            var surface = new Player { active = true, statLife = 100, ZoneOverworldHeight = true };
            var town = new Player { active = true, statLife = 100, ZoneOverworldHeight = true, townNPCs = 1 };
            var undergroundViewer = new Player { active = true, statLife = 100, ZoneOverworldHeight = false };
            (int Rate, int Cap) NativeSpawnPressure(Player player)
            {
                int rate = 600, cap = 5;
                NPCLoader.EditSpawnRate(player, ref rate, ref cap);
                return (rate, cap);
            }
            check(NativeSpawnPressure(town) == (600, 5) && NativeSpawnPressure(undergroundViewer) == (600, 5),
                "native registered Spirit Tide spawn-rate hook leaves a concurrent town or underground player unchanged");
            var tideEnemies = new SpiritTideEnemies();
            foreach (var site in new[] { new NPCSpawnInfo { Player = surface, PlayerSafe = true },
                new NPCSpawnInfo { Player = surface, Water = true }, new NPCSpawnInfo { Player = surface, Sky = true },
                new NPCSpawnInfo { Player = surface, SpawnTileY = (int)Main.worldSurface + 1 } })
            {
                var ordinary = new System.Collections.Generic.Dictionary<int, float> { [0] = 1, [NPCID.Zombie] = 0.25f };
                tideEnemies.EditSpawnPool(ordinary, site);
                check(ordinary.Count == 2 && ordinary[0] == 1 && ordinary[NPCID.Zombie] == 0.25f,
                    "native Spirit Tide spawn pool preserves ordinary candidates at a protected, underwater, aerial, or underground site");
            }
            int hawkType = ModContent.NPCType<ThunderPatternHawk>();
            NPC earlyHawk = Spawn(hawkType, new EntitySource_SpawnNPC());
            int hawkLife = earlyHawk.lifeMax;
            int hawkDamage = earlyHawk.damage;
            earlyHawk.GetGlobalNPC<SpiritTideEnemies>().OnKill(earlyHawk);
            earlyHawk.active = false;
            check(SpiritTideSystem.Kills == 0, "native first-wave hawk does not credit the tide");
            system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 3 });
            var finalPool = new System.Collections.Generic.Dictionary<int, float> { [0] = 1f };
            tideEnemies.EditSpawnPool(finalPool, new NPCSpawnInfo { Player = surface, SpawnTileY = (int)Main.worldSurface - 1 });
            check(finalPool.TryGetValue(hawkType, out float weight) && weight == 0.15f,
                "native final Spirit Tide wave offers Thunder Pattern Hawks at the intended weight");
            NPC finalHawk = Spawn(hawkType, new EntitySource_SpawnNPC());
            check(finalHawk.lifeMax == hawkLife * 4 && finalHawk.life == finalHawk.lifeMax
                && finalHawk.damage == (int)Math.Ceiling(hawkDamage * 1.75f) && finalHawk.netUpdate,
                "native final-wave hawk receives the existing tide combat enhancement");
            var finalHawkState = finalHawk.GetGlobalNPC<SpiritTideEnemies>();
            finalHawkState.OnKill(finalHawk);
            finalHawkState.OnKill(finalHawk);
            finalHawk.active = false;
            check(SpiritTideSystem.Kills == 1, "native final-wave hawk credits one kill");
            system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 1 });
            var previousCulture = Language.ActiveCulture;
            try
            {
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    string surfaceHint = Language.GetTextValue("Mods.XianXia.SpiritTide.MoveToSurface");
                    string townHint = Language.GetTextValue("Mods.XianXia.SpiritTide.LeaveTown");
                    check(!surfaceHint.StartsWith("Mods.", StringComparison.Ordinal) && !townHint.StartsWith("Mods.", StringComparison.Ordinal)
                        && SpiritTideSystem.GetGuidance(undergroundViewer).Contains(surfaceHint, StringComparison.Ordinal)
                        && SpiritTideSystem.GetGuidance(town).Contains(townHint, StringComparison.Ordinal)
                        && !SpiritTideSystem.GetGuidance(surface).Contains(surfaceHint, StringComparison.Ordinal)
                        && !SpiritTideSystem.GetGuidance(surface).Contains(townHint, StringComparison.Ordinal),
                        "native Spirit Tide ledger resolves location guidance for underground and town viewers in both languages");
                }
            }
            finally
            {
                LanguageManager.Instance.SetLanguage(previousCulture);
            }
            AuditSpiritTidePauseText(check);
            foreach(bool underground in new[]{false,true}) {
                NPC excluded=Spawn(types[0],underground ? new EntitySource_SpawnNPC() : new EntitySource_Misc("TideArtificialAudit"),underground ? (int)(Main.worldSurface * 16 + 100) : 100);
                excluded.GetGlobalNPC<SpiritTideEnemies>().OnKill(excluded); excluded.active=false;
                check(SpiritTideSystem.Kills==0,"native actual artificial and underground spawns do not advance tide progress");
            }
            Main.npc[heldSlot]=new NPC { whoAmI=heldSlot };
            int heldIndex=NPC.NewNPC(new EntitySource_SpawnNPC(),Main.maxTilesX * 8,100,types[0],Start:heldSlot);
            if(heldIndex!=heldSlot) throw new InvalidOperationException("Old-run tide fixture used unexpected slot");
            NPC held=Main.npc[heldSlot]; uint firstRun=SpiritTideSystem.RunId;
            for(int kill=1;kill<=54;kill++) {
                if (kill == 2)
                {
                    NPC existingTideEnemy = Spawn(types[0], new EntitySource_SpawnNPC());
                    Main.bloodMoon = true;
                    system.PostUpdateWorld();
                    check(NativeSpawnPressure(surface) == (600, 5),
                        "native registered Spirit Tide spawn-rate hook yields to an overlapping blood moon");
                    int hitSlot = 2;
                    var survivor = held.GetGlobalNPC<SpiritTideEnemies>();
                    check(!survivor.CanHitPlayer(held, surface, ref hitSlot) && survivor.PreAI(held) && held.active,
                        "native blood moon suppresses tide contact without retiring the enemy");
                    existingTideEnemy.GetGlobalNPC<SpiritTideEnemies>().OnKill(existingTideEnemy);
                    existingTideEnemy.active = false;
                    var baselineDuringPause = new NPC();
                    baselineDuringPause.SetDefaults(types[0]);
                    NPC pausedSpawn = Spawn(types[0], new EntitySource_SpawnNPC());
                    check(pausedSpawn.lifeMax == baselineDuringPause.lifeMax && pausedSpawn.damage == baselineDuringPause.damage
                        && pausedSpawn.defense == baselineDuringPause.defense,
                        "native natural spawn during a conflicting blood moon keeps its ordinary combat stats");
                    check(pausedSpawn.GetGlobalNPC<SpiritTideEnemies>().CanHitPlayer(pausedSpawn, surface, ref hitSlot),
                        "native ordinary enemy can still make contact during a tide pause");
                    pausedSpawn.GetGlobalNPC<SpiritTideEnemies>().OnKill(pausedSpawn);
                    pausedSpawn.active = false;
                    check(SpiritTideSystem.Active && SpiritTideSystem.Wave == 1 && SpiritTideSystem.Kills == 1
                        && SpiritTideSystem.RunId == firstRun && !SpiritTideSystem.CanProgress,
                        "native overlapping blood moon preserves the active run and its previous credited kill");
                    Main.slimeRain = true;
                    Main.bloodMoon = false;
                    system.PostUpdateWorld();
                    var rainPool = new System.Collections.Generic.Dictionary<int, float> { [0] = 1f, [NPCID.BlueSlime] = 0.5f };
                    tideEnemies.EditSpawnPool(rainPool, new NPCSpawnInfo { Player = surface, SpawnTileY = (int)Main.worldSurface - 1 });
                    NPC rainSpawn = Spawn(types[0], new EntitySource_SpawnNPC());
                    rainSpawn.GetGlobalNPC<SpiritTideEnemies>().OnKill(rainSpawn);
                    rainSpawn.active = false;
                    check(!SpiritTideSystem.CanProgress && NativeSpawnPressure(surface) == (600, 5)
                        && rainPool.Count == 2 && rainPool[NPCID.BlueSlime] == 0.5f
                        && rainSpawn.lifeMax == baselineDuringPause.lifeMax && SpiritTideSystem.Kills == 1,
                        "native Slime Rain keeps the tide paused and leaves natural spawning and kill progress alone");
                    DD2Event.Ongoing = true;
                    Main.slimeRain = false;
                    system.PostUpdateWorld();
                    var armyPool = new System.Collections.Generic.Dictionary<int, float> { [0] = 1f, [NPCID.BlueSlime] = 0.5f };
                    tideEnemies.EditSpawnPool(armyPool, new NPCSpawnInfo { Player = surface, SpawnTileY = (int)Main.worldSurface - 1 });
                    NPC armySpawn = Spawn(types[0], new EntitySource_SpawnNPC());
                    armySpawn.GetGlobalNPC<SpiritTideEnemies>().OnKill(armySpawn);
                    armySpawn.active = false;
                    check(DD2Event.Ongoing && !SpiritTideSystem.CanProgress && NativeSpawnPressure(surface) == (600, 5)
                        && armyPool.Count == 2 && armyPool[NPCID.BlueSlime] == 0.5f
                        && armySpawn.lifeMax == baselineDuringPause.lifeMax && SpiritTideSystem.Kills == 1,
                        "native Old One's Army keeps spawn rates, enemy stats, and tide progress paused after Slime Rain");
                    DD2Event.Ongoing = false;
                    system.PostUpdateWorld();
                    check(SpiritTideSystem.CanProgress && SpiritTideSystem.Kills == 1 && SpiritTideSystem.RunId == firstRun,
                        "native event resumes without resetting after the conflict clears");

                    system.PreUpdateNPCs();
                    try
                    {
                        check(survivor.CanAttack, "native tide starts NPC update with no blocking boss");
                        NPC spawnedBoss = Spawn(NPCID.EyeofCthulhu, new EntitySource_Misc("TideAttackScan"));
                        check(spawnedBoss.boss && !survivor.CanAttack && !SpiritTideSystem.CanProgress,
                            "native boss spawn invalidates a clear tide attack scan within the same update");
                        spawnedBoss.active = false;
                        check(survivor.CanAttack, "native tide attack scan refreshes after boss despawn");
                    }
                    finally { system.PostUpdateNPCs(); }
                    var summonedBoss = new NPC { whoAmI = slot };
                    summonedBoss.SetDefaults(NPCID.EyeofCthulhu);
                    summonedBoss.active = true;
                    Main.npc[slot] = summonedBoss;
                    check(!SpiritTideSystem.CanProgress && SpiritTideSystem.Kills == 1,
                        "native active boss pauses an already-running tide");
                    check(!survivor.CanHitPlayer(held, surface, ref hitSlot) && held.active && hitSlot == 2,
                        "native boss pause suppresses tide contact without changing cooldown slot");
                    summonedBoss.active = false;
                    check(survivor.CanHitPlayer(held, surface, ref hitSlot),
                        "native tide contact resumes immediately when the boss leaves");
                    check(SpiritTideSystem.CanProgress && SpiritTideSystem.RunId == firstRun,
                        "native defeated or despawned boss leaves the original tide free to resume");
                }
                int wave=SpiritTideSystem.Wave, before=SpiritTideSystem.Kills, target=SpiritTideSystem.RequiredKills;
                if (wave == 3 && before == 0)
                {
                    AuditTideAttackLoad(system, check);
                    NPC roamingBat = Spawn(types[2], new EntitySource_SpawnNPC(), 640);
                    AuditRoamingTideBat(check, roamingBat, Main.player[0]);
                    roamingBat.active = false;
                    foreach (var (attackerType, windup) in new[] {
                        (types[1], 120), (types[2], 120), (ModContent.NPCType<MiasmaFlowerMoth>(), 45),
                        (ModContent.NPCType<IronShardSpirit>(), 75), (ModContent.NPCType<ThunderPatternHawk>(), 140) })
                    {
                        NPC attacker = Spawn(attackerType, new EntitySource_SpawnNPC());
                        var savedPosition = Main.player[0].position;
                        bool worm = attacker.ModNPC is ShatteredJadeWorm;
                        float[] timer = worm ? attacker.ai : attacker.localAI;
                        void TickAttack()
                        {
                            if (worm) attacker.ModNPC.AI();
                            else attacker.ModNPC.PostAI();
                        }
                        attacker.target = 0;
                        Main.player[0].Center = attacker.Center;
                        Projectile bolt = null;
                        if (attacker.ModNPC is TalismanBat)
                        {
                            Main.projectile = previousShots.Select(_ => new Projectile()).ToArray();
                            Main.player[0].Center += Microsoft.Xna.Framework.Vector2.UnitX * 64;
                            int seed = Enumerable.Range(0, 100).First(i => new Terraria.Utilities.UnifiedRandom(i).NextFloat() < 0.15f);
                            var oldRandom = Main.rand;
                            try
                            {
                                Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                                for (int tick = 1; tick < windup; tick++) TickAttack();
                                check(timer[0] == 119 && !Main.projectile.Any(p => p.active),
                                    "native tide bat waits 119 frames before firing");
                                TickAttack();
                            }
                            finally { Main.rand = oldRandom; }
                            bolt = Main.projectile.Single(p => p.active);
                            check(bolt.ModProjectile is global::XianXia.Content.Projectiles.EnemySpiritBoltProjectile
                                && bolt.damage == 4 && bolt.velocity.X == 5 && bolt.ModProjectile.CanDamage() == true,
                                "native tide bat fires one valid bolt on frame 120 without wave scaling");
                            AuditHostileProjectileHealthLoss(check, bolt, Main.player[0], bolt.Center, bolt.damage, "active tide bat bolt");
                            AuditTideBoltReplica(check, bolt);
                        }
                        TickAttack();
                        check(timer[0] == 1f, $"native tide {attacker.ModNPC.Name} starts charging");
                        Main.bloodMoon = true;
                        try
                        {
                            if (bolt != null)
                            {
                                check(bolt.ModProjectile.CanDamage() == false, "native tide pause blocks bolt before AI");
                                AuditHarmlessProjectileCollision(check, bolt, Main.player[0], "tide bat bolt before AI");
                                bolt.netUpdate = false;
                                bolt.ModProjectile.AI();
                                check(bolt.netUpdate && bolt.timeLeft == 6 && bolt.velocity == Microsoft.Xna.Framework.Vector2.Zero,
                                    "native tide pause synchronizes harmless bolt retirement");
                            }
                            timer[0] = windup - 1;
                            TickAttack();
                            TickAttack();
                            check(timer[0] == 0f && attacker.active,
                                $"native tide {attacker.ModNPC.Name} cancels charge throughout pause");
                        }
                        finally { Main.bloodMoon = false; }
                        TickAttack();
                        check(timer[0] == 1f, $"native tide {attacker.ModNPC.Name} restarts charge after pause");
                        if (bolt != null)
                        {
                            AuditHarmlessProjectileCollision(check, bolt, Main.player[0], "tide bat bolt after resume");
                            for (int frame = 1; frame <= 6; frame++)
                            {
                                bolt.Update(bolt.whoAmI);
                                check(bolt.active == (frame < 6) && bolt.ModProjectile.CanDamage() == false,
                                    $"native tide bat bolt remains harmless through retirement frame {frame}");
                            }
                            Main.projectile = previousShots;
                        }
                        Main.player[0].position = savedPosition;
                        attacker.active = false;
                    }
                }
                if (before == 0)
                {
                    check(NativeSpawnPressure(surface) == (510 - 60 * wave, 5 + wave),
                        $"native registered Spirit Tide spawn-rate hook applies the wave {wave} interval and cap");
                    check(NativeSpawnPressure(town) == (600, 5) && NativeSpawnPressure(undergroundViewer) == (600, 5),
                        $"native Spirit Tide wave {wave} leaves concurrent town and underground players on ordinary spawn settings");
                    surface.dead = true;
                    check(NativeSpawnPressure(surface) == (600, 5),
                        $"native Spirit Tide wave {wave} stops accelerating spawns when the surface player dies");
                    surface.dead = false;
                    surface.statLife = 0;
                    check(NativeSpawnPressure(surface) == (600, 5),
                        $"native Spirit Tide wave {wave} excludes a player at zero life before the death flag");
                    surface.statLife = 100;
                    town.townNPCs = 0;
                    undergroundViewer.ZoneOverworldHeight = true;
                    check(NativeSpawnPressure(town) == (510 - 60 * wave, 5 + wave)
                        && NativeSpawnPressure(undergroundViewer) == (510 - 60 * wave, 5 + wave),
                        $"native Spirit Tide wave {wave} admits players as soon as they leave town or reach the surface");
                    town.townNPCs = 1;
                    undergroundViewer.ZoneOverworldHeight = false;
                    var expected = types.ToHashSet();
                    if (wave >= 2) expected.Add(ModContent.NPCType<IronShardSpirit>());
                    if (wave == 3)
                    {
                        expected.Add(ModContent.NPCType<MiasmaFlowerMoth>());
                        expected.Add(hawkType);
                    }
                    var spawnInfo = new NPCSpawnInfo
                    {
                        Player = surface,
                        SpawnTileX = Main.maxTilesX / 2,
                        SpawnTileY = (int)Main.worldSurface,
                        SpawnTileType = TileID.Dirt,
                        PlayerFloorX = Main.maxTilesX / 2,
                        PlayerFloorY = (int)Main.worldSurface - 5
                    };
                    var spawnRandom = Main.rand;
                    try
                    {
                        Main.rand = new Terraria.Utilities.UnifiedRandom(500 + wave);
                        var chosen = Enumerable.Range(0, 256)
                            .Select(_ => NPCLoader.ChooseSpawn(spawnInfo) ?? -1).ToHashSet();
                        check(chosen.SetEquals(expected),
                            $"native registered Spirit Tide spawn selector samples only all intended wave {wave} enemies");
                        var originalCulture = Language.ActiveCulture;
                        try
                        {
                            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                            {
                                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                                string guidance = SpiritTideSystem.GetGuidance(surface);
                                string tactic = Language.GetTextValue("Mods.XianXia.SpiritTide.Tactic" + wave);
                                string remaining = Language.GetTextValue("Mods.XianXia.SpiritTide.Remaining",
                                    target, 55 - kill);
                                check(!tactic.StartsWith("Mods.") && !remaining.StartsWith("Mods.")
                                    && guidance.Contains(tactic) && guidance.Contains(remaining)
                                    && !system.HudText(surface).Contains(tactic),
                                    $"native ledger resolves wave {wave} tactics and remaining kills in {culture}");
                                int[] reinforcementTypes = { ModContent.NPCType<IronShardSpirit>(), ModContent.NPCType<MiasmaFlowerMoth>(), hawkType };
                                string[] names = reinforcementTypes.Where(chosen.Contains).Select(Lang.GetNPCNameValue).ToArray();
                                string separator = culture == GameCulture.CultureName.English ? ", " : "、";
                                string hint = Language.GetTextValue("Mods.XianXia.SpiritTide.Reinforcements", string.Join(separator, names));
                                check(!hint.StartsWith("Mods.", StringComparison.Ordinal)
                                    && guidance.Contains(hint, StringComparison.Ordinal) == (names.Length > 0)
                                    && !system.HudText().Contains(hint, StringComparison.Ordinal),
                                    "native ledger announces only the reinforcements observed in the active wave's spawn pool");
                            }
                        }
                        finally
                        {
                            LanguageManager.Instance.SetLanguage(originalCulture);
                        }
                        foreach (Player observer in new[] { town, undergroundViewer })
                        {
                            spawnInfo.Player = observer;
                            var ordinary = new System.Collections.Generic.Dictionary<int, float> { [0] = 1, [NPCID.Zombie] = 0.25f };
                            tideEnemies.EditSpawnPool(ordinary, spawnInfo);
                            check(ordinary.Count == 2 && ordinary[0] == 1 && ordinary[NPCID.Zombie] == 0.25f,
                                $"native Spirit Tide wave {wave} does not replace an ineligible observer's spawn pool");
                        }
                    }
                    finally
                    {
                        Main.rand = spawnRandom;
                    }
                }
                int type = wave >= 2 && before % 4 == 0 ? ModContent.NPCType<IronShardSpirit>() : types[(kill-1)%types.Length];
                if (wave == 3 && before % 4 == 1) type = ModContent.NPCType<MiasmaFlowerMoth>();
                if (wave == 3 && before % 4 == 2) type = hawkType;
                var baseline=new NPC(); baseline.SetDefaults(type);
                NPC npc=Spawn(type,new EntitySource_SpawnNPC());
                check(npc.lifeMax==baseline.lifeMax * (wave+1) && npc.life==npc.lifeMax && npc.damage==(int)Math.Ceiling(baseline.damage*(1f+0.25f*wave)) && npc.defDamage==npc.damage && npc.defense==baseline.defense+3*wave,"native natural spawn factory applies actual tide wave combat enhancement to current and default damage");
                var state=npc.GetGlobalNPC<SpiritTideEnemies>();
                if (kill == 1)
                {
                    npc.life--;
                    var wounded = (npc.life, npc.lifeMax, npc.damage, npc.defense);
                    state.OnSpawn(npc, new EntitySource_SpawnNPC());
                    check((npc.life, npc.lifeMax, npc.damage, npc.defense) == wounded,
                        "native repeated tide spawn callback leaves wounded health and combat stats intact");
                }
                state.OnKill(npc);
                bool finished=kill==54, advanced=before+1==target;
                check(SpiritTideSystem.Active==!finished && SpiritTideSystem.Wave==(finished?0:advanced?wave+1:wave) && SpiritTideSystem.Kills==(advanced?0:before+1),"native registered tide deaths follow exact 12 18 24 wave boundaries");
                int credited=SpiritTideSystem.Kills, creditedWave=SpiritTideSystem.Wave; bool active=SpiritTideSystem.Active;
                if (kill == 1) state.OnSpawn(npc, new EntitySource_SpawnNPC());
                state.OnKill(npc);
                check(SpiritTideSystem.Kills==credited && SpiritTideSystem.Wave==creditedWave && SpiritTideSystem.Active==active,"native duplicate registered tide death callback cannot credit twice");
                if(!finished) check(!Main.item.Any(i => i.active && !existing.Contains(i)),"native tide does not emit completion loot before final kill");
                npc.active=false;
            }
            var actualPayout = (Pearl: RewardCount(ModContent.ItemType<SpiritTidePearl>()),
                Stones: RewardCount(ModContent.ItemType<LowGradeSpiritStone>()),
                Seeds: RewardCount(ModContent.ItemType<SpiritHerbSeeds>()),
                Pills: RewardCount(ModContent.ItemType<QiRecoveryPill>()));
            bool exactPayout = actualPayout == (1, 20, 5, 2);
            const string payoutCheck = "native final tide death creates exact pearl stones seeds and pill completion reward";
            check(exactPayout, exactPayout ? payoutCheck :
                $"{payoutCheck} (actual {actualPayout}, player life {Main.player[0].statLife}, dead {Main.player[0].dead}, "
                + $"active {Main.player[0].active}, occupied item slots {Main.item.Take(Main.maxItems).Count(item => item.active)}, "
                + $"guidance {SpiritTideSystem.GetGuidance()})");
            check(Main.item.Count(i => i.active && !existing.Contains(i))==4,"native completion produces only four expected item entities");
            Item pearl = Main.item.Single(item => item.active && !existing.Contains(item) && item.type == ModContent.ItemType<SpiritTidePearl>());
            AuditEarnedSpiritTidePearl(check, pearl);
            int rewards=Main.item.Count(i => i.active && !existing.Contains(i));
            var heldState = held.GetGlobalNPC<SpiritTideEnemies>();
            int contactSlot = 0;
            check(held.active && !heldState.CanHitPlayer(held, Main.player[0], ref contactSlot)
                && !heldState.PreAI(held) && !held.active && held.damage == 0
                && Main.item.Count(i => i.active && !existing.Contains(i)) == rewards,
                "native completion retires a living tide enemy without contact damage or additional loot");
            NPC after=Spawn(types[0],new EntitySource_SpawnNPC());
            var afterState = after.GetGlobalNPC<SpiritTideEnemies>();
            check(afterState.PreAI(after) && after.active, "native ordinary post-completion spawn is not retired");
            afterState.OnKill(after); after.active=false;
            check(!SpiritTideSystem.Active && SpiritTideSystem.Kills==0 && Main.item.Count(i => i.active && !existing.Contains(i))==rewards,"native post-completion spawns cannot advance or duplicate event reward");
            Main.player[0].GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>().cultivationStage=global::XianXia.Common.Players.CultivationStage.Foundation;
            Main.bloodMoon=Main.pumpkinMoon=Main.snowMoon=false; Main.invasionType=0;
            Main.dayTime=true; system.PostUpdateWorld();
            int duskSeed=Enumerable.Range(0,1000).First(seed => new Terraria.Utilities.UnifiedRandom(seed).NextBool(SpiritTideSystem.StartChance));
            Main.player[0].dead = true;
            Main.rand = new Terraria.Utilities.UnifiedRandom(duskSeed);
            Main.dayTime = false;
            system.PostUpdateWorld();
            check(!SpiritTideSystem.Active && SpiritTideSystem.RunId == firstRun
                && Main.rand.Next() == new Terraria.Utilities.UnifiedRandom(duskSeed).Next(),
                "native dusk with only a dead qualified player neither starts Spirit Tide nor consumes the eligible random roll");
            Main.player[0].dead = false;
            Main.player[0].statLife = 0;
            Main.dayTime = true;
            system.PostUpdateWorld();
            Main.rand = new Terraria.Utilities.UnifiedRandom(duskSeed);
            Main.dayTime = false;
            system.PostUpdateWorld();
            check(!SpiritTideSystem.Active && SpiritTideSystem.RunId == firstRun
                && Main.rand.Next() == new Terraria.Utilities.UnifiedRandom(duskSeed).Next(),
                "native dusk skips a qualified player at zero life before the death flag");
            Main.player[0].statLife = 100;
            Main.dayTime = true;
            system.PostUpdateWorld();
            Main.rand=new Terraria.Utilities.UnifiedRandom(duskSeed); Main.dayTime=false; system.PostUpdateWorld();
            check(SpiritTideSystem.Active && SpiritTideSystem.Wave==1 && SpiritTideSystem.Kills==0 && SpiritTideSystem.RunId>firstRun,"native actual eligible next dusk starts fresh tide with newer encounter identity");
            held.GetGlobalNPC<SpiritTideEnemies>().OnKill(held); held.active=false;
            check(SpiritTideSystem.Kills==0 && Main.item.Count(i => i.active && !existing.Contains(i))==rewards,"native previous-run living enemy cannot credit next event or duplicate reward");

            Item[] originalItems = (Item[])Main.item.Clone();
            int[] originalReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
            var pending = new TagCompound();
            int fallbackX = Math.Clamp(Main.spawnTileX, 0, Main.maxTilesX - 1) * 16;
            int fallbackY = Math.Clamp(Main.spawnTileY - 2, 0, Main.maxTilesY - 1) * 16;
            TagCompound ReloadPayout(TagCompound saved)
            {
                using var stream = new MemoryStream();
                TagIO.ToStream(saved, stream, true);
                stream.Position = 0;
                system.OnWorldUnload();
                system.OnWorldLoad();
                system.LoadWorldData(TagIO.FromStream(stream, true));
                var reloaded = new TagCompound();
                system.SaveWorldData(reloaded);
                return reloaded;
            }
            try
            {
                for (int i = 0; i < Main.maxItems; i++)
                {
                    Main.item[i] = new Item(ItemID.DirtBlock) { active = i >= 3 };
                    Main.timeItemSlotCannotBeReusedFor[i] = 0;
                }
                system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 3, ["spiritTideKills"] = 23 });
                NPC final = Spawn(types[0], new EntitySource_SpawnNPC());
                final.GetGlobalNPC<SpiritTideEnemies>().OnKill(final);
                final.active = false;
                system.SaveWorldData(pending);
                check(!SpiritTideSystem.Active && pending.GetBool("spiritTideRewardPending")
                    && Main.item.Take(Main.maxItems).Count(item => item.active && item.type == ItemID.DirtBlock) == Main.maxItems - 3
                    && Main.item.Take(3).All(item => !item.active),
                    "native tide completion queues all rewards without using partial capacity or replacing prior items");
                Main.dayTime = true;
                if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_TIDE_ARCHIVE") == "1")
                    SaveAuditWorldArchive(check, Path.Combine(Main.SavePath, "XianXia", "TideWorld"), "PendingTide");
                var valid = ReloadPayout(pending);
                check(valid.GetBool("spiritTideRewardPending") && valid.GetInt("spiritTideRewardX") == pending.GetInt("spiritTideRewardX")
                    && valid.GetInt("spiritTideRewardY") == pending.GetInt("spiritTideRewardY"),
                    "native compressed tide save round trip retains valid reward coordinates");
                int originalX = pending.GetInt("spiritTideRewardX");
                int originalY = pending.GetInt("spiritTideRewardY");
                pending["spiritTideRewardX"] = (long)originalX;
                pending["spiritTideRewardY"] = (short)originalY;
                var migrated = ReloadPayout(pending);
                check(migrated.GetBool("spiritTideRewardPending") && migrated.GetInt("spiritTideRewardX") == originalX
                    && migrated.GetInt("spiritTideRewardY") == originalY,
                    "native compressed tide save retains mixed-width reward coordinates");
                pending["spiritTideRewardX"] = (long)int.MaxValue + 1;
                var overflow = ReloadPayout(pending);
                check(overflow.GetBool("spiritTideRewardPending") && overflow.GetInt("spiritTideRewardX") == fallbackX
                    && overflow.GetInt("spiritTideRewardY") == fallbackY,
                    "native compressed tide save falls back on integer overflow");
                pending.Remove("spiritTideRewardX");
                var missing = ReloadPayout(pending);
                check(missing.GetBool("spiritTideRewardPending") && missing.GetInt("spiritTideRewardX") == fallbackX
                    && missing.GetInt("spiritTideRewardY") == fallbackY,
                    "native compressed tide save with an absent coordinate recovers near world spawn");
                pending["spiritTideRewardX"] = 0;
                pending["spiritTideRewardY"] = "invalid";
                var recovered = ReloadPayout(pending);
                check(recovered.GetBool("spiritTideRewardPending")
                    && recovered.GetInt("spiritTideRewardX") == fallbackX && recovered.GetInt("spiritTideRewardY") == fallbackY,
                    "native compressed tide save with a malformed coordinate recovers near world spawn");
                CheckSyncedGuidance("RewardPending");
                system.PostUpdateWorld();
                check(Main.item.Take(3).All(item => !item.active),
                    "native first reward check after reload does not use partial capacity");
            }
            finally
            {
                originalItems.CopyTo(Main.item, 0);
                originalReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            }
            for (int tick = 1; tick < SpiritTideSystem.RewardRetryTicks; tick++)
                system.PostUpdateWorld();
            check(Main.item.Count(item => item.active && !existing.Contains(item)) == rewards,
                "native restored capacity waits through the last tick before the reward retry");
            Main.player[0].dead = true;
            system.PostUpdateWorld();
            check(Main.item.Count(item => item.active && !existing.Contains(item)) == rewards,
                "native reward retry keeps the four stacks queued while the connected player is dead");
            Main.player[0].dead = false;
            Main.player[0].statLife = 0;
            system.PostUpdateWorld();
            check(Main.item.Count(item => item.active && !existing.Contains(item)) == rewards,
                "native reward retry keeps the stacks queued for a connected player at zero life");
            Main.player[0].statLife = 100;
            var output = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
            for (int i = 0; i < output.Length; i++)
            {
                Netplay.Clients[i] = new RemoteClient { Id = i, Socket = output[i], State = 10, IsActive = true };
                NetMessage.buffer[i].broadcast = true;
            }
            var itemsBeforeDelivery = Main.item.Where(item => item.active).ToHashSet();
            system.PostUpdateWorld();
            check(Main.item.Count(item => item.active && !existing.Contains(item)) == rewards + 4,
                "native reward retry delivers the four stacks on the player's first living tick");
            var delivered = Main.item.Where(item => item.active && !itemsBeforeDelivery.Contains(item)).ToArray();
            check(delivered.Length == 4 && delivered.All(item => Math.Abs(item.Center.X - (fallbackX + 8)) <= 32
                && Math.Abs(item.Center.Y - (fallbackY + 8)) <= 32),
                "native recovered tide reward entities appear at the repaired world spawn location");
            system.PostUpdateWorld();
            check(Main.item.Count(item => item.active && !existing.Contains(item)) == rewards + 4
                && RewardCount(ModContent.ItemType<SpiritTidePearl>()) == 2,
                "native saved tide payout emits all four stacks exactly once after reload at dawn");
            AuditTidePayoutMessages(check, output, "RewardDeliveredAtSpawn", fallbackX, fallbackY);
            AuditTideRewardItemPackets(check, output, delivered);
            CheckSyncedGuidance("Optional");

            foreach (var socket in output) socket.Sent.Clear();
            int savedX = fallbackX + 64, savedY = fallbackY + 64;
            system.LoadWorldData(new TagCompound { ["spiritTideRewardPending"] = true,
                ["spiritTideRewardX"] = savedX, ["spiritTideRewardY"] = savedY });
            system.PostUpdateWorld();
            system.PostUpdateWorld();
            AuditTidePayoutMessages(check, output, "RewardDelivered", savedX, savedY);

            AuditTideExactRewardCapacity(check, system, savedX, savedY);
        } finally {
            foreach(var item in Main.item.Where(i => i.active && !existing.Contains(i))) item.active=false;
            Main.projectile = previousShots;
            Main.npc[slot]=original; Main.npc[heldSlot]=heldOriginal; Main.player[0]=originalPlayer; foreach(var boss in bosses) boss.active=true;
            Main.bloodMoon=blood;Main.pumpkinMoon=pumpkin;Main.snowMoon=snow;Main.slimeRain=slimeRain;Main.invasionType=invasion;
            DD2Event.Ongoing = armyOngoing;
            clients.CopyTo(Netplay.Clients,0); Main.netMode=mode;Main.myPlayer=local;Main.dayTime=day;Main.hardMode=hard;Main.rand=random;
            for (int i = 0; i < oldBroadcast.Length; i++) NetMessage.buffer[i].broadcast = oldBroadcast[i];
            foreach(var field in fields) field.Field.SetValue(null,field.Value);
            foreach(var field in instanceFields) field.Field.SetValue(system,field.Value);
        }
        check(ReferenceEquals(Main.npc[slot],original) && Main.item.Where(i => i.active).ToHashSet().SetEquals(existing),"native tide completion restores NPC slot item pool event and engine context");
    }

    private static void AuditRoamingTideBat(Action<bool, string> check, NPC bat, Player target)
    {
        var saved = (Main.projectile, Main.rand, Main.bloodMoon, target.position);
        try
        {
            Main.projectile = Main.projectile.Select(_ => new Projectile()).ToArray();
            Main.rand = new Terraria.Utilities.UnifiedRandom(1978);
            var start = bat.Center;
            target.Center = start + Microsoft.Xna.Framework.Vector2.UnitX * 160;
            bat.target = target.whoAmI;
            void Tick()
            {
                bat.UpdateNPC(bat.whoAmI);
                if (!bat.active || bat.target != target.whoAmI)
                    throw new InvalidOperationException("Roaming tide bat lost its live target");
            }
            for (int frame = 0; frame < 119; frame++) Tick();
            check(bat.localAI[0] == 119 && bat.Center != start && !Main.projectile.Any(p => p.active),
                $"native roaming tide bat moves and charges through frame 119: {bat.Center - start}, timer {bat.localAI[0]}");
            Main.bloodMoon = true;
            for (int frame = 0; frame < 120; frame++) Tick();
            check(bat.localAI[0] == 0 && !Main.projectile.Any(p => p.active),
                "native roaming tide bat cancels a prepared attack and remains silent throughout pause");
            Main.bloodMoon = false;
            int shots = 0;
            for (int cycle = 0; cycle < 100; cycle++)
            {
                for (int frame = 1; frame <= 120; frame++)
                {
                    Tick();
                    if (bat.localAI[0] != frame % 120 || (frame < 120 && Main.projectile.Any(p => p.active)))
                        throw new InvalidOperationException($"Roaming tide bat cycle {cycle} frame {frame}: timer {bat.localAI[0]}");
                }
                var bolt = Main.projectile.SingleOrDefault(p => p.active);
                if (bolt != null)
                {
                    check(bolt.ModProjectile is global::XianXia.Content.Projectiles.EnemySpiritBoltProjectile
                        && bolt.damage == 4 && Math.Abs(bolt.velocity.Length() - 5f) < 0.001f
                        && bolt.ModProjectile.CanDamage() == true,
                        $"native roaming tide bat launches a valid bolt in cycle {cycle + 1}");
                    shots++;
                    bolt.active = false;
                }
            }
            check(shots > 0 && shots < 100, $"native roaming tide bat fired {shots} times over 100 uninterrupted charge cycles");
        }
        finally { (Main.projectile, Main.rand, Main.bloodMoon, target.position) = saved; }
    }

    private static void AuditHarmlessProjectileCollision(Action<bool, string> check, Projectile bolt, Player victim, string phase)
    {
        var context = (Main.netMode, Main.myPlayer, bolt.owner, victim.Center, Main.combatText);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = bolt.owner = victim.whoAmI;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            victim.Center = bolt.Center;
            int life = victim.statLife;
            check(!victim.immune && victim.hurtCooldowns.All(t => t <= 0) && bolt.Hitbox.Intersects(victim.Hitbox),
                $"native {phase} overlaps a vulnerable player");
            bolt.Damage();
            check(victim.statLife == life && bolt.active, $"native {phase} deals no damage");
        }
        finally { (Main.netMode, Main.myPlayer, bolt.owner, victim.Center, Main.combatText) = context; }
    }

    private static void AuditTideBoltReplica(Action<bool, string> check, Projectile bolt)
    {
        var previous = (Main.netMode, Main.myPlayer, Main.bloodMoon);
        using var snapshot = new MemoryStream();
        using var writer = new BinaryWriter(snapshot);
        bolt.ModProjectile.SendExtraAI(writer);
        using var reader = new BinaryReader(snapshot);
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            var replica = new Projectile();
            replica.SetDefaults(bolt.type);
            replica.Center = bolt.Center;
            replica.velocity = bolt.velocity;
            snapshot.Position = 0;
            replica.ModProjectile.ReceiveExtraAI(reader);
            check(replica.ModProjectile.CanDamage() == true, "native tide bolt replica starts with a valid source");
            Main.bloodMoon = true;
            replica.netUpdate = false;
            replica.ModProjectile.AI();
            check(replica.velocity == Microsoft.Xna.Framework.Vector2.Zero && !replica.netUpdate
                && replica.timeLeft == bolt.timeLeft, "native tide bolt replica stops without changing authoritative lifetime");
            Main.bloodMoon = false;
            snapshot.Position = 0;
            replica.ModProjectile.ReceiveExtraAI(reader);
            check(replica.ModProjectile.CanDamage() == false, "native tide bolt replica rejects active replay after resume");
        }
        finally { (Main.netMode, Main.myPlayer, Main.bloodMoon) = previous; }
    }

    private static void AuditEarnedSpiritTidePearl(Action<bool, string> check, Item droppedPearl)
    {
        check(droppedPearl.ModItem.Texture == "XianXia/Content/Items/Accessories/SpiritTidePearl",
            "native Spirit Tide reward points to its own accessory sprite");
        Player previous = Main.player[0];
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        try
        {
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server })
            {
                Main.netMode = mode;
                Main.myPlayer = mode == NetmodeID.Server ? Main.maxPlayers : 0;
                var actor = new Player { whoAmI = 0, active = true, statLife = 100, statManaMax = 80 };
                Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.discoveredSpiritualEnergy = true;
                if (mode == NetmodeID.Server)
                    check(state.TryInitializeNetwork(state.CaptureSnapshot()), "native pearl wearer enters an initialized server session");

                void RefreshEquipment()
                {
                    actor.ResetEffects();
                    PlayerLoader.ResetEffects(actor);
                    actor.UpdateEquips(actor.whoAmI);
                }

                int RecoverOnePulse()
                {
                    state.spiritualEnergy = 0;
                    for (int tick = 0; tick < 60; tick++) state.PostUpdate();
                    return state.spiritualEnergy;
                }

                RefreshEquipment();
                int baseMana = actor.statManaMax2;
                check(RecoverOnePulse() == 1, $"native pearl wearer has ordinary baseline spiritual recovery: {mode}");
                actor.armor[3] = ItemIO.Load(ItemIO.Save(droppedPearl));
                RefreshEquipment();
                check(actor.armor[3].accessory && actor.armor[3].type == droppedPearl.type
                    && actor.statManaMax2 == baseMana + 20 && state.spiritualEnergyRegenBonus == 1
                    && RecoverOnePulse() == 2, $"native earned pearl retains its mana and recovery effects after ItemIO storage: {mode}");
                RefreshEquipment();
                check(actor.statManaMax2 == baseMana + 20 && state.spiritualEnergyRegenBonus == 1,
                    $"native repeated equipment reset and update does not accumulate pearl effects: {mode}");
                actor.armor[13] = actor.armor[3];
                actor.armor[3] = new Item();
                RefreshEquipment();
                check(actor.statManaMax2 == baseMana && state.spiritualEnergyRegenBonus == 0 && RecoverOnePulse() == 1,
                    $"native moving the earned pearl into vanity removes both functional effects: {mode}");
                actor.armor[13] = new Item();
                RefreshEquipment();
                check(actor.statManaMax2 == baseMana && state.spiritualEnergyRegenBonus == 0,
                    $"native removing the earned pearl leaves neither functional effect active: {mode}");
            }
        }
        finally
        {
            Main.player[0] = previous;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
        }
    }

    private static void AuditTideRewardItemPackets(Action<bool, string> check, AuditOutputSocket[] output, Item[] rewards)
    {
        var originalItems = (Item[])Main.item.Clone();
        var sources = rewards.Select(reward => (Slot: Array.IndexOf(originalItems, reward), Item: reward)).ToArray();
        var originalReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var originalPlayers = Main.player.Take(output.Length).ToArray();
        var connection = Netplay.Connection;
        int mode = Main.netMode, local = Main.myPlayer;
        bool showItemText = Main.showItemText;
        var grabItems = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            Main.showItemText = false;
            for (int peer = 0; peer < output.Length; peer++)
            {
                var packets = output[peer].Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.SyncItem).ToArray();
                check(packets.Length == rewards.Length, $"native Spirit Tide sends each reward once to peer {peer}");
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = peer;
                var receiver = new Player { whoAmI = peer, active = true, statLife = 100, position = rewards[0].position };
                Main.player[peer] = receiver;
                Netplay.Connection = new RemoteServer();
                for (int slot = 0; slot < Main.item.Length; slot++) Main.item[slot] = new Item { whoAmI = slot };

                for (int replay = 0; replay < 2; replay++)
                {
                    foreach (byte[] packet in packets)
                    {
                        byte[] payload = packet[2..];
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                        buffer.GetData(0, payload.Length, out int message);
                        check(message == MessageID.SyncItem, "official receiver processes the Spirit Tide item packet");
                    }
                    check(Main.item.Take(Main.maxItems).Count(item => item.active) == rewards.Length
                        && sources.All(source =>
                        {
                            Item reward = source.Item;
                            Item received = Main.item[source.Slot];
                            return received.active && received.type == reward.type && received.stack == reward.stack
                                && received.position == reward.position;
                        }), $"native Spirit Tide reward packets converge to four original stacks for peer {peer}, replay {replay}: "
                            + string.Join(", ", sources.Select(source => $"{source.Slot} {source.Item.type}:{source.Item.stack}@{source.Item.position} -> "
                                + $"{Main.item[source.Slot].type}:{Main.item[source.Slot].stack}@{Main.item[source.Slot].position}")));
                }

                foreach (var source in sources)
                {
                    Item drop = Main.item[source.Slot];
                    drop.position = receiver.position;
                    drop.velocity = Microsoft.Xna.Framework.Vector2.Zero;
                    drop.noGrabDelay = 0;
                }
                for (int slot = 0; slot < 58; slot++) receiver.inventory[slot] = new Item(ItemID.DirtBlock, 9999);
                grabItems.Invoke(receiver, new object[] { peer });
                check(sources.All(source => Main.item[source.Slot].active && Main.item[source.Slot].stack == source.Item.stack)
                    && receiver.inventory.Take(58).All(item => item.type == ItemID.DirtBlock && item.stack == 9999),
                    $"native Spirit Tide rewards remain on the ground for peer {peer} with a full inventory");

                for (int slot = 0; slot < rewards.Length; slot++) receiver.inventory[slot].TurnToAir();
                // Run the engine's owner selection for these shared drops before invoking pickup.
                Main.netMode = NetmodeID.SinglePlayer;
                foreach (var source in sources) Main.item[source.Slot].FindOwner(source.Slot);
                grabItems.Invoke(receiver, new object[] { peer });
                check(sources.All(source => !Main.item[source.Slot].active
                    && receiver.inventory.Take(58).Where(item => item.type == source.Item.type).Sum(item => item.stack) == source.Item.stack),
                    $"native Spirit Tide peer {peer} picks up every decoded reward after opening four slots");
                grabItems.Invoke(receiver, new object[] { peer });
                check(rewards.All(reward => receiver.inventory.Take(58).Where(item => item.type == reward.type).Sum(item => item.stack) == reward.stack),
                    $"native Spirit Tide peer {peer} cannot pick up the same drops a second time");
                Main.player[peer] = originalPlayers[peer];
            }
        }
        finally
        {
            originalItems.CopyTo(Main.item, 0);
            originalReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            originalPlayers.CopyTo(Main.player, 0);
            Netplay.Connection = connection;
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.showItemText = showItemText;
        }
    }

    private static void AuditTideExactRewardCapacity(Action<bool, string> check, SpiritTideSystem system, int x, int y)
    {
        var oldItems = (Item[])Main.item.Clone();
        var oldReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int lastSlot = Main.maxItems - 1;
        int[] freeSlots = { 0, 7, 17, lastSlot };
        int[] types = { ModContent.ItemType<SpiritTidePearl>(), ModContent.ItemType<LowGradeSpiritStone>(),
            ModContent.ItemType<SpiritHerbSeeds>(), ModContent.ItemType<QiRecoveryPill>() };
        int[] stacks = { 1, 20, 5, 2 };
        try
        {
            for (int slot = 0; slot < Main.maxItems; slot++)
                Main.item[slot] = new Item(ItemID.DirtBlock) { active = true, whoAmI = slot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            foreach (int slot in freeSlots)
                Main.item[slot] = new Item { whoAmI = slot };
            Main.timeItemSlotCannotBeReusedFor[lastSlot] = 1;
            system.LoadWorldData(new TagCompound { ["spiritTideRewardPending"] = true,
                ["spiritTideRewardX"] = x, ["spiritTideRewardY"] = y });

            system.PostUpdateWorld();
            var pending = new TagCompound();
            system.SaveWorldData(pending);
            check(pending.GetBool("spiritTideRewardPending") && freeSlots.All(slot => !Main.item[slot].active),
                "native Spirit Tide payout waits when only three of four inactive slots can be allocated");
            Main.timeItemSlotCannotBeReusedFor[lastSlot] = 0;
            for (int tick = 0; tick < SpiritTideSystem.RewardRetryTicks; tick++)
                system.PostUpdateWorld();
            var deliveredStacks = freeSlots.Select(slot => Main.item[slot]).ToArray();
            check(types.Select((type, index) => (type, stack: stacks[index])).All(expected =>
                deliveredStacks.Count(item => item.active && item.type == expected.type && item.stack == expected.stack) == 1),
                "native Spirit Tide payout uses exactly four available slots including the last allocatable slot");
            system.PostUpdateWorld();
            var delivered = new TagCompound();
            system.SaveWorldData(delivered);
            check(!delivered.GetBool("spiritTideRewardPending")
                && Main.item.Take(Main.maxItems).Count(item => item.active && item.type == ItemID.DirtBlock) == Main.maxItems - 4,
                "native exact-capacity Spirit Tide payout preserves existing items and clears pending state exactly once");
        }
        finally
        {
            oldItems.CopyTo(Main.item, 0);
            oldReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
        }
    }

    private static void AuditTidePayoutMessages(Action<bool, string> check, AuditOutputSocket[] output, string key, int x, int y)
    {
        GameCulture previous = Language.ActiveCulture;
        ushort textModule = NetManager.Instance.GetId<NetTextModule>();
        try
        {
            for (int i = 0; i < output.Length; i++)
            {
                var packets = output[i].Sent.Where(packet => packet.Length >= 6 && packet[2] == MessageID.NetModules
                    && BitConverter.ToUInt16(packet, 3) == textModule).ToArray();
                check(packets.Length == 1, $"native tide payout broadcasts one {key} text module to recipient {i}");
                var culture = i == 0 ? GameCulture.CultureName.English : GameCulture.CultureName.Chinese;
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                using var reader = new BinaryReader(new MemoryStream(packets[0]));
                ushort length = reader.ReadUInt16();
                reader.BaseStream.Position = 5; // Skip the message and module identifiers.
                byte author = reader.ReadByte();
                string message = NetworkText.Deserialize(reader).ToString();
                string expected = Language.GetTextValue("Mods.XianXia.SpiritTide." + key, x / 16, y / 16);
                check(length == packets[0].Length && author == byte.MaxValue && !expected.StartsWith("Mods.", StringComparison.Ordinal)
                    && message == expected, $"native tide chat recipients decode the actual {key} coordinates in {culture}");
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previous);
        }
    }

    private static void AuditSpiritTidePauseText(Action<bool, string> check)
    {
        GameCulture previous = Language.ActiveCulture;
        try
        {
            foreach (int wave in new[] { 2, 3 })
            {
                using var payload = new MemoryStream();
                using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true))
                    SpiritTideSystem.CreateWaveAnnouncement(wave).Serialize(writer);
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    payload.Position = 0;
                    using var reader = new BinaryReader(payload, System.Text.Encoding.UTF8, leaveOpen: true);
                    string message = NetworkText.Deserialize(reader).ToString();
                    string shard = Lang.GetNPCNameValue(ModContent.NPCType<IronShardSpirit>());
                    string moth = Lang.GetNPCNameValue(ModContent.NPCType<MiasmaFlowerMoth>());
                    string hawk = Lang.GetNPCNameValue(ModContent.NPCType<ThunderPatternHawk>());
                    check(message.Contains(shard) == (wave == 2) && message.Contains(moth) == (wave == 3)
                        && message.Contains(hawk) == (wave == 3) && message.Contains(wave == 2 ? "18" : "24")
                        && !message.Contains("Mods.") && !message.Contains("{"),
                        $"native tide wave {wave} announces only new arrivals in {culture}");
                }
            }
            foreach (string pause in new[] { "PausedByEvent", "PausedByBoss", null })
            {
                using var payload = new MemoryStream();
                using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true))
                    SpiritTideSystem.CreatePauseAnnouncement(pause).Serialize(writer);
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    payload.Position = 0;
                    using var reader = new BinaryReader(payload, System.Text.Encoding.UTF8, leaveOpen: true);
                    NetworkText decoded = NetworkText.Deserialize(reader);
                    string progress = Language.GetTextValue("Mods.XianXia.SpiritTide.Progress", 1, 0, 12);
                    string expected = Language.GetTextValue("Mods.XianXia.SpiritTide." + (pause ?? "Resumed"), progress);
                    check(decoded.ToString() == expected && !expected.Contains("Mods.XianXia.") && expected.Contains(progress),
                        "native Spirit Tide announcement preserves pause or resume text and progress through serialization in each culture");
                }
            }
        }
        finally { LanguageManager.Instance.SetLanguage(previous); }
    }
}
