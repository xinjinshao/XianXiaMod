using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Content.Items.Guides;

public class ClassPathManual : ModItem
{
    public override string Texture => "XianXia/Content/Items/Guides/SectLedger";
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = Item.height = 32; Item.maxStack = 1; Item.rare = ItemRarityID.Blue;
        Item.value = Item.buyPrice(silver: 2); Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 20; Item.UseSound = SoundID.Item4;
    }
    public override bool AltFunctionUse(Player player) => true;
    internal static string SelectionHint(Player player)
    {
        var reader = player.GetModPlayer<ClassPathReader>();
        return Text("Selection", Text("Path" + reader.Selected), Text("Path" + reader.Next));
    }

    internal static string CandidateHint(Player player)
    {
        int stage = CurrentStage();
        int type = Candidate(stage, player.GetModPlayer<ClassPathReader>().Selected);
        return Text("WorldCandidate", Text("Stage" + stage), Lang.GetItemNameValue(type));
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (!Main.dedServ && Main.LocalPlayer is { active: true } player)
        {
            tooltips.Add(new TooltipLine(Mod, "SelectedPath", SelectionHint(player)));
            tooltips.Add(new TooltipLine(Mod, "WorldCandidate", CandidateHint(player)));
        }
    }

    public override bool? UseItem(Player player)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || !player.active || player.dead) return true;
        int selectedClass = player.GetModPlayer<ClassPathReader>().Read(player.altFunctionUse == 2);
        foreach (string line in ChatLines(player, CurrentStage(), selectedClass))
            Main.NewText(line, 120, 245, 220);
        return true;
    }
    // Split only at authored step boundaries so item links and localized names stay intact.
    internal static IEnumerable<string> ChatLines(Player player, int stage, int path) =>
        Guidance(player, stage, path).SelectMany(block => block.Split('\n', StringSplitOptions.RemoveEmptyEntries));

    public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood,10)
        .AddIngredient(ItemID.FallenStar).AddTile(TileID.WorkBenches).DisableDecraft().Register();
    internal static int CurrentStage() => !Main.hardMode ? DownedBossSystem.DownedSpiritVeinWyrm ? 1 : 0
        : !NPC.downedPlantBoss ? 2 : !NPC.downedGolemBoss ? 3 : !NPC.downedMoonlord ? 4 : 5;
    private static string Text(string key,params object[] args) => Language.GetTextValue("Mods.XianXia.ClassPaths." + key,args);
    private static Item StationItem(int tile) => ContentSamples.ItemsByType.Values
        .Where(item => item.createTile == tile).MinBy(item => item.type);

    private static string StationName(int tile) => StationItem(tile) is Item station
        ? Lang.GetItemNameValue(station.type) : Text("SpecialStation");

    private static string RecipeIngredients(Recipe recipe, int batches = 1) => string.Join(", ", recipe.requiredItem
        .Where(item => !item.IsAir).Select(item =>
        {
            string name = recipe.ProcessGroupsForText(item.type, out string groupName)
                ? groupName : Lang.GetItemNameValue(item.type);
            return $"[i:{item.type}] {name} ×{item.stack * batches}";
        }));

    private static int[] InventoryCounts(Player player) =>
        player.inventory.Take(58).Select(item => item.IsAir ? 0 : item.stack).ToArray();

    private static List<(int Type, int Count)> MissingIngredients(Player player, Recipe recipe, int[] available, int batches = 1)
    {
        var missing = new List<(int Type, int Count)>();
        // Reserve exact ingredients first. Each carried unit may satisfy only one requirement.
        foreach (var ingredient in recipe.requiredItem.Where(item => !item.IsAir)
            .OrderBy(item => recipe.acceptedGroups.Any(id => RecipeGroup.recipeGroups[id].ValidItems.Contains(item.type))))
        {
            int needed = ingredient.stack * batches;
            for (int slot = 0; slot < available.Length && needed > 0; slot++)
            {
                if (available[slot] == 0) continue;
                int type = player.inventory[slot].type;
                if (type != ingredient.type && !recipe.AcceptedByItemGroups(type, ingredient.type)) continue;
                int used = Math.Min(available[slot], needed);
                available[slot] -= used;
                needed -= used;
            }
            if (needed > 0) missing.Add((ingredient.type, needed));
        }
        return missing;
    }

    internal static string InventoryGuidance(Player player, Recipe recipe) =>
        InventoryGuidance(recipe, MissingIngredients(player, recipe, InventoryCounts(player)));

    private static string InventoryGuidance(Recipe recipe, List<(int Type, int Count)> missing, bool station = false)
    {
        if (missing.Count == 0) return Text("InventoryComplete");
        return Text(station ? "StationMissing" : "InventoryMissing", string.Join(", ", missing.Select(entry =>
        {
            string name = recipe.ProcessGroupsForText(entry.Type, out string groupName)
                ? groupName : Lang.GetItemNameValue(entry.Type);
            return $"{name} ×{entry.Count}";
        })));
    }

    private static string RecipeStations(Recipe recipe) => recipe.requiredTile.Count == 0
        ? Text("ByHand") : string.Join(", ", recipe.requiredTile.Select(StationName));

    private static bool OnLocalCursor(Player player, int type) =>
        Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer
        && !Main.mouseItem.IsAir && Main.mouseItem.type == type;

    internal static string BossMaterialGuidance(Player player, int material, bool requireAvailableBag = false)
    {
        var sources = ModContent.GetInstance<BossRewardSources>().ForItem(material);
        bool CarriesBag(int bag) => player.inventory.Take(58).Any(item => item.type == bag && item.stack > 0);
        var source = sources.Where(entry => entry.BagType > 0 && entry.Conditions.Length == 0
            && sources.Any(direct => direct.BossType == entry.BossType && direct.BagType == 0
                && direct.Conditions.Length == 1 && direct.Conditions[0] is Conditions.NotExpert))
            .OrderByDescending(entry => CarriesBag(entry.BagType))
            .ThenByDescending(entry => OnLocalCursor(player, entry.BagType))
            .ThenBy(entry => entry.BossType)
            .ThenBy(entry => entry.BagType)
            .FirstOrDefault();
        if (source.BossType == 0)
            return null;
        string materialName = Lang.GetItemNameValue(material);
        string bossName = Lang.GetNPCNameValue(source.BossType);
        string bagName = Lang.GetItemNameValue(source.BagType);
        // Difficulty controls new drops. Imported bags can still be opened in Classic.
        if (CarriesBag(source.BagType))
            return Text("BossMaterialCarriedBag", materialName, bagName);
        if (OnLocalCursor(player, source.BagType))
            return Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.BreakthroughBagFromCursor",
                bagName, materialName);
        if (requireAvailableBag) return null;
        return Main.expertMode ? Text("BossMaterialBag", materialName, bagName, bossName)
            : Text("BossMaterialDirect", materialName, bossName);
    }

    private static string FishingSource(Player player, int type)
    {
        var crates = ModContent.GetInstance<MaterialDropSources>().FishingForItem(type);
        if (crates.Count == 0) return null;
        const string prefix = "Mods.XianXia.Items.SectLedger.Guidance.SummonMaterial";
        string material = Lang.GetItemNameValue(type);
        var unlocked = crates.Where(crate => crate.CanRightClick()).ToArray();
        bool Carried(CultivationFishingCrate crate) => player.inventory.Take(58).Any(i => i.type == crate.Type && i.stack > 0);
        var carried = unlocked.FirstOrDefault(Carried);
        if (carried != null)
            return Language.GetTextValue(prefix + "CarriedCrate", material, Lang.GetItemNameValue(carried.Type));
        var cursor = unlocked.FirstOrDefault(crate => OnLocalCursor(player, crate.Type));
        if (cursor != null)
            return Language.GetTextValue(prefix + "CursorCrate", material, Lang.GetItemNameValue(cursor.Type));
        if (type == ModContent.ItemType<Materials.LowGradeSpiritStone>())
            return Language.GetTextValue("Mods.XianXia.MaterialSources.FishingStoneSource",
                CultivationFishingCrate.StoneMin, CultivationFishingCrate.StoneMax, unlocked.Length, crates.Count);
        foreach (var crate in unlocked)
            if (crate.CatchBiome() is { } biome)
                return Language.GetTextValue(prefix + "Crate", material, Lang.GetItemNameValue(crate.Type), biome.DisplayName.Value);

        // An imported crate is still gated by this world's progression.
        var locked = crates.FirstOrDefault(Carried) ?? crates.FirstOrDefault(crate => OnLocalCursor(player, crate.Type))
            ?? crates.MinBy(crate => crate.ProgressionTier);
        string name = Lang.GetItemNameValue(locked.Type);
        if (Carried(locked) || OnLocalCursor(player, locked.Type))
            return Language.GetTextValue(prefix + (Carried(locked) ? "LockedCrate" : "LockedCursorCrate"),
                material, name, locked.OpeningStatusText());
        return locked.CatchBiome() is { } site
            ? Text("FutureFishing", material, name, site.DisplayName.Value, locked.OpeningStatusText())
            : null;
    }

    private static IEnumerable<string> MaterialSources(Player player, int type, bool station)
    {
        var sources = ModContent.GetInstance<MaterialDropSources>();
        var source = sources.ForItem(type).OrderByDescending(MaterialDropSources.IsUnlocked)
            .ThenBy(entry => entry.Tier).ThenBy(entry => entry.NpcType).FirstOrDefault();
        if (BossMaterialGuidance(player, type, requireAvailableBag: source.NpcType > 0) is string boss)
            yield return boss;
        else if (source.NpcType > 0)
            yield return Text(station ? "StationDrop" : "MaterialDrop", Lang.GetItemNameValue(type), sources.Description(source));
        if (FishingSource(player, type) is string fishing)
            yield return fishing;
    }

    private static IEnumerable<int> ConcreteMissing(Recipe recipe, List<(int Type, int Count)> missing) =>
        missing.Select(entry => entry.Type).Where(type =>
            !recipe.acceptedGroups.Any(id => RecipeGroup.recipeGroups[id].ValidItems.Contains(type)));

    private static int ContractComponentInput(int type)
    {
        if (type == ModContent.ItemType<Materials.OldFurnaceEmber>()) return ModContent.ItemType<Materials.FurnaceSlagIron>();
        if (type == ModContent.ItemType<Materials.StarAbyssMembrane>()) return ModContent.ItemType<Materials.StarEclipseCrystal>();
        return 0;
    }

    // Only expand known components used by the candidate or its stations. Requiring the
    // forward ingredient avoids suggesting reverse conversions or alternate recycling recipes.
    private static string ComponentGuidance(Player player, Recipe[] recipes, Recipe station,
        (int Type, int Count) deficit, int[] available, HashSet<int> explainedSources = null)
    {
        int groupId = station.acceptedGroups.FirstOrDefault(id =>
            RecipeGroup.recipeGroups[id].ValidItems.Contains(deficit.Type), -1);
        IEnumerable<int> choices = groupId < 0 ? new[] { deficit.Type } : RecipeGroup.recipeGroups[groupId].ValidItems;
        var options = new List<List<string>>();
        foreach (int type in choices.Order())
        {
            int input = type switch
            {
                ItemID.HellstoneBar => ItemID.Hellstone,
                ItemID.IronBar => ItemID.IronOre,
                ItemID.LeadBar => ItemID.LeadOre,
                ItemID.MythrilBar => ItemID.MythrilOre,
                ItemID.OrichalcumBar => ItemID.OrichalcumOre,
                ItemID.IronAnvil => ItemID.IronBar,
                ItemID.LeadAnvil => ItemID.LeadBar,
                ItemID.MythrilAnvil => ItemID.MythrilBar,
                ItemID.OrichalcumAnvil => ItemID.OrichalcumBar,
                ItemID.AdamantiteForge => ItemID.AdamantiteOre,
                ItemID.TitaniumForge => ItemID.TitaniumOre,
                _ => ContractComponentInput(type)
            };
            if (input == 0) continue;
            var recipe = recipes.FirstOrDefault(r => r.createItem.type == type && r.createItem.stack > 0
                && r.requiredItem.Any(item => item.type == input) && r.Conditions.All(condition => condition.IsMet()));
            if (recipe == null) continue;
            int batches = 1 + (deficit.Count - 1) / recipe.createItem.stack;
            var remaining = (int[])available.Clone();
            var missing = MissingIngredients(player, recipe, remaining, batches);
            string step = Text("Component", Lang.GetItemNameValue(type), recipe.createItem.stack * batches,
                RecipeIngredients(recipe, batches), RecipeStations(recipe), InventoryGuidance(recipe, missing));
            var steps = new List<string>();
            // Follow only a missing bar on the chosen anvil route. Never expand ore back into bars.
            if (type is ItemID.IronAnvil or ItemID.LeadAnvil or ItemID.MythrilAnvil or ItemID.OrichalcumAnvil)
            {
                var bars = missing.FirstOrDefault(entry => entry.Type == input);
                if (bars.Count > 0)
                {
                    string smelting = ComponentGuidance(player, recipes, recipe, bars, remaining);
                    if (smelting.Length > 0) steps.Add(smelting);
                }
            }
            steps.Add(step);
            if (explainedSources != null)
                foreach (int material in ConcreteMissing(recipe, missing).Where(explainedSources.Add))
                    steps.AddRange(MaterialSources(player, material, false));
            options.Add(steps);
        }
        if (options.Count == 0) return "";
        if (options.Count == 1) return string.Join("\n", options[0]);
        return string.Join("\n", options.SelectMany((steps, route) => steps.Select((step, index) =>
            Text("OptionStep", route + 1, index + 1, step))));
    }

    private static IEnumerable<string> StationGuidance(Player player, Recipe[] recipes, int tile,
        HashSet<int> explainedStations, HashSet<int> stationMaterials, int[] available)
    {
        if (tile < TileID.Count || !explainedStations.Add(tile) || player.adjTile[tile] || StationItem(tile) is not Item station)
            yield break;
        string name = Lang.GetItemNameValue(station.type);
        if (player.inventory.Take(58).Any(item => item.type == station.type && item.stack > 0))
        {
            yield return Text("PlaceStation", name);
            yield break;
        }

        if (OnLocalCursor(player, station.type))
        {
            yield return Text("PlaceCursorStation", name);
            yield break;
        }

        Recipe recipe = recipes.FirstOrDefault(entry => entry.createItem.type == station.type
            && entry.Conditions.All(condition => condition.IsMet()))
            ?? recipes.FirstOrDefault(entry => entry.createItem.type == station.type);
        if (recipe == null)
            yield break;
        foreach (int prerequisite in recipe.requiredTile)
            foreach (string hint in StationGuidance(player, recipes, prerequisite, explainedStations, stationMaterials, available))
                yield return hint;
        string text = Text("StationRecipe", name, RecipeIngredients(recipe), RecipeStations(recipe));
        if (recipe.Conditions.Count > 0)
            text += " " + Text("Conditions", string.Join(", ", recipe.Conditions.Select(condition => condition.Description.Value)));
        var missing = MissingIngredients(player, recipe, available);
        foreach (int material in ConcreteMissing(recipe, missing).Where(stationMaterials.Add))
            foreach (string source in MaterialSources(player, material, true))
                text += "\n" + source;
        foreach (var deficit in missing)
        {
            string component = ComponentGuidance(player, recipes, recipe, deficit, available);
            if (component.Length > 0) text += "\n" + component;
        }
        yield return text + "\n" + InventoryGuidance(recipe, missing, station: true);
    }
    internal static int Candidate(int stage,int path) => (stage,path) switch {
        (0,0) => ModContent.ItemType<WoodgrainFlyingSword>(), (0,1) => ModContent.ItemType<SpiritwoodCrossbow>(),
        (0,2) => ModContent.ItemType<CinnabarTalismanFlameItem>(), (0,3) => ModContent.ItemType<SmallArtifactPendant>(),
        (1,0) => ModContent.ItemType<BlackFurnaceWarhammer>(), (1,1) => ModContent.ItemType<TalismanCrossbow>(),
        (1,2) => ModContent.ItemType<GreenwoodArrayPlate>(), (1,3) => ModContent.ItemType<FurnaceAshSpiritContract>(),
        (2,0) => ModContent.ItemType<ThunderPatternSwordCase>(), (2,1) => ModContent.ItemType<StarEclipseArbalest>(),
        (2,2) => ModContent.ItemType<ThunderTalismanArrayPlate>(), (2,3) => ModContent.ItemType<StarAbyssLarvaContract>(),
        (3,0) => ModContent.ItemType<FormlessSwordWheel>(), (3,1) => ModContent.ItemType<SectMechanismCrossbow>(),
        (3,2) => ModContent.ItemType<GreenwoodMedicineCauldron>(), (3,3) => ModContent.ItemType<NascentSoulCloneTalisman>(),
        (4,0) => ModContent.ItemType<HeavenTabletWardSeal>(), (4,1) => ModContent.ItemType<HeavenLawArbalest>(),
        (4,2) => ModContent.ItemType<BrokenHeavenDecree>(), (4,3) => ModContent.ItemType<CelestialPuppetToken>(),
        (5,0) => ModContent.ItemType<MoonboneDharmaSword>(), (5,1) => ModContent.ItemType<StarCalamityMechanismCase>(),
        (5,2) => ModContent.ItemType<ArchiveStarCodex>(), (5,3) => ModContent.ItemType<ArchivedImmortalSoulContract>(),
        _ => 0
    };
    private static IEnumerable<string> CraftingGuidance(Player player, int type)
    {
        var explainedMaterials = new HashSet<int>();
        Recipe[] recipes = Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled).ToArray();
        // Alternative recipes are independent plans. Within each one, reserve equipment first,
        // then spend the remaining counts on missing stations in prerequisite order.
        var candidates = recipes.Where(recipe => recipe.createItem.type == type).Select(recipe =>
        {
            int[] available = InventoryCounts(player);
            return (Recipe: recipe, Missing: MissingIngredients(player, recipe, available), Available: available);
        }).ToArray();
        // Equipment gets the standalone source hint when a station needs the same material.
        var stationMaterials = candidates.SelectMany(entry => ConcreteMissing(entry.Recipe, entry.Missing)).ToHashSet();
        foreach (var (recipe, missing, available) in candidates) {
            var explainedStations = new HashSet<int>();
            yield return Text("Recipe", RecipeIngredients(recipe), RecipeStations(recipe));
            yield return InventoryGuidance(recipe, missing);
            if (recipe.Conditions.Count > 0) yield return Text("Conditions",string.Join(", ",recipe.Conditions.Select(c => c.Description.Value)));
            foreach (int tile in recipe.requiredTile)
                foreach (string stationHint in StationGuidance(player, recipes, tile, explainedStations, stationMaterials, available))
                    yield return stationHint;
            foreach (int material in ConcreteMissing(recipe, missing).Where(explainedMaterials.Add))
                foreach (string source in MaterialSources(player, material, false))
                    yield return source;
            foreach (var deficit in missing.Where(entry => ContractComponentInput(entry.Type) != 0))
            {
                string component = ComponentGuidance(player, recipes, recipe, deficit, available, stationMaterials);
                if (component.Length > 0) yield return component;
            }
        }
    }

    private static (Item Item, bool Active) FindContract(Player player, int type)
    {
        bool Matches(Item item) => item is { IsAir: false } && item.type == type;
        Item stored = null;
        for (int slot = 3; slot < 10; slot++)
        {
            if (Matches(player.armor[slot]))
            {
                if (player.IsItemSlotUnlockedAndUsable(slot)) return (player.armor[slot], true);
                stored ??= player.armor[slot];
            }
            if (Matches(player.armor[slot + 10])) stored ??= player.armor[slot + 10];
        }

        using var playerContext = new Main.CurrentPlayerOverride(player);
        var loader = LoaderManager.Get<AccessorySlotLoader>();
        foreach (ModAccessorySlot slot in ModContent.GetContent<ModAccessorySlot>())
        {
            if (Matches(slot.FunctionalItem))
            {
                if (loader.ModdedIsSpecificItemSlotUnlockedAndUsable(slot.Type, player, vanity: false))
                    return (slot.FunctionalItem, true);
                stored ??= slot.FunctionalItem;
            }
            if (Matches(slot.VanityItem)) stored ??= slot.VanityItem;
        }
        return (stored, false);
    }

    private static (Item Item, string Hint) FindStoredEquipment(Player player, int type, int path)
    {
        if (path == 3)
        {
            var (contract, active) = FindContract(player, type);
            if (contract != null)
                return (contract, Text(active ? "EquippedContract" : "StoredContract", contract.AffixName()));

            for (int page = 0; page < player.Loadouts.Length; page++)
            {
                if (page == player.CurrentLoadoutIndex) continue;
                var armor = player.Loadouts[page].Armor;
                for (int slot = 3; slot < 20; slot++)
                {
                    if (slot is >= 10 and < 13) continue;
                    if (armor[slot] is { IsAir: false } item && item.type == type)
                        return (item, Text("LoadoutContract", item.AffixName(), page + 1));
                }
            }
        }

        foreach (var (bank, name) in new[] { (player.bank, ItemID.PiggyBank), (player.bank2, ItemID.Safe),
            (player.bank3, ItemID.DefendersForge), (player.bank4, ItemID.VoidVault) })
        {
            int index = Array.FindIndex(bank.item, entry => entry is { IsAir: false } && entry.type == type);
            if (index < 0) continue;
            Item found = bank.item[index];
            return (found, Text("BankEquipment", found.AffixName(), Lang.GetItemNameValue(name), index + 1));
        }
        return default;
    }

    internal static IEnumerable<string> Guidance(Player player, int stage, int path)
    {
        int type = Candidate(stage, path);
        if (type == 0) yield break;
        int slot = Array.FindIndex(player.inventory, 0, Math.Min(58, player.inventory.Length),
            entry => entry is { IsAir: false } && entry.type == type);
        var (stored, hintText) = slot < 0 ? FindStoredEquipment(player, type, path) : default;
        Item item = slot >= 0 ? player.inventory[slot] : stored ?? new Item(type);
        yield return Text("Header", Text("Stage" + stage), Text("Path" + path), Lang.GetItemNameValue(type));
        if (slot >= 0)
            yield return Text("Carried", slot + 1, item.AffixName());
        else if (stored != null)
            yield return hintText;
        else
            foreach (string hint in CraftingGuidance(player, type)) yield return hint;

        if (item.ModItem is CultivationWeaponItem weapon)
        {
            var state = player.GetModPlayer<XianXiaPlayer>();
            int baseCost = weapon.GetSpiritCost(player);
            int cost = state.GetSpiritualEnergyCost(baseCost);
            yield return Text(slot >= 0 || stored != null ? "CarriedSpirit" : "Spirit", cost);
            if (weapon.RequiredRealm != CultivationStage.None)
            {
                if (state.cultivationStage < weapon.RequiredRealm)
                    yield return Text("WeaponRealm", CultivationStatusText.StageName(weapon.RequiredRealm));
                string progression = weapon.WorldProgressionFailure();
                if (progression.Length > 0)
                    yield return Language.GetTextValue("Mods.XianXia.Progression." + progression);
            }
            if (!state.CanConsumeSpiritualEnergy(baseCost))
                yield return Text("WeaponEnergy", state.spiritualEnergy, cost);
            if (weapon.DeploysArray)
            {
                if (player.ownedProjectileCounts[item.shoot] > 0)
                    yield return Text("WeaponArrayActive");
                if (state.arrayDeploymentCooldown > 0)
                    yield return Text("WeaponArrayCooldown", (state.arrayDeploymentCooldown + 59) / 60);
            }
        }
        else if (item.useAmmo == AmmoID.Arrow)
        {
            yield return Text("Arrows");
            if (!player.HasAmmo(item))
                yield return Text("NoArrows");
        }
        else if (item.DamageType == DamageClass.Summon && ContentSamples.ProjectilesByType.TryGetValue(item.shoot,out var projectile))
        {
            yield return Text("Summon",item.mana,projectile.minionSlots);
            string blocker = item.ModItem switch
            {
                SpiritContractItem contract => contract.CurrentSummonBlocker(player),
                SmallArtifactPendant => SpiritSummonRequirements.Describe(player, item, 1f),
                _ => ""
            };
            if (blocker.Length > 0)
                yield return blocker;
        }
        if (slot < 0 && stored == null) yield return Text("Caution");
    }
}
