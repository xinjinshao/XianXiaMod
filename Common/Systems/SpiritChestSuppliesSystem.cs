using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

// Supplement existing exploration loot without replacing vanilla or other-mod items.
public class SpiritChestSuppliesSystem : ModSystem
{
    internal const int StoneMin = 4, StoneMax = 8;
    private bool completed;
    public override void ClearWorld() => completed = false;

    internal static bool IsEligibleGoldChest(Chest chest)
    {
        if (chest?.item == null || chest.x < 0 || chest.x >= Main.maxTilesX - 1
            || chest.y < 0 || chest.y < Main.worldSurface || chest.y >= Main.maxTilesY - 200) return false;
        for (int column = 0; column < 2; column++)
            for (int row = 0; row < 2; row++) {
                Tile tile = Main.tile[chest.x + column,chest.y + row];
                if (!tile.HasTile || tile.TileType != TileID.Containers
                    || tile.TileFrameX != 36 + column * 18 || tile.TileFrameY != row * 18) return false;
            }
        return true;
    }
    // Chest sampling has its own world-seeded stream so structure placement cannot advance it.
    internal void GenerateWorldSupplies(int worldSeed) => GenerateSupplies(new UnifiedRandom(worldSeed ^ 0x53A74C19));

    internal void GenerateSupplies(UnifiedRandom random)
    {
        if (completed || Main.netMode == NetmodeID.MultiplayerClient || Main.chest == null
            || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration) return;
        completed = true;
        int candidates = 0, limit = Math.Max(1, Main.maxTilesX / 420);
        var selected = new List<(Chest Chest, int Slot)>();
        var visited = new HashSet<(int X, int Y)>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        foreach (Chest chest in Main.chest) {
            // Only intact, unlocked vanilla gold chests (style 1), including all four frames.
            if (!IsEligibleGoldChest(chest) || !visited.Add((chest.x, chest.y))) continue;
            int free = -1; bool supplied = false;
            for (int slot = 0; slot < chest.item.Length; slot++) {
                Item item = chest.item[slot];
                if (item != null && item.type == stone && !item.IsAir) supplied = true;
                if (free < 0 && (item == null || item.IsAir)) free = slot;
            }
            if (supplied || free < 0 || !random.NextBool(4)) continue;
            // Reservoir sampling gives later candidates the same retention chance as earlier ones.
            candidates++;
            if (selected.Count < limit) selected.Add((chest, free));
            else {
                int replacement = random.Next(candidates);
                if (replacement < limit) selected[replacement] = (chest, free);
            }
        }
        foreach (var destination in selected) {
            var supply = new Item(); supply.SetDefaults(stone); supply.stack = random.Next(StoneMin, StoneMax + 1);
            destination.Chest.item[destination.Slot] = supply;
        }
    }
}
