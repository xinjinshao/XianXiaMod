using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditOrdinaryEnemyPlayerKills(Action<bool, string> check)
    {
        var cases = new[]
        {
            (Npc: ModContent.NPCType<WanderingSpiritSlime>(), Primary: ModContent.ItemType<SpiritGel>(), Min: 1, Max: 3,
                Secondary: ModContent.ItemType<LowGradeSpiritStone>(), SecondaryMax: 1),
            (Npc: ModContent.NPCType<ShatteredJadeWorm>(), Primary: ModContent.ItemType<LowGradeSpiritStone>(), Min: 0, Max: 2,
                Secondary: ModContent.ItemType<SpiritGel>(), SecondaryMax: 1),
            (Npc: ModContent.NPCType<TalismanBat>(), Primary: ModContent.ItemType<SpiritGel>(), Min: 0, Max: 2,
                Secondary: ItemID.None, SecondaryMax: 0),
            (Npc: ModContent.NPCType<FurnaceAshGolem>(), Primary: ModContent.ItemType<FurnaceSlagIron>(), Min: 0, Max: 2,
                Secondary: ModContent.ItemType<FurnaceCharcoal>(), SecondaryMax: 2),
        };
        var tracked = cases.SelectMany(entry => new[] { entry.Primary, entry.Secondary }).ToHashSet();
        var savedItems = (Item[])Main.item.Clone();
        var savedReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var savedNpcs = (NPC[])Main.npc.Clone();
        var kills = (int[])NPC.killCount.Clone();
        Player previous = Main.player[0];
        var context = (Main.netMode, Main.myPlayer, Main.GameMode, Main.rand, Main.combatText);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            for (int i = 0; i < Main.item.Length; i++) Main.item[i] = new Item { whoAmI = i };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            var actor = new Player { whoAmI = 0, active = true, statLife = 100, luck = 0f };
            actor.Center = new Vector2(Main.maxTilesX * 8, 200);
            Main.player[0] = actor;
            const int trials = 64;
            foreach (int difficulty in new[] { 0, 1 })
            {
                Main.GameMode = difficulty;
                foreach (var entry in cases)
                {
                    Main.rand = new UnifiedRandom(544 + difficulty);
                    int primaryDrops = 0, secondaryDrops = 0;
                    for (int attempt = 0; attempt < trials; attempt++)
                    {
                        int slot = NPC.NewNPC(new EntitySource_Misc("OrdinaryEnemyLootAudit"),
                            (int)actor.Center.X, (int)actor.Center.Y, entry.Npc);
                        check(slot >= 0 && slot < Main.maxNPCs, "native ordinary enemy loot fixture allocates an NPC");
                        NPC npc = Main.npc[slot];
                        actor.ApplyDamageToNPC(npc, npc.life + 100, 0f, 1, false, DamageClass.Generic);
                        check(!npc.active, "native lethal player hit finishes the registered ordinary enemy");
                        Item[] drops = Main.item.Where(item => item.active).ToArray();
                        int primary = drops.Where(item => item.type == entry.Primary).Sum(item => item.stack);
                        int secondary = drops.Where(item => item.type == entry.Secondary).Sum(item => item.stack);
                        check(primary >= entry.Min && primary <= entry.Max && secondary >= 0 && secondary <= entry.SecondaryMax
                            && drops.All(item => !tracked.Contains(item.type) || item.type == entry.Primary || item.type == entry.Secondary),
                            $"native {npc.ModNPC.Name} lethal hit respects stack caps and does not award another enemy's tracked materials; primary={primary}, secondary={secondary}");
                        if (primary > 0) primaryDrops++;
                        if (secondary > 0) secondaryDrops++;
                        foreach (Item drop in drops) drop.TurnToAir();
                        Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                    }
                    check((entry.Min > 0 ? primaryDrops == trials : primaryDrops > 0 && primaryDrops < trials)
                        && (entry.SecondaryMax == 0 ? secondaryDrops == 0 : secondaryDrops > 0 && secondaryDrops < trials),
                        $"native ordinary enemy {entry.Npc} preserves guaranteed and chance-based drops in difficulty {difficulty}; samples={trials}, primary={primaryDrops}, secondary={secondaryDrops}");
                }
            }
            AuditSharedOrdinaryEnemyDrop(check, actor);
        }
        finally
        {
            savedItems.CopyTo(Main.item, 0);
            savedReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            savedNpcs.CopyTo(Main.npc, 0);
            kills.CopyTo(NPC.killCount, 0);
            Main.player[0] = previous;
            (Main.netMode, Main.myPlayer, Main.GameMode, Main.rand, Main.combatText) = context;
        }
    }

    private static void AuditSharedOrdinaryEnemyDrop(Action<bool, string> check, Player first)
    {
        var savedClients = (RemoteClient[])Netplay.Clients.Clone();
        var savedBroadcast = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        Player previousSecond = Main.player[1];
        var outputs = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
        var second = new Player { whoAmI = 1, active = true, statLife = 100 };
        second.Center = first.Center;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.player[1] = second;
            for (int peer = 0; peer < Netplay.Clients.Length; peer++)
                Netplay.Clients[peer] = new RemoteClient
                {
                    Id = peer, State = peer < 2 ? 10 : 0, IsActive = peer < 2,
                    Socket = peer < 2 ? outputs[peer] : new AuditOutputSocket(),
                };
            for (int peer = 0; peer < 2; peer++) NetMessage.buffer[peer].broadcast = true;
            var cases = new[]
            {
                (Npc: ModContent.NPCType<WanderingSpiritSlime>(), Drop: ModContent.ItemType<SpiritGel>(), Max: 3),
                (Npc: ModContent.NPCType<ShatteredJadeWorm>(), Drop: ModContent.ItemType<LowGradeSpiritStone>(), Max: 2),
                (Npc: ModContent.NPCType<TalismanBat>(), Drop: ModContent.ItemType<SpiritGel>(), Max: 2),
            };
            foreach (var entry in cases)
            foreach (bool disconnectOwner in new[] { false, true })
            foreach (int finisher in new[] { 0, 1 })
            {
                Main.rand = new UnifiedRandom(5821 + finisher);
                Item drop = null;
                NPC enemy = null;
                for (int attempt = 0; attempt < 32 && drop == null; attempt++)
                {
                    foreach (var output in outputs) output.Sent.Clear();
                    int npcSlot = NPC.NewNPC(new EntitySource_Misc("SharedEnemyLootAudit"),
                        (int)first.Center.X, (int)first.Center.Y, entry.Npc);
                    check(npcSlot >= 0 && npcSlot < Main.maxNPCs, "native shared loot fixture allocates an enemy");
                    enemy = Main.npc[npcSlot];
                    enemy.PlayerInteraction(1 - finisher);
                    enemy.StrikeNPC(new NPC.HitInfo { Damage = 1, HitDirection = 1 }, noPlayerInteraction: true);
                    check(enemy.active && enemy.playerInteraction[1 - finisher] && !Main.item.Any(item => item.active && item.type == entry.Drop),
                        "native first player's nonlethal hit records participation without spawning the shared drop");
                    enemy.PlayerInteraction(finisher);
                    enemy.StrikeNPC(new NPC.HitInfo { Damage = enemy.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                    Item[] drops = Main.item.Where(item => item.active && item.type == entry.Drop).ToArray();
                    check(!enemy.active && enemy.playerInteraction[0] && enemy.playerInteraction[1]
                        && drops.Length <= 1 && drops.All(item => item.stack >= 1 && item.stack <= entry.Max),
                        $"native {enemy.ModNPC.Name} gives at most one shared material stack when player {finisher} finishes");
                    drop = drops.SingleOrDefault();
                    if (drop == null)
                    {
                        foreach (Item item in Main.item.Where(item => item.active)) item.TurnToAir();
                        Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                    }
                }
                check(drop != null, $"native {enemy.ModNPC.Name} produces a material sample for shared pickup");
                int itemSlot = Array.IndexOf(Main.item, drop);
                foreach (var output in outputs)
                    check(output.Sent.Count(packet => packet.Length >= 5 && packet[2] == MessageID.SyncItem
                        && BitConverter.ToInt16(packet, 3) == itemSlot) == 1
                        && !output.Sent.Any(packet => packet.Length > 2 && packet[2] == MessageID.InstancedItem),
                        "native shared material occupies the same synchronized item slot for both clients");
                enemy.StrikeNPC(new NPC.HitInfo { Damage = 100, HitDirection = 1 }, noPlayerInteraction: true);
                check(Main.item.Where(item => item.active && item.type == entry.Drop).SequenceEqual(new[] { drop })
                    && outputs.Select(output => output.Sent.Count(packet => packet.Length >= 5 && packet[2] == MessageID.SyncItem
                        && BitConverter.ToInt16(packet, 3) == itemSlot)).All(count => count == 1),
                    "native extra strike on the defeated shared enemy cannot duplicate the material");
                AuditSharedMaterialPickup(check, outputs, finisher, itemSlot, drop, disconnectOwner);
                foreach (Item item in Main.item.Where(item => item.active)) item.TurnToAir();
                Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            }
        }
        finally
        {
            savedClients.CopyTo(Netplay.Clients, 0);
            for (int peer = 0; peer < 2; peer++) NetMessage.buffer[peer].broadcast = savedBroadcast[peer];
            Main.player[1] = previousSecond;
        }
    }

    private static void AuditSharedMaterialPickup(Action<bool, string> check, AuditOutputSocket[] serverOutput, int collector, int slot, Item material,
        bool disconnectOwner)
    {
        var grab = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic);
        check(grab != null, "native shared pickup fixture can run the engine pickup frame");
        int full = 1 - collector;
        int type = material.type, quantity = material.stack;
        var world = (Item[])Main.item.Clone();
        var players = Main.player.Take(2).ToArray();
        var context = (Main.netMode, Main.myPlayer, Main.showItemText, Netplay.Connection);
        var recipes = (int[])Main.availableRecipe.Clone();
        var recipeState = (Main.numAvailableRecipes, Main.focusRecipe);
        var outbound = new AuditOutputSocket(true);
        byte[][] spawn = serverOutput.Select(output => output.Sent.Single(IsSharedItemPacket)).ToArray();
        try
        {
            Main.showItemText = false;
            var fullAuthority = new Player { active = true, whoAmI = full, Center = material.Center };
            var collectorAuthority = new Player { active = true, whoAmI = collector, Center = material.Center + new Vector2(8, 0) };
            for (int i = 0; i < 58; i++) fullAuthority.inventory[i] = new Item(ItemID.DirtBlock, 9999);
            Main.player[full] = fullAuthority;
            Main.player[collector] = collectorAuthority;
            foreach (var output in serverOutput) output.Sent.Clear();
            material.FindOwner(slot);
            check(material.playerIndexTheItemIsReservedFor == collector,
                "native server reserves material for the player with room instead of the closer full player");
            byte[][] ownership = serverOutput.Select(output => output.Sent.Single(packet => packet.Length >= 6
                && packet[2] == MessageID.ItemOwner && BitConverter.ToInt16(packet, 3) == slot)).ToArray();

            var fullPlayer = Connect(full);
            for (int i = 0; i < 58; i++) fullPlayer.inventory[i] = new Item(ItemID.DirtBlock, 9999);
            Decode(spawn[full], 256);
            Decode(ownership[full], 256, MessageID.ItemOwner);
            EnablePickup(fullPlayer, collector);
            grab.Invoke(fullPlayer, new object[] { full });
            check(Main.item[slot].active && Main.item[slot].stack == quantity && CountMaterial(fullPlayer) == 0,
                $"native full client keeps decoded shared material; inventory={CountMaterial(fullPlayer)}, active={Main.item[slot].active}, stack={Main.item[slot].stack}");
            Item fullClientDrop = Main.item[slot];
            fullPlayer.inventory[0].TurnToAir();
            grab.Invoke(fullPlayer, new object[] { full });
            check(Main.item[slot].active && Main.item[slot].stack == quantity && CountMaterial(fullPlayer) == 0,
                "native client with newly freed inventory cannot take material reserved for the other player before removal");

            int pickupPeer = collector;
            int waitingPeer = full;
            Player collectingPlayer;
            Player waitingPlayer = fullPlayer;
            if (disconnectOwner)
            {
                Main.netMode = NetmodeID.Server;
                Main.myPlayer = Main.maxPlayers;
                Main.item[slot] = material;
                Main.player[full] = fullPlayer;
                collectorAuthority.active = false;
                Netplay.Clients[collector].IsActive = false;
                try
                {
                    foreach (var output in serverOutput) output.Sent.Clear();
                    material.FindOwner(slot);
                    check(material.active && material.stack == quantity && material.playerIndexTheItemIsReservedFor == full,
                        "native server reassigns the same material after its reserved player disconnects");
                }
                finally
                {
                    Netplay.Clients[collector].IsActive = true;
                }
                byte[] reassigned = serverOutput[full].Sent.Single(packet => packet.Length >= 6
                    && packet[2] == MessageID.ItemOwner && BitConverter.ToInt16(packet, 3) == slot);
                pickupPeer = full;
                waitingPeer = collector;
                Main.player[collector] = waitingPlayer = new Player { active = true, whoAmI = collector, statLife = 100, Center = material.Center };
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = full;
                Main.item[slot] = fullClientDrop;
                outbound.Sent.Clear();
                Decode(reassigned, 256, MessageID.ItemOwner);
                collectingPlayer = fullPlayer;
            }
            else
            {
                collectingPlayer = Connect(collector);
                Decode(spawn[collector], 256);
                Decode(ownership[collector], 256, MessageID.ItemOwner);
            }
            EnablePickup(collectingPlayer, pickupPeer);
            grab.Invoke(collectingPlayer, new object[] { pickupPeer });
            check(!Main.item[slot].active && CountMaterial(collectingPlayer) == quantity,
                $"native collecting client receives decoded shared material once; inventory={CountMaterial(collectingPlayer)}, active={Main.item[slot].active}, owner={Main.item[slot].playerIndexTheItemIsReservedFor}, delay={Main.item[slot].noGrabDelay}");
            var removals = outbound.Sent.Where(IsSharedItemPacket).ToArray();
            check(removals.Length == 1, "native successful shared pickup sends one item removal");

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.item[slot] = material;
            foreach (var output in serverOutput) output.Sent.Clear();
            Decode(removals.Single(), pickupPeer);
            check(!Main.item[slot].active, "native server applies the collecting client's shared material removal");
            byte[][] relayed = serverOutput[waitingPeer].Sent.Where(IsSharedItemPacket).ToArray();
            check(relayed.Length == 1, "native server relays the shared material removal to the other client");

            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = waitingPeer;
            if (disconnectOwner)
            {
                Decode(spawn[collector], 256);
                Decode(ownership[collector], 256, MessageID.ItemOwner);
            }
            else Main.item[slot] = fullClientDrop;
            Decode(relayed.Single(), 256);
            grab.Invoke(waitingPlayer, new object[] { waitingPeer });
            check(!Main.item[slot].active && CountMaterial(waitingPlayer) == 0 && CountMaterial(collectingPlayer) == quantity,
                "native other client cannot pick up the removed shared material");

            Player reloadedCollector = ReloadEarnedCultivationFiles(check, collectingPlayer.GetModPlayer<XianXiaPlayer>(), "SharedMaterialCollector");
            Player reloadedObserver = ReloadEarnedCultivationFiles(check, waitingPlayer.GetModPlayer<XianXiaPlayer>(), "SharedMaterialObserver");
            Main.player[pickupPeer] = reloadedCollector;
            Main.player[waitingPeer] = reloadedObserver;
            check(CountMaterial(reloadedCollector) == quantity && CountMaterial(reloadedObserver) == 0 && !Main.item[slot].active,
                "native shared material character files restore only the actual collector's inventory stack");
            foreach (Player returningPlayer in new[] { reloadedCollector, reloadedObserver })
            {
                Main.myPlayer = returningPlayer.whoAmI;
                outbound.Sent.Clear();
                Decode(relayed.Single(), 256);
                grab.Invoke(returningPlayer, new object[] { returningPlayer.whoAmI });
                check(!Main.item[slot].active && CountMaterial(returningPlayer) == (returningPlayer.whoAmI == pickupPeer ? quantity : 0)
                    && !outbound.Sent.Any(IsSharedItemPacket),
                    "native a returning character keeps its saved material count after replay of the removal and another pickup frame");
            }
        }
        finally
        {
            world.CopyTo(Main.item, 0);
            players.CopyTo(Main.player, 0);
            recipes.CopyTo(Main.availableRecipe, 0);
            (Main.numAvailableRecipes, Main.focusRecipe) = recipeState;
            (Main.netMode, Main.myPlayer, Main.showItemText, Netplay.Connection) = context;
        }

        bool IsSharedItemPacket(byte[] packet) => packet.Length >= 5 && packet[2] == MessageID.SyncItem
            && BitConverter.ToInt16(packet, 3) == slot;
        int CountMaterial(Player player) => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        Player Connect(int index)
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = index;
            Netplay.Connection = new RemoteServer { Socket = outbound };
            outbound.Sent.Clear();
            for (int itemSlot = 0; itemSlot < Main.item.Length; itemSlot++) Main.item[itemSlot] = new Item();
            return Main.player[index] = new Player { active = true, whoAmI = index, statLife = 100 };
        }
        void EnablePickup(Player player, int owner)
        {
            check(Main.item[slot].active && Main.item[slot].type == type && Main.item[slot].stack == quantity,
                "native client decodes the shared material with its original slot and quantity");
            player.Center = Main.item[slot].Center;
            Main.item[slot].noGrabDelay = 0;
            check(Main.item[slot].playerIndexTheItemIsReservedFor == owner,
                "native client retains the server's shared material reservation");
        }
        void Decode(byte[] packet, int sender, int expected = MessageID.SyncItem)
        {
            byte[] payload = packet[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = sender, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            check(kind == expected, "official shared pickup decoder reads the original item or reservation message");
        }
    }
}
