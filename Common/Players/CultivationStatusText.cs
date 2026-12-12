using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Construction;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles;

namespace XianXia.Common.Players;

/// <summary>Read-only presentation of the player's current replicated cultivation state.</summary>
public static class CultivationStatusText
{
    public static string StageName(CultivationStage stage) => Language.GetTextValue(
        "Mods.XianXia.CultivationStatus.Realms." + (stage >= CultivationStage.None && stage <= CultivationStage.DaoSevering ? stage : CultivationStage.None));

    public static string Summary(XianXiaPlayer player) => Summary(player, includeDiscoveryDetails: true);

    internal static string Summary(XianXiaPlayer player, bool includeDiscoveryDetails)
    {
        string resource = Language.GetTextValue("Mods.XianXia.CultivationStatus.Resources",
            StageName(player.cultivationStage), player.spiritualEnergy, player.maxSpiritualEnergy, player.spiritPressure);
        string trial;
        if (player.tribulationTimer > 0)
            trial = ActiveTrialText(player);
        else if (player.CanRetryTribulation())
            trial = RetryTrialText();
        else
            trial = Language.GetTextValue("Mods.XianXia.CultivationStatus.NoActiveTrial");
        string summary = resource + "\n" + trial + "\n" + WeaknessText(player);
        if (player.cultivationStage == CultivationStage.None && includeDiscoveryDetails)
            summary += "\n" + (player.discoveredSpiritualEnergy
                ? Language.GetTextValue("Mods.XianXia.CultivationStatus.DiscoveryFound", StageName(CultivationStage.QiAwakening),
                    global::XianXia.Content.Items.Consumables.QiDrawingTalisman.SpiritStoneCost,
                    global::XianXia.Content.Items.Consumables.QiDrawingTalisman.SpiritGelCost,
                    NpcName("WanderingSpiritSlime"), ItemName("SpiritVeinFishingCrate"),
                    ItemName("LowGradeSpiritStone"), ItemName("SpiritGel"), ItemName("QiDrawingTalisman"),
                    Lang.GetItemNameValue(ItemID.WorkBench))
                : Language.GetTextValue("Mods.XianXia.CultivationStatus.DiscoverySeek",
                    ItemName("SpiritVeinFishingCrate"), ItemName("LowGradeSpiritStone"))) + " " + ArtificialSpiritVeinHint();
        return summary + ActiveTrialAdviceSuffix(player);
    }

    internal static string ArtificialSpiritVeinHint() =>
        Language.GetTextValue("Mods.XianXia.CultivationStatus.ArtificialSpiritVein",
            SpiritVeinBiomeBlock.BlocksPerCraft, ShallowSpiritVeinsBiome.RequiredTiles, ItemName("SpiritVeinBiomeBlock"),
            Lang.GetItemNameValue(ItemID.StoneBlock), Lang.GetItemNameValue(ItemID.FallenStar),
            Lang.GetItemNameValue(ItemID.WorkBench));

