using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Content.Items.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditGeneratedStationPlacement(Action<bool, string> check)
    {
        var stations = new[]
        {
            (ModContent.ItemType<EarthClayFurnace>(), 3, 3),
            (ModContent.ItemType<SimpleTalismanTable>(), 3, 2),
            (ModContent.ItemType<StarPatternCauldron>(), 4, 4),
            (ModContent.ItemType<ThunderPatternForge>(), 4, 3),
            (ModContent.ItemType<SectTrialAltar>(), 4, 3),
            (ModContent.ItemType<HeavenFireFurnace>(), 4, 4),
            (ModContent.ItemType<DaoSeveringAltar>(), 5, 3)
        };
        int x = Main.maxTilesX / 2, y = 12, mode = Main.netMode;
        var saved = new AuditTileSnapshot[7, 7];
        for (int dx = 0; dx < 7; dx++)
            for (int dy = 0; dy < 7; dy++)
                saved[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 1, y + dy - 4]);
        var existing = Main.item.Where(item => item.active).ToHashSet();

        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            foreach (var (itemType, width, height) in stations)
            {
                for (int dx = 0; dx < 7; dx++)
                    for (int dy = 0; dy < 7; dy++)
                        Main.tile[x + dx - 1, y + dy - 4].ClearEverything();
                int type = new Item(itemType).createTile;
                var data = TileObjectData.GetTileData(type, 0);
                check(data != null && data.Width == width && data.Height == height && data.CoordinatePadding == 0,
                    $"native generated station {itemType} registers its full sprite footprint");
                WorldGen.PlaceObject(x, y, type);
                check(!Main.tile[x, y].HasTile, $"native generated station {itemType} refuses an unsupported placement");
                for (int dx = 0; dx < width; dx++)
                {
                    Tile ground = Main.tile[x + dx, y + 1];
                    ground.HasTile = true;
                    ground.TileType = TileID.Stone;
                }

                WorldGen.PlaceObject(x, y, type);
                int top = y - height + 1;
                bool Complete(Func<Tile, int, int, bool> test) => Enumerable.Range(0, width).All(dx =>
                    Enumerable.Range(0, height).All(dy => test(Main.tile[x + dx, top + dy], dx, dy)));
                check(Complete((cell, dx, dy) => cell.HasTile && cell.TileType == type
                    && cell.TileFrameX == dx * 16 && cell.TileFrameY == dy * 16),
                    $"native generated station {itemType} places every frame cell on a stone foundation");
                WorldGen.KillTile(x + width - 1, top);
                Item[] drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                check(Complete((cell, _, _) => !cell.HasTile) && drops.Length == 1 && drops[0].type == itemType && drops[0].stack == 1,
                    $"native breaking a generated station {itemType} removes the object and drops one matching item");
                foreach (Item drop in drops) drop.TurnToAir();
            }
        }
        finally
        {
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 7; dy++)
                    saved[dx, dy].Restore(Main.tile[x + dx - 1, y + dy - 4]);
            foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item))) drop.TurnToAir();
            Main.netMode = mode;
        }
    }
}
