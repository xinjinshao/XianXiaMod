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

    private void CheckTabletGuardPush(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 spectator = origin + Vector2.UnitX * 144f;
        bool started = File.Exists(Path.Combine(Main.SavePath, "tablet-guard-start.enabled"));
        if (!server)
        {
            Vector2 anchor = local == owner ? origin : spectator;
            companionReturnPosition ??= local.Center;
            if (!started)
            {
                PinCompanionPlayer(local, anchor);
                if (++tabletGuardClientFrames % 5 == 0)
                    NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                if (!tabletGuardClientReady && tabletGuardClientFrames >= 40)
                {
                    tabletGuardClientReady = true;
                    Report($"Loopback tablet guard ready {role}");
                }
                return;
            }
            // Keep the players at eye level while leaving horizontal motion entirely to the client.
            local.Center = new Vector2(local.Center.X, anchor.Y);
            local.velocity.Y = 0f;
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            float moved = local.Center.X - anchor.X;
            tabletGuardMaxDisplacement = System.Math.Max(tabletGuardMaxDisplacement, moved);
            if (local == peer && System.Math.Abs(moved) > 0.5f)
            {
                FailWipe($"Tablet Guard moved the spectator: {moved:F2}");
                return;
            }
            if (companionPositionFrames < 120 || local == owner && tabletGuardMaxDisplacement < 3f) return;
            Report($"Loopback tablet guard push {role} target={local == owner} displacement={tabletGuardMaxDisplacement:F2}");
            PinCompanionPlayer(local, companionReturnPosition.Value);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            role = null;
            return;
        }

        if (!started) return;
        if (tabletGuardIndex < 0)
        {
            Vector2 spawn = origin - Vector2.UnitX * 43f;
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
            guard.damage = 0;
            guard.localAI[0] = 159f;
            guard.netUpdate = true;
            return;
        }
        NPC activeGuard = Main.npc[tabletGuardIndex];
        tabletGuardCharged |= activeGuard.localAI[1] > 0f && activeGuard.defense == 82;
        if (!tabletGuardCharged || activeGuard.localAI[1] != 0f) return;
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
}
