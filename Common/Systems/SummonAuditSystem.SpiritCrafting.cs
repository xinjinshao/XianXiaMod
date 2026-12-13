using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.Items.TreasureBags;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;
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
                new[] { (ModContent.ItemType<StarEclipseCrystal>(), 8), (ModContent.ItemType<StarAbyssMembrane>(), 8), (stones, 16) }),
            (ModContent.ItemType<NascentSoulCloneTalisman>(), ModContent.TileType<SectTrialAltarTile>(),
                new[] { (ModContent.ItemType<BrokenSwordIntent>(), 8), (ModContent.ItemType<TornScrollPage>(), 12), (stones, 20) }),
            (ModContent.ItemType<CelestialPuppetToken>(), ModContent.TileType<HeavenFireFurnaceTile>(),
                new[] { (ModContent.ItemType<HeavenTabletSeal>(), 1), (ModContent.ItemType<HeavenDaoFragment>(), 12), (stones, 24) }),
            (ModContent.ItemType<ArchivedImmortalSoulContract>(), ModContent.TileType<DaoSeveringAltarTile>(),
                new[] { (ModContent.ItemType<Moonbone>(), 20), (ModContent.ItemType<ArchiveRemnantLight>(), 8), (stones, 36) })
        };

        int x = Main.maxTilesX / 2;
        const int y = 30;
        int left = x - 6;
        var tiles = new AuditTileSnapshot[14, 10];
        for (int dx = 0; dx < tiles.GetLength(0); dx++)
        for (int dy = 0; dy < tiles.GetLength(1); dy++)
            tiles[dx, dy] = AuditTileSnapshot.Capture(Main.tile[left + dx, y + dy - 7]);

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
                    Main.tile[left + dx, y + dy - 7].ClearEverything();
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
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(0);
            AuditEarnedFurnaceContract(check, actor, x, y, stones);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(4);
            AuditEarnedCelestialPuppet(check, actor, x, y, stones);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(2);
            AuditEarnedStarAbyssContract(check, actor, x, y, stones);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(5);
            AuditEarnedArchivedSoulContract(check, actor, x, y, stones);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(3);
            AuditEarnedNascentSoulClone(check, actor, x, y, stones);
            for (int dx = 0; dx < tiles.GetLength(0); dx++)
            for (int dy = 0; dy < tiles.GetLength(1); dy++)
                Main.tile[left + dx, y + dy - 7].ClearEverything();
            SetWorldProgress(0);
            AuditEarnedStarterSpirit(check, actor, x, y, stones);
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
                tiles[dx, dy].Restore(Main.tile[left + dx, y + dy - 7]);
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
        int forge = ModContent.ItemType<ArtifactForge>();
        int forgeTile = ModContent.TileType<ArtifactForgeTile>();
        for (int dx = -2; dx <= 1; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool bench = WorldGen.PlaceObject(x - 2, y, TileID.WorkBenches);
        actor.AdjTiles();
        check(bench && actor.adjTile[TileID.WorkBenches] && !actor.adjTile[forgeTile],
            "native earned furnace crafting starts with the workbench and no artifact forge");

        AuditEarnedContractLoot(check, actor, x, y, new[] { new SpiritContractLootSource("black_furnace_iron_golem",
            ModContent.NPCType<BlackFurnaceIronGolem>(), ModContent.ItemType<BlackFurnaceIronGolemBag>(),
            new[] { (slag, 22), (stones, 28) }) }, mode =>
            {
                check(CountSpiritCraftingMaterial(actor, ember) == 0 && CountSpiritCraftingMaterial(actor, contract) == 0
                    && CountSpiritCraftingMaterial(actor, forge) == 0,
                    $"native furnace defeats do not grant crafted items in mode {mode}");
                int supplySlot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
                check(supplySlot >= 0, $"native earned furnace crafter has space for iron bars in mode {mode}");
                actor.inventory[supplySlot] = new Item(ItemID.IronBar, 5);
                CraftProgressionAuditItem(check, actor, ItemID.IronAnvil);
                int forgeSlot = CraftProgressionAuditItem(check, actor, forge);
                check(CountSpiritCraftingMaterial(actor, ItemID.IronBar) == 0 && CountSpiritCraftingMaterial(actor, ItemID.IronAnvil) == 0,
                    $"native earned furnace forge uses a crafted Iron Anvil in mode {mode}");
                UseCraftedArenaPlaceable(actor, forgeSlot, x, y);
                actor.AdjTiles();
                check(actor.inventory[forgeSlot].IsAir && actor.adjTile[forgeTile],
                    $"native earned furnace forge can be placed and used in mode {mode}");

                CraftProgressionAuditItem(check, actor, ember);
                CraftProgressionAuditItem(check, actor, ember);
                int contractSlot = CraftProgressionAuditItem(check, actor, contract);
                check(CountSpiritCraftingMaterial(actor, ember) == 0,
                    $"native earned furnace contract consumes both embers in mode {mode}");
                AuditCraftedSpiritFirstUse(check, actor, actor.inventory[contractSlot], slots: 1, mode);

                var data = TileObjectData.GetTileData(forgeTile, 0);
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                    Main.tile[x + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
            }, freshProgress: true);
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

        AuditEarnedContractLoot(check, actor, x, y, new[] { new SpiritContractLootSource("heaven_tablet_guardian",
            ModContent.NPCType<HeavenTabletGuardian>(), ModContent.ItemType<HeavenTabletGuardianBag>(),
            new[] { (seal, 1), (fragments, 24), (stones, 24) }) }, mode =>
            {
                actor.AdjTiles();
                int empty = Array.FindIndex(actor.inventory, 0, 57, item => item.IsAir);
                check(empty >= 0 && actor.inventory[empty + 1].IsAir && actor.adjTile[TileID.MythrilAnvil] && !actor.adjTile[furnaceTile],
                    $"native guardian reward crafter starts beside the anvil without a heaven fire furnace in mode {mode}");
                actor.inventory[empty] = new Item(ItemID.Hellforge);
                actor.inventory[empty + 1] = new Item(ItemID.TitaniumOre, 30);
                CraftProgressionAuditItem(check, actor, ItemID.TitaniumForge);
                int stationSlot = CraftProgressionAuditItem(check, actor, furnace);
                check(CountSpiritCraftingMaterial(actor, ItemID.TitaniumForge) == 0
                    && CountSpiritCraftingMaterial(actor, ItemID.Hellforge) == 0
                    && CountSpiritCraftingMaterial(actor, ItemID.TitaniumOre) == 0,
                    $"native heaven fire furnace consumes the Titanium Forge crafted from Hellforge and ore in mode {mode}");
                UseCraftedArenaPlaceable(actor, stationSlot, x, y);
                actor.AdjTiles();
                check(actor.inventory[stationSlot].IsAir && actor.adjTile[furnaceTile],
                    $"native crafted heaven fire furnace is placed and usable in mode {mode}");
                int contractSlot = CraftProgressionAuditItem(check, actor, contract);
                check(Main.hardMode && NPC.downedGolemBoss && !NPC.downedMoonlord,
                    $"native crafted celestial puppet is usable at its intended world stage in mode {mode}");
                AuditCraftedSpiritFirstUse(check, actor, actor.inventory[contractSlot], slots: 1, mode);
                var data = TileObjectData.GetTileData(furnaceTile, 0);
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                    Main.tile[x + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
            }, freshProgress: true);
    }

    private static void AuditCraftedSpiritFirstUse(Action<bool, string> check, Player actor, Item token, int slots, int mode)
    {
        var previousProjectiles = Main.projectile.Where(shot => shot.active).ToHashSet();
        int previousMana = actor.statMana;
        string name = token.ModItem.Name;
        try
        {
            int cost = actor.GetManaCost(token);
            actor.statMana = cost - 1;
            check(!actor.CheckMana(token, pay: true, blockQuickMana: true) && actor.statMana == cost - 1 && !actor.HasBuff(token.buffType),
                $"native crafted {name} cannot pay with one mana missing in mode {mode}");

            actor.statMana = cost;
            check(token.ModItem.CanUseItem(actor) && actor.CheckMana(token, pay: true, blockQuickMana: true),
                $"native crafted {name} can spend its exact mana cost in mode {mode}");
            Shoot();
            check(actor.statMana == 0 && actor.HasBuff(token.buffType)
                && CountCreatedSpirits() == 1,
                $"native crafted {name} produces exactly one summon occupying {slots} slots in mode {mode}");

            actor.statMana = cost;
            check(!token.ModItem.CanUseItem(actor), $"native crafted {name} rejects a duplicate summon with enough mana in mode {mode}");
            Shoot();
            check(actor.statMana == cost && CountCreatedSpirits() == 1,
                $"native crafted {name} duplicate leaves one spirit and preserves mana in mode {mode}");
        }
        finally
        {
            actor.statMana = previousMana;
            actor.ClearBuff(token.buffType);
            foreach (Projectile shot in Main.ActiveProjectiles)
                if (!previousProjectiles.Contains(shot)) shot.active = false;
        }

        void Shoot() => token.ModItem.Shoot(actor, new EntitySource_ItemUse_WithAmmo(actor, token, 0), actor.Center, Vector2.Zero,
            token.shoot, actor.GetWeaponDamage(token), token.knockBack);

        int CountCreatedSpirits() => Main.projectile.Count(shot => shot.active && !previousProjectiles.Contains(shot)
            && shot.owner == actor.whoAmI && shot.type == token.shoot && shot.minionSlots == slots && shot.originalDamage == token.damage);
    }

    private static void AuditEarnedStarAbyssContract(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int crystal = ModContent.ItemType<StarEclipseCrystal>();
        int membrane = ModContent.ItemType<StarAbyssMembrane>();
        int cauldron = ModContent.ItemType<StarPatternCauldron>();
        int cauldronTile = ModContent.TileType<StarPatternCauldronTile>();
        int contract = ModContent.ItemType<StarAbyssLarvaContract>();
        for (int dx = -4; dx < 4; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool bench = WorldGen.PlaceObject(x - 4, y, TileID.WorkBenches);
        bool alchemy = WorldGen.PlaceObject(x - 2, y, ModContent.TileType<AlchemyCauldronTile>());
        actor.AdjTiles();
        check(bench && alchemy && actor.adjTile[TileID.WorkBenches] && actor.adjTile[ModContent.TileType<AlchemyCauldronTile>()],
            "native Star Abyss crafting reaches the placed workbench and alchemy cauldron");

        var sources = new[]
        {
            new SpiritContractLootSource("abyssal_star_womb", ModContent.NPCType<AbyssalStarWomb>(),
                ModContent.ItemType<AbyssalStarWombBag>(), new[] { (crystal, 48), (stones, 40) })
        };
        AuditEarnedContractLoot(check, actor, x, y, sources, mode => CraftContract(mode, makeMembranes: true), freshProgress: true);

        var enemySources = new[]
        {
            new SpiritContractLootSource(nameof(StarEclipsedCultivator), ModContent.NPCType<StarEclipsedCultivator>(),
                ItemID.None, new[] { (crystal, 16) }, MaxDefeats: 96)
        };
        AuditEarnedContractLoot(check, actor, x, y, enemySources, mode =>
        {
            var crate = ModContent.GetInstance<StarAbyssFishingCrate>();
            bool NeedsCrate() => CountSpiritCraftingMaterial(actor, membrane) < 8 || CountSpiritCraftingMaterial(actor, stones) < 16;
            var existing = Main.item.Where(item => item.active).ToHashSet();
            check(crate.CanRightClick() && !DownedBossSystem.DownedBosses.Contains("abyssal_star_womb"),
                $"native Star Abyss crate opens before the Star Womb defeat in mode {mode}");
            for (int opened = 0; opened < 12 && NeedsCrate(); opened++)
            {
                actor.OpenFishingCrate(crate.Type);
                foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item)))
                {
                    if (drop.type == membrane || drop.type == stones)
                        check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            $"native Star Abyss crate material enters inventory in mode {mode}");
                    drop.TurnToAir();
                }
            }
            check(!NeedsCrate(), $"native Star Abyss crates fund the contract without crafting membranes in mode {mode}");
            CraftContract(mode, makeMembranes: false);
            check(!DownedBossSystem.DownedBosses.Contains("abyssal_star_womb"),
                $"native monster and crate route yields a usable contract before the Star Womb defeat in mode {mode}");
        }, freshProgress: true);

        void CraftContract(int mode, bool makeMembranes)
        {
            if (makeMembranes)
                for (int piece = 0; piece < 8; piece++) CraftProgressionAuditItem(check, actor, membrane);
            int slot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
            check(slot >= 0, $"native Star Abyss crafter has space for the Hellstone Bar fixture in mode {mode}");
            actor.inventory[slot] = new Item(ItemID.HellstoneBar, 10);
            int stationSlot = CraftProgressionAuditItem(check, actor, cauldron);
            check(CountSpiritCraftingMaterial(actor, ItemID.HellstoneBar) == 0,
                $"native Star Pattern Cauldron consumes the ten Hellstone Bars in mode {mode}");
            UseCraftedArenaPlaceable(actor, stationSlot, x, y);
            actor.AdjTiles();
            check(actor.inventory[stationSlot].IsAir && actor.adjTile[cauldronTile],
                $"native Star Pattern Cauldron can be placed and used in mode {mode}");
            int crystalsBefore = CountSpiritCraftingMaterial(actor, crystal);
            int membranesBefore = CountSpiritCraftingMaterial(actor, membrane);
            int contractSlot = CraftProgressionAuditItem(check, actor, contract);
            check(Main.hardMode && !NPC.downedPlantBoss && !NPC.downedMoonlord
                && !DownedBossSystem.DownedBosses.Contains("moonbone_immortal")
                && CountSpiritCraftingMaterial(actor, ModContent.ItemType<StarCalamityCore>()) == 0
                && CountSpiritCraftingMaterial(actor, crystal) == crystalsBefore - 8,
                $"native Star Abyss contract consumes eight crystals and needs no late boss progression in mode {mode}");
            check(CountSpiritCraftingMaterial(actor, membrane) == membranesBefore - 8,
                $"native earned Star Abyss contract consumes eight membranes in mode {mode}");
            AuditCraftedSpiritFirstUse(check, actor, actor.inventory[contractSlot], slots: 1, mode);
            var data = TileObjectData.GetTileData(cauldronTile, 0);
            for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
                Main.tile[x + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
        }
    }

    private static int CountSpiritCraftingMaterial(Player actor, int type) =>
        actor.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);

    private static void AuditEarnedArchivedSoulContract(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int moonbone = ModContent.ItemType<Moonbone>();
        int dust = ModContent.ItemType<DaoSeveringDust>();
        int light = ModContent.ItemType<ArchiveRemnantLight>();
        int altar = ModContent.ItemType<DaoSeveringAltar>();
        int altarTile = ModContent.TileType<DaoSeveringAltarTile>();
        int contract = ModContent.ItemType<ArchivedImmortalSoulContract>();
        int fragments = ModContent.ItemType<HeavenDaoFragment>();
        int furnace = ModContent.ItemType<HeavenFireFurnace>();
        int furnaceTile = ModContent.TileType<HeavenFireFurnaceTile>();
        for (int dx = -4; dx <= 6; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool placed = WorldGen.PlaceObject(x + 5, y, TileID.MythrilAnvil, style: 1);
        actor.AdjTiles();
        check(placed && !actor.adjTile[furnaceTile] && !actor.adjTile[altarTile],
            "native archived soul crafter starts with an Orichalcum Anvil and neither mod station");

        var sources = new[]
        {
            new SpiritContractLootSource("heaven_tablet_guardian", ModContent.NPCType<HeavenTabletGuardian>(),
                ModContent.ItemType<HeavenTabletGuardianBag>(), new[] { (fragments, 12) }),
            new SpiritContractLootSource("moonbone_immortal", ModContent.NPCType<MoonboneImmortal>(),
                ModContent.ItemType<MoonboneImmortalBag>(), new[] { (moonbone, 28), (dust, 12), (stones, 36) }),
            new SpiritContractLootSource(nameof(ArchivedImmortalSoul), ModContent.NPCType<ArchivedImmortalSoul>(),
                ItemID.None, new[] { (light, 8) }, MaxDefeats: 128)
        };
        AuditEarnedContractLoot(check, actor, x, y, sources, mode =>
        {
            int supplySlot = Array.FindIndex(actor.inventory, 0, 57, item => item.IsAir);
            check(supplySlot >= 0 && actor.inventory[supplySlot + 1].IsAir
                && !actor.adjTile[furnaceTile] && !actor.adjTile[altarTile],
                $"native archived soul crafter starts without either mod station in mode {mode}");
            actor.inventory[supplySlot] = new Item(ItemID.Hellforge);
            actor.inventory[supplySlot + 1] = new Item(ItemID.AdamantiteOre, 30);
            Vector2 previousCenter = actor.Center;
            actor.Center = new Vector2((x + 5) * 16, y * 16);
            actor.AdjTiles();
            CraftProgressionAuditItem(check, actor, ItemID.AdamantiteForge);
            int furnaceSlot = CraftProgressionAuditItem(check, actor, furnace);
            actor.Center = previousCenter;
            check(CountSpiritCraftingMaterial(actor, ItemID.AdamantiteForge) == 0,
                $"native archive route converts the crafted Adamantite Forge into a Heaven Fire Furnace in mode {mode}");
            UseCraftedArenaPlaceable(actor, furnaceSlot, x - 4, y);
            actor.AdjTiles();
            check(actor.inventory[furnaceSlot].IsAir && actor.adjTile[furnaceTile],
                $"native archive route places its crafted Heaven Fire Furnace in mode {mode}");
            int stationSlot = CraftProgressionAuditItem(check, actor, altar);
            UseCraftedArenaPlaceable(actor, stationSlot, x, y);
            actor.AdjTiles();
            check(actor.inventory[stationSlot].IsAir && actor.adjTile[altarTile],
                $"native earned Dao Severing Altar is placed and usable in mode {mode}");
            int contractSlot = CraftProgressionAuditItem(check, actor, contract);
            Item token = actor.inventory[contractSlot];
            int previousCapacity = actor.maxMinions;
            var previousAccessory = actor.armor[3];
            try
            {
                actor.ResetEffects();
                actor.UpdateEquips(actor.whoAmI);
                check(actor.maxMinions == 1 && !token.ModItem.CanUseItem(actor) && !actor.HasBuff(token.buffType),
                    $"native newly crafted archived spirit rejects a character with only one slot in mode {mode}");
                actor.armor[3] = new Item(ItemID.PygmyNecklace);
                actor.ResetEffects();
                actor.UpdateEquips(actor.whoAmI);
                check(actor.maxMinions == 2 && NPC.downedMoonlord,
                    $"native Pygmy Necklace provides the exact archived spirit capacity in mode {mode}");
                AuditCraftedSpiritFirstUse(check, actor, token, slots: 2, mode);
            }
            finally
            {
                actor.armor[3] = previousAccessory;
                actor.ResetEffects();
                actor.UpdateEquips(actor.whoAmI);
                actor.maxMinions = previousCapacity;
            }
            foreach (var (stationType, anchorX) in new[] { (altarTile, x), (furnaceTile, x - 4) })
            {
                var data = TileObjectData.GetTileData(stationType, 0);
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                    Main.tile[anchorX + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
            }
            actor.AdjTiles();
        }, freshProgress: true);
    }

    private sealed record SpiritContractLootSource(string Id, int NpcType, int BagType, (int Type, int Cost)[] Materials,
        int MaxDefeats = 5);

    private static void AuditEarnedNascentSoulClone(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int altar = ModContent.ItemType<SectTrialAltar>();
        int altarTile = ModContent.TileType<SectTrialAltarTile>();
        int forge = ModContent.ItemType<ArtifactForge>();
        int forgeTile = ModContent.TileType<ArtifactForgeTile>();
        int talisman = ModContent.ItemType<NascentSoulCloneTalisman>();
        for (int dx = -5; dx < 4; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool placed = WorldGen.PlaceObject(x - 5, y, TileID.WorkBenches);
        actor.AdjTiles();
        check(placed && actor.adjTile[TileID.WorkBenches] && !actor.adjTile[forgeTile] && !actor.adjTile[altarTile],
            "native Nascent Soul crafter starts with a workbench and neither mod station");

        var sources = new[]
        {
            new SpiritContractLootSource(nameof(FurnaceAshGolem), ModContent.NPCType<FurnaceAshGolem>(),
                ItemID.None, new[] { (ModContent.ItemType<FurnaceSlagIron>(), 6) }, MaxDefeats: 64),
            new SpiritContractLootSource("formless_sword_soul", ModContent.NPCType<FormlessSwordSoul>(),
                ModContent.ItemType<FormlessSwordSoulBag>(), new[]
                {
                    (ModContent.ItemType<SectTrialToken>(), 4), (ModContent.ItemType<ArtifactBlankShard>(), 8), (stones, 30)
                }),
            new SpiritContractLootSource(nameof(ObsessedSwordCultivator), ModContent.NPCType<ObsessedSwordCultivator>(),
                ItemID.None, new[] { (ModContent.ItemType<BrokenSwordIntent>(), 8) }, MaxDefeats: 64),
            new SpiritContractLootSource(nameof(ScriptureArchiveEcho), ModContent.NPCType<ScriptureArchiveEcho>(),
                ItemID.None, new[] { (ModContent.ItemType<TornScrollPage>(), 12) }, MaxDefeats: 64)
        };
        AuditEarnedContractLoot(check, actor, x, y, sources, mode =>
        {
            int supplySlot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
            check(supplySlot >= 0 && !actor.adjTile[forgeTile] && !actor.adjTile[altarTile],
                $"native Nascent Soul crafter has space and begins without both stations in mode {mode}");
            actor.inventory[supplySlot] = new Item(ItemID.IronBar, 5);
            CraftProgressionAuditItem(check, actor, ItemID.IronAnvil);
            int forgeSlot = CraftProgressionAuditItem(check, actor, forge);
            UseCraftedArenaPlaceable(actor, forgeSlot, x - 2, y);
            actor.AdjTiles();
            check(actor.inventory[forgeSlot].IsAir && actor.adjTile[forgeTile],
                $"native crafted artifact forge enables the Sect Trial Altar recipe in mode {mode}");
            int stationSlot = CraftProgressionAuditItem(check, actor, altar);
            UseCraftedArenaPlaceable(actor, stationSlot, x, y);
            actor.AdjTiles();
            check(actor.inventory[stationSlot].IsAir && actor.adjTile[altarTile],
                $"native earned Sect Trial Altar is placed and usable in mode {mode}");
            int talismanSlot = CraftProgressionAuditItem(check, actor, talisman);
            AuditCraftedSpiritFirstUse(check, actor, actor.inventory[talismanSlot], slots: 1, mode);
            foreach (var (stationType, anchorX) in new[] { (altarTile, x), (forgeTile, x - 2) })
            {
                var data = TileObjectData.GetTileData(stationType, 0);
                for (int dx = 0; dx < data.Width; dx++)
                for (int dy = 0; dy < data.Height; dy++)
                    Main.tile[anchorX + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
            }
            actor.AdjTiles();
        }, freshProgress: true);
    }

    private static void AuditEarnedContractLoot(Action<bool, string> check, Player actor, int x, int y,
        SpiritContractLootSource[] sources, Action<int> craft, bool freshProgress = false)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var progression = new TagCompound();
        world.SaveWorldData(progression);
        var context = (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.combatText, Main.mouseLeft, Main.mouseLeftRelease);
        var existingNpcs = Main.npc.Where(npc => npc.active).ToHashSet();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        var killCounts = (int[])NPC.killCount.Clone();
        var materials = sources.SelectMany(source => source.Materials).GroupBy(material => material.Type)
            .Select(group => (Type: group.Key, Cost: group.Max(material => material.Cost))).ToArray();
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
                if (freshProgress) world.ClearWorld();
                Main.mouseItem = new Item();
                Main.stackSplit = 0;
                for (int slot = 0; slot < actor.inventory.Length; slot++) actor.inventory[slot] = new Item();
                foreach (var source in sources)
                {
                    bool isBoss = source.BagType != ItemID.None;
                    if (isBoss) DownedBossSystem.DownedBosses.Remove(source.Id);
                    int[] rewardTypes = source.Materials.Select(material => material.Type).ToArray();
                    bool HasMaterials() => source.Materials.All(material => CountSpiritCraftingMaterial(actor, material.Type) >= material.Cost);
                    for (int defeat = 0; defeat < source.MaxDefeats && !HasMaterials(); defeat++)
                    {
                        int slot = NPC.NewNPC(actor.GetSource_FromThis(), x * 16 + 200, y * 16, source.NpcType);
                        check(slot < Main.maxNPCs && Main.npc[slot].active, $"native {source.Id} reward encounter starts in mode {mode}");
                        NPC target = Main.npc[slot];
                        target.target = actor.whoAmI;
                        if (isBoss)
                            AuditDefeatForProgressionLoot(check, actor, target, existingItems, source.BagType, rewardTypes);
                        else
                        {
                            target.life = 1;
                            actor.ApplyDamageToNPC(target, 100, 0f, 1, false, DamageClass.Generic);
                        }
                        check(!target.active && (!isBoss || DownedBossSystem.DownedBosses.Contains(source.Id)),
                            $"native {source.Id} reward encounter ends in a registered defeat in mode {mode}");
                        foreach (Item drop in Main.item.Where(item => item.active && !existingItems.Contains(item)))
                        {
                            if (rewardTypes.Contains(drop.type))
                                check(actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                                    $"native {source.Id} reward enters the character inventory in mode {mode}");
                            drop.TurnToAir();
                        }
                    }
                    check(HasMaterials(), $"native {source.Id} defeats fund the crafting chain in mode {mode}");
                }

                int[] before = materials.Select(material => CountSpiritCraftingMaterial(actor, material.Type)).ToArray();
                craft(mode);
                for (int i = 0; i < materials.Length; i++)
                    check(CountSpiritCraftingMaterial(actor, materials[i].Type) == before[i] - materials[i].Cost,
                        $"native spirit craft consumes the exact earned material {materials[i].Type} in mode {mode}");
            }
        }
        finally
        {
            (Main.GameMode, Main.getGoodWorld, Main.zenithWorld, Main.combatText, Main.mouseLeft, Main.mouseLeftRelease) = context;
            foreach (NPC npc in Main.ActiveNPCs)
                if (!existingNpcs.Contains(npc) && sources.Any(source => npc.type == source.NpcType)) npc.active = false;
            foreach (Item item in Main.item)
                if (item.active && !existingItems.Contains(item)) item.TurnToAir();
            killCounts.CopyTo(NPC.killCount, 0);
            world.LoadWorldData(progression);
        }
    }

    private static void AuditEarnedStarterSpirit(Action<bool, string> check, Player actor, int x, int y, int stones)
    {
        int forge = ModContent.ItemType<ArtifactForge>();
        int forgeTile = ModContent.TileType<ArtifactForgeTile>();
        int pendant = ModContent.ItemType<SmallArtifactPendant>();
        for (int dx = -2; dx <= 1; dx++) Main.tile[x + dx, y + 1].ResetToType(TileID.Stone);
        bool bench = WorldGen.PlaceObject(x - 2, y, TileID.WorkBenches);
        actor.AdjTiles();
        check(bench && actor.adjTile[TileID.WorkBenches], "native starter spirit crafter reaches a placed workbench");

        var sources = new[]
        {
            new SpiritContractLootSource(nameof(ShatteredJadeWorm), ModContent.NPCType<ShatteredJadeWorm>(),
                ItemID.None, new[] { (stones, 18) }, MaxDefeats: 96),
            new SpiritContractLootSource(nameof(FurnaceAshGolem), ModContent.NPCType<FurnaceAshGolem>(),
                ItemID.None, new[] { (ModContent.ItemType<FurnaceSlagIron>(), 6) }, MaxDefeats: 64)
        };
        AuditEarnedContractLoot(check, actor, x, y, sources, mode =>
        {
            check(!Main.hardMode && DownedBossSystem.DownedBosses.Count == 0 && DownedBossSystem.SectReputation == 0,
                $"native starter spirit materials are available before any boss in mode {mode}");
            int supplySlot = Array.FindIndex(actor.inventory, 0, 58, item => item.IsAir);
            check(supplySlot >= 0, $"native starter spirit crafter has space for vanilla supplies in mode {mode}");
            actor.inventory[supplySlot] = new Item(ItemID.LeadBar, 5);
            CraftProgressionAuditItem(check, actor, ItemID.LeadAnvil);
            int forgeSlot = CraftProgressionAuditItem(check, actor, forge);
            check(CountSpiritCraftingMaterial(actor, ItemID.LeadAnvil) == 0 && CountSpiritCraftingMaterial(actor, ItemID.LeadBar) == 0,
                $"native starter forge accepts a crafted Lead Anvil in mode {mode}");
            UseCraftedArenaPlaceable(actor, forgeSlot, x, y);
            actor.AdjTiles();
            check(actor.inventory[forgeSlot].IsAir && actor.adjTile[forgeTile],
                $"native crafted starter forge is placed and usable in mode {mode}");

            int starIndex = Item.NewItem(actor.GetSource_FromThis(), actor.Hitbox, ItemID.FallenStar, 3);
            check(starIndex < Main.maxItems, $"native starter spirit star pickup is present in mode {mode}");
            Item stars = Main.item[starIndex];
            check(actor.GetItem(actor.whoAmI, stars.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                $"native fallen stars enter the starter character inventory in mode {mode}");
            stars.TurnToAir();
            int pendantSlot = CraftProgressionAuditItem(check, actor, pendant);
            check(CountSpiritCraftingMaterial(actor, ItemID.FallenStar) == 0,
                $"native starter pendant uses the picked-up stars before any boss in mode {mode}");
            AuditCraftedSpiritFirstUse(check, actor, actor.inventory[pendantSlot], slots: 1, mode);
            var data = TileObjectData.GetTileData(forgeTile, 0);
            for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
                Main.tile[x + dx - data.Origin.X, y + dy - data.Origin.Y].ClearTile();
        }, freshProgress: true);
    }
}
