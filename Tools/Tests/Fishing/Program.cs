using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.ID;
using Microsoft.Xna.Framework;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;
int count=0;void Check(bool ok,string msg){count++;if(!ok)throw new Exception(msg);}
var entries=new (CultivationFishingCrate Crate,Type Biome,int Material)[]{
 (new SpiritVeinFishingCrate(),typeof(ShallowSpiritVeinsBiome),ModContent.ItemType<SpiritGel>()),
 (new GreenwoodFishingCrate(),typeof(GreenwoodHerbGardenBiome),ModContent.ItemType<GreenwoodRoot>()),
 (new FurnaceFishingCrate(),typeof(SunkenFurnaceVeinBiome),ModContent.ItemType<FurnaceSlagIron>()),
 (new StarAbyssFishingCrate(),typeof(StarAbyssRiftBiome),ModContent.ItemType<StarAbyssMembrane>()),
 (new ThunderFishingCrate(),typeof(ThunderMarshCloudsBiome),ModContent.ItemType<ThunderPatternFeather>()),
 (new SectFishingCrate(),typeof(TenThousandSectsRuinsBiome),ModContent.ItemType<SectTrialToken>()),
 (new HeavenFishingCrate(),typeof(FallenHeavenPalaceBiome),ModContent.ItemType<HeavenTabletRubbing>()),
 (new MoonboneFishingCrate(),typeof(MoonboneAbyssBiome),ModContent.ItemType<ColdMoonDust>())};
var hook=new CultivationFishingPlayer();var normal=new FishingAttempt{crate=true,rare=true};
foreach (int crate in new[] { ItemID.WoodenCrate, ItemID.WoodenCrateHard, ItemID.GoldenCrate, ItemID.GoldenCrateHard }) ItemID.Sets.IsFishingCrate[crate] = true;
int Catch(FishingAttempt attempt,int initial=ItemID.WoodenCrate,int npc=0){var sonar=new AdvancedPopupRequest();var pos=new Vector2();hook.CatchFish(attempt,ref initial,ref npc,ref sonar,ref pos);Check(npc==0||initial==ItemID.WoodenCrate,"Enemy catch must not change");return initial;}
for(int flags=0;flags<16;flags++) {
 Main.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
 foreach(var entry in entries) {
  int tier=entry.Crate.ProgressionTier;
  bool expected=(tier<1||Main.hardMode)&&(tier<2||NPC.downedPlantBoss)&&(tier<3||NPC.downedGolemBoss)&&(tier<4||NPC.downedMoonlord);
  Check(entry.Crate.CanRightClick()==expected,"World transfer opening gate");hook.Player.Biomes.Clear();hook.Player.Biomes.Add(entry.Biome);
  Check(Catch(normal)==(expected?entry.Crate.Type:ItemID.WoodenCrate),"Biome and current world catch gate");
 }
 foreach (var entry in entries) hook.Player.Biomes.Add(entry.Biome);
 var highest = entries.Last(entry => entry.Crate.CanRightClick()).Crate;
 Check(Catch(normal) == highest.Type, "Overlapping biomes choose the highest crate that can actually be opened");
}
Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
foreach(var entry in entries){entry.Crate.SetStaticDefaults();entry.Crate.SetDefaults();var loot=new ItemLoot();entry.Crate.ModifyItemLoot(loot);
 Check(ItemID.Sets.IsFishingCrate[entry.Crate.Type]&&ItemID.Sets.IsFishingCrateHardmode[entry.Crate.Type]==(entry.Crate.ProgressionTier>0),"Native crate registration");
 Check(entry.Crate.Item.ResearchUnlockCount==10&&entry.Crate.Item.consumable&&entry.Crate.Item.maxStack==Item.CommonMaxStack,"Native item opening metadata");
 Check(entry.Crate.Item.value == (entry.Crate is SpiritVeinFishingCrate ? 400 : 2000),
  "Only the starter spirit vein crate is priced at the guaranteed four stones");
 Check(loot.Rules.Count==2
  && (loot.Rules[0] with { Condition = null }) == new Terraria.GameContent.ItemDropRules.Rule(ModContent.ItemType<LowGradeSpiritStone>(),1,4,8)
  && (loot.Rules[1] with { Condition = null }) == new Terraria.GameContent.ItemDropRules.Rule(entry.Material,1,2,4),
  "Exact two native loot rules, no boss-only rewards");
}
hook.Player.Biomes.Clear();Check(Catch(normal)==ItemID.WoodenCrate,"Outside ecology preserves vanilla catch");
var basicCrate = new FishingAttempt { crate = true };
foreach (var entry in entries)
{
    hook.Player.Biomes.Clear();
    hook.Player.Biomes.Add(entry.Biome);
    bool starter = entry.Crate is SpiritVeinFishingCrate or GreenwoodFishingCrate;
    foreach (int vanilla in new[] { ItemID.WoodenCrate, ItemID.WoodenCrateHard })
    {
        int calls = Main.rand.Calls;
        Check(Catch(basicCrate, vanilla) == (starter ? entry.Crate.Type : vanilla)
            && Main.rand.Calls == calls + (starter ? 1 : 0),
            "Common wooden crate catches roll once only at the two starter sites");
    }
    int protectedRolls = Main.rand.Calls;
    Check(Catch(basicCrate, ItemID.GoldenCrate) == ItemID.GoldenCrate && Main.rand.Calls == protectedRolls,
        "Starter access does not replace golden crates");
}
hook.Player.Biomes.Clear();
foreach(var entry in entries)hook.Player.Biomes.Add(entry.Biome);Check(Catch(normal)==ModContent.ItemType<MoonboneFishingCrate>(),"Highest unlocked overlapping biome wins");
hook.Player.ghost = true;
int beforeSpectatorRoll = Main.rand.Calls;
Check(Catch(normal) == ItemID.WoodenCrate && Main.rand.Calls == beforeSpectatorRoll,
    "A spectator in eligible overlapping biomes keeps the vanilla catch and random state.");
