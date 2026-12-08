using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditChestSlotTransfer(Action<bool, string> check, Chest source, int stoneType)
    {
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[0];
        Chest previousChest = Main.chest[0];
        Item previousMouse = Main.mouseItem;
        bool previousLeft = Main.mouseLeft, previousRelease = Main.mouseLeftRelease;
        int previousStackSplit = Main.stackSplit;
        bool previousItemText = Main.showItemText;
        int[] previousRecipes = (int[])Main.availableRecipe.Clone();
        int previousRecipeCount = Main.numAvailableRecipes, previousFocus = Main.focusRecipe;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            var player = new Player { whoAmI = 0, active = true, chest = 0 };
            player.Center = new Vector2(source.x * 16 + 16, source.y * 16 + 16);
            Main.player[0] = player;

            // Recipe refresh reads the open chest through Main.chest.
            var openChest = new Chest { x = source.x, y = source.y };
            Item[] slots = openChest.item;
            for (int i = 0; i < slots.Length; i++)
                slots[i] = source.item[i]?.Clone() ?? new Item();
            Main.chest[0] = openChest;
            int supplySlot = Array.FindIndex(slots, item => item.type == stoneType);
            int amount = slots[supplySlot].stack;
            var state = player.GetModPlayer<XianXiaPlayer>();
            var before = state.CaptureSnapshot();
            Main.mouseItem = new Item();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(slots, ItemSlot.Context.ChestItem, supplySlot);
            bool ordinaryLootPreserved = slots.Where((_, index) => index != supplySlot)
                .Select(item => (item.type, item.stack, item.prefix))
                .SequenceEqual(source.item.Where((_, index) => index != supplySlot)
                    .Select(item => (item?.type ?? 0, item?.stack ?? 0, item?.prefix ?? 0)));
            check(slots[supplySlot].IsAir && Main.mouseItem.type == stoneType && Main.mouseItem.stack == amount
                && ordinaryLootPreserved,
                "native chest click moves the whole supply to the cursor and leaves ordinary loot intact");
            check(state.CaptureSnapshot() == before, "native cursor transfer alone does not discover cultivation");

            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, 0);
            Item carried = player.inventory[0];
            check(Main.mouseItem.IsAir && carried.type == stoneType && carried.stack == amount && slots[supplySlot].IsAir,
                "native inventory click deposits the entire supply without duplicating it");
            ItemLoader.UpdateInventory(carried, player);
            check(state.CaptureSnapshot() == (before with { Discovered = true, Revision = before.Revision + 1u })
                && carried.stack == amount, "native chest to inventory transfer discovers cultivation once without spending stones");
            check(CultivationStatusText.Summary(state).Contains(CultivationStatusText.ArtificialSpiritVeinHint(), StringComparison.Ordinal),
                "native chest discovery retains the artificial habitat instructions needed to obtain spirit gel");
            AuditChestSupplyCrafting(check, player, carried, amount);
        }
        finally
        {
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.player[0] = previousPlayer;
            Main.chest[0] = previousChest;
            Main.mouseItem = previousMouse;
            Main.mouseLeft = previousLeft;
            Main.mouseLeftRelease = previousRelease;
            Main.stackSplit = previousStackSplit;
            Main.showItemText = previousItemText;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = previousRecipeCount;
            Main.focusRecipe = previousFocus;
        }
    }

    private static void AuditChestSupplyCrafting(Action<bool, string> check, Player player, Item stones, int amount)
    {
        int talisman = ModContent.ItemType<QiDrawingTalisman>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).First(entry => !entry.Disabled && entry.createItem.type == talisman);
        bool IsAvailable()
        {
            Recipe.FindRecipes();
            return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
        }

        player.chest = -1;
        player.inventory[1] = new Item(ModContent.ItemType<SpiritGel>(), QiDrawingTalisman.SpiritGelCost);
        check(!IsAvailable(), "native Qi talisman crafting is unavailable away from its workbench");
        player.adjTile[TileID.WorkBenches] = true;
        stones.stack = QiDrawingTalisman.SpiritStoneCost - 1;
        check(!IsAvailable(), "native Qi talisman crafting rejects one fewer spirit stone than required");
        stones.stack = amount;
        player.inventory[1].stack--;
        check(!IsAvailable(), "native Qi talisman crafting rejects one fewer spirit gel than required");
        player.inventory[1].stack++;
        bool available = IsAvailable();
        check(available, "native Qi talisman crafting accepts chest stones and exact gel at a workbench");
        if (!available) return;

        Main.showItemText = false;
        Main.CraftItem(recipe);
        check(stones.stack == amount - QiDrawingTalisman.SpiritStoneCost && player.inventory[1].IsAir,
            "native recipe creation consumes exactly the registered Qi talisman materials and keeps surplus chest stones");
        check(Main.mouseItem.type == talisman && Main.mouseItem.stack == 1,
            "native crafting delivers one Qi talisman to the cursor");

        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, 1);
        Item crafted = player.inventory[1];
        bool received = Main.mouseItem.IsAir && crafted.type == talisman && crafted.stack == 1;
        check(received, "native inventory click stores the crafted talisman without a cursor copy");
        if (!received) return;

        var state = player.GetModPlayer<XianXiaPlayer>();
        int energyBefore = state.spiritualEnergy;
        // Match the headless awakening audit's suppression of local chat.
        Main.myPlayer = Main.maxPlayers;
        check(CombinedHooks.CanUseItem(player, crafted) && crafted.ModItem.UseItem(player) is true
            && state.cultivationStage == CultivationStage.QiAwakening && state.discoveredSpiritualEnergy
            && state.spiritualEnergy == Math.Min(40, energyBefore + 30),
            "native talisman made with chest supplies unlocks the first cultivation realm");
    }
}
