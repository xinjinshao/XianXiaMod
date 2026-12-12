using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Content.Items.Construction;

public abstract class ConstructedBiomeBlock : ModItem
{
    protected abstract int Tile { get; }
    protected abstract int Ingredient { get; }
    protected abstract int Amount { get; }
    protected abstract int RequiredTiles { get; }
    protected abstract int CountNearbyTiles(Player player);
    protected virtual Condition Gate => null;
    internal Condition UnmetCraftingGate => Gate is { } gate && !gate.IsMet() ? gate : null;
    protected virtual int CoreIngredient => ModContent.ItemType<LowGradeSpiritStone>();
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(Tile);
        Item.width = Item.height = 32;
        Item.maxStack = 9999;
        Item.value = 0;
        Item.rare = ItemRarityID.White;
    }
    public override void AddRecipes()
    {
        Recipe recipe = CreateRecipe(Amount).AddIngredient(Ingredient, Amount)
            .AddIngredient(CoreIngredient).AddTile(TileID.WorkBenches);
        if (Gate != null) recipe.AddCondition(Gate);
        recipe.Register();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int batches = (RequiredTiles + Amount - 1) / Amount;
        string text = Language.GetTextValue("Mods.XianXia.ConstructionGuide.Activation", RequiredTiles, batches, Amount,
            Lang.GetItemNameValue(ItemID.WorkBench));
        tooltips.Add(new TooltipLine(Mod, "BiomeActivation", text));
        tooltips.Add(new TooltipLine(Mod, "BiomeMaterials",
            Language.GetTextValue("Mods.XianXia.ConstructionGuide.Materials",
                Lang.GetItemNameValue(Ingredient), batches * Amount, Lang.GetItemNameValue(CoreIngredient), batches)));
        if (UnmetCraftingGate is { } gate)
            tooltips.Add(new TooltipLine(Mod, "BiomeRecipeGate",
                Language.GetTextValue("Mods.XianXia.ConstructionGuide.RecipeGate", gate.Description.Value)));
        if (!Main.gameMenu && Main.netMode != NetmodeID.Server && ServerBiomePlayer.TryScanCenter(Main.LocalPlayer, out _))
        {
            int count = CountNearbyTiles(Main.LocalPlayer);
            int remaining = System.Math.Max(0, RequiredTiles - count);
            string key = remaining == 0 ? "BiomeReady" : "BiomeProgress";
            tooltips.Add(new TooltipLine(Mod, "BiomeProgress",
                Language.GetTextValue("Mods.XianXia.ConstructionGuide." + key, count, RequiredTiles, remaining)));
            if (remaining > 0)
            {
                int carried = System.Math.Min(remaining, Main.LocalPlayer.CountItem(Type, remaining));
                if (carried > 0)
                {
                    int missingBatches = (remaining - carried + Amount - 1) / Amount;
                    string inventoryKey = missingBatches == 0 ? "BiomeInventoryReady"
                        : UnmetCraftingGate == null ? "BiomeInventoryCraft" : "BiomeInventory";
                    tooltips.Add(new TooltipLine(Mod, "BiomeInventory", Language.GetTextValue(
                        "Mods.XianXia.ConstructionGuide." + inventoryKey, carried, remaining, missingBatches, Amount)));
                }
            }
        }
    }
}

public class SpiritVeinBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => ShallowSpiritVeinsBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => ShallowSpiritVeinsBiome.CountNearbyTiles(player);
    public const int BlocksPerCraft = 40;

    public override string Texture => "XianXia/Content/Items/Materials/LowGradeSpiritStone";
    protected override int CoreIngredient => ItemID.FallenStar;
    protected override int Tile => ModContent.TileType<SpiritVeinConstructedTile>();
    protected override int Ingredient => ItemID.StoneBlock;
    protected override int Amount => BlocksPerCraft;
}

public class GreenwoodBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => GreenwoodHerbGardenBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => GreenwoodHerbGardenBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/GreenwoodRoot";
    protected override int Tile => ModContent.TileType<GreenwoodConstructedTile>();
    protected override int Ingredient => ItemID.DirtBlock;
    protected override int Amount => 100;
}

public class FurnaceBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => SunkenFurnaceVeinBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => SunkenFurnaceVeinBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/FurnaceSlagIron";
    protected override int Tile => ModContent.TileType<FurnaceConstructedTile>();
    protected override int Ingredient => ItemID.AshBlock;
    protected override int Amount => 100;
}

public class ThunderBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => ThunderMarshCloudsBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => ThunderMarshCloudsBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/TribulationCloudDew";
    protected override int Tile => ModContent.TileType<ThunderConstructedTile>();
    protected override int Ingredient => ItemID.Cloud;
    protected override int Amount => 100;
}

public class StarAbyssBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => StarAbyssRiftBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => StarAbyssRiftBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/StarEclipseCrystal";
    protected override int Tile => ModContent.TileType<StarAbyssConstructedTile>();
    protected override int Ingredient => ItemID.StoneBlock;
    protected override int Amount => 100;
    protected override Condition Gate => Condition.Hardmode;
}

public class SectRuinBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => TenThousandSectsRuinsBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => TenThousandSectsRuinsBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/ArtifactBlankShard";
    protected override int Tile => ModContent.TileType<SectRuinConstructedTile>();
    protected override int Ingredient => ItemID.StoneBlock;
    protected override int Amount => 100;
    protected override Condition Gate => Condition.DownedPlantera;
}

public class FallenHeavenBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => FallenHeavenPalaceBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => FallenHeavenPalaceBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/HeavenDaoFragment";
    protected override int Tile => ModContent.TileType<FallenHeavenConstructedTile>();
    protected override int Ingredient => ItemID.StoneBlock;
    protected override int Amount => 100;
    protected override Condition Gate => Condition.DownedGolem;
}

public class MoonboneBiomeBlock : ConstructedBiomeBlock
{
    protected override int RequiredTiles => MoonboneAbyssBiome.RequiredTiles;
    protected override int CountNearbyTiles(Player player) => MoonboneAbyssBiome.CountNearbyTiles(player);
    public override string Texture => "XianXia/Content/Items/Materials/Moonbone";
    protected override int Tile => ModContent.TileType<MoonboneConstructedTile>();
    protected override int Ingredient => ItemID.StoneBlock;
    protected override int Amount => 100;
    protected override Condition Gate => Condition.DownedMoonLord;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(new TooltipLine(Mod, "MoonboneHunt", this.GetLocalization("Hunt").Format(
            Lang.GetNPCNameValue(ModContent.NPCType<MoonboneCultivator>()),
            Lang.GetItemNameValue(ModContent.ItemType<Moonbone>()))));
    }
}
