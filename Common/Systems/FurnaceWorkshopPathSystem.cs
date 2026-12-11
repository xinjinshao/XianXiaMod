using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Bounded access to an existing dry cavity outside both workshop and proposed tunnel.
public class FurnaceWorkshopPathSystem : ModSystem
{
    internal const int Limit = 40, Height = 6;
    internal readonly List<Rectangle> Paths = new();
    public override void ClearWorld() => Paths.Clear();
    public override void SaveWorldData(TagCompound tag) => tag["furnaceWorkshopPaths"] = Paths.ConvertAll(path => new TagCompound { ["x"] = path.X, ["y"] = path.Y, ["width"] = path.Width });
    public override void LoadWorldData(TagCompound tag)
    {
        Paths.Clear();
        foreach (var entry in tag.GetList<TagCompound>("furnaceWorkshopPaths")) {
            var path = new Rectangle(entry.GetInt("x"), entry.GetInt("y"), entry.GetInt("width"), Height);
            if (Paths.Count < 3 && path.Width >= 5 && path.Width <= Limit && WorldGen.InWorld(path.X,path.Y,12)
                && path.X <= Main.maxTilesX - path.Width - 12 && path.Y <= Main.maxTilesY - Height - 12 && !Paths.Exists(other => other.Intersects(path))) Paths.Add(path);
        }
    }
    internal static Rectangle FindPath(Rectangle hall, StructureMap structures)
    {
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || hall.Width != FurnaceWorkshopSystem.Width || hall.Height != FurnaceWorkshopSystem.Height
            || !WorldGen.InWorld(hall.X,hall.Y,12) || hall.X > Main.maxTilesX - hall.Width - 12 || hall.Y > Main.maxTilesY - hall.Height - 12) return default;
        int floor = hall.Bottom - 4; var allowed = SectRuinHallSystem.NaturalTiles(); allowed[ModContent.TileType<SectRuinBrickTile>()] = false; allowed[ModContent.TileType<FurnaceSlagTile>()] = true;
        Rectangle best = default, unobstructed = default, fallback = default;
        foreach (int direction in new[] { -1, 1 }) {
            int open = 0;
            for (int length = 1; length <= Limit; length++) {
                int x = direction < 0 ? hall.Left - length : hall.Right + length - 1;
                if (!WorldGen.InWorld(x,floor - 5,12) || !WorldGen.InWorld(x,floor,12)) break;
                bool clear = true;
                for (int y = floor - 4; y < floor; y++) clear &= !Main.tile[x,y].HasTile && Main.tile[x,y].LiquidAmount == 0;
                open = clear ? open + 1 : 0;
                if (open < 5) continue;
                var candidate = new Rectangle(direction < 0 ? x : hall.Right, floor - 5, length, Height);
                if (!HasOpenExit(candidate,hall) || !Safe(candidate, structures, allowed)) continue;
                if (!WorldGenerationAccess.HasLevelLanding(candidate, hall))
                {
                    if ((unobstructed.IsEmpty || candidate.Width < unobstructed.Width) && WorldGenerationAccess.HasOuterClearance(candidate, hall))
                        unobstructed = candidate;
                    if (fallback.IsEmpty || candidate.Width < fallback.Width) fallback = candidate;
                    continue;
                }
                if (best.Width == 0 || candidate.Width < best.Width) best = candidate;
                break;
            }
        }
        if (!best.IsEmpty) return best;
        return unobstructed.IsEmpty ? fallback : unobstructed;
    }

    internal static bool TryConnect(Rectangle hall, StructureMap structures, out Rectangle path)
    {
        path = FindPath(hall, structures);
        if (path.Width == 0) return false;
        Rectangle best = path;
        int brick = ModContent.TileType<FurnaceSlagTile>();
        for (int x = best.Left; x < best.Right; x++) for (int y = best.Top; y < best.Bottom; y++) {
            Tile tile = Main.tile[x,y]; tile.HasTile = y == best.Top || y == best.Bottom - 1;
            if (tile.HasTile) tile.TileType = (ushort)brick;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = best.Left; x < best.Right; x++) for (int y = best.Top; y < best.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        if (!WorldGenerationAccess.HasOuterClearance(best, hall))
            TryClearMouth(best, hall, structures);
        TryAddLanding(best, hall, structures);
        structures.AddProtectedStructure(best,2);
        return true;
    }
    // A 20-pixel hitbox overlaps the second cave column by four pixels.
    internal static bool TryClearMouth(Rectangle path, Rectangle room, StructureMap structures)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || !HasOpenWorkshopEntrance(path, room) || !HasOpenExit(path, room)) return false;
        int x = path.Right == room.Left ? path.Left - 2 : path.Right + 1;
        int floor = path.Bottom - 1;
        if (!WorldGen.InWorld(x, floor - 4, 12)) return false;
        Tile roof = Main.tile[x, floor - 4];
        if (roof.LiquidAmount > 0 || (roof.HasTile && TileID.Sets.Falling[roof.TileType])) return false;
        for (int y = floor - 3; y < floor; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.LiquidAmount > 0 || !WorldGenerationProtection.CanChange(x, y, structures)) return false;
            if (tile.HasTile && tile.TileType is not (TileID.Stone or TileID.Dirt or TileID.Mud or TileID.ClayBlock
                or TileID.SnowBlock or TileID.IceBlock or TileID.HardenedSand or TileID.Sandstone or TileID.Ash)) return false;
        }
        for (int y = floor - 3; y < floor; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile) continue;
            tile.HasTile = false;
            tile.Slope = SlopeType.Solid;
            tile.IsHalfBlock = false;
            WorldGen.SquareTileFrame(x, y);
        }
        return true;
    }

    // Only extend the floor inside the tunnel's existing two-tile protection buffer.
    internal static bool TryAddLanding(Rectangle path, Rectangle room, StructureMap structures)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || !HasOpenWorkshopEntrance(path, room) || !HasOpenExit(path, room)) return false;
        return WorldGenerationAccess.TryExtendFloor(path, room, structures, floorOffset: 2, (ushort)ModContent.TileType<FurnaceSlagTile>());
    }

    internal static bool HasOpenWorkshopEntrance(Rectangle path, Rectangle room)
    {
        if (path.Width < 5 || path.Width > Limit || path.Height != Height
            || room.Width != FurnaceWorkshopSystem.Width || room.Height != FurnaceWorkshopSystem.Height) return false;
        int floor = room.Bottom - 4;
        int edge = path.Right == room.Left ? room.Left : path.Left == room.Right ? room.Right - 2 : -1;
        if (edge < 0 || path.Y != floor - 5 || !WorldGen.InWorld(edge, floor - 4, 12)
            || !WorldGen.InWorld(edge + 1, floor, 12)) return false;
        for (int x = edge; x < edge + 2; x++)
            for (int y = floor - 4; y < floor; y++)
                if (Main.tile[x,y].HasTile || Main.tile[x,y].LiquidAmount > 0) return false;
        return true;
    }

    internal static bool HasOpenExit(Rectangle path,Rectangle hall) {
        int x = path.Right == hall.Left ? path.Left - 1 : path.Left == hall.Right ? path.Right : -1;
        int floor = hall.Bottom - 4;
        if (x < 0 || path.Y != floor - 5 || !WorldGen.InWorld(x,floor,12)) return false;
        for (int y = floor - 4; y < floor; y++) if (Main.tile[x,y].HasTile || Main.tile[x,y].LiquidAmount > 0) return false;
        return WorldGenerationAccess.HasDryCavity(x,floor - 2,hall,path);
    }
    private static bool Safe(Rectangle area, StructureMap structures, bool[] allowed)
    {
        if (!structures.CanPlace(area,allowed,2)) return false;
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || (tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType]))) return false;
        }
        return true;
    }
}
