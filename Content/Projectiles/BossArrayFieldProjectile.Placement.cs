using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace XianXia.Content.Projectiles;

public partial class BossArrayFieldProjectile
{
    internal const int FieldSize = 96;

    internal static bool TryFitCenter(Vector2 desired, out Vector2 center)
    {
        // Keep the full field inside the world with one tile of room for the engine's edge guard.
        const float margin = FieldSize / 2f + 16f;
        float right = Main.maxTilesX * 16f - margin;
        float bottom = Main.maxTilesY * 16f - margin;
        center = Vector2.Zero;
        if (right < margin || bottom < margin || !float.IsFinite(desired.X) || !float.IsFinite(desired.Y))
            return false;
        center = new Vector2(Math.Clamp(desired.X, margin, right), Math.Clamp(desired.Y, margin, bottom));
        return true;
    }
}
