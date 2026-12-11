using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Keep a real dry cave reachable beyond the finished tunnel's roof and floor.
public class SectRuinPathSystem : ModSystem
{
    internal const int Limit = 48, Height = 7;
    internal readonly List<Rectangle> Paths = new();
    public override void ClearWorld() => Paths.Clear();
    public override void SaveWorldData(TagCompound tag) => tag["sectRuinPaths"] = Paths.ConvertAll(path => new TagCompound { ["x"] = path.X, ["y"] = path.Y, ["width"] = path.Width });
    public override void LoadWorldData(TagCompound tag)
    {
        Paths.Clear();
        foreach (var entry in tag.GetList<TagCompound>("sectRuinPaths")) {
            var path = new Rectangle(entry.GetInt("x"), entry.GetInt("y"), entry.GetInt("width"), Height);
            if (Paths.Count < 2 && path.Width >= 5 && path.Width <= Limit && WorldGen.InWorld(path.X,path.Y,12)
                && path.X <= Main.maxTilesX - path.Width - 12 && path.Y <= Main.maxTilesY - Height - 12
                && !Paths.Exists(other => other.Intersects(path))) Paths.Add(path);
        }
    }
    internal static bool TryConnect(Rectangle hall, StructureMap structures, out Rectangle path)
        => TryConnect(hall, structures, out path, out _);

    internal enum ConnectionFailure { None, InvalidContext, NoDryCave, UnsafeApproach }

    internal static bool TryConnect(Rectangle hall, StructureMap structures, out Rectangle path, out ConnectionFailure failure)
    {
        if (!TryFindConnection(hall, structures, out path, out failure)) return false;
        int brick = ModContent.TileType<SectRuinBrickTile>();
        for (int x = path.Left; x < path.Right; x++) for (int y = path.Top; y < path.Bottom; y++) {
            Tile tile = Main.tile[x,y]; tile.HasTile = y == path.Top || y == path.Bottom - 1;
            if (tile.HasTile) tile.TileType = (ushort)brick;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = path.Left; x < path.Right; x++) for (int y = path.Top; y < path.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        structures.AddProtectedStructure(path,2);
        return true;
    }

    internal static bool TryFindConnection(Rectangle hall, StructureMap structures, out Rectangle path, out ConnectionFailure failure)
    {
        path = default;
        failure = ConnectionFailure.InvalidContext;
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || hall.Width != SectRuinHallSystem.Width || hall.Height != SectRuinHallSystem.Height
            || !WorldGen.InWorld(hall.X,hall.Y,12) || hall.X > Main.maxTilesX - hall.Width - 12 || hall.Y > Main.maxTilesY - hall.Height - 12) return false;
        int floor = hall.Bottom - 3; var allowed = SectRuinHallSystem.NaturalTiles();
        Rectangle best = default, fallback = default;
        failure = ConnectionFailure.NoDryCave;
        foreach (int direction in new[] { -1, 1 }) {
            for (int length = 5; length <= Limit; length++) {
                int x = direction < 0 ? hall.Left - length : hall.Right + length - 1;
                if (!WorldGen.InWorld(x,floor - 6,12) || !WorldGen.InWorld(x,floor,12)) break;
                var candidate = new Rectangle(direction < 0 ? x : hall.Right, floor - 6, length, Height);
                // Verify the cave outside the finished tunnel footprint.
                if (!HasOpenExit(candidate, hall)) continue;
                if (!Safe(candidate, structures, allowed)) {
                    failure = ConnectionFailure.UnsafeApproach;
                    continue;
                }
                if (!WorldGenerationAccess.HasLevelLanding(candidate, hall))
                {
                    if (fallback.IsEmpty || candidate.Width < fallback.Width) fallback = candidate;
                    continue;
                }
                if (best.Width == 0 || candidate.Width < best.Width) best = candidate;
                break;
            }
        }
        if (best.IsEmpty) best = fallback;
        if (best.Width == 0) return false;
        path = best;
        failure = ConnectionFailure.None;
        return true;
    }
    internal static bool HasOpenHallEntrance(Rectangle path, Rectangle hall)
    {
        if (path.Width < 5 || path.Width > Limit || path.Height != Height
            || hall.Width != SectRuinHallSystem.Width || hall.Height != SectRuinHallSystem.Height) return false;
        int floor = hall.Bottom - 3;
        int edge = path.Right == hall.Left ? hall.Left : path.Left == hall.Right ? hall.Right - 2 : -1;
        if (edge < 0 || path.Y != floor - 6 || !WorldGen.InWorld(edge, floor - 5, 12)
            || !WorldGen.InWorld(edge + 1, floor, 12)) return false;
        for (int x = edge; x < edge + 2; x++)
            for (int y = floor - 5; y < floor; y++)
                if (Main.tile[x,y].HasTile || Main.tile[x,y].LiquidAmount > 0) return false;
        return true;
    }

    internal static bool HasOpenEntranceApproach(Rectangle hall, bool left)
    {
        int floor = hall.Bottom - 3;
        int firstColumn = left ? hall.Left - 2 : hall.Right - 2;
        if (!WorldGen.InWorld(firstColumn, floor - 5, 12)
            || !WorldGen.InWorld(firstColumn + 3, floor - 1, 12)) return false;
        for (int x = firstColumn; x < firstColumn + 4; x++)
        for (int y = floor - 5; y < floor; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasTile || tile.LiquidAmount > 0) return false;
        }
        return true;
    }

    internal static bool HasClearEntranceSweep(Rectangle hall, bool left)
        => HasOpenEntranceApproach(hall, left) && WorldGenerationAccess.HasHorizontalClearance(hall, hall.Bottom - 3, left);

    internal static bool HasOpenExit(Rectangle path, Rectangle hall)
    {
        if (path.Width < 5 || path.Width > Limit || path.Height != Height
            || hall.Width != SectRuinHallSystem.Width || hall.Height != SectRuinHallSystem.Height) return false;
        int floor = hall.Bottom - 3;
        int x = path.Right == hall.Left ? path.Left - 1 : path.Left == hall.Right ? path.Right : -1;
        if (x < 0 || path.Y != floor - 6 || !WorldGen.InWorld(x, floor - 5, 12)
            || !WorldGen.InWorld(x, floor, 12)) return false;
        for (int y = floor - 5; y < floor; y++)
            if (Main.tile[x,y].HasTile || Main.tile[x,y].LiquidAmount > 0) return false;
        return HasCavity(x, floor - 3, hall, path);
    }
    private static bool HasCavity(int x, int y, Rectangle hall, Rectangle path)
    {
        var pending = new Queue<Point>(); var visited = new HashSet<Point>(); pending.Enqueue(new Point(x,y));
        while (pending.Count > 0 && visited.Count < 80) {
            Point point = pending.Dequeue();
            if (System.Math.Abs(point.X - x) > 24 || System.Math.Abs(point.Y - y) > 24 || hall.Contains(point) || path.Contains(point)
                || !WorldGen.InWorld(point.X,point.Y,12) || Main.tile[point.X,point.Y].HasTile || Main.tile[point.X,point.Y].LiquidAmount > 0
                || !visited.Add(point)) continue;
            pending.Enqueue(new Point(point.X - 1,point.Y)); pending.Enqueue(new Point(point.X + 1,point.Y));
            pending.Enqueue(new Point(point.X,point.Y - 1)); pending.Enqueue(new Point(point.X,point.Y + 1));
        }
        return visited.Count >= 80;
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
