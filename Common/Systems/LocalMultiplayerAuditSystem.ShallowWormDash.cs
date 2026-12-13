using System;
using Microsoft.Xna.Framework;
using Terraria;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private byte? shallowWormInitialSequence;
    private bool shallowWormWarningSeen, shallowWormDashSeen;

    private void PositionShallowWorm(ShatteredJadeWorm worm, Player owner, Player local, Point floor, bool exposed)
    {
        shallowWormInitialSequence ??= worm.DashSequence;
        if (!exposed)
        {
            worm.NPC.Bottom = new Vector2((floor.X + 10) * 16 + 8, floor.Y * 16 - 1);
            worm.NPC.velocity = Vector2.Zero;
        }
        worm.NPC.target = exposed ? owner.whoAmI : Main.maxPlayers;
        if (local != null)
        {
            int column = floor.X + (local == owner ? -8 : 12);
            PinCompanionPlayer(local, new Vector2(column * 16 + 8, floor.Y * 16 - local.height / 2f));
        }
    }

    private void ObserveShallowWormDash(ShatteredJadeWorm worm, Player owner)
    {
        if (!shallowWormWarningSeen && worm.DashWarningTicks > 0)
        {
            int cooldown = 0;
            if (worm.CanHitPlayer(owner, ref cooldown))
            {
                FailWipe("Shallow worm could damage its target during the dash warning");
                return;
            }
            shallowWormWarningSeen = true;
            Report($"Loopback shallow worm warning {role} remaining={worm.DashWarningTicks}");
        }
        if (shallowWormDashSeen || worm.DashSequence == shallowWormInitialSequence) return;
        if (!shallowWormWarningSeen || worm.DashWarningTicks != 0 || worm.NPC.velocity.X >= -5f)
        {
            FailWipe($"Invalid shallow worm dash: warningSeen={shallowWormWarningSeen} velocity={worm.NPC.velocity}");
            return;
        }
        shallowWormDashSeen = true;
        Report(FormattableString.Invariant($"Loopback shallow worm dash {role} sequence={worm.DashSequence} vx={worm.NPC.velocity.X:0.00}"));
    }
}
