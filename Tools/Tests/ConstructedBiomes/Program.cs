using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Construction;
using XianXia.Content.Tiles.Construction;
using Game=Terraria.Main;
int assertions=0;
void Check(bool ok,string message){assertions++;if(!ok)throw new Exception(message);}
var domains=new (ConstructedBiomeBlock Block,ConstructedBiomeTile Tile,ModBiome Biome,int Threshold,int Tier)[]{
 (new SpiritVeinBiomeBlock(),new SpiritVeinConstructedTile(),new ShallowSpiritVeinsBiome(),40,0),
 (new GreenwoodBiomeBlock(),new GreenwoodConstructedTile(),new GreenwoodHerbGardenBiome(),120,0),
 (new FurnaceBiomeBlock(),new FurnaceConstructedTile(),new SunkenFurnaceVeinBiome(),120,0),
 (new ThunderBiomeBlock(),new ThunderConstructedTile(),new ThunderMarshCloudsBiome(),100,0),
 (new StarAbyssBiomeBlock(),new StarAbyssConstructedTile(),new StarAbyssRiftBiome(),140,1),
 (new SectRuinBiomeBlock(),new SectRuinConstructedTile(),new TenThousandSectsRuinsBiome(),180,2),
 (new FallenHeavenBiomeBlock(),new FallenHeavenConstructedTile(),new FallenHeavenPalaceBiome(),160,3),
 (new MoonboneBiomeBlock(),new MoonboneConstructedTile(),new MoonboneAbyssBiome(),200,4)
};
var activationFormats = new[] { "en-US", "zh-Hans" }.Select(culture => {
 using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine("Localization","construction",culture+".hjson")));
 var guide=json.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("ConstructionGuide");
 return (Activation:guide.GetProperty("Activation").GetString(),RecipeGate:guide.GetProperty("RecipeGate").GetString(),
  Materials:guide.GetProperty("Materials").GetString(), RecoveryPickPower:guide.GetProperty("RecoveryPickPower").GetString(),
  ObjectFootprint:guide.GetProperty("ObjectFootprint").GetString(),
  BiomeProgress:guide.GetProperty("BiomeProgress").GetString(), BiomeInventoryCraft:guide.GetProperty("BiomeInventoryCraft").GetString(),
  MoonboneHunt:json.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("Items")
   .GetProperty("MoonboneBiomeBlock").GetProperty("Hunt").GetString());
}).ToArray();
void SetCounts(int tile,int amount){var counts=new int[512];counts[tile]=amount;ModContent.GetInstance<SpiritVeinTileCountSystem>().TileCountsAvailable(counts);ModContent.GetInstance<GeneratedBiomeTileCountSystem>().TileCountsAvailable(counts);}
string[] naturalNames={"SpiritMossTile","GreenwoodSoilTile","FurnaceSlagTile","ThunderCloudTile","StarAbyssCrystalTile","SectRuinBrickTile","FallenHeavenJadeTile","MoonboneTile"};
int domainIndex=0;
foreach(var domain in domains){
 domain.Block.SetDefaults();domain.Tile.SetStaticDefaults();domain.Block.AddRecipes();
 Check(domain.Block.Item.createTile==domain.Tile.Type,"Block places matching constructed tile");
 Check(domain.Tile.RegisteredDrop==ModContent.Id(domain.Block.GetType()),"Mining returns construction item, never material");
 Check(domain.Block.Item.value==0,"Construction blocks cannot be sold for crafting profit");
 var recipe=Recipe.All.Last();
 foreach (var format in activationFormats) {
  Terraria.Localization.Language.Activation = format.Activation;
  Terraria.Localization.Language.RecipeGate = format.RecipeGate;
  Terraria.Localization.Language.Materials = format.Materials;
  Terraria.Localization.Language.MoonboneHunt = format.MoonboneHunt;
  Game.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
  var tooltips = new List<TooltipLine>();
  domain.Block.ModifyTooltips(tooltips);
  int batches = (domain.Threshold + recipe.Amount - 1) / recipe.Amount;
  Check(tooltips.Count == (domain.Block is MoonboneBiomeBlock ? 3 : 2) && tooltips[0].Name == "BiomeActivation"
   && tooltips[0].Text == string.Format(format.Activation, domain.Threshold, batches, recipe.Amount,
       Lang.GetItemNameValue(Terraria.ID.ItemID.WorkBench))
   && tooltips[0].Text.Contains(Lang.GetItemNameValue(Terraria.ID.ItemID.WorkBench))
   && !tooltips[0].Text.Contains("{"), "Bilingual block tooltip reflects the activation threshold, recipe yield and workstation");
  var (baseMaterial, perBatch) = recipe.Ingredients[0];
  var (catalyst, catalystsPerBatch) = recipe.Ingredients[1];
  Check(tooltips[1].Name == "BiomeMaterials" && tooltips[1].Text == string.Format(format.Materials,
    Lang.GetItemNameValue(baseMaterial), perBatch * batches, Lang.GetItemNameValue(catalyst), catalystsPerBatch * batches),
   "Bilingual block tooltip totals both actual recipe ingredients across all required batches");
  if (domain.Block is MoonboneBiomeBlock)
   Check(tooltips.Single(line => line.Name == "MoonboneHunt").Text == string.Format(format.MoonboneHunt,
     Lang.GetNPCNameValue(ModContent.NPCType<XianXia.Content.NPCs.Enemies.MoonboneCultivator>()),
     Lang.GetItemNameValue(ModContent.ItemType<XianXia.Content.Items.Materials.Moonbone>())),
    "Bilingual Moonbone tooltip identifies the enemy and material in the artificial biome");
  if (domain.Block is SpiritVeinBiomeBlock)
  {
   Terraria.Localization.Language.BiomeProgress = format.BiomeProgress;
   Terraria.Localization.Language.BiomeInventoryCraft = format.BiomeInventoryCraft;
   Game.LocalPlayer = new Player();
   Game.LocalPlayer.InventoryCounts[domain.Block.Type] = 1;
   SetCounts(domain.Tile.Type, domain.Threshold - 2);
   var progress = new List<TooltipLine>();
   domain.Block.ModifyTooltips(progress);
   Check(progress.Single(line => line.Name == "BiomeProgress").Text
    == string.Format(format.BiomeProgress, domain.Threshold - 2, domain.Threshold, 2)
    && progress.Single(line => line.Name == "BiomeInventory").Text
    == string.Format(format.BiomeInventoryCraft, 1, 2, 1, recipe.Amount),
    "Bilingual construction tooltip distinguishes nearby tiles from carried blocks and remaining batches");
   Game.LocalPlayer = null;
  }
 }
 Check(recipe.Ingredients.Count==2&&recipe.Ingredients[1]==(domain.Block is SpiritVeinBiomeBlock?Terraria.ID.ItemID.FallenStar:ModContent.ItemType<XianXia.Content.Items.Materials.LowGradeSpiritStone>(),1),"Recipe uses accessible catalyst and vanilla blocks");
 Check(recipe.Amount==recipe.Ingredients[0].Item2&&recipe.Tiles.Single()==Terraria.ID.TileID.WorkBenches,"Recipe cannot multiply vanilla building resources");
 for(int flags=0;flags<16;flags++){
  Game.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
  bool expected=domain.Tier==0||(flags&(1<<(domain.Tier-1)))!=0;
  Check(recipe.Conditions.All(c=>c.Check())==expected,"Recipe respects its exact vanilla stage gate");
  foreach (var format in activationFormats) {
   Terraria.Localization.Language.Activation=format.Activation;
   Terraria.Localization.Language.RecipeGate=format.RecipeGate;
   Terraria.Localization.Language.Materials=format.Materials;
   var lines=new List<TooltipLine>();
   domain.Block.ModifyTooltips(lines);
   var lockLine=lines.SingleOrDefault(line=>line.Name=="BiomeRecipeGate");
   Check(expected ? lockLine==null : lockLine?.Text==string.Format(format.RecipeGate,recipe.Conditions.Single().Description.Value),
    "Bilingual tooltip shows the recipe's exact gate only while it is unmet");
  }
 }
 foreach(int count in new[]{0,domain.Threshold-1,domain.Threshold}){
  Game.netMode=0;SetCounts(domain.Tile.Type,count);
  var player=new Player();player.Biome=new ServerBiomePlayer{Player=player};
  Check(domain.Biome.IsBiomeActive(player)==(count>=domain.Threshold),"Client recognizes constructed biome at exact threshold");
  Game.netMode=2;Array.Clear(Game.tile);
  for(int i=0;i<count;i++)Game.tile[10+i%20,10+i/20]=new Tile{HasTile=true,TileType=(ushort)domain.Tile.Type};
  Game.GameUpdateCount+=60;
  Check(domain.Biome.IsBiomeActive(player)==(count>=domain.Threshold),"Actual server scan recognizes constructed biome at exact threshold");
 }
 int natural=ModContent.Id(typeof(SpiritVeinBiomeBlock).Assembly.GetType("XianXia.Content.Tiles."+naturalNames[domainIndex++],true));
 int[] mixed=new int[512];mixed[natural]=domain.Threshold/2;mixed[domain.Tile.Type]=domain.Threshold-mixed[natural];
 ModContent.GetInstance<SpiritVeinTileCountSystem>().TileCountsAvailable(mixed);ModContent.GetInstance<GeneratedBiomeTileCountSystem>().TileCountsAvailable(mixed);
 var mixedPlayer=new Player();mixedPlayer.Biome=new ServerBiomePlayer{Player=mixedPlayer};
 Game.netMode=0;Check(domain.Biome.IsBiomeActive(mixedPlayer),"Natural and constructed blocks combine on client");
 Game.netMode=2;Array.Clear(Game.tile);for(int i=0;i<domain.Threshold;i++)Game.tile[10+i%20,10+i/20]=new Tile{HasTile=true,TileType=(ushort)(i<mixed[natural]?natural:domain.Tile.Type)};
 Game.GameUpdateCount+=60;Check(domain.Biome.IsBiomeActive(mixedPlayer),"Natural and constructed blocks combine on actual server scan");
 int last = domain.Threshold - 1;
 int lastX = 10 + last % 20, lastY = 10 + last / 20;
 var lastTile = Game.tile[lastX, lastY];
 Game.tile[lastX, lastY] = default;
 Game.GameUpdateCount += 59;
 Check(domain.Biome.IsBiomeActive(mixedPlayer), "Stationary player retains the mixed biome until the cache expires");
 Game.GameUpdateCount++;
 Check(!domain.Biome.IsBiomeActive(mixedPlayer), "Stationary player's biome deactivates on the exact expiry tick after removal");
 Game.tile[lastX, lastY] = lastTile;
 Game.GameUpdateCount += 59;
 Check(!domain.Biome.IsBiomeActive(mixedPlayer), "Stationary player retains the inactive biome until the next cache expiry");
 Game.GameUpdateCount++;
 Check(domain.Biome.IsBiomeActive(mixedPlayer), "Stationary player's biome reactivates on the exact expiry tick after rebuilding");
 var neighbor = new Player();
 neighbor.Biome = new ServerBiomePlayer { Player = neighbor };
 Check(domain.Biome.IsBiomeActive(neighbor), "Second player independently caches the active biome");
 Game.tile[lastX, lastY] = default;
 mixedPlayer.Biome.InvalidateScan();
 Check(!domain.Biome.IsBiomeActive(mixedPlayer) && domain.Biome.IsBiomeActive(neighbor),
   "Forcing one actor to rescan observes the missing block without changing the neighbor's cache");
 long beforeRescans = GC.GetAllocatedBytesForCurrentThread();
 bool allFresh = true;
 for (int scan = 0; scan < 16; scan++) {
  Game.tile[lastX, lastY] = scan % 2 == 0 ? lastTile : default;
  mixedPlayer.Biome.InvalidateScan();
  allFresh &= domain.Biome.IsBiomeActive(mixedPlayer) == (scan % 2 == 0);
 }
 long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeRescans;
 Check(allFresh && allocated == 0, $"Repeated forced scans observe tile changes and reuse the count buffer ({allocated} bytes allocated)");
 Game.tile[lastX, lastY] = lastTile;
 Game.tile[10, 10] = new Tile { HasTile = true, TileType = ushort.MaxValue };
 Game.tile[lastX, lastY] = new Tile { HasTile = false, TileType = lastTile.TileType };
 mixedPlayer.Biome.InvalidateScan();
 Check(mixedPlayer.Biome.Count(natural) + mixedPlayer.Biome.Count(domain.Tile.Type) == domain.Threshold - 2
  && mixedPlayer.Biome.Count(ushort.MaxValue) == 0 && mixedPlayer.Biome.Count(-1) == 0,
  "Scan ignores an unregistered active type and an empty cell retaining the constructed type");
 Game.tile[10, 10] = new Tile { HasTile = true, TileType = (ushort)natural };
 Game.tile[lastX, lastY] = lastTile;
 mixedPlayer.ghost = true;
 Check(!domain.Biome.IsBiomeActive(mixedPlayer), "Ghost cannot activate a constructed biome with a warm scan");
 mixedPlayer.ghost = false;
 Check(domain.Biome.IsBiomeActive(mixedPlayer), "Leaving ghost mode restores biome detection");
 mixedPlayer.dead = true;
 mixedPlayer.Biome.UpdateDead();
 Check(!domain.Biome.IsBiomeActive(mixedPlayer), "Dead server player cannot activate a constructed biome");
 mixedPlayer.dead = false;
 Check(domain.Biome.IsBiomeActive(mixedPlayer), "Respawn restores the constructed biome when its blocks still exist");
}
Console.WriteLine($"Constructed biome regression passed: {assertions} assertions against actual block/tile/recipe/biome/scan sources with engine stubs.");

