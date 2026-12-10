using Microsoft.Xna.Framework;
using Terraria;

namespace XianXia.Content.Projectiles;

public partial class TribulationWarningLineProjectile
{
    internal const int MarkerWidth = 64, MarkerHeight = 16;

    internal static bool FitsMarker(Vector2 center)
    {
        const float marginX = MarkerWidth / 2f + 16f;
        const float marginY = MarkerHeight / 2f + 16f;
        return center.X >= marginX && center.X <= Main.maxTilesX * 16f - marginX
            && center.Y >= marginY && center.Y <= Main.maxTilesY * 16f - marginY;
    }
}
