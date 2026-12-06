using System;
using System.Linq;
using System.Text.RegularExpressions;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditTownMoodLocalization(Action<bool, string> check)
    {
        var biome = (IShoppingBiome)ModContent.GetInstance<GreenwoodHerbGardenBiome>();
        var mod = ModContent.GetInstance<HerbSectApprentice>().Mod;
        var towns = mod.GetContent<CultivationTownNPC>().ToArray();
        check(towns.Length == 5, "native town mood audit covers five registered residents");
        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                string biomeName = Language.GetTextValue(biome.NameKey);
                string princessName = Terraria.Lang.GetNPCNameValue(NPCID.Princess);
                int count = 0;
                foreach (var town in towns)
                {
                    string prefix = Regex.Escape($"Mods.{mod.Name}.NPCs.{town.Name}.TownNPCMood.");
                    var reports = Language.FindAll(new Regex("^" + prefix + "[^.]+$"));
                    count += reports.Length;
                    check(reports.Length >= 10, $"native town mood keys are loaded for {town.Name}");
                    foreach (var report in reports)
                    {
                        string text = report.FormatWith(new { BiomeName = biomeName, NPCName = princessName });
                        check(!string.IsNullOrWhiteSpace(text) && !text.Contains('{') && !text.Contains(report.Key)
                            && (culture != GameCulture.CultureName.Chinese || report.Value.Any(c => c >= '\u4e00' && c <= '\u9fff'))
                            && (!report.Value.Contains("{BiomeName}") || text.Contains(biomeName))
                            && (!report.Value.Contains("{NPCName}") || text.Contains(princessName)),
                            $"native town mood report {report.Key} formats in {culture}: {text}");
                    }
                }
                check(count == 52, $"native town mood audit covers all 52 reports in {culture}, found {count}");
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }
}
