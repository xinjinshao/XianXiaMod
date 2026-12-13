using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.ExpertRewards;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private Item catalogEquipmentItem;
    private int catalogEquipmentTicks;
    private (Item Functional, Item Duplicate, Item Social) catalogOriginalEquipment;
    private Vector3 catalogEquipmentBaseline;
    private Vector3 catalogEquipmentExpected;

    private bool CheckCatalogEquipment(Player player)
    {
        const int functional = 3, duplicate = 4, social = 13;
        int tick = ++catalogEquipmentTicks;
        if (tick % 3 != 1) return false;
        string name = catalogEquipmentItem.ModItem.Name;
        Vector3 actual = ReadExpertRewardStats(player, name);
        if (tick == 1)
        {
            catalogOriginalEquipment = (player.armor[functional], player.armor[duplicate], player.armor[social]);
            if (!catalogOriginalEquipment.Functional.IsAir || !catalogOriginalEquipment.Duplicate.IsAir
                || !catalogOriginalEquipment.Social.IsAir)
            {
                FailWipe($"Expert reward test requires empty equipment slots on {role}");
                return false;
            }
            catalogEquipmentBaseline = actual;
            catalogEquipmentExpected = actual + ExpectedExpertRewardDelta(player, actual, name);
            // Use the reward's base item so a random accessory prefix cannot skew the stat delta.
            player.armor[functional] = new Item(catalogEquipmentItem.type);
            return false;
        }

        Vector3 expected = tick == 10 ? catalogEquipmentBaseline : catalogEquipmentExpected;
        if (Vector3.DistanceSquared(actual, expected) > 0.000001f)
        {
            FailWipe($"Expert reward {name} on {role} at tick {tick}: expected={expected}, actual={actual}");
            return false;
        }
        if (tick == 4)
        {
            player.armor[duplicate] = new Item(catalogEquipmentItem.type);
            return false;
        }
        if (tick == 7)
        {
            player.armor[functional] = catalogOriginalEquipment.Functional;
            player.armor[duplicate] = catalogOriginalEquipment.Duplicate;
            player.armor[social] = new Item(catalogEquipmentItem.type);
            return false;
        }
        player.armor[social] = catalogOriginalEquipment.Social;
        catalogEquipmentItem = null;
        Report($"Loopback expert accessory {role} {name} equipped duplicate vanity");
        return true;
    }

    private static Vector3 ReadExpertRewardStats(Player p, string name)
    {
        XianXiaPlayer cultivation = p.GetModPlayer<XianXiaPlayer>();
        return name switch
        {
            nameof(VeinCoilCharm) => new(cultivation.spiritualEnergyRegenBonus, (int)p.statDefense, 0),
            nameof(GardenLifeCharm) => new(p.lifeRegen, p.buffImmune[BuffID.Poisoned] ? 1 : 0, 0),
            nameof(FurnaceHeatGuard) => new((int)p.statDefense, p.buffImmune[BuffID.OnFire] ? 1 : 0, 0),
            nameof(TribulationConductor) => new(cultivation.spiritualEnergyCostMultiplier, p.endurance, 0),
            nameof(JiaoStormStride) => new(p.moveSpeed, p.jumpSpeedBoost, 0),
            nameof(AbyssSpiritLens) => new(cultivation.spiritualEnergyRegenBonus, p.GetDamage(DamageClass.Magic).Additive, 0),
            nameof(FormlessSwordEmblem) => new(p.GetDamage(DamageClass.Melee).Additive, p.GetArmorPenetration(DamageClass.Melee), 0),
            nameof(MedicineKingLifeSeal) => new(p.lifeRegen, cultivation.spiritualEnergyRegenBonus, 0),
            nameof(HeavenTabletBulwark) => new(p.endurance, p.noKnockback ? 1 : 0, 0),
            nameof(InspectorQuiverSeal) => new(p.GetDamage(DamageClass.Ranged).Additive, p.GetArmorPenetration(DamageClass.Ranged), 0),
            nameof(MoonboneSpiritBond) => new(p.maxMinions, p.GetDamage(DamageClass.Summon).Additive, 0),
            nameof(OldHeavenResonator) => new(p.GetDamage(DamageClass.Generic).Additive, (int)p.statDefense, cultivation.spiritualEnergyRegenBonus),
            _ => throw new System.InvalidOperationException($"Missing expert reward fixture for {name}")
        };
    }

    private static int DefenseIncrease(Player player, int flat)
    {
        var defense = player.statDefense;
        defense += flat;
        return (int)defense - (int)player.statDefense;
    }

    private static Vector3 ExpectedExpertRewardDelta(Player player, Vector3 baseline, string name) => name switch
    {
        nameof(VeinCoilCharm) => new(1, DefenseIncrease(player, 2), 0),
        nameof(GardenLifeCharm) => new(2, 1 - baseline.Y, 0),
        nameof(FurnaceHeatGuard) => new(DefenseIncrease(player, 6), 1 - baseline.Y, 0),
        nameof(TribulationConductor) => new(baseline.X * -0.08f, 0.03f, 0),
        nameof(JiaoStormStride) => new(0.12f, 1.5f, 0),
        nameof(AbyssSpiritLens) => new(2, 0.06f, 0),
        nameof(FormlessSwordEmblem) => new(0.08f, 8, 0),
        nameof(MedicineKingLifeSeal) => new(4, 1, 0),
        nameof(HeavenTabletBulwark) => new(0.06f, 1 - baseline.Y, 0),
        nameof(InspectorQuiverSeal) => new(0.08f, 8, 0),
        nameof(MoonboneSpiritBond) => new(1, 0.08f, 0),
        nameof(OldHeavenResonator) => new(0.10f, DefenseIncrease(player, 6), 2),
        _ => throw new System.InvalidOperationException($"Missing expert reward expectation for {name}")
    };
}
