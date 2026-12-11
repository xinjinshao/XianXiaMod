using System;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.ID;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.ExpertRewards;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.TreasureBags;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int[] bagBaseline;

    private int[] RewardCounts()
    {
        int Count<T>() where T : ModItem => Main.LocalPlayer.inventory
            .Where(i => !i.IsAir && i.type == ModContent.ItemType<T>()).Sum(i => i.stack);
        if (jiao) return new[] { Count<TribulationCloudDew>(), Count<ThunderPatternFeather>(),
            Count<LowGradeSpiritStone>(), Count<JiaoStormStride>() };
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

    private bool SaveBagCharacter()
    {
        var file = Main.ActivePlayerFileData;
        if (file.IsCloudSave || file.Player != Main.LocalPlayer || role != "Reader1"
            || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", "Reader1.plr")))
        {
            FailWipe("unexpected overflow save path");
            return false;
        }
        Player.SavePlayer(file);
        return true;
    }

    private void CheckReload()
    {
        if (Main.LocalPlayer.dead || Main.LocalPlayer.HasItem(RematchBag))
        {
            FailWipe("dead or bag restored");
            return;
        }
        if (++wormTicks < 130) return;
        var tag = new TagCompound();
        Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>().SaveData(tag);
        if (tag.ContainsKey("pendingBossBagRewards")) { FailWipe("undelivered after reload"); return; }
        if (!SaveBagCharacter()) return;
        Report($"Loopback reload complete totals={string.Join(",", RewardCounts())}");
        role = null;
    }

    private void CheckBags()
    {
        var inventory = Main.LocalPlayer.inventory;
        int bag = RematchBag;
        int held = inventory.Where(i => i.type == bag).Sum(i => i.stack);
        int[] delta = RewardCounts().Zip(bagBaseline, (now, before) => now - before).ToArray();
        if (!matched)
        {
            if (held != 1 || delta.Any(n => n != 0)) { FailWipe("reward before opening"); return; }
            if (!File.Exists(Path.Combine(Main.SavePath, $"{Encounter}-open.enabled"))) return;
            int slot = Array.FindIndex(inventory, i => i.type == bag && i.stack == 1);
            if (slot < 0 || !Main.mouseItem.IsAir) { FailWipe("invalid bag slot or cursor"); return; }
            // Exercise overflow on one peer without changing the other peer's inventory.
            bool full = jiao && role == "Reader1";
            Item[] original = full ? (Item[])inventory.Clone() : null;
            var input = (Main.mouseRight, Main.mouseRightRelease, Main.stackSplit);
            try
            {
                if (full)
                    for (int i = 0; i < 50; i++)
                        if (i != slot) inventory[i] = new Item(ItemID.DirtBlock, 9999);
                Main.mouseRight = Main.mouseRightRelease = true;
                Main.stackSplit = 0;
                ItemSlot.RightClick(inventory, ItemSlot.Context.InventoryItem, slot);
            }
            finally
            {
                if (full)
                    for (int i = 0; i < 50; i++)
                        if (i != slot) inventory[i] = original[i];
                (Main.mouseRight, Main.mouseRightRelease, Main.stackSplit) = input;
            }
            if (full)
            {
                var rewards = Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>();
                var save = new TagCompound();
                rewards.SaveData(save);
                if (!save.ContainsKey("pendingBossBagRewards")) { FailWipe("missing overflow"); return; }
                if (!SaveBagCharacter()) return;
                Report($"Loopback overflow saved {role} totals={string.Join(",", RewardCounts())}");
            }
            matched = true;
            return;
        }
        if (held != 0 || Main.item.Any(i => i.active && i.type == bag))
        {
            FailWipe("unconsumed or duplicate bag");
            return;
        }
        bool valid = jiao
            ? delta[0] is >= 16 and <= 28 && delta[1] is >= 8 and <= 16
                && delta[2] is >= 8 and <= 16 && delta[3] == 1
            : delta[0] is >= 12 and <= 18 && delta[1] is >= 20 and <= 35
            && delta[2] == 1 && delta[3] is >= 12 and <= 18 && delta[4] == 1;
        if (!valid && stable > 0 || ++wormTicks > 600)
        {
            FailWipe($"bag rewards {string.Join(",", delta)}");
            return;
        }
        if (!valid) return;
        if (++stable == 30) Report($"Loopback {Encounter} opened {role} rewards={string.Join(",", delta)}");
        if (stable >= (jiao ? 125 : 30) && File.Exists(Path.Combine(Main.SavePath, $"{Encounter}-finish.enabled")))
        {
            Report($"Loopback {Encounter} final inventory {role} rewards={string.Join(",", delta)}");
            if (jiao && role == "Reader1")
                Report($"Loopback delivered totals={string.Join(",", RewardCounts())}");
            NextRematch();
        }
    }
}
