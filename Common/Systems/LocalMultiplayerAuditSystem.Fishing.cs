using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Content.Biomes;
using XianXia.Content.Tiles.Construction;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool fishingCrateSeeded, fishingCrateReady, fishingCrateOpened;
    private bool fishingCrateLockChecked, fishingCrateLockReported, fishingCrateUnlocked;
    private int fishingRewardStableTicks, fishingCrateProgressStep;
    private bool fishingPondPrepared, fishingPondReported, fishingRodUsed;
    private int fishingCastTicks;

    private void CheckFishingCast(bool server)
    {
        int x = Main.spawnTileX, y = Main.spawnTileY;
        const int width = 28, depth = 15, rodSlot = 8, baitSlot = 9;
        const int bankWidth = 10;
        Player angler = Main.player[0];
        bool localAngler = !server && role == "Reader0";
        Vector2 stand = new((x - 4) * 16 + 8, y * 16 - 22);
        if (server && !fishingPondPrepared)
        {
            ushort brick = (ushort)ModContent.TileType<SpiritVeinConstructedTile>();
            for (int dx = -bankWidth; dx <= width; dx++)
            for (int dy = -12; dy <= depth + 1; dy++)
            {
                Tile tile = Main.tile[x + dx, y + dy];
                tile.ClearEverything();
                if (dy == depth + 1 || (dx == width && dy >= 0) || (dx < 0 && dy >= 0))
                    tile.ResetToType(dx < 0 && dy < 4 ? brick : TileID.Stone);
                else if (dy >= 1 && dx >= 0)
                {
                    tile.LiquidType = LiquidID.Water;
                    tile.LiquidAmount = byte.MaxValue;
                }
            }
            NetMessage.SendTileSquare(-1, x - bankWidth, y - 12, bankWidth + width + 1, depth + 14);
            fishingPondPrepared = true;
        }
        if (localAngler)
        {
            angler.Center = stand;
            angler.velocity = Vector2.Zero;
            angler.selectedItem = rodSlot;
            if (!fishingPondPrepared)
            {
                if (!angler.inventory[rodSlot].IsAir || !angler.inventory[baitSlot].IsAir)
                {
                    FailWipe("fishing cast fixture slots are occupied");
                    return;
                }
                angler.inventory[rodSlot] = new Item(ItemID.WoodFishingPole);
                angler.inventory[baitSlot] = new Item(ItemID.Worm, 5);
                fishingPondPrepared = true;
            }
        }
        if (!fishingPondReported && angler.InModBiome<ShallowSpiritVeinsBiome>()
            && angler.inventory[rodSlot].type == ItemID.WoodFishingPole
            && angler.inventory[baitSlot].type == ItemID.Worm
            && Main.tile[x + width / 2, y + 4].LiquidAmount > 0)
        {
            fishingPondReported = true;
            Report($"Loopback fishing pond ready {role}");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "cast-fishing-rod.enabled"))) return;
        int bobberType = angler.inventory[rodSlot].shoot;
        if (localAngler && !fishingRodUsed)
        {
            UseAuditItemOnTile(angler, rodSlot, x + width / 2, y + 4, stand);
            fishingRodUsed = true;
        }
        if (++fishingCastTicks > 240)
        {
            string bobbers = string.Join(";", Main.projectile
                .Where(p => p.active && p.bobber && p.owner == angler.whoAmI)
                .Select(p => $"{p.type}/{p.identity}/{p.Center}/{p.velocity}/wet={p.wet}"));
            FailWipe($"fishing bobber failed to reach pond: aim={x + width / 2},{y + 4} {bobbers}");
            return;
        }
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (!projectile.bobber || projectile.owner != angler.whoAmI || projectile.type != bobberType || !projectile.wet) continue;
            Point landing = projectile.Center.ToTileCoordinates();
            if (landing.X < x || landing.X >= x + width || landing.Y < y || landing.Y > y + depth
                || Main.tile[landing.X, y + 4].LiquidType != LiquidID.Water) continue;
            Report($"Loopback fishing bobber landed {role} identity={projectile.identity}");
            role = null;
            return;
        }
    }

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
