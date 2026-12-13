using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private byte? shallowWormInitialSequence;
    private bool shallowWormWarningSeen, shallowWormDashSeen;
    private bool shallowWormWall, shallowWormWallPlaced, shallowWormWallCancelled, shallowWormWallOpened;
    private int shallowWormWallFrames;
    private uint shallowWormWallRemovedAt;

    private void PositionShallowWorm(ShatteredJadeWorm worm, Player owner, Player peer, Player local, Point floor, bool exposed)
    {
        shallowWormInitialSequence ??= worm.DashSequence;
        if (!exposed)
        {
            worm.NPC.Bottom = new Vector2((floor.X + 10) * 16 + 8, floor.Y * 16 - 1);
            worm.NPC.velocity = Vector2.Zero;
            worm.NPC.ai[0] = 0;
            shallowWormInitialSequence = worm.DashSequence;
        }
        worm.NPC.target = exposed ? owner.whoAmI : peer.whoAmI;
        if (local != null)
        {
            int column = floor.X + (local == owner ? -8 : 12);
            PinCompanionPlayer(local, new Vector2(column * 16 + 8, floor.Y * 16 - local.height / 2f));
        }
    }

    private bool CheckShallowWormWall(ShatteredJadeWorm worm, Player owner, bool server, Point floor)
    {
        if (shallowWormWallOpened) return true;
        int x = floor.X - 6, top = floor.Y - ShallowAuditWallHeight;
        if (server && !shallowWormWallPlaced && worm.DashWarningTicks is > 0 and <= 15)
        {
            Rectangle wall = new(x * 16, top * 16, 16, ShallowAuditWallHeight * 16);
            if (wall.Intersects(worm.NPC.Hitbox) || wall.Intersects(owner.Hitbox))
            {
                FailWipe("The shallow worm audit wall overlaps an actor");
                return false;
            }
            if (!PlaceShallowAuditWall(x, top)) return false;
            Report($"Loopback shallow worm wall built server remaining={worm.DashWarningTicks}");
        }
        if (worm.DashSequence != shallowWormInitialSequence)
        {
            FailWipe("Shallow worm launched its dash before reopening the audit wall");
            return false;
        }
        bool solid = true, empty = true;
        for (int y = top; y < top + ShallowAuditWallHeight; y++)
        {
            Tile tile = Main.tile[x, y];
            solid &= tile.HasTile && tile.TileType == TileID.Stone;
            empty &= !tile.HasTile;
        }
        if (solid)
        {
            shallowWormWallPlaced = true;
            bool visible = Collision.CanHitLine(worm.NPC.position, worm.NPC.width, worm.NPC.height, owner.position, owner.width, owner.height);
            if (!shallowWormWallCancelled && !visible && worm.DashWarningTicks == 0)
            {
                shallowWormWallCancelled = true;
                Report($"Loopback shallow worm wall cancelled {role}");
            }
            if (server && ++shallowWormWallFrames >= 35 && shallowWormWallCancelled)
            {
                // Restore the starting distance after the blocked pursuit without resetting the AI timers.
                worm.NPC.Bottom = new Vector2((floor.X + 10) * 16 + 8, floor.Y * 16 - 1);
                worm.NPC.velocity = Vector2.Zero;
                RemoveShallowAuditWall(x, top);
                NetMessage.SendData(MessageID.SyncNPC, number: worm.NPC.whoAmI);
                shallowWormWallRemovedAt = Main.GameUpdateCount;
                Report($"Loopback shallow worm wall removed server ticks={shallowWormWallFrames}");
            }
        }
        if (empty && shallowWormWallCancelled)
        {
            shallowWormWallOpened = true;
            Report($"Loopback shallow worm wall opened {role}");
        }
        return shallowWormWallOpened;
    }

    private void ObserveShallowWormDash(ShatteredJadeWorm worm, Player owner, bool server)
    {
        if (!shallowWormWarningSeen && worm.DashWarningTicks > 0)
        {
            int cooldown = 0;
            if (worm.CanHitPlayer(owner, ref cooldown))
            {
                FailWipe("Shallow worm could damage its target during the dash warning");
                return;
            }
            if (server && shallowWormWall)
            {
                uint rebuiltTicks = Main.GameUpdateCount - shallowWormWallRemovedAt;
                if (rebuiltTicks < 95)
                {
                    FailWipe($"Shallow worm resumed its old warning after the wall opened: ticks={rebuiltTicks}");
                    return;
                }
                Report($"Loopback shallow worm rebuilt server ticks={rebuiltTicks}");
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
