using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static int AuditStarAbyssCrystalSource(Action<bool, string> check, Player actor, int crystalType)
    {
        const string furnaceGolem = "black_furnace_iron_golem";
        bool wasDay = Main.dayTime, furnaceWasDowned = DownedBossSystem.DownedBosses.Contains(furnaceGolem);
        int difficulty = Main.GameMode, localPlayer = Main.myPlayer, netMode = Main.netMode;
        Vector2 previousCenter = actor.Center;
        var savedTiles = new List<(int X, int Y, AuditTileSnapshot Original)>();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            if (!Main.getGoodWorld && !Main.zenithWorld)
                Main.GameMode = GameModeID.Normal;
            bool bagDifficulty = Main.expertMode;
            Main.dayTime = false;
            DownedBossSystem.DownedBosses.Add(furnaceGolem);
            int x = Main.spawnTileX, y = Main.spawnTileY;
            ushort tileType = (ushort)ModContent.TileType<StarAbyssConstructedTile>();
            for (int column = x + 4; column < x + 18; column++)
                for (int row = y + 4; row < y + 14; row++)
                {
                    Tile tile = Main.tile[column, row];
                    savedTiles.Add((column, row, AuditTileSnapshot.Capture(tile)));
                    tile.ClearEverything();
                    tile.TileType = tileType;
                    tile.HasTile = true;
                }
            actor.Center = new Vector2(x * 16, y * 16 - 32);
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<StarAbyssRiftBiome>(), "native constructed Star Abyss qualifies the reloaded character's summon site");

            int summonType = ModContent.ItemType<SummonStarAbyssMembrane>();
            int bossType = ModContent.GetInstance<SummonStarAbyssMembrane>().BossType;
            int summonSlot = AuditStarAbyssSummonCrafting(check, actor, crystalType, summonType);
            actor.selectedItem = summonSlot;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, summonSlot, summonType);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == bossType).ToArray();
            check(actor.inventory[summonSlot].IsAir && bosses.Length == 1,
                "native nighttime Star Abyss request consumes one summon and creates its registered boss");
            NPC boss = bosses.Single();
            boss.life = 1;
            if (bagDifficulty)
            {
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
            }
            actor.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains("abyssal_star_womb"),
                "native Star Abyss boss defeat establishes its real progression flag");
            if (bagDifficulty)
            {
                int bagType = ModContent.ItemType<Content.Items.TreasureBags.AbyssalStarWombBag>();
                Item[] rewards = Main.item.Where(item => item.active && !existingItems.Contains(item)).ToArray();
                Item[] bags = rewards.Where(item => item.type == bagType).ToArray();
                check(bags.Length == 1 && bags[0].stack == 1 && rewards.All(item => item.type != crystalType),
                    "native Star Abyss defeat in the loaded special seed gives one bag and no duplicate direct crystals");
                check(actor.GetItem(actor.whoAmI, bags[0].Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded character picks up the actual Star Abyss boss bag");
                bags[0].TurnToAir();
                int bagSlot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == bagType && item.stack == 1);
                check(bagSlot >= 0, "native reloaded character has one Star Abyss boss bag to open");
                actor.OpenBossBag(bagType);
                actor.inventory[bagSlot].TurnToAir();
            }
            Item[] crystals = Main.item.Where(item => item.active && !existingItems.Contains(item) && item.type == crystalType).ToArray();
            int amount = crystals.Sum(item => item.stack);
            check(amount > 0, "native Star Abyss defeat yields crystals through the expected reward path");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            int beforePickup = actor.inventory.Take(58).Where(item => item.type == crystalType).Sum(item => item.stack);
            foreach (Item drop in crystals)
            {
                Item overflow = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(overflow.IsAir, "native inventory accepts the Star Abyss crystal reward");
                drop.TurnToAir();
            }
            int total = actor.inventory.Take(58).Where(item => item.type == crystalType).Sum(item => item.stack);
            check(total == beforePickup + amount, "native first Star Abyss boss crystals add to any unspent pre-boss crystals");
            return total;
        }
        finally
        {
            foreach (var cell in savedTiles) cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            actor.Center = previousCenter;
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            Main.GameMode = difficulty;
            Main.myPlayer = localPlayer;
            Main.netMode = netMode;
            Main.dayTime = wasDay;
            if (!furnaceWasDowned) DownedBossSystem.DownedBosses.Remove(furnaceGolem);
        }
    }

    private static int AuditStarAbyssSummonCrafting(Action<bool, string> check, Player actor, int crystal, int summon)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        int membrane = ModContent.ItemType<StarAbyssMembrane>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int collected = 0;
        int Amount(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int CraftToInventory(int type)
        {
            Recipe.FindRecipes();
            var recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(entry => entry.createItem.type == type);
            check(recipe != null, "native pre-boss Star Abyss recipe is available with its collected ingredients");
            Main.CraftItem(recipe!);
            int slot = Array.FindIndex(actor.inventory, 0, 10, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, slot);
            check(actor.inventory[slot].type == type && actor.inventory[slot].stack == 1 && Main.mouseItem.IsAir,
                "native Star Abyss crafting delivers one requested ingredient or summon to the hotbar");
            return slot;
        }
        try
        {
            var enemy = ModContent.GetInstance<StarEclipsedCultivator>();
            check(!DownedBossSystem.DownedBosses.Contains("abyssal_star_womb")
                && enemy.SpawnChance(new NPCSpawnInfo { Player = actor }) > 0f,
                "native artificial Star Abyss offers a crystal-dropping enemy before the boss is defeated");
            for (int attempt = 0; attempt < 32 && collected < 4; attempt++)
            {
                var priorItems = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("StarAbyssIngredientAudit"),
                    (int)actor.Center.X, (int)actor.Center.Y, enemy.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the Star Abyss ingredient audit");
                var npc = Main.npc[slot];
                actor.ApplyDamageToNPC(npc, npc.life + 100, 0f, 1, false, DamageClass.Generic);
                check(!npc.active, "native starter Star Abyss enemy dies through player damage");
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
                foreach (Item drop in Main.item.Where(item => item.active && item.type == crystal && !priorItems.Contains(item)))
                {
                    collected += drop.stack;
                    Item remaining = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                    check(remaining.IsAir, "native inventory accepts a pre-boss enemy crystal drop");
                    drop.TurnToAir();
                }
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            check(collected >= 4 && Amount(crystal) == collected, "native pre-boss kills supply enough crystals for the membrane");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            int stoneBudget = Math.Max(25, Amount(stone));
            if (Amount(stone) < stoneBudget)
                actor.inventory[Array.FindIndex(actor.inventory, item => item.IsAir)] = new Item(stone, stoneBudget - Amount(stone));
            actor.adjTile[TileID.WorkBenches] = true;
            CraftToInventory(membrane);
            check(Amount(crystal) == collected - 4 && Amount(stone) == stoneBudget - 3 && Amount(membrane) == 1,
                "native membrane crafting consumes four pre-boss crystals and three stones");
            actor.adjTile[TileID.DemonAltar] = true;
            int summonSlot = CraftToInventory(summon);
            check(Amount(membrane) == 0 && Amount(stone) == stoneBudget - 25,
                "native altar crafting consumes the actual membrane and twenty-two stones");
            return summonSlot;
        }
        finally
        {
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
