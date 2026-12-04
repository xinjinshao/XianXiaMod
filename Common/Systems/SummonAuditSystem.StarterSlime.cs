using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Common.Players;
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
        var originalNpcs = (NPC[])Main.npc.Clone();
        var originalKillCounts = (int[])NPC.killCount.Clone();
        var originalRandom = Main.rand;
        int originalMode = Main.netMode;
        var grab = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var cultivation = actor.GetModPlayer<XianXiaPlayer>();
        var initialCultivation = cultivation.CaptureSnapshot();
        int InventoryAmount(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        try
        {
            Main.rand = new UnifiedRandom(486);
            bool sawStoneMiss = false;
            int gelTotal = 0, stoneTotal = 0;
            for (int trial = 0; trial < 48; trial++)
            {
                for (int i = 0; i < Main.item.Length; i++)
                    Main.item[i] = new Item { whoAmI = i };
                int npcSlot = NPC.NewNPC(new EntitySource_Misc("StarterSlimeAudit"),
                    (int)actor.Center.X, (int)actor.Center.Y, slimeType);
                if (npcSlot >= Main.maxNPCs)
                    throw new InvalidOperationException("No slot available for the starter slime audit");
                NPC slime = Main.npc[npcSlot];
                if (trial == 0)
                {
                    int lifeBefore = slime.life;
                    actor.ApplyDamageToNPC(slime, 1, 0f, 1, false, DamageClass.Generic);
                    check(slime.active && slime.life < lifeBefore && Main.item.Take(Main.maxItems).All(item => !item.active),
                        "native surviving starter slime takes player damage without dropping materials");
                }
                actor.ApplyDamageToNPC(slime, slime.life + 100, 0f, 1, false, DamageClass.Generic);
                check(!slime.active, "native lethal player hit removes the starter slime");
                int[] dropSlots = Enumerable.Range(0, Main.maxItems)
                    .Where(i => Main.item[i].active && (Main.item[i].type == gelType || Main.item[i].type == stoneType)).ToArray();
                Item[] materialDrops = dropSlots.Select(i => Main.item[i]).ToArray();
                int gel = materialDrops.Where(item => item.type == gelType).Sum(item => item.stack);
                int stones = materialDrops.Where(item => item.type == stoneType).Sum(item => item.stack);
                check(gel is >= 1 and <= 3 && stones is 0 or 1,
                    "native starter slime kill drops the intended gel and optional stone stacks");
                sawStoneMiss |= stones == 0;
                gelTotal += gel;
                stoneTotal += stones;

                Main.netMode = NetmodeID.SinglePlayer;
                foreach (int slot in dropSlots)
                {
                    Item drop = Main.item[slot];
                    drop.position = actor.position;
                    drop.velocity = Vector2.Zero;
                    drop.noGrabDelay = 0;
                    drop.FindOwner(slot);
                }
                grab.Invoke(actor, new object[] { actor.whoAmI });
                check(dropSlots.All(slot => !Main.item[slot].active)
                    && InventoryAmount(gelType) == gelTotal && InventoryAmount(stoneType) == stoneTotal,
                    "native ground pickup clears the resolved slime drops and credits their exact quantities");
                grab.Invoke(actor, new object[] { actor.whoAmI });
                check(InventoryAmount(gelType) == gelTotal && InventoryAmount(stoneType) == stoneTotal,
                    "native repeat ground pickup cannot duplicate starter slime materials");
                Main.netMode = NetmodeID.Server;
                if (sawStoneMiss && gelTotal >= QiDrawingTalisman.SpiritGelCost && stoneTotal >= QiDrawingTalisman.SpiritStoneCost)
                    break;
            }
            check(sawStoneMiss && stoneTotal >= QiDrawingTalisman.SpiritStoneCost,
                "seeded starter slime loot includes stone misses and yields enough stones for the first talisman");
            check(cultivation.CaptureSnapshot() == (initialCultivation with
                { Discovered = true, Revision = initialCultivation.Revision + 1u }),
                "native ground pickup discovers spiritual energy exactly once without advancing cultivation");

            Main.netMode = NetmodeID.SinglePlayer;
            int talismanType = ModContent.ItemType<QiDrawingTalisman>();
            Recipe.FindRecipes();
            var recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(entry => entry.createItem.type == talismanType);
            check(recipe != null, "native starter slime materials unlock the talisman recipe at the workbench");
            if (recipe == null) return;
            Main.CraftItem(recipe);
            check(Main.mouseItem.type == talismanType && Main.mouseItem.stack == 1
                && InventoryAmount(gelType) == gelTotal - QiDrawingTalisman.SpiritGelCost
                && InventoryAmount(stoneType) == stoneTotal - QiDrawingTalisman.SpiritStoneCost,
                "native talisman crafting spends only the exact materials obtained from starter slime loot");
        }
        finally
        {
            originalItems.CopyTo(Main.item, 0);
            originalNpcs.CopyTo(Main.npc, 0);
            originalKillCounts.CopyTo(NPC.killCount, 0);
            Main.rand = originalRandom;
            Main.netMode = originalMode;
        }
    }
}
