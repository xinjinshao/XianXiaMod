using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Projectiles;

namespace XianXia.Content.NPCs.Bosses;

public partial class ThunderMarshJiao
{
    internal const float DiveLightningOffset = 160f, DiveArrayOffset = 256f;
    internal void SpawnDiveThunderZones(Player target, bool phaseTwo, bool finalPhase)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !phaseTwo || !chargeStarted
            || !BossTargeting.HasLivingTarget(NPC) || !ReferenceEquals(target, Main.player[NPC.target])
            || !ReferenceEquals(target, chargePlayer) || NPC.target != chargeTarget) return;
        // Consume the opening event before attempting creation: no capacity retry bursts.
        chargeStarted = false;
        Vector2 origin = target.Center;
        float worldRight = Main.maxTilesX * 16f;
        float worldBottom = Main.maxTilesY * 16f;
        const float warningMarginX = TribulationWarningLineProjectile.MarkerWidth / 2f + 16f;
        const float warningMarginY = TribulationWarningLineProjectile.MarkerHeight / 2f + 16f;
        bool warningFitsVertically = origin.Y >= warningMarginY && origin.Y <= worldBottom - warningMarginY;
        for (int sign = -1; sign <= 1; sign += 2) {
            // Skip unusable flanks without shifting hazards into the central escape lane.
            Vector2 warning = origin + new Vector2(sign * DiveLightningOffset, 0f);
            if (warningFitsVertically && warning.X >= warningMarginX && warning.X <= worldRight - warningMarginX)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), warning,
                    Vector2.Zero, ModContent.ProjectileType<TribulationWarningLineProjectile>(),
                    BossStatRules.HostileProjectileDamage(nameof(ThunderMarshJiao), 3, 18), 1.2f, Main.myPlayer);
            Vector2 array = origin + new Vector2(sign * DiveArrayOffset, 0f);
            if (finalPhase && BossArrayFieldProjectile.TryFitCenter(array, out Vector2 fittedArray) && array == fittedArray)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), array,
                    Vector2.Zero, ModContent.ProjectileType<BossArrayFieldProjectile>(),
                    BossStatRules.HostileProjectileDamage(nameof(ThunderMarshJiao), 4, 18), 1.2f, Main.myPlayer);
        }
    }
}
