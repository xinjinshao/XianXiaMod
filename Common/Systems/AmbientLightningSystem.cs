using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public class AmbientLightningSystem : ModSystem
{
    private const uint StrikeCooldown = 420;
    private static readonly List<(Vector2 Center, uint Started)> RecentStrikes = new();
    public override void ClearWorld() => RecentStrikes.Clear();

    public static bool TryStartStrike(Vector2 center)
    {
        uint tick = Main.GameUpdateCount;
        RecentStrikes.RemoveAll(strike => unchecked(tick - strike.Started) >= StrikeCooldown);
        foreach (var strike in RecentStrikes)
            if (Vector2.DistanceSquared(center, strike.Center) <= 600f * 600f) return false;
        RecentStrikes.Add((center, tick));
        return true;
    }
}
