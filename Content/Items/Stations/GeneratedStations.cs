using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Content.Items.Stations;

public class EarthClayFurnace : ModItem
{
    public const int ClayCost = 20, StoneCost = 15, WoodCost = 10;
    internal static string RecipeHint() => Terraria.Localization.Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.EarthClayFurnaceRecipe",
        Lang.GetItemNameValue(ModContent.ItemType<EarthClayFurnace>()), Lang.GetItemNameValue(ItemID.WorkBench),
        ClayCost, Lang.GetItemNameValue(ItemID.ClayBlock), StoneCost, Lang.GetItemNameValue(ItemID.StoneBlock), WoodCost);
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(silver: 50);
        Item.rare = ItemRarityID.White;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.EarthClayFurnaceTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(ItemID.ClayBlock, ClayCost).AddIngredient(ItemID.StoneBlock, StoneCost)
            .AddRecipeGroup(RecipeGroupID.Wood, WoodCost).AddTile(TileID.WorkBenches).Register();
    }
}

public class SimpleTalismanTable : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(silver: 50);
        Item.rare = ItemRarityID.White;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.SimpleTalismanTableTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood, 15).AddIngredient(ItemID.Book, 1).AddTile(TileID.WorkBenches).Register();
    }
}

public class StarPatternCauldron : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(gold: 2);
        Item.rare = ItemRarityID.LightRed;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.StarPatternCauldronTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<global::XianXia.Content.Items.Materials.StarEclipseCrystal>(8)
            .AddIngredient(ItemID.HellstoneBar, 10)
            .AddTile(ModContent.TileType<AlchemyCauldronTile>()).Register();
    }
}

public class ThunderPatternForge : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(gold: 2);
        Item.rare = ItemRarityID.LightRed;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.ThunderPatternForgeTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<global::XianXia.Content.Items.Materials.TribulationCloudDew>(8)
            .AddRecipeGroup(global::XianXia.Common.Systems.StationRecipeGroups.HardmodeAnvil).AddTile(TileID.MythrilAnvil).Register();
    }
}

public class SectTrialAltar : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(gold: 2);
        Item.rare = ItemRarityID.Lime;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.SectTrialAltarTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<global::XianXia.Content.Items.Materials.SectTrialToken>(4)
            .AddIngredient<global::XianXia.Content.Items.Materials.ArtifactBlankShard>(8)
            .AddTile(ModContent.TileType<ArtifactForgeTile>()).Register();
    }
}

public class HeavenFireFurnace : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(gold: 5);
        Item.rare = ItemRarityID.Yellow;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.HeavenFireFurnaceTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<global::XianXia.Content.Items.Materials.HeavenDaoFragment>(12)
            .AddRecipeGroup(global::XianXia.Common.Systems.StationRecipeGroups.HardmodeForge).AddTile(TileID.MythrilAnvil).Register();
    }
}

public class DaoSeveringAltar : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 32; Item.height = 32;
        Item.maxStack = 99; Item.useTurn = true; Item.autoReuse = true;
        Item.useStyle = ItemUseStyleID.Swing; Item.useTime = 10; Item.useAnimation = 15;
        Item.consumable = true; Item.value = Item.buyPrice(gold: 10);
        Item.rare = ItemRarityID.Red;
        Item.createTile = ModContent.TileType<global::XianXia.Content.Tiles.Stations.DaoSeveringAltarTile>();
    }
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<global::XianXia.Content.Items.Materials.DaoSeveringDust>(12)
            .AddIngredient<global::XianXia.Content.Items.Materials.Moonbone>(8)
            .AddTile(ModContent.TileType<global::XianXia.Content.Tiles.Stations.HeavenFireFurnaceTile>()).Register();
    }
}
