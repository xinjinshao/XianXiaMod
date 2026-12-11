using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace XianXia.Common.Systems;

internal static class WorldGenerationAccess
{
    internal static bool HasHorizontalClearance(Rectangle area, int floor, bool left)
        => HasHorizontalClearance((left ? area.Left - 1 : area.Right + 1) * 16, area.Center.X * 16, floor);

    internal static bool HasPathClearance(Rectangle path)
        => HasHorizontalClearance(path.Left * 16 + 8, path.Right * 16 - 8, path.Bottom - 1);

    // Workstations can support a landing without blocking a player walking past them.
    internal static bool CanWalkToCenter(Rectangle area, int floor, bool left, bool requireFooting = false)
        => CanWalkHorizontally((left ? area.Left - 1 : area.Right + 1) * 16, area.Center.X * 16, floor, requireFooting);

    internal static bool HasLevelLanding(Rectangle path, Rectangle room)
    {
        bool left = path.Right == room.Left;
        int edge = left ? path.Left - 1 : path.Right;
        int outward = left ? -1 : 1;
        int floor = path.Bottom - 1;
        return HasOuterClearance(path, room) && GetDryExitDrop(edge, floor, outward, 0) == 0;
    }

    internal static bool HasOuterClearance(Rectangle path, Rectangle room)
    {
        bool left = path.Right == room.Left;
        int edge = left ? path.Left - 1 : path.Right;
        int outward = left ? -1 : 1;
        int floor = path.Bottom - 1;
        if (!WorldGen.InWorld(edge + outward, floor - 3, 12)) return false;
        // The trailing four pixels of the player extend into the second cave column.
        for (int y = floor - 3; y < floor; y++)
        {
            Tile tile = Main.tile[edge + outward, y];
            if (tile.HasTile || tile.LiquidAmount > 0) return false;
        }
        return true;
    }

    internal static bool HasCavityToCenterClearance(Rectangle path, Rectangle room, bool requireFooting = false)
    {
        bool left = path.Right == room.Left;
        if ((!left && path.Left != room.Right) || path.Top != room.Bottom - 9
            || path.Height is not (6 or 7) || path.Width < 5 || room.Width <= 0) return false;
        // The entire player hitbox starts outside the tunnel, including its trailing edge.
        return CanWalkFromEdge(left ? path.Left : path.Right, left, room.Center.X, path.Bottom - 1, requireFooting);
    }

    internal static bool CanWalkFromEdge(int edge, bool left, int center, int floor, bool requireFooting = true)
    {
        int start = edge * 16 + (left ? -PlayerWidth / 2 : PlayerWidth / 2);
        return CanWalkHorizontally(start, center * 16, floor, requireFooting);
    }

    private const int PlayerWidth = 20;
    private static bool CanWalkHorizontally(int start, int end, int floor, bool requireFooting = false)
    {
        const int width = PlayerWidth, height = 42;
        int direction = start < end ? 1 : -1;
        var step = new Vector2(direction, 0);
        for (int x = start; ; x += direction)
        {
            var position = new Vector2(x - width / 2, floor * 16 - height);
            if (Collision.SolidCollision(position, width, height)) return false;
            if (requireFooting && Collision.TileCollision(position, Vector2.UnitY, width, height).Y != 0f)
                return false;
            if (x == end) return true;
            if (Collision.TileCollision(position, step, width, height) != step) return false;
        }
    }

    private static bool HasHorizontalClearance(int start, int end, int floor)
    {
        const int playerWidth = 20, playerHeight = 42;
        int top = floor * 16 - playerHeight;
        for (int centerX = System.Math.Min(start, end); centerX <= System.Math.Max(start, end); centerX++)
        {
            if (Collision.SolidCollision(new Vector2(centerX - playerWidth / 2, top), playerWidth, playerHeight, true))
                return false;
        }
        return true;
    }

