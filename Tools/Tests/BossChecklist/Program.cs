using System.Text.Json;
using System.Text.RegularExpressions;
using Terraria.ModLoader;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using XianXia.Common.Systems;
int count=0;void Check(bool ok,string text){count++;if(!ok)throw new Exception(text);}
string repo=args[0];var system=new BossChecklistIntegrationSystem();
system.PostSetupContent();Check(BossChecklistIntegrationSystem.RegisteredBossCount==0,"Missing optional mod is supported");
ModLoader.Checklist=new Mod();ModContent.Config.EnableSoftCompatibilityHooks=false;system.PostSetupContent();Check(ModLoader.Checklist.Calls.Count==0,"Disabled compatibility does not call external mod");
ModContent.Config.EnableSoftCompatibilityHooks=true;ModLoader.Checklist.Version=new Version(1,5);system.PostSetupContent();Check(ModLoader.Checklist.Calls.Count==0&&system.Mod.Logger.Warnings.Count==1,"Old version skips API with warning");
var expected=new (string Boss,string Id,string Summon,float Order,string Extra)[]{
 ("SpiritVeinWyrm","spirit_vein_wyrm","SpiritVeinIncense",.8f,"SpiritVeinWyrmTrophy"),
 ("GardenWarden","garden_warden","SummonGardenBrokenKey",4.2f,"GardenWardenMask"),
 ("BlackFurnaceIronGolem","black_furnace_iron_golem","SummonOldFurnaceEmber",4.4f,"BlackFurnaceIronGolemPet"),
 ("TribulationCloudAvatar","tribulation_cloud_avatar","SummonThunderCallingJade",6.5f,"TribulationCloudBottle"),
 ("ThunderMarshJiao","thunder_marsh_jiao","SummonThunderCallingJadeThunderMarshJiao",8.2f,"ThunderMarshJiaoWing"),
 ("AbyssalStarWomb","abyssal_star_womb","SummonStarAbyssMembrane",8.4f,"AbyssalStarWombLamp"),
 ("FormlessSwordSoul","formless_sword_soul","SummonSectTrialToken",12.2f,"FormlessSwordSoulCostume"),
 ("GreenwoodMedicineKingEcho","greenwood_medicine_king_echo","SummonSectTrialTokenGreenwoodMedicineKingEcho",12.4f,""),
 ("HeavenTabletGuardian","heaven_tablet_guardian","SummonHeavenTabletRubbing",13.1f,"SmallTabletPet"),
 ("BrokenHeavenInspector","broken_heaven_inspector","SummonHeavenTabletRubbingBrokenHeavenInspector",13.2f,"InspectorMask"),
 ("MoonboneImmortal","moonbone_immortal","SummonMoonboneRitualTalisman",18.2f,"MoonboneImmortalWingAccessory"),
 ("OldHeavenDaoCore","old_heaven_dao_core","SummonMoonboneRitualTalismanOldHeavenDaoCore",18.4f,"SilentTabletDecoration")};
var arenaBlocks = new[] {
 "SpiritVeinBiomeBlock", "GreenwoodBiomeBlock", "FurnaceBiomeBlock", "ThunderBiomeBlock",
 "ThunderBiomeBlock", "StarAbyssBiomeBlock", "SectRuinBiomeBlock", "GreenwoodBiomeBlock",
 "FallenHeavenBiomeBlock", "FallenHeavenBiomeBlock", "MoonboneBiomeBlock", "MoonboneBiomeBlock"
};
new BossSummonMaterialRecipes().AddRecipes();
string summonRules = File.ReadAllText(Path.Combine(repo, "Common/Systems/BossSummonRules.cs"));
var requiredSites = Regex.Matches(summonRules, @"(?m)^\s*((?:""[a-z_]+""(?: or )?)+) => ModContent.GetInstance<(\w+Biome)>\(\),")
 .SelectMany(match => Regex.Matches(match.Groups[1].Value, @"""([a-z_]+)""")
  .Select(id => (Id: id.Groups[1].Value, Biome: match.Groups[2].Value)))
 .ToDictionary(site => site.Id, site => site.Biome);
