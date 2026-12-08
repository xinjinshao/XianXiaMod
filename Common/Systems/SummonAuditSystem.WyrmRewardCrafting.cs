using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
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
            Item restoredPill = ItemIO.Load(ItemIO.Save(craftedPill));
            var restoredQuality = restoredPill.GetGlobalItem<PillQualitySystem>();
            check(craftedPill.type == pill && craftedPill.stack == 1 && Main.mouseItem.IsAir
                && quality.Crafted && restoredQuality.Crafted && restoredQuality.Quality == quality.Quality
                && Count(core) == 0 && Count(root) == 0 && Count(slag) == 0
                && Count(stone) == stonesBefore - FoundationPill.CoreRecipeStoneCost,
                "native core recipe consumes exact ingredients and delivers a quality-graded pill that survives item serialization");
            int pillSlot = Array.IndexOf(actor.inventory, craftedPill);
            int condensation = ModContent.ItemType<QiCondensingPill>();
            actor.inventory[EmptySlot()] = new Item(root, QiCondensingPill.GreenwoodRootCost);
            int condensationStones = Count(stone);
            CraftCondensationAtPlacedFurnace(check, actor);
            Item earnedCondensation = CollectOutput();
            int condensationSlot = Array.IndexOf(actor.inventory, earnedCondensation);
            check(earnedCondensation.type == condensation && earnedCondensation.stack == 1
                && earnedCondensation.GetGlobalItem<PillQualitySystem>().Crafted && Count(root) == 0
                && Count(stone) == condensationStones - QiCondensingPill.SpiritStoneCost,
                "native condensation recipe spends exactly the registered roots and stones and yields a graded pill");
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var cultivation = actor.GetModPlayer<XianXiaPlayer>();
            actor.selectedItem = condensationSlot;
            cultivation.ProgressionItemCooldown = 0;
            check(cultivation.cultivationStage == CultivationStage.QiAwakening,
                "native character still holds the realm reached with the artificial vein talisman");
            CultivationItemTransactions.HandleRequest(actor, condensationSlot, condensation);
            check(actor.inventory[condensationSlot].IsAir && cultivation.cultivationStage == CultivationStage.QiCondensation
                && cultivation.tribulationTimer == 0 && actor.inventory[pillSlot] == craftedPill,
                "native server consumes the earned pill to reach condensation while retaining the later foundation pill");
            AuditCraftedFoundationUse(check, actor, pillSlot, restoredPill);
        }
        finally
        {
            Main.netMode = oldMode;
            Main.myPlayer = oldLocal;
        }
    }

    private static void CraftCondensationAtPlacedFurnace(Action<bool, string> check, Player actor)
    {
        int furnace = ModContent.TileType<EarthClayFurnaceTile>();
        int furnaceItem = ModContent.ItemType<EarthClayFurnace>();
        int pill = ModContent.ItemType<QiCondensingPill>();
        Recipe recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => !entry.Disabled && entry.createItem.type == pill);
        TileObjectData data = TileObjectData.GetTileData(furnace, 0);
        int x = Main.maxTilesX / 2, y = 55;
        int left = x - data.Origin.X, top = y - data.Origin.Y;
        var tiles = new AuditTileSnapshot[data.Width + 4, data.Height + 4];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[left + dx - 2, top + dy - 2]);
        Vector2 originalCenter = actor.Center;
        var originalAdjacency = (bool[])actor.adjTile.Clone();

        bool Available()
        {
            Recipe.FindRecipes();
            return Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
        }

        void Place()
        {
            int slot = Array.FindIndex(actor.inventory, item => item.type == furnaceItem && item.stack == 1);
            check(slot >= 0, "native starter carries a clay furnace before placement");
            WorldGen.PlaceObject(x, y, actor.inventory[slot].createTile);
            actor.AdjTiles();
            check(actor.adjTile[furnace]
                && Enumerable.Range(0, data.Width).All(dx => Enumerable.Range(0, data.Height).All(dy =>
                    Main.tile[left + dx, top + dy].HasTile && Main.tile[left + dx, top + dy].TileType == furnace)),
                "native clay furnace placement creates the complete footprint and enables adjacency");
            actor.inventory[slot].TurnToAir();
        }

        try
        {
            int slot = Array.FindIndex(actor.inventory, 0, 50, item => item.IsAir);
            actor.inventory[slot] = CraftArenaStationItem(check, actor, furnaceItem);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx - 2, top + dy - 2].ClearEverything();
            for (int dx = 0; dx < data.Width; dx++)
            {
                Tile support = Main.tile[left + dx, top + data.Height];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            actor.Center = new Vector2(x * 16 + 8, y * 16 - 32);
            actor.AdjTiles();
            check(!Available(), "native earned stones and roots cannot craft condensation before placing the furnace");
            Place();
            check(Available(), "native placed clay furnace enables condensation crafting with the earned stones");
            AuditPlacedItemRecovery(check, actor, x, y, furnaceItem);
            actor.AdjTiles();
            check(!actor.adjTile[furnace] && !Available(), "native furnace removal revokes condensation crafting");
            Place();
            check(Available(), "native placing the recovered furnace restores condensation crafting");
            Main.CraftItem(recipe);
        }
        finally
        {
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy].Restore(Main.tile[left + dx - 2, top + dy - 2]);
            actor.Center = originalCenter;
            originalAdjacency.CopyTo(actor.adjTile, 0);
        }
    }

    private static void AuditCraftedFoundationUse(Action<bool, string> check, Player actor, int slot, Item pill)
    {
        const string requiredTrial = "tribulation_cloud_avatar";
        Main.netMode = NetmodeID.Server;
        Main.myPlayer = Main.maxPlayers;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        state.spiritualEnergy = 0;
        actor.ClearBuff(BuffID.Regeneration);
        actor.selectedItem = slot;
        actor.inventory[slot] = pill;
        int type = pill.type;
        var grade = PillQualitySystem.GetQuality(pill);
        var before = state.CaptureSnapshot();

        DownedBossSystem.DownedBosses.Remove(requiredTrial);
        state.ProgressionItemCooldown = 0;
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        check(state.CaptureSnapshot() == before && actor.inventory[slot] == pill && pill.stack == 1
            && PillQualitySystem.GetQuality(pill) == grade && !actor.HasBuff(BuffID.Regeneration),
            "native authority preserves the actual crafted pill and its quality when the prerequisite trial is missing");

        DownedBossSystem.DownedBosses.Add(requiredTrial);
        state.ProgressionItemCooldown = 0;
        int maxEnergy = XianXiaPlayer.GetMaxSpiritualEnergy(CultivationStage.Foundation);
        int expectedEnergy = Math.Min(maxEnergy, PillQualityRules.Scale(maxEnergy / 3, grade) + PillQualityRules.BonusEnergy(grade));
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        int regen = actor.FindBuffIndex(BuffID.Regeneration);
        check(actor.inventory[slot].IsAir && state.cultivationStage == CultivationStage.Foundation
            && state.tribulationKind == XianXiaPlayer.TribulationKind.Minor && state.tribulationTimer > 0
            && state.spiritualEnergy == expectedEnergy
            && (regen < 0 ? 0 : actor.buffTime[regen]) == PillQualityRules.RegenerationTicks(grade),
            "native authority spends one crafted pill and applies its saved quality and Foundation tribulation");

        var after = state.CaptureSnapshot();
        state.ProgressionItemCooldown = 0;
        CultivationItemTransactions.HandleRequest(actor, slot, type);
        check(actor.inventory[slot].IsAir && state.CaptureSnapshot() == after,
            "native replay against the emptied slot cannot repeat the crafted breakthrough");
        AuditCraftedFoundationTrial(check, state);
    }
}
