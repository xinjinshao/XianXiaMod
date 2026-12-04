using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditChestSlotTransfer(Action<bool, string> check, Chest source, int stoneType)
    {
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[0];
        Item previousMouse = Main.mouseItem;
        bool previousLeft = Main.mouseLeft, previousRelease = Main.mouseLeftRelease;
        int previousStackSplit = Main.stackSplit;
        int[] previousRecipes = (int[])Main.availableRecipe.Clone();
        int previousRecipeCount = Main.numAvailableRecipes, previousFocus = Main.focusRecipe;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            var player = new Player { whoAmI = 0, active = true, chest = 0 };
            Main.player[0] = player;

            // Keep the fixture available for the subsequent authority and pickup checks.
            Item[] slots = source.item.Select(item => item?.Clone() ?? new Item()).ToArray();
            int supplySlot = Array.FindIndex(slots, item => item.type == stoneType);
            int amount = slots[supplySlot].stack;
            var state = player.GetModPlayer<XianXiaPlayer>();
            var before = state.CaptureSnapshot();
            Main.mouseItem = new Item();
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(slots, ItemSlot.Context.ChestItem, supplySlot);
            check(slots[supplySlot].IsAir && Main.mouseItem.type == stoneType && Main.mouseItem.stack == amount
                && slots[0].type == source.item[0].type && slots[0].stack == source.item[0].stack,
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
        }
        finally
        {
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.player[0] = previousPlayer;
            Main.mouseItem = previousMouse;
            Main.mouseLeft = previousLeft;
            Main.mouseLeftRelease = previousRelease;
            Main.stackSplit = previousStackSplit;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = previousRecipeCount;
            Main.focusRecipe = previousFocus;
        }
    }
}
