using Microsoft.Xna.Framework;
using Terraria;

namespace XianXia.Common.Systems;

internal static class WorldGenerationAccess
{
    internal static bool HasHorizontalClearance(Rectangle area, int floor, bool left)
    {
        const int playerWidth = 20, playerHeight = 42;
        int outside = (left ? area.Left - 1 : area.Right + 1) * 16;
        int inside = area.Center.X * 16;
        int top = floor * 16 - playerHeight;
        for (int centerX = System.Math.Min(outside, inside); centerX <= System.Math.Max(outside, inside); centerX++)
        {
            if (Collision.SolidCollision(new Vector2(centerX - playerWidth / 2, top), playerWidth, playerHeight, true))
                return false;
        }
        return true;
    }
}
