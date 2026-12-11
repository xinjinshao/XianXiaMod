using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Items.TreasureBags;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool deathSent;

    private static bool IsWipeNpc(NPC npc) => npc.active && (IsChild(npc)
        || npc.ModNPC is SpiritVeinWyrm or SpiritVeinWyrmBody or SpiritVeinWyrmTail
            or ThunderMarshJiao or ThunderMarshJiaoBody or ThunderMarshJiaoTail);

    private static bool CompleteChain<T>(NPC[] family, int count) where T : ModNPC
    {
        NPC head = family.FirstOrDefault(n => n.ModNPC is T);
        return head != null && head.target == 1 && family.Count(n => n != head && n.target == 1
            && SegmentedWormAI.HasValidLinks(n, out NPC owner) && owner == head) == count;
    }

    private void CheckWipe(bool server)
    {
        if (wormTicks == 0 && !Main.player.Take(2).All(p => p.active && !p.dead && p.statLife > 0)) return;
        if (++wormTicks == 1 && server)
        {
            Player target = Main.player[1];
            foreach (int type in new[] { ModContent.NPCType<SpiritVeinWyrm>(), ModContent.NPCType<ThunderMarshJiao>() })
            {
                int offset = type == ModContent.NPCType<SpiritVeinWyrm>() ? 1300 : -1300;
                int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackWipe"), (int)target.Center.X + offset,
                    (int)target.Center.Y, type, Target: 1);
                if (slot >= Main.maxNPCs) { FailWipe("spawn"); return; }
                NPC boss = Main.npc[slot];
                if (boss.ModNPC is SpiritVeinWyrm) boss.life = boss.lifeMax / 2 - 1;
                boss.netUpdate = true;
            }
        }
        var family = Main.npc.Where(IsWipeNpc).ToArray();
        if (DownedBossSystem.DownedSpiritVeinWyrm || DownedBossSystem.DownedBosses.Contains("spirit_vein_wyrm")
            || DownedBossSystem.DownedBosses.Contains("thunder_marsh_jiao")
            || Main.item.Any(i => i.active && i.ModItem is SpiritVeinWyrmBag or ThunderMarshJiaoBag)
            || Main.player.Take(2).Any(p => p.HasItem(ModContent.ItemType<SpiritVeinWyrmBag>())
                || p.HasItem(ModContent.ItemType<ThunderMarshJiaoBag>())))
        {
            FailWipe("unexpected progression or bag");
            return;
        }
        if (!matched)
        {
            if (CompleteChain<SpiritVeinWyrm>(family, 8) && CompleteChain<ThunderMarshJiao>(family, 14)
                && CheckChildren(1, out string slots) && Main.player.Take(2).All(p => p.active && !p.dead))
            {
                Report($"Loopback wipe ready {role} children={slots}");
                matched = true;
            }
            else if (wormTicks > 300)
            {
                string heads = string.Join(",", family.Where(n => n.ModNPC is SpiritVeinWyrm or ThunderMarshJiao
                    or ShatteredJadeWyrmMinion).Select(n => $"{n.ModNPC.Name}/{n.whoAmI}->{n.target}"));
                FailWipe($"incomplete chains: {family.Length} heads={heads} children={CheckChildren(1, out _)}");
            }
            return;
        }
        // The runner signals both clients only after all three processes see the encounter.
        if (!server && !deathSent && File.Exists(Path.Combine(Main.SavePath, "wipe.enabled")))
        {
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != Main.LocalPlayer
                || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            {
                FailWipe("unexpected character");
                return;
            }
            deathSent = true;
            Main.LocalPlayer.KillMe(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("Loopback wipe")), 9999, 0);
        }
        if (!Main.player.Take(2).All(p => p.active && p.dead)) return;
        if (++matching == 1) Report($"Loopback both dead {role}");
        stable = family.Length == 0 ? stable + 1 : 0;
        if (stable == 15)
        {
            Report($"Loopback wipe cleared {role} ticks={matching}");
            phase = Phase.Rematch;
            stable = wormTicks = 0;
            matched = false;
        }
        else if (matching > 150) FailWipe($"remaining={family.Length}");
    }

    private bool jiao;
    private string Encounter => jiao ? "jiao" : "wyrm";
    private int RematchBag => jiao ? ModContent.ItemType<ThunderMarshJiaoBag>() : ModContent.ItemType<SpiritVeinWyrmBag>();

    private void NextRematch()
    {
        if (jiao) { role = null; return; }
        jiao = true;
        matched = false;
        stable = wormTicks = 0;
        phase = Phase.Rematch;
    }

    private void CheckRematch(bool server)
    {
        Player target = Main.player[1];
        if (!Main.player.Take(2).All(p => p.active && !p.dead && p.statLife > 0))
        {
            if (matched) FailWipe("lost a rematch participant");
            stable = 0;
            return;
        }
        var family = Main.npc.Where(IsWipeNpc).ToArray();
        if (server && jiao && wormTicks == 0 && !File.Exists(Path.Combine(Main.SavePath, "jiao.enabled"))) return;
        int type = jiao ? ModContent.NPCType<ThunderMarshJiao>() : ModContent.NPCType<SpiritVeinWyrm>();
        NPC head = family.FirstOrDefault(n => n.type == type);
        int bag = RematchBag;
        if (++wormTicks == 1 && !jiao) Report($"Loopback revived {role}");
        if (server && wormTicks == 30)
        {
            if (family.Length != 0) { FailWipe("stale chain"); return; }
            int slot = NPC.NewNPC(target.GetSource_Misc("LoopbackRematch"), (int)target.Center.X + 400,
                (int)target.Center.Y, type, Target: 1);
            if (slot >= Main.maxNPCs) { FailWipe("rematch spawn"); return; }
            Main.npc[slot].netUpdate = true;
        }
        if (!matched && head != null)
        {
            if (!server && (jiao ? CompleteChain<ThunderMarshJiao>(family, 14) : CompleteChain<SpiritVeinWyrm>(family, 8)))
            {
                NetMessage.SendStrikeNPC(head, new NPC.HitInfo { Damage = 10, HitDirection = 1 });
                matched = true;
            }
            else if (server && head.playerInteraction[0] && head.playerInteraction[1])
            {
                Report($"Loopback {Encounter} rematch both participants");
                var hit = new NPC.HitInfo { Damage = head.life + 100, HitDirection = 1 };
                head.StrikeNPC(hit, noPlayerInteraction: true);
                NetMessage.SendStrikeNPC(head, hit);
                matched = true;
            }
        }
        int held = server ? 0 : Main.LocalPlayer.inventory.Where(i => i.type == bag).Sum(i => i.stack);
        var drops = Main.item.Where(i => i.active && i.type == bag).ToArray();
        if (!server && held + drops.Sum(i => i.stack) > 1) { FailWipe("duplicate bag"); return; }
        if (!server && drops.Length == 1) Main.LocalPlayer.Center = drops[0].Center;
        bool downed = DownedBossSystem.DownedSpiritVeinWyrm && DownedBossSystem.DownedBosses.Contains("spirit_vein_wyrm")
            && DownedBossSystem.DownedBosses.Contains("thunder_marsh_jiao") == jiao;
        stable = matched && downed && family.Length == 0 && (server || held == 1) ? stable + 1 : 0;
        if (stable == 30)
        {
            Report($"Loopback {Encounter} rematch complete {role} held={held}");
            if (server) NextRematch();
            else BeginBags();
        }
        else if (wormTicks > 600)
            FailWipe($"rematch matched={matched} downed={downed} family={family.Length} held={held} drops={drops.Length}");
    }

    private void FailWipe(string reason)
    {
        Report($"Loopback failure: wipe {role} {reason}");
        role = null;
    }
}
