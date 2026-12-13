using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class LocalMultiplayerAuditSystem
{
    private const int CompanionTalismanBatStep = 100;

    private void CheckCompanionTalismanBat(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 left = origin - Vector2.UnitX * 112f;
        Vector2 right = origin + Vector2.UnitX * 112f;
        Vector2 observer = origin + Vector2.UnitY * 144f;
        bool IsBolt(Projectile bolt) => bolt.ModProjectile is EnemySpiritBoltProjectile
            && Vector2.DistanceSquared(bolt.Center, origin) < 240f * 240f;

        if (companionStep == CompanionTalismanBatStep + 1)
        {
            if (local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsTalismanBat(npc)) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
                foreach (Projectile bolt in Main.ActiveProjectiles)
                    if (IsBolt(bolt)) bolt.Kill();
            }
            else if (companionReturnPosition is { } previous)
            {
                PinCompanionPlayer(local, previous);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback talisman bat cleanup {role}");
            role = null;
            return;
        }

        Vector2 target = companionLockedAttackWarned ? right : left;
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, local == owner ? target : observer);
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (companionPositionFrames == 120)
                Report($"Loopback talisman bat ready {role}");
        }
        else
        {
            if (!companionLockedAttackSpawned)
            {
                if (Vector2.DistanceSquared(owner.Center, left) > 256f
                    || Vector2.DistanceSquared(peer.Center, observer) > 256f) return;
                int slot = NPC.NewNPC(owner.GetSource_FromThis(), (int)origin.X, (int)origin.Y,
                    ModContent.NPCType<TalismanBat>(), ai3: LoopbackCompanionTarget.TalismanBatMarker,
                    Target: owner.whoAmI);
                if (slot >= Main.maxNPCs)
                {
                    FailWipe("Unable to spawn the talisman bat");
                    return;
                }
                Main.npc[slot].Center = origin;
                Main.npc[slot].netUpdate = true;
                companionLockedAttackSpawned = true;
            }
            PinCompanionPlayer(owner, target);
            PinCompanionPlayer(peer, observer);
        }

        if (!companionLockedAttackWarned)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsTalismanBat(npc)) continue;
                using var packet = new MemoryStream();
                using var writer = new BinaryWriter(packet);
                using var reader = new BinaryReader(packet);
                npc.ModNPC.SendExtraAI(writer);
                packet.Position = 0;
                int remaining = reader.ReadByte();
                if (remaining == 0) break;
                Vector2 aim = new(reader.ReadSingle(), reader.ReadSingle());
                if (Vector2.DistanceSquared(aim, -Vector2.UnitX) > 0.01f
                    || (local == null && (remaining != 25 || npc.localAI[0] != 95f)))
                {
                    FailWipe($"Unexpected talisman bat warning: {remaining} frames, aim {aim}");
                    return;
                }
                companionLockedAttackWarned = true;
                Report($"Loopback talisman bat warning {role} left");
                break;
            }
        }

        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (!IsBolt(bolt)) continue;
            if (!companionLockedAttackWarned || owner.Center.X < origin.X + 80f || !bolt.hostile
                || Vector2.DistanceSquared(bolt.velocity, -Vector2.UnitX * 5f) > 0.04f)
            {
                FailWipe($"Talisman bat bolt did not follow its warning after the target crossed: {bolt.velocity}, target {owner.Center}");
                return;
            }
            Report($"Loopback talisman bat bolt {role} left after target switched right");
            companionStep++;
            return;
        }
    }
}
