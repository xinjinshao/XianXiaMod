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
        bool warningFitsVertically = origin.Y >= 8f && origin.Y <= worldBottom - 8f;
        bool arrayFitsVertically = origin.Y >= 48f && origin.Y <= worldBottom - 48f;
        for (int sign = -1; sign <= 1; sign += 2) {
            // Keep the fixed flank spacing and omit zones whose hitboxes would cross the map edge.
            Vector2 warning = origin + new Vector2(sign * DiveLightningOffset, 0f);
            if (warningFitsVertically && warning.X >= 32f && warning.X <= worldRight - 32f)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), warning,
                    Vector2.Zero, ModContent.ProjectileType<TribulationWarningLineProjectile>(),
                    BossStatRules.HostileProjectileDamage(nameof(ThunderMarshJiao), 3, 18), 1.2f, Main.myPlayer);
            Vector2 array = origin + new Vector2(sign * DiveArrayOffset, 0f);
            if (finalPhase && arrayFitsVertically && array.X >= 48f && array.X <= worldRight - 48f)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), array,
                    Vector2.Zero, ModContent.ProjectileType<BossArrayFieldProjectile>(),
                    BossStatRules.HostileProjectileDamage(nameof(ThunderMarshJiao), 4, 18), 1.2f, Main.myPlayer);
        }
    }
}