hook.Player.ghost = false;
Check(Catch(normal) == ModContent.ItemType<MoonboneFishingCrate>(),
    "Returning from spectator mode restores the eligible biome catch.");
NPC.downedMoonlord=false;Check(Catch(normal)==ModContent.ItemType<HeavenFishingCrate>(),"Locked overlapping biome falls back");
Main.rand.Result=false;Check(Catch(normal)==ItemID.WoodenCrate,"Half-roll failure keeps original crate");Main.rand.Result=true;
foreach(var attempt in new[]{new FishingAttempt{rare=true},new FishingAttempt{crate=true},new FishingAttempt{crate=true,rare=true,inLava=true},new FishingAttempt{crate=true,rare=true,inHoney=true},new FishingAttempt{crate=true,rare=true,veryrare=true},new FishingAttempt{crate=true,rare=true,legendary=true}}){int calls=Main.rand.Calls;Check(Catch(attempt)==ItemID.WoodenCrate&&Main.rand.Calls==calls,"Excluded catches untouched and do not roll");}
Check(Catch(normal,-1)==-1&&Catch(normal,0)==0&&Catch(normal,ItemID.WoodenCrate,12)==ItemID.WoodenCrate,"Failed or enemy catches preserved");
var honeyCrate = new FishingAttempt { crate = true, rare = true, inHoney = true };
Main.notTheBeesWorld = true;
Check(Catch(honeyCrate) == ModContent.ItemType<HeavenFishingCrate>(), "Honey world replaces eligible vanilla crates in honey");
int honeyRolls = Main.rand.Calls;
Check(Catch(honeyCrate, 50) == 50 && Catch(honeyCrate, ItemID.GoldenCrate) == ItemID.GoldenCrate
    && Main.rand.Calls == honeyRolls, "Honey world preserves vanilla fish and golden crates without rolling");
