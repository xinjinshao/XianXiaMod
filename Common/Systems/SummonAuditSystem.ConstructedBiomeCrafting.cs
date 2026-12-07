using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditConstructedBiomeCrafting(Action<bool, string> check)
    {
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
            foreach (var block in ModContent.GetInstance<SpiritVeinBiomeBlock>().Mod.GetContent<ConstructedBiomeBlock>())
            {
                var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => entry.createItem.type == block.Type && !entry.Disabled);
                bool IsAvailable()
                {
                    Recipe.FindRecipes();
                    return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
                }

                Main.mouseItem = new Item();
                var material = recipe.requiredItem[0];
                var catalyst = recipe.requiredItem[1];
                actor.inventory[0] = new Item(material.type, material.stack);
                actor.inventory[1] = new Item(catalyst.type, catalyst.stack);
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                check(!actor.adjTile[TileID.WorkBenches] && !IsAvailable(), $"native {block.Name} requires a nearby Work Bench");

                WorldGen.PlaceObject(x, y, TileID.WorkBenches);
                actor.AdjTiles();
                check(actor.adjTile[TileID.WorkBenches] && IsAvailable(), $"native {block.Name} lists with exact materials at a placed Work Bench");
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
                check(IsAvailable() == (recipe.Conditions.Count == 0), $"native {block.Name} respects its world recipe gate");
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                actor.inventory[0].stack--;
                check(!IsAvailable(), $"native {block.Name} does not list one base material short");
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
                WorldGen.PlaceTile(placementX, y, crafted.createTile, mute: true);
                var placed = Main.tile[placementX, y];
                check(placed.HasTile && placed.TileType == crafted.createTile,
                    $"native {block.Name} crafted output places its registered tile at the cleared fixture");
                // WorldGen.PlaceTile places terrain only. Account for one spent block before checking the mining refund.
                crafted.stack--;
                AuditPlacedItemRecovery(check, actor, placementX, y, block.Type);
                check(actor.inventory.Where(item => item.type == block.Type).Sum(item => item.stack) == craftedCount,
                    $"native {block.Name} recovered block restores the crafted batch count");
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
}
