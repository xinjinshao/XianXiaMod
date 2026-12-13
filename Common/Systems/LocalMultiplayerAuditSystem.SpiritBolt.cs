using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class LocalMultiplayerAuditSystem
{
    private const int CompanionTalismanBatStep = 100;
    private const int CompanionTalismanBatHitStep = 102;
    private const int CompanionTalismanBatWallStep = 104;
    private const int CompanionGardenVineStep = 106;
    private const int CompanionGardenVineHitStep = 108;
    private const int CompanionGardenVineNearStep = 110;
    private const int CompanionGardenVineFarStep = 112;
    private const int CompanionSummonedVineStep = 114;
    private const int CompanionSummonedVineSourceLossStep = 116;
    private const int CompanionSummonedSoulStep = 124;
    private const int CompanionSummonedSoulHitStep = 126;
    private bool companionSpiritBoltSeen;
    private bool companionBatWarningCancelled;
    private bool companionBatWallVerified, companionBatRebuilding;
    private int companionBatWarningFrames;
    private int companionBatRebuildFrames;
    private bool companionVineWarningCancelled;
    private bool companionVineRangeVerified, companionVineRebuilding;
    private int companionVineWarningFrames;
    private int companionVineRecoveryFrames;
    private int companionVineSourceLossFrames;

    private void CheckCompanionSpiritBolt(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        bool soul = companionStep >= CompanionSummonedSoulStep;
        bool vine = companionStep is >= CompanionGardenVineStep and <= CompanionSummonedVineSourceLossStep + 1;
        bool summonedVine = vine && companionStep >= CompanionSummonedVineStep;
        bool summoned = soul || summonedVine;
        string enemy = soul ? "summoned soul" : summonedVine ? "summoned vine" : vine ? "garden vine" : "talisman bat";
        float targetDistance = vine || soul ? 208f : 112f;
        float boltSpeed = soul ? 7f : vine ? 6f : 5f;
        int warningTick = soul ? 70 : vine ? 105 : 95;
        bool IsAuditNpc(NPC npc) => soul ? LoopbackCompanionTarget.IsSummonedSoul(npc)
            : vine ? LoopbackCompanionTarget.IsGardenVine(npc) : LoopbackCompanionTarget.IsTalismanBat(npc);
        bool IsAuditParent(NPC npc) => soul ? LoopbackCompanionTarget.IsSummonedSoulParent(npc)
            : summonedVine && LoopbackCompanionTarget.IsGardenVineParent(npc);
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 left = origin - Vector2.UnitX * targetDistance;
        Vector2 right = origin + Vector2.UnitX * targetDistance;
        Vector2 observer = origin + Vector2.UnitY * 144f;
        int wallX = Main.spawnTileX - 4, wallY = CompanionWallY - 2;
        const int wallHeight = 5;
        bool IsBolt(Projectile bolt) => (soul ? bolt.ModProjectile is BossSpiritBoltProjectile : bolt.ModProjectile is EnemySpiritBoltProjectile)
            && Vector2.DistanceSquared(bolt.Center, origin) < 240f * 240f;

        if (companionStep % 2 != 0)
        {
            if (local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!IsAuditNpc(npc) && !IsAuditParent(npc)) continue;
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
            Report($"Loopback {enemy} cleanup {role} step={companionStep}");
            if (companionStep > (soul ? CompanionSummonedSoulHitStep : vine ? CompanionSummonedVineSourceLossStep : CompanionTalismanBatWallStep))
            {
                role = null;
                return;
            }
            companionLockedAttackSpawned = companionLockedAttackWarned = companionSpiritBoltSeen = false;
            companionPositionFrames = 0;
            companionVineWarningCancelled = false;
            companionVineWarningFrames = 0;
            companionVineRangeVerified = companionVineRebuilding = false;
            companionVineRecoveryFrames = 0;
            companionStep++;
            return;
        }

        bool expectHit = companionStep is CompanionGardenVineHitStep or CompanionTalismanBatHitStep or CompanionSummonedSoulHitStep;
        bool expectSourceLoss = companionStep == CompanionSummonedVineSourceLossStep;
        bool expectWall = companionStep == CompanionTalismanBatWallStep;
        bool expectRangeCancel = companionStep is CompanionGardenVineNearStep or CompanionGardenVineFarStep;
        Vector2 outsideRange = origin - Vector2.UnitX * (companionStep == CompanionGardenVineNearStep ? 144f : 512f);
        if (companionStep == CompanionGardenVineFarStep && companionVineRangeVerified && !companionVineRebuilding
            && File.Exists(Path.Combine(Main.SavePath, "garden-vine-reenter-range.enabled")))
        {
            companionVineRebuilding = true;
            companionLockedAttackWarned = false;
        }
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
        bool rebuilding = companionBatRebuilding || companionVineRebuilding;
        Vector2 target = rebuilding
            ? (companionLockedAttackWarned ? left : right)
            : (companionLockedAttackWarned && !expectHit && !expectWall && !expectRangeCancel && !expectSourceLoss ? right : left);
        if (expectRangeCancel && !companionVineRebuilding && companionVineWarningFrames >= 6) target = outsideRange;
        Vector2 direction = rebuilding ? Vector2.UnitX : -Vector2.UnitX;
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
                Report($"Loopback {enemy} ready {role} step={companionStep}");
        }
        else
        {
            if (!companionLockedAttackSpawned)
            {
                if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                    || Vector2.DistanceSquared(owner.Center, left) > 256f
                    || Vector2.DistanceSquared(peer.Center, observer) > 256f) return;
                var source = owner.GetSource_FromThis();
                if (summoned)
                {
                    int parentSlot = NPC.NewNPC(source, (int)origin.X, (int)origin.Y - 224,
                        soul ? ModContent.NPCType<MoonboneImmortal>() : ModContent.NPCType<GreenwoodMedicineKingEcho>(),
                        ai3: soul ? LoopbackCompanionTarget.SummonedSoulParentMarker : LoopbackCompanionTarget.GardenVineParentMarker,
                        Target: owner.whoAmI);
                    if (parentSlot >= Main.maxNPCs)
                    {
                        FailWipe($"Unable to spawn the {enemy} source");
                        return;
                    }
                    Main.npc[parentSlot].netUpdate = true;
                    source = Main.npc[parentSlot].GetSource_FromAI();
                }
                int slot = NPC.NewNPC(source, (int)origin.X, (int)origin.Y,
                    soul ? ModContent.NPCType<ArchivedImmortalSoul>() : vine ? ModContent.NPCType<HerbGardenVineSpirit>()
                        : ModContent.NPCType<TalismanBat>(),
                    ai3: soul ? LoopbackCompanionTarget.SummonedSoulMarker : vine ? LoopbackCompanionTarget.GardenVineMarker
                        : LoopbackCompanionTarget.TalismanBatMarker,
                    Target: owner.whoAmI);
                if (slot >= Main.maxNPCs)
                {
                    FailWipe($"Unable to spawn the {enemy}");
                    return;
                }
                Main.npc[slot].Center = origin;
                Main.npc[slot].netUpdate = true;
                companionLockedAttackSpawned = true;
            }
            PinCompanionPlayer(owner, target);
            PinCompanionPlayer(peer, observer);
        }

        if (!companionLockedAttackWarned || expectWall || expectRangeCancel)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!IsAuditNpc(npc)) continue;
                companionLockedAttackSpawned = true;
                if (companionBatRebuilding && local == null && npc.localAI[0] != companionBatRebuildFrames++ % 120)
                {
                    FailWipe($"Unexpected talisman bat charge timer after wall removal: {npc.localAI[0]}");
                    return;
                }
                if (rebuilding && companionLockedAttackWarned) break;
                using var packet = new MemoryStream();
                using var writer = new BinaryWriter(packet);
                using var reader = new BinaryReader(packet);
                npc.ModNPC.SendExtraAI(writer);
                packet.Position = vine || soul ? 13 : 0;
                int remaining = reader.ReadByte();
                if (companionLockedAttackWarned)
                {
                    if (expectRangeCancel)
                    {
                        float distance = Vector2.Distance(npc.Center, owner.Center);
                        bool outOfRange = companionStep == CompanionGardenVineNearStep ? distance < 160f : distance > 480f;
                        if (outOfRange && remaining == 0 && companionVineWarningFrames <= 18
                            && (local != null || (npc.localAI[1] == 104f
                                && Collision.CanHitLine(npc.position, npc.width, npc.height, owner.position, owner.width, owner.height))))
                            companionVineWarningCancelled = true;
                        break;
                    }
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && remaining == 0 && companionBatWarningFrames <= 18
                        && (local != null || npc.localAI[0] == 0f))
                        companionBatWarningCancelled = true;
                    break;
                }
                if (remaining == 0) break;
                Vector2 aim = new(reader.ReadSingle(), reader.ReadSingle());
                if (Vector2.DistanceSquared(aim, direction) > 0.01f
                    || (local == null && (remaining != 25 || npc.localAI[vine ? 1 : 0] != warningTick)))
                {
                    FailWipe($"Unexpected {enemy} warning: {remaining} frames, aim {aim}");
                    return;
                }
                if (summoned)
                {
                    packet.Position = 0;
                    bool bound = reader.ReadBoolean();
                    int parentSlot = reader.ReadInt16();
                    long session = reader.ReadInt64();
                    NPC parent = parentSlot >= 0 && parentSlot < Main.maxNPCs ? Main.npc[parentSlot] : null;
                    long parentSession = parent?.ModNPC switch
                    {
                        MoonboneImmortal moon => moon.SummonSession,
                        GreenwoodMedicineKingEcho king => king.SummonSession,
                        _ => 0
                    };
                    if (!bound || parent?.active != true || !IsAuditParent(parent) || session <= 0 || session != parentSession)
                    {
                        FailWipe($"Invalid {enemy} source on {role}: slot={parentSlot}, session={session}");
                        return;
                    }
                }
                companionLockedAttackWarned = true;
                Report(rebuilding ? $"Loopback {enemy} rebuilt warning {role} right"
                    : $"Loopback {enemy} warning {role} left step={companionStep}");
                break;
            }
        }

        if (!companionLockedAttackSpawned) return;
        if (companionVineRebuilding && companionLockedAttackWarned) companionVineRecoveryFrames++;
        bool hurt = owner.statLife < CompanionCultivatorLife;
        if (peer.statLife < CompanionCultivatorLife || (hurt && (!expectHit || !companionSpiritBoltSeen)))
        {
            FailWipe($"Unexpected {enemy} audit damage: target={owner.statLife} observer={peer.statLife}");
            return;
        }
        bool boltActive = false;
        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (!IsBolt(bolt)) continue;
            boltActive = true;
            if (expectSourceLoss && companionSpiritBoltSeen) continue;
            if ((expectWall || expectRangeCancel) && !rebuilding)
            {
                FailWipe($"The {enemy} fired despite the interrupted warning");
                return;
            }
            if (!companionLockedAttackWarned || Vector2.DistanceSquared(owner.Center, target) > 256f || !bolt.hostile
                || Vector2.DistanceSquared(bolt.velocity, direction * boltSpeed) > 0.04f
                || (companionBatRebuilding && local == null && !companionSpiritBoltSeen
                    && (companionBatRebuildFrames - 1) % 120 != 0)
                || (companionVineRebuilding && local == null && !companionSpiritBoltSeen
                    && companionVineRecoveryFrames != 26))
            {
                FailWipe($"The {enemy} bolt or target left the expected lane: {bolt.velocity}, target {owner.Center}");
                return;
            }
            companionSpiritBoltSeen = true;
            if (expectSourceLoss)
            {
                if (bolt.ModProjectile.CanDamage() != true)
                {
                    FailWipe($"The summoned vine bolt was already harmless before source removal on {role}");
                    return;
                }
                Report($"Loopback summoned vine live bolt {role}");
                continue;
            }
            if (expectHit || Vector2.Dot(bolt.Center - origin, direction) < targetDistance + 20f) continue;
            Report($"Loopback {enemy} {(rebuilding ? "rebuilt dodge" : "dodge")} {role} target={owner.statLife} observer={peer.statLife}");
            companionStep++;
            return;
        }
        if (expectSourceLoss && companionSpiritBoltSeen)
        {
            companionVineSourceLossFrames++;
            if (companionVineSourceLossFrames == 10 && local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsGardenVineParent(npc)) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
            }
            if (companionVineSourceLossFrames < 45) return;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!IsAuditNpc(npc) && !LoopbackCompanionTarget.IsGardenVineParent(npc)) continue;
                FailWipe($"A summoned vine or its source remained active on {role}");
                return;
            }
            if (boltActive)
            {
                FailWipe($"A summoned vine bolt remained active on {role}");
                return;
            }
            Report($"Loopback summoned vine source loss {role} target={owner.statLife} observer={peer.statLife}");
            companionStep++;
            return;
        }
        if (expectRangeCancel && companionLockedAttackWarned && !companionVineRangeVerified)
        {
            if (++companionVineWarningFrames < 40 || !companionVineWarningCancelled) return;
            Report($"Loopback garden vine range {role} step={companionStep} target={owner.statLife} observer={peer.statLife}");
            if (companionStep == CompanionGardenVineFarStep) companionVineRangeVerified = true;
            else companionStep++;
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
        Report($"Loopback {enemy} hit {role} target={owner.statLife} observer={peer.statLife}");
        companionStep++;
    }
}
