using System;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private void AuditItemLocalization(Action<bool, string> check)
    {
        var samples = new[] {
            (Key: "SectLedger", English: "Sect Ledger", Chinese: "宗门玉简",
                EnglishTip: "Craft at a Work Bench", ChineseTip: "工作台用10木材"),
            (Key: "FoundationPill", English: "Foundation Pill", Chinese: "筑基丹",
                EnglishTip: "A pill that solidifies", ChineseTip: "稳固根基的丹药"),
            (Key: "AlchemyCauldron", English: "Alchemy Cauldron", Chinese: "炼丹炉",
                EnglishTip: "Used to refine cultivation pills", ChineseTip: "用于炼制丹药"),
            (Key: "SpiritHerbSeeds", English: "Spirit Herb Seeds", Chinese: "灵草种子",
                EnglishTip: "Plant on level dirt", ChineseTip: "种在平整泥土"),
            (Key: "CinnabarTalismanFlameItem", English: "Cinnabar Talisman Flame", Chinese: "朱砂符火",
                EnglishTip: "A talisman that burns", ChineseTip: "燃烧朱砂的符箓"),
            (Key: "SingingThunderStoneItem", English: "Singing Thunder Stone", Chinese: "鸣雷石",
                EnglishTip: "A stone that hums", ChineseTip: "蕴含雷鸣"),
        };
        var language = LanguageManager.Instance;
        var originalCulture = language.ActiveCulture;
        try {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese }) {
                language.SetLanguage(GameCulture.FromCultureName(culture));
                bool chinese = culture == GameCulture.CultureName.Chinese;
                foreach (var sample in samples) {
                    var item = Mod.Find<ModItem>(sample.Key);
                    check(Lang.GetItemNameValue(item.Type) == (chinese ? sample.Chinese : sample.English),
                        $"native {culture} item name uses translated text for {sample.Key}");
                    check(item.Tooltip.Value.StartsWith(chinese ? sample.ChineseTip : sample.EnglishTip, StringComparison.Ordinal),
                        $"native {culture} item tooltip uses translated text for {sample.Key}");
                }
            }
        } finally {
            language.SetLanguage(originalCulture);
        }
    }
}
