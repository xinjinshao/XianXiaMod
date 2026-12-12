using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool naturalSlimePrepared, naturalSlimeSeen, naturalSlimeDefeated;
    private int naturallySpawnedSlime = -1, naturalSlimeTicks, naturalVeinCandidates;

    private void CheckNaturalStarterSlime(bool server)
    {
        string root = Main.SavePath;
        if (!File.Exists(Path.Combine(root, "start-natural-vein.enabled"))) return;
        if (++naturalSlimeTicks > 10800)
        {
            SpiritTideEnemies.InspectSpawn = null;
            SpiritTideEnemies.InspectSpawnCandidate = null;
            string players = string.Join(" ", Main.player.Take(2).Select(actor =>
                $"{actor.Center}/{ShallowSpiritVeinsBiome.CountNearbyTiles(actor)}/{actor.townNPCs}"));
            FailWipe($"starter slime timed out candidates={naturalVeinCandidates} spawn={naturallySpawnedSlime} seen={naturalSlimeSeen} defeated={naturalSlimeDefeated} players={players}");
            return;
        }

        int x = Main.spawnTileX, y = Main.spawnTileY;
        if (!naturalSlimePrepared)
        {
            if (Main.hardMode || Main.player.Take(2).Any(player =>
                player.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.None))
            {
                FailWipe("starter slime fixture must use fresh characters before Hardmode");
                return;
            }
            if (server) PrepareNaturalStarterVein(x, y);
            naturalSlimePrepared = true;
        }
        if (!server)
        {
            Player actor = Main.LocalPlayer;
            actor.Center = new Vector2(x * 16 + (actor.whoAmI == 0 ? -16 : 16), y * 16 - 26);
            actor.velocity = Vector2.Zero;
        }

        int slime = ModContent.NPCType<WanderingSpiritSlime>();
        if (!naturalSlimeSeen)
        {
            if (server ? naturallySpawnedSlime < 0 : !NPC.AnyNPCs(slime)) return;
            Report($"Loopback starter slime spawned {role}");
            naturalSlimeSeen = true;
        }
        if (!File.Exists(Path.Combine(root, "defeat-natural-slime.enabled"))) return;
        if (server && !naturalSlimeDefeated)
        {
            NPC npc = Main.npc[naturallySpawnedSlime];
            if (!npc.active || npc.type != slime)
            {
                FailWipe("tracked starter slime disappeared before defeat");
                return;
            }
            npc.playerInteraction[0] = true;
            npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 100, HitDirection = 1 });
            if (npc.active)
            {
                FailWipe("tracked starter slime survived the defeat");
                return;
            }
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            naturalSlimeDefeated = true;
        }

        int gel = ModContent.ItemType<SpiritGel>();
        int amount = Main.item.Where(item => item.active && item.type == gel).Sum(item => item.stack);
        if (amount == 0) return;
        if (amount > 3)
        {
            FailWipe($"starter slime produced an unexpected gel stack: {amount}");
            return;
        }
        Report($"Loopback starter slime gel {role} stack={amount}");
        role = null;
    }

    private void PrepareNaturalStarterVein(int x, int y)
    {
        Main.dayTime = true;
        Main.time = 7200;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (Vector2.DistanceSquared(npc.Center, new Vector2(x * 16, y * 16)) > 2000 * 2000) continue;
            npc.active = false;
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
        int brick = ModContent.TileType<SpiritVeinConstructedTile>();
        ClearSummonThresholdBackground("SpiritVein", brick);
        const int halfWidth = 104, above = 20, below = 3;
        for (int dx = -halfWidth; dx <= halfWidth; dx++)
        {
            for (int dy = -above; dy <= below; dy++)
                Main.tile[x + dx, y + dy].ClearEverything();
            Main.tile[x + dx, y].ResetToType(TileID.Grass);
            Main.tile[x + dx, y + 1].ResetToType(dx >= -20 && dx < 20 ? (ushort)brick : TileID.Dirt);
            Main.tile[x + dx, y + 2].ResetToType(TileID.Dirt);
        }
        for (int dx = -halfWidth; dx <= halfWidth; dx += 24)
            NetMessage.SendTileSquare(-1, x + dx, y - above, System.Math.Min(24, halfWidth - dx + 1), above + below + 1);
        NetMessage.SendData(MessageID.WorldData);
        SpiritTideEnemies.InspectSpawnCandidate = (_, _) => naturalVeinCandidates++;
        SpiritTideEnemies.InspectSpawn = (npc, source) =>
        {
            if (npc.type != ModContent.NPCType<WanderingSpiritSlime>() || source is not EntitySource_SpawnNPC
                || !Main.player.Take(2).Any(actor => ShallowSpiritVeinsBiome.CountNearbyTiles(actor) >= ShallowSpiritVeinsBiome.RequiredTiles))
                return;
            naturallySpawnedSlime = npc.whoAmI;
            SpiritTideEnemies.InspectSpawn = null;
            SpiritTideEnemies.InspectSpawnCandidate = null;
        };
    }
}
