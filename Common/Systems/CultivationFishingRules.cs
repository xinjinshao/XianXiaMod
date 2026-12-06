using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public static class CultivationFishingRules
{
    public static string GetGuidance(bool hardmode, bool plantera, bool golem, bool moonLord)
    {
        int tier = 4;
        while (tier > 0 && !Allows(tier, hardmode, plantera, golem, moonLord)) tier--;
        const string prefix = "Mods.XianXia.FishingGuide.";
        string guide = Language.GetTextValue(prefix + "Guide",
            Language.GetTextValue(prefix + "Tier" + tier),
            Items.CultivationFishingCrate.StoneMin, Items.CultivationFishingCrate.StoneMax,
            Items.CultivationFishingCrate.MaterialMin, Items.CultivationFishingCrate.MaterialMax,
            Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()));
        if (tier == 4) return guide;

        string failure = OpeningFailure(tier + 1, hardmode, plantera, golem, moonLord);
        return guide + "\n" + Language.GetTextValue(prefix + "NextUnlock",
            Language.GetTextValue(prefix + "NextTier" + (tier + 1)), Language.GetTextValue(prefix + failure));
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
