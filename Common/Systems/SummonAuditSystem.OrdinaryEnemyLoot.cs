using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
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
                        && secondaryDrops > 0 && secondaryDrops < trials,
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
            int gelType = ModContent.ItemType<SpiritGel>();
            foreach (int finisher in new[] { 0, 1 })
            {
                foreach (var output in outputs) output.Sent.Clear();
                int npcSlot = NPC.NewNPC(new EntitySource_Misc("SharedEnemyLootAudit"),
                    (int)first.Center.X, (int)first.Center.Y, ModContent.NPCType<WanderingSpiritSlime>());
                check(npcSlot >= 0 && npcSlot < Main.maxNPCs, "native shared loot fixture allocates one slime");
                NPC enemy = Main.npc[npcSlot];
                enemy.PlayerInteraction(1 - finisher);
                enemy.StrikeNPC(new NPC.HitInfo { Damage = 1, HitDirection = 1 }, noPlayerInteraction: true);
                check(enemy.active && enemy.playerInteraction[1 - finisher] && !Main.item.Any(item => item.active && item.type == gelType),
                    "native first player's nonlethal hit records participation without spawning the shared drop");
                enemy.PlayerInteraction(finisher);
                enemy.StrikeNPC(new NPC.HitInfo { Damage = enemy.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                Item[] drops = Main.item.Where(item => item.active && item.type == gelType).ToArray();
                check(!enemy.active && enemy.playerInteraction[0] && enemy.playerInteraction[1]
                    && drops.Length == 1 && drops[0].stack is >= 1 and <= 3,
                    $"native two participants create one shared slime gel stack when player {finisher} finishes");
                Item gel = drops.Single();
                int itemSlot = Array.IndexOf(Main.item, gel);
                foreach (var output in outputs)
                    check(output.Sent.Count(packet => packet.Length >= 5 && packet[2] == MessageID.SyncItem
                        && BitConverter.ToInt16(packet, 3) == itemSlot) == 1
                        && !output.Sent.Any(packet => packet.Length > 2 && packet[2] == MessageID.InstancedItem),
                        "native shared gel occupies the same synchronized item slot for both clients");
                enemy.StrikeNPC(new NPC.HitInfo { Damage = 100, HitDirection = 1 }, noPlayerInteraction: true);
                check(Main.item.Where(item => item.active && item.type == gelType).SequenceEqual(drops)
                    && outputs.Select(output => output.Sent.Count(packet => packet.Length >= 5 && packet[2] == MessageID.SyncItem
                        && BitConverter.ToInt16(packet, 3) == itemSlot)).All(count => count == 1),
                    "native extra strike on the defeated shared enemy cannot duplicate the gel");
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
}
