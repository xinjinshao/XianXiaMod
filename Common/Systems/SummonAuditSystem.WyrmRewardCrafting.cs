using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.NPCs.Town;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditWyrmRewardCrafting(Action<bool, string> check, Player actor, Item[] rewards)
    {
        int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        int core = ModContent.ItemType<LowGradeSpiritCore>(), scale = ModContent.ItemType<SpiritVeinScale>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        int root = ModContent.ItemType<GreenwoodRoot>(), slag = ModContent.ItemType<FurnaceSlagIron>();
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int EmptySlot() => Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
        Recipe AvailableRecipe(int product, int material)
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(recipe => recipe.createItem.type == product
                    && recipe.requiredItem.Any(item => item.type == material));
        }
        Item CollectOutput()
        {
            int slot = EmptySlot();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, slot);
            return actor.inventory[slot];
        }
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            foreach (Item reward in rewards.Where(item => item.type == core || item.type == scale || item.type == stone
                || item.type == gel || CoinValue(item) > 0))
            {
                Item remainder = actor.GetItem(actor.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(remainder.IsAir, "native inventory accepts the actual wyrm recipe material");
                reward.TurnToAir();
            }
            actor.inventory[EmptySlot()] = new Item(ItemID.Wood, 24);
            int scalesBefore = Count(scale), gelBefore = Count(gel), stonesBefore = Count(stone);
            int robe = ModContent.ItemType<SpiritweaveRobe>();
            var robeRecipe = AvailableRecipe(robe, scale);
            check(robeRecipe != null, "native workbench lists the alternate robe with actual wyrm scales");
            Main.CraftItem(robeRecipe!);
            Item craftedRobe = CollectOutput();
            check(craftedRobe.type == robe && craftedRobe.stack == 1 && craftedRobe.defense == 2 && Main.mouseItem.IsAir
                && Count(scale) == scalesBefore - SpiritweaveRobe.ScaleCost && Count(gel) == gelBefore - SpiritweaveRobe.ScaleRecipeGelCost
                && Count(ItemID.Wood) == 0 && Count(stone) == stonesBefore,
                "native robe crafting consumes exact alternate ingredients and puts one functional robe in inventory");

            int condensation = ModContent.ItemType<QiCondensingPill>();
            BuyCondensationRoots(check, actor);
            int condensationStones = Count(stone);
            Recipe condensationRecipe = Main.recipe.Take(Recipe.numRecipes)
                .Single(entry => !entry.Disabled && entry.createItem.type == condensation);
            CraftPillAtPlacedStation(check, actor, condensationRecipe, ModContent.ItemType<EarthClayFurnace>());
            Item earnedCondensation = CollectOutput();
            int condensationSlot = Array.IndexOf(actor.inventory, earnedCondensation);
            check(earnedCondensation.type == condensation && earnedCondensation.stack == 1
                && earnedCondensation.GetGlobalItem<PillQualitySystem>().Crafted && Count(root) == 0
                && Count(stone) == condensationStones - QiCondensingPill.SpiritStoneCost,
                "native condensation recipe spends exactly the registered roots and stones and yields a graded pill");
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var cultivation = actor.GetModPlayer<XianXiaPlayer>();
            actor.selectedItem = condensationSlot;
            cultivation.ProgressionItemCooldown = 0;
            check(cultivation.cultivationStage == CultivationStage.QiAwakening,
                "native character still holds the realm reached with the artificial vein talisman");
            CultivationItemTransactions.HandleRequest(actor, condensationSlot, condensation);
            check(actor.inventory[condensationSlot].IsAir && cultivation.cultivationStage == CultivationStage.QiCondensation
                && cultivation.tribulationTimer == 0 && Count(core) == 1,
                "native server consumes the earned pill to reach condensation while retaining the wyrm core");

            NPC avatar = SummonFoundationPrerequisite(check, actor);
            GatherFoundationSlag(check, actor);
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            int pill = ModContent.ItemType<FoundationPill>();
            int rootsBefore = Count(root), foundationStones = Count(stone), slagBefore = Count(slag);
            check(rootsBefore is >= 24 and <= 44, "native foundation crafter carries roots earned from the garden warden");
            Recipe foundationRecipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled
                && entry.createItem.type == pill && entry.requiredItem.Any(item => item.type == core));
            CraftPillAtPlacedStation(check, actor, foundationRecipe, ModContent.ItemType<AlchemyCauldron>());
            Item craftedPill = CollectOutput();
            var quality = craftedPill.GetGlobalItem<PillQualitySystem>();
            Item restoredPill = ItemIO.Load(ItemIO.Save(craftedPill));
            var restoredQuality = restoredPill.GetGlobalItem<PillQualitySystem>();
            check(craftedPill.type == pill && craftedPill.stack == 1 && Main.mouseItem.IsAir
                && quality.Crafted && restoredQuality.Crafted && restoredQuality.Quality == quality.Quality
                && Count(core) == 0 && Count(root) == rootsBefore - FoundationPill.GreenwoodRootCost
                && Count(slag) == slagBefore - FoundationPill.FurnaceSlagCost
                && Count(stone) == foundationStones - FoundationPill.CoreRecipeStoneCost,
                "native core recipe spends the exact earned roots and preserves crafted pill quality across serialization");
            AuditCraftedFoundationUse(check, actor, Array.IndexOf(actor.inventory, craftedPill), restoredPill, avatar);
        }
        finally
        {
            Main.netMode = oldMode;
            Main.myPlayer = oldLocal;
        }
    }

    private static void GatherFoundationSlag(Action<bool, string> check, Player actor)
    {
        const int width = 12;
        int x = Main.maxTilesX / 2 + 300, y = 75;
        int brick = ModContent.TileType<FurnaceConstructedTile>();
        int slag = ModContent.ItemType<FurnaceSlagIron>();
        var enemy = ModContent.GetInstance<FurnaceAshGolem>();
        var tiles = new AuditTileSnapshot[SunkenFurnaceVeinBiome.RequiredTiles];
        for (int i = 0; i < tiles.Length; i++)
            tiles[i] = AuditTileSnapshot.Capture(Main.tile[x + i % width, y + i / width]);
        Vector2 center = actor.Center;
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        var biomes = LoaderManager.Get<BiomeLoader>();
        try
        {
            actor.Center = new Vector2((x + width / 2) * 16, (y - 3) * 16);
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = Main.tile[x + i % width, y + i / width];
                tile.ClearEverything();
                tile.TileType = (ushort)brick;
                tile.HasTile = true;
            }
            scan.ResetScan();
            biomes.UpdateBiomes(actor);
            check(actor.InModBiome<SunkenFurnaceVeinBiome>() && enemy.SpawnChance(new NPCSpawnInfo { Player = actor }) > 0f
                && actor.inventory.All(item => item.type != slag || item.IsAir),
                "native artificial furnace permits the slag-dropping enemy before the starter owns slag");
            int collected = 0;
            for (int attempt = 0; attempt < 40 && collected < FoundationPill.FurnaceSlagCost; attempt++)
            {
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("FoundationSlagAudit"),
                    (int)actor.Center.X, (int)actor.Center.Y, enemy.Type);
                check(slot < Main.maxNPCs, "native furnace ash golem has a free NPC slot");
                NPC golem = Main.npc[slot];
                golem.life = 1;
                actor.ApplyDamageToNPC(golem, 100, 0f, 1, false, DamageClass.Generic);
                check(!golem.active, "native finishing hit resolves the furnace ash golem loot");
                foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item)))
                {
                    if (drop.type == slag)
                    {
                        collected += drop.stack;
                        check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native inventory accepts furnace ash golem slag");
                    }
                    drop.TurnToAir();
                }
            }
            check(collected >= FoundationPill.FurnaceSlagCost
                && actor.inventory.Where(item => item.type == slag).Sum(item => item.stack) == collected,
                "native furnace ash golem drops supply the exact slag carried into crafting");
        }
        finally
        {
            for (int i = 0; i < tiles.Length; i++)
                tiles[i].Restore(Main.tile[x + i % width, y + i / width]);
            actor.Center = center;
            scan.ResetScan();
            biomes.UpdateBiomes(actor);
        }
    }

    private static long CoinValue(Item item) => item.type switch
    {
        ItemID.CopperCoin => item.stack,
        ItemID.SilverCoin => 100L * item.stack,
        ItemID.GoldCoin => 10000L * item.stack,
        ItemID.PlatinumCoin => 1000000L * item.stack,
        _ => 0
    };

    private static void BuyCondensationRoots(Action<bool, string> check, Player actor)
    {
        int slot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        check(slot >= 0, "native apprentice shop fixture has a free NPC slot");
        NPC oldNpc = Main.npc[slot];
        int oldTalk = actor.talkNPC, oldShop = Main.npcShop, oldPreviousShop = Main.oldNPCShop, oldSplit = Main.stackSplit;
        var oldSettings = actor.currentShoppingSettings;
        var shops = Main.instance.shop;
        var sellback = Main.shopSellbackHelper;
        Item mouse = Main.mouseItem;
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease;
        try
        {
            int apprenticeType = ModContent.NPCType<HerbSectApprentice>();
            var apprentice = new NPC();
            apprentice.SetDefaults(apprenticeType);
            apprentice.whoAmI = slot;
            apprentice.active = true;
            apprentice.Center = actor.Center;
            Main.npc[slot] = apprentice;
            check(apprentice.ModNPC.CanTownNPCSpawn(0),
                "native apprentice can appear after the same starter character awakens without already owning roots");
            actor.SetTalkNPC(slot, false);
            actor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1 };
            Main.instance.shop = new Chest[100];
            Main.shopSellbackHelper = new ItemShopSellbackHelper();
            Main.SetNPCShopIndex(1);
            string shopName = null;
            apprentice.ModNPC.OnChatButtonClicked(true, ref shopName);
            NPCShop shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                .Single(entry => entry.NpcType == apprenticeType && entry.Name == shopName);
            var rows = new List<Item>();
            shop.FillShop(rows, apprentice);
            var chest = new Chest();
            rows.CopyTo(chest.item, 0);
            NPCLoader.ModifyActiveShop(apprentice, shopName, chest.item);
            Main.instance.shop[1] = chest;
            int root = ModContent.ItemType<GreenwoodRoot>();
            int shopSlot = Array.FindIndex(chest.item, item => item?.type == root);
            check(shopSlot >= 0, "native apprentice offers greenwood roots to the awakened starter");
            actor.GetItemExpectedPrice(chest.item[shopSlot], out _, out long cost);
            long before = actor.inventory.Sum(CoinValue);
            check(cost > 0 && before >= cost * QiCondensingPill.GreenwoodRootCost,
                "native coins earned from the first boss cover all of the condensation roots");
            for (int i = 0; i < QiCondensingPill.GreenwoodRootCost; i++)
            {
                Main.mouseItem = new Item();
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Main.stackSplit = 0;
                ItemSlot.LeftClick(chest.item, ItemSlot.Context.ShopItem, shopSlot);
                check(Main.mouseItem.type == root && Main.mouseItem.stack == 1
                    && actor.GetItem(actor.whoAmI, Main.mouseItem, GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native shop purchase delivers one root into the starter inventory");
            }
            check(actor.inventory.Sum(CoinValue) == before - cost * QiCondensingPill.GreenwoodRootCost
                && actor.inventory.Where(item => item.type == root).Sum(item => item.stack) == QiCondensingPill.GreenwoodRootCost,
                "native root purchases debit exact coins and provide the complete condensation ingredient stack");
        }
        finally
        {
            actor.SetTalkNPC(oldTalk, false);
            actor.currentShoppingSettings = oldSettings;
            Main.npc[slot] = oldNpc;
            Main.instance.shop = shops;
            Main.shopSellbackHelper = sellback;
            Main.SetNPCShopIndex(oldShop);
            Main.oldNPCShop = oldPreviousShop;
            Main.stackSplit = oldSplit;
            Main.mouseItem = mouse;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
        }
    }

    private static void CraftPillAtPlacedStation(Action<bool, string> check, Player actor, Recipe recipe, int stationItem)
    {
        int station = recipe.requiredTile.Single();
        string name = Lang.GetItemNameValue(stationItem);
        TileObjectData data = TileObjectData.GetTileData(station, 0);
        int x = Main.maxTilesX / 2, y = 55;
        int left = x - data.Origin.X, top = y - data.Origin.Y;
        var tiles = new AuditTileSnapshot[data.Width + 4, data.Height + 4];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[left + dx - 2, top + dy - 2]);
        Vector2 originalCenter = actor.Center;
        var originalAdjacency = (bool[])actor.adjTile.Clone();

        bool Available()
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
        }

        void Place()
        {
            int slot = Array.FindIndex(actor.inventory, item => item.type == stationItem && item.stack == 1);
            check(slot >= 0, $"native starter carries {name} before placement");
            WorldGen.PlaceObject(x, y, actor.inventory[slot].createTile);
            actor.AdjTiles();
            check(actor.adjTile[station]
                && Enumerable.Range(0, data.Width).All(dx => Enumerable.Range(0, data.Height).All(dy =>
                    Main.tile[left + dx, top + dy].HasTile && Main.tile[left + dx, top + dy].TileType == station)),
                $"native {name} placement creates the complete footprint and enables adjacency");
            actor.inventory[slot].TurnToAir();
        }

        try
        {
            int slot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
            actor.inventory[slot] = CraftArenaStationItem(check, actor, stationItem);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx - 2, top + dy - 2].ClearEverything();
            for (int dx = 0; dx < data.Width; dx++)
            {
                Tile support = Main.tile[left + dx, top + data.Height];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            actor.Center = new Vector2(x * 16 + 8, y * 16 - 32);
            actor.AdjTiles();
            check(!Available(), $"native earned ingredients cannot craft {recipe.createItem.Name} before placing {name}");
            Place();
            Main.mouseItem = new Item(ItemID.DirtBlock);
            check(!Available(), $"native {recipe.createItem.Name} rejects a nonempty crafting cursor at the placed station");
            Main.mouseItem = new Item();
            check(Available(), $"native placed {name} enables crafting {recipe.createItem.Name} with earned materials");
            AuditPlacedItemRecovery(check, actor, x, y, stationItem);
            actor.AdjTiles();
            check(!actor.adjTile[station] && !Available(), $"native {name} removal revokes {recipe.createItem.Name} crafting");
            Place();
            check(Available(), $"native placing the recovered {name} restores {recipe.createItem.Name} crafting");
            Main.CraftItem(recipe);
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy].Restore(Main.tile[left + dx - 2, top + dy - 2]);
            actor.Center = originalCenter;
            originalAdjacency.CopyTo(actor.adjTile, 0);
        }
    }

    private static NPC SummonFoundationPrerequisite(Action<bool, string> check, Player actor)
    {
        const string garden = "garden_warden";
        const int width = 10;
        int x = Main.maxTilesX / 2, y = 75;
        int thunder = ModContent.TileType<ThunderConstructedTile>();
        int summonType = ModContent.ItemType<SummonThunderCallingJade>();
        int bossType = ModContent.NPCType<TribulationCloudAvatar>();
        check(!NPC.AnyNPCs(bossType), "native condensation character starts the cloud avatar summon without a live copy");
        int previousSelection = actor.selectedItem;
        int slot = CraftFoundationSummonJade(check, actor, summonType);
        int blockSlot = CraftFoundationThunderBlocks(check, actor);
        Vector2 previousCenter = actor.Center;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        int previousCooldown = state.BossSummonCooldown;
        int height = ThunderMarshCloudsBiome.RequiredTiles / width;
        var tiles = new AuditTileSnapshot[width + 4, height + 5];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 2, y + dy - 2]);
        bool gardenWasDefeated = DownedBossSystem.DownedBosses.Remove(garden);

        void RequestSummon()
        {
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, slot, summonType);
        }
        bool SummonRetained() => actor.inventory[slot].type == summonType && actor.inventory[slot].stack == 1
            && !NPC.AnyNPCs(bossType);
        void PlaceBlock(int index)
        {
            int column = x + index % width, row = y + height - 1 - index / width;
            WorldGen.PlaceTile(column, row, actor.inventory[blockSlot].createTile, mute: true);
            check(Main.tile[column, row].HasTile && Main.tile[column, row].TileType == thunder,
                $"native artificial thunder places crafted block {index + 1}");
            if (--actor.inventory[blockSlot].stack == 0)
                actor.inventory[blockSlot].TurnToAir();
        }

        try
        {
            actor.selectedItem = slot;
            actor.Center = new Vector2((x + width / 2) * 16, (y - 3) * 16);
            RequestSummon();
            check(SummonRetained(), "native cloud avatar request before the garden victory and arena construction preserves the jade");
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[x + dx - 2, y + dy - 2].ClearEverything();
            for (int dx = 0; dx < width; dx++)
            {
                Tile support = Main.tile[x + dx, y + height];
                support.TileType = TileID.Stone;
                support.HasTile = true;
            }
            int threshold = ThunderMarshCloudsBiome.RequiredTiles;
            for (int i = 0; i < threshold - 1; i++)
                PlaceBlock(i);
            DefeatFoundationGardenWarden(check, actor, x + 150, y);
            RequestSummon();
            check(scan.Count(thunder) == threshold - 1 && SummonRetained(),
                "native failed summon at one crafted block below the thunder threshold preserves the jade");
            PlaceBlock(threshold - 1);
            scan.ResetScan();
            check(actor.inventory[blockSlot].IsAir && scan.Count(thunder) == threshold,
                "native final crafted block reaches the artificial thunder threshold");
            RequestSummon();
            check(actor.inventory[slot].IsAir && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native server consumes one jade and summons the actual cloud avatar in artificial thunder");
            return Main.npc.Single(npc => npc.active && npc.type == bossType);
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy].Restore(Main.tile[x + dx - 2, y + dy - 2]);
            if (!gardenWasDefeated) DownedBossSystem.DownedBosses.Remove(garden);
            actor.Center = previousCenter;
            actor.selectedItem = previousSelection;
            actor.inventory[slot].TurnToAir();
            actor.inventory[blockSlot].TurnToAir();
            state.BossSummonCooldown = previousCooldown;
            scan.ResetScan();
        }
    }

    private static void DefeatFoundationGardenWarden(Action<bool, string> check, Player actor, int x, int y)
    {
        const int width = 12;
        const string garden = "garden_warden";
        int brick = ModContent.TileType<GreenwoodConstructedTile>();
        int key = ModContent.ItemType<SummonGardenBrokenKey>();
        int bossType = ModContent.NPCType<GardenWarden>();
        int slot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
        check(slot >= 0, "native old-world gardener has room for the broken key fixture");
        var priorWardens = Main.npc.Take(Main.maxNPCs).Select((npc, index) => (Npc: npc, Index: index))
            .Where(entry => entry.Npc.active && entry.Npc.type == bossType).ToArray();
        var tiles = new AuditTileSnapshot[GreenwoodHerbGardenBiome.RequiredTiles];
        for (int i = 0; i < tiles.Length; i++)
            tiles[i] = AuditTileSnapshot.Capture(Main.tile[x + i % width, y + i / width]);
        Vector2 center = actor.Center;
        int selected = actor.selectedItem;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        int cooldown = state.BossSummonCooldown;
        try
        {
            foreach (var entry in priorWardens)
                Main.npc[entry.Index] = new NPC { whoAmI = entry.Index };
            actor.Center = new Vector2((x + width / 2) * 16, (y - 3) * 16);
            actor.inventory[slot] = new Item(key);
            actor.selectedItem = slot;
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = Main.tile[x + i % width, y + i / width];
                tile.ClearEverything();
                tile.TileType = (ushort)brick;
                tile.HasTile = true;
            }
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, slot, key);
            check(actor.inventory[slot].IsAir && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native same character spends a broken key to summon exactly one garden warden in artificial greenwood");
            var beforeLoot = Main.item.Where(item => item.active).ToHashSet();
            NPC warden = Main.npc.Single(npc => npc.active && npc.type == bossType);
            AuditDefeatForProgressionLoot(check, actor, warden, beforeLoot,
                ModContent.ItemType<GardenWardenBag>(), ModContent.ItemType<GreenwoodRoot>());
            Item[] loot = Main.item.Where(item => item.active && !beforeLoot.Contains(item)).ToArray();
            check(!warden.active && DownedBossSystem.DownedBosses.Contains(garden)
                && loot.Where(item => item.type == ModContent.ItemType<GreenwoodRoot>()).Sum(item => item.stack) is >= 24 and <= 44,
                "native garden warden victory records the prerequisite and yields the expected greenwood roots");
            foreach (Item drop in loot)
            {
                if (drop.type == ModContent.ItemType<GreenwoodRoot>())
                    check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native inventory receives the garden warden roots for the later foundation recipe");
                drop.TurnToAir();
            }
        }
        finally
        {
            foreach (var entry in priorWardens)
                Main.npc[entry.Index] = entry.Npc;
            for (int i = 0; i < tiles.Length; i++)
                tiles[i].Restore(Main.tile[x + i % width, y + i / width]);
            actor.Center = center;
            actor.selectedItem = selected;
            actor.inventory[slot].TurnToAir();
            state.BossSummonCooldown = cooldown;
            scan.ResetScan();
        }
    }

    private static int CraftFoundationThunderBlocks(Action<bool, string> check, Player actor)
    {
        int type = ModContent.ItemType<ThunderBiomeBlock>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == type);
        int slot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
        check(slot >= 0, "native condensation character has room to craft a batch of thunder blocks");
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            actor.inventory[slot] = new Item(ItemID.Cloud, ThunderMarshCloudsBiome.RequiredTiles);
            int stone = ModContent.ItemType<LowGradeSpiritStone>();
            if (!actor.inventory.Any(item => item.type == stone && !item.IsAir))
                actor.inventory[Array.FindIndex(actor.inventory, 10, 40, item => item.IsAir)] = new Item(stone);
            int before = actor.inventory.Where(item => item.type == ItemID.Cloud).Sum(item => item.stack);
            int stonesBefore = actor.inventory.Where(item => item.type == stone).Sum(item => item.stack);
            Recipe.FindRecipes();
            check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
                "native workbench lists artificial thunder using clouds and a spirit stone");
            Main.CraftItem(recipe);
            int outputSlot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, outputSlot);
            check(Main.mouseItem.IsAir && actor.inventory[outputSlot].type == type
                && actor.inventory[outputSlot].stack == ThunderMarshCloudsBiome.RequiredTiles
                && actor.inventory.Where(item => item.type == ItemID.Cloud).Sum(item => item.stack)
                    == before - ThunderMarshCloudsBiome.RequiredTiles
                && actor.inventory.Where(item => item.type == stone).Sum(item => item.stack) == stonesBefore - 1,
                "native recipe transfers one full thunder biome threshold and consumes exact clouds and one spirit stone");
            return outputSlot;
        }
        finally
        {
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
        }
    }

    private static int CraftFoundationSummonJade(Action<bool, string> check, Player actor, int summonType)
    {
        int component = ModContent.ItemType<ThunderCallingJade>();
        int gel = ModContent.ItemType<SpiritGel>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        Recipe Registered(int type) => Main.recipe.Take(Recipe.numRecipes)
            .Single(recipe => !recipe.Disabled && recipe.createItem.type == type);
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Recipe componentRecipe = Registered(component);
            Recipe summonRecipe = Registered(summonType);
            check(actor.adjTile[TileID.WorkBenches] && Count(component) == 0 && Count(summonType) == 0,
                "native condensation crafter starts with workbench access and neither form of the jade");
            foreach (var (type, required) in new[] { (ItemID.Cloud, 8), (gel, 3),
                (stone, 19 + FoundationPill.CoreRecipeStoneCost + 1) })
            {
                int deficit = required - Count(type);
                if (deficit > 0)
                {
                    int empty = Array.FindIndex(actor.inventory, 10, 40, item => item.IsAir);
                    actor.inventory[empty] = new Item(type, deficit);
                }
            }
            int cloudsBefore = Count(ItemID.Cloud), gelBefore = Count(gel), stonesBefore = Count(stone);
            Recipe.FindRecipes();
            check(Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(componentRecipe.RecipeIndex)
                && !Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(summonRecipe.RecipeIndex),
                "native workbench exposes the component but requires it before crafting the summon jade");
            CraftProgressionAuditItem(check, actor, component);
            check(Count(ItemID.Cloud) == cloudsBefore - 8 && Count(gel) == gelBefore - 3 && Count(stone) == stonesBefore - 3,
                "native intermediate jade consumes eight cloud, three gel and three spirit stones");
            int slot = CraftProgressionAuditItem(check, actor, summonType);
            check(Count(component) == 0 && Count(stone) == stonesBefore - 19,
                "native summon jade consumes the actual crafted component and sixteen additional stones");
            return slot;
        }
        finally
        {
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static void AuditCraftedFoundationUse(Action<bool, string> check, Player actor, int slot, Item pill, NPC avatar)
    {
        const string requiredTrial = "tribulation_cloud_avatar";
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = Main.maxPlayers;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.spiritualEnergy = 0;
        actor.ClearBuff(BuffID.Regeneration);
        actor.selectedItem = slot;
        actor.inventory[slot] = pill;
        int type = pill.type;
        var grade = PillQualitySystem.GetQuality(pill);
        var before = state.CaptureSnapshot();

        DownedBossSystem.DownedBosses.Remove(requiredTrial);
        state.ProgressionItemCooldown = 0;
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        check(state.CaptureSnapshot() == before && actor.inventory[slot] == pill && pill.stack == 1
            && PillQualitySystem.GetQuality(pill) == grade && !actor.HasBuff(BuffID.Regeneration),
            "native authority preserves the actual crafted pill and its quality when the prerequisite trial is missing");

        var previousLoot = Main.item.Where(item => item.active).ToHashSet();
        AuditDefeatForProgressionLoot(check, actor, avatar, previousLoot,
            ModContent.ItemType<TribulationCloudAvatarBag>(), ModContent.ItemType<FoundationSeal>());
        Item[] loot = Main.item.Where(item => item.active && !previousLoot.Contains(item)).ToArray();
        check(!avatar.active && DownedBossSystem.DownedBosses.Contains(requiredTrial)
            && loot.Where(item => item.type == ModContent.ItemType<FoundationSeal>()).Sum(item => item.stack) == 1,
            "native actual cloud avatar defeat unlocks foundation and yields exactly one seal");
        check(actor.inventory[slot] == pill && pill.stack == 1 && state.CaptureSnapshot() == before,
            "native prerequisite defeat alone preserves the crafted pill and cultivation resources");
        foreach (Item drop in loot)
            drop.TurnToAir();
        state.ProgressionItemCooldown = 0;
        int maxEnergy = XianXiaPlayer.GetMaxSpiritualEnergy(CultivationStage.Foundation);
        int expectedEnergy = Math.Min(maxEnergy, PillQualityRules.Scale(maxEnergy / 3, grade) + PillQualityRules.BonusEnergy(grade));
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        int regen = actor.FindBuffIndex(BuffID.Regeneration);
        check(actor.inventory[slot].IsAir && state.cultivationStage == CultivationStage.Foundation
            && state.tribulationKind == XianXiaPlayer.TribulationKind.Minor && state.tribulationTimer > 0
            && state.spiritualEnergy == expectedEnergy
            && (regen < 0 ? 0 : actor.buffTime[regen]) == PillQualityRules.RegenerationTicks(grade),
            "native authority spends one crafted pill and applies its saved quality and Foundation tribulation");

        var after = state.CaptureSnapshot();
        state.ProgressionItemCooldown = 0;
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        check(actor.inventory[slot].IsAir && state.CaptureSnapshot() == after,
            "native replay against the emptied slot cannot repeat the crafted breakthrough");
        AuditCraftedFoundationTrial(check, state);
    }
}
