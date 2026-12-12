using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool fishingCrateSeeded, fishingCrateReady, fishingCrateOpened;
    private int fishingRewardStableTicks;

    private void CheckFishingCrateOpening(bool server)
    {
        const int crateSlot = 8;
        Player angler = Main.player[0], observer = Main.player[1];
        int crate = ModContent.ItemType<SpiritVeinFishingCrate>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        bool localAngler = !server && role == "Reader0";
        bool opening = File.Exists(Path.Combine(Main.SavePath, "open-fishing-crate.enabled"));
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
                && Count(angler, gel) == 0 && Count(observer, crate) == 0
                && Count(observer, stone) == 0 && Count(observer, gel) == 0)
            {
                fishingCrateReady = true;
                Report($"Loopback fishing crate ready {role}");
            }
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

        int stones = Count(angler, stone), gels = Count(angler, gel);
        if (Count(angler, crate) != 1 || stones is < CultivationFishingCrate.StoneMin or > CultivationFishingCrate.StoneMax
            || gels is < CultivationFishingCrate.MaterialMin or > CultivationFishingCrate.MaterialMax
            || Count(observer, crate) != 0 || Count(observer, stone) != 0 || Count(observer, gel) != 0)
        {
            fishingRewardStableTicks = 0;
            return;
        }
        if (++fishingRewardStableTicks != 30) return;
        Report($"Loopback fishing crate opened {role} stones={stones} gel={gels}");
        role = null;
    }
}
