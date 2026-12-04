using System;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditStarterSlimeLoot(Action<bool, string> check, Player actor, int slimeType)
    {
        int gelType = ModContent.ItemType<SpiritGel>();
        int stoneType = ModContent.ItemType<LowGradeSpiritStone>();
        var originalItems = (Item[])Main.item.Clone();
        var originalRandom = Main.rand;
        int originalMode = Main.netMode;
        try
        {
            Main.rand = new UnifiedRandom(486);
            var slime = new NPC();
            slime.SetDefaults(slimeType);
            slime.Center = actor.Center;
            bool sawStoneMiss = false;
            int gelTotal = 0, stoneTotal = 0;
            for (int trial = 0; trial < 48; trial++)
            {
                for (int i = 0; i < Main.item.Length; i++)
                    Main.item[i] = new Item { whoAmI = i };
                Main.ItemDropSolver.TryDropping(new DropAttemptInfo { npc = slime, player = actor, rng = Main.rand });
                Item[] materialDrops = Main.item.Where(item => item.active && (item.type == gelType || item.type == stoneType)).ToArray();
                int gel = materialDrops.Where(item => item.type == gelType).Sum(item => item.stack);
                int stones = materialDrops.Where(item => item.type == stoneType).Sum(item => item.stack);
                check(gel is >= 1 and <= 3 && stones is 0 or 1,
                    "native starter slime drop resolver emits the intended gel and optional stone stacks");
                sawStoneMiss |= stones == 0;
                gelTotal += gel;
                stoneTotal += stones;

                Main.netMode = NetmodeID.SinglePlayer;
                foreach (Item drop in materialDrops)
                {
                    Item remainder = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                    check(remainder.IsAir, "native inventory accepts material from the starter slime drop resolver");
                }
                Main.netMode = NetmodeID.Server;
                if (sawStoneMiss && gelTotal >= QiDrawingTalisman.SpiritGelCost && stoneTotal >= QiDrawingTalisman.SpiritStoneCost)
                    break;
            }
            check(sawStoneMiss && stoneTotal >= QiDrawingTalisman.SpiritStoneCost,
                "seeded starter slime loot includes stone misses and yields enough stones for the first talisman");

            Main.netMode = NetmodeID.SinglePlayer;
            int talismanType = ModContent.ItemType<QiDrawingTalisman>();
            Recipe.FindRecipes();
            var recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(entry => entry.createItem.type == talismanType);
            check(recipe != null, "native starter slime materials unlock the talisman recipe at the workbench");
            if (recipe == null) return;
            Main.CraftItem(recipe);
            check(Main.mouseItem.type == talismanType && Main.mouseItem.stack == 1
                && actor.inventory.Where(item => item.type == gelType).Sum(item => item.stack) == gelTotal - QiDrawingTalisman.SpiritGelCost
                && actor.inventory.Where(item => item.type == stoneType).Sum(item => item.stack) == stoneTotal - QiDrawingTalisman.SpiritStoneCost,
                "native talisman crafting spends only the exact materials obtained from starter slime loot");
        }
        finally
        {
            originalItems.CopyTo(Main.item, 0);
            Main.rand = originalRandom;
            Main.netMode = originalMode;
        }
    }
}