foreach(string lang in new[]{"en-US","zh-Hans"}) {
 using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(repo,"Localization/boss-checklist",lang+".hjson")));
 var texts=json.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("BossChecklistIntegration");
 string baseNames = File.ReadAllText(Path.Combine(repo,"Localization",lang+".hjson"));
 string generatedNames = File.ReadAllText(Path.Combine(repo,"Localization/generated",lang+".hjson"));
 const string npcReference = @"\{\$Mods\.XianXia\.NPCs\.(\w+)\.DisplayName\}";
 const string realmReference = @"\{\$Mods\.XianXia\.CultivationStatus\.Realms\.(\w+)\}";
 const string biomeReference = @"\{\$Mods\.XianXia\.Biomes\.(\w+)\.DisplayName\}";
 using var status = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "Localization/cultivation-status", lang + ".hjson")));
 var realms = status.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("CultivationStatus").GetProperty("Realms");
 string NpcName(string npc)
 {
  var match = npc == "SpiritVeinWyrm"
   ? Regex.Match(baseNames, @"(?m)^\s*SpiritVeinWyrm\.DisplayName: ([^\r\n]+)")
   : Regex.Match(generatedNames, @"(?m)^\s*" + Regex.Escape(npc) + @": \{\s*DisplayName: ""([^""]+)""");
  Check(match.Success, $"NPC reference {npc} has an actual display name in {lang}");
  return match.Groups[1].Value;
 }
 string BiomeName(string biome)
 {
  var match = Regex.Match(generatedNames, @"(?m)^\s*" + Regex.Escape(biome) + @": \{\s*DisplayName: ""([^""]+)""");
  Check(match.Success, $"Biome reference {biome} has an actual display name in {lang}");
  return match.Groups[1].Value;
 }
 foreach(var entry in texts.EnumerateObject())
 {
  string key = "Mods.XianXia.BossChecklistIntegration." + entry.Name;
  if (entry.Value.ValueKind == JsonValueKind.String) Language.Values[key] = entry.Value.GetString();
  else
  {
   string spawn = Regex.Replace(entry.Value.GetProperty("SpawnInfo").GetString(),
    npcReference, match => NpcName(match.Groups[1].Value));
   spawn = Regex.Replace(spawn, realmReference,
    match => realms.GetProperty(match.Groups[1].Value).GetString());
   Language.Values[key + ".SpawnInfo"] = Regex.Replace(spawn, biomeReference, match => BiomeName(match.Groups[1].Value));
  }
 }
 ModLoader.Checklist=new Mod();system.PostSetupContent();Check(ModLoader.Checklist.Calls.Count==12&&BossChecklistIntegrationSystem.RegisteredBossCount==12,"All twelve actual registrations accepted");
 for(int i=0;i<12;i++) {
  var call=ModLoader.Checklist.Calls[i];var entry=expected[i];
  Check(call.Length==7&&(string)call[0]=="LogBoss"&&ReferenceEquals(call[1],system.Mod),"Native seven-argument LogBoss layout");
  Check((string)call[2]==entry.Boss&&(float)call[3]==entry.Order&&ModContent.Name((int)call[5])==entry.Boss,"Correct stable name, order and main NPC");
  var data=(Dictionary<string,object>)call[6];Check(ModContent.Name((int)data["spawnItems"])==entry.Summon,"Summon item links to its actual boss");
  var spawnInfo=(Func<LocalizedText>)data["spawnInfo"]; var text=spawnInfo();Check(text.Value!=text.Key&&text.Value.Contains("[i:XianXia/"+entry.Summon+"]"),"Both real languages contain source item and resolved hint");
  Check(Regex.Matches(text.Value, @"\[i:XianXia/(\w+BiomeBlock)\]").Select(match => match.Groups[1].Value)
    .SequenceEqual(new[] { arenaBlocks[i] }),
   "Both languages link only the artificial block for that boss's arena or material source");
  var names = ((List<int>)data["collectibles"]).Select(ModContent.Name);
  var expectedNames = entry.Extra.Length == 0 ? new[] { entry.Boss + "Monument" } : new[] { entry.Boss + "Monument", entry.Extra };
  Check(names.SequenceEqual(expectedNames), "Checklist entry contains precisely the matching monument and collectible reward");
  var downed = (Func<bool>)call[4];
  var progress = new DownedBossSystem();
  progress.ClearWorld();
  Check(!downed(), "Fresh world downed callback false");
  DownedBossSystem.MarkDowned(entry.Id);
  Check(downed(), "Authoritative kill is reflected without re-registering");
  var originalWorld = new TagCompound();
  progress.SaveWorldData(originalWorld);

  using var network = new MemoryStream();
  using var writer = new BinaryWriter(network);
  progress.NetSend(writer);
  writer.Flush();
  network.Position = 0;

  progress.ClearWorld();
  Check(!downed(), "World reset clears the previous world's status");
  progress.LoadWorldData(originalWorld);
  Check(downed(), "Returning to the saved world restores its status");
  progress.LoadWorldData(new TagCompound());
  Check(!downed(), "Loading a fresh world replaces the previous world's status");

  using var reader = new BinaryReader(network);
  progress.NetReceive(reader);
  Check(downed(), "Client callback observes synchronized world progress");
  Check(ModLoader.Checklist.Calls.Count == 12, "World transitions do not register new entries");
  progress.ClearWorld();
  string npcSource=File.ReadAllText(Path.Combine(repo,"Content/NPCs/Bosses",entry.Boss+".cs"));Check(npcSource.Contains("MarkDowned(\""+entry.Id+"\")"),"Callback ID matches authoritative production OnKill");
  if (entry.Extra.Length > 0)
  {
   string bagSource = File.ReadAllText(Path.Combine(repo, "Content/Items/TreasureBags", entry.Boss + "Bag.cs"));
   string lootExpression = "." + entry.Extra + ">()";
   Check(npcSource.Contains(lootExpression) && bagSource.Contains(lootExpression),
    "Checklist collectible matches both the direct boss drop and its expert bag loot");
  }
  string summonSource=File.ReadAllText(Path.Combine(repo,"Content/Items/BossSummons",entry.Summon+".cs"));Check(summonSource.Contains("NPCType<"+entry.Boss+">()")||summonSource.Contains("Bosses."+entry.Boss+">()"),"Registered source item targets correct native NPC");
  var ingredients = Regex.Matches(summonSource, @"\.AddIngredient<(?:[\w:.]+\.)?(\w+)>\((\d*)\)");
  bool workBench = summonSource.Contains(".AddTile(TileID.WorkBenches)");
  Check(ingredients.Count == 2 && (workBench || summonSource.Contains(".AddTile(TileID.DemonAltar)")),
   "Summon has the expected ingredient list and station");
  var recipe = new Terraria.Recipe
  {
   createItem = new Terraria.Item((int)data["spawnItems"], 1),
   requiredTile = { workBench ? Terraria.ID.TileID.WorkBenches : Terraria.ID.TileID.DemonAltar }
  };
  foreach (Match ingredient in ingredients)
  {
   var material = typeof(BossSummonMaterialRecipes).Assembly.GetType("XianXia.Content.Items.Materials." + ingredient.Groups[1].Value);
   int type = material == null ? 500 + recipe.requiredItem.Count : ModContent.Id(material);
   recipe.requiredItem.Add(new Terraria.Item(type, ingredient.Groups[2].Length == 0 ? 1 : int.Parse(ingredient.Groups[2].Value)));
  }
  Terraria.Main.recipe = Terraria.Recipe.Registered.Append(recipe).ToArray();
  Terraria.Recipe.numRecipes = Terraria.Main.recipe.Length;
  text = spawnInfo();
  string station = lang == "zh-Hans" ? (workBench ? "工作台" : "恶魔祭坛或猩红祭坛")
   : (workBench ? "a Work Bench" : "a Demon or Crimson Altar");
  Check(text.Value.Contains(station) && recipe.requiredItem.All(item => text.Value.Contains($"[i/s{item.stack}:{item.type}]")),
   $"Live recipe text matches production quantities for {entry.Summon} in {lang}");
  var component = Terraria.Recipe.Registered.SingleOrDefault(item => item.createItem.type == recipe.requiredItem[0].type);
  if (component != null)
  {
   string outputTag = $"[i/s{component.createItem.stack}:{component.createItem.type}]";
   Check(text.Value.IndexOf(outputTag, StringComparison.Ordinal) < text.Value.LastIndexOf(outputTag, StringComparison.Ordinal) &&
    component.requiredItem.All(item => text.Value.Contains($"[i/s{item.stack}:{item.type}]")),
    "The production material recipe appears before the final recipe, with its actual output and inputs");
   component.Disabled = true;
   Check(spawnInfo().Value.IndexOf(outputTag, StringComparison.Ordinal) == spawnInfo().Value.LastIndexOf(outputTag, StringComparison.Ordinal),
    "An unavailable material recipe leaves the final recipe visible");
   component.Disabled = false;
  }
  else
  {
   string preparation = lang == "zh-Hans" ? "需要在" : " Craft [i/s";
   Check(!text.Value.Contains(preparation), "Unrelated material recipes are not advertised");
  }
  recipe.requiredItem[0].stack++;
  Check(spawnInfo().Value.Contains($"[i/s{recipe.requiredItem[0].stack}:{recipe.requiredItem[0].type}]"), "A recipe change is reflected without re-registering");
  recipe.requiredItem[0].stack--;
  recipe.Disabled = true;
  Check(!spawnInfo().Value.Contains("[i/s") && !spawnInfo().Value.Contains("{0}"), "Disabled recipes leave only the base hint");
  recipe.Disabled = false;
  recipe.Conditions.Add(new object());
  Check(!spawnInfo().Value.Contains("[i/s"), "A conditional recipe is not advertised as unconditional");
  recipe.Conditions.Clear();
  recipe.requiredTile.Add(Terraria.ID.TileID.DemonAltar);
  Check(!spawnInfo().Value.Contains("[i/s"), "A multi-station recipe does not display an incomplete station list");
  Terraria.Recipe.numRecipes = 0;
  string rawHint = texts.GetProperty(entry.Boss).GetProperty("SpawnInfo").GetString();
  var biomeReferences = Regex.Matches(rawHint, biomeReference);
  string biome = entry.Boss == "SpiritVeinWyrm" ? "ShallowSpiritVeinsBiome" : requiredSites[entry.Id];
  Check(biomeReferences.Count == 1 && biomeReferences[0].Groups[1].Value == biome && text.Value.Contains(BiomeName(biome)),
   "Summon help resolves the gated biome, or the material source biome for the unrestricted first summon");
  var realmReferences = Regex.Matches(rawHint, realmReference);
  if (entry.Boss != "SpiritVeinWyrm")
  {
   var requirement = Regex.Match(summonSource, @"CanUseBossSummon\([^;]+?""([a-z_]+)""\)");
   string npc = expected.Single(boss => boss.Id == requirement.Groups[1].Value).Boss;
   var references = Regex.Matches(rawHint, npcReference);
   Check(requirement.Success && references.Count == 1 && references[0].Groups[1].Value == npc && text.Value.Contains(NpcName(npc)),
    "Bilingual spawn hint names the actual prerequisite using the same name as the summon rejection");
   var requiredRealm = Regex.Match(summonSource, @"CanUseBossSummon\([^;]+?CultivationStage\.(\w+)");
   Check(requiredRealm.Success && realmReferences.Count == 1 && realmReferences[0].Groups[1].Value == requiredRealm.Groups[1].Value
    && text.Value.Contains(realms.GetProperty(requiredRealm.Groups[1].Value).GetString()),
    "Bilingual spawn hint uses the exact realm from the summon gate");
  }
  if (entry.Boss == "SpiritVeinWyrm")
  {
   Check(realmReferences.Count == 0, "Unrestricted first summon has no realm requirement reference");
   Check(new[] { "SpiritVeinFishingCrate", "SpiritVeinBiomeBlock", "LowGradeSpiritCore", "SpiritVeinWyrmBag" }
    .All(item => text.Value.Contains("[i:XianXia/" + item + "]")),
    "First boss entry links renewable incense sources and the optional breakthrough reward");
   string[] requiredTerms = lang == "zh-Hans"
    ? new[] { "任意地点及时间", "无境界限制", "经典模式", "专家和大师模式", "筑基丹替代配方" }
    : new[] { "any time or location", "No realm requirement", "Classic", "Expert and Master", "optional Foundation Pill" };
   Check(requiredTerms.All(term => text.Value.Contains(term)), "First boss entry distinguishes material sites, summon freedom and difficulty rewards");
  }
  if (entry.Boss == "OldHeavenDaoCore")
  {
   Check(new[] { "DaoSeveringDust", "RouteMaterial", "DaoSeveringAltar", "OldHeavenDaoCoreBag" }.All(item => text.Value.Contains("[i:XianXia/" + item + "]")),
    "Final boss entry links the actual breakthrough item, route interaction items and treasure bag");
   string[] requiredTerms = lang == "zh-Hans"
    ? new[] { "经典模式", "专家和大师模式", "渡过突破天劫", "永久生效" }
    : new[] { "Classic", "Expert and Master", "survive the breakthrough tribulation", "permanently choose" };
   Check(requiredTerms.All(term => text.Value.Contains(term)), "Final boss entry explains each difficulty source, breakthrough survival and permanent route choice");
  }

 }
}
foreach(bool throws in new[]{false,true}){ModLoader.Checklist=new Mod{RejectFirst=!throws,ThrowFirst=throws};system.PostSetupContent();Check(ModLoader.Checklist.Calls.Count==12&&BossChecklistIntegrationSystem.RegisteredBossCount==11,"External rejection or exception isolated, subsequent entries still attempted");}
system.Unload();Check(BossChecklistIntegrationSystem.RegisteredBossCount==0,"Unload clears registration state");
Check(File.ReadAllText(Path.Combine(repo,"build.txt")).Contains("softReferences = BossChecklist"),"Native optional dependency metadata");
Console.WriteLine($"Actual Boss Checklist integration hooks passed: {count} assertions; external Mod.Call mocked, real bilingual hints and OnKill/source-item mappings checked.");
