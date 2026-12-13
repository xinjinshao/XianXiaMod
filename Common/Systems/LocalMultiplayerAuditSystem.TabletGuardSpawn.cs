using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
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
            PinCompanionPlayer(local, new Vector2(x * 16 + (local == owner ? -16 : 16), y * 16 - local.height / 2f));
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
        if (server && !guardActive && !tabletSpawnSeen && Main.GameUpdateCount - tabletSpawnLastPool >= 1200)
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