    internal static string ActiveTrialText(XianXiaPlayer player)
    {
        int seconds = Seconds(player.tribulationTimer);
        var kind = player.tribulationKind;
        return kind is >= XianXiaPlayer.TribulationKind.Minor and <= XianXiaPlayer.TribulationKind.DaoSevering
            ? Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTypedTrial",
                Language.GetTextValue($"Mods.XianXia.CultivationStatus.TrialKinds.{kind}"), seconds)
            : Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTrial", seconds);
    }

    internal static string ActiveTrialAdviceSuffix(XianXiaPlayer player)
    {
        if (player.tribulationTimer <= 0) return "";
        return player.tribulationKind switch
        {
            XianXiaPlayer.TribulationKind.Minor => "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.MinorTrialAdvice"),
            XianXiaPlayer.TribulationKind.HeartDemon => "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.HeartDemonTrialAdvice"),
            XianXiaPlayer.TribulationKind.HeavenTablet => "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.HeavenTabletTrialAdvice"),
            XianXiaPlayer.TribulationKind.DaoSevering => "\n" + Language.GetTextValue("Mods.XianXia.CultivationStatus.DaoSeveringTrialAdvice"),
            _ => ""
        };
    }

    internal static string RetryTrialText() =>
        Language.GetTextValue("Mods.XianXia.CultivationStatus.RetryTrial");

    internal static string WeaknessText(XianXiaPlayer player) =>
        Language.GetTextValue("Mods.XianXia.CultivationStatus.Weakness", Seconds(player.tribulationWeakness));

    internal static string BreakthroughSource(CultivationStage target)
    {
        string key = "Mods.XianXia.BreakthroughGuide.Sources." + target;
        return target switch {
            CultivationStage.QiAwakening => Language.GetTextValue(key,
                global::XianXia.Content.Items.Consumables.QiDrawingTalisman.SpiritStoneCost,
                global::XianXia.Content.Items.Consumables.QiDrawingTalisman.SpiritGelCost, ItemName("SpiritVeinFishingCrate"),
                ItemName("LowGradeSpiritStone"), ItemName("SpiritGel"), ItemName("QiDrawingTalisman"),
                Lang.GetItemNameValue(ItemID.WorkBench), StageName(CultivationStage.QiAwakening)),
            CultivationStage.QiCondensation => string.Join(" ", QiCondensationSources()),
            CultivationStage.Foundation => FoundationRecipeHint() + " " + FoundationStoneOptions() + " "
                + FoundationCoreSource() + " " + Language.GetTextValue(key,
                ItemName("GreenwoodFishingCrate"), ItemName("FurnaceFishingCrate"),
                ItemName("FurnaceBiomeBlock"), SunkenFurnaceVeinBiome.RequiredTiles, NpcName("FurnaceAshGolem"),
                NpcName("TribulationCloudAvatar"), NpcName("GardenWarden"), ItemName("SummonThunderCallingJade"),
                ItemName("ThunderBiomeBlock"), ThunderMarshCloudsBiome.RequiredTiles),
            CultivationStage.GoldenCore => string.Join(" ", GoldenCoreCrystalSources()) + " " + Language.GetTextValue(key,
                ItemName("StarAbyssBiomeBlock"), StarAbyssRiftBiome.RequiredTiles, ItemName("StarAbyssFishingCrate"),
                ItemName("StarAbyssMembrane"), ItemName("SummonStarAbyssMembrane"), NpcName("BlackFurnaceIronGolem")),
            CultivationStage.NascentSoul => string.Join(" ", OldHeavenDaoScrollSources()) + " " + Language.GetTextValue(key,
                NpcName("FormlessSwordSoul"), StageName(CultivationStage.GoldenCore), ItemName("SectTrialToken"),
                NpcName("ThunderMarshJiao"), ItemName("SectRuinBiomeBlock"), TenThousandSectsRuinsBiome.RequiredTiles,
                ItemName("SectFishingCrate"), ItemName("SummonSectTrialToken")),
            CultivationStage.SpiritSevering => string.Join(" ", HeavenDaoFragmentSources()) + " " + Language.GetTextValue(key,
                NpcName("HeavenTabletGuardian"), NpcName("FormlessSwordSoul"), ItemName("FallenHeavenBiomeBlock"), FallenHeavenPalaceBiome.RequiredTiles,
                ItemName("HeavenFishingCrate"), ItemName("HeavenTabletRubbing"), ItemName("SummonHeavenTabletRubbing"),
                StageName(CultivationStage.NascentSoul)),
            CultivationStage.Tribulation => string.Join(" ", MoonboneSources()) + " " + Language.GetTextValue(key,
                NpcName("BrokenHeavenInspector"), NpcName("HeavenTabletGuardian"),
                ItemName("SummonHeavenTabletRubbingBrokenHeavenInspector"), ItemName("MoonboneBiomeBlock"),
                MoonboneAbyssBiome.RequiredTiles, NpcName("MoonboneCultivator"), ItemName("Moonbone")),
            CultivationStage.DaoSevering => string.Join(" ", DaoSeveringDustSources()) + " " + Language.GetTextValue(key,
                ItemName("SummonMoonboneRitualTalisman"), ItemName("SummonMoonboneRitualTalismanOldHeavenDaoCore"),
                ItemName("MoonboneRitualTalisman"), ItemName("MoonboneBiomeBlock"), MoonboneAbyssBiome.RequiredTiles,
                ItemName("Moonbone"), ItemName("LowGradeSpiritStone"), Lang.GetItemNameValue(ItemID.WorkBench),
                Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.DemonAltar")),
            _ => Language.GetTextValue(key)
        };
    }

    internal static string FoundationRecipeHint() => Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.FoundationRecipe",
        global::XianXia.Content.Items.Materials.FoundationPill.GreenwoodRootCost,
        global::XianXia.Content.Items.Materials.FoundationPill.FurnaceSlagCost);

    internal static string FoundationStoneOptions() => Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.FoundationStoneOptions",
        global::XianXia.Content.Items.Materials.FoundationPill.SpiritStoneCost,
        global::XianXia.Content.Items.Materials.FoundationPill.CoreRecipeStoneCost, ItemName("LowGradeSpiritCore"));

    internal static string[] QiCondensationSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.QiCondensationRecipe",
            global::XianXia.Content.Items.Materials.QiCondensingPill.GreenwoodRootCost,
            global::XianXia.Content.Items.Materials.QiCondensingPill.SpiritStoneCost),
        ShopHousingSource("QiCondensationVendor", ModContent.GetInstance<HerbSectApprentice>()),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.QiCondensationGarden",
            NpcName("HerbGardenVineSpirit"), ItemName("GreenwoodFishingCrate")),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.QiCondensationArtificialGarden",
            ItemName("GreenwoodBiomeBlock"), GreenwoodHerbGardenBiome.RequiredTiles)
    ];

    private static string ShopHousingSource(string key, CultivationTownNPC resident)
    {
        var (stage, item, _) = resident.MoveInRequirements;
        return Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources." + key,
            Lang.GetNPCNameValue(resident.Type), StageName(stage.Value), Lang.GetItemNameValue(item));
    }

    internal static string FoundationCoreSource() => Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.FoundationCoreSource",
        NpcName("SpiritVeinWyrm"));

    internal static string[] GoldenCoreCrystalSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.GoldenCoreGate",
            NpcName("AbyssalStarWomb"), StageName(CultivationStage.Foundation)),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.GoldenCoreRiftSource",
            NpcName("StarEclipsedCultivator"), NaturalTileName<StarAbyssCrystalTile>()),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.GoldenCoreBossSource",
            NpcName("AbyssalStarWomb"), ItemName("AbyssalStarWombBag"))
    ];
    internal static string[] OldHeavenDaoScrollSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.NascentSoulGate", NpcName("FormlessSwordSoul")),
        ShopHousingSource("NascentSoulShop", ModContent.GetInstance<ArchiveScrollSpirit>()),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.NascentSoulCommission",
            NpcName("FormlessSwordSoul"), NpcName("ArchiveScrollSpirit"))
    ];

    internal static string[] HeavenDaoFragmentSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.SpiritSeveringGate", NpcName("HeavenTabletGuardian")),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.SpiritSeveringPalaceSource",
            NpcName("CelestialPuppet"), NaturalTileName<FallenHeavenJadeTile>()),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.SpiritSeveringBossSource",
            NpcName("HeavenTabletGuardian"), NpcName("BrokenHeavenInspector")),
        HeavenDaoFragmentVendorSource()
    ];

    private static string HeavenDaoFragmentVendorSource()
    {
        var messenger = ModContent.GetInstance<FallenHeavenMessenger>();
        var (stage, _, boss) = messenger.MoveInRequirements;
        return Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.SpiritSeveringVendor",
            Lang.GetNPCNameValue(messenger.Type), NpcName("HeavenTabletGuardian"), StageName(stage.Value),
            Language.GetTextValue(CultivationBossNames.DisplayKey(boss)));
    }

    internal static string[] MoonboneSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.TribulationGate",
            NpcName("BrokenHeavenInspector"), ItemName("Moonbone"), StageName(CultivationStage.Tribulation)),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.TribulationAbyssSource",
            NpcName("MoonboneCultivator"), ItemName("Moonbone"), NaturalTileName<MoonboneTile>()),
        MoonboneFishingHint()
    ];

    internal static string MoonboneConversionHint() =>
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.MoonboneConversion",
            global::XianXia.Content.Items.Materials.Moonbone.ColdMoonDustCost,
            ItemName("ColdMoonDust"), ItemName("Moonbone"), Lang.GetItemNameValue(ItemID.WorkBench));

    internal static string MoonboneFishingHint() =>
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.TribulationFishingSource",
            ItemName("MoonboneFishingCrate"), ItemName("ColdMoonDust")) + " " + MoonboneConversionHint();

    internal static string NaturalTileName<T>() where T : ModTile => ModContent.GetInstance<T>().GetLocalization("MapEntry").Value;

    internal static string[] DaoSeveringDustSources() =>
    [
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.DaoSeveringGate",
            NpcName("MoonboneImmortal"), NpcName("OldHeavenDaoCore"), StageName(CultivationStage.Tribulation)),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.DaoSeveringAbyssSource", NpcName("ArchivedImmortalSoul")),
        Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Sources.DaoSeveringBossSource",
            NpcName("MoonboneImmortal"), NpcName("OldHeavenDaoCore"))
    ];

    private static string NpcName(string name) => Language.GetTextValue("Mods.XianXia.NPCs." + name + ".DisplayName");
    private static string ItemName(string name) => Language.GetTextValue("Mods.XianXia.Items." + name + ".DisplayName");

    private static int Seconds(int ticks) => (int)Math.Ceiling(Math.Max(0, ticks) / 60d);
}
