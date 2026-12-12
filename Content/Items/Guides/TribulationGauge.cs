using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Materials;

namespace XianXia.Content.Items.Guides;

public class TribulationGauge : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 20;
        Item.useAnimation = 20;
        Item.UseSound = SoundID.Item4;
        Item.value = Item.buyPrice(silver: 50);
        Item.rare = ItemRarityID.LightRed;
    }

    public override bool? UseItem(Player player)
    {
        if (Main.myPlayer == player.whoAmI)
        {
            Main.NewText(GetStatus(player), 160, 210, 255);
        }

        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<TribulationCloudDew>(3)
            .AddIngredient<LowGradeSpiritStone>(8)
            .AddTile(TileID.WorkBenches)
            .Register();
    }

    internal static string GetStatus(Player player)
    {
        XianXiaPlayer cultivation = player.GetModPlayer<XianXiaPlayer>();
        string pressure = Gauge("Pressure").Format(cultivation.spiritPressure);
        string comprehension = Gauge("Comprehension").Format(cultivation.tribulationComprehension * 5);
        string effects = cultivation.tribulationWeakness > 0
            ? $"{comprehension} {CultivationStatusText.WeaknessText(cultivation)}"
            : comprehension;

        if (cultivation.tribulationTimer > 0)
        {
            string trial = CultivationStatusText.ActiveTrialText(cultivation);
            return $"{pressure} {trial} {Gauge("Intensity").Format(cultivation.tribulationIntensity)} {effects}"
                + CultivationStatusText.ActiveTrialAdviceSuffix(cultivation);
        }

        string warning = GaugeValue(cultivation.spiritPressure switch
        {
            >= 80 => "Danger",
            >= 50 => "Warning",
            _ => "Stable"
        });
        string status = $"{pressure} {warning} {effects}";
        return cultivation.CanRetryTribulation()
            ? $"{status}\n{SectLedger.RetryTokenGuidance(player, includeRecipe: false)}"
            : status;
    }

    private static LocalizedText Gauge(string key)
    {
        return ModContent.GetInstance<TribulationGauge>().GetLocalization($"Gauge.{key}");
    }

    private static string GaugeValue(string key)
    {
        return Gauge(key).Value;
    }
}
