using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.Weapons;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditConstructedBiomeCrafting(Action<bool, string> check)
    {
        if (Main.notTheBeesWorld)
            AuditHoneyWorldConstructionMaterials(check);

        int x = Main.maxTilesX / 2;
        const int y = 30;
        var tiles = new AuditTileSnapshot[11, 7];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 5, y + dy - 4]);

        var previousPlayer = Main.player[0];
        var cursor = Main.mouseItem;
        var random = Main.rand;
        var available = (int[])Main.availableRecipe.Clone();
        var recipeState = (Main.numAvailableRecipes, Main.focusRecipe, Main.stackSplit);
        var context = (Main.netMode, Main.myPlayer, Main.showItemText);
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var mouseButtons = (Main.mouseLeft, Main.mouseLeftRelease);
        using var audio = new MonoMod.RuntimeDetour.Hook(typeof(Player).GetMethod("ItemCheck_PlayInstruments",
            BindingFlags.Instance | BindingFlags.NonPublic)!, (Action<Action<Player, Item>, Player, Item>)((_, _, _) => { }));

        try
        {
            var actor = new Player { whoAmI = 0, active = true, Center = new Vector2(x * 16, y * 16) };
            Main.player[0] = actor;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.showItemText = false;
            Main.stackSplit = 0;
            Main.rand = new Terraria.Utilities.UnifiedRandom(1333);

            for (int dx = 0; dx < tiles.GetLength(0); dx++)
                for (int dy = 0; dy < tiles.GetLength(1); dy++)
                    Main.tile[x + dx - 5, y + dy - 4].ClearEverything();
            for (int dx = 0; dx < 2; dx++)
            {
                var ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            int placementX = x + 3;
            var placementGround = Main.tile[placementX, y + 1];
            placementGround.HasTile = true;
            placementGround.TileType = TileID.Stone;
            var ledger = ModContent.GetInstance<SectLedger>();
            string bench = ledger.GetLocalization("Guidance.WorkBench").Value;
            AuditHoneyWorldStoneRecipe(check, actor, x, y);
            foreach (var block in ModContent.GetInstance<SpiritVeinBiomeBlock>().Mod.GetContent<ConstructedBiomeBlock>())
            {
                var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => entry.createItem.type == block.Type && !entry.Disabled);
                var (summon, threshold, biome) = block switch
                {
                    SpiritVeinBiomeBlock => (ModContent.ItemType<SpiritVeinIncense>(), ShallowSpiritVeinsBiome.RequiredTiles, (ModBiome)ModContent.GetInstance<ShallowSpiritVeinsBiome>()),
                    GreenwoodBiomeBlock => (ModContent.ItemType<SummonGardenBrokenKey>(), GreenwoodHerbGardenBiome.RequiredTiles, ModContent.GetInstance<GreenwoodHerbGardenBiome>()),
                    FurnaceBiomeBlock => (ModContent.ItemType<SummonOldFurnaceEmber>(), SunkenFurnaceVeinBiome.RequiredTiles, ModContent.GetInstance<SunkenFurnaceVeinBiome>()),
                    ThunderBiomeBlock => (ModContent.ItemType<SummonThunderCallingJade>(), ThunderMarshCloudsBiome.RequiredTiles, ModContent.GetInstance<ThunderMarshCloudsBiome>()),
                    StarAbyssBiomeBlock => (ModContent.ItemType<SummonStarAbyssMembrane>(), StarAbyssRiftBiome.RequiredTiles, ModContent.GetInstance<StarAbyssRiftBiome>()),
                    SectRuinBiomeBlock => (ModContent.ItemType<SummonSectTrialToken>(), TenThousandSectsRuinsBiome.RequiredTiles, ModContent.GetInstance<TenThousandSectsRuinsBiome>()),
                    FallenHeavenBiomeBlock => (ModContent.ItemType<SummonHeavenTabletRubbing>(), FallenHeavenPalaceBiome.RequiredTiles, ModContent.GetInstance<FallenHeavenPalaceBiome>()),
                    MoonboneBiomeBlock => (ModContent.ItemType<SummonMoonboneRitualTalisman>(), MoonboneAbyssBiome.RequiredTiles, ModContent.GetInstance<MoonboneAbyssBiome>()),
                    _ => throw new InvalidOperationException("Missing arena guide case for " + block.Name)
                };
                string name = Lang.GetItemNameValue(block.Type);
                string needsStation = ledger.GetLocalization("Guidance.ArtificialArenaNeedsStation").Format(bench, name);
                string readyAtStation = ledger.GetLocalization("Guidance.ReadyToCraftAtStation").Format(bench, name);
                bool IsAvailable()
                {
                    Recipe.FindRecipes();
                    return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
                }

                Main.mouseItem = new Item();
                var material = recipe.requiredItem[0];
                var catalyst = recipe.requiredItem[1];
                int batches = (threshold + recipe.createItem.stack - 1) / recipe.createItem.stack;
                int requiredMaterial = material.stack * batches;
                bool convertMud = Main.notTheBeesWorld && block is SpiritVeinBiomeBlock;
                actor.inventory[0] = convertMud ? new Item() : new Item(material.type, requiredMaterial);
                actor.inventory[1] = new Item(catalyst.type, catalyst.stack * batches);
                actor.inventory[2] = new Item();
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                if (convertMud)
                {
                    WorldGen.PlaceObject(x, y, TileID.WorkBenches);
                    actor.AdjTiles();
                    AuditConvertMudForSpiritVein(check, actor, requiredMaterial);
                    WorldGen.KillTile(x, y, noItem: true);
                    actor.AdjTiles();
                }
                check(!actor.adjTile[TileID.WorkBenches] && !IsAvailable(), $"native {block.Name} requires a nearby Work Bench");
                check(SectLedger.ArenaRecipeGuidance(summon, actor).Contains(needsStation),
                    $"native {block.Name} ledger directs the builder to a Work Bench for the planned batches");

                WorldGen.PlaceObject(x, y, TileID.WorkBenches);
                actor.AdjTiles();
                check(actor.adjTile[TileID.WorkBenches] && IsAvailable(), $"native {block.Name} lists with exact materials at a placed Work Bench");
                check(SectLedger.ArenaRecipeGuidance(summon, actor).Contains(readyAtStation),
                    $"native {block.Name} ledger detects the real placed Work Bench");
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
                check(IsAvailable() == (recipe.Conditions.Count == 0), $"native {block.Name} respects its world recipe gate");
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                for (int batch = 1; batch < batches; batch++)
                {
                    check(IsAvailable(), $"native {block.Name} early batch lists at the placed work bench");
                    Main.CraftItem(recipe);
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 2);
                    check(Main.mouseItem.IsAir && actor.inventory[2].type == block.Type
                        && actor.inventory[2].stack == batch * recipe.createItem.stack,
                        $"native {block.Name} early batch comes from the registered recipe");
                }
                int carried = actor.inventory[2].stack;
                actor.inventory[0].stack--;
                check(!IsAvailable(), $"native {block.Name} does not list one base material short");
                string shortage = ledger.GetLocalization("Guidance.ArtificialArenaInventory")
                    .Format($"{Lang.GetItemNameValue(material.type)} {material.stack - 1}/{material.stack}");
                string insufficient = SectLedger.ArenaRecipeGuidance(summon, actor);
                check(insufficient.Contains(shortage) && !insufficient.Contains(readyAtStation),
                    $"native {block.Name} ledger reflects the same one-unit shortage as the recipe list");
                actor.inventory[0].stack++;
                actor.inventory[1].TurnToAir();
                check(!IsAvailable(), $"native {block.Name} does not list without its catalyst");
                actor.inventory[1] = new Item(catalyst.type, catalyst.stack);
                check(IsAvailable(), $"native {block.Name} lists again after restoring its catalyst");

                Main.CraftItem(recipe);
                check(actor.inventory[0].IsAir && actor.inventory[1].IsAir && Main.mouseItem.type == block.Type
                    && Main.mouseItem.stack == recipe.createItem.stack && !IsAvailable(),
                    $"native {block.Name} consumes one batch of ingredients and creates the registered stack exactly once");
                WorldGen.KillTile(x, y, noItem: true);
                actor.AdjTiles();
                check(!actor.adjTile[TileID.WorkBenches], "native removed Work Bench stops providing recipe adjacency");

                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 0);
                Item crafted = actor.inventory[0];
                int craftedCount = recipe.createItem.stack;
                check(Main.mouseItem.IsAir && crafted.type == block.Type && crafted.stack == craftedCount,
                    $"native {block.Name} crafted stack transfers from the cursor into inventory");
                string enough = ledger.GetLocalization("Guidance.ArtificialArenaCarried").Format(name, threshold);
                check(SectLedger.ArenaRecipeGuidance(summon, actor) == "\n" + enough,
                    $"native {block.Name} ledger switches to placement after inventory receives the crafted batch");
                int tileType = crafted.createTile;
                UseCraftedArenaPlaceable(actor, 0, placementX, y);
                var placed = Main.tile[placementX, y];
                check(placed.HasTile && placed.TileType == tileType && actor.inventory[0].stack == craftedCount - 1,
                    $"native {block.Name} crafted output uses and consumes one block at the cleared fixture");
                AuditPlacedItemRecovery(check, actor, placementX, y, block.Type);
                check(actor.inventory.Where(item => item.type == block.Type).Sum(item => item.stack) == craftedCount + carried,
                    $"native {block.Name} recovered block restores the crafted batch count");
                AuditCraftedArenaPlacement(check, actor, biome, summon, block.Type, threshold, x - 20, y + 13);
            }
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
                for (int dy = 0; dy < tiles.GetLength(1); dy++)
                    tiles[dx, dy].Restore(Main.tile[x + dx - 5, y + dy - 4]);
            Main.player[0] = previousPlayer;
            Main.mouseItem = cursor;
            Main.rand = random;
            available.CopyTo(Main.availableRecipe, 0);
            (Main.numAvailableRecipes, Main.focusRecipe, Main.stackSplit) = recipeState;
            (Main.netMode, Main.myPlayer, Main.showItemText) = context;
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            (Main.mouseLeft, Main.mouseLeftRelease) = mouseButtons;
        }
    }

    private static void AuditHoneyWorldConstructionMaterials(Action<bool, string> check)
    {
        var materials = new[]
        {
            (Block: ModContent.ItemType<SpiritVeinBiomeBlock>(), Item: ItemID.StoneBlock,
                Tile: TileID.Mud, Threshold: ShallowSpiritVeinsBiome.RequiredTiles),
            (Block: ModContent.ItemType<GreenwoodBiomeBlock>(), Item: ItemID.DirtBlock,
                Tile: TileID.Dirt, Threshold: GreenwoodHerbGardenBiome.RequiredTiles)
        };
        foreach (var material in materials)
        {
            var recipe = Main.recipe.Take(Recipe.numRecipes)
                .Single(entry => entry.createItem.type == material.Block && !entry.Disabled);
            int cost = recipe.requiredItem.Single(item => item.type == material.Item).stack;
            int required = cost * ((material.Threshold + recipe.createItem.stack - 1) / recipe.createItem.stack);
            int found = 0;
            for (int x = 10; x < Main.maxTilesX - 10 && found < required; x++)
                for (int y = 10; y < Main.maxTilesY - 10 && found < required; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && tile.TileType == material.Tile)
                        found++;
                }
            check(found >= required, $"native honey world contains terrain for {Lang.GetItemNameValue(material.Block)}: {found}/{required}, tile type {material.Tile}");
        }
    }

    private static void AuditHoneyWorldStoneRecipe(Action<bool, string> check, Player actor, int x, int y)
    {
        var recipe = FindHoneyWorldStoneRecipe();
        int incense = ModContent.ItemType<SpiritVeinIncense>();
        string source = HoneyWorldConstructionRecipes.StoneSource();
        bool original = Main.notTheBeesWorld;
        bool Available()
        {
            Recipe.FindRecipes();
            return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
        }
        try
        {
            Main.notTheBeesWorld = true;
            check(recipe.createItem.stack == 1 && recipe.requiredItem.Single().type == ItemID.MudBlock
                && recipe.requiredItem.Single().stack == 1, "native honey world conversion gives one stone per mud");
            check(SectLedger.ArenaRecipeGuidance(incense, actor).Contains(source)
                && !source.Contains("Mods.XianXia."), "native honey world explains the missing stone source");
            actor.inventory[0] = new Item(ItemID.MudBlock);
            check(!Available(), "native honey world conversion requires a Work Bench");
            WorldGen.PlaceObject(x, y, TileID.WorkBenches);
            actor.AdjTiles();
            check(Available(), "native honey world conversion is listed with mud and a Work Bench");
            Main.mouseItem = new Item();
            Main.CraftItem(recipe);
            check(actor.inventory[0].IsAir && Main.mouseItem.type == ItemID.StoneBlock && Main.mouseItem.stack == 1,
                "native honey world crafting spends one mud and yields one stone");
            check(!Available(), "native honey world conversion requires mud");
            actor.inventory[0] = new Item(ItemID.MudBlock);
            Main.notTheBeesWorld = false;
            check(!Available() && !SectLedger.ArenaRecipeGuidance(incense, actor).Contains(source),
                "native ordinary world omits the honey conversion and guidance");
        }
        finally
        {
            Main.notTheBeesWorld = original;
            Main.mouseItem = new Item();
            actor.inventory[0] = new Item();
            Main.tile[x, y].ClearEverything();
            Main.tile[x + 1, y].ClearEverything();
            actor.AdjTiles();
        }
    }

    private static Recipe FindHoneyWorldStoneRecipe() => Main.recipe.Take(Recipe.numRecipes).Single(entry =>
        entry.createItem.type == ItemID.StoneBlock && entry.Conditions.Contains(HoneyWorldConstructionRecipes.HoneyWorld));

    private static void AuditConvertMudForSpiritVein(Action<bool, string> check, Player actor, int required)
    {
        var recipe = FindHoneyWorldStoneRecipe();
        const int mudSlot = 3;
        actor.inventory[mudSlot] = new Item(ItemID.MudBlock, required);
        for (int craft = 0; craft < required; craft++)
        {
            Recipe.FindRecipes();
            check(Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0,
                $"native honey conversion is available for spirit vein stone {craft + 1}/{required}");
            Main.CraftItem(recipe);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 0);
        }
        check(actor.inventory[mudSlot].IsAir && actor.inventory[0].type == ItemID.StoneBlock
            && actor.inventory[0].stack == required && Main.mouseItem.IsAir,
            "native honey conversion consumes the mud and supplies all stone for the placed spirit vein");
    }

    private static void AuditCraftedArenaPlacement(Action<bool, string> check, Player actor, ModBiome biome,
        int summon, int block, int threshold, int x, int y)
    {
        const int width = 40;
        int rows = (threshold + width - 1) / width;
        var tiles = new AuditTileSnapshot[width, rows + 1];
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy <= rows; dy++)
                tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx, y - dy + 1]);
        int mode = Main.netMode;
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        var loader = LoaderManager.Get<BiomeLoader>();
        int Count() => actor.inventory.Take(58).Where(item => item.type == block).Sum(item => item.stack);
        int inventoryBefore = Count();
        try
        {
            Main.netMode = NetmodeID.Server;
            for (int dx = 0; dx < width; dx++)
            {
                for (int dy = 0; dy <= rows; dy++) Main.tile[x + dx, y - dy + 1].ClearEverything();
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            for (int offset = 0; offset < threshold; offset++)
            {
                // Use the early crafted batches first, then place the remaining blocks from the final batch.
                int sourceSlot = actor.inventory[2].type == block && !actor.inventory[2].IsAir ? 2 : 0;
                Item source = actor.inventory[sourceSlot];
                int column = x + offset % width, row = y - offset / width;
                if (source.type != block || source.IsAir)
                    throw new InvalidOperationException($"Could not build {biome.Name} from inventory at block {offset + 1}.");
                int tileType = source.createTile, before = Count();
                UseCraftedArenaPlaceable(actor, sourceSlot, column, row);
                check(Main.tile[column, row].HasTile && Main.tile[column, row].TileType == tileType && Count() == before - 1,
                    $"native item use places and consumes {biome.Name} block {offset + 1}");
                if (offset < threshold - 2) continue;
                scan.ResetScan();
                loader.UpdateBiomes(actor);
                bool active = offset == threshold - 1;
                string guidance = SectLedger.ArenaRecipeGuidance(summon, actor);
                check(actor.InModBiome(biome) == active && Count() == inventoryBefore - (offset + 1)
                    && (guidance.Length == 0) == active,
                    $"native {biome.Name} crafted placement updates the biome and ledger at {offset + 1} blocks");
                if (summon == ModContent.ItemType<SpiritVeinIncense>())
                {
                    var slime = ModContent.GetInstance<WanderingSpiritSlime>();
                    check((slime.SpawnChance(new NPCSpawnInfo { Player = actor }) > 0f) == active,
                        $"native artificial spirit vein admits its gel source only at activation: {offset + 1} blocks");
                }
                if (!active)
                {
                    var ledger = ModContent.GetInstance<SectLedger>();
                    string name = Lang.GetItemNameValue(block);
                    string progress = ledger.GetLocalization("Guidance.ArtificialArenaNearby").Format(threshold - 1, threshold, 1, name);
                    string finish = ledger.GetLocalization("Guidance.ArtificialArenaFinish").Format(name, 1);
                    check(guidance == "\n" + progress + "\n" + finish,
                        $"native {biome.Name} ledger counts placed tiles and only asks to place the final carried block");
                    var visitor = new Player { active = true, Center = actor.Center };
                    int output = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled && recipe.createItem.type == block).createItem.stack;
                    string craft = ledger.GetLocalization("Guidance.ArtificialArenaNearbyCraft").Format(0, 1, output);
                    string visitorGuide = SectLedger.ArenaRecipeGuidance(summon, visitor);
                    check(visitorGuide.Contains(progress) && visitorGuide.Contains(craft) && !visitorGuide.Contains(finish),
                        $"native {biome.Name} visitor without carried blocks only needs one batch for the nearly complete site");
                }
                else AuditCraftedArenaSummon(check, actor, summon, x + width / 2 + 3, y - 13);
            }
        }
        finally
        {
            for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy <= rows; dy++)
                    tiles[dx, dy].Restore(Main.tile[x + dx, y - dy + 1]);
            scan.ResetScan();
            loader.UpdateBiomes(actor);
            Main.netMode = mode;
        }
    }

    private static void AuditCraftedArenaSummon(Action<bool, string> check, Player actor, int summonType, int x, int y)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var progression = new TagCompound();
        world.SaveWorldData(progression);
        var state = actor.GetModPlayer<XianXiaPlayer>();
        var previousStage = state.cultivationStage;
        int mode = Main.netMode;
        bool day = Main.dayTime;
        var previousLootWorld = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld);
        var combatText = Main.combatText;
        int previousSplit = Main.stackSplit;
        var priorInput = (actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem);
        var existing = Main.npc.Where(npc => npc.active).ToHashSet();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        var kills = (int[])NPC.killCount.Clone();
        var summon = (CultivationBossSummonItem)ItemLoader.GetItem(summonType);
        var (bossId, reward, min, max) = summon switch
        {
            SpiritVeinIncense => ("spirit_vein_wyrm", ModContent.ItemType<LowGradeSpiritCore>(), 1, 1),
            SummonGardenBrokenKey => ("garden_warden", ModContent.ItemType<GreenwoodRoot>(), 24, 44),
            SummonOldFurnaceEmber => ("black_furnace_iron_golem", ModContent.ItemType<FurnaceSlagIron>(), 16, 28),
            SummonThunderCallingJade => ("tribulation_cloud_avatar", ModContent.ItemType<FoundationSeal>(), 1, 1),
            SummonStarAbyssMembrane => ("abyssal_star_womb", ModContent.ItemType<StarEclipseCrystal>(), 24, 44),
            SummonSectTrialToken => ("formless_sword_soul", ModContent.ItemType<SectTrialToken>(), 16, 28),
            SummonHeavenTabletRubbing => ("heaven_tablet_guardian", ModContent.ItemType<HeavenTabletSeal>(), 1, 1),
            SummonMoonboneRitualTalisman => ("moonbone_immortal", ModContent.ItemType<StarCalamityCore>(), 1, 1),
            _ => throw new InvalidOperationException("Missing boss loot case for " + summon.Name)
        };
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == summonType);
        var stationTiles = new AuditTileSnapshot[5, 3];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.getGoodWorld = false;
            Main.zenithWorld = false;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    stationTiles[dx + 2, dy + 1] = AuditTileSnapshot.Capture(tile);
                    tile.ClearEverything();
                }
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            WorldGen.PlaceObject(x, y, recipe.requiredTile.Single());
            actor.AdjTiles();
            Item[] startingInventory = actor.inventory.Select(item => item.Clone()).ToArray();
            foreach (int gameMode in new[] { GameModeID.Normal, GameModeID.Expert, GameModeID.Master })
            {
                Main.GameMode = gameMode;
                Main.stackSplit = 0;
                actor.itemAnimation = actor.itemTime = 0;
                actor.controlUseItem = false;
                for (int index = 0; index < startingInventory.Length; index++)
                    actor.inventory[index] = startingInventory[index].Clone();
                bool firstIncense = summon is SpiritVeinIncense;
                if (firstIncense)
                {
                    DownedBossSystem.DownedBosses.Clear();
                    state.cultivationStage = CultivationStage.None;
                }
                int slot = 10;
                foreach (Item ingredient in recipe.requiredItem)
                {
                    if (firstIncense && ingredient.type == ModContent.ItemType<SpiritGel>())
                        AuditCollectIncenseGel(check, actor, ingredient.stack, existingItems);
                    else
                        actor.inventory[slot++] = ingredient.Clone();
                }
                int gel = ModContent.ItemType<SpiritGel>();
                int CountGel() => actor.inventory.Take(58).Where(item => item.type == gel).Sum(item => item.stack);
                int gelBefore = firstIncense ? CountGel() : 0;
                int craftedSlot = CraftProgressionAuditItem(check, actor, summonType);
                if (firstIncense)
                    check(gelBefore - CountGel() == recipe.requiredItem.Single(item => item.type == gel).stack,
                        "native first incense consumes the registered quantity of collected gel");
                else
                {
                    DownedBossSystem.DownedBosses.UnionWith(new[] { "spirit_vein_wyrm", "garden_warden", "black_furnace_iron_golem",
                        "thunder_marsh_jiao", "formless_sword_soul", "broken_heaven_inspector" });
                    DownedBossSystem.DownedBosses.Remove(bossId);
                    state.cultivationStage = CultivationStage.Tribulation;
                }
                Main.dayTime = false;
                var crafted = (CultivationBossSummonItem)actor.inventory[craftedSlot].ModItem;
                var eligibility = BossSummonTransactions.PreviewEligibilityFailure(actor, crafted);
                check(eligibility == null, $"native {summon.Name} is eligible after crafting and activating the artificial site: {eligibility}");
                actor.selectedItem = craftedSlot;
                actor.itemAnimation = actor.itemTime = 0;
                actor.controlUseItem = actor.releaseUseItem = true;
                actor.ItemCheck();
                var spawned = Main.npc.Where(npc => npc.active && npc.type == summon.BossType && !existing.Contains(npc)).ToArray();
                check(actor.inventory[craftedSlot].IsAir && spawned.Length == 1,
                    $"native {summon.Name} craft is consumed and spawns its actual boss at the completed site");
                NPC boss = spawned.Single();
                boss.life = 1;
                if (gameMode == GameModeID.Normal)
                    Main.netMode = NetmodeID.Server;
                actor.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
                check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                    $"native defeat of {bossId} at the completed artificial site updates world progression in mode {gameMode}");
                Main.netMode = NetmodeID.SinglePlayer;
                if (gameMode != GameModeID.Normal)
                {
                    var mod = summon.Mod;
                    string bossName = NPCLoader.GetNPC(summon.BossType).Name;
                    int bagType = mod.Find<ModItem>(bossName + "Bag").Type;
                    int monumentType = mod.Find<ModItem>(bossName + "Monument").Type;
                    var victoryDrops = Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
                    check(victoryDrops.All(item => item.type != reward),
                        $"native {bossId} does not duplicate progression materials as shared loot in mode {gameMode}");
                    check(victoryDrops.Where(item => item.type == monumentType).Sum(item => item.stack)
                        == (gameMode == GameModeID.Master ? 1 : 0),
                        $"native {bossId} drops one monument only in Master");
                    Item[] bags = victoryDrops.Where(item => item.type == bagType).ToArray();
                    check(bags.Length == 1 && bags[0].stack == 1,
                        $"native {bossId} defeat awards exactly one matching bag in mode {gameMode}");
                    Item bag = bags.Single();
                    Item remainder = actor.GetItem(actor.whoAmI, bag.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                    int bagSlot = Array.FindIndex(actor.inventory, item => item.type == bagType && item.stack == 1);
                    check(remainder.IsAir && bagSlot >= 0,
                        $"native {bossId} bag from the completed site enters inventory in mode {gameMode}");
                    foreach (Item item in victoryDrops)
                        item.TurnToAir();
                    actor.OpenBossBag(actor.inventory[bagSlot].type);
                    actor.inventory[bagSlot].TurnToAir();
                    check(!Main.item.Any(item => item.active && !existingItems.Contains(item) && ItemID.Sets.BossBag[item.type]),
                        $"native {bossId} bag does not yield another boss bag in mode {gameMode}");
                }
                Item[] drops = Main.item.Where(item => item.active && item.type == reward && !existingItems.Contains(item)).ToArray();
                int total = drops.Sum(item => item.stack);
                check(total >= min && total <= max, $"native {bossId} yields the expected progression reward in mode {gameMode}");
                Main.netMode = NetmodeID.SinglePlayer;
                int before = actor.inventory.Where(item => item.type == reward).Sum(item => item.stack);
                foreach (Item drop in drops)
                    check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        $"native {bossId} progression reward can be picked up at the completed site");
                check(actor.inventory.Where(item => item.type == reward).Sum(item => item.stack) == before + total,
                    $"native {bossId} progression rewards reach the builder's inventory intact");
                AuditCraftedArenaRewardRecipe(check, actor, reward, gameMode, x, y);
                foreach (Item item in Main.item)
                    if (item.active && !existingItems.Contains(item)) item.TurnToAir();
            }
        }
        finally
        {
            for (int dx = -2; dx <= 2; dx++)
            for (int dy = -1; dy <= 1; dy++)
                stationTiles[dx + 2, dy + 1].Restore(Main.tile[x + dx, y + dy]);
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.type == summon.BossType && !existing.Contains(npc)) npc.active = false;
            foreach (Item item in Main.item)
                if (item.active && !existingItems.Contains(item)) item.TurnToAir();
            kills.CopyTo(NPC.killCount, 0);
            world.LoadWorldData(progression);
            state.cultivationStage = previousStage;
            Main.netMode = mode;
            (Main.GameMode, Main.getGoodWorld, Main.zenithWorld) = previousLootWorld;
            Main.combatText = combatText;
            Main.dayTime = day;
            Main.stackSplit = previousSplit;
            actor.AdjTiles();
            (actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem) = priorInput;
        }
        check((Main.GameMode, Main.getGoodWorld, Main.zenithWorld) == previousLootWorld,
            "native constructed arena loot fixture restores the loaded world's difficulty and seed flags");
    }

    private static void AuditCollectIncenseGel(Action<bool, string> check, Player actor, int required, HashSet<Item> existingItems)
        => AuditCollectSlimeGel(check, actor, required, existingItems, ModContent.NPCType<WanderingSpiritSlime>(), ModContent.ItemType<SpiritGel>());

    private static void AuditCollectSlimeGel(Action<bool, string> check, Player actor, int required, HashSet<Item> existingItems,
        int slimeType, int gel)
    {
        int gathered = 0;
        for (int attempt = 0; attempt < required && gathered < required; attempt++)
        {
            int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("CraftedVeinIncenseAudit"),
                (int)actor.Center.X, (int)actor.Center.Y, slimeType);
            check(index < Main.maxNPCs, "native ingredient audit allocates a gel-dropping slime");
            NPC slime = Main.npc[index];
            actor.ApplyDamageToNPC(slime, slime.lifeMax * 10, 0f, 1, false, DamageClass.Generic);
            Item[] drops = Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
            Item[] gels = drops.Where(item => item.type == gel).ToArray();
            check(!slime.active && gels.Length == 1 && gels[0].stack is >= 1 and <= 3,
                "native slime defeat drops one expected gel stack");
            Item drop = gels.Single();
            gathered += drop.stack;
            check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native slime gel enters the crafter's inventory");
            foreach (Item item in drops)
                item.TurnToAir();
        }
        check(gathered >= required, "native crafter obtains all required gel from actual slime drops");
    }

    private static void AuditCraftedArenaRewardRecipe(Action<bool, string> check, Player actor, int reward, int gameMode, int x, int y)
    {
        int output = ItemLoader.GetItem(reward) switch
        {
            LowGradeSpiritCore => ModContent.ItemType<FoundationPill>(),
            GreenwoodRoot => ModContent.ItemType<AlchemyCauldron>(),
            FurnaceSlagIron => ModContent.ItemType<BlackFurnaceWarhammer>(),
            FoundationSeal => ModContent.ItemType<ArtifactQuenchingCrystal>(),
            StarEclipseCrystal => ModContent.ItemType<StarAbyssEye>(),
            SectTrialToken => ModContent.ItemType<NascentSoulJadeBox>(),
            HeavenTabletSeal => ModContent.ItemType<HeavenLawArbalest>(),
            StarCalamityCore => ModContent.ItemType<StarCalamityMechanismCase>(),
            _ => throw new InvalidOperationException($"Missing progression recipe for reward {reward}.")
        };
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled
            && entry.createItem.type == output && entry.requiredItem.Any(item => item.type == reward));
        int station = recipe.requiredTile.Single();
        int stationItem = station == TileID.WorkBenches ? ItemID.WorkBench
            : ModContent.GetModTile(station) switch
            {
                AlchemyCauldronTile => ModContent.ItemType<AlchemyCauldron>(),
                ArtifactForgeTile => ModContent.ItemType<ArtifactForge>(),
                StarPatternCauldronTile => ModContent.ItemType<StarPatternCauldron>(),
                SectTrialAltarTile => ModContent.ItemType<SectTrialAltar>(),
                HeavenFireFurnaceTile => ModContent.ItemType<HeavenFireFurnace>(),
                DaoSeveringAltarTile => ModContent.ItemType<DaoSeveringAltar>(),
                _ => throw new InvalidOperationException($"Missing placeable item for station {station}.")
            };
        int cost = recipe.requiredItem.Single(item => item.type == reward).stack;
        TileObjectData data = TileObjectData.GetTileData(station, 0);
        int left = x - data.Origin.X;
        int top = y - data.Origin.Y;
        var tiles = new AuditTileSnapshot[data.Width + 4, data.Height + 4];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[left + dx - 2, top + dy - 2]);
        var vanillaProgress = (NPC.downedGolemBoss, NPC.downedMoonlord);
        bool Available()
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
        }
        void PlaceStation()
        {
            int slot = Array.FindIndex(actor.inventory, item => item.type == stationItem && item.stack == 1);
            check(slot >= 0, $"native station item for {recipe.createItem.Name} is carried before placement");
            UseCraftedArenaPlaceable(actor, slot, x, y);
            actor.AdjTiles();
            bool Complete()
            {
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                {
                    Tile tile = Main.tile[left + dx, top + dy];
                    if (!tile.HasTile || tile.TileType != station)
                        return false;
                }
                return true;
            }
            check(Complete() && actor.adjTile[station] && actor.inventory[slot].IsAir,
                $"native station {station} for {recipe.createItem.Name} places every tile and consumes one item in mode {gameMode}");
        }

        try
        {
            NPC.downedGolemBoss = NPC.downedMoonlord = true;
            actor.inventory[30] = CraftArenaStationItem(check, actor, stationItem);
            int ingredientSlot = 20;
            foreach (Item ingredient in recipe.requiredItem.Where(item => item.type != reward))
                actor.inventory[ingredientSlot++] = ingredient.Clone();
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx - 2, top + dy - 2].ClearEverything();
            for (int dx = 0; dx < data.Width; dx++)
            {
                Tile ground = Main.tile[left + dx, top + data.Height];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            actor.AdjTiles();
            check(!Available(), $"native {recipe.createItem.Name} needs its station in mode {gameMode}");
            PlaceStation();
            check(Available(), $"native placed station exposes {recipe.createItem.Name} in mode {gameMode}");
            AuditPlacedItemRecovery(check, actor, x, y, stationItem);
            actor.AdjTiles();
            check(!actor.adjTile[station] && !Available(),
                $"native station demolition removes {recipe.createItem.Name} from nearby recipes in mode {gameMode}");
            PlaceStation();
            var earned = actor.inventory.Select((item, slot) => (item, slot)).Where(entry => entry.item.type == reward).ToArray();
            foreach (var entry in earned)
                actor.inventory[entry.slot] = new Item();
            check(!Available(), $"native {recipe.createItem.Name} needs the actual boss reward in mode {gameMode}");
            foreach (var entry in earned)
                actor.inventory[entry.slot] = entry.item;
            int count = earned.Sum(entry => entry.item.stack);
            check(count >= cost && Available(), $"native {recipe.createItem.Name} unlocks with the earned boss reward in mode {gameMode}");
            Main.CraftItem(recipe);
            check(Main.mouseItem.type == output && Main.mouseItem.stack == recipe.createItem.stack
                && actor.inventory.Where(item => item.type == reward).Sum(item => item.stack) == count - cost,
                $"native {recipe.createItem.Name} produces its registered stack and consumes the earned reward in mode {gameMode}");
            Main.mouseItem = new Item();
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy].Restore(Main.tile[left + dx - 2, top + dy - 2]);
            actor.AdjTiles();
            (NPC.downedGolemBoss, NPC.downedMoonlord) = vanillaProgress;
        }
    }

    private static Item CraftArenaStationItem(Action<bool, string> check, Player actor, int itemType)
    {
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).First(entry => !entry.Disabled && entry.createItem.type == itemType);
        Item[] inventory = (Item[])actor.inventory.Clone();
        bool[] adjacency = (bool[])actor.adjTile.Clone();
        try
        {
            for (int slot = 0; slot < inventory.Length; slot++)
                actor.inventory[slot] = new Item();
            int ingredientSlot = 10;
            foreach (Item ingredient in recipe.requiredItem)
                actor.inventory[ingredientSlot++] = ingredient.Clone();
            foreach (int station in recipe.requiredTile)
                actor.adjTile[station] = true;
            Recipe.FindRecipes();
            check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
                $"native station recipe for {recipe.createItem.Name} accepts the registered ingredients");
            Main.CraftItem(recipe);
            Item crafted = Main.mouseItem;
            check(crafted.type == itemType && crafted.stack == 1,
                $"native station recipe produces one {recipe.createItem.Name}");
            Main.mouseItem = new Item();
            return crafted;
        }
        finally
        {
            inventory.CopyTo(actor.inventory, 0);
            adjacency.CopyTo(actor.adjTile, 0);
        }
    }

    private static void UseCraftedArenaPlaceable(Player actor, int slot, int x, int y)
    {
        var context = (Main.netMode, Main.myPlayer, Main.gameMenu, Main.playerInventory, Main.screenPosition, Main.mouseX, Main.mouseY);
        var target = (Player.tileTargetX, Player.tileTargetY);
        var actorInput = (actor.Center, actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.gameMenu = Main.playerInventory = false;
            Vector2 mouse = new(x * 16 + 8, y * 16 + 8);
            actor.Center = mouse - new Vector2(0, 40);
            Main.screenPosition = actor.Center - new Vector2(400, 300);
            Main.mouseX = (int)(mouse.X - Main.screenPosition.X);
            Main.mouseY = (int)(mouse.Y - Main.screenPosition.Y);
            (Player.tileTargetX, Player.tileTargetY) = (x, y);
            actor.selectedItem = slot;
            actor.itemAnimation = actor.itemTime = 0;
            actor.controlUseItem = actor.releaseUseItem = true;
            actor.ItemCheck();
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.gameMenu, Main.playerInventory, Main.screenPosition, Main.mouseX, Main.mouseY) = context;
            (Player.tileTargetX, Player.tileTargetY) = target;
            (actor.Center, actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem) = actorInput;
        }
    }
}
