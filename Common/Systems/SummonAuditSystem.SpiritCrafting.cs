using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSpiritCrafting(Action<bool, string> check)
    {
        int stones = ModContent.ItemType<LowGradeSpiritStone>();
        var cases = new (int Item, int Station, (int Type, int Stack)[] Materials)[]
        {
            (ModContent.ItemType<SmallArtifactPendant>(), ModContent.TileType<ArtifactForgeTile>(),
                new[] { (stones, 8), (ItemID.FallenStar, 3) }),
            (ModContent.ItemType<FurnaceAshSpiritContract>(), ModContent.TileType<ArtifactForgeTile>(),
                new[] { (ModContent.ItemType<OldFurnaceEmber>(), 2), (ModContent.ItemType<FurnaceSlagIron>(), 8), (stones, 12) }),
            (ModContent.ItemType<StarAbyssLarvaContract>(), ModContent.TileType<StarPatternCauldronTile>(),
                new[] { (ModContent.ItemType<StarCalamityCore>(), 1), (ModContent.ItemType<StarAbyssMembrane>(), 8), (stones, 16) }),
            (ModContent.ItemType<NascentSoulCloneTalisman>(), ModContent.TileType<SectTrialAltarTile>(),
                new[] { (ModContent.ItemType<BrokenSwordIntent>(), 8), (ModContent.ItemType<TornScrollPage>(), 12), (stones, 20) }),
            (ModContent.ItemType<CelestialPuppetToken>(), ModContent.TileType<HeavenFireFurnaceTile>(),
                new[] { (ModContent.ItemType<HeavenTabletSeal>(), 1), (ModContent.ItemType<HeavenDaoFragment>(), 12), (stones, 24) }),
            (ModContent.ItemType<ArchivedImmortalSoulContract>(), ModContent.TileType<DaoSeveringAltarTile>(),
                new[] { (ModContent.ItemType<Moonbone>(), 20), (ModContent.ItemType<ArchiveRemnantLight>(), 8), (stones, 36) })
        };

        int x = Main.maxTilesX / 2;
        const int y = 30;
        var tiles = new AuditTileSnapshot[12, 10];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 4, y + dy - 7]);

        Player previousPlayer = Main.player[0];
        var context = (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseItem, Main.rand);
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var recipeState = (Main.numAvailableRecipes, Main.focusRecipe, Main.stackSplit);
        var available = (int[])Main.availableRecipe.Clone();
        try
        {
            var actor = new Player { whoAmI = 0, active = true, maxMinions = 2, Center = new Vector2(x * 16, y * 16) };
            Main.player[0] = actor;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.showItemText = false;
            Main.rand = new Terraria.Utilities.UnifiedRandom(2710);
            for (int kind = 0; kind < cases.Length; kind++)
            {
                var entry = cases[kind];
                string name = new Item(entry.Item).ModItem.Name;
                Recipe[] matches = Main.recipe.Take(Recipe.numRecipes)
                    .Where(recipe => !recipe.Disabled && recipe.createItem.type == entry.Item).ToArray();
                check(matches.Length == 1, $"native {name} has one enabled recipe");
                if (matches.Length != 1) continue;
                Recipe recipe = matches[0];
                check(recipe.requiredTile.SequenceEqual(new[] { entry.Station })
                    && recipe.requiredItem.OrderBy(item => item.type).Select(item => (item.type, item.stack))
                        .SequenceEqual(entry.Materials.OrderBy(material => material.Type)),
                    $"native {name} registers its expected station and material amounts");

                bool IsAvailable()
                {
                    Recipe.FindRecipes();
                    return Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0;
                }

                for (int dx = 0; dx < tiles.GetLength(0); dx++)
                for (int dy = 0; dy < tiles.GetLength(1); dy++)
                    Main.tile[x + dx - 4, y + dy - 7].ClearEverything();
                Main.mouseItem = new Item();
                Main.stackSplit = 0;
                for (int slot = 0; slot < entry.Materials.Length; slot++)
                    actor.inventory[slot] = new Item(entry.Materials[slot].Type, entry.Materials[slot].Stack);

                SetWorldProgress(kind);
                actor.AdjTiles();
                check(!IsAvailable(), $"native {name} is unavailable without its station");

                TileObjectData data = TileObjectData.GetTileData(entry.Station, 0);
                for (int dx = 0; dx < data.Width; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
                bool placed = WorldGen.PlaceObject(x + data.Origin.X, y, entry.Station);
                actor.AdjTiles();
                check(placed && actor.adjTile[entry.Station] && IsAvailable(),
                    $"native {name} is available at the placed station with exact materials");

                if (kind >= 2)
                {
                    SetWorldProgress(kind - 1);
                    check(!IsAvailable(), $"native {name} is unavailable before its world progress condition");
                    SetWorldProgress(kind);
                }
                for (int slot = 0; slot < entry.Materials.Length; slot++)
                {
                    actor.inventory[slot].stack--;
                    check(!IsAvailable(), $"native {name} rejects a one-unit deficit in ingredient {slot}");
                    actor.inventory[slot].stack++;
                }
                actor.inventory[0].stack++;
                bool ready = IsAvailable();
                check(ready, $"native {name} remains craftable with one surplus material");
                if (!ready) continue;
                Main.CraftItem(recipe);
                check(actor.inventory[0].type == entry.Materials[0].Type && actor.inventory[0].stack == 1
                    && actor.inventory.Skip(1).Take(entry.Materials.Length - 1).All(item => item.IsAir),
                    $"native {name} craft consumes exact materials and preserves surplus");
                check(Main.mouseItem.type == entry.Item && Main.mouseItem.stack == 1
                    && Main.mouseItem.ModItem.CanUseItem(actor), $"native {name} craft yields one usable spirit item");
            }

            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[x + dx - 4, y + dy - 7].ClearEverything();
            SetWorldProgress(0);
            AuditEarnedFurnaceContract(check, actor, x, y, stones);
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseItem, Main.rand) = context;
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            (Main.numAvailableRecipes, Main.focusRecipe, Main.stackSplit) = recipeState;
            available.CopyTo(Main.availableRecipe, 0);
            Main.player[0] = previousPlayer;
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                tiles[dx, dy].Restore(Main.tile[x + dx - 4, y + dy - 7]);
        }

        static void SetWorldProgress(int level) =>
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) =
            (level >= 2, level >= 3, level >= 4, level >= 5);
    }

    private static void AuditEarnedFurnaceContract(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int slag = ModContent.ItemType<FurnaceSlagIron>();
        int ember = ModContent.ItemType<OldFurnaceEmber>();
        int contract = ModContent.ItemType<FurnaceAshSpiritContract>();
        int bossType = ModContent.NPCType<BlackFurnaceIronGolem>();
        int bagType = ModContent.ItemType<BlackFurnaceIronGolemBag>();
        const string bossId = "black_furnace_iron_golem";
        var world = ModContent.GetInstance<DownedBossSystem>();
        var progression = new TagCompound();
        world.SaveWorldData(progression);
        var context = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.combatText, Main.mouseLeft, Main.mouseLeftRelease);
        var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        var killCounts = (int[])NPC.killCount.Clone();

        try
        {
            Main.getGoodWorld = Main.zenithWorld = false;
            Main.combatText = context.combatText.Select(_ => new CombatText { active = true }).ToArray();
            for (int dx = -2; dx <= 1; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
            bool bench = WorldGen.PlaceObject(x - 2, y, TileID.WorkBenches);
            bool forge = WorldGen.PlaceObject(x, y, ModContent.TileType<ArtifactForgeTile>());
            actor.AdjTiles();
            check(bench && forge && actor.adjTile[TileID.WorkBenches] && actor.adjTile[ModContent.TileType<ArtifactForgeTile>()],
                "native earned furnace crafting reaches the placed workbench and artifact forge");

            foreach (int mode in new[] { GameModeID.Normal, GameModeID.Expert, GameModeID.Master })
            {
                Main.GameMode = mode;
                DownedBossSystem.DownedBosses.Remove(bossId);
                Main.mouseItem = new Item();
                Main.stackSplit = 0;
                for (int slot = 0; slot < actor.inventory.Length; slot++) actor.inventory[slot] = new Item();
                int Count(int type) => actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);

                for (int defeat = 0; defeat < 3 && (Count(stones) < 18 || Count(slag) < 16); defeat++)
                {
                    int slot = NPC.NewNPC(actor.GetSource_FromThis(), x * 16 + 200, y * 16, bossType);
                    check(slot < Main.maxNPCs && Main.npc[slot].active, $"native furnace reward encounter starts in mode {mode}");
                    NPC boss = Main.npc[slot];
                    boss.target = actor.whoAmI;
                    AuditDefeatForProgressionLoot(check, actor, boss, existingItems, bagType, slag, stones);
                    check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                        $"native furnace reward encounter ends in a registered defeat in mode {mode}");
                    foreach (Item drop in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                    {
                        if (drop.type == slag || drop.type == stones)
                            check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                                $"native furnace reward enters the character inventory in mode {mode}");
                        drop.TurnToAir();
                    }
                }

                int beforeSlag = Count(slag), beforeStones = Count(stones);
                check(beforeSlag >= 16 && beforeStones >= 18 && Count(ember) == 0 && Count(contract) == 0,
                    $"native furnace defeats fund the full chain without granted materials in mode {mode}");
                CraftProgressionAuditItem(check, actor, ember);
                CraftProgressionAuditItem(check, actor, ember);
                int contractSlot = CraftProgressionAuditItem(check, actor, contract);
                check(Count(slag) == beforeSlag - 16 && Count(stones) == beforeStones - 18 && Count(ember) == 0
                    && actor.inventory[contractSlot].ModItem.CanUseItem(actor),
                    $"native earned furnace contract consumes both embers and the exact total materials in mode {mode}");
            }
        }
        finally
        {
            (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.combatText, Main.mouseLeft, Main.mouseLeftRelease) = context;
            foreach (NPC npc in Main.ActiveNPCs)
                if (!existingNpcs.Contains(npc) && npc.type == bossType) npc.active = false;
            foreach (Item item in Main.item)
                if (item.active && !existingItems.Contains(item)) item.TurnToAir();
            killCounts.CopyTo(NPC.killCount, 0);
            world.LoadWorldData(progression);
        }
    }
}
