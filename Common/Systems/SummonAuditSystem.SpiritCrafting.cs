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
using XianXia.Content.Items.Stations;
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
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[x + dx - 4, y + dy - 7].ClearEverything();
            SetWorldProgress(4);
            AuditEarnedCelestialPuppet(check, actor, x, y, stones);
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
        for (int dx = -2; dx <= 1; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool bench = WorldGen.PlaceObject(x - 2, y, TileID.WorkBenches);
        bool forge = WorldGen.PlaceObject(x, y, ModContent.TileType<ArtifactForgeTile>());
        actor.AdjTiles();
        check(bench && forge && actor.adjTile[TileID.WorkBenches] && actor.adjTile[ModContent.TileType<ArtifactForgeTile>()],
            "native earned furnace crafting reaches the placed workbench and artifact forge");

        AuditEarnedContractLoot(check, actor, x, y, "black_furnace_iron_golem",
            ModContent.NPCType<BlackFurnaceIronGolem>(), ModContent.ItemType<BlackFurnaceIronGolemBag>(),
            new[] { (slag, 16), (stones, 18) }, mode =>
            {
                check(CountSpiritCraftingMaterial(actor, ember) == 0 && CountSpiritCraftingMaterial(actor, contract) == 0,
                    $"native furnace defeats do not grant crafted items in mode {mode}");
                CraftProgressionAuditItem(check, actor, ember);
                CraftProgressionAuditItem(check, actor, ember);
                int contractSlot = CraftProgressionAuditItem(check, actor, contract);
                check(CountSpiritCraftingMaterial(actor, ember) == 0 && actor.inventory[contractSlot].ModItem.CanUseItem(actor),
                    $"native earned furnace contract consumes both embers and is usable in mode {mode}");
            });
    }

    private static void AuditEarnedCelestialPuppet(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int seal = ModContent.ItemType<HeavenTabletSeal>();
        int fragments = ModContent.ItemType<HeavenDaoFragment>();
        int furnace = ModContent.ItemType<HeavenFireFurnace>();
        int furnaceTile = ModContent.TileType<HeavenFireFurnaceTile>();
        int contract = ModContent.ItemType<CelestialPuppetToken>();
        for (int dx = -2; dx < 4; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        check(WorldGen.PlaceObject(x - 2, y, TileID.MythrilAnvil), "native celestial puppet fixture places a Mythril Anvil");

        AuditEarnedContractLoot(check, actor, x, y, "heaven_tablet_guardian",
            ModContent.NPCType<HeavenTabletGuardian>(), ModContent.ItemType<HeavenTabletGuardianBag>(),
            new[] { (seal, 1), (fragments, 24), (stones, 24) }, mode =>
            {
                actor.AdjTiles();
                int empty = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
                check(empty >= 0 && actor.adjTile[TileID.MythrilAnvil] && !actor.adjTile[furnaceTile],
                    $"native guardian reward crafter starts beside the anvil without a heaven fire furnace in mode {mode}");
                actor.inventory[empty] = new Item(ItemID.TitaniumForge);
                int stationSlot = CraftProgressionAuditItem(check, actor, furnace);
                check(CountSpiritCraftingMaterial(actor, ItemID.TitaniumForge) == 0,
                    $"native heaven fire furnace accepts and consumes a Titanium Forge in mode {mode}");
                UseCraftedArenaPlaceable(actor, stationSlot, x, y);
                actor.AdjTiles();
                check(actor.inventory[stationSlot].IsAir && actor.adjTile[furnaceTile],
                    $"native crafted heaven fire furnace is placed and usable in mode {mode}");
                int contractSlot = CraftProgressionAuditItem(check, actor, contract);
                check(actor.inventory[contractSlot].ModItem.CanUseItem(actor), $"native guardian rewards yield a usable celestial puppet in mode {mode}");
                var data = TileObjectData.GetTileData(furnaceTile, 0);
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                    Main.tile[x + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
            });
    }

    private static int CountSpiritCraftingMaterial(Player actor, int type) =>
        actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);

    private static void AuditEarnedContractLoot(Action<bool, string> check, Player actor, int x, int y,
        string bossId, int bossType, int bagType, (int Type, int Cost)[] materials, Action<int> craft)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var progression = new TagCompound();
        world.SaveWorldData(progression);
        var context = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.combatText, Main.mouseLeft, Main.mouseLeftRelease);
        var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        var killCounts = (int[])NPC.killCount.Clone();
        int[] rewardTypes = materials.Select(material => material.Type).ToArray();
        bool HasMaterials() => materials.All(material => CountSpiritCraftingMaterial(actor, material.Type) >= material.Cost);
        using var audio = new MonoMod.RuntimeDetour.Hook(typeof(Player).GetMethod("ItemCheck_PlayInstruments",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!,
            (Action<Action<Player, Item>, Player, Item>)((_, _, _) => { }));

        try
        {
            Main.getGoodWorld = Main.zenithWorld = false;
            Main.combatText = context.combatText.Select(_ => new CombatText { active = true }).ToArray();
            foreach (int mode in new[] { GameModeID.Normal, GameModeID.Expert, GameModeID.Master })
            {
                Main.GameMode = mode;
                DownedBossSystem.DownedBosses.Remove(bossId);
                Main.mouseItem = new Item();
                Main.stackSplit = 0;
                for (int slot = 0; slot < actor.inventory.Length; slot++) actor.inventory[slot] = new Item();
                for (int defeat = 0; defeat < 3 && !HasMaterials(); defeat++)
                {
                    int slot = NPC.NewNPC(actor.GetSource_FromThis(), x * 16 + 200, y * 16, bossType);
                    check(slot < Main.maxNPCs && Main.npc[slot].active, $"native {bossId} reward encounter starts in mode {mode}");
                    NPC boss = Main.npc[slot];
                    boss.target = actor.whoAmI;
                    AuditDefeatForProgressionLoot(check, actor, boss, existingItems, bagType, rewardTypes);
                    check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                        $"native {bossId} reward encounter ends in a registered defeat in mode {mode}");
                    foreach (Item drop in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                    {
                        if (rewardTypes.Contains(drop.type))
                            check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                                $"native {bossId} reward enters the character inventory in mode {mode}");
                        drop.TurnToAir();
                    }
                }

                check(HasMaterials(), $"native {bossId} defeats fund the crafting chain in mode {mode}");
                int[] before = rewardTypes.Select(type => CountSpiritCraftingMaterial(actor, type)).ToArray();
                craft(mode);
                for (int i = 0; i < materials.Length; i++)
                    check(CountSpiritCraftingMaterial(actor, materials[i].Type) == before[i] - materials[i].Cost,
                        $"native {bossId} craft consumes the exact earned material {materials[i].Type} in mode {mode}");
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
