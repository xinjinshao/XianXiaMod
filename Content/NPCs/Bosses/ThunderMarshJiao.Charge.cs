using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Graphics;

namespace XianXia.Content.NPCs.Bosses;

public partial class ThunderMarshJiao
{
    public const int ChargeWarningTicks = 60, ChargeDashTicks = 36, ChargeRecoveryTicks = 45;
    private bool chargeDashing, chargeFrame, chargeStarted;
    private int chargeTarget = -1;
    private Player chargePlayer;
    private Vector2 chargeWarningOrigin;
    // Authority advances the timer after moving, while clients use the received frame as-is.
    internal bool DiveContactEnabled => float.IsFinite(NPC.ai[1]) && NPC.ai[1] == System.MathF.Truncate(NPC.ai[1])
        && ((!chargeFrame && NPC.ai[1] >= 0f && NPC.ai[1] <= 240f)
            || (chargeDashing && NPC.ai[1] <= -ChargeWarningTicks - 1f
                && NPC.ai[1] >= -(ChargeWarningTicks + ChargeDashTicks + (Main.netMode == NetmodeID.MultiplayerClient ? 0 : 1))
                && float.IsFinite(NPC.ai[3])));
    internal bool UpdateJiaoCharge(Player target, int interval)
    {
        chargeStarted = false;
        chargeDashing = false;
        chargeFrame = false;
        if (!float.IsFinite(NPC.ai[1]) || NPC.ai[1] != System.MathF.Truncate(NPC.ai[1]) || NPC.ai[1] < -(ChargeWarningTicks + ChargeDashTicks + ChargeRecoveryTicks)
            || NPC.ai[1] > 240f || (NPC.ai[1] < 0f && !float.IsFinite(NPC.ai[3]))) {
            NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.MultiplayerClient) {
                NPC.ai[0] = NPC.ai[1] = NPC.ai[2] = NPC.ai[3] = 0f;
                chargeTarget = -1;
                chargePlayer = null;
                NPC.netUpdate = true;
            }
            chargeFrame = true;
            return true;
        }
        if (NPC.ai[1] < 0f && Main.netMode != NetmodeID.MultiplayerClient && chargeTarget >= 0
            && (NPC.target != chargeTarget || !ReferenceEquals(target, chargePlayer)
                || (NPC.ai[1] >= -ChargeWarningTicks - 1f && NPC.Center != chargeWarningOrigin))) {
            NPC.ai[0] = NPC.ai[1] = NPC.ai[2] = NPC.ai[3] = 0f;
            NPC.velocity = Vector2.Zero;
            chargeTarget = -1;
            chargePlayer = null;
            NPC.netUpdate = true;
            chargeFrame = true;
            return true;
        }
        if (NPC.ai[1] >= 0f) {
            if (Main.netMode == NetmodeID.MultiplayerClient) return false;
            if (++NPC.ai[1] < interval) return false;
            chargeStarted = true;
            chargeTarget = NPC.target;
            chargePlayer = target;
            chargeWarningOrigin = NPC.Center;
            NPC.ai[1] = -1f;
            NPC.ai[3] = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY).ToRotation();
            NPC.netUpdate = true;
        }
        // Lock the direction at the beginning: movement during the warning evades the dash.
        Vector2 direction = new Vector2(1f, 0f).RotatedBy(NPC.ai[3]);
        int elapsed = (int)-NPC.ai[1];
        NPC.rotation = NPC.ai[3];
        chargeDashing = elapsed > ChargeWarningTicks && elapsed <= ChargeWarningTicks + ChargeDashTicks;
        if (elapsed <= ChargeWarningTicks) NPC.velocity = Vector2.Zero;
        else if (elapsed <= ChargeWarningTicks + ChargeDashTicks) NPC.velocity = direction * 13f;
        else NPC.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.MultiplayerClient) {
            if (elapsed >= ChargeWarningTicks + ChargeDashTicks + ChargeRecoveryTicks) {
                NPC.ai[1] = 0f;
                NPC.ai[0] = NPC.ai[2] = NPC.ai[3] = 0f;
                chargeTarget = -1;
                chargePlayer = null;
                NPC.netUpdate = true;
            } else {
                NPC.ai[1]--;
                if (elapsed == ChargeWarningTicks || elapsed == ChargeWarningTicks + ChargeDashTicks) NPC.netUpdate = true;
            }
        }
        chargeFrame = true;
        return true;
    }
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        global::XianXia.Common.Systems.BossTargeting.HasLivingTarget(NPC) && target != null && target.active && !target.dead
        && float.IsFinite(target.Center.X) && float.IsFinite(target.Center.Y)
        && float.IsFinite(NPC.ai[1]) && NPC.ai[1] == System.MathF.Truncate(NPC.ai[1]) && NPC.ai[1] <= 240f
        && NPC.ai[1] >= -(ChargeWarningTicks + ChargeDashTicks + ChargeRecoveryTicks)
        && DiveContactEnabled && base.CanHitPlayer(target, ref cooldownSlot)
        && Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || NPC.ai[1] >= 0f || NPC.ai[1] < -ChargeWarningTicks
            || !float.IsFinite(NPC.ai[1]) || !float.IsFinite(NPC.ai[3])
            || !float.IsFinite(NPC.Center.X) || !float.IsFinite(NPC.Center.Y)) return true;
        Vector2 direction = new Vector2(1f, 0f).RotatedBy(NPC.ai[3]);
        Vector2 side = direction.RotatedBy(MathHelper.PiOver2);
        float along = System.MathF.Abs(direction.X) * NPC.width + System.MathF.Abs(direction.Y) * NPC.height;
        float across = System.MathF.Abs(direction.Y) * NPC.width + System.MathF.Abs(direction.X) * NPC.height;
        float length = 13f * ChargeDashTicks + along;
        Vector2 start = NPC.Center - direction * (along * 0.5f) - screenPos;
        var pixel = TextureAssets.MagicPixel.Value;
        // The corridor includes the projected rectangular hitbox for diagonal dashes.
        spriteBatch.Draw(pixel, start - side * (across * 0.5f), null, Color.Cyan * 0.12f,
            NPC.ai[3], Vector2.Zero, new Vector2(length, across), SpriteEffects.None, 0f);
        foreach (float sign in new[] { -1f, 1f })
            spriteBatch.Draw(pixel, start + side * (sign * across * 0.5f), null, Color.Cyan * 0.75f,
                NPC.ai[3], Vector2.Zero, new Vector2(length, 2f), SpriteEffects.None, 0f);
        return true;
    }
}
