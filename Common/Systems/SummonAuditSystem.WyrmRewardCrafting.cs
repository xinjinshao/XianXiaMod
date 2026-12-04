using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditWyrmRewardCrafting(Action<bool, string> check, Player actor, Item[] rewards)
    {
        int oldMode = Main.netMode, oldLocal = Main.myPlayer;
        int core = ModContent.ItemType<LowGradeSpiritCore>(), scale = ModContent.ItemType<SpiritVeinScale>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), gel = ModContent.ItemType<SpiritGel>();
        int root = ModContent.ItemType<GreenwoodRoot>(), slag = ModContent.ItemType<FurnaceSlagIron>();
        int cauldron = ModContent.TileType<AlchemyCauldronTile>();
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
            foreach (Item reward in rewards.Where(item => item.type == core || item.type == scale || item.type == stone || item.type == gel))
            {
                Item remainder = actor.GetItem(actor.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(remainder.IsAir, "native inventory accepts the actual wyrm recipe material");
                reward.TurnToAir();
            }
            actor.inventory[EmptySlot()] = new Item(ItemID.Wood, 24);
            actor.inventory[EmptySlot()] = new Item(root, FoundationPill.GreenwoodRootCost);
            actor.inventory[EmptySlot()] = new Item(slag, FoundationPill.FurnaceSlagCost);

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

            int pill = ModContent.ItemType<FoundationPill>();
            check(AvailableRecipe(pill, core) == null, "native core recipe is unavailable without an alchemy cauldron");
            actor.adjTile[cauldron] = true;
            Main.mouseItem = new Item(ItemID.DirtBlock);
            check(AvailableRecipe(pill, core) == null, "native core recipe rejects a nonempty crafting cursor");
            Main.mouseItem = new Item();
            var pillRecipe = AvailableRecipe(pill, core);
            check(pillRecipe != null, "native cauldron lists the alternate foundation pill with the actual wyrm core");
            Main.CraftItem(pillRecipe!);
            Item craftedPill = CollectOutput();
            var quality = craftedPill.GetGlobalItem<PillQualitySystem>();
            var restoredQuality = ItemIO.Load(ItemIO.Save(craftedPill)).GetGlobalItem<PillQualitySystem>();
            check(craftedPill.type == pill && craftedPill.stack == 1 && Main.mouseItem.IsAir
                && quality.Crafted && restoredQuality.Crafted && restoredQuality.Quality == quality.Quality
                && Count(core) == 0 && Count(root) == 0 && Count(slag) == 0
                && Count(stone) == stonesBefore - FoundationPill.CoreRecipeStoneCost,
                "native core recipe consumes exact ingredients and delivers a quality-graded pill that survives item serialization");
        }
        finally
        {
            Main.netMode = oldMode;
            Main.myPlayer = oldLocal;
        }
    }
}
