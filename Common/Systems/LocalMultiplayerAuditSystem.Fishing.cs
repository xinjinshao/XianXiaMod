using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool fishingCrateSeeded, fishingCrateReady, fishingCrateOpened;
    private bool fishingCrateLockChecked, fishingCrateLockReported, fishingCrateUnlocked;
    private int fishingRewardStableTicks, fishingCrateProgressStep;

    private void CheckFishingCrateOpening(bool server)
    {
        const int crateSlot = 8;
        Player angler = Main.player[0], observer = Main.player[1];
        string root = Main.SavePath;
        bool gated = File.Exists(Path.Combine(root, "fishing-crate-gate.enabled"));
        bool moonbone = File.Exists(Path.Combine(root, "fishing-crate-moonbone.enabled"));
        int crate = moonbone ? ModContent.ItemType<MoonboneFishingCrate>()
            : gated ? ModContent.ItemType<StarAbyssFishingCrate>() : ModContent.ItemType<SpiritVeinFishingCrate>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int material = moonbone ? ModContent.ItemType<ColdMoonDust>()
            : gated ? ModContent.ItemType<StarAbyssMembrane>() : ModContent.ItemType<SpiritGel>();
        bool localAngler = !server && role == "Reader0";
        bool opening = File.Exists(Path.Combine(root, "open-fishing-crate.enabled"));
        static int Count(Player player, int type) => player.inventory.Take(58)
            .Where(item => item.type == type).Sum(item => item.stack);

        if (!opening)
        {
            if (localAngler && !fishingCrateSeeded)
            {
                if (!angler.inventory[crateSlot].IsAir)
                {
                    FailWipe("fishing crate fixture slot is occupied");
                    return;
                }
                angler.inventory[crateSlot] = new Item(crate, 2);
                fishingCrateSeeded = true;
            }
            if (!fishingCrateReady && Count(angler, crate) == 2 && Count(angler, stone) == 0
                && Count(angler, material) == 0 && Count(observer, crate) == 0
                && Count(observer, stone) == 0 && Count(observer, material) == 0)
            {
                if (gated && Main.hardMode)
                {
                    FailWipe("gated fishing crate fixture must start before Hardmode");
                    return;
                }
                fishingCrateReady = true;
                Report($"Loopback fishing crate ready {role}");
            }
            if (gated && fishingCrateReady)
                CheckFishingCrateGate(server, localAngler, angler, observer, crateSlot, crate, stone, material, root, moonbone);
            return;
        }
        if (localAngler && !fishingCrateOpened)
        {
            if (!Main.mouseItem.IsAir || angler.inventory[crateSlot].type != crate || angler.inventory[crateSlot].stack != 2)
            {
                FailWipe("invalid fishing crate stack or cursor");
                return;
            }
            RightClickAuditInventorySlot(angler.inventory, crateSlot);
            if (angler.inventory[crateSlot].type != crate || angler.inventory[crateSlot].stack != 1)
            {
                FailWipe("native fishing crate right-click did not consume exactly one");
                return;
            }
            fishingCrateOpened = true;
        }

        int stones = Count(angler, stone), materials = Count(angler, material);
        if (Count(angler, crate) != 1 || stones is < CultivationFishingCrate.StoneMin or > CultivationFishingCrate.StoneMax
            || materials is < CultivationFishingCrate.MaterialMin or > CultivationFishingCrate.MaterialMax
            || Count(observer, crate) != 0 || Count(observer, stone) != 0 || Count(observer, material) != 0)
        {
            fishingRewardStableTicks = 0;
            return;
        }
        if (++fishingRewardStableTicks != 30) return;
        Report($"Loopback fishing crate opened {role} stones={stones} material={materials}");
        role = null;
    }

    private void CheckFishingCrateGate(bool server, bool localAngler, Player angler, Player observer,
        int slot, int crateType, int stone, int material, string root, bool moonbone)
    {
        if (!File.Exists(Path.Combine(root, "check-locked-fishing-crate.enabled"))) return;
        Item crate = angler.inventory[slot];
        if (localAngler && !fishingCrateLockChecked)
        {
            if (!Main.mouseItem.IsAir || ItemLoader.CanRightClick(crate))
            {
                FailWipe("unexpected cursor or unlocked crate before Hardmode");
                return;
            }
            RightClickAuditInventorySlot(angler.inventory, slot);
            if (Main.mouseItem.type != crateType || Main.mouseItem.stack != 1
                || angler.inventory[slot].type != crateType || angler.inventory[slot].stack != 1)
            {
                FailWipe("locked crate did not split without consumption");
                return;
            }
            var input = (Main.mouseLeft, Main.mouseLeftRelease);
            try
            {
                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(angler.inventory, ItemSlot.Context.InventoryItem, slot);
            }
            finally { (Main.mouseLeft, Main.mouseLeftRelease) = input; }
            if (!Main.mouseItem.IsAir || angler.inventory[slot].stack != 2)
            {
                FailWipe("locked crate was not returned from the cursor");
                return;
            }
            fishingCrateLockChecked = true;
            Report($"Loopback fishing crate split {role}");
        }
        if (!File.Exists(Path.Combine(root, "confirm-locked-fishing-crate.enabled"))) return;
        bool untouched = crate.type == crateType && crate.stack == 2
            && !angler.HasItem(stone) && !angler.HasItem(material) && !observer.HasItem(stone) && !observer.HasItem(material)
            && !Main.item.Any(item => item.active && (item.type == stone || item.type == material));
        if (!fishingCrateLockReported && untouched && !ItemLoader.CanRightClick(crate))
        {
            fishingCrateLockReported = true;
            Report($"Loopback fishing crate locked {role}");
        }
        if (moonbone && fishingCrateLockReported)
        {
            CheckMoonboneFishingGate(server, crate, untouched, root);
            return;
        }
        if (!File.Exists(Path.Combine(root, "unlock-fishing-crate.enabled"))) return;
        if (server && !Main.hardMode)
        {
            Main.hardMode = true;
            NetMessage.SendData(MessageID.WorldData);
        }
        if (fishingCrateUnlocked || crate.type != crateType || !ItemLoader.CanRightClick(crate)) return;
        fishingCrateUnlocked = true;
        Report($"Loopback fishing crate unlocked {role}");
    }

    private void CheckMoonboneFishingGate(bool server, Item crate, bool untouched, string root)
    {
        int step = fishingCrateProgressStep + 1;
        if (step > 4 || !File.Exists(Path.Combine(root, $"fishing-crate-progress-{step}.enabled"))) return;

        var expected = (true, step >= 2, step >= 3, step >= 4);
        var current = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        if (server && current != expected)
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = expected;
            NetMessage.SendData(MessageID.WorldData);
            return;
        }
        if (current != expected || !untouched) return;
        if (ItemLoader.CanRightClick(crate) != (step == 4))
        {
            FailWipe($"incorrect Moonbone crate gate at progress {step}");
            return;
        }
        fishingCrateProgressStep = step;
        Report($"Loopback fishing crate progress {role} step={step}");
    }
}
