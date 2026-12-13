using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int TabletGuardPursuitStep = 212;
    private bool tabletPursuitArena;
    private bool tabletPursuitReady;
    private bool tabletPursuitCrossed;
    private bool tabletPursuitOpened;
    private bool tabletPursuitWall;
    private int tabletPursuitBlockedFrames;

    private void CheckTabletGuardPursuit(bool server, Player owner, Player peer, Player local)
    {
        if (tabletPursuitCrossed && File.Exists(Path.Combine(Main.SavePath, "tablet-guard-pursuit-cleanup.enabled")))
        {
            if (server)
            {
                NPC fixture = Main.npc[tabletGuardIndex];
                if (fixture.active && fixture.ModNPC is HeavenTabletGuard)
                {
                    fixture.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: tabletGuardIndex);
                }
            }
            else
            {
                PinCompanionPlayer(local, companionReturnPosition.Value);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback tablet pursuit cleaned {role}");
            role = null;
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        int left = Main.spawnTileX - 12;
        int floor = CompanionWallY + 4;
        int stair = left + 9;
        bool wall = tabletPursuitWall;
        int obstacleHeight = wall ? 8 : 1;
        int obstacleTop = floor - obstacleHeight;
        Vector2 target = new((left + 19) * 16 + 8, floor * 16 - owner.height / 2f);
        Vector2 spectator = new((left + 25) * 16 + 8, floor * 16 - peer.height / 2f);
        if (server && !tabletPursuitArena)
        {
            for (int x = left; x < left + 28; x++)
            {
                for (int y = floor - (wall ? obstacleHeight : 5); y <= floor; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile || tile.LiquidAmount != 0)
                    {
                        FailWipe("Tablet Guard pursuit requires an empty fixture");
                        return;
                    }
                }
                WorldGen.PlaceTile(x, floor, TileID.Stone, mute: true, forced: true);
            }
            for (int y = obstacleTop; y < floor; y++)
                WorldGen.PlaceTile(stair, y, TileID.Stone, mute: true, forced: true);
            NetMessage.SendTileSquare(-1, left, obstacleTop, 28, obstacleHeight + 1);
            tabletPursuitArena = true;
        }
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, local == owner ? target : spectator);
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (!tabletPursuitReady && companionPositionFrames >= 40
                && Main.tile[stair, obstacleTop].HasTile && Main.tile[stair, floor - 1].HasTile)
            {
                tabletPursuitReady = true;
                Report($"Loopback tablet pursuit ready {role}");
            }
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "tablet-guard-pursuit-start.enabled"))) return;

        if (wall && !tabletPursuitOpened && tabletPursuitBlockedFrames >= 30)
        {
            if (server && File.Exists(Path.Combine(Main.SavePath, "tablet-guard-pursuit-open.enabled")))
            {
                for (int y = obstacleTop; y < floor; y++)
                    WorldGen.KillTile(stair, y, noItem: true);
                NetMessage.SendTileSquare(-1, stair, obstacleTop, 1, obstacleHeight);
            }
            tabletPursuitOpened = true;
            for (int y = obstacleTop; y < floor; y++)
                tabletPursuitOpened &= !Main.tile[stair, y].HasTile;
            if (tabletPursuitOpened)
                Report($"Loopback tablet pursuit opened {role}");
        }

        if (server && tabletGuardIndex < 0)
        {
            tabletGuardIndex = NPC.NewNPC(owner.GetSource_FromThis(), (left + 2) * 16 + 8, floor * 16 - 1,
                ModContent.NPCType<HeavenTabletGuard>(), Target: owner.whoAmI);
            if (tabletGuardIndex >= Main.maxNPCs)
            {
                FailWipe("No NPC slot for the Tablet Guard pursuit");
                return;
            }
            Main.npc[tabletGuardIndex].netUpdate = true;
        }

        foreach (NPC guard in Main.ActiveNPCs)
        {
            if (guard.ModNPC is not HeavenTabletGuard || (server && guard.whoAmI != tabletGuardIndex)
                || !server && guard.Center.Y > (floor + 1) * 16) continue;
            if (wall && !tabletPursuitOpened)
            {
                if (guard.Right.X > stair * 16 + 4f)
                {
                    FailWipe($"Tablet Guard passed the closed wall: position={guard.Center}");
                    return;
                }
                if (tabletPursuitBlockedFrames >= 30) return;
                if (guard.Right.X < stair * 16 - 24f || guard.target != owner.whoAmI)
                    tabletPursuitBlockedFrames = 0;
                else if (++tabletPursuitBlockedFrames == 30)
                    Report($"Loopback tablet pursuit blocked {role} target={guard.target}");
                return;
            }
            if (!wall && server && guard.localAI[1] > 0f && !tabletPursuitCrossed)
            {
                FailWipe($"Tablet Guard did not clear the step before charging: position={guard.Center}, velocity={guard.velocity}");
                return;
            }
            if (!tabletPursuitCrossed && guard.position.X >= (stair + 1) * 16 && guard.target == owner.whoAmI)
            {
                tabletPursuitCrossed = true;
                if (server) guard.netUpdate = true;
                Report($"Loopback tablet pursuit crossed {role} target={guard.target}");
            }
            return;
        }
    }
}
