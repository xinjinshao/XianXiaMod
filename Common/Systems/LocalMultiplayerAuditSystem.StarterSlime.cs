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
using XianXia.Content.Tiles;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool naturalSlimePrepared, naturalSlimeSeen, naturalSlimeDefeated;
    private int naturallySpawnedSlime = -1, naturalSlimeTicks, naturalVeinCandidates;
    private int naturalGelDropCount, naturalGelStableTicks;
    private int naturalGelCycle, naturalGelCollected;
    private int starterEnemyType, starterMaterialType, starterMaterialMax;
    private string starterEnemyName;
    private int starterMaterialAttempts;
    private bool starterContest, starterContestApproached;
    private Vector2 starterContestDropCenter;
    private bool starterReadyToCraft, starterSeamReported, starterTalismanCrafted, starterTalismanUsed;
    private bool starterSuppliesReported, starterCraftReported;
    private bool starterBenchCrafted, starterBenchPlaced;
    private bool starterBenchInventoryReported, starterBenchTileReported;
    private bool starterTreesReported, starterWoodReported;
    private int starterWoodAtCraft, starterAxeTicks, starterWoodTicks, starterWoodStableTicks;
    private readonly int[] naturalGelBaseline = new int[2];
    private readonly int[] naturalStoneBaseline = new int[2];
    private const int StarterSeamOffset = 9;

    private void CheckNaturalStarterSlime(bool server)
    {
        string root = Main.SavePath;
        if (!File.Exists(Path.Combine(root, $"start-natural-vein-{naturalGelCycle}.enabled"))) return;
        if (++naturalSlimeTicks > 21600)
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
            string enemyPath = Path.Combine(root, "starter-enemy.txt");
            starterEnemyName = File.Exists(enemyPath) ? File.ReadAllText(enemyPath).Trim() : "slime";
            starterContest = File.Exists(Path.Combine(root, "starter-pickup-contest.enabled"));
            (starterEnemyType, starterMaterialType, starterMaterialMax) = starterEnemyName switch
            {
                "worm" => (ModContent.NPCType<ShatteredJadeWorm>(), ModContent.ItemType<LowGradeSpiritStone>(), 2),
                "bat" => (ModContent.NPCType<TalismanBat>(), ModContent.ItemType<SpiritGel>(), 2),
                "slime" => (ModContent.NPCType<WanderingSpiritSlime>(), ModContent.ItemType<SpiritGel>(), 3),
                _ => (0, 0, 0),
            };
            if (starterEnemyType == 0 || (starterEnemyName != "slime" && File.Exists(Path.Combine(root, "starter-natural-awakening.enabled"))))
            {
                FailWipe("Invalid starter enemy for the requested audit");
                return;
            }
            if (Main.hardMode || Main.player.Take(2).Any(player =>
                player.GetModPlayer<XianXiaPlayer>().cultivationStage != CultivationStage.None))
            {
                FailWipe("starter slime fixture must use fresh characters before Hardmode");
                return;
            }
            if (server)
            {
                PrepareNaturalStarterVein(x, y);
                if (File.Exists(Path.Combine(root, "starter-natural-awakening.enabled")))
                {
                    foreach (int column in StarterTreeColumns(x))
                    {
                        if (!WorldGen.GrowTree(column, y))
                        {
                            FailWipe($"starter tree could not grow above {column},{y}");
                            return;
                        }
                        NetMessage.SendTileSquare(-1, column - 3, y - 20, 7, 21);
                    }
                }
            }
            for (int slot = 0; slot < 2; slot++)
                naturalGelBaseline[slot] = StarterMaterialCount(Main.player[slot], starterMaterialType);
            naturalSlimePrepared = true;
        }
        if (!server)
        {
            Player actor = Main.LocalPlayer;
            actor.Center = new Vector2(x * 16 + (actor.whoAmI == 0 ? -16 : 16), y * 16 - 26);
            actor.velocity = Vector2.Zero;
        }
        if (!File.Exists(Path.Combine(root, "watch-starter-slime.enabled"))
            && File.Exists(Path.Combine(root, "starter-natural-awakening.enabled")))
        {
            CheckStarterWood(server, Main.player[0], Main.player[1], x, y, root);
            naturalSlimeTicks = 0;
            return;
        }
        if (server && starterEnemyName != "slime" && naturallySpawnedSlime < 0)
        {
            if (++starterMaterialAttempts > 16)
            {
                FailWipe($"Starter {starterEnemyName} did not produce its material in sixteen kills");
                return;
            }
            naturallySpawnedSlime = NPC.NewNPC(new EntitySource_Misc("XianXiaStarterMaterialAudit"),
                (x + 8) * 16, y * 16, starterEnemyType);
            if (naturallySpawnedSlime < 0 || naturallySpawnedSlime >= Main.maxNPCs)
            {
                FailWipe($"Could not allocate starter {starterEnemyName}");
                return;
            }
            NetMessage.SendData(MessageID.SyncNPC, number: naturallySpawnedSlime);
        }
        if (server && !naturalSlimeSeen && naturalGelCycle == 0 && SpiritTideEnemies.InspectSpawn is null
            && naturallySpawnedSlime < 0)
        {
            if (starterWoodReported) PrepareNaturalStarterVein(x, y);
            WatchForNaturalStarterSlime();
        }
        if (starterReadyToCraft)
        {
            CheckStarterAwakening(server, x, y);
            return;
        }

        if (!naturalSlimeSeen)
        {
            if (server ? naturallySpawnedSlime < 0 : !NPC.AnyNPCs(starterEnemyType)) return;
            Report($"Loopback starter {starterEnemyName} spawned {role} cycle={naturalGelCycle}");
            naturalSlimeSeen = true;
            naturalSlimeTicks = 0;
        }
        if (!File.Exists(Path.Combine(root, $"defeat-natural-slime-{naturalGelCycle}.enabled"))) return;
        if (server && !naturalSlimeDefeated)
        {
            if (naturallySpawnedSlime < 0) return;
            NPC npc = Main.npc[naturallySpawnedSlime];
            if (!npc.active || npc.type != starterEnemyType)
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
            if (starterEnemyName != "slime" && !Main.item.Any(item => item.active && item.type == starterMaterialType))
            {
                Report($"Loopback starter {starterEnemyName} no material server");
                naturallySpawnedSlime = -1;
                return;
            }
            naturalSlimeDefeated = true;
        }

        Item[] drops = Main.item.Where(item => item.active && item.type == starterMaterialType).ToArray();
        if (naturalGelDropCount == 0)
        {
            if (drops.Length == 0) return;
            if (drops.Length != 1 || drops[0].stack < 1 || drops[0].stack > starterMaterialMax)
            {
                FailWipe("starter slime produced an unexpected gel drop");
                return;
            }
            naturalGelDropCount = drops[0].stack;
            starterContestDropCenter = drops[0].Center;
            naturalSlimeTicks = 0;
            Report($"Loopback starter {starterEnemyName} {StarterMaterialLabel} {role} cycle={naturalGelCycle} stack={naturalGelDropCount}");
        }
        string pickupRoot = starterContest ? Path.Combine(root, "..", "server") : root;
        if (!File.Exists(Path.Combine(pickupRoot, $"pickup-natural-gel-{naturalGelCycle}.enabled"))) return;
        if (!server && starterContest && !starterContestApproached)
        {
            Main.LocalPlayer.Center = drops.Length == 1 ? drops[0].Center : starterContestDropCenter;
            starterContestApproached = true;
            Report($"Loopback starter {starterEnemyName} contest approached {role}");
        }
        if (!server && (starterContest || role == "Reader0") && drops.Length == 1)
            Main.LocalPlayer.Center = drops[0].Center;

        int collector = StarterMaterialCount(Main.player[0], starterMaterialType) - naturalGelBaseline[0];
        int observer = StarterMaterialCount(Main.player[1], starterMaterialType) - naturalGelBaseline[1];
        int expected = naturalGelCollected + naturalGelDropCount;
        bool pickedUp = starterContest
            ? (collector == expected && observer == 0) || (collector == 0 && observer == expected)
            : collector == expected && observer == 0;
        if (drops.Length != 0 || !pickedUp)
        {
            naturalGelStableTicks = 0;
            return;
        }
        if (++naturalGelStableTicks < 20) return;
        Report($"Loopback starter {starterEnemyName} {StarterMaterialLabel} pickup {role} cycle={naturalGelCycle} collector={collector} observer={observer}");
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
                int stone = ModContent.ItemType<LowGradeSpiritStone>();
                // Separate ore yields from any optional stone drop from the slime.
                foreach (Item item in Main.ActiveItems)
                {
                    if (item.type != stone) continue;
                    int slot = item.whoAmI;
                    item.TurnToAir();
                    NetMessage.SendData(MessageID.SyncItem, number: slot);
                }
                ushort ore = (ushort)ModContent.TileType<SpiritOreTile>();
                for (int dx = 0; dx < QiDrawingTalisman.SpiritStoneCost; dx++)
                    Main.tile[x + StarterSeamOffset + dx, y - 1].ResetToType(ore);
                NetMessage.SendTileSquare(-1, x + StarterSeamOffset, y - 1, QiDrawingTalisman.SpiritStoneCost, 1);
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
        const int talismanSlot = 8;
        var collector = Main.player[0];
        var observer = Main.player[1];
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        string root = Main.SavePath;
        int ore = ModContent.TileType<SpiritOreTile>();
        int[] unmined = Enumerable.Range(x + StarterSeamOffset, QiDrawingTalisman.SpiritStoneCost)
            .Where(column => Main.tile[column, y - 1].HasTile && Main.tile[column, y - 1].TileType == ore).ToArray();
        Item[] looseStones = Main.item.Where(item => item.active && item.type == stone).ToArray();
        int StoneCount(Player player) => player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack);
        if (!starterSeamReported)
        {
            if (unmined.Length != QiDrawingTalisman.SpiritStoneCost || looseStones.Length != 0) return;
            naturalStoneBaseline[0] = StoneCount(collector);
            naturalStoneBaseline[1] = StoneCount(observer);
            starterSeamReported = true;
            Report($"Loopback starter ore ready {role} blocks={unmined.Length}");
        }
        bool mine = File.Exists(Path.Combine(root, "mine-starter-ore.enabled"));
        bool placeBench = File.Exists(Path.Combine(root, "place-starter-workbench.enabled"));
        bool craft = File.Exists(Path.Combine(root, "craft-starter-talisman.enabled"));
        bool use = File.Exists(Path.Combine(root, "use-starter-talisman.enabled"));
        if (!server && role == "Reader0")
        {
            collector.Center = new Vector2((x + 4) * 16, y * 16 - 24);
            if (mine && !starterSuppliesReported)
            {
                if (looseStones.Length > 0)
                    collector.Center = looseStones[0].Center;
                else if (unmined.Length > 0)
                {
                    collector.Center = new Vector2(unmined[0] * 16 + 8, y * 16 - 40);
                    if (naturalSlimeTicks % 8 == 0)
                        collector.PickTile(unmined[0], y - 1, new Item(ItemID.CopperPickaxe).pick);
                }
            }
            if (craft && !starterTalismanCrafted)
            {
                if (!CraftStarterItem(collector, talisman, talismanSlot)) return;
                starterTalismanCrafted = true;
            }
            if (use && !starterTalismanUsed)
            {
                if (!UseAuditStarterTalisman(collector, talisman, talismanSlot)) return;
                starterTalismanUsed = true;
            }
        }

        if (!craft)
        {
            if (!starterSuppliesReported && unmined.Length == 0 && looseStones.Length == 0
                && StoneCount(collector) - naturalStoneBaseline[0] == QiDrawingTalisman.SpiritStoneCost
                && StoneCount(observer) == naturalStoneBaseline[1])
            {
                starterSuppliesReported = true;
                Report($"Loopback starter workbench supplies {role} mined={QiDrawingTalisman.SpiritStoneCost} gel={naturalGelCollected}");
            }
            if (starterSuppliesReported)
            {
                if (!server && role == "Reader0" && starterWoodReported && !starterBenchPlaced)
                    CheckStarterWorkbench(collector, x + 4, y - 1, root);
            }
            Item bench = collector.inventory[talismanSlot];
            if (starterWoodReported && !placeBench && !starterBenchInventoryReported
                && bench.type == ItemID.WorkBench && bench.stack == 1 && !IsStarterBenchPlaced(x + 4, y - 1)
                && StarterWoodCount(collector) == starterWoodAtCraft - StarterWoodCost && StarterWoodCount(observer) == 0)
            {
                starterBenchInventoryReported = true;
                Report($"Loopback starter workbench crafted {role}");
            }
            if (placeBench && !starterBenchTileReported && bench.IsAir && IsStarterBenchPlaced(x + 4, y - 1))
            {
                starterBenchTileReported = true;
                Report($"Loopback starter workbench placed {role}");
            }
            return;
        }
        if (StoneCount(collector) != naturalStoneBaseline[0] || StoneCount(observer) != naturalStoneBaseline[1]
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

    private bool UseAuditStarterTalisman(Player actor, int talisman, int slot)
    {
        actor.selectedItem = slot;
        NetMessage.SendData(MessageID.PlayerControls, number: actor.whoAmI);
        var item = actor.HeldItem;
        bool used = item.type == talisman && item.ModItem.CanUseItem(actor) && item.ModItem.UseItem(actor) == true;
        if (!used) FailWipe("crafted starter talisman failed its local use gate");
        return used;
    }

    private const int StarterWoodCost = 10;

    private static int[] StarterTreeColumns(int x) => new[] { x - 10, x - 20, x - 30 };

    private static int StarterWoodCount(Player actor) =>
        actor.inventory.Take(58).Where(item => item.type == ItemID.Wood).Sum(item => item.stack);

    private void CheckStarterWood(bool server, Player collector, Player observer, int x, int y, string root)
    {
        if (starterWoodReported) return;
        int[] trunks = StarterTreeColumns(x).Where(column =>
            Main.tile[column, y - 1].HasTile && Main.tile[column, y - 1].TileType == TileID.Trees).ToArray();
        if (!starterTreesReported)
        {
            if (trunks.Length != 3) return;
            if (StarterWoodCount(collector) != 0 || StarterWoodCount(observer) != 0)
            {
                FailWipe("starter harvest must start without wood");
                return;
            }
            starterTreesReported = true;
            Report($"Loopback starter trees ready {role}");
        }
        if (!File.Exists(Path.Combine(root, "harvest-starter-wood.enabled"))) return;
        Item[] drops = Main.item.Where(item => item.active && item.type == ItemID.Wood).ToArray();
        if (++starterWoodTicks > 2400)
        {
            FailWipe($"starter harvest stalled trunks={string.Join(",", trunks)} drops={string.Join(" ", drops.Select(item => $"{item.stack}@{item.Center}"))} collector={StarterWoodCount(collector)} observer={StarterWoodCount(observer)}");
            return;
        }
        if (!server && role == "Reader0")
        {
            const int axeSlot = 9;
            if (collector.inventory[axeSlot].IsAir)
                collector.inventory[axeSlot] = new Item(ItemID.CopperAxe);
            if (collector.inventory[axeSlot].type != ItemID.CopperAxe)
            {
                FailWipe("starter harvest axe slot is occupied");
                return;
            }
            if (drops.Length > 0)
                collector.Center = drops[0].Center;
            else if (trunks.Length > 0 && ++starterAxeTicks % 12 == 0)
                UseAuditItemOnTile(collector, axeSlot, trunks[0], y - 1);
        }
        if (trunks.Length != 0 || StarterWoodCount(collector) < StarterWoodCost
            || StarterWoodCount(observer) != 0)
        {
            starterWoodStableTicks = 0;
            return;
        }
        if (++starterWoodStableTicks < 30) return;
        starterWoodAtCraft = StarterWoodCount(collector);
        starterWoodReported = true;
        Report($"Loopback starter wood harvested {role} count={starterWoodAtCraft}");
    }

    private void CheckStarterWorkbench(Player collector, int x, int y, string root)
    {
        const int benchSlot = 8;
        if (!starterBenchCrafted)
        {
            if (!File.Exists(Path.Combine(root, "craft-starter-workbench.enabled"))) return;
            if (!CraftStarterItem(collector, ItemID.WorkBench, benchSlot)) return;
            if (StarterWoodCount(collector) != starterWoodAtCraft - StarterWoodCost)
            {
                FailWipe("starter workbench did not consume its wood");
                return;
            }
            starterBenchCrafted = true;
            return;
        }
        if (!File.Exists(Path.Combine(root, "place-starter-workbench.enabled"))) return;

        UseAuditItemOnTile(collector, benchSlot, x, y);
        if (!collector.inventory[benchSlot].IsAir || !IsStarterBenchPlaced(x, y))
        {
            FailWipe("starter workbench placement or inventory debit failed");
            return;
        }
        starterBenchPlaced = true;
    }

    private static bool IsStarterBenchPlaced(int x, int y) =>
        Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.WorkBenches
        && Main.tile[x + 1, y].HasTile && Main.tile[x + 1, y].TileType == TileID.WorkBenches;

    private bool CraftStarterItem(Player collector, int type, int outputSlot)
    {
        collector.AdjTiles();
        Recipe recipe = AvailableChestRecipe(type);
        if (recipe is null || !Main.mouseItem.IsAir || !collector.inventory[outputSlot].IsAir)
        {
            FailWipe($"starter recipe {type} is unavailable or the destination is occupied");
            return false;
        }
        Main.CraftItem(recipe);
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(collector.inventory, ItemSlot.Context.InventoryItem, outputSlot);
        Main.mouseLeft = Main.mouseLeftRelease = false;
        bool crafted = collector.inventory[outputSlot].type == type
            && collector.inventory[outputSlot].stack == 1 && Main.mouseItem.IsAir;
        if (!crafted) FailWipe($"starter recipe did not deliver item {type}");
        return crafted;
    }

    private string StarterMaterialLabel => starterEnemyName == "worm" ? "stone" : "gel";

    private static int StarterGelCount(Player player) => StarterMaterialCount(player, ModContent.ItemType<SpiritGel>());

    private static int StarterMaterialCount(Player player, int type)
        => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);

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
    }

    private void WatchForNaturalStarterSlime()
    {
        SpiritTideEnemies.InspectSpawnCandidate = (_, _) => naturalVeinCandidates++;
        SpiritTideEnemies.InspectSpawn = (npc, source) =>
        {
            if (npc.type != starterEnemyType || source is not EntitySource_SpawnNPC
                || !Main.player.Take(2).Any(actor => ShallowSpiritVeinsBiome.CountNearbyTiles(actor) >= ShallowSpiritVeinsBiome.RequiredTiles))
                return;
            naturallySpawnedSlime = npc.whoAmI;
            SpiritTideEnemies.InspectSpawn = null;
            SpiritTideEnemies.InspectSpawnCandidate = null;
        };
    }
}
