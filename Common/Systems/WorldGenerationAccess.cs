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
}
