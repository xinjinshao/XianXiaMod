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
            (Key: "AbyssalStarWombLamp", English: "Abyssal Star Womb Lamp", Chinese: "星渊胎主灯",
                EnglishTip: "Placeable lamp. Connect it to wiring", ChineseTip: "可放置的灯具。连接电线"),
            (Key: "BlackFurnaceIronGolemPet", English: "Black Furnace Iron Golem Pet", Chinese: "玄炉铁傀宠物",
                EnglishTip: "Summons a miniature Black Furnace Iron Golem", ChineseTip: "召唤一只迷你玄炉铁傀"),
            (Key: "MedicineKingCauldronDecoration", English: "Medicine King Cauldron", Chinese: "药王鼎",
                EnglishTip: "Placeable decoration", ChineseTip: "药王丹鼎造型的可放置摆设"),
            (Key: "SmallTabletPet", English: "Small Tablet Pet", Chinese: "小天碑宠物",
                EnglishTip: "Summons a small heavenly tablet", ChineseTip: "召唤一块小天碑"),
            (Key: "SpiritVeinWyrmTrophy", English: "Spirit Vein Wyrm Trophy", Chinese: "灵脉蠕虫战旗",
                EnglishTip: "Placeable trophy", ChineseTip: "纪念灵脉蠕虫的可放置战利品"),
            (Key: "TornTalismanPaper", English: "Torn Talisman Paper", Chinese: "残符纸",
                EnglishTip: "Scrap paper from a talisman bat", ChineseTip: "符纸蝠掉落的残破符纸"),
            (Key: "SpiritVeinIncense", English: "Spirit Vein Incense", Chinese: "灵脉香",
                EnglishTip: "Summons the Spirit Vein Wyrm at any time or location. No cultivation realm required.",
                ChineseTip: "可在任意时间和地点召唤灵脉蠕虫，无修行境界要求。"),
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
