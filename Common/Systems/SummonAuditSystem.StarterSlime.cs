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
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using XianXia.Common.Players;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Guides;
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
        int otherSlot = actor.whoAmI == 0 ? 1 : 0;
        var originalOtherClient = Netplay.Clients[otherSlot];
        var originalOtherPlayer = Main.player[otherSlot];
        var originalRandom = Main.rand;
        var progress = ModContent.GetInstance<DownedBossSystem>();
        var savedProgress = new TagCompound();
        progress.SaveWorldData(savedProgress);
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
            int kills = 0;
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
                    $"native starter slime kill drops the intended gel and optional stone stacks: kill={trial + 1}; gel={gel}; stones={stones}");
                kills++;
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
            check(sawStoneMiss && gelTotal >= QiDrawingTalisman.SpiritGelCost + incenseGel
                && stoneTotal >= QiDrawingTalisman.SpiritStoneCost + incenseStones,
                $"seeded starter slime kills include stone misses and fund both starter recipes: kills={kills}; gel={gelTotal}; stones={stoneTotal}");
            check(cultivation.CaptureSnapshot() == (initialCultivation with
                { Discovered = true, Revision = initialCultivation.Revision + 1u }),
                "native ground pickup discovers spiritual energy exactly once without advancing cultivation");
            AuditStarterSlimeSeededDeaths(check, actor, slimeType, gelType, stoneType);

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

            int incenseRecipeType = ModContent.ItemType<SpiritVeinIncense>();
            var shopper = new Player { whoAmI = actor.whoAmI };
            shopper.inventory[0] = new Item(stoneType, incenseStones);
            shopper.inventory[1] = new Item(gelType, incenseGel - 1);
            string materialHint = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.RecipeIngredientFromCursor")
                .Format(Lang.GetItemNameValue(gelType), Lang.GetItemNameValue(incenseRecipeType));
            try
            {
                Main.mouseItem = new Item(gelType);
                check(SectLedger.RecipeGuidance(incenseRecipeType, shopper).Contains(materialHint)
                    && shopper.inventory[1].stack == incenseGel - 1 && Main.mouseItem.stack == 1,
                    "native incense guide identifies the last missing gel on the cursor without moving it");
                shopper.inventory[0].stack--;
                check(!SectLedger.RecipeGuidance(incenseRecipeType, shopper).Contains(materialHint),
                    "native incense guide preserves source hints while another ingredient is still short");
                shopper.inventory[0].stack++;
                shopper.inventory[1].stack++;
                check(!SectLedger.RecipeGuidance(incenseRecipeType, shopper).Contains(materialHint),
                    "native incense guide does not require cursor gel when the recipe is already funded");
            }
            finally
            {
                Main.mouseItem = new Item();
            }

            var incenseRecipe = FindAvailableRecipe(incenseRecipeType);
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
            void DeliverRequest(Player sender, byte opcode, int slot, int type)
            {
                using var payload = new MemoryStream();
                using var writer = new BinaryWriter(payload);
                writer.Write(opcode);
                writer.Write((byte)slot);
                writer.Write(type);
                payload.Position = 0;
                using var reader = new BinaryReader(payload);
                incense.Mod.HandlePacket(reader, sender.whoAmI);
            }
            void DeliverSummon(Player sender, int slot) => DeliverRequest(sender, 6, slot, incenseType);

            var beforeAwakening = cultivation.CaptureSnapshot();
            DeliverRequest(actor, 5, openSlot, talismanType);
            check(cultivation.CaptureSnapshot() == beforeAwakening && actor.inventory[openSlot].type == talismanType,
                "native starter awakening refuses the earned talisman until the actor holds it");
            actor.selectedItem = openSlot;
            DeliverRequest(actor, 5, openSlot, talismanType);
            check(actor.inventory[openSlot].IsAir && cultivation.cultivationStage == CultivationStage.QiAwakening
                && cultivation.spiritualEnergy == Math.Min(40, beforeAwakening.Energy + 30)
                && actor.inventory[incenseSlot].type == incenseType && actor.inventory[incenseSlot].stack == 1,
                "native server consumes the talisman earned from the artificial vein and awakens before the first boss summon");
            var awakened = cultivation.CaptureSnapshot();
            cultivation.ProgressionItemCooldown = 0;
            DeliverRequest(actor, 5, openSlot, talismanType);
            check(actor.inventory[openSlot].IsAir && cultivation.CaptureSnapshot() == awakened,
                "native replay cannot consume the incense or grant another awakening after the talisman is spent");
            actor.selectedItem = incenseSlot;

            if (DownedBossSystem.DownedSpiritVeinWyrm)
            {
                string condensing = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.QiCondensation").Value;
                check(SectLedger.GetNextGuidance(actor).Contains(condensing),
                    "native ledger guides an awakened player to condensation when the loaded world has already defeated the wyrm");
            }
            DownedBossSystem.DownedBosses.Remove("spirit_vein_wyrm");
            DownedBossSystem.DownedSpiritVeinWyrm = false;
            var ledger = ModContent.GetInstance<SectLedger>();
            string summonName = Lang.GetItemNameValue(incenseType);
            string cursorHint = ledger.GetLocalization("Guidance.SummonFromCursor").Format(summonName);
            string carriedHint = ledger.GetLocalization("Guidance.CarriedSummon").Format(summonName);
            string moveHint = ledger.GetLocalization("Guidance.MoveCarriedSummon").Format(summonName);
            var previousContext = (Main.netMode, Main.myPlayer, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem);
            Item savedIncense = actor.inventory[incenseSlot];
            const int lastHotbarSlot = 9, firstBagSlot = 10;
            Item previousHotbar = actor.inventory[lastHotbarSlot], previousBag = actor.inventory[firstBagSlot];
            try
            {
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
                Main.mouseItem = new Item();
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, incenseSlot);
                string cursorGuide = SectLedger.GetNextGuidance(actor);
                bool cursorTransfer = cursorGuide.Contains(cursorHint) && !cursorGuide.Contains(carriedHint)
                    && !cursorGuide.Contains("[i:XianXia/SpiritVeinIncense]")
                    && Main.mouseItem == savedIncense && actor.inventory[incenseSlot].IsAir;
                const string cursorCheck = "native ledger replaces incense crafting with a cursor transfer action after actual pickup";
                check(cursorTransfer, cursorTransfer ? cursorCheck :
                    $"{cursorCheck} (downed={DownedBossSystem.DownedSpiritVeinWyrm}, slot={incenseSlot}, "
                    + $"slot item={actor.inventory[incenseSlot].type}, cursor={Main.mouseItem.type}, "
                    + $"same cursor item={ReferenceEquals(Main.mouseItem, savedIncense)}, guidance={cursorGuide})");
                Main.netMode = NetmodeID.Server;
                check(!SectLedger.GetNextGuidance(actor).Contains(cursorHint),
                    "native server ledger does not read the local cursor");
                Main.netMode = NetmodeID.SinglePlayer;
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Terraria.UI.ItemSlot.LeftClick(actor.inventory, Terraria.UI.ItemSlot.Context.InventoryItem, incenseSlot);
                check(SectLedger.GetNextGuidance(actor).Contains(incenseSlot < firstBagSlot ? carriedHint : moveHint) && Main.mouseItem.IsAir
                    && actor.inventory[incenseSlot] == savedIncense,
                    "native inventory transfer restores the normal carried summon action");
                actor.inventory[incenseSlot] = new Item();
                actor.inventory[lastHotbarSlot] = new Item();
                actor.inventory[firstBagSlot] = savedIncense;
                string bagGuide = SectLedger.GetNextGuidance(actor);
                check(bagGuide.Contains(moveHint) && !bagGuide.Contains(carriedHint) && actor.inventory[firstBagSlot] == savedIncense,
                    "native ledger asks for a hotbar transfer when the incense is in the first backpack slot");
                actor.inventory[lastHotbarSlot] = savedIncense;
                actor.inventory[firstBagSlot] = new Item(incenseType);
                string hotbarGuide = SectLedger.GetNextGuidance(actor);
                check(hotbarGuide.Contains(carriedHint) && !hotbarGuide.Contains(moveHint),
                    "native ledger recognizes ready incense in the last hotbar slot even with a spare in the backpack");
            }
            finally
            {
                (Main.netMode, Main.myPlayer, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem) = previousContext;
                actor.inventory[lastHotbarSlot] = previousHotbar;
                actor.inventory[firstBagSlot] = previousBag;
                actor.inventory[incenseSlot] = savedIncense;
            }

            using var probe = incense.Mod.GetPacket();
            int messageOffset = (int)probe.BaseStream.Position;
            var beforeCapacity = (NPC[])Main.npc.Clone();
            try
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                    Main.npc[i] = new NPC { active = true, type = NPCID.BlueSlime };
                string capacityReason = Language.GetTextValue("Mods.XianXia.Progression.BossSummonCapacity");
                check(BossSummonTransactions.PreviewEligibilityFailure(actor, incense)?.ToString() == capacityReason
                    && actor.inventory[incenseSlot].stack == 1,
                    "native first summon preview identifies full NPC capacity without spending the incense");
                DeliverSummon(actor, incenseSlot);
                check(actor.inventory[incenseSlot].type == incenseType && actor.inventory[incenseSlot].stack == 1
                    && !NPC.AnyNPCs(bossType), "native full NPC capacity keeps the incense and creates no boss");
                var reply = socket.Sent.Single(packet => packet.Length > messageOffset && packet[messageOffset] == 7);
                using var capacity = new BinaryReader(new MemoryStream(reply[(messageOffset + 1)..]));
                check(NetworkText.Deserialize(capacity).ToString() == capacityReason,
                    "native full NPC capacity sends the specific localized refusal");
            }
            finally
            {
                beforeCapacity.CopyTo(Main.npc, 0);
            }
            cultivation.BossSummonCooldown = 0;
            check(BossSummonTransactions.PreviewEligibilityFailure(actor, incense) == null,
                "native first summon preview clears the capacity warning when slots become available");
            DeliverSummon(actor, incenseSlot);
            check(actor.inventory[incenseSlot].IsAir && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native crafted incense summons one first wyrm and is consumed by the server");
            string activeReason = Language.GetTextValue("Mods.XianXia.Progression.BossAlreadyPresent");
            string activeGuide = SectLedger.GetNextGuidance(actor);
            check(activeGuide.Contains(activeReason) && activeGuide.Contains(Lang.GetNPCNameValue(bossType))
                && !activeGuide.Contains(summonName),
                "native ledger prioritizes fighting the summoned wyrm over crafting another incense");
            actor.inventory[incenseSlot] = new Item(incenseType);
            try
            {
                check(SectLedger.GetNextGuidance(actor) == activeGuide && !activeGuide.Contains(carriedHint)
                    && actor.inventory[incenseSlot].stack == 1,
                    "native ledger keeps the fight objective when a spare incense is carried");
            }
            finally
            {
                actor.inventory[incenseSlot] = new Item();
            }

            var other = new Player { whoAmI = otherSlot, active = true, statLife = 100, selectedItem = 0 };
            other.Center = actor.Center;
            other.inventory[0] = new Item(incenseType);
            Main.player[otherSlot] = other;
            var otherSocket = new AuditOutputSocket(true);
            Netplay.Clients[otherSlot] = new RemoteClient { Id = otherSlot, Socket = otherSocket, State = 10, IsActive = true };
            var otherCultivation = other.GetModPlayer<XianXiaPlayer>();
            check(otherCultivation.TryInitializeNetwork(otherCultivation.CaptureSnapshot()),
                "native competing requester has its own initialized server player");
            int firstPacketsBefore = socket.Sent.Count;
            DeliverSummon(other, 0);
            check(other.inventory[0].type == incenseType && other.inventory[0].stack == 1 && actor.inventory[incenseSlot].IsAir
                && Main.npc.Count(npc => npc.active && npc.type == bossType) == 1,
                "native competing summon preserves only the second requester's unspent incense");
            check(!socket.Sent.Skip(firstPacketsBefore).Any(packet => packet.Length > messageOffset && packet[messageOffset] == 7),
                "native first summoner receives no rejection meant for the second requester");
            var rejection = otherSocket.Sent
                .Where(packet => packet.Length > messageOffset && packet[messageOffset] == 7).ToArray();
            check(rejection.Length == 1, "native duplicate summon returns exactly one rejection to the requester");
            if (rejection.Length == 1)
            {
                using var reader = new BinaryReader(new MemoryStream(rejection[0][(messageOffset + 1)..]));
                check(NetworkText.Deserialize(reader).ToString() == Language.GetTextValue("Mods.XianXia.Progression.BossAlreadyPresent"),
                    "native duplicate rejection carries the same active-trial reason as the local check");
            }
            Main.player[otherSlot] = originalOtherPlayer;
            Netplay.Clients[otherSlot] = originalOtherClient;
            AuditSummonedStarterWyrm(check, actor, Main.npc.Single(npc => npc.active && npc.type == bossType));
        }
        finally
        {
            originalItems.CopyTo(Main.item, 0);
            originalNpcs.CopyTo(Main.npc, 0);
            originalKillCounts.CopyTo(NPC.killCount, 0);
            progress.LoadWorldData(savedProgress);
            Netplay.Clients[actor.whoAmI] = originalClient;
            Main.player[otherSlot] = originalOtherPlayer;
            Netplay.Clients[otherSlot] = originalOtherClient;
            Main.rand = originalRandom;
            Main.netMode = originalMode;
            Main.myPlayer = originalLocal;
            actor.Center = originalCenter;
        }
    }

    private static void AuditStarterSlimeSeededDeaths(Action<bool, string> check, Player actor, int slimeType, int gelType, int stoneType)
    {
        var items = (Item[])Main.item.Clone();
        var npcs = (NPC[])Main.npc.Clone();
        var kills = (int[])NPC.killCount.Clone();
        UnifiedRandom random = Main.rand;
        try
        {
            for (int seed = 486; seed < 502; seed++)
            {
                for (int i = 0; i < Main.item.Length; i++)
                    Main.item[i] = new Item { whoAmI = i };
                Main.rand = new UnifiedRandom(seed);
                int slot = NPC.NewNPC(new EntitySource_Misc("StarterSlimeSeededDeathAudit"),
                    (int)actor.Center.X, (int)actor.Center.Y, slimeType);
                check(slot < Main.maxNPCs, $"native seeded starter slime has a slot: seed={seed}");
                NPC slime = Main.npc[slot];
                Main.rand = new UnifiedRandom(seed);
                actor.ApplyDamageToNPC(slime, slime.life + 100, 0f, 1, false, DamageClass.Generic);
                int gel = Main.item.Where(item => item.active && item.type == gelType).Sum(item => item.stack);
                int stones = Main.item.Where(item => item.active && item.type == stoneType).Sum(item => item.stack);
                check(!slime.active && gel is >= 1 and <= 3 && stones is 0 or 1,
                    $"native seeded lethal starter slime drop: seed={seed}; gel={gel}; stones={stones}");
            }
        }
        finally
        {
            items.CopyTo(Main.item, 0);
            npcs.CopyTo(Main.npc, 0);
            kills.CopyTo(NPC.killCount, 0);
            Main.rand = random;
        }
    }
}
