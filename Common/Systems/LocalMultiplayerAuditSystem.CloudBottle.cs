using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionCloudBottleStep = 128;
    private const int CompanionCloudBottleUnequippedStep = 130;
    private const int CloudBottleSlot = 3;
    private int cloudBottleShotFrames, cloudBottleVolleyFrames, cloudBottleVolleys;
    private Item cloudBottleOriginalItem;

    private void CheckCompanionCloudBottle(Player owner, Player peer, Player local)
    {
        Vector2 target = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 observer = target + Vector2.UnitX * 144f;
        bool IsBolt(Projectile bolt) => bolt.type == ProjectileID.MartianTurretBolt
            && System.Math.Abs(bolt.Center.X - target.X) < 4f;
        if (companionStep % 2 != 0)
        {
            if (local == null)
            {
                foreach (Projectile bolt in Main.ActiveProjectiles)
                    if (IsBolt(bolt)) bolt.Kill();
            }
            else if (companionReturnPosition is { } position)
            {
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                if (companionStep > CompanionCloudBottleUnequippedStep && local == owner)
                {
                    local.armor[CloudBottleSlot] = cloudBottleOriginalItem;
                    SendCloudBottleEquipment(local);
                }
            }
            Report($"Loopback cloud bottle cleanup {role} step={companionStep}");
            if (companionStep > CompanionCloudBottleUnequippedStep) role = null;
            else
            {
                companionPositionFrames = cloudBottleShotFrames = cloudBottleVolleyFrames = cloudBottleVolleys = 0;
                companionStep++;
            }
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        bool equipped = companionStep == CompanionCloudBottleStep;
        int bottleType = ModContent.ItemType<TribulationCloudBottle>();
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
                local.ClearBuff(BuffID.Electrified);
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
                NetMessage.SendData(MessageID.PlayerBuffs, number: local.whoAmI);
                if (local == owner)
                {
                    cloudBottleOriginalItem ??= owner.armor[CloudBottleSlot];
                    owner.armor[CloudBottleSlot] = equipped ? new Item(bottleType) : new Item();
                    SendCloudBottleEquipment(owner);
                }
            }
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (companionPositionFrames == 120)
            {
                if (local == owner && owner.buffImmune[BuffID.Electrified] != equipped)
                {
                    FailWipe("Cloud bottle equipment did not refresh Electrified immunity");
                    return;
                }
                Report($"Loopback cloud bottle ready {role} step={companionStep}");
            }
        }
        else
        {
            if (cloudBottleVolleys == 0 && (owner.statLife != CompanionCultivatorLife
                || peer.statLife != CompanionCultivatorLife || Vector2.DistanceSquared(owner.Center, target) > 256f
                || Vector2.DistanceSquared(peer.Center, observer) > 256f
                || (equipped ? owner.armor[CloudBottleSlot].type != bottleType : !owner.armor[CloudBottleSlot].IsAir))) return;
            PinCompanionPlayer(owner, target);
            PinCompanionPlayer(peer, observer);
            if (cloudBottleVolleyFrames++ % 90 == 0 && (!equipped || cloudBottleVolleys == 0)
                && !owner.HasBuff(BuffID.Electrified))
            {
                if (++cloudBottleVolleys > 10)
                {
                    FailWipe("Tesla Turret bolts never inflicted Electrified in the unequipped control");
                    return;
                }
                int slot = Projectile.NewProjectile(owner.GetSource_Misc("CloudBottleLoopback"), target - Vector2.UnitY * 96f,
                    Vector2.UnitY * 10f, ProjectileID.MartianTurretBolt, 8, 0f);
                if (slot >= Main.maxProjectiles)
                {
                    FailWipe("Unable to spawn the Tesla Turret bolt");
                    return;
                }
            }
        }

        if (cloudBottleShotFrames == 0)
        {
            foreach (Projectile bolt in Main.ActiveProjectiles)
            {
                if (!IsBolt(bolt)) continue;
                cloudBottleShotFrames = 1;
                break;
            }
            if (cloudBottleShotFrames == 0) return;
        }
        cloudBottleShotFrames++;
        bool electrified = owner.HasBuff(BuffID.Electrified);
        if ((equipped && electrified) || peer.HasBuff(BuffID.Electrified) || peer.statLife < CompanionCultivatorLife)
        {
            FailWipe($"Unexpected Tesla Turret bolt result on {role}");
            return;
        }
        if (owner.statLife >= CompanionCultivatorLife || (equipped ? cloudBottleShotFrames < 65 : !electrified)) return;
        Report($"Loopback cloud bottle {(equipped ? "protected" : "unequipped")} {role} target={owner.statLife} electrified={electrified} observer={peer.statLife}");
        companionStep++;
    }

    private static void SendCloudBottleEquipment(Player player) =>
        NetMessage.SendData(MessageID.SyncEquipment, number: player.whoAmI, number2: PlayerItemSlotID.Armor0 + CloudBottleSlot);
}
