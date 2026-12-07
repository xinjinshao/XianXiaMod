using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditGeneratedStationPlacement(Action<bool, string> check)
    {
        var placeables = new[]
        {
            (ModContent.ItemType<AlchemyCauldron>(), 2, 2),
            (ModContent.ItemType<ArtifactForge>(), 2, 3),
            (ModContent.ItemType<EarthClayFurnace>(), 3, 3),
            (ModContent.ItemType<SimpleTalismanTable>(), 3, 2),
            (ModContent.ItemType<StarPatternCauldron>(), 4, 4),
            (ModContent.ItemType<ThunderPatternForge>(), 4, 3),
            (ModContent.ItemType<SectTrialAltar>(), 4, 3),
            (ModContent.ItemType<HeavenFireFurnace>(), 4, 4),
            (ModContent.ItemType<DaoSeveringAltar>(), 5, 3),
            (ModContent.ItemType<SwordTabletPlaceable>(), 2, 3),
            (ModContent.ItemType<SingingThunderStonePlaceable>(), 2, 2),
            (ModContent.ItemType<RiftMembranePlaceable>(), 2, 2),
            (ModContent.ItemType<BrokenHeavenTabletPlaceable>(), 2, 4),
            (ModContent.ItemType<ArchiveLightPillarPlaceable>(), 2, 6)
        };
        int x = Main.maxTilesX / 2, y = 12, mode = Main.netMode;
        var saved = new AuditTileSnapshot[7, 9];
        for (int dx = 0; dx < 7; dx++)
            for (int dy = 0; dy < 9; dy++)
                saved[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 1, y + dy - 6]);
        var existing = Main.item.Where(item => item.active).ToHashSet();

        var config = ModContent.GetInstance<XianXiaConfig>();
        bool generationEnabled = config.EnableWorldGeneration;

        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            foreach (var (itemType, width, height) in placeables)
            {
                for (int dx = 0; dx < 7; dx++)
                    for (int dy = 0; dy < 9; dy++)
                        Main.tile[x + dx - 1, y + dy - 6].ClearEverything();
                Item item = new(itemType);
                bool biomeObject = item.ModItem is BiomeObjectItem;
                config.EnableWorldGeneration = generationEnabled && !biomeObject;
                if (biomeObject)
                {
                    int spiritStone = ModContent.ItemType<LowGradeSpiritStone>();
                    var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == itemType);
                    check(recipe.requiredTile.Contains(TileID.WorkBenches) && recipe.Conditions.Count == 1
                        && recipe.requiredItem.Count(ingredient => ingredient.ModItem != null) == 1
                        && recipe.requiredItem.Any(ingredient => ingredient.type == spiritStone && ingredient.stack == 5),
                        $"native old-world biome object {itemType} has a gated workbench recipe using vanilla ingredients and common spirit stones");
                }

                int type = item.createTile;
                ModTile station = TileLoader.GetTile(type);
                int padding = station is AlchemyCauldronTile or ArtifactForgeTile ? 2 : 0;
                var data = TileObjectData.GetTileData(type, 0);
                check(data != null && data.Width == width && data.Height == height && data.CoordinatePadding == padding,
                    $"native world placeable {itemType} registers its full sprite footprint");
                WorldGen.PlaceObject(x, y, type);
                check(!Main.tile[x, y].HasTile, $"native world placeable {itemType} refuses an unsupported placement");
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
                    && cell.TileFrameX == dx * (16 + padding) && cell.TileFrameY == dy * (16 + padding)),
                    $"native world placeable {itemType} places every frame cell on a stone foundation");
                if (padding != 0)
                {
                    check(Complete((cell, dx, dy) =>
                    {
                        int frameWidth = 16, offset = 0, frameHeight = 16;
                        short frameX = cell.TileFrameX, frameY = cell.TileFrameY;
                        station.SetDrawPositions(x + dx, top + dy, ref frameWidth, ref offset, ref frameHeight, ref frameX, ref frameY);
                        return frameX == dx * 16 && frameY == dy * 16
                            && cell.TileFrameX == dx * 18 && cell.TileFrameY == dy * 18;
                    }), $"native station {station.Name} draws every unpadded texture cell without changing stored frame coordinates");
                }
                WorldGen.KillTile(x + width - 1, top);
                Item[] drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                check(Complete((cell, _, _) => !cell.HasTile) && drops.Length == 1 && drops[0].type == itemType && drops[0].stack == 1,
                    $"native breaking a world placeable {itemType} removes the object and drops one matching item");
                foreach (Item drop in drops) drop.TurnToAir();
                if (biomeObject)
                    check(!config.EnableWorldGeneration, "native biome object placement and recovery work with world generation disabled");
            }
        }
        finally
        {
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 9; dy++)
                    saved[dx, dy].Restore(Main.tile[x + dx - 1, y + dy - 6]);
            foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item))) drop.TurnToAir();
            config.EnableWorldGeneration = generationEnabled;
            Main.netMode = mode;
        }
    }
}
