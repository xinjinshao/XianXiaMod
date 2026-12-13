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
    private const int CompanionTalismanBatHitStep = 102;
    private const int CompanionTalismanBatWallStep = 104;
    private bool companionBatBoltSeen;
    private bool companionBatWarningCancelled;
    private bool companionBatWallVerified, companionBatRebuilding;
    private int companionBatWarningFrames;
    private int companionBatRebuildFrames;

    private void CheckCompanionTalismanBat(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 left = origin - Vector2.UnitX * 112f;
        Vector2 right = origin + Vector2.UnitX * 112f;
        Vector2 observer = origin + Vector2.UnitY * 144f;
        int wallX = Main.spawnTileX - 4, wallY = CompanionWallY - 2;
        const int wallHeight = 5;
        bool IsBolt(Projectile bolt) => bolt.ModProjectile is EnemySpiritBoltProjectile
            && Vector2.DistanceSquared(bolt.Center, origin) < 240f * 240f;

        if (companionStep % 2 != 0)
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
                if (companionAttackWallPlaced)
                {
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                }
            }
            else if (companionReturnPosition is { } previous)
            {
                PinCompanionPlayer(local, previous);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback talisman bat cleanup {role} step={companionStep}");
            if (companionStep > CompanionTalismanBatWallStep)
            {
                role = null;
                return;
            }
            companionLockedAttackSpawned = companionLockedAttackWarned = companionBatBoltSeen = false;
            companionPositionFrames = 0;
            companionStep++;
            return;
        }

        bool expectHit = companionStep == CompanionTalismanBatHitStep;
        bool expectWall = companionStep == CompanionTalismanBatWallStep;
        if (expectWall && companionBatWallVerified && !companionBatRebuilding)
        {
            if (local == null && File.Exists(Path.Combine(Main.SavePath, "talisman-bat-remove-wall.enabled")))
            {
                for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                companionAttackWallPlaced = false;
            }
            if (!WorldGen.SolidTile(wallX, CompanionWallY))
            {
                companionBatRebuilding = true;
                companionLockedAttackWarned = false;
                companionBatWarningFrames = 0;
            }
        }
        Vector2 target = companionBatRebuilding
            ? (companionLockedAttackWarned ? left : right)
            : (companionLockedAttackWarned && !expectHit && !expectWall ? right : left);
        Vector2 direction = companionBatRebuilding ? Vector2.UnitX : -Vector2.UnitX;
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, local == owner ? target : observer);
            if (companionPositionFrames == 0)
            {
                local.ConsumedLifeCrystals = 15;
                local.statLife = local.statLifeMax2 = CompanionCultivatorLife;
                local.immune = false;
                local.immuneTime = 0;
                System.Array.Clear(local.hurtCooldowns);
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
            }
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (companionPositionFrames == 120)
                Report($"Loopback talisman bat ready {role} step={companionStep}");
        }
        else
        {
            if (!companionLockedAttackSpawned)
            {
                if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                    || Vector2.DistanceSquared(owner.Center, left) > 256f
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

        if (!companionLockedAttackWarned || expectWall)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsTalismanBat(npc)) continue;
                companionLockedAttackSpawned = true;
                if (companionBatRebuilding && local == null && npc.localAI[0] != companionBatRebuildFrames++ % 120)
                {
                    FailWipe($"Unexpected talisman bat charge timer after wall removal: {npc.localAI[0]}");
                    return;
                }
                if (companionBatRebuilding && companionLockedAttackWarned) break;
                using var packet = new MemoryStream();
                using var writer = new BinaryWriter(packet);
                using var reader = new BinaryReader(packet);
                npc.ModNPC.SendExtraAI(writer);
                packet.Position = 0;
                int remaining = reader.ReadByte();
                if (companionLockedAttackWarned)
                {
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && remaining == 0 && companionBatWarningFrames <= 18
                        && (local != null || npc.localAI[0] == 0f))
                        companionBatWarningCancelled = true;
                    break;
                }
                if (remaining == 0) break;
                Vector2 aim = new(reader.ReadSingle(), reader.ReadSingle());
                if (Vector2.DistanceSquared(aim, direction) > 0.01f
                    || (local == null && (remaining != 25 || npc.localAI[0] != 95f)))
                {
                    FailWipe($"Unexpected talisman bat warning: {remaining} frames, aim {aim}");
                    return;
                }
                companionLockedAttackWarned = true;
                Report(companionBatRebuilding ? $"Loopback talisman bat rebuilt warning {role} right"
                    : $"Loopback talisman bat warning {role} left step={companionStep}");
                break;
            }
        }

        if (!companionLockedAttackSpawned) return;
        bool hurt = owner.statLife < CompanionCultivatorLife;
        if (peer.statLife < CompanionCultivatorLife || (hurt && (!expectHit || !companionBatBoltSeen)))
        {
            FailWipe($"Unexpected talisman bat audit damage: target={owner.statLife} observer={peer.statLife}");
            return;
        }
        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (!IsBolt(bolt)) continue;
            if (expectWall && !companionBatRebuilding)
            {
                FailWipe("The talisman bat fired despite the wall interrupting its warning");
                return;
            }
            if (!companionLockedAttackWarned || Vector2.DistanceSquared(owner.Center, target) > 256f || !bolt.hostile
                || Vector2.DistanceSquared(bolt.velocity, direction * 5f) > 0.04f
                || (companionBatRebuilding && local == null && !companionBatBoltSeen
                    && (companionBatRebuildFrames - 1) % 120 != 0))
            {
                FailWipe($"Talisman bat bolt or target left the expected lane: {bolt.velocity}, target {owner.Center}");
                return;
            }
            companionBatBoltSeen = true;
            if (expectHit || Vector2.Dot(bolt.Center - origin, direction) < 132f) continue;
            Report($"Loopback talisman bat {(companionBatRebuilding ? "rebuilt dodge" : "dodge")} {role} target={owner.statLife} observer={peer.statLife}");
            companionStep++;
            return;
        }
        if (expectWall && !companionBatRebuilding && companionLockedAttackWarned && !companionBatWallVerified)
        {
            if (++companionBatWarningFrames == 7 && local == null)
            {
                for (int y = wallY; y < wallY + wallHeight; y++)
                {
                    if (!Main.tile[wallX, y].HasTile) continue;
                    FailWipe("The talisman bat wall audit needs empty tiles");
                    return;
                }
                for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                companionAttackWallPlaced = true;
            }
            if (companionBatWarningFrames < 40 || !companionBatWarningCancelled) return;
            Report($"Loopback talisman bat wall {role} target={owner.statLife} observer={peer.statLife}");
            companionBatWallVerified = true;
            return;
        }
        if (!expectHit || !hurt) return;
        Report($"Loopback talisman bat hit {role} target={owner.statLife} observer={peer.statLife}");
        companionStep++;
    }
}
