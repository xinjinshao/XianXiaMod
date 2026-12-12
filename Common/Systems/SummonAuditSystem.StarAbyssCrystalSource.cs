using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private const int StarAbyssAuditStoneCost = 25;
    private const int FurnaceAuditStoneCost = 16;
    private const int FurnaceAuditSlagCost = 4;
    private const int WyrmAuditStoneCost = 8;
    private const int GardenAuditStoneCost = 13;
    private const int GardenAuditRootCost = 4;

    private static int AuditStarAbyssCrystalSource(Action<bool, string> check, Player actor, int crystalType, bool earnFurnaceVictory)
    {
        const string furnaceGolem = "black_furnace_iron_golem";
        bool wasDay = Main.dayTime, furnaceWasDowned = DownedBossSystem.DownedBosses.Contains(furnaceGolem);
        int difficulty = Main.GameMode, localPlayer = Main.myPlayer, netMode = Main.netMode;
        Vector2 previousCenter = actor.Center;
        var savedTiles = new List<(int X, int Y, AuditTileSnapshot Original)>();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            if (!Main.getGoodWorld && !Main.zenithWorld)
                Main.GameMode = GameModeID.Normal;
            Main.dayTime = false;
            if (earnFurnaceVictory)
                AuditFishedFurnaceVictory(check, actor, furnaceGolem);
            else
                DownedBossSystem.DownedBosses.Add(furnaceGolem);
            int x = Main.spawnTileX, y = Main.spawnTileY;
            ushort tileType = (ushort)ModContent.TileType<StarAbyssConstructedTile>();
            for (int column = x + 4; column < x + 18; column++)
                for (int row = y + 4; row < y + 14; row++)
                {
                    Tile tile = Main.tile[column, row];
                    savedTiles.Add((column, row, AuditTileSnapshot.Capture(tile)));
                    tile.ClearEverything();
                    tile.TileType = tileType;
                    tile.HasTile = true;
                }
            actor.Center = new Vector2(x * 16, y * 16 - 32);
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<StarAbyssRiftBiome>(), "native constructed Star Abyss qualifies the reloaded character's summon site");

            int summonType = ModContent.ItemType<SummonStarAbyssMembrane>();
            int bossType = ModContent.GetInstance<SummonStarAbyssMembrane>().BossType;
            int summonSlot = AuditStarAbyssSummonCrafting(check, actor, crystalType, summonType);
            actor.selectedItem = summonSlot;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, summonSlot, summonType);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == bossType).ToArray();
            check(actor.inventory[summonSlot].IsAir && bosses.Length == 1,
                "native nighttime Star Abyss request consumes one summon and creates its registered boss");
            NPC boss = bosses.Single();
            AuditDefeatForProgressionLoot(check, actor, boss, existingItems,
                ModContent.ItemType<Content.Items.TreasureBags.AbyssalStarWombBag>(), crystalType);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains("abyssal_star_womb"),
                "native Star Abyss boss defeat establishes its real progression flag");
            Item[] crystals = Main.item.Where(item => item.active && !existingItems.Contains(item) && item.type == crystalType).ToArray();
            int amount = crystals.Sum(item => item.stack);
            check(amount > 0, "native Star Abyss defeat yields crystals through the expected reward path");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            int beforePickup = actor.inventory.Take(58).Where(item => item.type == crystalType).Sum(item => item.stack);
            foreach (Item drop in crystals)
            {
                Item overflow = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(overflow.IsAir, "native inventory accepts the Star Abyss crystal reward");
                drop.TurnToAir();
            }
            int total = actor.inventory.Take(58).Where(item => item.type == crystalType).Sum(item => item.stack);
            check(total == beforePickup + amount, "native first Star Abyss boss crystals add to any unspent pre-boss crystals");
            return total;
        }
        finally
        {
            foreach (var cell in savedTiles) cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            actor.Center = previousCenter;
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            Main.GameMode = difficulty;
            Main.myPlayer = localPlayer;
            Main.netMode = netMode;
            Main.dayTime = wasDay;
            if (!furnaceWasDowned) DownedBossSystem.DownedBosses.Remove(furnaceGolem);
        }
    }

    private static void AuditFishedFurnaceVictory(Action<bool, string> check, Player actor, string furnaceGolem)
    {
        const string wyrm = "spirit_vein_wyrm";
        int mode = Main.netMode, local = Main.myPlayer;
        bool bench = actor.adjTile[TileID.WorkBenches];
        Vector2 center = actor.Center;
        int x = Main.spawnTileX, y = Main.spawnTileY;
        const int width = 12;
        var tiles = new AuditTileSnapshot[SunkenFurnaceVeinBiome.RequiredTiles];
        int slag = ModContent.ItemType<FurnaceSlagIron>(), stone = ModContent.ItemType<LowGradeSpiritStone>();
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int slagBefore = Count(slag), stonesBefore = Count(stone);
        var summon = ModContent.GetInstance<SummonOldFurnaceEmber>();
        int ember = ModContent.ItemType<OldFurnaceEmber>();
        int benchX = x + 1, benchY = y - 2;
        var benchTiles = new AuditTileSnapshot[2, 2];
        for (int dx = 0; dx < 2; dx++)
        for (int dy = 0; dy < 2; dy++)
            benchTiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[benchX + dx, benchY + dy]);
        int furnaceTile = ModContent.TileType<FurnaceConstructedTile>();
        for (int index = 0; index < tiles.Length; index++)
        {
            Tile tile = Main.tile[x + 4 + index % width, y + 4 + index / width];
            tiles[index] = AuditTileSnapshot.Capture(tile);
            tile.ResetToType((ushort)furnaceTile);
        }
        var scan = actor.GetModPlayer<ServerBiomePlayer>();
        try
        {
            DownedBossSystem.DownedBosses.Remove(furnaceGolem);
            check(DownedBossSystem.DownedBosses.Contains(wyrm),
                "native freshwater furnace entry uses the previously earned wyrm victory");
            actor.Center = new Vector2(x * 16, y * 16 - 32);
            Main.netMode = NetmodeID.Server;
            scan.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<SunkenFurnaceVeinBiome>() && slagBefore >= FurnaceAuditSlagCost
                && stonesBefore >= FurnaceAuditStoneCost,
                "native freshwater character brings enough fished materials to the constructed furnace site");
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.mouseItem = new Item();
            for (int dx = 0; dx < 2; dx++)
            {
                Main.tile[benchX + dx, benchY].ClearEverything();
                Main.tile[benchX + dx, benchY + 1].ResetToType(TileID.Stone);
            }
            bool RecipeAvailable(int type)
            {
                actor.AdjTiles();
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes)
                    .Any(index => Main.recipe[index].createItem.type == type);
            }
            check(!RecipeAvailable(ember), "native fished furnace ember requires a placed workbench");
            AuditPlaceCarriedWorkbench(check, actor, benchX, benchY);
            check(RecipeAvailable(ember) && actor.adjTile[TileID.WorkBenches],
                "native placed workbench unlocks the furnace ember recipe for the fished materials");
            CraftProgressionAuditItem(check, actor, ember);
            var placedBench = new AuditTileSnapshot[2];
            for (int dx = 0; dx < 2; dx++)
            {
                Tile tile = Main.tile[benchX + dx, benchY];
                placedBench[dx] = AuditTileSnapshot.Capture(tile);
                tile.ClearEverything();
            }
            check(!RecipeAvailable(summon.Type), "native furnace summon stays unavailable with an ember when the workbench is removed");
            for (int dx = 0; dx < 2; dx++)
                placedBench[dx].Restore(Main.tile[benchX + dx, benchY]);
            check(RecipeAvailable(summon.Type), "native restored workbench unlocks the earned furnace summon recipe");
            int summonSlot = CraftProgressionAuditItem(check, actor, summon.Type);
            AuditRecoverCarriedWorkbench(check, actor, benchX, benchY);
            check(Count(slag) == slagBefore - FurnaceAuditSlagCost
                && Count(stone) == stonesBefore - FurnaceAuditStoneCost,
                "native furnace summon consumes the exact fished slag and spirit stones");

            Main.netMode = mode;
            Main.myPlayer = local;
            if (mode == NetmodeID.SinglePlayer)
            {
                AuditUseEarlyFishedSummon(check, actor, summonSlot, summon, furnaceGolem);
                return;
            }
            actor.selectedItem = summonSlot;
            actor.GetModPlayer<XianXiaPlayer>().BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, summonSlot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(bosses.Length == 1 && actor.inventory[summonSlot].IsAir,
                "native furnace summon is spent to spawn the actual Iron Golem");
            NPC boss = bosses.Single();
            boss.life = 1;
            actor.ApplyDamageToNPC(boss, 1000, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(furnaceGolem),
                "native fished Furnace victory earns the required Star Abyss world flag");
        }
        finally
        {
            for (int index = 0; index < tiles.Length; index++)
                tiles[index].Restore(Main.tile[x + 4 + index % width, y + 4 + index / width]);
            for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
                benchTiles[dx, dy].Restore(Main.tile[benchX + dx, benchY + dy]);
            actor.Center = center;
            actor.adjTile[TileID.WorkBenches] = bench;
            scan.ResetScan();
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static void AuditFishedWyrmPrerequisite(Action<bool, string> check, Player actor)
    {
        const string wyrm = "spirit_vein_wyrm";
        const int gelCost = 6;
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        AuditCollectIncenseGel(check, actor, gelCost + QiDrawingTalisman.SpiritGelCost, existingItems);
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        int talismanSlot = CraftProgressionAuditItem(check, actor, talisman);
        AuditUseEarlyFishedBreakthrough(check, actor, talismanSlot, CultivationStage.QiAwakening);
        int stones = Count(stone), gels = Count(gel);
        var incense = ModContent.GetInstance<SpiritVeinIncense>();
        int slot = CraftProgressionAuditItem(check, actor, incense.Type);
        check(Count(stone) == stones - WyrmAuditStoneCost && Count(gel) == gels - gelCost,
            "native wyrm incense consumes fished stones and gel from actual slime drops");

        DownedBossSystem.DownedBosses.Remove(wyrm);
        AuditUseEarlyFishedSummon(check, actor, slot, incense, wyrm);
    }

    private static void AuditUseEarlyFishedSummon(Action<bool, string> check, Player actor, int slot,
        CultivationBossSummonItem summon, string bossId, Action<NPC> finishFight = null)
    {
        actor.GetModPlayer<XianXiaPlayer>().BossSummonCooldown = 0;
        var failure = BossSummonTransactions.PreviewEligibilityFailure(actor, summon);
        check(failure == null, $"native early fishing route meets the {summon.Name} gate: {failure}");
        actor.selectedItem = slot;
        actor.itemAnimation = actor.itemTime = 0;
        actor.controlUseItem = actor.releaseUseItem = true;
        actor.ItemCheck();
        actor.controlUseItem = false;
        NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
        check(bosses.Length == 1 && actor.inventory[slot].IsAir && !DownedBossSystem.DownedBosses.Contains(bossId),
            $"native crafted {summon.Name} summons one boss before its victory flag exists");
        NPC boss = bosses.Single();
        if (finishFight == null)
            actor.ApplyDamageToNPC(boss, boss.lifeMax * 2, 0f, 1, false, DamageClass.Generic);
        else
            finishFight(boss);
        check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
            $"native early fishing route earns the prerequisite by defeating {bossId}");
        actor.itemAnimation = actor.itemTime = 0;
    }

    private static int AuditStarAbyssSummonCrafting(Action<bool, string> check, Player actor, int crystal, int summon)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        int membrane = ModContent.ItemType<StarAbyssMembrane>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int collected = 0;
        int Amount(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int CraftToInventory(int type)
        {
            Recipe.FindRecipes();
            var recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(entry => entry.createItem.type == type);
            check(recipe != null, "native pre-boss Star Abyss recipe is available with its collected ingredients");
            Main.CraftItem(recipe!);
            int slot = Array.FindIndex(actor.inventory, 0, 10, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, slot);
            check(actor.inventory[slot].type == type && actor.inventory[slot].stack == 1 && Main.mouseItem.IsAir,
                "native Star Abyss crafting delivers one requested ingredient or summon to the hotbar");
            return slot;
        }
        try
        {
            var enemy = ModContent.GetInstance<StarEclipsedCultivator>();
            check(!DownedBossSystem.DownedBosses.Contains("abyssal_star_womb")
                && enemy.SpawnChance(new NPCSpawnInfo { Player = actor }) > 0f,
                "native artificial Star Abyss offers a crystal-dropping enemy before the boss is defeated");
            for (int attempt = 0; attempt < 32 && collected < 4; attempt++)
            {
                var priorItems = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("StarAbyssIngredientAudit"),
                    (int)actor.Center.X, (int)actor.Center.Y, enemy.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the Star Abyss ingredient audit");
                var npc = Main.npc[slot];
                actor.ApplyDamageToNPC(npc, npc.life + 100, 0f, 1, false, DamageClass.Generic);
                check(!npc.active, "native starter Star Abyss enemy dies through player damage");
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
                foreach (Item drop in Main.item.Where(item => item.active && item.type == crystal && !priorItems.Contains(item)))
                {
                    collected += drop.stack;
                    Item remaining = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                    check(remaining.IsAir, "native inventory accepts a pre-boss enemy crystal drop");
                    drop.TurnToAir();
                }
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            check(collected >= 4 && Amount(crystal) == collected, "native pre-boss kills supply enough crystals for the membrane");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            int stoneBudget = Math.Max(StarAbyssAuditStoneCost, Amount(stone));
            if (Amount(stone) < stoneBudget)
                actor.inventory[Array.FindIndex(actor.inventory, item => item.IsAir)] = new Item(stone, stoneBudget - Amount(stone));
            actor.adjTile[TileID.WorkBenches] = true;
            CraftToInventory(membrane);
            check(Amount(crystal) == collected - 4 && Amount(stone) == stoneBudget - 3 && Amount(membrane) == 1,
                "native membrane crafting consumes four pre-boss crystals and three stones");
            actor.adjTile[TileID.DemonAltar] = true;
            int summonSlot = CraftToInventory(summon);
            check(Amount(membrane) == 0 && Amount(stone) == stoneBudget - StarAbyssAuditStoneCost,
                "native altar crafting consumes the actual membrane and twenty-two stones");
            return summonSlot;
        }
        finally
        {
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
