using System.Text.Json;
using Terraria.Localization;
using XianXia.Common.Players;
int count=0;void Check(bool ok,string name){count++;if(!ok)throw new Exception(name);}
foreach(string culture in new[]{"en-US","zh-Hans"}){
 Language.NpcPrefix=culture+" localized NPC: ";
 using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"Localization","cultivation-status",culture+".hjson")));Language.Root=json.RootElement;
 using var guide=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"Localization","breakthrough-guide",culture+".hjson")));Language.GuideRoot=guide.RootElement;
 foreach(CultivationStage stage in Enum.GetValues<CultivationStage>())Check(!string.IsNullOrWhiteSpace(CultivationStatusText.StageName(stage)),"Every realm localized");
 Check(CultivationStatusText.StageName((CultivationStage)99)==CultivationStatusText.StageName(CultivationStage.None),"Unknown realm fallback");
 var p=new XianXiaPlayer{cultivationStage=CultivationStage.Foundation,spiritualEnergy=12,maxSpiritualEnergy=90,spiritPressure=37,tribulationTimer=61,tribulationWeakness=1};
 var text=CultivationStatusText.Summary(p);Check(text.Contains("12/90")&&text.Contains("37"),"Current resources");
 Check(text.Split('\n')[1]==Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTrial",2),"Rounds partial seconds up");
 foreach (var kind in Enum.GetValues<XianXiaPlayer.TribulationKind>().Where(kind => kind != XianXiaPlayer.TribulationKind.None)) {
  p.tribulationKind=kind;
  string name=Language.GetTextValue($"Mods.XianXia.CultivationStatus.TrialKinds.{kind}");
  Check(CultivationStatusText.Summary(p).Split('\n')[1]==Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTypedTrial",name,2)
    && p.tribulationKind==kind && p.tribulationTimer==61,"Active trial names the replicated kind and rounds time without mutation");
  string advice = Language.GetTextValue("Mods.XianXia.CultivationStatus.MinorTrialAdvice");
  string demonAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.HeartDemonTrialAdvice");
  string tabletAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.HeavenTabletTrialAdvice");
  string daoAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.DaoSeveringTrialAdvice");
  string expectedAdvice = kind switch {
   XianXiaPlayer.TribulationKind.Minor => "\n" + advice,
   XianXiaPlayer.TribulationKind.HeartDemon => "\n" + demonAdvice,
   XianXiaPlayer.TribulationKind.HeavenTablet => "\n" + tabletAdvice,
   XianXiaPlayer.TribulationKind.DaoSevering => "\n" + daoAdvice,
   _ => ""
  };
  Check(CultivationStatusText.ActiveTrialAdviceSuffix(p) == expectedAdvice
    && !expectedAdvice.Contains("Mods.XianXia.")
    && CultivationStatusText.Summary(p).Split('\n').Length==4
    && CultivationStatusText.Summary(p).EndsWith(expectedAdvice, StringComparison.Ordinal),
    "Each active trial kind gets distinct localized advice");
 }
 p.tribulationKind=(XianXiaPlayer.TribulationKind)99;
 Check(CultivationStatusText.Summary(p).Split('\n')[1]==Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTrial",2),"Unknown trial kind falls back to a generic timer");
 Check(text.Split('\n')[2]==Language.GetTextValue("Mods.XianXia.CultivationStatus.Weakness",1),"Weakness rounds up");
 p.tribulationTimer=0;p.tribulationWeakness=-1;Check(CultivationStatusText.Summary(p).Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.RetryTrial")),"Failed trial retry guidance");
 var previousKind = p.tribulationKind;
 p.tribulationKind=XianXiaPlayer.TribulationKind.Minor;
 Check(CultivationStatusText.ActiveTrialAdviceSuffix(p).Length==0,"Stale minor kind without an active timer has no lightning advice");
 p.tribulationKind=XianXiaPlayer.TribulationKind.HeartDemon;
 Check(CultivationStatusText.ActiveTrialAdviceSuffix(p).Length==0 && CultivationStatusText.Summary(p).Split('\n').Length==3,
  "Stale heart demon kind without an active timer adds no advice to the energy tooltip");
 p.tribulationKind=previousKind;
 p.Cleared=true;text=CultivationStatusText.Summary(p);Check(text.Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.NoActiveTrial")),"Cleared trial idle");
 Check(text.Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.Weakness",0)),"Negative weakness clamped");
 p.Cleared=false;p.cultivationStage=CultivationStage.QiAwakening;Check(CultivationStatusText.Summary(p).Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.NoActiveTrial")),"Early realm has no retry");
 Check(p.spiritualEnergy==12&&p.spiritPressure==37&&p.tribulationTimer==0&&p.tribulationWeakness==-1,"Summary read only");
 foreach(CultivationStage target in Enum.GetValues<CultivationStage>().Where(stage=>stage!=CultivationStage.None)) {
  string source=CultivationStatusText.BreakthroughSource(target);
  Check(!string.IsNullOrWhiteSpace(source) && !source.Contains('{') && !source.Contains('}'),
    "Every breakthrough source formats real bilingual text without placeholders");
 }
 Check(CultivationStatusText.BreakthroughSource(CultivationStage.QiAwakening) == Language.GetTextValue(
    "Mods.XianXia.BreakthroughGuide.Sources.QiAwakening", 3, 2, Language.NpcPrefix + "SpiritVeinFishingCrate",
    Language.NpcPrefix + "LowGradeSpiritStone", Language.NpcPrefix + "SpiritGel", Language.NpcPrefix + "QiDrawingTalisman",
    Terraria.Lang.GetItemNameValue(Terraria.ID.ItemID.WorkBench), CultivationStatusText.StageName(CultivationStage.QiAwakening)),
    "Awakening source formats shared recipe quantities, localized station, item names and destination realm");
 string condensation = CultivationStatusText.BreakthroughSource(CultivationStage.QiCondensation);
 string gardenBlock = Language.NpcPrefix + "GreenwoodBiomeBlock";
 string gardenEnemy = Language.NpcPrefix + "HerbGardenVineSpirit";
 const string sourceKey = "Mods.XianXia.BreakthroughGuide.Sources.";
 string[] condensationLines = CultivationStatusText.QiCondensationSources();
 Check(condensationLines.SequenceEqual(new[] {
    Language.GetTextValue(sourceKey + "QiCondensationRecipe", 3, 5),
    Language.GetTextValue(sourceKey + "QiCondensationVendor", Language.NpcPrefix + "HerbSectApprentice",
        CultivationStatusText.StageName(CultivationStage.QiAwakening), Language.NpcPrefix + "GreenwoodRoot"),
    Language.GetTextValue(sourceKey + "QiCondensationGarden", gardenEnemy, Language.NpcPrefix + "GreenwoodFishingCrate"),
    Language.GetTextValue(sourceKey + "QiCondensationArtificialGarden", gardenBlock, 120)
 }) && condensation == string.Join(" ", condensationLines),
    "Condensation source formats shared recipe quantities, localized crate, construction block and enemy");
 Check(condensation.Contains(gardenBlock) && condensation.Contains(gardenEnemy)
    && condensation.Contains(culture == "zh-Hans" ? "至少120块" : "at least 120")
    && !CultivationStatusText.BreakthroughSource(CultivationStage.QiAwakening).Contains(gardenBlock),
    "Artificial Greenwood Garden alternative appears at condensation with the activation threshold");
 Check(condensation.Contains(Language.NpcPrefix + "HerbSectApprentice")
    && condensation.Contains(CultivationStatusText.StageName(CultivationStage.QiAwakening))
    && condensation.Contains(culture == "zh-Hans" ? "合适的房屋" : "suitable housing")
    && !condensation.Contains("{6}") && !condensation.Contains("{7}"),
    "Condensation guide links the root seller to the localized first realm and housing.");
 string foundation = CultivationStatusText.BreakthroughSource(CultivationStage.Foundation);
 Check(foundation == Language.GetTextValue(sourceKey+"FoundationRecipe",4,4)
  + " " + Language.GetTextValue(sourceKey+"FoundationStoneOptions",10,6,Language.NpcPrefix+"LowGradeSpiritCore")
  + " " + Language.GetTextValue(sourceKey+"FoundationCoreSource",Language.NpcPrefix+"SpiritVeinWyrm")
  + " " + Language.GetTextValue(sourceKey+"Foundation",
  Language.NpcPrefix+"GreenwoodFishingCrate",Language.NpcPrefix+"FurnaceFishingCrate",
  Language.NpcPrefix+"FurnaceBiomeBlock",120,Language.NpcPrefix+"FurnaceAshGolem",
  Language.NpcPrefix+"TribulationCloudAvatar",Language.NpcPrefix+"GardenWarden",Language.NpcPrefix+"SummonThunderCallingJade",
  Language.NpcPrefix+"ThunderBiomeBlock",100),"Foundation source formats both recipes, material sources and its boss gate");
 Check(foundation.Contains(culture == "zh-Hans" ? "至少120块" : "at least 120")
    && foundation.Contains(Language.NpcPrefix + "FurnaceAshGolem")
    && !condensation.Contains(Language.NpcPrefix + "FurnaceBiomeBlock"),
    "Artificial furnace route appears at foundation and names its material source");
 string goldenCore = CultivationStatusText.BreakthroughSource(CultivationStage.GoldenCore);
 Check(foundation.Contains(culture == "zh-Hans" ? "至少100块" : "at least 100")
    && foundation.Contains(Language.NpcPrefix + "SummonThunderCallingJade")
    && !condensation.Contains(Language.NpcPrefix + "SummonThunderCallingJade"),
    "Foundation guide names the summon and artificial Thunder Marsh threshold");
 Check(goldenCore.Contains(culture == "zh-Hans" ? "夜晚" : "at night")
    && goldenCore.Contains(Language.NpcPrefix + "BlackFurnaceIronGolem"),
    "Golden Core guide names the night gate and the prior boss required to summon the Star Womb");
 Check(goldenCore.Contains(Language.GetTextValue(sourceKey + "GoldenCoreGate",
        Language.NpcPrefix + "AbyssalStarWomb", CultivationStatusText.StageName(CultivationStage.Foundation)))
    && goldenCore.Contains(culture == "zh-Hans" ? "至少140块" : "at least 140"),
    "Golden Core guide identifies the required victory, world mode and artificial biome threshold");
 foreach (string item in new[] { "StarAbyssBiomeBlock", "StarAbyssFishingCrate", "StarAbyssMembrane", "SummonStarAbyssMembrane" })
    Check(goldenCore.Contains(Language.NpcPrefix + item) && !foundation.Contains(Language.NpcPrefix + item),
        $"Golden Core guide includes the localized {item} at the relevant stage");
 foreach(var entry in new[]{(CultivationStage.GoldenCore,new[]{"AbyssalStarWomb","StarEclipsedCultivator"}),(CultivationStage.NascentSoul,new[]{"ArchiveScrollSpirit"}),
  (CultivationStage.SpiritSevering,new[]{"HeavenTabletGuardian","BrokenHeavenInspector","CelestialPuppet"}),
  (CultivationStage.Tribulation,new[]{"MoonboneCultivator"}),(CultivationStage.DaoSevering,new[]{"MoonboneImmortal","OldHeavenDaoCore","ArchivedImmortalSoul"})}) {
  string source=CultivationStatusText.BreakthroughSource(entry.Item1);
  foreach(string npc in entry.Item2)Check(source.Contains(Language.NpcPrefix+npc),"Source reads the current NPC display name instead of an independently maintained literal");
 }
 string tribulationSource=CultivationStatusText.BreakthroughSource(CultivationStage.Tribulation);
 string scrollSource=CultivationStatusText.BreakthroughSource(CultivationStage.NascentSoul);
 Check(scrollSource.Contains(Language.NpcPrefix+"FormlessSwordSoul") && scrollSource.Contains(Language.NpcPrefix+"SectTrialToken")
  && scrollSource.Contains(CultivationStatusText.StageName(CultivationStage.GoldenCore)) && !scrollSource.Contains("{3}"),
  "Nascent Soul source names the commission boss and both alternatives for the seller to move in");
 Check(scrollSource.Contains(culture == "zh-Hans" ? "至少180块" : "at least 180")
    && scrollSource.Contains(culture == "zh-Hans" ? "世纪之花" : "Plantera"),
    "Nascent Soul guide names the world unlock and artificial ruins threshold");
 foreach (string item in new[] { "ThunderMarshJiao", "SectRuinBiomeBlock", "SectFishingCrate", "SummonSectTrialToken" })
    Check(scrollSource.Contains(Language.NpcPrefix + item) && !goldenCore.Contains(Language.NpcPrefix + item),
        $"Nascent Soul guide includes the localized {item} at the relevant stage");
 string severingSource = CultivationStatusText.BreakthroughSource(CultivationStage.SpiritSevering);
 Check(severingSource.Contains(Language.GetTextValue(sourceKey + "SpiritSeveringVendor",
    Language.NpcPrefix + "FallenHeavenMessenger", Language.NpcPrefix + "HeavenTabletGuardian",
    CultivationStatusText.StageName(CultivationStage.NascentSoul), Language.NpcPrefix + "HeavenTabletGuardian")),
    "Spirit Severing vendor guidance formats the registered resident, realm and boss prerequisite");
 Check(severingSource.Contains(culture == "zh-Hans" ? "至少160块" : "at least 160")
    && severingSource.Contains(culture == "zh-Hans" ? "石巨人" : "Golem")
    && severingSource.Contains(CultivationStatusText.StageName(CultivationStage.NascentSoul)),
    "Spirit Severing guide names the world unlock, summoning realm and constructed palace threshold");
 foreach (string item in new[] { "FallenHeavenBiomeBlock", "HeavenFishingCrate", "HeavenTabletRubbing", "SummonHeavenTabletRubbing" })
    Check(severingSource.Contains(Language.NpcPrefix + item) && !scrollSource.Contains(Language.NpcPrefix + item),
        $"Spirit Severing guide includes the localized {item} at the relevant stage");
 Check(!tribulationSource.Contains(Language.NpcPrefix+"MoonboneImmortal"),"Tribulation source must not require a boss unlocked by that same breakthrough");
 Check(tribulationSource.Contains(culture == "zh-Hans" ? "挖掘" : "mine", StringComparison.OrdinalIgnoreCase),
    "Tribulation source identifies the pre-boss mining route");
 Check(tribulationSource.Contains(culture == "zh-Hans" ? "至少200块" : "at least 200")
    && tribulationSource.Contains(culture == "zh-Hans" ? "月亮领主" : "Moon Lord")
    && tribulationSource.Contains(Language.NpcPrefix + "MoonboneCultivator")
    && tribulationSource.Contains(Language.NpcPrefix + "MoonboneTile")
    && tribulationSource.Contains(Language.NpcPrefix + "MoonboneFishingCrate")
    && tribulationSource.Contains(Language.GetTextValue(sourceKey + "MoonboneConversion", 2,
        Language.NpcPrefix + "ColdMoonDust", Language.NpcPrefix + "Moonbone",
        Terraria.Lang.GetItemNameValue(Terraria.ID.ItemID.WorkBench))),
    "Artificial abyss guidance describes the natural deposit and the post-Moon Lord fishing conversion");
 foreach (string entry in new[] { "MoonboneBiomeBlock", "BrokenHeavenInspector", "HeavenTabletGuardian", "SummonHeavenTabletRubbingBrokenHeavenInspector" })
    Check(tribulationSource.Contains(Language.NpcPrefix + entry), $"Tribulation guidance includes {entry}");
 string daoSource = CultivationStatusText.BreakthroughSource(CultivationStage.DaoSevering);
 Check(daoSource.IndexOf(Language.NpcPrefix + "MoonboneImmortal", StringComparison.Ordinal) >= 0
    && daoSource.IndexOf(Language.NpcPrefix + "MoonboneImmortal", StringComparison.Ordinal)
        < daoSource.IndexOf(Language.NpcPrefix + "OldHeavenDaoCore", StringComparison.Ordinal)
    && daoSource.Contains(culture == "zh-Hans" ? "夜晚" : "at night")
    && daoSource.Contains(culture == "zh-Hans" ? "至少200块" : "at least 200"),
    "Dao guide identifies victory order, night and constructed arena threshold");
 foreach (string item in new[] { "SummonMoonboneRitualTalisman", "SummonMoonboneRitualTalismanOldHeavenDaoCore", "MoonboneRitualTalisman" })
    Check(daoSource.Contains(Language.NpcPrefix + item) && !tribulationSource.Contains(Language.NpcPrefix + item),
        $"Dao source includes the registered name of {item} after the earlier breakthrough");
 var beginner=new XianXiaPlayer{cultivationStage=CultivationStage.None,maxSpiritualEnergy=40};
 string discovery = CultivationStatusText.Summary(beginner).Split('\n')[3];
 string earlyCrate = Language.NpcPrefix + "SpiritVeinFishingCrate";
 string earlyStone = Language.NpcPrefix + "LowGradeSpiritStone";
 string construction = CultivationStatusText.ArtificialSpiritVeinHint();
 Check(CultivationStatusText.Summary(p, includeDiscoveryDetails: false)
    == string.Join("\n", CultivationStatusText.Summary(p).Split('\n').Take(3)),
    "Compact tooltip summary retains resources, trial and weakness while omitting discovery details");
 Check(discovery == Language.GetTextValue("Mods.XianXia.CultivationStatus.DiscoverySeek", earlyCrate, earlyStone) + " " + construction
  && construction == Language.GetTextValue("Mods.XianXia.CultivationStatus.ArtificialSpiritVein", 40, 40, Language.NpcPrefix + "SpiritVeinBiomeBlock",
      Language.NpcPrefix + Terraria.ID.ItemID.StoneBlock, Language.NpcPrefix + Terraria.ID.ItemID.FallenStar, Language.NpcPrefix + Terraria.ID.ItemID.WorkBench)
  && construction.Contains(Language.NpcPrefix + Terraria.ID.ItemID.StoneBlock + " ×40")
  && construction.Contains(Language.NpcPrefix + Terraria.ID.ItemID.FallenStar + " ×1")
  && construction.Contains(Language.NpcPrefix + Terraria.ID.ItemID.WorkBench)
  && discovery.Contains(culture == "zh-Hans" ? "至少40块" : "at least 40"),"Undiscovered novice sees the registered block and current recipe and threshold quantities");
 Check(discovery.Contains(earlyCrate) && discovery.Contains(culture == "zh-Hans" ? "钓取" : "fish for")
  && !discovery.Contains("{2}"),"Both discovery languages name the fishing crate and how to obtain it.");
 Check(construction.Contains(culture == "zh-Hans" ? "集中放置" : "blocks together")
    && construction.Contains(culture == "zh-Hans" ? "方块群中心" : "near the center"),
    "Both discovery languages explain how to group blocks and where to stand");
 beginner.discoveredSpiritualEnergy=true;
 string found = CultivationStatusText.Summary(beginner).Split('\n')[3];
 string slime = Language.NpcPrefix + "WanderingSpiritSlime";
 Check(found == Language.GetTextValue("Mods.XianXia.CultivationStatus.DiscoveryFound",
    CultivationStatusText.StageName(CultivationStage.QiAwakening), 3, 2, slime, earlyCrate, earlyStone,
    Language.NpcPrefix + "SpiritGel", Language.NpcPrefix + "QiDrawingTalisman",
    Terraria.Lang.GetItemNameValue(Terraria.ID.ItemID.WorkBench)) + " " + construction,
    "Discovered novice sees localized awakening action and realm");
 Check(found.Contains(slime) && found.Contains(culture == "zh-Hans" ? "天然或人工浅层灵脉" : "natural or player-built Shallow Spirit Vein")
    && !found.Contains("{3}") && !discovery.Contains(slime), "Spirit Gel source appears only after discovery and names the enemy and its habitat");
 Check(found.Contains(earlyCrate) && found.Contains(culture == "zh-Hans" ? "开匣拿到材料" : "Open the crate")
    && found.Contains(construction) && !found.Contains('{'),
    "Discovering energy retains the habitat instructions and explains opening the crate for Spirit Gel.");
 Check(beginner.cultivationStage==CultivationStage.None&&beginner.spiritualEnergy==0&&beginner.spiritPressure==0&&beginner.discoveredSpiritualEnergy,"Reading discovery guidance grants no progression or resources");
 foreach(CultivationStage advanced in Enum.GetValues<CultivationStage>().Where(stage=>stage!=CultivationStage.None)) {
  beginner.cultivationStage=advanced;Check(CultivationStatusText.Summary(beginner).Split('\n').Length==3,"Starter guidance disappears in advanced realms");
 }
 p.tribulationTimer=int.MaxValue;Check(CultivationStatusText.Summary(p).Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.ActiveTrial",35791395)),"Large tick count no overflow");
}
Console.WriteLine($"Cultivation status source and real bilingual format regression passed: {count} assertions; player/rendering boundary mocked.");
