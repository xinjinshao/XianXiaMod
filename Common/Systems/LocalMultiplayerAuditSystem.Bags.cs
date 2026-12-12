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
    private int lastNotice, noticeCount, deliveryCount;
    private int coreBagOpenTicks;
    private string coreBagInventory;

    private void CheckCoreBagOpen()
    {
        if (!File.Exists(Path.Combine(Main.SavePath, "core-bag-open.enabled"))) return;
        Item[] inventory = Main.LocalPlayer.inventory;
        int Count<T>() where T : ModItem => inventory.Where(item => item.type == ModContent.ItemType<T>()).Sum(item => item.stack);
        if (coreBagOpenTicks == 0)
        {
            int bagType = ModContent.ItemType<OldHeavenDaoCoreBag>();
            int slot = Array.FindIndex(inventory, item => item.type == bagType && !item.IsAir);
            if (slot < 0 || Count<OldHeavenDaoCoreBag>() != 2 || !Main.mouseItem.IsAir
                || Count<RouteMaterial>() != 0 || Count<DaoSeveringDust>() != 0 || Count<OldHeavenResonator>() != 0)
            {
                FailWipe("Core bag opening started with missing bags or early rewards");
                return;
            }
            RightClickAuditInventorySlot(inventory, slot);
            int dust = Count<DaoSeveringDust>();
            if (Count<OldHeavenDaoCoreBag>() != 1 || Count<RouteMaterial>() != 1 || dust is < 24 or > 44
                || Count<OldHeavenResonator>() != 1 || Count<SilentTabletDecoration>() != 1)
            {
                FailWipe("Core bag opening did not consume one bag and grant one complete reward roll");
                return;
            }
            coreBagInventory = CatalogInventory();
            Report($"Loopback Core bag opened {role} dust={dust} route=1 remaining=1");
        }
        if (CatalogInventory() != coreBagInventory)
        {
            FailWipe("unexpected Core reward change after opening");
            return;
        }
        if (++coreBagOpenTicks == 60)
        {
            Report($"Loopback Core bag stable {role}");
            phase = Phase.CoreRoute;
        }
    }

    public override void Load()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0)
            On_Main.NewText_string_byte_byte_byte += ObserveBagNotice;
    }

    public override void Unload()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0)
            On_Main.NewText_string_byte_byte_byte -= ObserveBagNotice;
    }

    private void ObserveBagNotice(On_Main.orig_NewText_string_byte_byte_byte original, string text, byte r, byte g, byte b)
    {
        original(text, r, g, b);
        if (expectedSupplyNotice != null && text == expectedSupplyNotice && (r, g, b) == (245, 211, 127))
            supplyNoticeCount++;
        if (phase is Phase.CoreRoute or Phase.CoreRouteReload && !Main.gameMenu && coreRouteRequestSent && (r, g, b) == (220, 210, 120)
            && text == Terraria.Localization.Language.GetTextValue("Mods.XianXia.Routes.AlreadyChosen"))
            coreRouteRejected = true;
        if (phase == Phase.Ammo && ammoStep == 4 && role != null && !Main.gameMenu && r == 255 && g == 210 && b == 120)
            ObserveSkillDenial(text);
        if (phase != Phase.Reload || role != "Reader1" || Main.gameMenu) return;
        const string prefix = "Mods.XianXia.BossBags.";
        if (text == Terraria.Localization.Language.GetTextValue(prefix + "Delivered"))
        {
            deliveryCount++;
            Report($"Loopback delivered notice {text}");
        }
        else
        {
            for (int count = 1; count <= 20; count++)
            {
                if (text != Terraria.Localization.Language.GetTextValue(prefix + "Pending", count)) continue;
                noticeCount++;
                if (lastNotice == count) { FailWipe("duplicate pending notice"); return; }
                lastNotice = count;
                Report($"Loopback pending notice {count} {text}");
                break;
            }
        }
    }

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

    private static bool Filler(Item item) => item.type == ItemID.DirtBlock && item.stack == 9999;

    private void ReportQueue(string stage, TagCompound tag)
    {
        var queued = tag.GetList<TagCompound>("pendingBossBagRewards").Select(t => ItemIO.Load(t));
        static string Snapshot(System.Collections.Generic.IEnumerable<Item> items) =>
            string.Join(",", items.Where(i => !i.IsAir && i.ModItem?.Mod.Name == "XianXia")
                .GroupBy(i => (i.type, i.prefix)).OrderBy(g => g.Key.type).ThenBy(g => g.Key.prefix)
                .Select(g => $"{g.Key.type}:{g.Key.prefix}:{g.Sum(i => i.stack)}"));
        Report($"Loopback queue {stage} pending={Snapshot(queued)} carried={Snapshot(Main.LocalPlayer.inventory)}");
    }

    private void CheckReload()
    {
        if (Main.LocalPlayer.dead || Main.LocalPlayer.HasItem(RematchBag))
        {
            FailWipe("dead or bag restored");
            return;
        }
        if (++wormTicks is not (130 or 260)) return;
        var tag = new TagCompound();
        Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>().SaveData(tag);
        int waiting = tag.GetList<TagCompound>("pendingBossBagRewards").Count;
        if (waiting > 0 && (lastNotice != waiting || deliveryCount != 0))
        {
            FailWipe($"pending notice mismatch {lastNotice}/{waiting}");
            return;
        }
        var inventory = Main.LocalPlayer.inventory;
        bool partial = File.Exists(Path.Combine(Main.SavePath, "partial.enabled"));
        bool drained = File.Exists(Path.Combine(Main.SavePath, "drained.enabled"));
        if (!drained && wormTicks == 130)
        {
            if (!tag.ContainsKey("pendingBossBagRewards") || inventory.Take(50).Any(i => i.IsAir))
            {
                FailWipe("expected full inventory with delayed rewards");
                return;
            }
            ReportQueue(partial ? "resumed" : "full", tag);
            int cleared = 0;
            for (int i = 49; i >= 0; i--)
            {
                if (!Filler(inventory[i])) continue;
                inventory[i] = new Item();
                cleared++;
                if (!partial) break;
            }
            if (cleared == 0) FailWipe("no test filler");
            return;
        }
        if (!partial && !drained)
        {
            if (inventory.Take(50).Any(i => i.IsAir) || !tag.ContainsKey("pendingBossBagRewards"))
            {
                FailWipe("expected partial delivery");
                return;
            }
            if (!SaveBagCharacter()) return;
            ReportQueue("partial", tag);
            role = null;
            return;
        }
        if (tag.ContainsKey("pendingBossBagRewards")) { FailWipe("undelivered after reload"); return; }
        if (drained ? noticeCount != 0 || deliveryCount != 0 : noticeCount == 0 || deliveryCount != 1)
        {
            FailWipe($"unexpected notices {noticeCount}/{deliveryCount}");
            return;
        }
        if (!SaveBagCharacter()) return;
        ReportQueue(drained ? "drained" : "recovered", tag);
        Report($"Loopback reload complete totals={string.Join(",", RewardCounts())}");
        role = null;
    }

    private static void RightClickAuditInventorySlot(Item[] inventory, int slot)
    {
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
            try
            {
                if (full)
                    for (int i = 0; i < 50; i++)
                        if (i != slot) inventory[i] = new Item(ItemID.DirtBlock, 9999);
                RightClickAuditInventorySlot(inventory, slot);
            }
            finally
            {
                if (full)
                    for (int i = 0; i < 50; i++)
                        if (i != slot) inventory[i] = original[i];
            }
            if (full)
            {
                var rewards = Main.LocalPlayer.GetModPlayer<BossBagRewardPlayer>();
                var save = new TagCompound();
                rewards.SaveData(save);
                if (!save.ContainsKey("pendingBossBagRewards")) { FailWipe("missing overflow"); return; }
                // Fill only vacant slots in the on-disk fixture. Keep the live run as a control.
                var control = (Item[])inventory.Clone();
                try
                {
                    for (int i = 0; i < 50; i++)
                        if (inventory[i].IsAir) inventory[i] = new Item(ItemID.DirtBlock, 9999);
                    if (!SaveBagCharacter()) return;
                    ReportQueue("saved", save);
                }
                finally
                {
                    Array.Copy(control, inventory, control.Length);
                }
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
