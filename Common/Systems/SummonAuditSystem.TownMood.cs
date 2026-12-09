using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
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
        bool previousRemix = Main.remixWorld;
        try
        {
            // Exercise the localized preference reports with happiness enabled. Purchases use the loaded world's pricing rules.
            Main.remixWorld = false;
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                string biomeName = Language.GetTextValue(biome.NameKey);
                string princessName = Terraria.Lang.GetNPCNameValue(NPCID.Princess);
                int count = 0;
                foreach (var town in towns)
                {
                    AuditTownEvilBiomeMood(town, culture, check);
                    AuditTownBiomePreferences(town, culture, check);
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
                check(count == 57, $"native town mood audit covers all 57 reports in {culture}, found {count}");
            }
        }
        finally
        {
            Main.remixWorld = previousRemix;
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }

    private static void AuditTownBiomePreferences(CultivationTownNPC town, GameCulture.CultureName culture,
        Action<bool, string> check)
    {
        var resident = new NPC();
        resident.SetDefaults(town.Type);
        var shopper = new Player();
        var stock = new Item(ModContent.ItemType<Content.Items.Materials.LowGradeSpiritStone>());

        long QuoteAt(IShoppingBiome biome)
        {
            SetAuditShoppingBiome(shopper, resident, biome);
            shopper.GetItemExpectedPrice(stock, out _, out long price);
            return price;
        }

        long neutralPrice = QuoteAt(new SnowBiome());
        foreach (var (biome, affection) in AuditShoppingPreferences(town))
        {
            long price = QuoteAt(biome);
            string scenario = $"{town.Name}/{culture}/{biome.GetType().Name}";
            string biomeName = ShopHelper.BiomeNameByKey(biome.NameKey);
            string expected = Language.GetText($"Mods.XianXia.NPCs.{town.Name}.TownNPCMood.{affection}Biome")
                .FormatWith(new { BiomeName = biomeName });
            string report = shopper.currentShoppingSettings.HappinessReport;
            check(biome.IsInBiome(shopper) && expected.Contains(biomeName, StringComparison.Ordinal)
                && report.Contains(expected, StringComparison.Ordinal),
                $"native town mood describes the registered biome preference for {scenario}: {report}");
            check(neutralPrice > 0 && (affection == AffectionLevel.Dislike ? price > neutralPrice : price < neutralPrice),
                $"native shop quote follows the registered biome preference for {scenario}: {price} vs {neutralPrice}");
        }
    }

    private static (IShoppingBiome Biome, AffectionLevel Affection)[] AuditShoppingPreferences(CultivationTownNPC town) =>
        town switch
        {
            HerbSectApprentice => [(new JungleBiome(), AffectionLevel.Love), (new ForestBiome(), AffectionLevel.Like),
                (new DesertBiome(), AffectionLevel.Dislike)],
            WanderingArtificer => [(new UndergroundBiome(), AffectionLevel.Love), (new ForestBiome(), AffectionLevel.Like),
                (new OceanBiome(), AffectionLevel.Dislike)],
            TribulationObserver => [(new HallowBiome(), AffectionLevel.Like), (new UndergroundBiome(), AffectionLevel.Dislike)],
            ArchiveScrollSpirit => [(new ForestBiome(), AffectionLevel.Like), (new UndergroundBiome(), AffectionLevel.Dislike)],
            FallenHeavenMessenger => [(new HallowBiome(), AffectionLevel.Love), (new ForestBiome(), AffectionLevel.Dislike)],
            _ => throw new InvalidOperationException($"Missing shopping-biome audit for {town.Name}")
        };

    private static void SetAuditShoppingBiome(Player shopper, NPC resident, IShoppingBiome biome)
    {
        int surface = (int)Main.worldSurface;
        int y = biome is UndergroundBiome ? surface + 20 : surface - 10;
        resident.homeTileX = 100;
        resident.homeTileY = y;
        resident.Center = new Vector2(1600, y * 16);
        resident.homeless = false;
        shopper.Center = resident.Center;
        shopper.ZoneSnow = biome is SnowBiome;
        shopper.ZoneJungle = biome is JungleBiome;
        shopper.ZoneDesert = biome is DesertBiome;
        shopper.ZoneBeach = biome is OceanBiome;
        shopper.ZoneHallow = biome is HallowBiome;
        shopper.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(shopper, resident);
    }

    private static void AuditTownEvilBiomeMood(CultivationTownNPC town, GameCulture.CultureName culture,
        Action<bool, string> check)
    {
        var resident = new NPC();
        resident.SetDefaults(town.Type);
        resident.Center = new Vector2(1600, 1600);
        resident.homeless = false;
        resident.homeTileX = 100;
        resident.homeTileY = 100;
        var shopper = new Player { Center = resident.Center };
        var stock = new Item(ModContent.ItemType<Content.Items.Materials.LowGradeSpiritStone>());
        shopper.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(shopper, resident);
        shopper.GetItemExpectedPrice(stock, out _, out long neutralPrice);

        foreach (IShoppingBiome biome in new IShoppingBiome[] { new CorruptionBiome(), new CrimsonBiome(), new DungeonBiome() })
        {
            shopper.ZoneCorrupt = biome is CorruptionBiome;
            shopper.ZoneCrimson = biome is CrimsonBiome;
            shopper.ZoneDungeon = biome is DungeonBiome;
            shopper.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(shopper, resident);
            shopper.GetItemExpectedPrice(stock, out _, out long evilPrice);
            string biomeName = ShopHelper.BiomeNameByKey(biome.NameKey);
            string report = shopper.currentShoppingSettings.HappinessReport;
            check(report.Contains(biomeName, StringComparison.Ordinal) && !report.Contains("TownNPCMood.", StringComparison.Ordinal)
                && !report.Contains("{BiomeName}", StringComparison.Ordinal) && !report.Contains("the the ", StringComparison.Ordinal),
                $"native evil-biome happiness reports the localized biome for {town.Name}/{culture}/{biome.GetType().Name}: {report}");
            check(evilPrice > neutralPrice && neutralPrice > 0,
                $"native evil-biome happiness raises the shop quote for {town.Name}/{culture}/{biome.GetType().Name}");
        }
    }
}