    internal static Rectangle FindDrySideConnector(Rectangle area, int floor, int minimumWidth, int maximumWidth,
        StructureMap structures, bool[] allowed, int maximumExitDrop = 0, bool[] exteriorTiles = null, bool requireOuterClearance = false,
        bool requireDrop = false)
    {
        for (int width = minimumWidth; width <= maximumWidth; width++)
        foreach (bool left in new[] { true, false })
        {
            int entrance = left ? area.Left : area.Right;
            int exit = entrance + (left ? -width - 1 : width);
            if (!WorldGen.InWorld(exit, floor - 4, 14) || !WorldGen.InWorld(exit, floor, 14))
                continue;

            var path = new Rectangle(left ? exit + 1 : entrance, floor - 4, width, 5);
            int outward = left ? -1 : 1;
            int exitDrop = GetDryExitDrop(exit, floor, outward, maximumExitDrop);
            if (exitDrop < (requireDrop ? 1 : 0) || (requireOuterClearance && !HasOuterClearance(path, area)))
                continue;

            bool safe = structures.CanPlace(path, allowed, 2)
                && (exitDrop == 0 || structures.CanPlace(new Rectangle(exit, floor - 1, 1, exitDrop + 1), allowed));
            for (int y = floor - 4; y < floor && safe; y++)
            {
                Tile opening = Main.tile[exit, y];
                Tile adjacent = Main.tile[exit + outward, y];
                safe = !opening.HasTile && opening.LiquidAmount == 0
                    && (exitDrop == 0 || !adjacent.HasTile && adjacent.LiquidAmount == 0
                        && !WorldGenerationProtection.HasInfrastructure(adjacent));
            }
            for (int x = path.Left - 2; x < path.Right + 2 && safe; x++)
            for (int y = path.Top - 2; y < path.Bottom + 2 && safe; y++)
            {
                Tile tile = Main.tile[x, y];
                bool[] permitted = exteriorTiles != null && !area.Contains(x, y) ? exteriorTiles : allowed;
                safe = tile.LiquidAmount == 0 && !WorldGenerationProtection.HasInfrastructure(tile)
                    && (!tile.HasTile || (tile.TileType < permitted.Length && permitted[tile.TileType]));
            }
            if (safe && HasDryCavity(exit, floor - 2, area, path))
                return path;
        }
        return default;
    }

    internal static int GetDryExitDrop(int exit, int floor, int outward, int maximumDrop, bool allowRope = false)
    {
        if (!WorldGen.InWorld(exit, floor + maximumDrop, 12))
            return -1;

        for (int drop = 0; drop <= maximumDrop; drop++)
        {
            Tile tile = Main.tile[exit, floor + drop];
            if (tile.LiquidAmount > 0)
                return -1;
            if (tile.HasTile && (!allowRope || tile.TileType != TileID.Rope))
                return Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]
                    && !tile.IsActuated && !tile.IsHalfBlock && tile.Slope == SlopeType.Solid ? drop : -1;

            Tile adjacent = Main.tile[exit + outward, floor + drop];
            if (adjacent.HasTile || adjacent.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || WorldGenerationProtection.HasInfrastructure(adjacent))
                return -1;
        }
        return -1;
    }

    internal static void BuildSideApproach(Rectangle path, int supportType)
    {
        int floor = path.Bottom - 1;
        for (int x = path.Left; x < path.Right; x++)
        for (int y = path.Top; y < path.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.HasTile = y == floor;
            if (tile.HasTile)
                tile.TileType = (ushort)supportType;
            tile.Slope = SlopeType.Solid;
            tile.IsHalfBlock = false;
            tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = path.Left; x < path.Right; x++)
        for (int y = path.Top; y < path.Bottom; y++)
            WorldGen.SquareTileFrame(x, y);
    }

    internal static bool TryExtendFloor(Rectangle path, Rectangle room, StructureMap structures, int floorOffset, ushort material)
    {
        bool left = path.Right == room.Left;
        int edge = left ? path.Left - 1 : path.Right;
        int floor = path.Bottom - 1;
        Tile support = Main.tile[edge, floor];
        if (support.HasTile || support.LiquidAmount != 0 || !WorldGenerationProtection.CanChange(edge, floor, structures))
            return false;
        if (!HasOuterClearance(path, room)) return false;
        if (!WorldGenerationAccess.HasDryCavity(edge, floor - floorOffset, room, path, new Point(edge, floor))) return false;

        support.HasTile = true;
        support.TileType = material;
        support.Slope = SlopeType.Solid;
        support.IsHalfBlock = false;
        support.TileFrameX = support.TileFrameY = 0;
        WorldGen.SquareTileFrame(edge, floor);
        return true;
    }

    internal static bool HasDryCavity(int x, int y, Rectangle hall,Rectangle path, Point? blocked = null)
    {
        var pending = new Queue<Point>(); var visited = new HashSet<Point>(); pending.Enqueue(new Point(x,y));
        while (pending.Count > 0 && visited.Count < 80) {
            Point point = pending.Dequeue();
            if (point == blocked || System.Math.Abs(point.X - x) > 24 || System.Math.Abs(point.Y - y) > 24 || (hall.Contains(point) || path.Contains(point))
                || !WorldGen.InWorld(point.X,point.Y,12) || Main.tile[point.X,point.Y].HasTile || Main.tile[point.X,point.Y].LiquidAmount > 0
                || !visited.Add(point)) continue;
            pending.Enqueue(new Point(point.X - 1,point.Y)); pending.Enqueue(new Point(point.X + 1,point.Y));
            pending.Enqueue(new Point(point.X,point.Y - 1)); pending.Enqueue(new Point(point.X,point.Y + 1));
        }
        return visited.Count >= 80;
    }
}