var objects=new (BiomeObjectItem Item,ModTile Tile,int Height,int Pick,int Tier)[]{
 (new SwordTabletPlaceable(),new XianXia.Content.Tiles.SwordTabletTile(),3,150,2),
 (new SingingThunderStonePlaceable(),new XianXia.Content.Tiles.SingingThunderStoneTile(),2,110,1),
 (new RiftMembranePlaceable(),new XianXia.Content.Tiles.RiftMembraneTile(),2,110,1),
 (new BrokenHeavenTabletPlaceable(),new XianXia.Content.Tiles.BrokenHeavenTabletTile(),4,200,3),
 (new ArchiveLightPillarPlaceable(),new XianXia.Content.Tiles.ArchiveLightPillarTile(),6,225,4)
};
foreach(var entry in objects){
 entry.Item.SetStaticDefaults();entry.Item.SetDefaults();entry.Item.AddRecipes();entry.Tile.SetStaticDefaults();
 Check(entry.Item.Item.createTile==entry.Tile.Type,"Object item places matching tile");
 Check(entry.Tile.RegisteredDrop==ModContent.Id(entry.Item.GetType()),"Object mining returns one matching placeable");
 Check(entry.Item.Item.maxStack==99&&entry.Item.Item.ResearchUnlockCount==1&&entry.Item.Item.value==0,"Object stacks, researches once and cannot be sold for profit");
 var data=Terraria.ObjectData.TileObjectData.Registered[entry.Tile.Type];
 Check(data.Width==2&&data.Height==entry.Height&&data.Origin.Y==entry.Height-1,"Object preserves correct native footprint and origin");
 Check(data.CoordinatePadding==0&&data.CoordinateHeights.Length==entry.Height&&data.CoordinateHeights.All(h=>h==16),"Object preserves original 16-pixel tile sheet layout");
 Check(entry.Tile.MinPick==entry.Pick&&entry.Pick<=225,"Object can be recovered with original-game progression tools");
 TileLoader.Registered[entry.Tile.Type] = entry.Tile;
 foreach (var format in activationFormats) {
  Terraria.Localization.Language.RecoveryPickPower = format.RecoveryPickPower;
  Terraria.Localization.Language.ObjectFootprint = format.ObjectFootprint;
  var lines = new List<TooltipLine>();
  entry.Item.ModifyTooltips(lines);
  Check(lines.Count == 2 && lines[1].Name == "RecoveryPickPower"
   && lines[1].Text == string.Format(format.RecoveryPickPower, entry.Pick),
   "Both object tooltips read the placed tile's registered mining threshold");
  Check(lines[0].Name == "ObjectFootprint" && lines[0].Text == string.Format(format.ObjectFootprint, data.Width, data.Height),
   "Both object tooltips read the registered placement footprint");
 }
 var recipe=Recipe.All.Last();Check(recipe.Ingredients.Count==3&&recipe.Amount==1&&recipe.Tiles.Single()==Terraria.ID.TileID.WorkBenches,"Object recipe is accessible without a generated structure");
 for(int flags=0;flags<16;flags++){
  Game.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
  Check(recipe.Conditions.All(c=>c.Check())==((flags&(1<<(entry.Tier-1)))!=0),"Object recipe retains intended stage gate");
 }
}
var sword = objects[0];
var noRequirement = new List<TooltipLine>();
sword.Tile.MinPick = 0;
sword.Item.ModifyTooltips(noRequirement);
Check(noRequirement.Count == 1 && noRequirement[0].Name == "ObjectFootprint", "A tile without a pickaxe threshold still describes its footprint");
sword.Tile.MinPick = sword.Pick;
TileLoader.Registered.Remove(sword.Tile.Type);
Terraria.ObjectData.TileObjectData.Registered.Remove(sword.Tile.Type);
noRequirement.Clear();
sword.Item.ModifyTooltips(noRequirement);
Check(noRequirement.Count == 0, "An unavailable tile registration adds no misleading recovery tooltip");
Console.WriteLine($"Including placeable biome objects: {assertions} assertions.");
