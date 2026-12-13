using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int TabletGuardPushStep = 210;
    private int tabletGuardIndex = -1;
    private bool tabletGuardCharged;
    private bool tabletGuardClientReady;
    private int tabletGuardClientFrames;
    private float tabletGuardMaxDisplacement;
    private int tabletGuardBlockedFrames;
    private bool tabletGuardWallSeen;
    private bool tabletGuardWallRemoved;
    private bool tabletGuardWallBuilt;
    private int tabletGuardSent;
    private bool tabletGuardSwap;
    private bool tabletGuardDisconnect;
    private int tabletGuardSwapStage;
    private int tabletGuardVacancyFrames;
    private ulong tabletGuardWindupStarted;
    private static Vector2 TabletGuardWallOrigin => new(Main.spawnTileX * 16, CompanionWallY * 16 + 8);
    private static Vector2 TabletGuardOpenOrigin => new(Main.spawnTileX * 16, CompanionWallY * 16);

    public override void PreUpdateNPCs()
    {
        if (Main.netMode != NetmodeID.Server || role == null || tabletGuardIndex < 0
            || companionStep != TabletGuardPushStep) return;
        if (tabletGuardSwap && tabletGuardSent == 0)
        {
            Vector2 target = TabletGuardOpenOrigin;
            if (Main.player[0].active) PinCompanionPlayer(Main.player[0], target);
            PinCompanionPlayer(Main.player[1], target - Vector2.UnitX * 77f);
            NPC guardFixture = Main.npc[tabletGuardIndex];
            guardFixture.Center = target - Vector2.UnitX * 120f;
            guardFixture.velocity = Vector2.Zero;
            return;
        }
        if (!tabletGuardWallBuilt || tabletGuardWallRemoved) return;
        Vector2 origin = TabletGuardWallOrigin;
        PinCompanionPlayer(Main.player[0], origin);
        NPC guard = Main.npc[tabletGuardIndex];
        guard.Center = origin - Vector2.UnitX * 43f;
        guard.velocity = Vector2.Zero;
    }

    internal void ObserveTabletGuardPush(Player target)
    {
        if (role == null || companionStep != TabletGuardPushStep) return;
        if (tabletGuardSwap)
        {
            if (target.whoAmI != 1 || tabletGuardSwapStage != 3
                || Main.GameUpdateCount - tabletGuardWindupStarted < 160 || ++tabletGuardSent != 1)
                FailWipe($"Unexpected Tablet Guard push after target swap: target={target.whoAmI}, stage={tabletGuardSwapStage}");
            return;
        }
        if (!tabletGuardWallBuilt) return;
        if (!tabletGuardWallRemoved || target.whoAmI != 0 || ++tabletGuardSent != 1)
            FailWipe($"Unexpected Tablet Guard push packet: target={target.whoAmI}, blocked={!tabletGuardWallRemoved}");
    }

    private void CheckTabletGuardPush(bool server, Player owner, Player peer, Player local)
    {
        bool wall = File.Exists(Path.Combine(Main.SavePath, "tablet-guard-wall.enabled"));
        tabletGuardDisconnect = File.Exists(Path.Combine(Main.SavePath, "tablet-guard-disconnect.enabled"));
        tabletGuardSwap = tabletGuardDisconnect || File.Exists(Path.Combine(Main.SavePath, "tablet-guard-swap.enabled"));
        if ((!tabletGuardDisconnect && !owner.active) || (owner.active && owner.dead) || !peer.active || peer.dead) return;
        Vector2 origin = wall ? TabletGuardWallOrigin : TabletGuardOpenOrigin;
        Vector2 spectator = origin + Vector2.UnitX * (tabletGuardSwap ? -77f : 144f);
        bool started = File.Exists(Path.Combine(Main.SavePath, "tablet-guard-start.enabled"));
        Point barrier = origin.ToTileCoordinates() - new Point(2, 3);
        if (!server)
        {
            Vector2 anchor = local == owner ? origin : spectator;
            bool target = tabletGuardSwap ? local == peer : local == owner;
            companionReturnPosition ??= local.Center;
            if (!started)
            {
                PinCompanionPlayer(local, anchor);
                if (++tabletGuardClientFrames % 5 == 0)
                    NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                if (!tabletGuardClientReady && tabletGuardClientFrames >= 40
                    && (!wall || Main.tile[barrier.X, barrier.Y + 3].HasTile))
                {
                    tabletGuardClientReady = true;
                    Report($"Loopback tablet guard ready {role}");
                }
                return;
            }
            // Keep the players at eye level while leaving horizontal motion entirely to the client.
            local.Center = new Vector2(local.Center.X, anchor.Y);
            local.velocity.Y = 0f;
            if (wall)
            {
                bool barrierPresent = Main.tile[barrier.X, barrier.Y + 3].HasTile;
                tabletGuardWallSeen |= barrierPresent;
                if (!tabletGuardWallSeen || barrierPresent)
                {
                    if (System.Math.Abs(local.velocity.X) > 0.5f)
                    {
                        FailWipe($"Tablet Guard moved {role} with the barrier present: vx={local.velocity.X:F2}");
                        return;
                    }
                    PinCompanionPlayer(local, anchor);
                    if (barrierPresent)
                    {
                        if (++tabletGuardBlockedFrames % 5 == 0)
                            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                        if (tabletGuardBlockedFrames == 30)
                            Report($"Loopback tablet guard blocked {role} no horizontal impulse");
                    }
                    return;
                }
            }
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            float moved = local.Center.X - anchor.X;
            tabletGuardMaxDisplacement = System.Math.Max(tabletGuardMaxDisplacement, moved);
            if (!target && System.Math.Abs(moved) > 0.5f)
            {
                FailWipe($"Tablet Guard moved the spectator: {moved:F2}");
                return;
            }
            if (companionPositionFrames < (tabletGuardSwap ? 240 : 120) || target && tabletGuardMaxDisplacement < 3f) return;
            Report($"Loopback tablet guard push {role} target={target} displacement={tabletGuardMaxDisplacement:F2}");
            PinCompanionPlayer(local, companionReturnPosition.Value);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            role = null;
            return;
        }

        if (wall && !tabletGuardWallBuilt)
        {
            for (int y = 0; y < 7; y++)
            {
                Tile tile = Main.tile[barrier.X, barrier.Y + y];
                if (tile.HasTile || !WorldGen.PlaceTile(barrier.X, barrier.Y + y, TileID.Stone, mute: true, forced: true))
                {
                    FailWipe("Could not install the Tablet Guard test barrier");
                    return;
                }
            }
            NetMessage.SendTileSquare(-1, barrier.X, barrier.Y, 1, 7);
            tabletGuardWallBuilt = true;
        }
        if (!started) return;
        Vector2 spawn = origin - Vector2.UnitX * (tabletGuardSwap ? 120f : 43f);
        if (tabletGuardIndex < 0)
        {
            tabletGuardIndex = NPC.NewNPC(owner.GetSource_FromThis(), (int)spawn.X, (int)spawn.Y + 24,
                ModContent.NPCType<HeavenTabletGuard>(), Target: owner.whoAmI);
            if (tabletGuardIndex >= Main.maxNPCs)
            {
                FailWipe("No NPC slot for the Tablet Guard push");
                return;
            }
            NPC guard = Main.npc[tabletGuardIndex];
            guard.aiStyle = -1;
            guard.noGravity = true;
            guard.noTileCollide = wall;
            // Leave a non-overlapping 16px barrier between the fixture hitboxes inside the 48px push radius.
            if (wall) guard.width = 20;
            guard.damage = 0;
            guard.localAI[0] = 159f;
            guard.netUpdate = true;
            return;
        }
        NPC activeGuard = Main.npc[tabletGuardIndex];
        if (tabletGuardSwap)
        {
            CheckTabletGuardTargetSwap(activeGuard, owner, peer);
            return;
        }
        tabletGuardCharged |= activeGuard.localAI[1] > 0f && activeGuard.defense == 82;
        if (wall && !tabletGuardWallRemoved)
        {
            PinCompanionPlayer(owner, origin);
            activeGuard.Center = spawn;
            activeGuard.velocity = Vector2.Zero;
            float distance = Vector2.Distance(owner.Center, activeGuard.Center);
            bool visible = Collision.CanHitLine(activeGuard.position, activeGuard.width, activeGuard.height,
                owner.position, owner.width, owner.height);
            if (distance >= 48f || visible)
            {
                FailWipe($"Tablet Guard wall fixture: distance={distance:F2}, visible={visible}, charge={activeGuard.localAI[1]}, "
                    + $"samples={tabletGuardBlockedFrames}, target={activeGuard.target}, active={activeGuard.active}");
                return;
            }
            if (tabletGuardCharged && ++tabletGuardBlockedFrames == 30)
                Report("Loopback tablet guard blocked server active charge");
            // Keep the already verified charge available if a window is slow to acknowledge the barrier.
            if (tabletGuardBlockedFrames >= 30 && activeGuard.localAI[1] is > 0f and < 60f)
                activeGuard.localAI[1] = 60f;
            if (!File.Exists(Path.Combine(Main.SavePath, "tablet-guard-open.enabled"))) return;
            for (int y = 0; y < 7; y++)
                WorldGen.KillTile(barrier.X, barrier.Y + y, noItem: true);
            NetMessage.SendTileSquare(-1, barrier.X, barrier.Y, 1, 7);
            tabletGuardWallRemoved = true;
            if (activeGuard.localAI[1] == 0f)
            {
                tabletGuardCharged = false;
                activeGuard.localAI[0] = 159f;
            }
            return;
        }
        if (!tabletGuardCharged || activeGuard.localAI[1] != 0f) return;
        if (wall && tabletGuardSent != 1)
        {
            FailWipe("Tablet Guard finished the open-path charge without one target packet");
            return;
        }
        if (Vector2.DistanceSquared(owner.Center, origin) > 160f * 160f || activeGuard.target != owner.whoAmI)
        {
            FailWipe("Tablet Guard push did not target the fixture player");
            return;
        }
        activeGuard.active = false;
        NetMessage.SendData(MessageID.SyncNPC, number: tabletGuardIndex);
        Report("Loopback tablet guard push server charged and completed");
        role = null;
    }

    private void CheckTabletGuardTargetSwap(NPC guard, Player originalTarget, Player nextTarget)
    {
        switch (tabletGuardSwapStage)
        {
            case 0 when guard.localAI[1] > 0f && guard.target == 0:
                if (tabletGuardDisconnect)
                    Report("Loopback tablet guard active charge before disconnect");
                else guard.target = nextTarget.whoAmI;
                tabletGuardSwapStage = 1;
                break;
            case 1 when tabletGuardDisconnect && originalTarget.active:
                // Hold the initial charge while the driver closes the real client connection.
                if (guard.localAI[1] is > 0f and < 60f) guard.localAI[1] = 60f;
                if (guard.localAI[1] == 0f || guard.target != originalTarget.whoAmI)
                    FailWipe("Tablet Guard lost the original charge before the client disconnected");
                break;
            case 1:
                // The socket can be closed after NPC updates and before this audit runs.
                if (tabletGuardDisconnect && guard.target == originalTarget.whoAmI && ++tabletGuardVacancyFrames <= 2)
                    return;
                float idle = guard.localAI[0];
                int maximumObservedIdle = tabletGuardDisconnect ? tabletGuardVacancyFrames + 1 : 0;
                if (idle < 0f || idle > maximumObservedIdle || guard.localAI[1] != 0f || guard.defense == 82
                    || guard.target != nextTarget.whoAmI)
                {
                    FailWipe($"Tablet Guard did not reset after the target changed: target={guard.target}, "
                        + $"idle={guard.localAI[0]}, charge={guard.localAI[1]}, defense={guard.defense}");
                    return;
                }
                tabletGuardWindupStarted = Main.GameUpdateCount - (ulong)idle;
                tabletGuardSwapStage = 2;
                Report("Loopback tablet guard old charge cancelled");
                break;
            case 2 when guard.localAI[1] > 0f:
                ulong elapsed = Main.GameUpdateCount - tabletGuardWindupStarted;
                if (elapsed != 160 || guard.target != nextTarget.whoAmI)
                {
                    FailWipe($"Tablet Guard new target windup lasted {elapsed} ticks, target={guard.target}");
                    return;
                }
                tabletGuardSwapStage = 3;
                Report("Loopback tablet guard fresh windup ticks=160");
                break;
            case 3 when tabletGuardSent == 1 && guard.localAI[1] == 0f:
                guard.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: tabletGuardIndex);
                Report("Loopback tablet guard push server charged and completed");
                role = null;
                break;
        }
    }
}
