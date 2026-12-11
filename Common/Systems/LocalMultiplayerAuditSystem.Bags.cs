using System;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.ExpertRewards;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.TreasureBags;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int[] bagBaseline;

    private static int[] RewardCounts()
    {
        int Count<T>() where T : ModItem => Main.LocalPlayer.inventory
            .Where(i => !i.IsAir && i.type == ModContent.ItemType<T>()).Sum(i => i.stack);
        return new[] { Count<LowGradeSpiritStone>(), Count<SpiritGel>(), Count<LowGradeSpiritCore>(),
            Count<SpiritVeinScale>(), Count<VeinCoilCharm>() };
    }

    private void BeginBags()
    {
        phase = Phase.Bags;
        stable = wormTicks = 0;
        matched = false;
        bagBaseline = RewardCounts();
    }

    private void CheckBags()
    {
        var inventory = Main.LocalPlayer.inventory;
        int bag = ModContent.ItemType<SpiritVeinWyrmBag>();
        int held = inventory.Where(i => i.type == bag).Sum(i => i.stack);
        int[] delta = RewardCounts().Zip(bagBaseline, (now, before) => now - before).ToArray();
        if (!matched)
        {
            if (held != 1 || delta.Any(n => n != 0)) { FailWipe("reward before opening"); return; }
            if (!File.Exists(Path.Combine(Main.SavePath, "open.enabled"))) return;
            int slot = Array.FindIndex(inventory, i => i.type == bag && i.stack == 1);
            if (slot < 0 || !Main.mouseItem.IsAir) { FailWipe("invalid bag slot or cursor"); return; }
            var input = (Main.mouseRight, Main.mouseRightRelease, Main.stackSplit);
            try
            {
                Main.mouseRight = Main.mouseRightRelease = true;
                Main.stackSplit = 0;
                ItemSlot.RightClick(inventory, ItemSlot.Context.InventoryItem, slot);
            }
            finally
            {
                (Main.mouseRight, Main.mouseRightRelease, Main.stackSplit) = input;
            }
            matched = true;
            return;
        }
        if (held != 0 || Main.item.Any(i => i.active && i.type == bag))
        {
            FailWipe("unconsumed or duplicate bag");
            return;
        }
        bool valid = delta[0] is >= 12 and <= 18 && delta[1] is >= 20 and <= 35
            && delta[2] == 1 && delta[3] is >= 12 and <= 18 && delta[4] == 1;
        if (!valid && stable > 0 || ++wormTicks > 600)
        {
            FailWipe($"bag rewards {string.Join(",", delta)}");
            return;
        }
        if (!valid) return;
        if (++stable == 30) Report($"Loopback opened {role} rewards={string.Join(",", delta)}");
        if (stable >= 30 && File.Exists(Path.Combine(Main.SavePath, "finish.enabled")))
        {
            Report($"Loopback final inventory {role} rewards={string.Join(",", delta)}");
            role = null;
        }
    }
}
