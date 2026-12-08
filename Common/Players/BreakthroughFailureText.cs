using Terraria.Localization;

namespace XianXia.Common.Players;

internal static class BreakthroughFailureText
{
    internal static string Format(CultivationStage target, string failure)
    {
        string key = "Mods.XianXia.Progression." + failure;
        if (failure != "BreakthroughRequiresTrial")
            return Language.GetTextValue(key);

        string boss = CultivationRules.GetRequiredBoss(target) switch
        {
            "tribulation_cloud_avatar" => "TribulationCloudAvatar",
            "abyssal_star_womb" => "AbyssalStarWomb",
            "formless_sword_soul" => "FormlessSwordSoul",
            "heaven_tablet_guardian" => "HeavenTabletGuardian",
            "broken_heaven_inspector" => "BrokenHeavenInspector",
            "old_heaven_dao_core" => "OldHeavenDaoCore",
            _ => ""
        };
        return boss.Length == 0
            ? Language.GetTextValue("Mods.XianXia.Progression.InvalidBreakthroughItem")
            : Language.GetTextValue(key, Language.GetTextValue($"Mods.XianXia.NPCs.{boss}.DisplayName"));
    }
}
