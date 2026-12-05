using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace XianXia.Common.Systems;

internal static class WorldGenerationAccess
{
    internal static bool HasHorizontalClearance(Rectangle area, int floor, bool left)
        => HasHorizontalClearance((left ? area.Left - 1 : area.Right + 1) * 16, area.Center.X * 16, floor);

    internal static bool HasPathClearance(Rectangle path)
        => HasHorizontalClearance(path.Left * 16 + 8, path.Right * 16 - 8, path.Bottom - 1);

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

    internal static bool HasDryCavity(int x, int y, Rectangle hall,Rectangle path)
    {
        var pending = new Queue<Point>(); var visited = new HashSet<Point>(); pending.Enqueue(new Point(x,y));
        while (pending.Count > 0 && visited.Count < 80) {
            Point point = pending.Dequeue();
            if (System.Math.Abs(point.X - x) > 24 || System.Math.Abs(point.Y - y) > 24 || (hall.Contains(point) || path.Contains(point))
                || !WorldGen.InWorld(point.X,point.Y,12) || Main.tile[point.X,point.Y].HasTile || Main.tile[point.X,point.Y].LiquidAmount > 0
                || !visited.Add(point)) continue;
            pending.Enqueue(new Point(point.X - 1,point.Y)); pending.Enqueue(new Point(point.X + 1,point.Y));
            pending.Enqueue(new Point(point.X,point.Y - 1)); pending.Enqueue(new Point(point.X,point.Y + 1));
        }
        return visited.Count >= 80;
    }
}
