using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditStarterVeinConstruction(Action<bool, string> check, Recipe recipe)
    {
        const int brickCount = 40, y = 40;
        int x = Main.maxTilesX / 2 - brickCount / 2;
        int tileType = ModContent.TileType<SpiritVeinConstructedTile>();
        var cells = new List<(int X, int Y, AuditTileSnapshot Original)>();
        for (int column = x - 2; column <= x + brickCount + 1; column++)
            for (int row = y - 2; row <= y + 3; row++)
                cells.Add((column, row, AuditTileSnapshot.Capture(Main.tile[column, row])));
        int oldMode = Main.netMode, oldLocal = Main.myPlayer, oldCount = Main.numAvailableRecipes, oldFocus = Main.focusRecipe;
        bool oldText = Main.showItemText, oldLeft = Main.mouseLeft, oldRelease = Main.mouseLeftRelease;
        int oldSplit = Main.stackSplit;
        var oldPlayer = Main.player[0];
        var oldMouse = Main.mouseItem;
        var oldRecipes = (int[])Main.availableRecipe.Clone();
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.showItemText = false;
            Main.mouseItem = new Item();
            var actor = new Player { whoAmI = 0, active = true, chest = -1, statLife = 100 };
            actor.Center = new Vector2((x + brickCount / 2) * 16, (y - 8) * 16);
            Main.player[0] = actor;
            actor.adjTile[TileID.WorkBenches] = true;
            actor.inventory[0] = new Item(ItemID.StoneBlock, brickCount);
            actor.inventory[1] = new Item(ItemID.FallenStar);
            Recipe.FindRecipes();
            bool available = Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
            check(available, "native fresh character can craft artificial vein bricks with only vanilla materials");
            if (!available) return;
            Main.CraftItem(recipe);
            check(Main.mouseItem.createTile == tileType && Main.mouseItem.stack == brickCount
                && actor.inventory[0].IsAir && actor.inventory[1].IsAir,
                "native starter crafting consumes stone and star and yields exactly one biome threshold of bricks");
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 0);
            check(Main.mouseItem.IsAir && actor.inventory[0].createTile == tileType && actor.inventory[0].stack == brickCount,
                "native artificial vein bricks enter the backpack as placeable tiles");

            foreach (var cell in cells) Main.tile[cell.X, cell.Y].ClearEverything();
            for (int column = x - 1; column <= x + brickCount; column++)
            {
                Tile support = Main.tile[column, y + 1];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            Main.netMode = NetmodeID.Server;
            var biome = ModContent.GetInstance<ShallowSpiritVeinsBiome>();
            var scan = actor.GetModPlayer<ServerBiomePlayer>();
            var biomeLoader = LoaderManager.Get<BiomeLoader>();
            var slime = ModContent.GetInstance<WanderingSpiritSlime>();
            var spawn = new NPCSpawnInfo { Player = actor };
            int summon = ModContent.ItemType<SpiritVeinIncense>();
            var ledger = ModContent.GetInstance<SectLedger>();
            check(!biome.IsBiomeActive(actor), "native starter fixture is outside natural spirit veins");
            biomeLoader.UpdateBiomes(actor);
            string readyToPlace = ledger.GetLocalization("Guidance.ArtificialArenaCarried")
                .Format(Lang.GetItemNameValue(recipe.createItem.type), brickCount);
            check(SectLedger.ArenaRecipeGuidance(summon, actor) == "\n" + readyToPlace,
                "native ledger recognizes the actual crafted starter batch and directs the player to place it");
            void PlaceBrick(int offset)
            {
                bool placed = WorldGen.PlaceTile(x + offset, y, tileType, mute: true);
                Tile actual = Main.tile[x + offset, y];
                if (!actual.HasTile || actual.TileType != tileType)
                    throw new InvalidOperationException(
                        $"Native placement did not create artificial vein brick {offset + 1}/{brickCount}. "
                        + $"PlaceTile={placed}, HasTile={actual.HasTile}, TileType={actual.TileType}.");
            }
            for (int i = 0; i < brickCount - 1; i++)
                PlaceBrick(i);
            scan.ResetScan();
            check(scan.Count(tileType) == brickCount - 1 && !biome.IsBiomeActive(actor),
                "native placement of thirty-nine artificial bricks is below the server biome threshold");
            biomeLoader.UpdateBiomes(actor);
            check(slime.SpawnChance(spawn) == 0f, "native starter slime is excluded below the artificial vein threshold");
            string blockName = Lang.GetItemNameValue(recipe.createItem.type);
            string nearlyReady = "\n" + ledger.GetLocalization("Guidance.ArtificialArenaNearby").Format(brickCount - 1, brickCount, 1, blockName)
                + "\n" + ledger.GetLocalization("Guidance.ArtificialArenaFinish").Format(blockName, 1);
            check(SectLedger.ArenaRecipeGuidance(summon, actor) == nearlyReady,
                "native ledger keeps the placement instruction below the actual biome threshold");
            check(SectLedger.GetPreparation(actor).EndsWith(nearlyReady, StringComparison.Ordinal),
                "native starter preparation counts the same thirty-nine placed bricks and asks for just one more");
            PlaceBrick(brickCount - 1);
            scan.ResetScan();
            check(scan.Count(tileType) == brickCount && biome.IsBiomeActive(actor),
                "native placement of the final crafted brick activates shallow spirit veins on the server");
            biomeLoader.UpdateBiomes(actor);
            check(actor.InModBiome<ShallowSpiritVeinsBiome>() && slime.SpawnChance(spawn) == 0.28f,
                "native artificial vein activates the registered starter slime spawn candidate");
            check(SectLedger.ArenaRecipeGuidance(summon, actor).Length == 0,
                "native ledger hides placement guidance after the final brick activates the biome");
            check(!SectLedger.GetPreparation(actor).Contains(nearlyReady),
                "native starter preparation stops recommending construction inside the active vein");
            AuditConstructedSceneTooltip<SpiritVeinBiomeBlock, ShallowSpiritVeinsBiome>(
                check, actor, x + brickCount - 1, y, brickCount, summon);

            var drops = new List<DropRateInfo>();
            foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(slime.Type, false))
                rule.ReportDroprates(drops, new DropRateInfoChainFeed(1f));
            check(drops.Any(drop => drop.itemId == ModContent.ItemType<SpiritGel>() && drop.dropRate == 1f)
                && drops.Any(drop => drop.itemId == ModContent.ItemType<LowGradeSpiritStone>() && drop.dropRate == 0.25f),
                "native starter slime supplies guaranteed gel and a one-in-four spirit stone drop");
            AuditStarterSlimeLoot(check, actor, slime.Type);

            scan.ResetScan();
            biomeLoader.UpdateBiomes(actor);
            AuditPlacedItemRecovery(check, actor, x + brickCount - 1, y, recipe.createItem.type);
            scan.ResetScan();
            AuditServerArenaCorrection(check, actor, summon, recipe.createItem.type, brickCount,
                actor.InModBiome<ShallowSpiritVeinsBiome>());
            biomeLoader.UpdateBiomes(actor);
            check(scan.Count(tileType) == brickCount - 1 && !actor.InModBiome<ShallowSpiritVeinsBiome>()
                && slime.SpawnChance(spawn) == 0f, "native removal below the artificial threshold clears starter slime eligibility");
            check(SectLedger.ArenaRecipeGuidance(summon, actor) == nearlyReady,
                "native ledger shows placement guidance again after removing the threshold brick");
        }
        finally
        {
            foreach (var cell in cells) cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            Main.netMode = oldMode;
            Main.myPlayer = oldLocal;
            Main.player[0] = oldPlayer;
            Main.mouseItem = oldMouse;
            Main.showItemText = oldText;
            Main.mouseLeft = oldLeft;
            Main.mouseLeftRelease = oldRelease;
            Main.stackSplit = oldSplit;
            oldRecipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = oldCount;
            Main.focusRecipe = oldFocus;
        }
    }
}
