using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.UI;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool naturalSlimePrepared, naturalSlimeSeen, naturalSlimeDefeated;
    private int naturallySpawnedSlime = -1, naturalSlimeTicks, naturalVeinCandidates;
    private int naturalGelDropCount, naturalGelStableTicks;
    private int naturalGelCycle, naturalGelCollected;
    private bool starterReadyToCraft, starterStoneSeeded, starterTalismanCrafted, starterTalismanUsed;
    private bool starterSuppliesReported, starterCraftReported;
    private readonly int[] naturalGelBaseline = new int[2];

    private void CheckNaturalStarterSlime(bool server)
    {
        string root = Main.SavePath;
        if (!File.Exists(Path.Combine(root, $"start-natural-vein-{naturalGelCycle}.enabled"))) return;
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
        if (starterReadyToCraft)
        {
            CheckStarterAwakening(server, x, y);
            return;
        }

        int slime = ModContent.NPCType<WanderingSpiritSlime>();
        if (!naturalSlimeSeen)
        {
            if (server ? naturallySpawnedSlime < 0 : !NPC.AnyNPCs(slime)) return;
            Report($"Loopback starter slime spawned {role} cycle={naturalGelCycle}");
            naturalSlimeSeen = true;
            naturalSlimeTicks = 0;
        }
        if (!File.Exists(Path.Combine(root, $"defeat-natural-slime-{naturalGelCycle}.enabled"))) return;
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
            Report($"Loopback starter slime gel {role} cycle={naturalGelCycle} stack={naturalGelDropCount}");
        }
        if (!File.Exists(Path.Combine(root, $"pickup-natural-gel-{naturalGelCycle}.enabled"))) return;
        if (!server && role == "Reader0" && drops.Length == 1)
            Main.LocalPlayer.Center = drops[0].Center;

        int collector = StarterGelCount(Main.player[0]) - naturalGelBaseline[0];
        int observer = StarterGelCount(Main.player[1]) - naturalGelBaseline[1];
        if (drops.Length != 0 || collector != naturalGelCollected + naturalGelDropCount || observer != 0)
        {
            naturalGelStableTicks = 0;
            return;
        }
        if (++naturalGelStableTicks < 20) return;
        Report($"Loopback starter slime gel pickup {role} cycle={naturalGelCycle} collector={collector} observer=0");
        if (!File.Exists(Path.Combine(root, "starter-natural-awakening.enabled")))
        {
            role = null;
            return;
        }

        naturalGelCollected = collector;
        naturalSlimeTicks = 0;
        if (naturalGelCollected >= QiDrawingTalisman.SpiritGelCost)
        {
            starterReadyToCraft = true;
            if (server)
            {
                WorldGen.PlaceObject(x + 4, y - 1, TileID.WorkBenches);
                NetMessage.SendTileSquare(-1, x + 4, y - 1, 4, 3);
            }
            return;
        }

        naturalGelCycle++;
        naturalSlimeSeen = naturalSlimeDefeated = false;
        naturallySpawnedSlime = -1;
        naturalGelDropCount = naturalGelStableTicks = 0;
        if (server) WatchForNaturalStarterSlime();
    }

    private void CheckStarterAwakening(bool server, int x, int y)
    {
        const int stoneSlot = 9, talismanSlot = 8;
        var collector = Main.player[0];
        var observer = Main.player[1];
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        string root = Main.SavePath;
        bool craft = File.Exists(Path.Combine(root, "craft-starter-talisman.enabled"));
        bool use = File.Exists(Path.Combine(root, "use-starter-talisman.enabled"));
        if (!server && role == "Reader0")
        {
            collector.Center = new Vector2((x + 4) * 16, y * 16 - 24);
            if (!starterStoneSeeded)
            {
                if (!collector.inventory[stoneSlot].IsAir || !collector.inventory[talismanSlot].IsAir)
                {
                    FailWipe("starter crafting fixture inventory is occupied");
                    return;
                }
                // Supply the stones separately. The gel must come from the natural slime pickup.
                collector.inventory[stoneSlot] = new Item(stone, QiDrawingTalisman.SpiritStoneCost);
                NetMessage.SendData(MessageID.SyncEquipment, number: collector.whoAmI, number2: stoneSlot);
                starterStoneSeeded = true;
            }
            if (craft && !starterTalismanCrafted && !CraftStarterTalisman(collector, talisman, talismanSlot)) return;
            if (use && !starterTalismanUsed)
            {
                collector.selectedItem = talismanSlot;
                NetMessage.SendData(MessageID.PlayerControls, number: collector.whoAmI);
                var item = collector.HeldItem;
                if (item.type != talisman || !item.ModItem.CanUseItem(collector) || item.ModItem.UseItem(collector) != true)
                {
                    FailWipe("crafted starter talisman failed its local use gate");
                    return;
                }
                starterTalismanUsed = true;
            }
        }

        if (!craft)
        {
            Item stones = collector.inventory[stoneSlot];
            if (!starterSuppliesReported && stones.type == stone && stones.stack == QiDrawingTalisman.SpiritStoneCost)
            {
                starterSuppliesReported = true;
                Report($"Loopback starter workbench supplies {role} gel={naturalGelCollected}");
            }
            return;
        }
        if (!collector.inventory[stoneSlot].IsAir
            || StarterGelCount(collector) - naturalGelBaseline[0] != naturalGelCollected - QiDrawingTalisman.SpiritGelCost
            || StarterGelCount(observer) != naturalGelBaseline[1]) return;

        var state = collector.GetModPlayer<XianXiaPlayer>();
        var other = observer.GetModPlayer<XianXiaPlayer>();
        if (other.cultivationStage != CultivationStage.None)
        {
            FailWipe("starter talisman advanced the observer");
            return;
        }
        if (!use)
        {
            if (!starterCraftReported && collector.inventory[talismanSlot].type == talisman
                && collector.inventory[talismanSlot].stack == 1 && state.cultivationStage == CultivationStage.None)
            {
                starterCraftReported = true;
                Report($"Loopback starter talisman crafted {role}");
            }
            return;
        }
        if (!collector.inventory[talismanSlot].IsAir || state.cultivationStage != CultivationStage.QiAwakening
            || !state.discoveredSpiritualEnergy) return;
        Report($"Loopback starter talisman awakened {role} stage=1 observer=0");
        role = null;
    }

    private bool CraftStarterTalisman(Player collector, int talisman, int outputSlot)
    {
        collector.AdjTiles();
        Recipe recipe = AvailableChestRecipe(talisman);
        if (recipe is null || !Main.mouseItem.IsAir)
        {
            FailWipe("starter talisman recipe is unavailable at the prepared workbench");
            return false;
        }
        Main.CraftItem(recipe);
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(collector.inventory, ItemSlot.Context.InventoryItem, outputSlot);
        Main.mouseLeft = Main.mouseLeftRelease = false;
        starterTalismanCrafted = collector.inventory[outputSlot].type == talisman
            && collector.inventory[outputSlot].stack == 1 && Main.mouseItem.IsAir;
        if (!starterTalismanCrafted) FailWipe("starter recipe did not deliver its talisman");
        return starterTalismanCrafted;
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
        WatchForNaturalStarterSlime();
    }

    private void WatchForNaturalStarterSlime()
    {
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
