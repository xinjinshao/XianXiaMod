using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditChestSlotTransfer(Action<bool, string> check, Chest source, int stoneType)
    {
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[0];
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
            Item extracted = ItemLoader.TransferWithLimit(slots[supplySlot], amount);
            check(slots[supplySlot].IsAir && extracted.type == stoneType && extracted.stack == amount
                && slots[0].type == source.item[0].type && slots[0].stack == source.item[0].stack,
                "native stack transfer extracts the whole chest supply and preserves ordinary loot");
            check(state.CaptureSnapshot() == before, "native stack extraction alone does not discover cultivation");

            Item remainder = player.GetItem(player.whoAmI, extracted, GetItemSettings.InventoryEntityToPlayerInventorySettings);
            Item carried = player.inventory.FirstOrDefault(item => item.type == stoneType) ?? new Item();
            check(remainder.IsAir && carried.stack == amount && slots[supplySlot].IsAir
                && player.inventory.Where(item => item.type == stoneType).Sum(item => item.stack) == amount,
                "native player inventory acquisition deposits the entire supply without duplicating it");
            ItemLoader.UpdateInventory(carried, player);
            check(state.CaptureSnapshot() == (before with { Discovered = true, Revision = before.Revision + 1u })
                && carried.stack == amount, "native chest to inventory transfer discovers cultivation once without spending stones");
        }
        finally
        {
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.player[0] = previousPlayer;
            previousRecipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = previousRecipeCount;
            Main.focusRecipe = previousFocus;
        }
    }
}
