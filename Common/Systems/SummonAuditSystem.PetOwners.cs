using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;
using XianXia.Content.Buffs;
using XianXia.Content.Items.HandGenerated;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem {
    private static void AuditPetOwners(Action<bool,string> check) {
        var previous = Main.player[0]; int mode = Main.netMode, local = Main.myPlayer; var clients = (RemoteClient[])Netplay.Clients.Clone();
        var before = Main.projectile.Where(p => p.active).ToHashSet(); var text = Main.combatText;
        (int Type, int Buff)[] entries = [
            (ModContent.ProjectileType<SmallTabletPetProjectile>(), ModContent.BuffType<SmallTabletPetBuff>()),
            (ModContent.ProjectileType<BlackFurnaceIronGolemPetProjectile>(), ModContent.BuffType<BlackFurnaceIronGolemPetBuff>())
        ];
        void Clear() { foreach (var p in Main.projectile.Where(p => p.active && !before.Contains(p))) { p.damage = 0; p.active = false; } }
        Projectile Spawn((int Type,int Buff) entry,int netMode) {
            Clear(); Main.netMode = netMode; Main.myPlayer = netMode == NetmodeID.Server ? Main.maxPlayers : 0;
            var actor = new Player { whoAmI = 0, active = true }; actor.Center = new Vector2(Main.maxTilesX * 8,400); Main.player[0] = actor;
            actor.AddBuff(entry.Buff,18000); int index = Projectile.NewProjectile(actor.GetSource_FromThis(),actor.Center + new Vector2(100,0),Vector2.Zero,entry.Type,0,0,0);
            check(index >= 0 && index < Main.maxProjectiles,"native registered vanity pet creation succeeds"); return Main.projectile[index];
        }
        try {
            Main.combatText = Enumerable.Range(0,100).Select(_ => new CombatText { active = true }).ToArray();
            for (int i = 0; i < clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = new AuditOutputSocket(false), State = 0 };
            int[] petItems = { ModContent.ItemType<SmallTabletPet>(), ModContent.ItemType<BlackFurnaceIronGolemPet>() };
            foreach (int itemType in petItems) {
                Clear();
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = 0;
                var item = new Item(itemType);
                var actor = new Player { whoAmI = 0, active = true };
                actor.Center = new Vector2(Main.maxTilesX * 8, 400);
                Main.player[0] = actor;
                actor.inventory[0] = item;
                check(!item.consumable && item.buffType > 0 && item.shoot > 0 && Main.vanityPet[item.buffType],
                    "native boss pet item is reusable and points to a vanity buff and projectile");
                check(item.ModItem.CanUseItem(actor), "native inactive boss pet item can be used");
                item.ModItem.UseStyle(actor, Rectangle.Empty);
                int index = actor.FindBuffIndex(item.buffType);
                check(index >= 0, "native boss pet item use applies its registered buff");
                var buff = BuffLoader.GetBuff(item.buffType);
                buff.Update(actor, ref index);
                var pets = Main.projectile.Where(p => p.active && !before.Contains(p) && p.type == item.shoot && p.owner == actor.whoAmI).ToArray();
                check(pets.Length == 1 && actor.buffTime[index] == 18000,
                    "native boss pet buff spawns one matching projectile and renews its duration");

                // The isolated buff hook runs without the normal player's projectile recount.
                actor.ownedProjectileCounts[item.shoot] = pets.Length;
                check(!item.ModItem.CanUseItem(actor), "native repeated pet use leaves the existing summon alone");
                buff.Update(actor, ref index);
                check(Main.projectile.Count(p => p.active && !before.Contains(p)) == 1 && actor.inventory[0].stack == 1,
                    "native reusing the boss pet does not add another projectile or consume the item");

                actor.ClearBuff(item.buffType);
                pets[0].ModProjectile.AI();
                check(!pets[0].active && !actor.HasBuff(item.buffType),
                    "native clearing the boss pet buff dismisses the spawned pet");
                check(item.ModItem.CanUseItem(actor), "native dismissed boss pet can be summoned again");
            }
            foreach (var entry in entries) foreach (int netMode in new[] { NetmodeID.SinglePlayer,NetmodeID.Server }) foreach (int lifecycle in Enumerable.Range(0,6)) {
                var p = Spawn(entry,netMode); var actor = Main.player[0]; var state = actor.GetModPlayer<XianXiaPlayer>(); var snapshot = state.CaptureSnapshot();
                p.ModProjectile.AI(); check(p.active && p.timeLeft == 2 && !p.minion && p.minionSlots == 0 && p.ModProjectile.CanDamage() == false,"native vanity pet buff lease remains cosmetic without minion slots");
                switch(lifecycle) {
                    case 0: state.ResetNetworkSession(); check(state.TryInitializeNetwork(snapshot),"native vanity pet same-object reconnect accepted"); break;
                    case 1: actor.dead = true; state.UpdateDead(); actor.dead = false; break;
                    case 2: state.OnEnterWorld(); break;
                    case 3: var tag = new TagCompound(); state.SaveData(tag); state.LoadData(tag); break;
                    case 4: state.Initialize(); break;
                    case 5: Main.player[0] = new Player { whoAmI = 0, active = true }; Main.player[0].AddBuff(entry.Item2,18000); break;
                }
                p.ModProjectile.AI(); check(!p.active && p.hide && !p.friendly,"native old-session pet ends despite revived owner or retained buff");
                using var bytes = new MemoryStream(); p.ModProjectile.SendExtraAI(new BinaryWriter(bytes)); check(bytes.ToArray().SequenceEqual(new byte[] { 1 }),"native vanity pet encodes sticky cancellation byte");
                p.ModProjectile.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 }))); p.active = true; p.ModProjectile.AI(); check(!p.active,"native stale pet packet and reactivation cannot resume following");
            }
            foreach (var entry in entries) foreach (int owner in new[] { -1,Main.maxPlayers,999 }) {
                var p = Spawn(entry,NetmodeID.SinglePlayer); p.owner = owner; p.ModProjectile.AI(); check(!p.active,"native malformed vanity pet owner avoids unsafe vanilla Kill");
            }
            foreach (var entry in entries) {
                var p = Spawn(entry,NetmodeID.SinglePlayer); var actor = Main.player[0]; p.Center = actor.Center + new Vector2(3000,0); p.ModProjectile.AI();
                check(p.Center == actor.Center + new Vector2(-48 * actor.direction,-56) && p.velocity == Vector2.Zero && p.netUpdate,"native owner pet teleport retains original idle offset");
                Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = 1;
                actor.active = false;
                p.velocity = Vector2.UnitX;
                p.ModProjectile.AI();
                check(p.active && p.hide && p.velocity == Vector2.Zero && p.timeLeft == 2,
                    "native observing pet hides and stops while owner data is unavailable");
                actor.active = true;
                actor.ClearBuff(entry.Item2);
                p.ModProjectile.AI();
                check(p.active && p.hide && p.timeLeft == 2,"native observing pet remains hidden while waiting for a missing buff");
                actor.AddBuff(entry.Item2,18000); p.ModProjectile.AI(); check(p.active && !p.hide && p.timeLeft == 2,"native delayed buff reveals the uncancelled pet");
                p.ModProjectile.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 1 }))); p.ModProjectile.AI(); check(p.hide && !p.friendly && p.timeLeft <= 6,"native received pet cancellation stops movement and display");
                p.ModProjectile.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 })));
                p.ModProjectile.AI();
                check(p.hide && p.velocity == Vector2.Zero, "native stale update cannot reveal a cancelled pet despite a valid owner and buff");
            }
            foreach (var entry in entries)
            {
                Projectile pet = Spawn(entry, NetmodeID.SinglePlayer);
                Player actor = Main.player[0];
                actor.direction = 1;
                Vector2 idle = actor.Center + new Vector2(-48, -56);
                float startDistance = Vector2.Distance(pet.Center, idle);
                for (int frame = 0; frame < 90; frame++)
                    pet.Update(pet.whoAmI);
                check(pet.active && !pet.hide && Vector2.Distance(pet.Center, idle) <= 20
                    && startDistance > 100 && !pet.tileCollide && pet.ModProjectile.CanDamage() == false,
                    "native vanity pet engine updates converge on its owner without collision or damage");

                actor.Center += new Vector2(200, 0);
                actor.direction = -1;
                idle = actor.Center + new Vector2(48, -56);
                for (int frame = 0; frame < 90; frame++)
                    pet.Update(pet.whoAmI);
                check(pet.active && pet.spriteDirection == -1 && Vector2.Distance(pet.Center, idle) <= 20,
                    "native vanity pet follows its repositioned owner and takes the new facing through engine updates");
                actor.ClearBuff(entry.Buff);
                pet.Update(pet.whoAmI);
                check(!pet.active, "native owner buff removal retires the pet on the next engine update");

                pet = Spawn(entry, NetmodeID.SinglePlayer);
                actor = Main.player[0];
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = 1;
                actor.ClearBuff(entry.Buff);
                pet.timeLeft = 10;
                pet.velocity = Vector2.UnitX;
                Vector2 waitingPosition = pet.Center;
                pet.Update(pet.whoAmI);
                check(pet.active && pet.hide && pet.timeLeft < 10 && pet.Center == waitingPosition,
                    "native observing pet does not move, draw or renew its lease during an engine update without the buff");
                actor.AddBuff(entry.Buff, 18000);
                pet.Update(pet.whoAmI);
                check(pet.active && !pet.hide && pet.timeLeft is > 0 and <= 2,
                    "native observing pet resumes through the engine update after the buff arrives");
                actor.ClearBuff(entry.Buff);
                for (int frame = 0; frame < 6 && pet.active; frame++)
                    pet.Update(pet.whoAmI);
                check(!pet.active, "native observing pet naturally expires when the buff stays absent");
            }
        } finally { Clear(); Main.player[0] = previous; Main.netMode = mode; Main.myPlayer = local; Main.combatText = text; clients.CopyTo(Netplay.Clients,0); }
    }
}
