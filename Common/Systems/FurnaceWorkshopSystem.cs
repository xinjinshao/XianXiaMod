using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;
namespace XianXia.Common.Systems;
// New-world exploration space; persisted bounds are descriptive and never refill or repair terrain.
public class FurnaceWorkshopSystem : ModSystem {
    internal const int Width = 35, Height = 17, SupplyChestOffset = 16;
    internal readonly List<Rectangle> Workshops = new();
    public override void ClearWorld() => Workshops.Clear();
    public override void SaveWorldData(TagCompound tag) => tag["furnaceWorkshops"] = Workshops.ConvertAll(r => new TagCompound { ["x"] = r.X, ["y"] = r.Y });
    public override void LoadWorldData(TagCompound tag) {
        Workshops.Clear();
        foreach (var entry in tag.GetList<TagCompound>("furnaceWorkshops")) {
            var area = new Rectangle(entry.GetInt("x"),entry.GetInt("y"),Width,Height);
            if (Workshops.Count < 3 && WorldGen.InWorld(area.X,area.Y,12) && area.X <= Main.maxTilesX - Width - 12 && area.Y <= Main.maxTilesY - Height - 12 && !Workshops.Exists(existing => existing.Intersects(area))) Workshops.Add(area);
        }
    }
    internal void Generate(List<Rectangle> regions) {
        Workshops.Clear(); ModContent.GetInstance<FurnaceWorkshopPathSystem>().Paths.Clear();
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration) return;
        foreach (var source in regions) {
            if (Workshops.Count == 3) break;
            var region = Rectangle.Intersect(new Rectangle(source.X - 40,source.Y - 20,source.Width + 80,source.Height + 40),
                new Rectangle(12,(int)Main.rockLayer,Main.maxTilesX - 24,Main.maxTilesY - 260 - (int)Main.rockLayer));
            Rectangle fallback = default, connected = default;
            Rectangle selected = default;
            // Preserve the original sampling order, then try the skipped cave floor heights.
            for (int offset = 0; offset < 3 && selected.IsEmpty; offset++)
            for (int y = region.Top + offset; y <= region.Bottom - Height && selected.IsEmpty; y += 3)
            for (int x = region.Left; x <= region.Right - Width && selected.IsEmpty; x += 3)
            {
                var area = new Rectangle(x, y, Width, Height);
                if (!CanBuild(area, GenVars.structures)) continue;
                if (fallback.IsEmpty) fallback = area;
                var approach = FurnaceWorkshopPathSystem.FindPath(area, GenVars.structures);
                if (approach.IsEmpty) continue;
                if (connected.IsEmpty) connected = area;
                if (WorldGenerationAccess.HasLevelLanding(approach, area)) selected = area;
            }

            if (selected.IsEmpty) selected = connected.IsEmpty ? fallback : connected;
            if (selected.IsEmpty || !TryBuild(selected, GenVars.structures, registerProtection: false)) continue;
            Workshops.Add(selected);
            if (FurnaceWorkshopPathSystem.TryConnect(selected, GenVars.structures, out Rectangle path))
                ModContent.GetInstance<FurnaceWorkshopPathSystem>().Paths.Add(path);
            GenVars.structures.AddProtectedStructure(selected, 2);
        }
        Mod.Logger.Info($"Furnace workshops: {Workshops.Count}/{regions.Count} safely placed.");
    }
    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12
            || !StationsIntact(area)) return -1;
        int index = StructureSupplyChest.TryPlace(area.Left + SupplyChestOffset, area.Bottom - 4,
            ModContent.TileType<FurnaceSlagTile>());
        if (index < 0) return -1;

        Item[] items = Main.chest[index].item;
        items[0] = new Item(ItemID.IronOre, 9);
        items[1] = new Item(ItemID.Wood, 10);
        items[2] = new Item(ItemID.RecallPotion);
        return index;
    }

    internal static bool StationsIntact(Rectangle area) {
        int floor = area.Bottom - 4;
        for (int dx = 0; dx < 3; dx++) for (int dy = 0; dy < 2; dy++) {
            Tile tile = Main.tile[area.Left + 8 + dx,floor - 2 + dy];
            if (!tile.HasTile || tile.TileType != TileID.Furnaces || tile.TileFrameX != dx * 18 || tile.TileFrameY != dy * 18) return false;
        }
        for (int dx = 0; dx < 2; dx++) {
            Tile tile = Main.tile[area.Left + 24 + dx,floor - 1];
            if (!tile.HasTile || tile.TileType != TileID.Anvils || tile.TileFrameX != dx * 18 || tile.TileFrameY != 0) return false;
        }
        return true;
    }
    internal static bool HasOpenEntranceApproach(Rectangle area, bool left)
    {
        int floor = area.Bottom - 4;
        int firstColumn = left ? area.Left - 2 : area.Right - 2;
        if (!WorldGen.InWorld(firstColumn, floor - 4, 12)
            || !WorldGen.InWorld(firstColumn + 3, floor - 1, 12)) return false;
        for (int x = firstColumn; x < firstColumn + 4; x++)
        for (int y = floor - 4; y < floor; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasTile || tile.LiquidAmount > 0) return false;
        }
        return true;
    }

    internal static bool HasClearEntranceSweep(Rectangle area, bool left)
        => HasOpenEntranceApproach(area, left) && WorldGenerationAccess.CanWalkToCenter(area, area.Bottom - 4, left);

    internal static bool IsSlag(int x,int y) => y < 2 || y >= Height - 4 || ((x < 2 || x >= Width - 2) && y < Height - 8);
    private static bool CanBuild(Rectangle area, StructureMap structures) {
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.X,area.Y,12)
            || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12) return false;
        var allowed = SectRuinHallSystem.NaturalTiles(); allowed[ModContent.TileType<SectRuinBrickTile>()] = false;
        allowed[ModContent.TileType<FurnaceSlagTile>()] = true;
        if (!structures.CanPlace(area,allowed,2)) return false;
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType])) return false;
        }
        return true;
    }

    internal static bool TryBuild(Rectangle area,StructureMap structures,bool registerProtection = true) {
        if (!CanBuild(area, structures)) return false;
        int slag = ModContent.TileType<FurnaceSlagTile>();
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.HasTile = IsSlag(x,y);
            if (tile.HasTile) tile.TileType = (ushort)slag;
            tile.IsHalfBlock = false; tile.Slope = SlopeType.Solid; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        int floor = area.Bottom - 4;
        WorldGen.PlaceObject(area.Left + 9,floor - 1,TileID.Furnaces,mute:true);
        WorldGen.PlaceObject(area.Left + 24,floor - 1,TileID.Anvils,mute:true);
        if (registerProtection) structures.AddProtectedStructure(area,2);
        return true;
    }
}
