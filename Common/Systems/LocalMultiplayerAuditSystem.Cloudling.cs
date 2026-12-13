using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionCloudlingStep = 118;
    private const int CompanionCloudlingSourceLossStep = 120;
    private const int CompanionCloudlingWarningLossStep = 122;
    private bool companionCloudlingSpawned, companionCloudlingWarningSeen;
    private int companionCloudlingStrikeFrames;
    private int companionCloudlingWarningFrames;

    private void CheckCompanionCloudling(Player owner, Player peer, Player local)
    {
        Vector2 target = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 observer = target + Vector2.UnitX * 144f;
        bool expectSourceLoss = companionStep >= CompanionCloudlingSourceLossStep;
        bool cancelWarning = companionStep == CompanionCloudlingWarningLossStep;
        bool IsAttack(Projectile p) => p.ModProjectile is TribulationWarningLineProjectile or TribulationLightningProjectile
            && System.Math.Abs(p.Center.X - target.X) < 2f;
        if (companionStep % 2 != 0)
        {
            if (local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsCloudling(npc) && !LoopbackCompanionTarget.IsCloudlingParent(npc)) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
                foreach (Projectile attack in Main.ActiveProjectiles)
                    if (IsAttack(attack)) attack.Kill();
            }
            else if (companionReturnPosition is { } position)
            {
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback cloudling cleanup {role} step={companionStep}");
            if (companionStep > CompanionCloudlingWarningLossStep) role = null;
            else
            {
                companionCloudlingSpawned = companionCloudlingWarningSeen = false;
                companionCloudlingStrikeFrames = companionPositionFrames = 0;
                companionCloudlingWarningFrames = 0;
                companionStep++;
            }
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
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
                local.ClearBuff(ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>());
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
                NetMessage.SendData(MessageID.PlayerBuffs, number: local.whoAmI);
            }
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (companionPositionFrames == 120)
                Report($"Loopback cloudling ready {role} step={companionStep}");
        }
        else
        {
            if (!companionCloudlingSpawned)
            {
                if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                    || Vector2.DistanceSquared(owner.Center, target) > 256f
                    || Vector2.DistanceSquared(peer.Center, observer) > 256f) return;
                Vector2 bossPosition = target + new Vector2(192, -272);
                int boss = NPC.NewNPC(owner.GetSource_FromThis(), (int)bossPosition.X, (int)bossPosition.Y,
                    ModContent.NPCType<TribulationCloudAvatar>(), ai3: LoopbackCompanionTarget.CloudlingParentMarker,
                    Target: owner.whoAmI);
                if (boss >= Main.maxNPCs)
                {
                    FailWipe("Unable to spawn cloudling source boss");
                    return;
                }
                int cloudling = NPC.NewNPC(Main.npc[boss].GetSource_FromAI(), (int)bossPosition.X - 96, (int)bossPosition.Y,
                    ModContent.NPCType<TribulationCloudling>(), ai3: LoopbackCompanionTarget.CloudlingMarker,
                    Target: owner.whoAmI);
                if (cloudling >= Main.maxNPCs)
                {
                    FailWipe("Unable to spawn bound cloudling");
                    return;
                }
                Main.npc[boss].netUpdate = Main.npc[cloudling].netUpdate = true;
                int warning = Projectile.NewProjectile(Main.npc[cloudling].GetSource_FromAI(), target, Vector2.Zero,
                    ModContent.ProjectileType<TribulationWarningLineProjectile>(), 10, 0f);
                if (warning >= Main.maxProjectiles)
                {
                    FailWipe("Unable to spawn bound cloudling warning");
                    return;
                }
                companionCloudlingSpawned = true;
            }
            PinCompanionPlayer(owner, target);
            PinCompanionPlayer(peer, observer);
        }

        bool attackActive = false;
        foreach (Projectile attack in Main.ActiveProjectiles)
        {
            if (!IsAttack(attack)) continue;
            attackActive = true;
            if (attack.ModProjectile is TribulationWarningLineProjectile && !companionCloudlingWarningSeen)
            {
                companionCloudlingWarningSeen = true;
                Report($"Loopback cloudling warning {role} step={companionStep}");
            }
            if (cancelWarning && attack.ModProjectile is TribulationLightningProjectile)
            {
                FailWipe($"A cancelled cloudling warning released lightning on {role}");
                return;
            }
            if (attack.ModProjectile is TribulationLightningProjectile && companionCloudlingStrikeFrames == 0
                && attack.ModProjectile.CanDamage() == true)
            {
                if (!companionCloudlingWarningSeen)
                {
                    FailWipe($"Cloudling strike appeared without a warning on {role}");
                    return;
                }
                companionCloudlingStrikeFrames = 1;
                Report($"Loopback cloudling strike {role} step={companionStep}");
            }
        }
        if (!companionCloudlingWarningSeen) return;
        bool hurt = owner.statLife < CompanionCultivatorLife;
        if (peer.statLife < CompanionCultivatorLife || (hurt && (expectSourceLoss || companionCloudlingStrikeFrames == 0)))
        {
            FailWipe($"Unexpected cloudling audit damage: target={owner.statLife} observer={peer.statLife}");
            return;
        }
        if (!cancelWarning && companionCloudlingStrikeFrames == 0) return;
        if (expectSourceLoss)
        {
            int elapsed = cancelWarning ? ++companionCloudlingWarningFrames : ++companionCloudlingStrikeFrames;
            if (elapsed == 10 && local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsCloudlingParent(npc)) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
            }
            if (elapsed < 65) return;
            if (attackActive)
            {
                FailWipe($"The cancelled cloudling attack remained active on {role}");
                return;
            }
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsCloudling(npc) && !LoopbackCompanionTarget.IsCloudlingParent(npc)) continue;
                FailWipe($"The cloudling or its source remained active on {role}");
                return;
            }
            string result = cancelWarning ? "warning loss" : "source loss";
            Report($"Loopback cloudling {result} {role} target={owner.statLife} observer={peer.statLife}");
        }
        else
        {
            if (!hurt) return;
            Report($"Loopback cloudling hit {role} target={owner.statLife} observer={peer.statLife}");
        }
        companionStep++;
    }
}
