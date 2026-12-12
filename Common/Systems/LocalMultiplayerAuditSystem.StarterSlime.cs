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
    private int naturalGelDropCount, naturalGelStableTicks;
    private readonly int[] naturalGelBaseline = new int[2];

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
            for (int slot = 0; slot < 2; slot++)
                naturalGelBaseline[slot] = StarterGelCount(Main.player[slot]);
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
            naturalSlimeTicks = 0;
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
        Item[] drops = Main.item.Where(item => item.active && item.type == gel).ToArray();
        if (naturalGelDropCount == 0)
        {
            if (drops.Length == 0) return;
            if (drops.Length != 1 || drops[0].stack is < 1 or > 3)
            {
                FailWipe("starter slime produced an unexpected gel drop");
                return;
            }
            naturalGelDropCount = drops[0].stack;
            naturalSlimeTicks = 0;
            Report($"Loopback starter slime gel {role} stack={naturalGelDropCount}");
        }
        if (!File.Exists(Path.Combine(root, "pickup-natural-gel.enabled"))) return;
        if (!server && role == "Reader0" && drops.Length == 1)
            Main.LocalPlayer.Center = drops[0].Center;

        int collector = StarterGelCount(Main.player[0]) - naturalGelBaseline[0];
        int observer = StarterGelCount(Main.player[1]) - naturalGelBaseline[1];
        if (drops.Length != 0 || collector != naturalGelDropCount || observer != 0)
        {
            naturalGelStableTicks = 0;
            return;
        }
        if (++naturalGelStableTicks < 20) return;
        Report($"Loopback starter slime gel pickup {role} collector={collector} observer=0");
        role = null;
    }

    private static int StarterGelCount(Player player)
    {
        int gel = ModContent.ItemType<SpiritGel>();
        return player.inventory.Take(58).Where(item => item.type == gel).Sum(item => item.stack);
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
