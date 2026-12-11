using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Items.Materials;
using XianXia.Common.Items;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Fishing;

namespace XianXia.Common.Systems;

public static class CultivationFishingRules
{
    internal static bool AllowsHoney => Main.notTheBeesWorld;

    internal static IEnumerable<(ModBiome Biome, CultivationFishingCrate Crate)> CrateSites()
    {
        yield return (ModContent.GetInstance<MoonboneAbyssBiome>(), ModContent.GetInstance<MoonboneFishingCrate>());
        yield return (ModContent.GetInstance<FallenHeavenPalaceBiome>(), ModContent.GetInstance<HeavenFishingCrate>());
        yield return (ModContent.GetInstance<TenThousandSectsRuinsBiome>(), ModContent.GetInstance<SectFishingCrate>());
        yield return (ModContent.GetInstance<ThunderMarshCloudsBiome>(), ModContent.GetInstance<ThunderFishingCrate>());
        yield return (ModContent.GetInstance<StarAbyssRiftBiome>(), ModContent.GetInstance<StarAbyssFishingCrate>());
        yield return (ModContent.GetInstance<SunkenFurnaceVeinBiome>(), ModContent.GetInstance<FurnaceFishingCrate>());
        yield return (ModContent.GetInstance<GreenwoodHerbGardenBiome>(), ModContent.GetInstance<GreenwoodFishingCrate>());
        yield return (ModContent.GetInstance<ShallowSpiritVeinsBiome>(), ModContent.GetInstance<SpiritVeinFishingCrate>());
    }

    public static string GetGuidance(bool hardmode, bool plantera, bool golem, bool moonLord)
    {
        int tier = 4;
        while (tier > 0 && !Allows(tier, hardmode, plantera, golem, moonLord)) tier--;
        const string prefix = "Mods.XianXia.FishingGuide.";
        var sites = CrateSites().Reverse().ToArray();
        string separator = Language.GetTextValue(prefix + "BiomeSeparator");
        string guide = Language.GetTextValue(prefix + "Guide",
            string.Join(separator, sites.Where(site => site.Crate.ProgressionTier <= tier).Select(site => site.Biome.DisplayName.Value)),
            Items.CultivationFishingCrate.StoneMin, Items.CultivationFishingCrate.StoneMax,
            Items.CultivationFishingCrate.MaterialMin, Items.CultivationFishingCrate.MaterialMax,
            Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),
            Language.GetTextValue(prefix + (AllowsHoney ? "WaterOrHoney" : "WaterOnly")));
        if (tier == 4) return guide;

        string failure = OpeningFailure(tier + 1, hardmode, plantera, golem, moonLord);
        return guide + "\n" + Language.GetTextValue(prefix + "NextUnlock",
            string.Join(separator, sites.Where(site => site.Crate.ProgressionTier == tier + 1).Select(site => site.Biome.DisplayName.Value)),
            Language.GetTextValue(prefix + failure));
    }
    public static string OpeningFailure(int tier, bool hardmode, bool plantera, bool golem, bool moonLord)
    {
        if (tier < 0 || tier > 4) return "Unavailable";
        if (tier >= 1 && !hardmode) return "RequiresHardmode";
        if (tier >= 2 && !plantera) return "RequiresPlantera";
        if (tier >= 3 && !golem) return "RequiresGolem";
        if (tier >= 4 && !moonLord) return "RequiresMoonLord";
        return "";
    }
    public static bool Allows(int tier, bool hardmode, bool plantera, bool golem, bool moonLord) =>
        OpeningFailure(tier, hardmode, plantera, golem, moonLord).Length == 0;
}
