using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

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
            timing.Begin(boss, uint.MaxValue - 29);
            boss.playerInteraction[0] = boss.playerInteraction[2] = true;
            boss.damage = 0;
            var sample = timing.Complete(boss, 30);
            check(sample is { Boss: "GardenWarden", ElapsedTicks: 60, CreditedParticipants: 2 }
                && sample.Value.SpawnLife == life && sample.Value.SpawnContactDamage == damage
                && sample.Value.Audit == (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SUMMONS") == "1"),
                "native timing retains spawn stats, counts credited slots and handles tick wraparound");
            check(timing.Complete(boss, 31) == null, "native timing reports each defeat at most once");
            timing.Begin(boss, 50);
            timing.SetDefaults(boss);
            check(timing.Complete(boss, 60) == null, "native timing discards an unfinished attempt when the NPC is reset");
        }
        finally
        {
            Main.netMode = previousMode;
        }
    }
}
