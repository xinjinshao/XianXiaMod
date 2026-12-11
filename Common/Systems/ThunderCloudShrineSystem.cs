using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// New-world landing space inside existing thunder clouds. Loading never rebuilds it.
public class ThunderCloudShrineSystem : ModSystem
{
    internal const int Width = 51, Height = 13, FloorDepth = 3, StoneOffset = 24, SupplyChestOffset = 38;
    internal const int ExteriorDescent = 192;
    internal readonly List<Rectangle> Shrines = new();
    public override void ClearWorld() => Shrines.Clear();

    internal static bool HasExteriorLandingClearance(Rectangle shrine, int column)
    {
        int floor = shrine.Bottom - FloorDepth;
        int top = floor - (ExteriorDescent + 42 + 15) / 16;
        if (column <= shrine.Left || column >= shrine.Right - 1 || !WorldGen.InWorld(column, top, 2))
            return false;
        int cloud = ModContent.TileType<ThunderCloudTile>();
        for (int x = column - 1; x <= column + 1; x++)
        {
            Tile support = Main.tile[x, floor];
            if (!support.HasTile || support.TileType != cloud || support.IsActuated
                || support.IsHalfBlock || support.Slope != SlopeType.Solid)
                return false;
            for (int y = top; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.LiquidAmount > 0)
                    return false;
            }
        }
        return true;
    }
    public override void SaveWorldData(TagCompound tag) => tag["thunderCloudShrines"] = Shrines.ConvertAll(area => new TagCompound { ["x"] = area.X, ["y"] = area.Y });
    public override void LoadWorldData(TagCompound tag)
    {
        Shrines.Clear();
        foreach (TagCompound entry in tag.GetList<TagCompound>("thunderCloudShrines")) {
            var area = new Rectangle(entry.GetInt("x"), entry.GetInt("y"), Width, Height);
            if (Shrines.Count < 3 && WorldGen.InWorld(area.X, area.Y, 12)
                && area.X <= Main.maxTilesX - Width - 12 && area.Y <= Main.maxTilesY - Height - 12
                && !Shrines.Exists(other => other.Intersects(area))) Shrines.Add(area);
        }
    }
    internal void Generate(List<Rectangle> regions)
    {
        Shrines.Clear();
        foreach (Rectangle source in regions) {
            if (Shrines.Count == 3) break;
            Rectangle search = Rectangle.Intersect(new Rectangle(source.X - 24, source.Y - 12, source.Width + 48, source.Height + 24),
                new Rectangle(24, 80, Main.maxTilesX - 48, System.Math.Max(0, (int)Main.worldSurface - 104)));
            bool built = false;
            for (int y = search.Top; y <= search.Bottom - Height && !built; y += 2)
                for (int x = search.Left; x <= search.Right - Width && !built; x += 3) {
                    var area = new Rectangle(x, y, Width, Height);
                    if (TryBuild(area, GenVars.structures))
                    {
                        Shrines.Add(area);
                        TryPlaceSupplyChest(area);
                        built = true;
                    }
                }
        }
        Mod.Logger.Info($"Thunder cloud shrines: {Shrines.Count}/{regions.Count} safely placed.");
    }
    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12)
            return -1;

        int index = StructureSupplyChest.TryPlace(area.Left + SupplyChestOffset, area.Bottom - FloorDepth,
            ModContent.TileType<ThunderCloudTile>());
        if (index < 0)
            return -1;

        Item[] supplies = Main.chest[index].item;
        supplies[0] = new Item(ItemID.FeatherfallPotion, 2);
        supplies[1] = new Item(ItemID.RecallPotion, 2);
        supplies[2] = new Item(ItemID.Rope, 30);
        return index;
    }
    internal static bool TryBuild(Rectangle area, StructureMap structures)
    {
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || area.Y < 80 || area.Bottom > Main.worldSurface - 24
            || !WorldGen.InWorld(area.X, area.Y, 12) || area.X > Main.maxTilesX - Width - 12
            || area.Y > Main.maxTilesY - Height - 12) return false;
        int cloud = ModContent.TileType<ThunderCloudTile>();
        var allowed = new bool[TileLoader.TileCount]; allowed[cloud] = true;
        if (!structures.CanPlace(area, allowed, 2)) return false;
        int existingClouds = 0;
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            // Only our own clouds may be excavated, even if a native sky structure was not reserved.
            if (tile.LiquidAmount > 0 || tile.WallType != WallID.None || WorldGenerationProtection.HasInfrastructure(tile) || (tile.HasTile && tile.TileType != cloud)) return false;
            if (area.Contains(x,y) && tile.HasTile) existingClouds++;
        }
        if (existingClouds < 20) return false;
        int floor = area.Bottom - FloorDepth;
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) {
            Tile tile = Main.tile[x,y]; tile.HasTile = y >= floor;
            if (tile.HasTile) tile.TileType = (ushort)cloud;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        structures.AddProtectedStructure(area, 2);
        return true;
    }
    internal static bool IsPlannedStone(int x, int groundY)
    {
        foreach (Rectangle area in ModContent.GetInstance<ThunderCloudShrineSystem>().Shrines)
            if (x == area.Left + StoneOffset && groundY == area.Bottom - FloorDepth) return true;
        return false;
    }
    internal static bool StoneIntact(Rectangle area)
    {
        int stone = ModContent.TileType<SingingThunderStoneTile>(), floor = area.Bottom - FloorDepth;
        for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) {
            Tile tile = Main.tile[area.X + StoneOffset + dx, floor - 2 + dy];
            if (!tile.HasTile || tile.TileType != stone || tile.TileFrameX != dx * 16 || tile.TileFrameY != dy * 16) return false;
        }
        return true;
    }
}
