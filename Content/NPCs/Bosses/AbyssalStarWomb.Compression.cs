using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Projectiles;

namespace XianXia.Content.NPCs.Bosses;

public partial class AbyssalStarWomb
{
    private bool compressionNext = true;

    internal void ReleaseCompressionField(Player target, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !BossTargeting.HasLivingTarget(NPC)
            || !ReferenceEquals(Main.player[NPC.target], target)) return;
        // Alternate eligible patterns, independently of world uptime or failed creation.
        bool release = compressionNext;
        compressionNext = !compressionNext;
        NPC.netUpdate = true;
        if (!release) return;
        Vector2 predicted = BossTargeting.PredictPosition(target, 18f, 320f);
        if (!BossArrayFieldProjectile.TryFitCenter(predicted, out Vector2 position)) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), position, Vector2.Zero,
            ModContent.ProjectileType<BossArrayFieldProjectile>(),
            System.Math.Max(1, damage), 1.2f, Main.myPlayer);
    }
}
