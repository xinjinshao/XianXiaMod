using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Projectiles;

namespace XianXia.Content.NPCs.Bosses;

public partial class HeavenTabletGuardian
{
    public const int JudgmentWarningTicks = 60, JudgmentRecoveryTicks = 45;
    private bool judgmentFrame;
    private int judgmentTarget = -1;
    private Player judgmentPlayer;
    private byte judgmentRows = 1;
    private const float AnchorMargin = TabletJudgmentBeamProjectile.AnchorSize / 2f + 16f;
    private Vector2 JudgmentColumnCenter(int row, float side) =>
        new(NPC.ai[0] + side * (112 + row * 64), NPC.ai[3]);
    private static bool FitsJudgmentAnchor(Vector2 center) => center.X >= AnchorMargin
        && center.X <= Main.maxTilesX * 16f - AnchorMargin
        && center.Y >= AnchorMargin && center.Y <= Main.maxTilesY * 16f - AnchorMargin;
    private bool ValidJudgmentState() => judgmentRows >= 1 && judgmentRows <= 3
        && float.IsFinite(NPC.ai[1]) && NPC.ai[1] >= 0 && NPC.ai[1] <= JudgmentWarningTicks
        && NPC.ai[1] == MathF.Truncate(NPC.ai[1]) && float.IsFinite(NPC.ai[2])
        && NPC.ai[2] >= -JudgmentRecoveryTicks && NPC.ai[2] <= 300 && NPC.ai[2] == MathF.Truncate(NPC.ai[2])
        && (NPC.ai[1] == 0 || (float.IsFinite(NPC.ai[0]) && float.IsFinite(NPC.ai[3])));

    private void CancelJudgment()
    {
        judgmentFrame = true; NPC.velocity = Vector2.Zero;
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        NPC.ai[0] = NPC.ai[1] = NPC.ai[2] = NPC.ai[3] = 0;
        judgmentTarget = -1; judgmentPlayer = null; judgmentRows = 1; NPC.netUpdate = true;
    }

    internal bool UpdateTabletJudgment(Player target, bool phaseTwo, bool finalPhase)
    {
        judgmentFrame = false;
        if (!ValidJudgmentState()) { CancelJudgment(); return true; }
        if ((NPC.ai[1] > 0 || NPC.ai[2] < 0) && Main.netMode != NetmodeID.MultiplayerClient
            && judgmentTarget >= 0 && (NPC.target != judgmentTarget || !ReferenceEquals(target, judgmentPlayer))) {
            CancelJudgment(); return true;
        }
        if (NPC.ai[2] < 0) {
            judgmentFrame = true; NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.MultiplayerClient && ++NPC.ai[2] == 0) {
                NPC.ai[0] = NPC.ai[3] = 0; judgmentTarget = -1; judgmentPlayer = null; NPC.netUpdate = true;
            }
            return true;
        }
        int interval = finalPhase ? 180 : phaseTwo ? 240 : 300;
        if (NPC.ai[1] == 0 && NPC.ai[2] < interval - JudgmentWarningTicks) {
            if (Main.netMode != NetmodeID.MultiplayerClient) NPC.ai[2]++;
            return false;
        }
        judgmentFrame = true; NPC.velocity = Vector2.Zero;
        if (Main.netMode == NetmodeID.MultiplayerClient) return true;
        if (NPC.ai[1] == 0) {
            float bottom = Main.maxTilesY * 16f - AnchorMargin;
            if (bottom < AnchorMargin) { CancelJudgment(); return true; }
            judgmentTarget = NPC.target; judgmentPlayer = target;
            NPC.ai[0] = MathF.Floor(target.Center.X);
            NPC.ai[3] = Math.Clamp(MathF.Floor(target.Center.Y), AnchorMargin, bottom);
            judgmentRows = (byte)(finalPhase ? 3 : phaseTwo ? 2 : 1);
            NPC.ai[1] = JudgmentWarningTicks; NPC.netUpdate = true;
        }
        if (--NPC.ai[1] > 0) {
            if (NPC.ai[1] % 15 == 0) NPC.netUpdate = true;
            return true;
        }
        // Lock both geometry and density at the start of the warning, even across phase changes.
        for (int row = 0; row < judgmentRows; row++) foreach (float side in new[] { -1f, 1f }) {
            Vector2 center = JudgmentColumnCenter(row, side);
            if (!FitsJudgmentAnchor(center)) continue;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), center,
                Vector2.Zero, ModContent.ProjectileType<TabletJudgmentBeamProjectile>(),
                BossStatRules.HostileProjectileDamage(nameof(HeavenTabletGuardian), 3, 18), 1.2f, Main.myPlayer);
        }
        NPC.ai[2] = -JudgmentRecoveryTicks; NPC.netUpdate = true;
        return true;
    }

    public override void SendExtraAI(BinaryWriter writer) { writer.Write(judgmentRows); WriteSealState(writer); }
    public override void ReceiveExtraAI(BinaryReader reader) => ReadTabletState(reader);

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => BossTargeting.HasLivingTarget(NPC)
        && ValidJudgmentState() && !SealPausesContact && !sealFrame && !judgmentFrame && NPC.ai[1] == 0 && NPC.ai[2] >= 0
        && target.active && !target.dead && float.IsFinite(target.Center.X) && float.IsFinite(target.Center.Y)
        && Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        DrawSealWarning(spriteBatch, screenPos);
        if (Main.dedServ || !ValidJudgmentState() || NPC.ai[1] <= 0) return true;
        var pixel = TextureAssets.MagicPixel.Value;
        const float width = TabletJudgmentBeamProjectile.ColumnWidth, height = TabletJudgmentBeamProjectile.ColumnHeight;
        foreach (float side in new[] { -1f, 1f }) {
            Vector2 edge = new Vector2(NPC.ai[0] + side * 80, NPC.ai[3] - height / 2f) - screenPos;
            spriteBatch.Draw(pixel, edge, null, Color.LightGreen * 0.8f, 0, Vector2.Zero, new Vector2(2, height), SpriteEffects.None, 0);
            for (int row = 0; row < judgmentRows; row++) {
                Vector2 center = JudgmentColumnCenter(row, side);
                if (!FitsJudgmentAnchor(center)) continue;
                Vector2 start = center - new Vector2(width / 2f, height / 2f) - screenPos;
                spriteBatch.Draw(pixel, start, null, Color.Cyan * 0.3f, 0, Vector2.Zero, new Vector2(width, height), SpriteEffects.None, 0);
            }
        }
        Vector2 bar = NPC.Center - screenPos + new Vector2(-50, -NPC.height / 2f - 12);
        spriteBatch.Draw(pixel, bar, null, Color.Cyan * 0.8f, 0, Vector2.Zero,
            new Vector2(100 * (JudgmentWarningTicks - NPC.ai[1]) / JudgmentWarningTicks, 5), SpriteEffects.None, 0);
        return true;
    }
}
