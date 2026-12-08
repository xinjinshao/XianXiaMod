using Terraria.Localization;

namespace XianXia.Common.Players;

internal static class BreakthroughFailureText
{
    internal static string Format(CultivationStage target, string failure)
    {
        string key = "Mods.XianXia.Progression." + failure;
        if (failure != "BreakthroughRequiresTrial")
            return Language.GetTextValue(key);

        string bossKey = CultivationBossNames.DisplayKey(CultivationRules.GetRequiredBoss(target));
        return bossKey.Length == 0
            ? Language.GetTextValue("Mods.XianXia.Progression.InvalidBreakthroughItem")
            : Language.GetTextValue(key, Language.GetTextValue(bossKey));
    }
}
