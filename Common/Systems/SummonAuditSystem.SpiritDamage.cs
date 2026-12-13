using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSpiritDamageProfile(Action<bool, string> check)
    {
        const int frames = 600;
        var items = new[]
        {
            ModContent.ItemType<SmallArtifactPendant>(), ModContent.ItemType<FurnaceAshSpiritContract>(),
            ModContent.ItemType<StarAbyssLarvaContract>(), ModContent.ItemType<NascentSoulCloneTalisman>(),
            ModContent.ItemType<CelestialPuppetToken>(), ModContent.ItemType<ArchivedImmortalSoulContract>()
        };
        int nascent = ModContent.ItemType<NascentSoulCloneTalisman>();
        int archived = ModContent.ItemType<ArchivedImmortalSoulContract>();
        var context = (Main.netMode, Main.myPlayer, Main.rand, Main.combatText);
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        Player previous = Main.player[0];
        var npcs = (NPC[])Main.npc.Clone();
        var previousProjectiles = Main.projectile.Where(projectile => projectile.active).ToHashSet();
        void ClearProjectiles()
        {
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (!previousProjectiles.Contains(projectile)) projectile.active = false;
        }

        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            Main.combatText = context.combatText.Select(_ => new CombatText { active = true }).ToArray();
            for (int slot = 0; slot < Main.maxNPCs; slot++) Main.npc[slot] = new NPC { whoAmI = slot };
            Vector2 center = new(Main.maxTilesX * 8, 400);
            foreach (int type in items)
            foreach (var (defense, clustered) in new[] { (0, false), (20, false), (20, true) })
            {
                if (clustered && type != nascent && type != archived) continue;
                Main.rand = new Terraria.Utilities.UnifiedRandom(2583);
                var actor = new Player { whoAmI = 0, active = true, maxMinions = 2, statMana = 100, Center = center };
                Main.player[0] = actor;
                var targets = clustered
                    ? new[] { CreateTarget(0, 0), CreateTarget(1, -52), CreateTarget(2, 52) }
                    : new[] { CreateTarget(0, 0) };
                NPC target = targets[0];
                actor.MinionAttackTargetNPC = target.whoAmI;
                Item item = actor.inventory[0] = new Item(type);
                string name = item.ModItem.Name;
                check(Collision.CanHitLine(actor.position, actor.width, actor.height, target.position, target.width, target.height),
                    $"native spirit damage profile has a clear firing lane for {name}");
                check(item.ModItem.CanUseItem(actor) && actor.CheckMana(item, pay: true, blockQuickMana: true),
                    $"native spirit damage profile can pay and summon {name}");
                item.ModItem.Shoot(actor, new EntitySource_ItemUse_WithAmmo(actor, item, 0), center, Vector2.Zero,
                    item.shoot, item.damage, item.knockBack);
                Projectile spirit = Main.projectile.Single(projectile => projectile.active && !previousProjectiles.Contains(projectile)
                    && projectile.owner == 0 && projectile.type == item.shoot);

                int contactDamage = 0, boltDamage = 0;
                for (int frame = 0; frame < frames; frame++)
                {
                    // The target stays still, but ordinary owner immunity still elapses between updates.
                    foreach (NPC enemy in targets)
                        if (enemy.immune[0] > 0) enemy.immune[0]--;
                    actor.slotsMinions = 0;
                    int before = target.life;
                    spirit.Update(spirit.whoAmI);
                    contactDamage += before - target.life;
                    before = target.life;
                    foreach (Projectile shot in Main.ActiveProjectiles)
                        if (shot.owner == 0 && shot.ModProjectile is ContractSpiritBolt && !previousProjectiles.Contains(shot))
                            shot.Update(shot.whoAmI);
                    boltDamage += before - target.life;
                }
                bool ranged = spirit.ModProjectile is StarAbyssSpirit or FanContractSpirit;
                check(spirit.active && target.active && (ranged ? boltDamage > 0 && contactDamage == 0 : contactDamage > 0 && boltDamage == 0),
                    FormattableString.Invariant($"native spirit damage profile: {name}; defense={defense}; frames={frames}; slots={spirit.minionSlots}; contact={contactDamage}; bolts={boltDamage}"));
                if (clustered)
                {
                    int upper = targets[1].lifeMax - targets[1].life;
                    int lower = targets[2].lifeMax - targets[2].life;
                    check(targets.All(enemy => enemy.active) && (type == archived ? upper > 0 && lower > 0 : upper == 0 && lower == 0),
                        FormattableString.Invariant($"native spirit side coverage: {name}; defense={defense}; frames={frames}; marked={boltDamage}; upper={upper}; lower={lower}"));
                }
                if (defense == 0)
                    AuditSpiritEquipmentDamage(check, actor, item, spirit, target);
                ClearProjectiles();
                foreach (NPC enemy in targets) enemy.active = false;

                NPC CreateTarget(int slot, float heightOffset)
                {
                    var enemy = new NPC();
                    enemy.SetDefaults(NPCID.BlueSlime);
                    enemy.active = true;
                    enemy.whoAmI = slot;
                    enemy.life = enemy.lifeMax = 100000;
                    enemy.defense = defense;
                    enemy.knockBackResist = 0;
                    enemy.Center = center + new Vector2(340, heightOffset);
                    Main.npc[slot] = enemy;
                    return enemy;
                }
            }
        }
        finally
        {
            ClearProjectiles();
            npcs.CopyTo(Main.npc, 0);
            Main.player[0] = previous;
            (Main.netMode, Main.myPlayer, Main.rand, Main.combatText) = context;
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
        }
    }

    private static void AuditSpiritEquipmentDamage(Action<bool, string> check, Player actor, Item item, Projectile spirit, NPC target)
    {
        const int capacitySlot = 3, contractSlot = 4, vanitySlot = 14;
        // Keep the two-slot spirit legal throughout the test without adding summon damage.
        actor.armor[capacitySlot] = new Item(ItemID.PygmyNecklace);
        UpdateEquipment();
        int original = spirit.originalDamage;
        int identity = spirit.identity;
        int baseDamage = actor.GetWeaponDamage(item);
        string name = item.ModItem.Name;
        check(spirit.damage == baseDamage && original == item.damage && actor.maxMinions == 2,
            $"native spirit damage matches the unbuffed weapon for {name}");

        var (interval, shotCount) = spirit.ModProjectile switch
        {
            StarAbyssSpirit => (60, 1),
            NascentSoulSpirit => (75, 2),
            ArchivedSoulSpirit => (90, 3),
            _ => (0, 0)
        };
        Projectile[] unbuffedBolts = FireAndCheckBolts(baseDamage);

        var accessory = new Item(ModContent.ItemType<ArchivedImmortalSoulContract>());
        actor.armor[contractSlot] = accessory;
        UpdateEquipment();
        int equippedDamage = actor.GetWeaponDamage(item);
        actor.slotsMinions = 0;
        spirit.Update(spirit.whoAmI);
        check(equippedDamage > baseDamage && spirit.damage == equippedDamage && actor.maxMinions == 4,
            $"native spirit damage follows equipped summon bonus for {name}; base={baseDamage}; expected={equippedDamage}; actual={spirit.damage}");
        CheckInFlightBolts(unbuffedBolts, baseDamage);
        int[] unbuffedHits = MeasureBoltHits(unbuffedBolts);
        Projectile[] boostedBolts = FireAndCheckBolts(equippedDamage);

        UpdateEquipment();
        spirit.Update(spirit.whoAmI);
        check(actor.GetWeaponDamage(item) == equippedDamage && spirit.damage == equippedDamage && actor.maxMinions == 4,
            $"native spirit equipment bonus applies once across repeated updates for {name}");

        actor.armor[contractSlot] = new Item();
        actor.armor[vanitySlot] = accessory;
        UpdateEquipment();
        spirit.Update(spirit.whoAmI);
        check(actor.GetWeaponDamage(item) == baseDamage && spirit.damage == baseDamage && actor.maxMinions == 2,
            $"native vanity accessory grants neither spirit damage nor slots for {name}");
        CheckInFlightBolts(boostedBolts, equippedDamage);
        int[] boostedHits = MeasureBoltHits(boostedBolts);
        Projectile[] returnedBolts = FireAndCheckBolts(baseDamage);
        if (shotCount != 0)
        {
            int[] returnedHits = MeasureBoltHits(returnedBolts);
            int expectedHits = shotCount == 2 ? 2 : 1;
            check(unbuffedHits.Length == expectedHits && boostedHits.Length == expectedHits
                && unbuffedHits.Zip(boostedHits).All(hit => hit.First > 0 && hit.Second > hit.First)
                && returnedHits.SequenceEqual(unbuffedHits),
                $"native spirit bolt hits track launch stats across equipment changes for {name}; "
                + $"unbuffed={string.Join("/", unbuffedHits)}; boosted={string.Join("/", boostedHits)}; returned={string.Join("/", returnedHits)}");
        }

        actor.armor[vanitySlot] = new Item();
        UpdateEquipment();
        spirit.Update(spirit.whoAmI);
        check(spirit.active && spirit.identity == identity && spirit.originalDamage == original && spirit.damage == baseDamage
            && actor.GetWeaponDamage(item) == baseDamage && actor.maxMinions == 2,
            $"native spirit stays at baseline after clearing the vanity slot without resummoning {name}");

        if (spirit.ModProjectile is ArchivedSoulSpirit)
        {
            var newcomer = new Item(ModContent.ItemType<SmallArtifactPendant>());
            actor.armor[capacitySlot] = new Item();
            UpdateEquipment();
            check(actor.maxMinions == 1 && spirit.active && actor.slotsMinions == 0
                && !newcomer.ModItem.CanUseItem(actor) && !item.ModItem.CanUseItem(actor),
                "native archived spirit blocks new summons immediately after equipment capacity drops, before slot recount");

            actor.armor[contractSlot] = accessory;
            UpdateEquipment();
            check(actor.maxMinions == 3 && spirit.active && spirit.identity == identity
                && newcomer.ModItem.CanUseItem(actor) && !item.ModItem.CanUseItem(actor),
                "native capacity restoration allows one-slot spirit but rejects another two-slot spirit");
            newcomer.ModItem.Shoot(actor, new EntitySource_ItemUse_WithAmmo(actor, newcomer, 0), actor.Center, Vector2.Zero,
                newcomer.shoot, actor.GetWeaponDamage(newcomer), newcomer.knockBack);
            check(Main.projectile.Count(shot => shot.active && shot.owner == actor.whoAmI && shot.type == newcomer.shoot) == 1
                && spirit.active && spirit.identity == identity && !newcomer.ModItem.CanUseItem(actor),
                "native restored third slot accepts one companion and immediately denies a further summon");
        }

        void UpdateEquipment()
        {
            actor.ResetEffects();
            PlayerLoader.ResetEffects(actor);
            actor.UpdateEquips(actor.whoAmI);
            actor.UpdateArmorSets(actor.whoAmI);
            actor.slotsMinions = 0;
        }

        int BoltDamage(int damage) => shotCount == 1 ? damage : damage * 3 / 4;

        Projectile[] FireAndCheckBolts(int damage)
        {
            if (shotCount == 0) return Array.Empty<Projectile>();
            var existing = Main.projectile.Where(shot => shot.active).ToHashSet();
            spirit.ai[0] = interval - 1;
            actor.slotsMinions = 0;
            spirit.Update(spirit.whoAmI);
            Projectile[] bolts = Main.projectile
                .Where(shot => shot.active && !existing.Contains(shot) && shot.owner == spirit.owner && shot.ModProjectile is ContractSpiritBolt)
                .ToArray();
            check(bolts.Length == shotCount && bolts.All(shot => shot.damage == BoltDamage(damage)),
                $"native spirit fires {shotCount} bolts at {BoltDamage(damage)} damage with current summon stats for {name}");
            return bolts;
        }

        void CheckInFlightBolts(Projectile[] bolts, int damage)
        {
            if (shotCount == 0) return;
            foreach (Projectile bolt in bolts)
                bolt.Update(bolt.whoAmI);
            check(bolts.Length == shotCount && bolts.All(shot => shot.active && shot.damage == BoltDamage(damage)),
                $"native spirit bolts retain their launch damage {BoltDamage(damage)} after a summon stat change for {name}");
        }

        int[] MeasureBoltHits(Projectile[] bolts)
        {
            if (bolts.Length != shotCount || shotCount == 0) return Array.Empty<int>();
            // Measure each ray of the two-shot fan independently, resetting shared target immunity.
            if (shotCount == 2) return bolts.Select(MeasureBoltHit).ToArray();
            return new[] { MeasureBoltHit(bolts.MinBy(shot =>
            {
                Vector2 bearing = (target.Center - shot.Center).SafeNormalize(Vector2.UnitX);
                return Vector2.DistanceSquared(shot.velocity.SafeNormalize(Vector2.UnitX), bearing);
            })) };
        }

        int MeasureBoltHit(Projectile bolt)
        {
            if (!bolt.active) return 0;

            int life = target.life;
            target.immune[actor.whoAmI] = 0;
            var random = Main.rand;
            try
            {
                Main.rand = new Terraria.Utilities.UnifiedRandom(2591);
                for (int frame = 0; frame < 45 && bolt.active && target.life == life; frame++)
                    bolt.Update(bolt.whoAmI);
            }
            finally
            {
                Main.rand = random;
            }
            return !bolt.active && bolt.penetrate == 0 ? life - target.life : 0;
        }
    }
}
