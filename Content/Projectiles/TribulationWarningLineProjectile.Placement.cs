using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace XianXia.Content.Projectiles;

public partial class TribulationWarningLineProjectile
{
    internal const int PersonalMarkerOffset = 96;
    internal const int MarkerWidth = 64, MarkerHeight = 16;
    private const float MarginX = MarkerWidth / 2f + 16f, MarginY = MarkerHeight / 2f + 16f;

    internal static bool FitsMarker(Vector2 center) => center.X >= MarginX && center.X <= Main.maxTilesX * 16f - MarginX
        && center.Y >= MarginY && center.Y <= Main.maxTilesY * 16f - MarginY;

    internal static bool TryFitMarker(Vector2 desired, out Vector2 center)
    {
        float right = Main.maxTilesX * 16f - MarginX;
        float bottom = Main.maxTilesY * 16f - MarginY;
        center = Vector2.Zero;
        if (right < MarginX || bottom < MarginY || !float.IsFinite(desired.X) || !float.IsFinite(desired.Y))
            return false;
        center = new Vector2(Math.Clamp(desired.X, MarginX, right), Math.Clamp(desired.Y, MarginY, bottom));
        return true;
    }
}
