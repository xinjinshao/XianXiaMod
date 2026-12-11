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
            else if (wormTicks > 300) FailWipe($"incomplete chains: {family.Length}");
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
            role = null;
        }
        else if (matching > 150) FailWipe($"remaining={family.Length}");
    }

    private void FailWipe(string reason)
    {
        Report($"Loopback failure: wipe {role} {reason}");
        role = null;
    }
}
