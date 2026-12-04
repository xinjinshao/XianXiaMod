using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;
using XianXia.Common.Players;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditStarterSlimeLoot(Action<bool, string> check, Player actor, int slimeType)
    {
        const int incenseStones = 8, incenseGel = 6;
        int gelType = ModContent.ItemType<SpiritGel>();
        int stoneType = ModContent.ItemType<LowGradeSpiritStone>();
        var originalItems = (Item[])Main.item.Clone();
        var originalNpcs = (NPC[])Main.npc.Clone();
        var originalKillCounts = (int[])NPC.killCount.Clone();
        var originalClient = Netplay.Clients[actor.whoAmI];
        var originalRandom = Main.rand;
        int originalMode = Main.netMode, originalLocal = Main.myPlayer;
        Vector2 originalCenter = actor.Center;
        var grab = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var cultivation = actor.GetModPlayer<XianXiaPlayer>();
        var initialCultivation = cultivation.CaptureSnapshot();
        int InventoryAmount(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        Recipe FindAvailableRecipe(int type)
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(entry => entry.createItem.type == type);
        }
        try
        {
            Main.rand = new UnifiedRandom(486);
            bool sawStoneMiss = false;
            int gelTotal = 0, stoneTotal = 0;
            for (int trial = 0; trial < 96; trial++)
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
                if (sawStoneMiss && gelTotal >= QiDrawingTalisman.SpiritGelCost + incenseGel
                    && stoneTotal >= QiDrawingTalisman.SpiritStoneCost + incenseStones)
                    break;
            }
            check(sawStoneMiss && stoneTotal >= QiDrawingTalisman.SpiritStoneCost + incenseStones,
                "seeded starter slime kills include stone misses and fund both starter recipes");
            check(cultivation.CaptureSnapshot() == (initialCultivation with
                { Discovered = true, Revision = initialCultivation.Revision + 1u }),
                "native ground pickup discovers spiritual energy exactly once without advancing cultivation");

            Main.netMode = NetmodeID.SinglePlayer;
            int talismanType = ModContent.ItemType<QiDrawingTalisman>();
            var recipe = FindAvailableRecipe(talismanType);
            check(recipe != null, "native starter slime materials unlock the talisman recipe at the workbench");
            if (recipe == null) return;
            Main.CraftItem(recipe);
            check(Main.mouseItem.type == talismanType && Main.mouseItem.stack == 1
                && InventoryAmount(gelType) == gelTotal - QiDrawingTalisman.SpiritGelCost
                && InventoryAmount(stoneType) == stoneTotal - QiDrawingTalisman.SpiritStoneCost,
                "native talisman crafting spends only the exact materials obtained from starter slime loot");
            int openSlot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, openSlot);
            check(Main.mouseItem.IsAir && actor.inventory[openSlot].type == talismanType,
                "native starter talisman is collected before crafting the boss incense");

            var incenseRecipe = FindAvailableRecipe(ModContent.ItemType<SpiritVeinIncense>());
            check(incenseRecipe != null, "native starter slime materials also unlock the first boss incense at the workbench");
            if (incenseRecipe == null) return;
            Main.CraftItem(incenseRecipe);
            check(Main.mouseItem.ModItem is SpiritVeinIncense && Main.mouseItem.stack == 1
                && InventoryAmount(gelType) == gelTotal - QiDrawingTalisman.SpiritGelCost - incenseGel
                && InventoryAmount(stoneType) == stoneTotal - QiDrawingTalisman.SpiritStoneCost - incenseStones,
                "native incense crafting yields one summon and spends exactly eight stones and six gel");

            if (Main.mouseItem.ModItem is not SpiritVeinIncense incense) return;
            int incenseSlot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, incenseSlot);
            actor.selectedItem = incenseSlot;
            actor.Center = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 32);
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var socket = new AuditOutputSocket(true);
            Netplay.Clients[actor.whoAmI] = new RemoteClient { Id = actor.whoAmI, Socket = socket, State = 10, IsActive = true };
            int bossType = incense.BossType, incenseType = incense.Type;
            check(cultivation.TryInitializeNetwork(cultivation.CaptureSnapshot()) && !NPC.AnyNPCs(bossType),
                "native first boss summon starts from a joined character and a world without a live wyrm");
            BossSummonTransactions.HandleRequest(actor, incenseSlot, incenseType);
            check(actor.inventory[incenseSlot].IsAir && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native crafted incense summons one first wyrm and is consumed by the server");

            actor.inventory[incenseSlot] = new Item(incenseType);
            cultivation.BossSummonCooldown = 0;
            using var probe = incense.Mod.GetPacket();
            int messageOffset = (int)probe.BaseStream.Position;
            int beforeDuplicate = socket.Sent.Count;
            BossSummonTransactions.HandleRequest(actor, incenseSlot, incenseType);
            check(actor.inventory[incenseSlot].type == incenseType && actor.inventory[incenseSlot].stack == 1
                && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native server rejects a duplicate wyrm and preserves the second incense");
            var rejection = socket.Sent.Skip(beforeDuplicate)
                .Where(packet => packet.Length > messageOffset && packet[messageOffset] == 7).ToArray();
            check(rejection.Length == 1, "native duplicate summon returns exactly one rejection to the requester");
            if (rejection.Length == 1)
            {
                using var reader = new BinaryReader(new MemoryStream(rejection[0][(messageOffset + 1)..]));
                check(NetworkText.Deserialize(reader).ToString() == Language.GetTextValue("Mods.XianXia.Progression.BossAlreadyPresent"),
                    "native duplicate rejection carries the same active-trial reason as the local check");
            }
            AuditSummonedStarterWyrm(check, actor, Main.npc.Single(npc => npc.active && npc.type == bossType));
        }
        finally
        {
            originalItems.CopyTo(Main.item, 0);
            originalNpcs.CopyTo(Main.npc, 0);
            originalKillCounts.CopyTo(NPC.killCount, 0);
            Netplay.Clients[actor.whoAmI] = originalClient;
            Main.rand = originalRandom;
            Main.netMode = originalMode;
            Main.myPlayer = originalLocal;
            actor.Center = originalCenter;
        }
    }
}
