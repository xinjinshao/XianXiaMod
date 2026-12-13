using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditRareEquipment(Action<bool,string> check)
    {
        Player previous = Main.player[0]; int mode = Main.netMode, local = Main.myPlayer;
        try {
            Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = 0;
            var actor = new Player { whoAmI = 0, active = true, statLife = 100 }; Main.player[0] = actor;
            Item jiao = new Item(ModContent.ItemType<ThunderMarshJiaoWing>()), moon = new Item(ModContent.ItemType<MoonboneImmortalWingAccessory>());
            check(jiao.wingSlot >= ArmorIDs.Wing.Count && moon.wingSlot >= ArmorIDs.Wing.Count && jiao.wingSlot != moon.wingSlot,"native rare wings own distinct modded equip slots without overwriting vanilla slots");
            foreach (var spec in new[] { (jiao,120,6f,1.5f), (moon,180,9f,2.5f) }) {
                actor.ResetEffects(); actor.armor[3] = spec.Item1; actor.UpdateEquips(0);
                var stats = actor.GetWingStats(spec.Item1.wingSlot);
                check(actor.wingsLogic == spec.Item1.wingSlot,"native registered rare wings enter functional equipment slots: " + spec.Item1.ModItem.Name);
                check(stats.FlyTime == spec.Item2 && stats.AccRunSpeedOverride == spec.Item3 && stats.AccRunAccelerationMult == spec.Item4,"native registered rare wings expose intended flight time speed and acceleration: " + spec.Item1.ModItem.Name);
                float falling = 0, rising = 0, ascend = 0, maximum = 0, constant = 0;
                spec.Item1.ModItem.VerticalWingSpeeds(actor,ref falling,ref rising,ref ascend,ref maximum,ref constant);
                check(falling == 0.85f && rising == 0.15f && ascend == 1f && maximum == 3f && constant == 0.135f,"native registered rare wings provide vertical flight parameters: " + spec.Item1.ModItem.Name);
                actor.armor[3] = new Item(); actor.ResetEffects(); actor.UpdateEquips(0);
                check(actor.wingsLogic == 0,"native removing rare wings clears functional flight slot: " + spec.Item1.ModItem.Name);
            }
            foreach (var (functional, vanity, flightTime) in new[] { (jiao, moon, 120), (moon, jiao, 180) }) {
                actor.armor[3] = Terraria.ModLoader.IO.ItemIO.Load(Terraria.ModLoader.IO.ItemIO.Save(functional));
                actor.armor[13] = vanity.Clone();
                actor.ResetEffects();
                actor.UpdateEquips(0);
                check(actor.wingsLogic == functional.wingSlot && actor.GetWingStats(actor.wingsLogic).FlyTime == flightTime,
                    "native reloaded rare wings retain functional flight time while the other wings are in vanity: " + functional.ModItem.Name);

                actor.armor[3] = new Item();
                actor.ResetEffects();
                actor.UpdateEquips(0);
                check(actor.wingsLogic == 0,
                    "native vanity-only rare wings supply no functional flight when the equipped pair is removed: " + vanity.ModItem.Name);
                actor.armor[13] = new Item();
            }
            actor.ResetEffects(); actor.armor[3] = new Item(ModContent.ItemType<TribulationCloudBottle>()); actor.UpdateEquips(0);
            check(actor.GetJumpState(ExtraJump.CloudInABottle).Enabled && actor.buffImmune[BuffID.Electrified],"native actual cloud bottle equipment enables cloud jump and electrified immunity");
            var resetJumpFlags = typeof(ExtraJumpLoader).GetMethod("ResetEnableFlags",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            void RefreshAccessories() {
                actor.ResetEffects();
                actor.buffImmune[BuffID.Electrified] = false;
                resetJumpFlags.Invoke(null, new object[] { actor });
                actor.UpdateEquips(0);
            }
            actor.armor[4] = new Item(ItemID.CloudinaBottle);
            RefreshAccessories();
            check(actor.GetJumpState(ExtraJump.CloudInABottle).Enabled && actor.buffImmune[BuffID.Electrified],
                "native vanilla and tribulation bottles share the cloud jump while retaining tribulation immunity");
            actor.armor[3] = new Item();
            RefreshAccessories();
            check(actor.GetJumpState(ExtraJump.CloudInABottle).Enabled && !actor.buffImmune[BuffID.Electrified],
                "native removing tribulation bottle preserves vanilla cloud jump but clears electrified immunity");
            actor.armor[4] = new Item();
            RefreshAccessories();
            check(!actor.GetJumpState(ExtraJump.CloudInABottle).Enabled && !actor.buffImmune[BuffID.Electrified],"native unequipped cloud bottle does not regrant jump or immunity after prepared frame resets");
            var withoutBottle = AuditElectricBoltHits(check, actor);
            actor.armor[3] = new Item(ModContent.ItemType<TribulationCloudBottle>());
            RefreshAccessories();
            var withBottle = AuditElectricBoltHits(check, actor);
            check(withoutBottle.Inflictions > 0 && withBottle.Inflictions == 0,
                $"native cloud bottle blocks Electrified from Tesla Turret bolts ({withoutBottle.Inflictions}/{withBottle.Inflictions})");
            check(withoutBottle.Losses.SequenceEqual(withBottle.Losses),
                "native cloud bottle preserves the same Tesla Turret bolt damage for each paired hit");
            actor.armor[3] = new Item();
            RefreshAccessories();
            foreach (int type in new[] { ModContent.ItemType<GardenWardenMask>(),ModContent.ItemType<InspectorMask>() }) {
                var item = new Item(type); actor.ApplyEquipVanity(item);
                check(item.vanity && item.headSlot >= ArmorIDs.Head.Count && EquipLoader.GetEquipSlot(item.ModItem.Mod,item.ModItem.Name,EquipType.Head) == item.headSlot,"native rare masks retain registered independent head slots on new items: " + item.ModItem.Name);
            }
            var robe = new Item(ModContent.ItemType<FormlessSwordSoulCostume>()); actor.ApplyEquipVanity(robe);
            check(robe.vanity && robe.bodySlot >= ArmorIDs.Body.Count && EquipLoader.GetEquipSlot(robe.ModItem.Mod,robe.ModItem.Name,EquipType.Body) == robe.bodySlot,"native new sword costume retains registered independent body slot");
            foreach (var original in new[] { jiao,moon,robe,new Item(ModContent.ItemType<GardenWardenMask>()),new Item(ModContent.ItemType<InspectorMask>()) }) {
                foreach (var copy in new[] { original.Clone(),Terraria.ModLoader.IO.ItemIO.Load(Terraria.ModLoader.IO.ItemIO.Save(original)) }) {
                    check(!ReferenceEquals(copy.ModItem,original.ModItem) && copy.wingSlot == original.wingSlot && copy.headSlot == original.headSlot && copy.bodySlot == original.bodySlot,"native rare equipment cloning and saved item reload preserve independent equip slots: " + original.ModItem.Name);
                    if (copy.ModItem is FormlessSwordSoulCostume) {
                        int legs = -1; bool matched = false; copy.ModItem.SetMatch(true,ref legs,ref matched);
                        check(matched && legs >= ArmorIDs.Legs.Count,"native copied and reloaded costume preserves loaded robe leg slot");
                    }
                }
            }
            foreach (bool male in new[] { false,true }) {
                int slot = -1; bool robes = false; robe.ModItem.SetMatch(male,ref slot,ref robes);
                check(robes && slot >= ArmorIDs.Legs.Count,"native registered sword costume supplies robe leg match for both genders");
            }
            foreach (Item cosmetic in new[] { new Item(ModContent.ItemType<GardenWardenMask>()), new Item(ModContent.ItemType<InspectorMask>()), robe }) {
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                ItemIO.Send(cosmetic, writer, true, false);
                writer.Flush();
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                Item received = ItemIO.Receive(reader, true, false);
                check(received.type == cosmetic.type && received.stack == 1 && received.vanity && received.defense == 0
                    && received.headSlot == cosmetic.headSlot && received.bodySlot == cosmetic.bodySlot,
                    "native item transport preserves rare cosmetic slots and vanity-only defaults: " + cosmetic.ModItem.Name);
                if (received.ModItem is FormlessSwordSoulCostume) {
                    foreach (bool male in new[] { false, true }) {
                        int expectedLegs = -1, receivedLegs = -1;
                        bool expectedRobe = false, receivedRobe = false;
                        cosmetic.ModItem.SetMatch(male, ref expectedLegs, ref expectedRobe);
                        received.ModItem.SetMatch(male, ref receivedLegs, ref receivedRobe);
                        check(receivedRobe && receivedRobe == expectedRobe && receivedLegs == expectedLegs,
                            "native item transport preserves sword costume robe matching");
                    }
                }
            }
        } finally { Main.player[0] = previous; Main.netMode = mode; Main.myPlayer = local; }
        check(ReferenceEquals(Main.player[0],previous) && Main.netMode == mode && Main.myPlayer == local,"native rare equipment audit restores player and engine mode");
    }

    private static (int[] Losses, int Inflictions) AuditElectricBoltHits(Action<bool, string> check, Player actor)
    {
        var original = (Main.GameMode, Main.rand, Main.combatText, actor.Center, actor.statLife);
        var losses = new int[12];
        int inflictions = 0;
        try
        {
            Main.GameMode = GameModeID.Expert;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            actor.Center = new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 70) * 16);
            for (int hit = 0; hit < losses.Length; hit++)
            {
                Main.rand = new Terraria.Utilities.UnifiedRandom(2697 + hit);
                actor.statLife = 100;
                actor.ClearBuff(BuffID.Electrified);
                actor.immune = false;
                actor.immuneTime = 0;
                Array.Clear(actor.hurtCooldowns);
                int slot = Projectile.NewProjectile(new EntitySource_Misc("XianXiaCloudBottleAudit"), actor.Center,
                    Vector2.UnitX, ProjectileID.MartianTurretBolt, 12, 0f, actor.whoAmI);
                check(slot < Main.maxProjectiles, "native Tesla Turret bolt is allocated for the accessory audit");
                Projectile bolt = Main.projectile[slot];
                try
                {
                    bolt.penetrate = -1;
                    bolt.Damage();
                    losses[hit] = 100 - actor.statLife;
                    check(losses[hit] > 0, "native Tesla Turret bolt collision deals damage");
                    if (actor.HasBuff(BuffID.Electrified)) inflictions++;
                }
                finally { bolt.active = false; }
            }
            return (losses, inflictions);
        }
        finally
        {
            actor.ClearBuff(BuffID.Electrified);
            (Main.GameMode, Main.rand, Main.combatText, actor.Center, actor.statLife) = original;
        }
    }
}
