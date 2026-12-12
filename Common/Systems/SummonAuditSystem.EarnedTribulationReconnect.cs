using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.Tiles.Construction;
using XianXia.Content.Tiles.Stations;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedTribulationReconnect(Action<bool, string> check, XianXiaPlayer completed, Player player,
        IReadOnlyDictionary<int, TagCompound> carriedRouteIngredients = null)
    {
        const string immortal = "moonbone_immortal", core = "old_heaven_dao_core";
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Tribulation completion and earlier rewards survive reloading character files");
        int spentSummon = ModContent.ItemType<SummonHeavenTabletRubbingBrokenHeavenInspector>();
        check(player.inventory.All(item => item.IsAir || item.type != spentSummon),
            "native Tribulation character files do not restore the consumed Inspector summon");

        const int width = 20, height = 10;
        int x = Main.spawnTileX - 24, y = Main.spawnTileY + 4;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + column, y + row]);
        bool day = Main.dayTime;
        int mode = Main.netMode, local = Main.myPlayer;
        var savedItems = (Item[])Main.item.Clone();
        var savedReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        try
        {
            // Scripted kills can lock empty slots because the audit does not advance world ticks.
            for (int itemSlot = 0; itemSlot < Main.maxItems; itemSlot++)
            {
                if (savedItems[itemSlot].active)
                    continue;
                Main.item[itemSlot] = new Item { whoAmI = itemSlot };
                Main.timeItemSlotCannotBeReusedFor[itemSlot] = 0;
            }
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native earned Tribulation reconnect initializes authority");
            int moonbone = ModContent.ItemType<Moonbone>();
            Item carried = completed.Player.inventory.Single(item => item.type == moonbone && !item.IsAir);
            check(player.inventory.Single(item => item.type == moonbone && !item.IsAir).stack == carried.stack && carried.stack >= 20,
                "native unspent enemy moonbone survives reloading the character files");
            int furnaceSlot = Array.FindIndex(player.inventory, 0, 58,
                item => item.type == ModContent.ItemType<HeavenFireFurnace>() && item.stack == 1);
            check(furnaceSlot >= 0,
                "native earned Heaven Fire Furnace is available after the Tribulation reconnect");
            ushort vein = (ushort)ModContent.TileType<SpiritVeinConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + column, y + row];
                    tile.ClearEverything();
                    tile.TileType = vein;
                    tile.HasTile = true;
                }
            // 83 for the first pair, then 27 alongside at least 16 from their classic drops.
            CollectEndgameSummonStones(check, player, 110);
            Main.dayTime = false;
            DownedBossSystem.DownedBosses.Remove(immortal);
            DownedBossSystem.DownedBosses.Remove(core);
            ushort brick = (ushort)ModContent.TileType<MoonboneConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + column, y + row];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }

            player.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<MoonboneAbyssBiome>(), "native reloaded Tribulation realm qualifies in the artificial Moonbone Abyss");
            var coreSummon = ModContent.GetInstance<SummonMoonboneRitualTalismanOldHeavenDaoCore>();
            int coreSlot = CraftMoonboneSummon(check, player, coreSummon.Type, 40);
            AuditCoreSummonRejections(check, player, coreSummon, coreSlot);
            check(player.inventory[coreSlot].stack == 1 && !NPC.AnyNPCs(coreSummon.BossType)
                && state.GetBreakthroughFailure(CultivationStage.DaoSevering) == "BreakthroughRequiresTrial",
                "native core summon is preserved before the Moonbone Immortal and Dao Severing remains gated");

            var immortalSummon = ModContent.GetInstance<SummonMoonboneRitualTalisman>();
            int immortalSlot = CraftMoonboneSummon(check, player, immortalSummon.Type, 37);
            int stone = ModContent.ItemType<LowGradeSpiritStone>();
            int reserve = player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack);
            var beforeImmortal = Main.item.Where(item => item.active).ToHashSet();
            Defeat(immortalSummon, immortalSlot, immortal);
            var existing = Main.item.Where(item => item.active).ToHashSet();
            Defeat(coreSummon, coreSlot, core);

            int dust = ModContent.ItemType<DaoSeveringDust>();
            Item[] drops = Main.item.Where(item => item.active && item.type == dust && !existing.Contains(item)).ToArray();
            int routeMaterial = ModContent.ItemType<RouteMaterial>();
            Item[] routeDrops = Main.item.Where(item => item.active && item.type == routeMaterial && !existing.Contains(item)).ToArray();
            Item[] immortalStones = Main.item.Where(item => item.active && item.type == stone
                && !beforeImmortal.Contains(item) && existing.Contains(item)).ToArray();
            int starCore = ModContent.ItemType<StarCalamityCore>();
            Item[] immortalMaterials = Main.item.Where(item => item.active && (item.type == moonbone || item.type == starCore)
                && !beforeImmortal.Contains(item) && existing.Contains(item)).ToArray();
            Item[] coreStones = Main.item.Where(item => item.active && item.type == stone && !existing.Contains(item)).ToArray();
            int count = drops.Sum(item => item.stack);
            check(count > 0, "native Old Heaven Dao Core defeat yields actual Dao Severing dust");
            check(routeDrops.Length == 1 && routeDrops[0].stack == 1, "native Old Heaven Dao Core yields one route material");
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            foreach (Item drop in drops)
                check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded Tribulation realm character accepts the dust drop");
            check(immortalStones.Sum(item => item.stack) is >= 8 and <= 16 && coreStones.Sum(item => item.stack) is >= 8 and <= 16,
                "native Moonbone Immortal and first Core each yield their spirit stone reward");
            foreach (Item drop in immortalStones.Concat(coreStones))
                check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded character picks up the actual boss spirit stones for the rematch");
            check(immortalMaterials.Where(item => item.type == moonbone).Sum(item => item.stack) is >= 16 and <= 28
                && immortalMaterials.Single(item => item.type == starCore).stack == 1,
                "native Moonbone Immortal provides the actual moonbone and Star Calamity Core for route rewards");
            foreach (Item drop in immortalMaterials)
                check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded character picks up the Moonbone Immortal route ingredients");
            check(player.GetItem(player.whoAmI, routeDrops.Single().Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native reloaded character accepts the actual Core route material");
            Main.netMode = mode;
            Main.myPlayer = local;
            int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == dust && !item.IsAir);
            check(slot >= 0, "native earned dust reaches an inventory slot for the final breakthrough");
            player.selectedItem = slot;
            CultivationItemTransactions.HandleRequest(player, slot, dust);
            var advanced = state.CaptureSnapshot();
            check(player.inventory.Take(58).Where(item => item.type == dust).Sum(item => item.stack) == count - 1
                && state.cultivationStage == CultivationStage.DaoSevering && state.TribulationSession > 0
                && advanced.Comprehension == expected.Comprehension && advanced.ClearedStages == expected.ClearedStages,
                "native core reward starts the final Dao Severing trial and retains earlier clear rewards");
            AuditEarnedFieldTrial(check, state, CultivationStage.DaoSevering);
            check(player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack)
                == reserve + immortalStones.Concat(coreStones).Sum(item => item.stack),
                "native rematch inventory retains all boss-earned spirit stones through the final breakthrough");
            int repeatSlot = CraftMoonboneSummon(check, player, coreSummon.Type, 40);
            // The rematch runs without the world ticks that normally clear old loot and reservations.
            for (int itemSlot = 0; itemSlot < Main.item.Length; itemSlot++)
                Main.item[itemSlot] = new Item { whoAmI = itemSlot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            check(player.inventory.Take(58).Where(item => item.type == routeMaterial).Sum(item => item.stack) == 1
                && !Main.item.Any(item => item.active && item.type == routeMaterial),
                "native Core rematch starts with the first route reward in inventory and no route reward in the world fixture");
            Defeat(coreSummon, repeatSlot, core);
            var secondDrop = Main.item.Where(item => item.active && item.type == routeMaterial).ToArray();
            check(secondDrop.Length == 1 && secondDrop[0].stack == 1,
                $"native second Core defeat grants a separate route material for accessory crafting; stacks={string.Join(",", secondDrop.Select(item => item.stack))}");
            AuditEarnedRouteChoice(check, player, routeMaterial, dust, moonbone, furnaceSlot, ItemIO.Save(secondDrop.Single()), carriedRouteIngredients);
        }
        finally
        {
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + column, y + row]);
            Main.player[player.whoAmI] = completed.Player;
            Main.dayTime = day;
            Main.netMode = mode;
            Main.myPlayer = local;
            savedItems.CopyTo(Main.item, 0);
            savedReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
        }
        check(Main.item.SequenceEqual(savedItems) && Main.timeItemSlotCannotBeReusedFor.SequenceEqual(savedReuse),
            "native endgame loot audit restores item slots and reuse timers");

        void Defeat(CultivationBossSummonItem summon, int slot, string bossId)
        {
            player.selectedItem = slot;
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(player, slot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[slot].IsAir && bosses.Length == 1,
                $"native nighttime Moonbone Abyss consumes one summon and spawns {bossId}");
            NPC boss = bosses.Single();
            var itemsBeforeDefeat = Main.item.Where(item => item.active).ToHashSet();
            var (bag, material) = bossId == immortal
                ? (ModContent.ItemType<MoonboneImmortalBag>(), ModContent.ItemType<Moonbone>())
                : (ModContent.ItemType<OldHeavenDaoCoreBag>(), ModContent.ItemType<DaoSeveringDust>());
            AuditDefeatForProgressionLoot(check, player, boss, itemsBeforeDefeat, bag, material);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                $"native defeat sets the real {bossId} progression flag");
        }
    }

    private static void CollectEndgameSummonStones(Action<bool, string> check, Player player, int required)
    {
        var scan = player.GetModPlayer<ServerBiomePlayer>();
        scan.ResetScan();
        LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
        var worm = ModContent.GetInstance<ShatteredJadeWorm>();
        check(player.InModBiome<ShallowSpiritVeinsBiome>() && worm.SpawnChance(new NPCSpawnInfo { Player = player }) > 0f,
            "native artificial Spirit Vein provides the ordinary enemy for the endgame stone supply");
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int mode = Main.netMode, local = Main.myPlayer;
        var random = Main.rand;
        var kills = (int[])NPC.killCount.Clone();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        int CountCarriedStones() => player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack);
        int before = CountCarriedStones();
        int collected = 0;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1419);
            for (int attempt = 0; attempt < 384 && collected < required; attempt++)
            {
                int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("EndgameSummonStoneAudit"),
                    (int)player.Center.X, (int)player.Center.Y, worm.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the spirit stone source audit");
                NPC enemy = Main.npc[slot];
                player.ApplyDamageToNPC(enemy, enemy.life + 100, 0f, 1, false, DamageClass.Generic);
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = player.whoAmI;
                for (int itemSlot = 0; itemSlot < Main.maxItems; itemSlot++)
                {
                    Item drop = Main.item[itemSlot];
                    if (!drop.active || existingItems.Contains(drop))
                        continue;
                    if (drop.type == stone)
                    {
                        collected += drop.stack;
                        check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native player picks up an actual ordinary-enemy spirit stone drop");
                    }
                    drop.TurnToAir();
                    Main.timeItemSlotCannotBeReusedFor[itemSlot] = 0;
                }
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            check(collected >= required && CountCarriedStones() == before + collected,
                $"native ordinary-enemy loot supplies the planned stone reserve (earned {collected}, required {required})");
        }
        finally
        {
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.rand = random;
            kills.CopyTo(NPC.killCount, 0);
        }
    }

    private static int CraftMoonboneSummon(Action<bool, string> check, Player player, int summon, int stoneCost)
    {
        var center = player.Center.ToTileCoordinates();
        int x = center.X + 4, y = center.Y;
        var savedTiles = new AuditTileSnapshot[7, 4];
        var previousContext = (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem);
        var previousRecipeState = (Main.numAvailableRecipes, Main.focusRecipe);
        var previousRecipes = (int[])Main.availableRecipe.Clone();
        var previousAdjacency = (bool[])player.adjTile.Clone();
        for (int dx = 0; dx < savedTiles.GetLength(0); dx++)
            for (int dy = 0; dy < savedTiles.GetLength(1); dy++)
                savedTiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 3, y + dy - 2]);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.showItemText = false;
            Main.mouseItem = new Item();
            int talisman = ModContent.ItemType<MoonboneRitualTalisman>();
            int moonbone = ModContent.ItemType<Moonbone>();
            int stone = ModContent.ItemType<LowGradeSpiritStone>();
            int MoonboneCount() => player.inventory.Where(item => item.type == moonbone).Sum(item => item.stack);
            int StoneCount() => player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack);
            int earnedMoonbone = MoonboneCount();
            int stoneBefore = StoneCount();
            check(stoneBefore >= stoneCost + 3, "native earned spirit stones fully cover the Moonbone summon recipes");
            var talismanRecipe = Main.recipe.Take(Recipe.numRecipes)
                .Single(candidate => !candidate.Disabled && candidate.createItem.type == talisman);
            var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == summon);
            for (int dx = 0; dx < savedTiles.GetLength(0); dx++)
                for (int dy = 0; dy < savedTiles.GetLength(1); dy++)
                    Main.tile[x + dx - 3, y + dy - 2].ClearEverything();
            for (int dx = -2; dx <= 2; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }

            player.AdjTiles();
            Recipe.FindRecipes();
            check(!player.adjTile[TileID.WorkBenches] &&
                !Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(talismanRecipe.RecipeIndex),
                "native Moonbone Ritual Talisman is unavailable without a nearby work bench even with its ingredients");
            WorldGen.PlaceObject(x, y, TileID.WorkBenches);
            player.AdjTiles();
            check(player.adjTile[TileID.WorkBenches], "native placed work bench supplies the ritual talisman recipe station");
            CraftProgressionAuditItem(check, player, talisman);
            check(MoonboneCount() == earnedMoonbone - 4 && StoneCount() == stoneBefore - 3,
                "native ritual talisman spends four earned Moonbone and three spirit stones");
            WorldGen.KillTile(x, y, noItem: true);
            WorldGen.KillTile(x + 1, y, noItem: true);
            player.AdjTiles();
            Recipe.FindRecipes();
            check(!player.adjTile[TileID.DemonAltar] && !Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex),
                "native Moonbone boss summon is unavailable without a nearby altar even with exact materials");
            WorldGen.PlaceObject(x, y, TileID.DemonAltar);
            player.AdjTiles();
            check(player.adjTile[TileID.DemonAltar] && recipe.HasTile(TileID.DemonAltar),
                "native placed demon altar supplies the Moonbone boss summon recipe station");
            int slot = CraftProgressionAuditItem(check, player, summon);
            check(player.inventory.All(item => item.type != talisman) && StoneCount() == stoneBefore - 3 - stoneCost,
                $"native Moonbone boss summon spends one talisman and {stoneCost} spirit stones");
            return slot;
        }
        finally
        {
            for (int dx = 0; dx < savedTiles.GetLength(0); dx++)
                for (int dy = 0; dy < savedTiles.GetLength(1); dy++)
                    savedTiles[dx, dy].Restore(Main.tile[x + dx - 3, y + dy - 2]);
            previousAdjacency.CopyTo(player.adjTile, 0);
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            (Main.numAvailableRecipes, Main.focusRecipe) = previousRecipeState;
            (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem) = previousContext;
        }
    }

    private static void AuditCoreSummonRejections(Action<bool, string> check, Player player, CultivationBossSummonItem summon, int slot)
    {
        const string prefix = "Mods.XianXia.Progression.", immortal = "moonbone_immortal";
        var state = player.GetModPlayer<XianXiaPlayer>();
        var scan = player.GetModPlayer<ServerBiomePlayer>();
        var socket = new AuditOutputSocket(true);
        var previousClient = Netplay.Clients[player.whoAmI];
        var previousCulture = Language.ActiveCulture;
        var originalCenter = player.Center;
        var originalStage = state.cultivationStage;
        bool hadImmortal = DownedBossSystem.DownedBosses.Contains(immortal);
        bool moon = NPC.downedMoonlord, day = Main.dayTime;
        int cooldown = state.BossSummonCooldown, selected = player.selectedItem;
        using var probe = summon.Mod.GetPacket();
        int messageOffset = (int)probe.BaseStream.Position;
        try
        {
            Netplay.Clients[player.whoAmI] = new RemoteClient { Id = player.whoAmI, Socket = socket, State = 10, IsActive = true };
            player.selectedItem = slot;
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                DownedBossSystem.DownedBosses.Remove(immortal);
                state.cultivationStage = CultivationStage.SpiritSevering;
                Expect("BossStageRequired", "Mods.XianXia.CultivationStatus.Realms.Tribulation");
                state.cultivationStage = originalStage;
                Expect("BossPrerequisiteRequired", ModContent.GetInstance<Content.NPCs.Bosses.MoonboneImmortal>().DisplayName.Key);
                DownedBossSystem.DownedBosses.Add(immortal);
                NPC.downedMoonlord = false;
                Expect("BreakthroughRequiresMoonLord");
                NPC.downedMoonlord = moon;
                player.Center = new Vector2(Main.maxTilesX * 8, 12 * 16);
                UpdateSite();
                Expect("BossSummonSiteRequired", ModContent.GetInstance<MoonboneAbyssBiome>().DisplayName.Key);
                string outside = SectLedger.ArenaRecipeGuidance(summon.Type, player);
                player.Center = originalCenter;
                UpdateSite();
                string inside = SectLedger.RecipeGuidance(summon.Type, player);
                check(outside.Length > 0 && SectLedger.ArenaRecipeGuidance(summon.Type, player).Length == 0
                    && inside.Contains(Lang.GetItemNameValue(summon.Type)) && !inside.Contains(outside),
                    "native ledger hides the artificial arena plan inside the required biome while keeping the summon recipe");
                Main.dayTime = true;
                Expect("BossSummonNightRequired");
                Main.dayTime = day;
                ExpectHover(null);
            }
        }
        finally
        {
            Netplay.Clients[player.whoAmI] = previousClient;
            LanguageManager.Instance.SetLanguage(previousCulture);
            player.Center = originalCenter;
            state.cultivationStage = originalStage;
            state.BossSummonCooldown = cooldown;
            player.selectedItem = selected;
            NPC.downedMoonlord = moon;
            Main.dayTime = day;
            if (hadImmortal) DownedBossSystem.DownedBosses.Add(immortal);
            else DownedBossSystem.DownedBosses.Remove(immortal);
            UpdateSite();
        }

        void UpdateSite()
        {
            scan.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
        }

        void ExpectHover(string expected)
        {
            int mode = Main.netMode, local = Main.myPlayer;
            int sent = socket.Sent.Count;
            var before = state.CaptureSnapshot();
            var sceneCounts = ModContent.GetInstance<GeneratedBiomeTileCountSystem>();
            int previousCount = sceneCounts.moonboneAbyssBiomeTileCount;
            try
            {
                sceneCounts.moonboneAbyssBiomeTileCount = MoonboneAbyssBiome.CountNearbyTiles(player);
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = player.whoAmI;
                var lines = new List<TooltipLine>();
                player.inventory[slot].ModItem.ModifyTooltips(lines);
                var previews = lines.Where(line => line.Name == "BossSummonEligibility").ToArray();
                check(expected == null ? previews.Length == 0 : previews.Length == 1 && previews[0].Text == expected,
                    "native core item hover matches the summon refusal or hides it when eligible");
                check(state.CaptureSnapshot() == before && player.inventory[slot].type == summon.Type && player.inventory[slot].stack == 1
                    && !NPC.AnyNPCs(summon.BossType) && socket.Sent.Count == sent && state.SummonFailureSink == null,
                    "native core item hover leaves the character, inventory, NPCs and server reply state untouched");
            }
            finally
            {
                Main.netMode = mode;
                Main.myPlayer = local;
                sceneCounts.moonboneAbyssBiomeTileCount = previousCount;
            }
        }

        void Expect(string reason, string argumentKey = null)
        {
            state.BossSummonCooldown = 0;
            socket.Sent.Clear();
            using var payload = new MemoryStream();
            using var writer = new BinaryWriter(payload);
            writer.Write((byte)6);
            writer.Write((byte)slot);
            writer.Write(summon.Type);
            payload.Position = 0;
            using var reader = new BinaryReader(payload);
            summon.Mod.HandlePacket(reader, player.whoAmI);
            var replies = socket.Sent.Where(packet => packet.Length > messageOffset && packet[messageOffset] == 7).ToArray();
            check(replies.Length == 1 && player.inventory[slot].type == summon.Type && player.inventory[slot].stack == 1
                && !NPC.AnyNPCs(summon.BossType) && state.SummonFailureSink == null,
                "native rejected core request preserves the item and sends one reply: " + reason);
            if (replies.Length != 1) return;
            using var reply = new BinaryReader(new MemoryStream(replies[0][(messageOffset + 1)..]));
            NetworkText message = NetworkText.Deserialize(reply);
            string Expected() => argumentKey == null ? Language.GetTextValue(prefix + reason)
                : Language.GetTextValue(prefix + reason, Language.GetTextValue(argumentKey));
            check(message.ToString() == Expected(),
                "native core reply formats the expected reason and localized arguments: " + reason);
            ExpectHover(Expected());
            var sentCulture = Language.ActiveCulture;
            var otherCulture = sentCulture == GameCulture.FromCultureName(GameCulture.CultureName.English)
                ? GameCulture.CultureName.Chinese : GameCulture.CultureName.English;
            try
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(otherCulture));
                using var translatedReply = new BinaryReader(new MemoryStream(replies[0][(messageOffset + 1)..]));
                check(NetworkText.Deserialize(translatedReply).ToString() == Expected(),
                    "native core reply can be localized into the receiver's language: " + reason);
            }
            finally
            {
                LanguageManager.Instance.SetLanguage(sentCulture);
            }
        }
    }

    private static void AuditEarnedRouteChoice(Action<bool, string> check, Player player, int material, int dust, int moonbone, int furnaceSlot,
        TagCompound secondCoreReward, IReadOnlyDictionary<int, TagCompound> carriedRouteIngredients)
    {
        var center = player.Center.ToTileCoordinates();
        int x = center.X + 3, y = center.Y;
        var original = new AuditTileSnapshot[7, 5];
        for (int dx = 0; dx < 7; dx++)
            for (int dy = 0; dy < 5; dy++)
                original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 1, y + dy - 3]);
        int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == material && !item.IsAir);
        check(slot >= 0 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
            "native completed Dao Severing character has the earned route material in an uncommitted world");
        int mode = Main.netMode, local = Main.myPlayer;
        int furnace = ModContent.TileType<HeavenFireFurnaceTile>();
        int altar = ModContent.ItemType<DaoSeveringAltar>();
        var ledger = ModContent.GetInstance<SectLedger>();
        var unchosen = DownedBossSystem.EndgameRoute.None;
        string altarRecipe = SectLedger.RouteGuidance(unchosen).Split('\n', StringSplitOptions.RemoveEmptyEntries)[1];
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease;
        Item mouse = Main.mouseItem;
        int Amount(int type) => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int dustBefore = Amount(dust), moonboneBefore = Amount(moonbone);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.mouseItem = new Item();
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 5; dy++)
                    Main.tile[x + dx - 1, y + dy - 3].ClearEverything();
            for (int dx = 0; dx < 5; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            player.AdjTiles();
            check(!player.adjTile[furnace], "native cleared altar construction site lacks a Heaven Fire Furnace");
            string placeFurnace = ledger.GetLocalization("Guidance.PlaceCarriedRouteFurnace").Format(
                Lang.GetItemNameValue(player.inventory[furnaceSlot].type), Lang.GetItemNameValue(altar));
            string carriedFurnaceGuidance = SectLedger.RouteGuidance(unchosen, player);
            check(carriedFurnaceGuidance.EndsWith("\n" + altarRecipe + "\n" + placeFurnace, StringComparison.Ordinal),
                "native route guidance recommends placing the legitimately crafted furnace before building the altar");
            WorldGen.PlaceObject(x, y, player.inventory[furnaceSlot].createTile);
            player.AdjTiles();
            check(player.adjTile[furnace] && Main.tile[x + 3, y - 3].HasTile && Main.tile[x + 3, y - 3].TileType == furnace,
                "native placed Heaven Fire Furnace registers real recipe adjacency");
            player.inventory[furnaceSlot].TurnToAir();
            check(SectLedger.RouteGuidance(unchosen, player) == carriedFurnaceGuidance[..carriedFurnaceGuidance.LastIndexOf('\n')],
                "native real furnace placement leaves only the altar recipe in route guidance");
            int altarSlot = CraftProgressionAuditItem(check, player, altar);
            check(Amount(dust) == dustBefore - 12 && Amount(moonbone) == moonboneBefore - 8,
                "native Dao Severing Altar spends twelve Core dust and eight earned moonbone");
            string placeAltar = ledger.GetLocalization("Guidance.PlaceCarriedRouteAltar").Format(Lang.GetItemNameValue(altar));
            check(SectLedger.RouteGuidance(unchosen, player).EndsWith("\n" + placeAltar, StringComparison.Ordinal),
                "native route guidance directs the player to place the just-crafted altar");
            int tileType = player.inventory[altarSlot].createTile;
            for (int dx = 0; dx < 4; dx++)
                for (int dy = 0; dy < 4; dy++)
                    Main.tile[x + dx, y - dy].ClearEverything();
            WorldGen.PlaceObject(x, y, tileType);
            check(Enumerable.Range(0, 5).All(dx => Enumerable.Range(0, 3).All(dy =>
            {
                Tile cell = Main.tile[x + dx, y - 2 + dy];
                return cell.HasTile && cell.TileType == tileType && cell.TileFrameX == dx * 16 && cell.TileFrameY == dy * 16;
            })) && EndgameRouteTransactions.NearAltar(player), "native placement of the crafted altar provides the route site");
            player.inventory[altarSlot].TurnToAir();
            string ready = ledger.GetLocalization(slot < 10 ? "Guidance.RouteReady" : "Guidance.RouteMoveMaterial")
                .Format(Lang.GetItemNameValue(material));
            check(SectLedger.RouteReadiness(player) == "\n" + ready
                && SectLedger.RouteGuidance(unchosen, player).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 1,
                "native crafted altar placement clears construction guidance and enables the route material hint");
            if (slot >= 10)
            {
                const int hotbar = 0;
                (player.inventory[hotbar], player.inventory[slot]) = (player.inventory[slot], player.inventory[hotbar]);
                slot = hotbar;
                string readyWithHotbar = ledger.GetLocalization("Guidance.RouteReady").Format(Lang.GetItemNameValue(material));
                check(SectLedger.RouteReadiness(player) == "\n" + readyWithHotbar,
                    "native moving the earned route material into the hotbar enables the commit hint");
            }

            Main.netMode = mode;
            Main.myPlayer = local;
            int starCore = ModContent.ItemType<StarCalamityCore>();
            var earnedIngredients = carriedRouteIngredients == null
                ? new Dictionary<int, TagCompound>() : new Dictionary<int, TagCompound>(carriedRouteIngredients);
            earnedIngredients[starCore] = ItemIO.Save(player.inventory.Take(58).Single(item => item.type == starCore));
            earnedIngredients[moonbone] = ItemIO.Save(player.inventory.Take(58).First(item => item.type == moonbone && item.stack >= 8));
            AuditEarnedRouteBranches(check, player, slot, material, secondCoreReward, earnedIngredients);
        }
        finally
        {
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 5; dy++)
                    original[dx, dy].Restore(Main.tile[x + dx - 1, y + dy - 3]);
            Main.mouseItem = mouse;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static void AuditEarnedRouteBranches(Action<bool, string> check, Player player, int slot, int material,
        TagCompound secondCoreReward, IReadOnlyDictionary<int, TagCompound> earnedIngredients)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var baseline = new TagCompound();
        world.SaveWorldData(baseline);
        var source = player.GetModPlayer<XianXiaPlayer>();
        var state = source.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        string path = WriteEarnedCultivationFiles(source, "DaoSevering");
        var routes = new[] { DownedBossSystem.EndgameRoute.RebuildHeaven, DownedBossSystem.EndgameRoute.SeverHeaven,
            DownedBossSystem.EndgameRoute.AcceptStarAbyss };
        try
        {
            for (int i = 0; i < routes.Length; i++)
            {
                world.LoadWorldData(baseline);
                var route = routes[i];
                Player actor = ReloadEarnedCultivationFiles(check, source, "DaoSevering", path);
                Main.player[player.whoAmI] = actor;
                var restored = actor.GetModPlayer<XianXiaPlayer>();
                check(restored.CaptureSnapshot() == state && restored.maxSpiritualEnergy == source.maxSpiritualEnergy
                    && restored.TribulationSession == 0 && !restored.CanRetryTribulation()
                    && restored.TryInitializeNetwork(state),
                    $"native independent {route} branch restores the completed Dao Severing character from the shared save");
                check(actor.inventory[slot].type == material && actor.inventory[slot].stack == 1
                    && !actor.HasItem(ModContent.ItemType<HeavenFireFurnace>())
                    && !actor.HasItem(ModContent.ItemType<DaoSeveringAltar>()),
                    $"native {route} reload holds the first Core reward with the furnace and altar already placed");
                actor.selectedItem = slot;
                EndgameRouteTransactions.Handle(actor, slot, material, (byte)route);
                check(actor.inventory[slot].IsAir && DownedBossSystem.ChosenRoute == route,
                    $"native crafted altar commits {route} and consumes the earned Core material");
                if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_ROUTE_ARCHIVES") == "1")
                    SaveRouteWorldArchive(check, route);
                // The guidance and recipe boundaries below stage precise shortages on this disposable branch.
                for (int itemSlot = 0; itemSlot < actor.inventory.Length; itemSlot++)
                    actor.inventory[itemSlot] = new Item();
                string committed = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.CurrentRoute")
                    .Format(Language.GetTextValue(EndgameRouteTransactions.NameKey(route)));
                int rewardGuideType = route switch
                {
                    DownedBossSystem.EndgameRoute.RebuildHeaven => ModContent.ItemType<RebuiltHeavenHeart>(),
                    DownedBossSystem.EndgameRoute.SeverHeaven => ModContent.ItemType<SeveredHeavenEdge>(),
                    _ => ModContent.ItemType<StarAbyssPact>()
                };
                var rewardRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe =>
                    !recipe.Disabled && recipe.createItem.type == rewardGuideType);
                string routeGuide = SectLedger.RouteGuidance(route, actor);
                int sourceBoss = route switch
                {
                    DownedBossSystem.EndgameRoute.RebuildHeaven => ModContent.NPCType<Content.NPCs.Bosses.HeavenTabletGuardian>(),
                    DownedBossSystem.EndgameRoute.SeverHeaven => ModContent.NPCType<Content.NPCs.Bosses.BrokenHeavenInspector>(),
                    _ => ModContent.NPCType<Content.NPCs.Bosses.MoonboneImmortal>()
                };
                var sources = ModContent.GetInstance<BossRewardSources>();
                var uniqueIngredient = rewardRecipe.requiredItem.Single(item =>
                    item.type != material && item.stack == 1);
                string[] sourceLines = sources.ForItem(uniqueIngredient.type).Where(source => source.BossType == sourceBoss)
                    .Select(source => Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.RouteRewardMaterialSource",
                        Lang.GetItemNameValue(uniqueIngredient.type), sources.Description(source))).Distinct().ToArray();
                check(sourceLines.Length >= 2 && sourceLines.All(line => routeGuide.Contains(line, StringComparison.Ordinal)),
                    "native route reward names the direct boss drop and registered bag for its missing unique ingredient");
                int sourceBag = sources.ForItem(uniqueIngredient.type)
                    .First(source => source.BossType == sourceBoss && source.BagType > 0).BagType;
                string carriedBagHint = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.RouteRewardCarriedBag",
                    Lang.GetItemNameValue(uniqueIngredient.type), Lang.GetItemNameValue(sourceBag));
                try
                {
                    actor.inventory[slot] = new Item(sourceBag);
                    string bagGuide = SectLedger.RouteGuidance(route, actor);
                    int bagHintIndex = bagGuide.IndexOf(carriedBagHint, StringComparison.Ordinal);
                    check(!routeGuide.Contains(carriedBagHint) && bagHintIndex >= 0
                        && sourceLines.All(line => bagGuide.IndexOf(line, StringComparison.Ordinal) > bagHintIndex)
                        && actor.inventory[slot].type == sourceBag && actor.inventory[slot].stack == 1,
                        "native route reward prioritizes its carried bag as a source without opening it");
                }
                finally { actor.inventory[slot] = new Item(); }
                check(SectLedger.RouteReadiness(actor).Length == 0 && routeGuide.StartsWith("\n" + committed + "\n", StringComparison.Ordinal)
                    && routeGuide.Contains(Lang.GetItemNameValue(rewardGuideType))
                    && routeGuide.Contains(Lang.GetItemNameValue(ModContent.ItemType<DaoSeveringAltar>()))
                    && rewardRecipe.requiredItem.All(item => routeGuide.Contains($"{Lang.GetItemNameValue(item.type)} ×{item.stack}")),
                    "native committed route shows the exact registered reward recipe at its altar");
                Item tracked = rewardRecipe.requiredItem.Single(item => item.stack > 1);
                string trackedName = Lang.GetItemNameValue(tracked.type);
                var enemySources = ModContent.GetInstance<MaterialDropSources>();
                string[] enemyLines = enemySources.ForItem(tracked.type)
                    .Select(source => Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.RouteRewardMaterialSource",
                        trackedName, enemySources.Description(source))).Distinct().ToArray();
                int[] spare = Enumerable.Range(0, 58).Where(index => index != slot && actor.inventory[index].IsAir).Take(2).ToArray();
                Item first = actor.inventory[spare[0]], second = actor.inventory[spare[1]];
                int carried = actor.inventory.Take(58).Where(item => item.type == tracked.type).Sum(item => item.stack);
                try
                {
                    check(routeGuide.Contains($"{trackedName} {Math.Min(carried, tracked.stack)}/{tracked.stack}"),
                        "native route reward uses the current backpack count for its required materials");
                    check(carried < tracked.stack && enemyLines.Length > 0 && enemyLines.All(line => routeGuide.Contains(line, StringComparison.Ordinal)),
                        "native route reward names the registered enemy sources of missing common material");
                    actor.inventory[spare[0]] = new Item(tracked.type, tracked.stack - 1);
                    actor.inventory[spare[1]] = new Item(tracked.type, 2);
                    string funded = SectLedger.RouteGuidance(route, actor);
                    check(funded.Contains($"{trackedName} {tracked.stack}/{tracked.stack}")
                        && enemyLines.All(line => !funded.Contains(line, StringComparison.Ordinal))
                        && sourceLines.All(line => funded.Contains(line, StringComparison.Ordinal))
                        && actor.inventory[spare[0]].stack == tracked.stack - 1 && actor.inventory[spare[1]].stack == 2,
                        "native route reward combines stacks, caps progress at the requirement and preserves materials");
                }
                finally
                {
                    actor.inventory[spare[0]] = first;
                    actor.inventory[spare[1]] = second;
                }
                var materialSlots = Enumerable.Range(0, 58).Where(index => index != slot && actor.inventory[index].IsAir)
                    .Take(rewardRecipe.requiredItem.Count).ToArray();
                var oldMaterials = materialSlots.Select(index => actor.inventory[index]).ToArray();
                int altarTile = ModContent.TileType<DaoSeveringAltarTile>();
                bool oldAdjacency = actor.adjTile[altarTile];
                string altarName = Lang.GetItemNameValue(ModContent.ItemType<DaoSeveringAltar>());
                string rewardName = Lang.GetItemNameValue(rewardGuideType);
                string needAltar = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialsNeedStation", rewardName, altarName);
                string atAltar = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SummonMaterialsAtStation", rewardName, altarName);
                string placeAltar = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.PlaceCarriedRewardAltar", rewardName, altarName);
                string[] altarPlan = SectLedger.RouteGuidance(DownedBossSystem.EndgameRoute.None)
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries);
                string altarRecipeHint = altarPlan[1], furnaceRecipeHint = altarPlan[2];
                Item oldAltarSlot = actor.inventory[slot];
                try
                {
                    actor.inventory[slot] = new Item(ModContent.ItemType<DaoSeveringAltar>());
                    check(!routeGuide.Contains(needAltar) && !routeGuide.Contains(atAltar)
                        && !SectLedger.RouteGuidance(route, actor).Contains(placeAltar),
                        "native route reward with missing materials has no readiness line");
                    for (int ingredient = 0; ingredient < materialSlots.Length; ingredient++)
                        actor.inventory[materialSlots[ingredient]] = rewardRecipe.requiredItem[ingredient].Clone();
                    actor.adjTile[altarTile] = false;
                    string carryingAltar = SectLedger.RouteGuidance(route, actor);
                    check(carryingAltar.Contains(placeAltar) && !carryingAltar.Contains(needAltar)
                        && !carryingAltar.Contains(altarRecipeHint) && actor.inventory[slot].stack == 1,
                        "native funded route reward directs the player to place the carried altar without consuming it");
                    actor.inventory[slot] = oldAltarSlot;
                    string altarPreparation = SectLedger.RouteGuidance(route, actor);
                    check(altarPreparation.Contains(needAltar) && altarPreparation.Contains(altarRecipeHint)
                        && !routeGuide.Contains(altarRecipeHint),
                        "native funded route reward shows the altar recipe only when altar preparation is needed");
                    actor.inventory[slot] = new Item(ModContent.ItemType<HeavenFireFurnace>());
                    string carriedFurnace = SectLedger.RouteGuidance(route, actor);
                    check(carriedFurnace.Contains(altarRecipeHint) && !carriedFurnace.Contains(furnaceRecipeHint),
                        "native carried furnace replaces the furnace crafting recipe in altar preparation");
                    actor.inventory[slot] = new Item(ModContent.ItemType<DaoSeveringAltar>());
                    actor.adjTile[altarTile] = true;
                    string readyAtAltar = SectLedger.RouteGuidance(route, actor);
                    check(readyAtAltar.Contains(atAltar) && !readyAtAltar.Contains(placeAltar)
                        && !readyAtAltar.Contains(altarRecipeHint)
                        && sourceLines.All(line => !readyAtAltar.Contains(line, StringComparison.Ordinal))
                        && actor.inventory[materialSlots[0]].stack == rewardRecipe.requiredItem[0].stack,
                        "native funded route reward confirms the nearby altar without consuming materials");
                }
                finally
                {
                    actor.adjTile[altarTile] = oldAdjacency;
                    actor.inventory[slot] = oldAltarSlot;
                    for (int ingredient = 0; ingredient < materialSlots.Length; ingredient++)
                        actor.inventory[materialSlots[ingredient]] = oldMaterials[ingredient];
                }
                Item oldArmor = actor.armor[3];
                try
                {
                    actor.inventory[slot] = new Item(rewardGuideType);
                    check(SectLedger.RouteGuidance(route, actor) == "\n" + committed, "native carried route reward hides its recipe");
                    actor.armor[3] = actor.inventory[slot];
                    actor.inventory[slot] = new Item();
                    check(SectLedger.RouteGuidance(route, actor) == "\n" + committed, "native equipped route reward hides its recipe");
                }
                finally
                {
                    actor.inventory[slot] = new Item();
                    actor.armor[3] = oldArmor;
                }

                var saved = new TagCompound();
                world.SaveWorldData(saved);
                using var stream = new MemoryStream();
                TagIO.ToStream(saved, stream, true);
                stream.Position = 0;
                world.LoadWorldData(baseline);
                world.LoadWorldData(TagIO.FromStream(stream, true));
                check(DownedBossSystem.ChosenRoute == route && DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"),
                    $"native {route} choice and Core defeat survive compressed world progress reload");

                var inscription = actor.GetModPlayer<InscriptionPlayer>();
                while (inscription.TransactionCooldown > 0) inscription.PostUpdate();
                int mode = Main.netMode, local = Main.myPlayer;
                try
                {
                    Main.netMode = NetmodeID.SinglePlayer;
                    Main.myPlayer = actor.whoAmI;
                    check(actor.GetItem(actor.whoAmI, ItemIO.Load(secondCoreReward), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native committed character picks up the separate Core reward for crafting");
                }
                finally
                {
                    Main.netMode = mode;
                    Main.myPlayer = local;
                }
                int secondSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == material && item.stack == 1);
                check(secondSlot >= 0, "native separate Core reward reaches the committed character's inventory");
                actor.selectedItem = secondSlot;
                EndgameRouteTransactions.Handle(actor, secondSlot, material, (byte)routes[(i + 1) % routes.Length]);
                check(DownedBossSystem.ChosenRoute == route && actor.inventory[secondSlot].type == material && actor.inventory[secondSlot].stack == 1,
                    $"native persisted {route} rejects a different choice without consuming another material");
                AuditRouteRewardCraft(check, actor, world, saved, route, secondSlot, earnedIngredients);
            }
        }
        finally
        {
            world.LoadWorldData(baseline);
            Main.player[player.whoAmI] = player;
        }
    }

    private static void AuditRouteRewardCraft(Action<bool, string> check, Player actor, DownedBossSystem world,
        TagCompound chosenWorld, DownedBossSystem.EndgameRoute route, int materialSlot, IReadOnlyDictionary<int, TagCompound> earnedIngredients)
    {
        var (reward, unique, ingredient, count) = route switch
        {
            DownedBossSystem.EndgameRoute.RebuildHeaven => (ModContent.ItemType<RebuiltHeavenHeart>(),
                ModContent.ItemType<HeavenTabletSeal>(), ModContent.ItemType<HeavenDaoFragment>(), 8),
            DownedBossSystem.EndgameRoute.SeverHeaven => (ModContent.ItemType<SeveredHeavenEdge>(),
                ModContent.ItemType<ImperialDecreeItem>(), ModContent.ItemType<Moonbone>(), 8),
            _ => (ModContent.ItemType<StarAbyssPact>(),
                ModContent.ItemType<StarCalamityCore>(), ModContent.ItemType<StarEclipseCrystal>(), 12)
        };
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == reward);
        var previousCulture = Language.ActiveCulture;
        try
        {
            int boss = route switch
            {
                DownedBossSystem.EndgameRoute.RebuildHeaven => ModContent.NPCType<Content.NPCs.Bosses.HeavenTabletGuardian>(),
                DownedBossSystem.EndgameRoute.SeverHeaven => ModContent.NPCType<Content.NPCs.Bosses.BrokenHeavenInspector>(),
                _ => ModContent.NPCType<Content.NPCs.Bosses.MoonboneImmortal>()
            };
            int altarItem = ModContent.ItemType<DaoSeveringAltar>();
            int routeMaterialType = ModContent.ItemType<RouteMaterial>();
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                bool chinese = culture == GameCulture.CultureName.Chinese;
                string tooltip = new Item(unique).ModItem.GetLocalization("Tooltip").Value;
                check(tooltip.Contains(Lang.GetNPCNameValue(boss)) && tooltip.Contains(Lang.GetItemNameValue(altarItem))
                    && tooltip.Contains(Lang.GetItemNameValue(reward))
                    && tooltip.Contains(Language.GetTextValue(EndgameRouteTransactions.NameKey(route))) && !tooltip.Contains("{$")
                    && tooltip.Contains(chinese ? "专家和大师模式" : "Expert and Master")
                    && tooltip.Contains((chinese ? $"{count}份" : $"{count} ") + Lang.GetItemNameValue(ingredient))
                    && tooltip.Contains((chinese ? "1份" : "1 ") + Lang.GetItemNameValue(routeMaterialType))
                    && recipe.HasIngredient(unique) && recipe.HasIngredient(routeMaterialType)
                    && recipe.requiredItem.Single(item => item.type == ingredient).stack == count,
                    $"native {route} boss material tooltip resolves its source and actual route recipe in {culture}: {tooltip}");
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
        int[] slots = Enumerable.Range(10, 40).Where(index => actor.inventory[index].IsAir).Take(2).ToArray();
        var previousContext = (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem);
        var previousRecipeState = (Main.numAvailableRecipes, Main.focusRecipe);
        int[] previousRecipes = (int[])Main.availableRecipe.Clone();
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.showItemText = false;
            Main.mouseItem = new Item();
            int routeMaterial = actor.inventory[materialSlot].type;
            actor.inventory[slots[0]] = LoadIngredient(unique, 1);
            actor.inventory[slots[1]] = LoadIngredient(ingredient, count);
            actor.AdjTiles();
            int altar = ModContent.TileType<DaoSeveringAltarTile>();
            check(actor.adjTile[altar] && recipe.HasTile(altar),
                $"native {route} reward requires the same altar previously crafted and placed by this character");

            Item LoadIngredient(int type, int required)
            {
                if (!earnedIngredients.TryGetValue(type, out TagCompound saved)) return new Item(type, required);
                Item item = ItemIO.Load(saved);
                check(item.type == type && item.stack >= required,
                    $"native {route} reload supplies the actual earned {Lang.GetItemNameValue(type)}");
                item.stack = required;
                return item;
            }

            bool Available()
            {
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
            }

            var otherRoute = new TagCompound { ["chosenRoute"] = (int)route % 3 + 1 };
            world.LoadWorldData(otherRoute);
            DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
            check(!Available(), $"native {route} reward stays out of the crafting list in a different world route with all materials");
            world.LoadWorldData(chosenWorld);
            var ledger = ModContent.GetInstance<SectLedger>();
            string lockedRecipe = ledger.GetLocalization("Guidance.RouteRewardCraftNeedsCore").Format(
                Lang.GetItemNameValue(reward), Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Bosses.OldHeavenDaoCore>()));
            DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
            check(!Available() && SectLedger.RouteRewardGuidance(route, actor) == "\n" + lockedRecipe
                && !lockedRecipe.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                $"native {route} funded recipe reports the missing Core defeat in a matching route world");
            Main.mouseItem = new Item(reward);
            check(SectLedger.RouteRewardGuidance(route, actor) == "\n" + lockedRecipe,
                $"native {route} guide avoids promising an active reward from the cursor before defeating the Core");
            Main.mouseItem = new Item();
            DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
            check(Available() && !SectLedger.RouteRewardGuidance(route, actor).Contains(lockedRecipe),
                $"native {route} recipe and crafting guide unlock together after defeating the Core");
            actor.inventory[slots[1]].stack--;
            check(!Available(), $"native {route} reward is unavailable one ingredient short even with the matching route");
            var lastIngredient = new Item(ingredient);
            Main.mouseItem = lastIngredient;
            string moveIngredient = ledger.GetLocalization("Guidance.RecipeIngredientFromCursor")
                .Format(lastIngredient.Name, Lang.GetItemNameValue(reward));
            string cursorGuide = SectLedger.RouteRewardGuidance(route, actor);
            check(cursorGuide.Contains(moveIngredient) && !moveIngredient.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && Main.mouseItem == lastIngredient && actor.inventory[slots[1]].stack == count - 1,
                $"native {route} guide gives a transfer hint for the ingredient that completes its recipe");
            Item otherIngredient = actor.inventory[slots[0]];
            actor.inventory[slots[0]] = new Item();
            check(!SectLedger.RouteRewardGuidance(route, actor).Contains(moveIngredient),
                $"native {route} guide only reports complete preparation when all other recipe ingredients are present");
            actor.inventory[slots[0]] = otherIngredient;
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, slots[1]);
            check(Main.mouseItem.IsAir && actor.inventory[slots[1]].stack == count && Available()
                && !SectLedger.RouteRewardGuidance(route, actor).Contains(moveIngredient),
                $"native {route} real inventory transfer makes its reward craftable");

            int craftedSlot = CraftProgressionAuditItem(check, actor, reward, output =>
            {
                string transfer = ledger.GetLocalization("Guidance.RouteRewardFromCursor").Format(output.Name);
                check(output.type == reward && output.stack == 1
                    && SectLedger.RouteRewardGuidance(route, actor) == "\n" + transfer
                    && !transfer.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                    && Main.mouseItem == output,
                    $"native {route} crafting switches its guide to transferring the actual accessory from the cursor");
            });
            check(!actor.inventory.Take(58).Any(item => item.type == routeMaterial)
                && actor.inventory[slots[0]].IsAir && actor.inventory[slots[1]].IsAir
                && actor.inventory[craftedSlot].accessory && !Available()
                && SectLedger.RouteRewardGuidance(route, actor).Length == 0,
                $"native {route} reward consumes exactly its route material, boss material and ingredient batch");
            Item restored = ItemIO.Load(ItemIO.Save(actor.inventory[craftedSlot]));
            check(restored.type == reward && restored.accessory && restored.stack == 1,
                $"native crafted {route} accessory survives item storage");
            actor.inventory[craftedSlot] = new Item();
            actor.armor[3] = restored;
            CheckEquippedEffects(true);
            string inactiveKey = "Guidance.EquippedRouteRewardInactive";
            string InactiveHint(string reason) => ledger.GetLocalization(inactiveKey).Format(restored.Name, reason);
            world.LoadWorldData(otherRoute);
            DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
            CheckEquippedEffects(false);
            string wrongRoute = Language.GetTextValue("Mods.XianXia.Routes.RewardWrongRoute",
                Language.GetTextValue(EndgameRouteTransactions.NameKey(route)),
                Language.GetTextValue(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute)));
            string mismatch = InactiveHint(wrongRoute);
            check(SectLedger.GetPreparation(actor).Contains(mismatch) && !mismatch.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && actor.armor[3] == restored, $"native equipped {route} accessory explains its mismatch in another world");
            actor.armor[3] = new Item();
            Item previousVanity = actor.armor[13];
            actor.armor[13] = restored;
            check(!SectLedger.GetPreparation(actor).Contains(mismatch),
                $"native {route} accessory in a vanity slot does not generate a functional-slot warning");
            actor.armor[13] = previousVanity;
            var extraSlot = ModContent.GetInstance<RouteRewardAuditAccessorySlot>();
            using (new Main.CurrentPlayerOverride(actor))
            {
                Item previousFunctional = extraSlot.FunctionalItem;
                Item previousExtraVanity = extraSlot.VanityItem;
                try
                {
                    extraSlot.VanityItem = restored;
                    check(!SectLedger.GetPreparation(actor).Contains(mismatch),
                        $"native {route} accessory in an extra vanity slot produces no warning");
                    extraSlot.VanityItem = previousExtraVanity;
                    extraSlot.FunctionalItem = restored;
                    extraSlot.Enabled = false;
                    check(!SectLedger.GetPreparation(actor).Contains(mismatch),
                        $"native {route} accessory in a disabled extra slot produces no warning");
                    extraSlot.Enabled = true;
                    check(SectLedger.GetPreparation(actor).Contains(mismatch),
                        $"native {route} accessory in an enabled extra slot explains its mismatch");
                    world.LoadWorldData(chosenWorld);
                    check(!SectLedger.GetPreparation(actor).Contains(mismatch),
                        $"native {route} accessory in an extra slot clears the warning in its completed world");
                    check(SectLedger.RouteRewardGuidance(route, actor).Length == 0,
                        $"native {route} guide skips crafting an accessory already in an extra functional slot");
                    extraSlot.Enabled = false;
                    check(SectLedger.RouteRewardGuidance(route, actor).Length == 0,
                        $"native {route} guide recognizes an owned accessory stored in a disabled extra slot");
                    extraSlot.FunctionalItem = previousFunctional;
                    extraSlot.VanityItem = restored;
                    check(SectLedger.RouteRewardGuidance(route, actor).Length == 0,
                        $"native {route} guide recognizes an owned accessory stored in an extra vanity slot");
                }
                finally
                {
                    extraSlot.Enabled = true;
                    extraSlot.FunctionalItem = previousFunctional;
                    extraSlot.VanityItem = previousExtraVanity;
                }
            }
            check(SectLedger.RouteRewardGuidance(route, actor).Contains(restored.Name),
                $"native {route} guide resumes crafting advice when the extra slots no longer hold the reward");
            actor.armor[3] = restored;
            var unchosen = new TagCompound { ["chosenRoute"] = 0 };
            world.LoadWorldData(unchosen);
            DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
            string unchosenReason = Language.GetTextValue("Mods.XianXia.Routes.RewardNeedsRoute",
                Language.GetTextValue(EndgameRouteTransactions.NameKey(route)));
            check(SectLedger.GetPreparation(actor).Contains(InactiveHint(unchosenReason)),
                $"native equipped {route} accessory identifies its required route in an uncommitted world");
            DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");
            string missingBoss = Language.GetTextValue("Mods.XianXia.Routes.RewardNeedsCore",
                Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Bosses.OldHeavenDaoCore>()));
            check(SectLedger.GetPreparation(actor).Contains(InactiveHint(missingBoss))
                && !SectLedger.GetPreparation(actor).Contains(mismatch),
                $"native equipped {route} accessory gives the Core defeat prerequisite before a route mismatch");
            world.LoadWorldData(chosenWorld);
            CheckEquippedEffects(true);
            check(!SectLedger.GetPreparation(actor).Contains(mismatch)
                && !SectLedger.GetPreparation(actor).Contains(InactiveHint(missingBoss)),
                $"native {route} accessory no longer needs an inactive warning in its own completed world");
            actor.inventory[craftedSlot] = actor.armor[3];
            actor.armor[3] = new Item();
            CheckEquippedEffects(false);
            check(actor.inventory[craftedSlot].type == reward && actor.inventory[craftedSlot].stack == 1,
                $"native {route} accessory remains in inventory after unequipping and changing worlds");

            void CheckEquippedEffects(bool active)
            {
                // The same equipped item keeps its rolled prefix even when the route effect is disabled.
                var scenario = new TagCompound();
                world.SaveWorldData(scenario);
                world.LoadWorldData(otherRoute);
                DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                var baseline = ReadRouteAccessoryBonuses(actor);
                world.LoadWorldData(scenario);
                CheckRouteAccessoryBonuses(check, route, active, baseline, ReadRouteAccessoryBonuses(actor));
            }
        }
        finally
        {
            world.LoadWorldData(chosenWorld);
            (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem) = previousContext;
            (Main.numAvailableRecipes, Main.focusRecipe) = previousRecipeState;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
        }
    }

    private static (int Defense, int LifeRegen, int SpiritRegen, float Damage, float Penetration, float SpiritCost) ReadRouteAccessoryBonuses(Player actor)
    {
        var state = actor.GetModPlayer<XianXiaPlayer>();
        actor.ResetEffects();
        PlayerLoader.ResetEffects(actor);
        actor.UpdateEquips(actor.whoAmI);
        return (actor.statDefense, actor.lifeRegen, state.spiritualEnergyRegenBonus,
            actor.GetDamage(DamageClass.Generic).Additive, actor.GetArmorPenetration(DamageClass.Generic),
            state.spiritualEnergyCostMultiplier);
    }

    private static void CheckRouteAccessoryBonuses(Action<bool, string> check, DownedBossSystem.EndgameRoute route, bool active,
        (int Defense, int LifeRegen, int SpiritRegen, float Damage, float Penetration, float SpiritCost) baseline,
        (int Defense, int LifeRegen, int SpiritRegen, float Damage, float Penetration, float SpiritCost) actual)
    {
        bool rebuild = active && route == DownedBossSystem.EndgameRoute.RebuildHeaven;
        bool sever = active && route == DownedBossSystem.EndgameRoute.SeverHeaven;
        bool abyss = active && route == DownedBossSystem.EndgameRoute.AcceptStarAbyss;
        check(actual.Defense - baseline.Defense == (rebuild ? 8 : 0)
            && actual.LifeRegen - baseline.LifeRegen == (rebuild ? 2 : 0)
            && actual.SpiritRegen - baseline.SpiritRegen == (rebuild ? 2 : abyss ? 4 : 0)
            && Math.Abs(actual.Damage - baseline.Damage - (sever ? .12f : abyss ? .08f : 0f)) < .001f
            && Math.Abs(actual.Penetration - baseline.Penetration - (sever ? 10 : 0)) < .001f
            && Math.Abs(actual.SpiritCost - baseline.SpiritCost * (sever ? 1.12f : 1f)) < .001f,
            $"native {route} crafted accessory effects follow its equipped status and current world route: active={active}, baseline={baseline}, actual={actual}");
    }
}
