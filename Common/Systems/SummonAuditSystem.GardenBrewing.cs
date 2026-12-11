using System;
using System.Linq;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.UI;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static bool HasBrewingKit(Chest chest) =>
        chest.item[0].type == ItemID.BottledWater && chest.item[1].type == ItemID.Daybloom
        && chest.item[2].type == ItemID.Mushroom && chest.item.Take(3).All(item => item.stack == 2)
        && chest.item.Skip(3).All(item => item.IsAir);

    private static void AuditGardenArchive(Action<bool, string> check, bool save)
    {
        var gardens = ModContent.GetInstance<GreenwoodGardenSystem>().Gardens.OrderBy(g => g.X).ThenBy(g => g.Y).ToArray();
        check(gardens.Length > 0, "garden archive has registered gardens");
        int first = -1;
        for (int i = 0; i < gardens.Length; i++)
        {
            Rectangle area = gardens[i];
            int x = area.Left + GreenwoodGardenSystem.SupplyChestOffset;
            int y = area.Bottom - GreenwoodGardenSystem.SoilDepth - 2;
            int index = Chest.FindChest(x, y);
            check(index >= 0 && GreenwoodGardenSystem.ShelterIntact(area), $"garden archive has shelter and chest at {x},{y}");
            if (i == 0) first = index;
            for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
            {
                Tile tile = Main.tile[x + dx, y + dy];
                check(tile.HasTile && tile.TileType == TileID.Containers && tile.TileFrameX == dx * 18
                    && tile.TileFrameY == dy * 18, $"garden chest frame at {x + dx},{y + dy}");
            }
            bool empty = !save && i == 0;
            check(empty ? Main.chest[index].item.All(item => item.IsAir) : HasBrewingKit(Main.chest[index]),
                $"garden archive inventory {x},{y} {(empty ? "empty" : "stocked")}");
        }
        string directory = Path.Combine(Main.SavePath, "XianXia", "GardenWorld");
        string character = Path.Combine(directory, "LootedGarden.plr");
        if (!save)
        {
            if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_GARDEN_PLAYER") == "1")
            {
                var data = Player.LoadPlayer(character, false);
                check(data?.Player != null && data.customDataFail == null && data.Player.name == "GardenBrewer",
                    "garden brewer reloads from the paired character files");
                Player brewer = data.Player;
                check(brewer.inventory[3].type == ItemID.RegenerationPotion && brewer.inventory[3].stack == 2
                    && brewer.inventory.Where(item => !item.IsAir).Count() == 1,
                    "garden brewer retains exactly two potions and no ingredients after restart");
            }
            return;
        }
        Directory.CreateDirectory(directory);
        Chest original = Main.chest[first];
        Chest looted = AuditGardenBrewing(check, gardens[0], first, pristine: false, characterPath: character);
        try
        {
            Main.chest[first] = looted;
            SaveAuditWorldArchive(check, directory, "LootedGarden");
        }
        finally { Main.chest[first] = original; }
        check(HasBrewingKit(Main.chest[first]), "garden archive restores source chest");
    }

    private static Chest AuditGardenBrewing(Action<bool, string> check, Rectangle garden, int index, bool pristine, string characterPath = null)
    {
        Chest source = Main.chest[index];
        Player previous = Main.player[0];
        int mode = Main.netMode, local = Main.myPlayer, split = Main.stackSplit;
        int count = Main.numAvailableRecipes, focus = Main.focusRecipe;
        int[] recipes = (int[])Main.availableRecipe.Clone();
        Item cursor = Main.mouseItem;
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease, text = Main.showItemText;
        try
        {
            var chest = new Chest { x = source.x, y = source.y };
            for (int i = 0; i < chest.item.Length; i++) chest.item[i] = source.item[i].Clone();
            Main.chest[index] = chest;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.mouseItem = new Item();
            Main.showItemText = false;
            var actor = new Player { active = true, whoAmI = 0, chest = index };
            Main.player[0] = actor;
            actor.Center = new Vector2((chest.x + 1) * 16, (chest.y + 2) * 16 - 21);
            void Click(Item[] slots, int context, int slot)
            {
                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(slots, context, slot);
            }
            for (int i = 0; i < 3; i++)
            {
                Click(chest.item, ItemSlot.Context.ChestItem, i);
                Click(actor.inventory, ItemSlot.Context.InventoryItem, i);
                check(chest.item[i].IsAir && Main.mouseItem.IsAir && actor.inventory[i].stack == 2
                    && actor.inventory[i].type == source.item[i].type, $"native garden ingredient {i} enters inventory");
            }
            actor.chest = -1;
            Recipe Available()
            {
                actor.AdjTiles();
                Recipe.FindRecipes();
                return Main.availableRecipe.Take(Main.numAvailableRecipes).Select(id => Main.recipe[id])
                    .FirstOrDefault(recipe => recipe.createItem.type == ItemID.RegenerationPotion);
            }
            // Existing saves can have player-built stations next to the chest.
            if (pristine)
                check(Available() == null, "native garden chest alone is outside bottle station reach");
            actor.Center = new Vector2(garden.Center.X * 16, (chest.y + 2) * 16 - 21);
            for (int batch = 1; batch <= 2; batch++)
            {
                Recipe recipe = Available();
                check(recipe != null && actor.adjTile[TileID.Bottles], $"native garden bottle enables batch {batch}");
                Main.CraftItem(recipe);
                check(Main.mouseItem.type == ItemID.RegenerationPotion && Main.mouseItem.stack == 1
                    && actor.inventory.Take(3).All(item => batch == 1 ? item.stack == 1 : item.IsAir),
                    $"native garden batch {batch} consumes exactly one of each ingredient");
                Click(actor.inventory, ItemSlot.Context.InventoryItem, 3);
                check(Main.mouseItem.IsAir && actor.inventory[3].type == ItemID.RegenerationPotion
                    && actor.inventory[3].stack == batch, $"native garden potion {batch} stacks in inventory");
            }
            check(Available() == null && chest.item.All(item => item.IsAir),
                $"native garden at {garden.X},{garden.Y} yields two regeneration potions and no third batch");
            if (characterPath != null)
            {
                actor.name = "GardenBrewer";
                WriteCultivationPlayerFiles(actor, characterPath);
                check(new FileInfo(characterPath).Length > 0 && new FileInfo(Path.ChangeExtension(characterPath, ".tplr")).Length > 0,
                    "garden brewer saves paired character files after crafting");
            }
            return chest;
        }
        finally
        {
            Main.chest[index] = source;
            Main.player[0] = previous;
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.mouseItem = cursor;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.showItemText = text;
            Main.stackSplit = split;
            recipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = count;
            Main.focusRecipe = focus;
        }
    }
}