Main.notTheBeesWorld = false;
foreach (int protectedCatch in new[] { 50, ItemID.GoldenCrate, ItemID.GoldenCrateHard, entries[0].Crate.Type, int.MaxValue })
{
    int calls = Main.rand.Calls;
    Check(Catch(normal, protectedCatch) == protectedCatch && Main.rand.Calls == calls,
        "Only eligible vanilla crates can be replaced, regardless of the attempt flags");
}
hook.Player.dead=true;Check(Catch(normal)==ItemID.WoodenCrate,"Dead player does not fish");hook.Player.dead=false;hook.Player.active=false;Check(Catch(normal)==ItemID.WoodenCrate,"Inactive player does not fish");
Check(!CultivationFishingRules.Allows(-1,true,true,true,true)&&!CultivationFishingRules.Allows(5,true,true,true,true),"Invalid tier rejected");
foreach(string culture in new[]{"en-US","zh-Hans"}) {
 using var guide=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine("Localization","fishing-guide",culture+".hjson")));
 using var itemText=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine("Localization","fishing",culture+".hjson")));
 string water = culture == "zh-Hans" ? "水中" : "water";
 string honey = culture == "zh-Hans" ? "蜂蜜" : "honey";
 string rightClick = culture == "zh-Hans" ? "右键" : "right-click";
 foreach (var entry in entries)
 {
  string flavor = itemText.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("Items")
      .GetProperty(entry.Crate.GetType().Name).GetProperty("Tooltip").GetString()!;
  Check(!flavor.Contains(water) && !flavor.Contains(honey), "Static crate text does not contradict world-dependent liquids");
 }
 foreach(var text in guide.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("FishingGuide").EnumerateObject())
  Terraria.Localization.Language.Text["Mods.XianXia.FishingGuide."+text.Name]=text.Value.GetString();
 foreach (var entry in entries)
  Terraria.Localization.Language.Text["Biome." + entry.Biome.Name] = culture + " " + entry.Biome.Name;
 string Biomes(IEnumerable<(CultivationFishingCrate Crate, Type Biome, int Material)> sites) =>
  string.Join(Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.BiomeSeparator"),
      sites.Select(site => Terraria.Localization.Language.GetTextValue("Biome." + site.Biome.Name)));
 string BiomeName(Type biome) => Terraria.Localization.Language.GetTextValue("Biome." + biome.Name);
 string ExpectedLocal(int crate, int material, Type biome) =>
  Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.LocalCrate",Lang.GetItemNameValue(crate),BiomeName(biome)) + " "
  + ExpectedContents(material);
 string ExpectedContents(int material) => Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateContents",
    Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>()),4,8,Lang.GetItemNameValue(material),2,4);
 hook.Player.active=true;
 hook.Player.Biomes.Clear();
 Check(hook.GetLocalCrateGuidance()==Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.NoLocalCrate"),
  "The local guide does not advertise a crate outside cultivation biomes");
 foreach(var entry in entries)hook.Player.Biomes.Add(entry.Biome);
 Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=true;
 NPC.downedMoonlord=false;
 int beforeRead=Main.rand.Calls;
 string local=hook.GetLocalCrateGuidance();
 Check(local==ExpectedLocal(ModContent.ItemType<HeavenFishingCrate>(),ModContent.ItemType<HeavenTabletRubbing>(),typeof(FallenHeavenPalaceBiome))
  + "\n" + Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.NextLocalCrate",
      Lang.GetItemNameValue(ModContent.ItemType<MoonboneFishingCrate>()),BiomeName(typeof(MoonboneAbyssBiome)),
      Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateRequirements4"))
  && local.Contains(BiomeName(typeof(FallenHeavenPalaceBiome))) && local.Contains(culture == "zh-Hans" ? "水中" : "in water")
  && !local.Split('\n')[0].Contains(BiomeName(typeof(MoonboneAbyssBiome)))
  && Main.rand.Calls==beforeRead && Catch(normal)==ModContent.ItemType<HeavenFishingCrate>(),
  "The bilingual local guide matches the eligible fallback catch without rolling RNG");
 hook.Player.Biomes.Clear();
 hook.Player.Biomes.Add(typeof(MoonboneAbyssBiome));
 hook.Player.Biomes.Add(typeof(FallenHeavenPalaceBiome));
 NPC.downedGolemBoss=false;
 beforeRead=Main.rand.Calls;
 Check(hook.GetLocalCrateGuidance()==Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate",Lang.GetItemNameValue(ModContent.ItemType<MoonboneFishingCrate>()),BiomeName(typeof(MoonboneAbyssBiome)))
  + " " + Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.RequiresGolem")
  + " " + ExpectedContents(entries.Single(entry => entry.Crate is MoonboneFishingCrate).Material)
  + "\n" + Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.NextLocalCrate",
      Lang.GetItemNameValue(ModContent.ItemType<HeavenFishingCrate>()),BiomeName(typeof(FallenHeavenPalaceBiome)),
      Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateRequirements3"))
  && Catch(normal)==ItemID.WoodenCrate && Main.rand.Calls==beforeRead,
  "Overlapping locked biomes report the highest local crate without replacing a catch or rolling RNG");
 for(int tier=0;tier<=4;tier++) {
  var before=(Main.hardMode,NPC.downedPlantBoss,NPC.downedGolemBoss,NPC.downedMoonlord);
  string text=CultivationFishingRules.GetGuidance(tier>=1,tier>=2,tier>=3,tier>=4);
  Check(text.Contains(Biomes(entries.Where(entry => entry.Crate.ProgressionTier <= tier)))&&text.Contains("4–8")&&text.Contains("2–4")&&!text.Contains("{0}")&&!text.Contains("Mods.XianXia."),"Bilingual fishing guide reports the unlocked tier and shared crate quantities");
  Check(text.Contains(Lang.GetItemNameValue(ModContent.ItemType<LowGradeSpiritStone>())),
   "Bilingual fishing guide names the registered spirit stone reward at every tier");
  Check(before==(Main.hardMode,NPC.downedPlantBoss,NPC.downedGolemBoss,NPC.downedMoonlord),"Reading fishing guide cannot change world progression");
 }
 for(int flags=0;flags<16;flags++) {
  Main.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
  var before=(Main.hardMode,NPC.downedPlantBoss,NPC.downedGolemBoss,NPC.downedMoonlord);
  int next=!Main.hardMode?1:!NPC.downedPlantBoss?2:!NPC.downedGolemBoss?3:!NPC.downedMoonlord?4:0;
  const string prefix="Mods.XianXia.FishingGuide.";
  hook.Player.Biomes.Clear();
  foreach(var entry in entries)hook.Player.Biomes.Add(entry.Biome);
  int priorRolls=Main.rand.Calls;
  var current=entries.Last(entry=>entry.Crate.CanRightClick());
  string[] overlap=hook.GetLocalCrateGuidance().Split('\n');
  Check(overlap.Length==(next==0?1:2) && overlap[0]==ExpectedLocal(current.Crate.Type,current.Material,current.Biome)
      && priorRolls==Main.rand.Calls,"Overlap keeps the actual catch first without rolling RNG");
  if(next!=0) {
   var locked=entries.Last(entry=>entry.Crate.ProgressionTier==next);
   Check(overlap[1]==Terraria.Localization.Language.GetTextValue(prefix+"NextLocalCrate",
       Lang.GetItemNameValue(locked.Crate.Type),BiomeName(locked.Biome),
       Terraria.Localization.Language.GetTextValue(prefix+"CrateRequirements"+next)),
       "Overlap shows the closest locked local tier with the same priority as future catches");
  }
  hook.Player.Biomes.Clear();
  hook.Player.Biomes.Add(typeof(ShallowSpiritVeinsBiome));
  hook.Player.Biomes.Add(typeof(MoonboneAbyssBiome));
  var mixed = hook.GetLocalCrateGuidance().Split('\n');
  if (next != 0)
      Check(mixed.Length == 2 && mixed[1].Contains(Terraria.Localization.Language.GetTextValue(prefix+"CrateRequirements4"))
          && Main.rand.Calls == priorRolls && Catch(normal) == entries[0].Crate.Type,
          "With intermediate biomes absent, the distant next unlock lists all four gates while the starter catch remains available");
  priorRolls = Main.rand.Calls;
  hook.Player.Biomes.Clear();
  foreach(var site in entries.Where(x=>!x.Crate.CanRightClick())) hook.Player.Biomes.Add(site.Biome);
  if(next!=0) {
   var nearest=entries.Last(x=>x.Crate.ProgressionTier==next);
   var preview=hook.GetLocalCrateGuidance().Split('\n');
   Check(preview.Length==(next==4?1:2) && preview[0].Contains(ExpectedContents(entries.Last().Material))
       && (next==4 ? preview[0].Contains(Terraria.Localization.Language.GetTextValue(prefix+"CrateRequirements4"))
          : preview[1]==Terraria.Localization.Language.GetTextValue(prefix+"NextLocalCrate",
          Lang.GetItemNameValue(nearest.Crate.Type),BiomeName(nearest.Biome),
          Terraria.Localization.Language.GetTextValue(prefix+"CrateRequirements"+next)))
       && Main.rand.Calls==priorRolls && Catch(normal)==ItemID.WoodenCrate && Main.rand.Calls==priorRolls,
       "Fully locked overlap previews the earliest catch with complete requirements, once and without RNG");
  }
  string[] guidance=CultivationFishingRules.GetGuidance(before.Item1,before.Item2,before.Item3,before.Item4).Split('\n');
  string[] gates={"","RequiresHardmode","RequiresPlantera","RequiresGolem","RequiresMoonLord"};
  Check(next==0 ? guidance.Length==1 : guidance.Length==2 && guidance[1]==Terraria.Localization.Language.GetTextValue(prefix+"NextUnlock",
   Biomes(entries.Where(entry => entry.Crate.ProgressionTier == next)),Terraria.Localization.Language.GetTextValue(prefix+gates[next])),
   "Bilingual world guide reports exactly the next lock and its biomes, including nonsequential world flags");
  foreach(var entry in entries) {
   int tier=entry.Crate.ProgressionTier;
   string expected=tier>=1&&!Main.hardMode?"RequiresHardmode":tier>=2&&!NPC.downedPlantBoss?"RequiresPlantera":tier>=3&&!NPC.downedGolemBoss?"RequiresGolem":tier>=4&&!NPC.downedMoonlord?"RequiresMoonLord":"Ready";
   hook.Player.Biomes.Clear();hook.Player.Biomes.Add(entry.Biome);
   Check(hook.GetLocalCrateGuidance()==(expected=="Ready"
    ? ExpectedLocal(entry.Crate.Type,entry.Material,entry.Biome)
    : Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.LockedLocalCrate",Lang.GetItemNameValue(entry.Crate.Type),BiomeName(entry.Biome))
     + " " + Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide."+expected) + " " + ExpectedContents(entry.Material)
     + " " + Terraria.Localization.Language.GetTextValue(prefix+"CrateRequirements"+tier)),
    "The local guide names the locked crate, first unmet requirement, reward and complete prerequisites for every biome");
   if (expected != "Ready")
   {
    int lockedRolls = Main.rand.Calls;
    Check(Catch(normal) == ItemID.WoodenCrate && Main.rand.Calls == lockedRolls,
        "A preview of a single locked ecology keeps the original catch and RNG state");
   }
   int rolls = Main.rand.Calls;
   Main.notTheBeesWorld = true;
   var hiveLines = new List<TooltipLine>();
   entry.Crate.ModifyTooltips(hiveLines);
   string liquid = culture == "zh-Hans" ? "\u6c34\u4e2d\u6216\u8702\u871c" : "water or honey";
   Check(hiveLines[3].Text.Contains(liquid) && hiveLines[3].Text.Contains(BiomeName(entry.Biome))
       && hook.GetLocalCrateGuidance().Contains(liquid) == (expected == "Ready")
       && CultivationFishingRules.GetGuidance(before.Item1,before.Item2,before.Item3,before.Item4).Contains(liquid)
       && Main.rand.Calls == rolls, "Hive fishing hints follow the world, crate lock and biome without RNG");
   Main.notTheBeesWorld = false;
   Check(!hook.GetLocalCrateGuidance().Contains(liquid) && !guidance[0].Contains(liquid),
       "Leaving the hive world restores water-only guidance");
   var lines=new List<TooltipLine>();entry.Crate.ModifyTooltips(lines);
   Check(lines.Count==5&&lines[0].Text==Terraria.Localization.Language.Text["Mods.XianXia.FishingGuide."+expected]
    &&entry.Crate.CanRightClick()==(expected=="Ready")
    && lines[0].OverrideColor == (expected == "Ready" ? new Color(140, 230, 175) : new Color(255, 185, 100))
    && (expected != "Ready" || lines[0].Text.Contains(culture == "zh-Hans" ? "右键" : "right-click")),
    "The actual tooltip highlights the first unmet world condition or the right-click action, matching the opening gate");
   Check(lines.Skip(1).All(line => line.OverrideColor == null), "Color highlights the opening status without recoloring details.");
   var loot = new ItemLoot();
   entry.Crate.ModifyItemLoot(loot);
   var stones = loot.Rules[0]; var material = loot.Rules[1];
   Check(loot.Rules.All(rule => rule.Condition.CanDrop(default) == (expected == "Ready")
    && rule.Condition.CanShowItemDropInUI()
    && rule.Condition.GetConditionDescription() == lines[2].Text),
    "Both registered loot rules recheck the world gate and document it even when locked");
   Check(lines[1].Text == Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateContents",
     Lang.GetItemNameValue(stones.Item), stones.Min, stones.Max, Lang.GetItemNameValue(material.Item), material.Min, material.Max),
     "Bilingual crate contents match the actual loot rules even when the world gate is locked");
   Check(lines[2].Text == Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateRequirements" + tier),
     "Bilingual crate tooltip retains the complete catch and opening requirements even when unlocked");
   Check(lines[3].Text == Terraria.Localization.Language.GetTextValue("Mods.XianXia.FishingGuide.CrateCatchSite",
     Terraria.Localization.Language.GetTextValue("Biome." + entry.Biome.Name)),
     "Bilingual crate tooltip uses its registered catch biome even when locked");
   Check(lines[3].Text.Contains(water) && !lines[3].Text.Contains(honey) && !lines[3].Text.Contains(rightClick),
       "The normal catch location describes water without instructing the player to open the crate");
   Check(hiveLines[0].Text == lines[0].Text && hiveLines[3].Text.Contains(water) && hiveLines[3].Text.Contains(honey)
       && !hiveLines[3].Text.Contains(rightClick),
       "The hive catch location adds honey independently of opening eligibility");
  }
 }
}
Console.WriteLine($"Fishing actual catch/crate source hooks passed: {count} assertions; biome scan, native fishing, crate consumption and loot engine mocked.");
