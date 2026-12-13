using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int TabletGuardSpawnStep = 213;
    private bool tabletSpawnPrepared, tabletSpawnUnlocked, tabletSpawnSeen;
    private bool tabletSpawnPreviousHardmode, tabletSpawnPreviousPlantera, tabletSpawnPreviousGolem;
    private uint tabletSpawnStart, tabletSpawnLastPool;
    private int tabletSpawnCandidates;
    private int tabletSpawnPoolCalls;
    private int tabletLootCycle, tabletLootStable;
    private bool tabletLootDefeated, tabletLootReported;
    private int tabletLootDecree, tabletLootJade, tabletPickupStable;
    private (int OwnerDecree, int OwnerJade, int PeerDecree, int PeerJade)? tabletPickupBaseline;

    private void CheckTabletGuardSpawn(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        int x = Main.spawnTileX, y = Main.spawnTileY;
        int type = ModContent.NPCType<HeavenTabletGuard>();
        if (!tabletSpawnPrepared)
        {
            if (server)
            {
                PrepareTabletSpawnFloor(x, y);
                tabletSpawnPreviousHardmode = Main.hardMode;
                tabletSpawnPreviousPlantera = NPC.downedPlantBoss;
                tabletSpawnPreviousGolem = NPC.downedGolemBoss;
                Main.hardMode = NPC.downedPlantBoss = true;
                NPC.downedGolemBoss = false;
                Main.dayTime = true;
                Main.time = 7200;
                ClearTabletSpawnArea(x, y);
                tabletSpawnStart = tabletSpawnLastPool = Main.GameUpdateCount;
                NetMessage.SendData(MessageID.WorldData);
                SpiritTideEnemies.InspectSpawnCandidate = (info, _) =>
                {
                    tabletSpawnPoolCalls++;
                    tabletSpawnLastPool = Main.GameUpdateCount;
                    if (info.Player.InModBiome<FallenHeavenPalaceBiome>())
                        tabletSpawnCandidates++;
                };
            }
            tabletSpawnPrepared = true;
        }

        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            Vector2 destination = new(x * 16 + (local == owner ? -16 : 16), y * 16 - local.height / 2f);
            if (tabletLootReported && TabletLootMarker("contest"))
            {
                Item contested = FirstTabletLoot();
                if (contested != null)
                    destination = contested.Center + (TabletContestReleased()
                        ? Vector2.Zero : new Vector2(local == owner ? -64 : 64, 0));
            }
            else if (local == peer && tabletPartialConfirmed && TabletLootMarker("peer-pickup"))
            {
                Item remainder = FirstTabletLoot();
                if (remainder != null) destination = remainder.Center;
            }
            else if (local == owner && tabletLootReported && (TabletLootMarker("pickup")
                || TabletLootMarker("capacity") && !TabletLootMarker("space")))
            {
                Item drop = TabletLootMarker("partial") && TabletLootMarker("space")
                    ? FirstPartialTabletLoot(owner)
                    : FirstTabletLoot();
                if (drop != null) destination = drop.Center;
            }
            PinCompanionPlayer(local, destination);
            local.immune = true;
            local.immuneTime = Math.Max(2, local.immuneTime);
            if (++companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }

        if (server && !tabletSpawnSeen && (Main.GameUpdateCount - tabletSpawnStart) % 900 == 0)
            Report($"Loopback tablet spawn waiting unlocked={tabletSpawnUnlocked} pools={tabletSpawnPoolCalls} candidates={tabletSpawnCandidates} "
                + $"biomeTiles={FallenHeavenPalaceBiome.CountNearbyTiles(owner)}/{FallenHeavenPalaceBiome.CountNearbyTiles(peer)} "
                + $"town={owner.townNPCs}/{peer.townNPCs}");
        bool guardActive = NPC.AnyNPCs(type);
        bool awaitingLoot = TabletLootMarker("defeat");
        if (server && !guardActive && (!tabletSpawnSeen || awaitingLoot)
            && Main.GameUpdateCount - tabletSpawnLastPool >= 1200)
        {
            // Reopen candidate slots when other monsters fill the disposable field.
            ClearTabletSpawnArea(x, y);
            tabletSpawnLastPool = Main.GameUpdateCount;
        }
        if (server && !tabletSpawnUnlocked)
        {
            if (guardActive)
            {
                FailWipe("Tablet Guard spawned before Golem in the palace fixture");
                return;
            }
            if (tabletSpawnCandidates < 4 || !owner.InModBiome<FallenHeavenPalaceBiome>()
                || !peer.InModBiome<FallenHeavenPalaceBiome>()) return;
            Report($"Loopback tablet spawn gated candidates={tabletSpawnCandidates}");
            tabletSpawnUnlocked = true;
            tabletSpawnCandidates = 0;
            tabletSpawnStart = tabletSpawnLastPool = Main.GameUpdateCount;
            ClearTabletSpawnArea(x, y);
            NPC.downedGolemBoss = true;
            NetMessage.SendData(MessageID.WorldData);
        }
        if (!tabletSpawnSeen)
        {
            if (!NPC.downedGolemBoss || !guardActive) return;
            tabletSpawnSeen = true;
            if (server)
                Report($"Loopback tablet spawn sample candidates={tabletSpawnCandidates} elapsedTicks={Main.GameUpdateCount - tabletSpawnStart}");
            Report($"Loopback tablet spawn natural {role}");
        }
        if (server && !awaitingLoot && Main.GameUpdateCount % 60 == 0)
        {
            // Readers must see the guard before the driver starts the fatal strike.
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.type == type)
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
        if (awaitingLoot)
            CheckTabletGuardLoot(server, owner, peer, type);
        if (!File.Exists(Path.Combine(Main.SavePath, "tablet-guard-spawn-cleanup.enabled"))) return;
        if (server)
        {
            SpiritTideEnemies.InspectSpawnCandidate = null;
            Main.hardMode = tabletSpawnPreviousHardmode;
            NPC.downedPlantBoss = tabletSpawnPreviousPlantera;
            NPC.downedGolemBoss = tabletSpawnPreviousGolem;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.type != type) continue;
                npc.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }
            NetMessage.SendData(MessageID.WorldData);
        }
        else
        {
            PinCompanionPlayer(local, companionReturnPosition.Value);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        Report($"Loopback tablet spawn cleaned {role}");
        role = null;
    }

    private bool TabletLootMarker(string action) =>
        File.Exists(Path.Combine(Main.SavePath, $"tablet-loot-{tabletLootCycle}-{action}.enabled"));

    private void CheckTabletGuardLoot(bool server, Player owner, Player peer, int guardType)
    {
        int decree = ModContent.ItemType<BrokenDecreeItem>();
        int jade = ModContent.ItemType<BrokenHeavenJade>();
        tabletPickupBaseline ??= (CountTabletInventory(owner, decree), CountTabletInventory(owner, jade),
            CountTabletInventory(peer, decree), CountTabletInventory(peer, jade));
        if (server && !tabletLootDefeated)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.type != guardType) continue;
                if (CountTabletLoot(decree) != 0 || CountTabletLoot(jade) != 0)
                {
                    FailWipe("Tablet Guard loot fixture contains drops before the strike");
                    return;
                }
                int damage = npc.life + 1;
                npc.lastInteraction = owner.whoAmI;
                npc.playerInteraction[owner.whoAmI] = true;
                npc.StrikeNPC(new NPC.HitInfo { Damage = damage, HitDirection = 1 });
                if (npc.active)
                {
                    FailWipe("Tablet Guard survived the fatal fixture strike");
                    return;
                }
                int decreeAfter = CountTabletLoot(decree), jadeAfter = CountTabletLoot(jade);
                npc.StrikeNPC(new NPC.HitInfo { Damage = damage, HitDirection = 1 });
                if (decreeAfter != CountTabletLoot(decree) || jadeAfter != CountTabletLoot(jade))
                {
                    FailWipe("Repeating the fatal Tablet Guard strike changed the drops");
                    return;
                }
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                tabletLootDefeated = true;
                break;
            }
            if (!tabletLootDefeated) return;
        }

        if (!tabletLootReported)
        {
            int decreeStack = CountTabletLoot(decree), jadeStack = CountTabletLoot(jade);
            if (decreeStack < 0 || jadeStack < 0)
            {
                FailWipe("Tablet Guard material has an invalid stack or appears more than once");
                return;
            }
            if (!server)
            {
                bool matches = TabletLootMarker($"expect-{decreeStack}-{jadeStack}");
                tabletLootStable = matches ? tabletLootStable + 1 : 0;
                if (tabletLootStable < 30) return;
            }
            Report($"Loopback tablet loot {role} cycle={tabletLootCycle} decree={decreeStack} jade={jadeStack}");
            tabletLootDecree = decreeStack;
            tabletLootJade = jadeStack;
            tabletLootReported = true;
        }
        bool testCapacity = TabletLootMarker("capacity");
        if (testCapacity && !CheckTabletLootCapacity(server, owner, peer, decree, jade)) return;
        if (TabletLootMarker("contest"))
        {
            if (!CheckTabletLootContest(server, owner, peer, decree, jade)) return;
        }
        else if (tabletCapacityPicked)
        {
            if (!RestoreTabletLootInventory(server, owner)) return;
        }
        else if (testCapacity && TabletLootMarker("partial"))
        {
            CheckTabletPartialPickup(owner, peer, decree, jade);
            return;
        }
        else if (TabletLootMarker("pickup"))
        {
            var baseline = tabletPickupBaseline.Value;
            int ownerDecree = CountTabletInventory(owner, decree), ownerJade = CountTabletInventory(owner, jade);
            int peerDecree = CountTabletInventory(peer, decree), peerJade = CountTabletInventory(peer, jade);
            bool settled = CountTabletLoot(decree) == 0 && CountTabletLoot(jade) == 0
                && ownerDecree == baseline.OwnerDecree + tabletLootDecree && ownerJade == baseline.OwnerJade + tabletLootJade
                && peerDecree == baseline.PeerDecree && peerJade == baseline.PeerJade;
            if (!settled && Main.GameUpdateCount % 300 == 0)
                Report($"Loopback tablet pickup waiting {role} cycle={tabletLootCycle} "
                    + $"loose={CountTabletLoot(decree)}/{CountTabletLoot(jade)} "
                    + $"collector={ownerDecree - baseline.OwnerDecree}/{ownerJade - baseline.OwnerJade} "
                    + $"observer={peerDecree - baseline.PeerDecree}/{peerJade - baseline.PeerJade}");
            tabletPickupStable = settled ? tabletPickupStable + 1 : 0;
            if (tabletPickupStable < 30) return;
            if (testCapacity && (tabletLootDecree > 0 && owner.inventory[0].stack != owner.inventory[0].maxStack
                || tabletLootJade > 0 && owner.inventory[1].stack != owner.inventory[1].maxStack))
            {
                FailWipe("Tablet Guard pickup did not fill the reserved stacks");
                return;
            }
            Report($"Loopback tablet loot picked {role} cycle={tabletLootCycle} decree={tabletLootDecree} jade={tabletLootJade} observer=0");
            if (testCapacity)
            {
                tabletCapacityPicked = true;
                return;
            }
        }
        else
        {
            if (!TabletLootMarker("clear")) return;
            if (server)
            {
                foreach (Item item in Main.ActiveItems)
                {
                    if (item.type != decree && item.type != jade) continue;
                    int slot = item.whoAmI;
                    item.TurnToAir();
                    NetMessage.SendData(MessageID.SyncItem, number: slot);
                }
            }
            else if (CountTabletLoot(decree) != 0 || CountTabletLoot(jade) != 0)
                return;
            Report($"Loopback tablet loot cleared {role} cycle={tabletLootCycle}");
        }
        tabletLootCycle++;
        tabletLootStable = tabletPickupStable = 0;
        tabletPickupBaseline = null;
        tabletLootDefeated = tabletLootReported = false;
        tabletCapacityReady = tabletCapacityPicked = false;
        tabletCapacityStable = 0;
        tabletPartialConfirmed = false;
        tabletContestStaged = false;
        tabletContestReleaseAt = null;
    }

    private static int CountTabletInventory(Player player, int type)
    {
        int stack = 0;
        for (int slot = 0; slot < 58; slot++)
            if (player.inventory[slot].type == type)
                stack += player.inventory[slot].stack;
        return stack;
    }

    private static int CountTabletLoot(int type)
    {
        int stack = 0;
        foreach (Item item in Main.ActiveItems)
        {
            if (item.type != type) continue;
            if (stack != 0 || item.stack is < 1 or > 2) return -1;
            stack = item.stack;
        }
        return stack;
    }

    private static void ClearTabletSpawnArea(int x, int y)
    {
        Vector2 center = new(x * 16, y * 16);
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (Vector2.DistanceSquared(npc.Center, center) > 2000 * 2000) continue;
            npc.active = false;
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
    }

    private static void PrepareTabletSpawnFloor(int x, int y)
    {
        const int halfWidth = 104, above = 20, below = 3;
        ushort brick = (ushort)ModContent.TileType<FallenHeavenConstructedTile>();
        for (int dx = -halfWidth; dx <= halfWidth; dx++)
        {
            for (int dy = -above; dy <= below; dy++)
                Main.tile[x + dx, y + dy].ClearEverything();
            Main.tile[x + dx, y].ResetToType(TileID.Stone);
            for (int dy = 1; dy <= below; dy++)
                Main.tile[x + dx, y + dy].ResetToType(dx >= -32 && dx < 32 ? brick : TileID.Stone);
        }
        for (int dx = -halfWidth; dx <= halfWidth; dx += 24)
            NetMessage.SendTileSquare(-1, x + dx, y - above, Math.Min(24, halfWidth - dx + 1), above + below + 1);
    }
}
