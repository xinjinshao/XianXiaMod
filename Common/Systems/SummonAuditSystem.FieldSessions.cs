using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Projectiles;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditFieldSessions(Action<bool,string> check)
    {
        Player original = Main.player[0]; int mode = Main.netMode, local = Main.myPlayer; ulong tick = Main.GameUpdateCount;
        var clients = (RemoteClient[])Netplay.Clients.Clone(); var text = Main.combatText; var random = Main.rand;
        var before = Main.projectile.Where(p => p.active).ToHashSet(); NPC target = null;
        int green = ModContent.ProjectileType<GreenwoodArrayField>(), thunder = ModContent.ProjectileType<ThunderTalismanArray>(), medicine = ModContent.ProjectileType<MedicineCauldronField>();
        void Clear() { foreach (var p in Main.projectile.Where(p => p.active && !before.Contains(p))) { p.damage = 0; p.active = false; } }
        Projectile Spawn(Player actor,int type) {
            int index = Projectile.NewProjectile(new EntitySource_Misc("FieldSessionAudit"),actor.Center,Vector2.Zero,type,60,3,actor.whoAmI);
            check(index >= 0 && index < Main.maxProjectiles,"native field-session registered creation succeeds"); var p = Main.projectile[index];
            p.timeLeft = type == thunder ? 225 : 300; p.ai[0] = type == medicine ? 59 : 0; return p;
        }
        try {
            Main.rand = new Terraria.Utilities.UnifiedRandom(270); Main.combatText = Enumerable.Range(0,100).Select(_ => new CombatText { active = true }).ToArray();
            for (int i = 0; i < clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = new AuditOutputSocket(false), State = 0 };
            Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = 0;
            int npc = NPC.NewNPC(new EntitySource_Misc("FieldSessionTarget"),Main.maxTilesX * 8 + 100,400,NPCID.BlueSlime);
            check(npc >= 0 && npc < Main.maxNPCs,"native medicine field session fixture creates visible vanilla target"); target = Main.npc[npc]; target.Center = new Vector2(Main.maxTilesX * 8 + 100,400); target.life = target.lifeMax = 1000; target.damage = 0; target.noGravity = true;
            check(tick % 60 == 0,"native field-session audit uses a real recovery boundary without changing engine tick");
            foreach (int netMode in new[] { NetmodeID.SinglePlayer,NetmodeID.Server }) foreach (int type in new[] { green,thunder,medicine }) foreach (int lifecycle in Enumerable.Range(0,6)) {
                Clear(); Main.netMode = netMode; Main.myPlayer = netMode == NetmodeID.Server ? Main.maxPlayers : 0;
                var actor = new Player { whoAmI = 0, active = true, statLife = 50, statLifeMax2 = 100 }; actor.Center = new Vector2(Main.maxTilesX * 8,400); Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>(); state.discoveredSpiritualEnergy = true; state.cultivationStage = CultivationStage.NascentSoul;
                check(state.TryInitializeNetwork(state.CaptureSnapshot()),"native field owner session imports valid state"); var snapshot = state.CaptureSnapshot();
                Projectile p = Spawn(actor,type);
                if (type == green) check(((GreenwoodArrayField)p.ModProjectile).CanPulse(actor),"native fresh Greenwood field supplies a pulse source");
                switch (lifecycle) {
                    case 0: state.ResetNetworkSession(); check(state.TryInitializeNetwork(snapshot),"native same-object field reconnect imports fresh session"); break;
                    case 1: actor.dead = true; state.UpdateDead(); actor.dead = false; break;
                    case 2: state.OnEnterWorld(); break;
                    case 3: var tag = new TagCompound(); state.SaveData(tag); state.LoadData(tag); break;
                    case 4: state.Initialize(); break;
                    case 5: Main.player[0] = new Player { whoAmI = 0, active = true, statLife = 50, statLifeMax2 = 100 }; Main.player[0].Center = actor.Center; break;
                }
                var receiver = Main.player[0]; int life = receiver.statLife, energy = receiver.GetModPlayer<XianXiaPlayer>().spiritualEnergy;
                check(p.ModProjectile.CanDamage() == false && (type != green || !((GreenwoodArrayField)p.ModProjectile).CanPulse(receiver)),"native stale field cannot damage or authorize healing pulse before AI");
                p.ModProjectile.AI();
                check(!p.active && receiver.statLife == life && receiver.GetModPlayer<XianXiaPlayer>().spiritualEnergy == energy
                    && !Main.projectile.Any(projectile => projectile.active && !before.Contains(projectile)),"native stale field is removed at recovery/wave boundary without effects");
                Main.player[0] = actor; p.active = true; p.ModProjectile.AI();
                check(!p.active && !Main.projectile.Any(projectile => projectile.active && !before.Contains(projectile)),"native forced old field reactivation cannot restore recovery or attacks");
                if (lifecycle == 0) {
                    actor.statLife = 50; state.spiritualEnergy = 0; Projectile fresh = Spawn(actor,type); fresh.ModProjectile.AI();
                    check(fresh.active && (type == green ? actor.statLife == 51 && state.spiritualEnergy == 1
                        : Main.projectile.Count(projectile => projectile.active && !before.Contains(projectile) && projectile != fresh) == (type == thunder ? 1 : 2)),
                        "native rejoined owner retains fresh Greenwood recovery thunder strike and medicine wave");
                }
            }
            Clear();
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var rollover = new Player { whoAmI = 0, active = true, statLife = 50, statLifeMax2 = 100 };
            rollover.Center = target.Center;
            Main.player[0] = rollover;
            var recovery = rollover.GetModPlayer<XianXiaPlayer>();
            var first = Spawn(rollover, green);
            var second = Spawn(rollover, green);
            Player previousNeighbor = Main.player[1];
            var neighbor = new Player { whoAmI = 1, active = true, statLife = 50, statLifeMax2 = 100 };
            neighbor.Center = rollover.Center;
            var neighborRecovery = neighbor.GetModPlayer<XianXiaPlayer>();
            var clock = typeof(Main).GetField("_gameUpdateCount", System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!;
            uint previousTick = Main.GameUpdateCount;
            var outputs = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
            bool[] broadcast = NetMessage.buffer.Take(outputs.Length).Select(buffer => buffer.broadcast).ToArray();
            bool HealsMatch(short amount, params byte[] recipients) => outputs.All(output =>
            {
                var packets = output.Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.SpiritHeal).ToArray();
                return packets.Length == recipients.Length
                    && packets.All(packet => packet.Length == 6 && BitConverter.ToInt16(packet, 4) == amount)
                    && packets.Select(packet => packet[3]).SequenceEqual(recipients);
            });
            void PulseAt(uint frame)
            {
                clock.SetValue(null, frame);
                first.ModProjectile.AI();
                second.ModProjectile.AI();
            }
            var previousProgress = (Main.hardMode, NPC.downedPlantBoss);
            try
            {
                Main.player[1] = neighbor;
                for (int peer = 0; peer < outputs.Length; peer++)
                {
                    Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = outputs[peer], State = 10, IsActive = true };
                    NetMessage.buffer[peer].broadcast = true;
                }
                PulseAt(uint.MaxValue - uint.MaxValue % 60);
                check(rollover.statLife == 51 && recovery.spiritualEnergy == 1,
                    "native overlapping Greenwood fields grant only one recovery before rollover");
                check(neighbor.statLife == 50 && neighborRecovery.spiritualEnergy == 0,
                    "native passive Greenwood recovery excludes another player standing inside both fields");
                var neighborField = Spawn(neighbor, green);
                neighborField.ModProjectile.AI();
                check(neighbor.statLife == 51 && neighborRecovery.spiritualEnergy == 1
                    && rollover.statLife == 51 && recovery.spiritualEnergy == 1,
                    "native neighboring owners can each recover once at the same position and tick");
                PulseAt(0);
                neighborField.ModProjectile.AI();
                check(rollover.statLife == 51 && recovery.spiritualEnergy == 1,
                    "native Greenwood fields reject the shortened global pulse interval at rollover");
                check(neighbor.statLife == 51 && neighborRecovery.spiritualEnergy == 1,
                    "native neighboring owner's independent cooldown also survives clock rollover");
                PulseAt(60);
                check(rollover.statLife == 52 && recovery.spiritualEnergy == 2,
                    "native overlapping Greenwood fields resume a single recovery on the next eligible boundary");
                neighbor.Center += new Vector2(100, 0);
                neighborField.ModProjectile.AI();
                check(neighborField.active && neighbor.statLife == 51 && neighborRecovery.spiritualEnergy == 1,
                    "native passive Greenwood field stops recovery when its owner is outside its hitbox");
                neighbor.Center = rollover.Center;
                neighborField.ModProjectile.AI();
                check(neighbor.statLife == 52 && neighborRecovery.spiritualEnergy == 2,
                    "native Greenwood field can recover on the same pulse after its owner enters");
                check(HealsMatch(1, 0, 1, 0, 1),
                    "native Greenwood recovery broadcasts each actual heal once to both peers for the correct owner");

                foreach (var output in outputs) output.Sent.Clear();
                rollover.statLife = rollover.statLifeMax2;
                neighbor.statLife = neighbor.statLifeMax2 - 1;
                neighborRecovery.spiritualEnergy = neighborRecovery.maxSpiritualEnergy;
                PulseAt(120);
                neighborField.ModProjectile.AI();
                check(rollover.statLife == rollover.statLifeMax2 && recovery.spiritualEnergy == 3
                    && neighbor.statLife == neighbor.statLifeMax2 && neighborRecovery.spiritualEnergy == neighborRecovery.maxSpiritualEnergy
                    && HealsMatch(1, 1), "native Greenwood recovery applies each missing resource independently and broadcasts only the real heal");
                foreach (var output in outputs) output.Sent.Clear();
                recovery.spiritualEnergy = recovery.maxSpiritualEnergy;
                PulseAt(180);
                neighborField.ModProjectile.AI();
                check(rollover.statLife == rollover.statLifeMax2 && neighbor.statLife == neighbor.statLifeMax2
                    && recovery.spiritualEnergy == recovery.maxSpiritualEnergy && neighborRecovery.spiritualEnergy == neighborRecovery.maxSpiritualEnergy
                    && HealsMatch(1), "native full-life full-energy Greenwood pulse stays capped and sends no heal packet");

                Main.hardMode = NPC.downedPlantBoss = true;
                recovery.cultivationStage = CultivationStage.NascentSoul;
                recovery.discoveredSpiritualEnergy = true;
                recovery.spiritualEnergy = recovery.maxSpiritualEnergy;
                check(recovery.TryInitializeNetwork(recovery.CaptureSnapshot()), "native healing caster starts an initialized server session");
                rollover.hostile = neighbor.hostile = true;
                rollover.team = 1;
                foreach (var (skill, itemType, fieldType, radius) in new[]
                {
                    (ArtifactSkill.ArrayPulse, ModContent.ItemType<GreenwoodArrayPlate>(), green, 160),
                    (ArtifactSkill.CauldronBloom, ModContent.ItemType<GreenwoodMedicineCauldron>(), medicine, 200)
                })
                {
                    Clear();
                    var weapon = new Item(itemType);
                    rollover.inventory[0] = weapon;
                    var growth = weapon.GetGlobalItem<RefinedArtifact>();
                    growth.SetLevel(3);
                    growth.TryAwaken();
                    Vector2 fieldCenter = Spawn(rollover, fieldType).Center;
                    recovery.spiritualEnergy = recovery.maxSpiritualEnergy;
                    recovery.activeSkillCooldown = 0;
                    neighbor.statLife = neighbor.statLifeMax2 - 5;
                    foreach (var output in outputs) output.Sent.Clear();
                    void Request()
                    {
                        recovery.skillRequestCooldown = 0;
                        ArtifactSkillTransactions.HandleRequest(rollover, skill, 0, itemType, neighbor.Center);
                    }

                    neighbor.team = 2;
                    Request();
                    check(recovery.spiritualEnergy == recovery.maxSpiritualEnergy && recovery.activeSkillCooldown == 0
                        && neighbor.statLife == neighbor.statLifeMax2 - 5 && HealsMatch(5),
                        $"native {skill} refuses an opposing PvP team without spending or broadcasting a heal");
                    neighbor.team = rollover.team;
                    neighbor.whoAmI = 0;
                    Request();
                    check(recovery.spiritualEnergy == recovery.maxSpiritualEnergy && recovery.activeSkillCooldown == 0
                        && neighbor.statLife == neighbor.statLifeMax2 - 5 && HealsMatch(5),
                        $"native {skill} refuses a mismatched recipient slot without spending or broadcasting a heal");
                    neighbor.whoAmI = 1;
                    rollover.Center = fieldCenter - new Vector2(radius + 1, 0);
                    string missingField = skill == ArtifactSkill.ArrayPulse ? "NeedArray" : "NeedCauldron";
                    check(ArtifactSkillTransactions.UnavailableReason(rollover, skill) == "Mods.XianXia.Skills." + missingField,
                        $"native {skill} readiness excludes a caster just outside the field radius");
                    Request();
                    check(recovery.spiritualEnergy == recovery.maxSpiritualEnergy && recovery.activeSkillCooldown == 0 && HealsMatch(5),
                        $"native {skill} does not charge a caster just outside the field radius");
                    rollover.Center = fieldCenter - new Vector2(radius, 0);
                    neighbor.Center = fieldCenter + new Vector2(radius + 1, 0);
                    check(ArtifactSkillTransactions.UnavailableReason(rollover, skill) == "Mods.XianXia.Skills.NoHealing",
                        $"native {skill} readiness distinguishes an out-of-range teammate from an out-of-range caster");
                    Request();
                    check(recovery.spiritualEnergy == recovery.maxSpiritualEnergy && recovery.activeSkillCooldown == 0
                        && neighbor.statLife == neighbor.statLifeMax2 - 5 && HealsMatch(5),
                        $"native {skill} does not charge or heal when the teammate is just outside the field radius");
                    neighbor.Center = fieldCenter + new Vector2(radius, 0);
                    Request();
                    int price = DaoArtifactRules.SkillCost(skill, DownedBossSystem.EndgameRoute.None);
                    check(recovery.spiritualEnergy == recovery.maxSpiritualEnergy - price
                        && recovery.activeSkillCooldown == ArtifactSkillRules.Cooldown(skill)
                        && neighbor.statLife == neighbor.statLifeMax2 && HealsMatch(5, 1),
                        $"native {skill} charges the regular cost and sends one capped heal at opposite edges of the field");
                    rollover.Center = neighbor.Center = fieldCenter;
                }
            }
            finally
            {
                (Main.hardMode, NPC.downedPlantBoss) = previousProgress;
                for (int peer = 0; peer < broadcast.Length; peer++)
                    NetMessage.buffer[peer].broadcast = broadcast[peer];
                Main.player[1] = previousNeighbor;
                clock.SetValue(null, previousTick);
            }
        } finally { Clear(); if (target != null) { target.damage = 0; target.active = false; } Main.player[0] = original; Main.netMode = mode; Main.myPlayer = local; Main.rand = random; Main.combatText = text; clients.CopyTo(Netplay.Clients,0); }
        check(ReferenceEquals(Main.player[0],original) && Main.GameUpdateCount == tick && Main.rand == random,"native field-session fixture restores player tick random and authority context");
    }
}
