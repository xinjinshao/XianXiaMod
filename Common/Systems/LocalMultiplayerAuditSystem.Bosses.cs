using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Items;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int bossIndex;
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

    private void CheckBosses(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead))
        {
            if (stable > 0 || bossIndex > 0) FailWipe("boss test lost participant");
            return;
        }
        if (stable < 30)
        {
            if (++stable == 30)
            {
                if (!Main.expertMode || DownedBossSystem.DownedBosses.Count != 0 || DownedBossSystem.SectReputation != 0
                    || (!server && Main.LocalPlayer.inventory.Any(i => i.ModItem is CultivationBossBag)))
                {
                    FailWipe("unclean boss fixture");
                    return;
                }
                Report($"Loopback bosses ready {role}");
            }
            return;
        }
        var encounter = Encounters[bossIndex];
        if (server && wormTicks == 0 && !File.Exists(Path.Combine(Main.SavePath, encounter.Name + ".enabled"))) return;
        int type = Mod.Find<ModNPC>(encounter.Name).Type;
        if (++wormTicks == 1 && server)
        {
            Player target = Main.player[1];
            int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackBosses"), (int)target.Center.X + 360,
                (int)target.Center.Y - 80, type, Target: 1);
            if (slot >= Main.maxNPCs) { FailWipe("boss spawn"); return; }
            Main.npc[slot].netUpdate = true;
        }
        NPC boss = Main.npc.FirstOrDefault(n => n.active && n.type == type);
        if (boss != null && !matched && !boss.dontTakeDamage && !boss.immortal)
        {
            if (!server)
            {
                NetMessage.SendStrikeNPC(boss, new NPC.HitInfo { Damage = 10, HitDirection = 1 });
                matched = true;
            }
            else if (boss.playerInteraction[0] && boss.playerInteraction[1])
            {
                var hit = new NPC.HitInfo { Damage = boss.life + 100, HitDirection = 1 };
                boss.StrikeNPC(hit, noPlayerInteraction: true);
                NetMessage.SendStrikeNPC(boss, hit);
                matched = true;
            }
        }
        var completed = Encounters.Take(bossIndex + 1);
        bool valid = matched && boss == null && DownedBossSystem.DownedSpiritVeinWyrm
            && DownedBossSystem.DownedBosses.SetEquals(completed.Select(e => e.Flag))
            && DownedBossSystem.SectReputation == completed.Sum(e => e.Reputation);
        if (!server)
        {
            var drops = Main.item.Where(i => i.active && i.ModItem is CultivationBossBag).ToArray();
            var bags = Main.LocalPlayer.inventory.Where(i => !i.IsAir && i.ModItem is CultivationBossBag).ToArray();
            if (drops.Concat(bags).Sum(i => i.stack) > bossIndex + 1) { FailWipe("duplicate bag"); return; }
            if (drops.Length == 1) Main.LocalPlayer.Center = drops[0].Center;
            valid &= drops.Length == 0 && completed.All(e => bags.Count(i => i.ModItem.Name == e.Name + "Bag" && i.stack == 1) == 1);
        }
        matching = valid ? matching + 1 : 0;
        if (matching == 30)
        {
            Report($"Loopback defeated {role} {encounter.Name} count={bossIndex + 1} reputation={DownedBossSystem.SectReputation}");
            if (++bossIndex == Encounters.Length) role = null;
            matched = false;
            matching = wormTicks = 0;
        }
        else if (wormTicks > 900)
            FailWipe($"{encounter.Name} matched={matched} active={boss != null} reputation={DownedBossSystem.SectReputation}");
    }
}
