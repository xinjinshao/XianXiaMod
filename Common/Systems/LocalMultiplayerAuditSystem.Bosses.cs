using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.NPCs.Bosses;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool handoff, released, credited, reconnect, returning;
    private int bossIndex, bossAttempt;
    private bool masterAudit;
    private bool coreBagAudit;
    private int contactStartLife, contactLoss, contactHitDamage, contactBaseDamage;
    private bool dashPrepared;
    private int dashWarningFrames, dashRecoveryFrames;
    private int furnaceWarningStrike, furnaceRecoveryStrike;
    private Item furnaceSampleSword;
    private static readonly int[] FurnaceSwingPenetration = { 0, 14, 18 };
    private readonly int[] furnaceWarningSwings = new int[FurnaceSwingPenetration.Length];
    private readonly int[] furnaceRecoverySwings = new int[FurnaceSwingPenetration.Length];
    private int furnaceWarningCount, furnaceRecoveryCount, furnaceSwingStartLife;
    private enum DashWindow { Idle, Warning, Active, Recovery }
    private bool DashEncounter => !handoff && bossAttempt == 1 && BagEncounters[bossIndex].Name is ("GardenWarden" or "BlackFurnaceIronGolem");
    private bool FurnaceSwingEncounter => !handoff && bossAttempt == 2 && BagEncounters[bossIndex].Name == "BlackFurnaceIronGolem";
    private string ContactSampleBoss => phase == Phase.Bosses && !handoff && role == "Reader0"
        && (DashEncounter || bossAttempt == 0 && BagEncounters[bossIndex].Name is ("GardenWarden" or "BlackFurnaceIronGolem"))
        ? BagEncounters[bossIndex].Name : null;
    private static readonly string[] Attempts = { "both", "solo0", "solo1" };
    private static readonly (string Name, string Flag, int Reputation)[] Encounters =
    {
        ("SpiritVeinWyrm", "spirit_vein_wyrm", 5),
        ("GardenWarden", "garden_warden", 10),
        ("BlackFurnaceIronGolem", "black_furnace_iron_golem", 10),
        ("TribulationCloudAvatar", "tribulation_cloud_avatar", 12),
        ("ThunderMarshJiao", "thunder_marsh_jiao", 18),
        ("AbyssalStarWomb", "abyssal_star_womb", 18),
        ("FormlessSwordSoul", "formless_sword_soul", 24),
        ("GreenwoodMedicineKingEcho", "greenwood_medicine_king_echo", 24),
        ("HeavenTabletGuardian", "heaven_tablet_guardian", 36),
        ("BrokenHeavenInspector", "broken_heaven_inspector", 36),
        ("MoonboneImmortal", "moonbone_immortal", 60),
        ("OldHeavenDaoCore", "old_heaven_dao_core", 80)
    };
    private static readonly (string Name, string Flag, int Reputation)[] CoreBagEncounters = { Encounters[^1] };
    private (string Name, string Flag, int Reputation)[] BagEncounters => coreBagAudit ? CoreBagEncounters : Encounters;

    private void CheckBosses(bool server)
    {
        if (File.Exists(Path.Combine(Main.SavePath, "furnace-slam.enabled")))
        {
            CheckFurnaceSlam(server);
            return;
        }
        // These unattended characters test loot eligibility, not survival across 36 consecutive fights.
        if (!server)
        {
            string sampleBoss = ContactSampleBoss;
            if (sampleBoss != null && contactHitDamage > 0 && contactLoss == 0)
            {
                contactLoss = contactStartLife - Main.LocalPlayer.statLife;
                if (contactLoss != contactHitDamage || contactLoss < contactBaseDamage * 4 / 5
                    || contactLoss > contactBaseDamage * 6 / 5 || DashEncounter && dashWarningFrames < 10)
                {
                    FailWipe($"{sampleBoss} contact loss={contactLoss} hit={contactHitDamage} expected near {contactBaseDamage}");
                    return;
                }
                Report($"Loopback boss contact Reader0 {sampleBoss} loss={contactLoss} base={contactBaseDamage}");
            }
            bool protect = sampleBoss == null || contactStartLife == 0 || contactLoss > 0;
            Main.LocalPlayer.immune = protect;
            Main.LocalPlayer.immuneTime = protect ? System.Math.Max(2, Main.LocalPlayer.immuneTime) : 0;
        }
        if (File.Exists(Path.Combine(Main.SavePath, "boss-scaling-players.txt")))
        {
            if (server) CheckLiveBossScalingMatrix();
            return;
        }
        if (handoff && stable == 30 && !Main.player[1].active && Main.player[0].active && !Main.player[0].dead)
        {
            if (!released)
            {
                if (server)
                {
                    NPC active = Main.npc.FirstOrDefault(n => n.active && n.type == Mod.Find<ModNPC>(Encounters[bossIndex].Name).Type);
                    if (!credited || active == null || active.playerInteraction[1] || active.lastInteraction == 1
                        || !active.playerInteraction[0])
                    {
                        FailWipe("invalid credit at vacancy");
                        return;
                    }
                }
                released = true;
                Report($"Loopback vacancy {role} round={bossAttempt}");
            }
            return;
        }
        if (Main.player.Take(2).Any(p => !p.active || p.dead))
        {
            if (stable > 0 || bossIndex > 0) FailWipe("boss test lost participant");
            return;
        }
        if (stable < 30)
        {
            if (++stable == 30)
            {
                bool retry = reconnect && bossAttempt == 1;
                if (!Main.expertMode || Main.masterMode != masterAudit || DownedBossSystem.DownedBosses.Count != (retry ? 1 : 0)
                    || DownedBossSystem.SectReputation != (retry ? 5 : 0)
                    || (!server && Main.LocalPlayer.inventory.Any(i => i.ModItem is CultivationBossBag)))
                {
                    FailWipe("unclean boss fixture");
                    return;
                }
                Report($"Loopback bosses ready {role}");
            }
            return;
        }
        var encounter = BagEncounters[bossIndex];
        bool disconnectRound = handoff && (bossAttempt == 0 || reconnect);
        string attempt = handoff ? (bossAttempt == 0 ? "swap" : "rejoin") : Attempts[bossAttempt];
        if (server && wormTicks == 0 && !File.Exists(Path.Combine(Main.SavePath, $"{encounter.Name}-{attempt}.enabled"))) return;
        int type = Mod.Find<ModNPC>(encounter.Name).Type;
        if (!server && wormTicks == 0 && !NPC.AnyNPCs(type)) return;
        int monument = Mod.Find<ModItem>(encounter.Name + "Monument").Type;
        int GroundMonuments() => Main.item.Where(i => i.active && i.type == monument).Sum(i => i.stack);
        if (++wormTicks == 1 && server)
        {
            Player target = Main.player[1];
            int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackBosses"), (int)target.Center.X + 360,
                (int)target.Center.Y - 80, type, Target: 1);
            if (slot >= Main.maxNPCs) { FailWipe("boss spawn"); return; }
            NPC spawned = Main.npc[slot];
            var onePlayer = new NPC();
            onePlayer.SetDefaults(type, new NPCSpawnParams { playerCountForMultiplayerDifficultyOverride = 1 });
            var twoPlayers = new NPC();
            twoPlayers.SetDefaults(type, new NPCSpawnParams { playerCountForMultiplayerDifficultyOverride = 2 });
            if (spawned.life != spawned.lifeMax || spawned.lifeMax != twoPlayers.lifeMax
                || spawned.damage != twoPlayers.damage || spawned.defense != twoPlayers.defense
                || spawned.lifeMax <= onePlayer.lifeMax || spawned.damage != onePlayer.damage || spawned.defense != onePlayer.defense)
            {
                FailWipe($"boss live scaling {encounter.Name}: life={spawned.life}/{spawned.lifeMax} damage={spawned.damage} defense={spawned.defense}, expected {twoPlayers.lifeMax}/{twoPlayers.damage}/{twoPlayers.defense}");
                return;
            }
            Report($"Loopback boss scaled server {encounter.Name} {attempt} life={spawned.lifeMax} damage={spawned.damage} defense={spawned.defense}");
            spawned.netUpdate = true;
        }
        NPC boss = Main.npc.FirstOrDefault(n => n.active && n.type == type);
        if (boss != null && (DashEncounter || FurnaceSwingEncounter))
        {
            if (server && !dashPrepared && BossTargeting.HasLivingTarget(boss)
                && (boss.ModNPC is not GardenWarden garden || garden.HasLivingBattleTarget))
            {
                boss.life = boss.lifeMax / 4;
                if (FurnaceSwingEncounter) furnaceSwingStartLife = boss.life;
                if (boss.ModNPC is GardenWarden)
                {
                    boss.ai[0] = 2f; // Recovery leading into the final-phase warning.
                    boss.ai[1] = 0f;
                }
                else
                    boss.ai[1] = 179f; // Last chase tick before the charge.
                boss.velocity = Microsoft.Xna.Framework.Vector2.Zero;
                boss.netUpdate = true;
                dashPrepared = true;
            }
            if (role == "Reader0" && !SampleDash(boss, encounter.Name)) return;
            if (server && DashEncounter && boss.ModNPC is BlackFurnaceIronGolem furnace && !SampleFurnaceArmorStrikes(boss, furnace)) return;
            if (FurnaceSwingEncounter && role == "Reader1")
            {
                SampleFurnaceSwings(boss);
                matched = furnaceRecoveryCount == FurnaceSwingPenetration.Length;
                return;
            }
            if (server && FurnaceSwingEncounter && !File.Exists(Path.Combine(Main.SavePath, "finish-furnace-swing.enabled"))) return;
        }
        if (boss != null && ContactSampleBoss != null && contactLoss == 0)
        {
            Player local = Main.LocalPlayer;
            if (contactStartLife == 0)
            {
                local.ConsumedLifeCrystals = 15;
                local.statLife = contactStartLife = 400;
            }
            local.Center = boss.Center;
            local.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            return;
        }
        if (boss != null && !matched && !boss.dontTakeDamage && !boss.immortal)
        {
            if (!server)
            {
                // The spectator must see the live boss too, without sending any hit.
                bool spectator = (returning || role == "Reader2") && bossAttempt == 0;
                if (handoff ? !spectator : bossAttempt == 0 || Main.myPlayer == bossAttempt - 1)
                    NetMessage.SendStrikeNPC(boss, new NPC.HitInfo { Damage = 10, HitDirection = 1 });
                matched = true;
                if (handoff) Report($"Loopback observed {role} slot={Main.myPlayer} round={bossAttempt}");
            }
            else if (disconnectRound && !credited)
            {
                if (boss.playerInteraction[0] && boss.playerInteraction[1])
                {
                    credited = true;
                    Report($"Loopback both credited before disconnect round={bossAttempt}");
                }
            }
            else if (disconnectRound && (!released || !File.Exists(Path.Combine(Main.SavePath, $"finish-{bossAttempt}.enabled"))))
                return;
            else if (disconnectRound && ((bossAttempt == 0 && boss.playerInteraction[1]) || !boss.playerInteraction[0]
                || Main.player[1].name != (reconnect ? "Reader1" : "Reader2")))
            {
                FailWipe($"handoff credit retained={boss.playerInteraction[1]} original={boss.playerInteraction[0]}");
                return;
            }
            else if (!handoff && bossAttempt != 0 && boss.playerInteraction[2 - bossAttempt])
            {
                FailWipe($"spectator credited {encounter.Name} {attempt}");
                return;
            }
            else if (wormTicks >= 15 && (handoff ? boss.playerInteraction[0] && (bossAttempt == 0 || boss.playerInteraction[1])
                : bossAttempt == 0
                ? boss.playerInteraction[0] && boss.playerInteraction[1]
                : boss.playerInteraction[bossAttempt - 1]))
            {
                if (FurnaceSwingEncounter)
                    Report($"Loopback furnace client swings server loss={furnaceSwingStartLife - boss.life}");
                var hit = new NPC.HitInfo { Damage = boss.life + 100, HitDirection = 1 };
                int before = GroundMonuments();
                boss.StrikeNPC(hit, noPlayerInteraction: true);
                int spawned = GroundMonuments() - before;
                if (spawned != (masterAudit ? 1 : 0))
                {
                    FailWipe($"monument {encounter.Name} {attempt} spawned={spawned}");
                    return;
                }
                NetMessage.SendStrikeNPC(boss, hit);
                matched = true;
            }
        }
        var completed = BagEncounters.Take(bossIndex + 1);
        bool valid = matched && boss == null
            && DownedBossSystem.DownedBosses.SetEquals(completed.Select(e => e.Flag))
            && DownedBossSystem.SectReputation == completed.Sum(e => e.Reputation);
        int expectedTotal = 0;
        int heldMonuments = 0;
        if (!server)
        {
            var drops = Main.item.Where(i => i.active && i.ModItem is CultivationBossBag).ToArray();
            var bags = Main.LocalPlayer.inventory.Where(i => !i.IsAir && i.ModItem is CultivationBossBag).ToArray();
            int current = handoff ? bossAttempt + (role == "Reader0" ? 1 : 0) : bossAttempt > Main.myPlayer ? 2 : 1;
            expectedTotal = bossIndex * 2 + current;
            if (drops.Concat(bags).Sum(i => i.stack) > expectedTotal)
            {
                FailWipe($"extra bag {encounter.Name} {attempt}");
                return;
            }
            if (drops.Length == 1) Main.LocalPlayer.Center = drops[0].Center;
            else if (masterAudit && Main.item.FirstOrDefault(i => i.active && i.type == monument) is Item relic)
                Main.LocalPlayer.Center = relic.Center;
            heldMonuments = Main.LocalPlayer.inventory.Where(i => !i.IsAir && i.type == monument).Sum(i => i.stack);
            valid &= drops.Length == 0 && completed.All(e =>
                bags.Where(i => i.ModItem.Name == e.Name + "Bag").Sum(i => i.stack) == (e == encounter ? current : 2));
        }
        valid &= Main.masterMode == masterAudit && GroundMonuments() == 0;
        matching = valid ? matching + 1 : 0;
        if (matching == 30)
        {
            if (!server && !handoff)
                Report($"Loopback monument {role} {encounter.Name} {attempt} held={heldMonuments}");
            Report($"Loopback defeated {role} {encounter.Name} {attempt} count={bossIndex + 1} bags={expectedTotal} reputation={DownedBossSystem.SectReputation}");
            contactStartLife = contactLoss = contactHitDamage = contactBaseDamage = 0;
            dashPrepared = false;
            dashWarningFrames = dashRecoveryFrames = 0;
            furnaceWarningStrike = furnaceRecoveryStrike = 0;
            if (++bossAttempt == (handoff ? 2 : Attempts.Length))
            {
                bossAttempt = 0;
                if (handoff || ++bossIndex == BagEncounters.Length)
                {
                    if (coreBagAudit) phase = server ? Phase.CoreRoute : Phase.CoreBagOpen;
                    else if (!server && !handoff && File.Exists(Path.Combine(Main.SavePath, "earned-catalog.enabled")))
                    {
                        phase = Phase.Catalog;
                        stable = 0;
                    }
                    else role = null;
                }
            }
            released = credited = matched = false;
            matching = wormTicks = 0;
        }
        else if (wormTicks > 900)
            FailWipe($"{encounter.Name} {attempt} matched={matched} active={boss != null} reputation={DownedBossSystem.SectReputation}");
    }

    private void SampleFurnaceSwings(NPC boss)
    {
        DashWindow window = GetDashWindow(boss);
        int sample = window switch
        {
            DashWindow.Warning => furnaceWarningCount,
            DashWindow.Recovery when furnaceWarningCount == FurnaceSwingPenetration.Length => furnaceRecoveryCount,
            _ => FurnaceSwingPenetration.Length
        };
        if (sample >= FurnaceSwingPenetration.Length) return;
        const int slot = 8;
        Player player = Main.LocalPlayer;
        if (furnaceSampleSword == null)
        {
            if (!player.inventory[slot].IsAir) { FailWipe("furnace swing fixture requires a free hotbar slot"); return; }
            furnaceSampleSword = new Item(Terraria.ID.ItemID.CopperBroadsword) { damage = 60, crit = 0, knockBack = 0 };
            player.inventory[slot] = furnaceSampleSword;
        }
        var tile = boss.Center.ToTileCoordinates();
        var random = Main.rand;
        ref float penetration = ref player.GetArmorPenetration(DamageClass.Melee);
        float previousPenetration = penetration;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1769);
            penetration = FurnaceSwingPenetration[sample];
            boss.immune[player.whoAmI] = 0;
            UseAuditItemOnTile(player, slot, tile.X, tile.Y, boss.Center);
        }
        finally
        {
            Main.rand = random;
            penetration = previousPenetration;
        }
        if (furnaceRecoveryCount == FurnaceSwingPenetration.Length)
        {
            player.inventory[slot] = new Item();
            furnaceSampleSword = null;
        }
    }

    internal void RecordFurnaceSwing(Player player, Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (role != "Reader1" || !FurnaceSwingEncounter || player != Main.LocalPlayer
            || item != furnaceSampleSword || target.ModNPC is not BlackFurnaceIronGolem furnace) return;
        DashWindow window = GetDashWindow(target);
        if (hit.Crit || damageDone <= 0 || damageDone != hit.Damage)
        {
            FailWipe($"unexpected furnace swing crit={hit.Crit} damage={damageDone}");
            return;
        }
        if (window == DashWindow.Warning && furnaceWarningCount < FurnaceSwingPenetration.Length)
            furnaceWarningSwings[furnaceWarningCount++] = damageDone;
        else if (window == DashWindow.Recovery && furnace.ArmorExposed
            && furnaceWarningCount == FurnaceSwingPenetration.Length && furnaceRecoveryCount < FurnaceSwingPenetration.Length)
        {
            furnaceRecoverySwings[furnaceRecoveryCount++] = damageDone;
            if (furnaceRecoveryCount < FurnaceSwingPenetration.Length) return;
            int unmitigated = furnaceWarningSwings[^1];
            for (int sample = 0; sample < FurnaceSwingPenetration.Length; sample++)
            {
                int remainingDefense = target.defense - FurnaceSwingPenetration[sample];
                int warningDamage = unmitigated - System.Math.Max(0, remainingDefense) / 2;
                int recoveryDamage = unmitigated - System.Math.Max(0, remainingDefense - (int)BlackFurnaceIronGolem.RecoveryDefenseReduction) / 2;
                if (furnaceWarningSwings[sample] != warningDamage || furnaceRecoverySwings[sample] != recoveryDamage)
                {
                    FailWipe($"furnace armor penetration mismatch penetration={FurnaceSwingPenetration[sample]} warning={furnaceWarningSwings[sample]} recovery={furnaceRecoverySwings[sample]}");
                    return;
                }
            }
            Report($"Loopback furnace client swings Reader1 warning={string.Join(",", furnaceWarningSwings)} recovery={string.Join(",", furnaceRecoverySwings)}");
        }
        else FailWipe($"unexpected furnace swing window={window} damage={damageDone}");
    }

    private bool SampleFurnaceArmorStrikes(NPC boss, BlackFurnaceIronGolem furnace)
    {
        DashWindow window = GetDashWindow(boss);
        bool warning = window == DashWindow.Warning && furnaceWarningStrike == 0;
        bool recovery = window == DashWindow.Recovery && furnace.ArmorExposed && furnaceRecoveryStrike == 0;
        if (!warning && !recovery) return true;

        const int damage = 60;
        int before = boss.life;
        var hit = boss.CalculateHitInfo(damage, hitDirection: 1);
        boss.StrikeNPC(hit, noPlayerInteraction: true);
        boss.netUpdate = true;
        int loss = before - boss.life;
        if (loss != hit.Damage || boss.playerInteraction[0] || boss.playerInteraction[1])
        {
            FailWipe($"furnace armor sample strike loss={loss} expected={hit.Damage} or changed participation");
            return false;
        }
        if (warning)
        {
            furnaceWarningStrike = loss;
            return true;
        }
        furnaceRecoveryStrike = loss;
        if (furnaceWarningStrike <= 0
            || furnaceRecoveryStrike - furnaceWarningStrike != (int)(BlackFurnaceIronGolem.RecoveryDefenseReduction / 2))
        {
            FailWipe($"furnace armor sample mismatch warning={furnaceWarningStrike} recovery={furnaceRecoveryStrike}");
            return false;
        }
        Report($"Loopback furnace armor strikes server warning={furnaceWarningStrike} recovery={furnaceRecoveryStrike}");
        return true;
    }

    private static DashWindow GetDashWindow(NPC boss)
    {
        if (boss.ModNPC is GardenWarden)
            return boss.ai[0] switch
            {
                3f => DashWindow.Warning,
                4f => DashWindow.Active,
                5f => DashWindow.Recovery,
                _ => DashWindow.Idle
            };
        float elapsed = -boss.ai[1];
        if (elapsed <= 0f) return DashWindow.Idle;
        if (elapsed <= BlackFurnaceIronGolem.ChargeWarningTicks) return DashWindow.Warning;
        return elapsed <= BlackFurnaceIronGolem.ChargeWarningTicks + BlackFurnaceIronGolem.ChargeDashTicks
            ? DashWindow.Active : DashWindow.Recovery;
    }

    private bool SampleDash(NPC boss, string name)
    {
        const int requiredFrames = 10;
        DashWindow window = GetDashWindow(boss);
        Player player = Main.LocalPlayer;
        if (window == DashWindow.Warning && contactLoss == 0)
        {
            if (contactStartLife != 0 && player.statLife != contactStartLife)
            {
                FailWipe($"{name} warning dealt damage while overlapping");
                return false;
            }
            if (contactStartLife == 0)
            {
                player.ConsumedLifeCrystals = 15;
                player.statLife = contactStartLife = 400;
            }
            dashWarningFrames++;
        }
        if (window == DashWindow.Recovery && contactLoss > 0 && dashRecoveryFrames < requiredFrames)
        {
            // Life can change independently of contact, including natural regeneration.
            // The native NPC hit hook rejects any sampled boss hit outside its active dash.
            int cooldownSlot = 0;
            if (boss.ModNPC.CanHitPlayer(player, ref cooldownSlot))
            {
                FailWipe($"{name} recovery allowed contact damage");
                return false;
            }
            player.immune = false;
            player.immuneTime = 0;
            System.Array.Clear(player.hurtCooldowns);
            player.Center = boss.Center;
            player.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            if (++dashRecoveryFrames == requiredFrames)
            {
                if (boss.ModNPC is BlackFurnaceIronGolem furnace && !furnace.ArmorExposed)
                {
                    FailWipe("furnace armor remained closed during recovery");
                    return false;
                }
                Report($"Loopback dash windows Reader0 {name} warning={dashWarningFrames} recovery={dashRecoveryFrames} loss={contactLoss}");
            }
            return false;
        }
        return contactLoss > 0 ? dashRecoveryFrames >= requiredFrames : window is DashWindow.Warning or DashWindow.Active;
    }

    internal void RecordBossContact(Player player, NPC npc, Player.HurtInfo info)
    {
        string sampleBoss = ContactSampleBoss;
        if (sampleBoss == null || player != Main.LocalPlayer || contactStartLife == 0
            || npc.ModNPC?.Name != sampleBoss) return;
        if (DashEncounter && GetDashWindow(npc) != DashWindow.Active)
        {
            FailWipe($"{sampleBoss} contact outside active dash: phase={GetDashWindow(npc)}");
            return;
        }
        if (contactHitDamage != 0) return;
        contactBaseDamage = npc.damage;
        contactHitDamage = info.Damage;
    }

    private void CheckLiveBossScalingMatrix()
    {
        string path = Path.Combine(Main.SavePath, "boss-scaling-players.txt");
        if (!int.TryParse(File.ReadAllText(path), out int expected) || expected is not (1 or 2 or 4))
        {
            FailWipe("invalid live boss scaling player count");
            return;
        }
        var players = Main.player.Take(Main.maxPlayers).Where(player => player.active).ToArray();
        if (players.Length != expected || players.Any(player => player.dead)) return;
        if (++stable < 30) return;
        int originalMode = Main.GameMode;
        try
        {
            for (int mode = 0; mode <= 2; mode++)
            {
                Main.GameMode = mode;
                foreach (var encounter in Encounters)
                {
                    var target = players[0];
                    int type = Mod.Find<ModNPC>(encounter.Name).Type;
                    int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackBossScaling"), (int)target.Center.X + 360,
                        (int)target.Center.Y - 80, type, Target: target.whoAmI);
                    if (slot >= Main.maxNPCs) { FailWipe("live scaling boss spawn"); return; }
                    NPC boss = Main.npc[slot];
                    var reference = new NPC();
                    reference.SetDefaults(type, new NPCSpawnParams { playerCountForMultiplayerDifficultyOverride = expected });
                    boss.active = false;
                    if (boss.life != boss.lifeMax || boss.lifeMax != reference.lifeMax
                        || boss.damage != reference.damage || boss.defense != reference.defense)
                    {
                        FailWipe($"live scaling mismatch {encounter.Name} mode={mode} players={expected}: life={boss.lifeMax} damage={boss.damage} defense={boss.defense}, expected {reference.lifeMax}/{reference.damage}/{reference.defense}");
                        return;
                    }
                    Report($"Loopback scaling matrix {encounter.Name} mode={mode} players={expected} life={boss.lifeMax} damage={boss.damage} defense={boss.defense}");
                }
            }
            Report($"Loopback scaling matrix complete players={expected}");
            role = null;
        }
        finally { Main.GameMode = originalMode; }
    }
}

public sealed class LoopbackBossContactPlayer : ModPlayer
{
    public override void OnHitByNPC(NPC npc, Player.HurtInfo hurtInfo)
    {
        var audit = ModContent.GetInstance<LocalMultiplayerAuditSystem>();
        audit.RecordBossContact(Player, npc, hurtInfo);
        audit.RecordShallowContact(Player, npc, hurtInfo);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordFurnaceSwing(Player, item, target, hit, damageDone);

    public override void OnHitByProjectile(Projectile proj, Player.HurtInfo hurtInfo)
    {
        var audit = ModContent.GetInstance<LocalMultiplayerAuditSystem>();
        audit.RecordFurnaceSlamHit(Player, proj, hurtInfo);
        audit.RecordShallowBatHit(Player, proj, hurtInfo);
    }
}
