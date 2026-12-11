using Terraria;using Microsoft.Xna.Framework;using XianXia.Common.Systems;using System.Reflection;
int assertions=0;void Check(bool ok,string msg){assertions++;if(!ok)throw new Exception(msg);}void Reset(){for(int x=0;x<60;x++)for(int y=0;y<60;y++)Main.tile[x,y]=new();WorldGen.genRand=new();WorldGen.Calls=0;WorldGen.Positions.Clear();WorldGen.Allow=true;WorldGen.Partial=WorldGen.BadFrames=WorldGen.Throws=WorldGen.FrameThrows=false;Terraria.WorldBuilding.GenVars.structures=new();}
var type=typeof(GeneratedBiomeWorldGenSystem);var place=type.GetMethod("PlaceObjects",BindingFlags.NonPublic|BindingFlags.Instance);List<Rectangle> regions=[new(12,12,20,20)];
Main.ActiveWorldFileData.Seed = 20261218;
new GeneratedBiomeWorldGenSystem().PostWorldGen();
Check(FurnaceWorkshopSystem.Attempts == 1, "Each registered workshop gets one supply chest attempt");
Check(ShallowSpiritChamberSystem.Attempts.SequenceEqual(new[] { 12, 48 }),
    "A failed mining chest does not skip the next registered chamber");
Check(SpiritChestSuppliesSystem.LastWorldSeed == Main.ActiveWorldFileData.Seed, "Post-generation chest supplies receive the world seed");
Reset();for(int x=12;x<32;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=88;}var system=new GeneratedBiomeWorldGenSystem();place.Invoke(system,new object[]{77,2,regions,88,3});Check(system.Mod.Logger.InfoMessages[0].Contains("2/2"),"Count complete placed objects");Check(WorldGen.Positions.All(p=>p.X>=12&&p.X+1<32&&p.Y-2>=12&&p.Y<32),"Placement stays in matching region");Check(WorldGen.Positions.Count==2,"Stops after enough complete objects");
Reset();for(int x=12;x<32;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=99;}for(int x=12;x<32;x++)for(int y=12;y<32;y++){Main.tile[x,y].HasTile=true;Main.tile[x,y].TileType=99;}system=new();place.Invoke(system,new object[]{77,2,regions,88,3});Check(WorldGen.Calls==0&&system.Mod.Logger.WarnMessages.Count==1,"Wrong biome support rejected and reported");
Reset();for(int x=12;x<32;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=88;}WorldGen.Allow=false;system=new();place.Invoke(system,new object[]{77,2,regions,88,3});Check(system.Mod.Logger.InfoMessages[0].Contains("0/2")&&system.Mod.Logger.WarnMessages.Count==1,"Engine failures never counted as success");
Reset();for(int x=12;x<32;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=88;Main.tile[x,24].LiquidAmount=255;}for(int x=12;x<32;x++)for(int y=12;y<32;y++){Main.tile[x,y].LiquidAmount=255;}system=new();place.Invoke(system,new object[]{77,2,regions,88,3});Check(WorldGen.Calls==0,"Liquid-filled object space rejected");
Reset();for(int x=10;x<30;x++)for(int y=10;y<30;y++){Main.tile[x,y].HasTile=true;Main.tile[x,y].TileType=2;}int painted=GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(20,20,5,5,100,101,101,Terraria.WorldBuilding.GenVars.structures);Check(painted>0,"Painting reports actual tile count");Check(Main.tile[20,20].WallType==101&&(Main.tile[20,20].TileType==100||Main.tile[20,20].TileType==101),"Tile and wall IDs have independent meaning even when equal");Reset();Check(GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(20,20,5,5,100,101,-1,Terraria.WorldBuilding.GenVars.structures)==0,"Empty regions do not pretend to paint ground");
Reset();WorldGen.genRand.LowOnly=true;for(int x=20;x<22;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=88;}system=new();place.Invoke(system,new object[]{77,1,regions,88,3});Check(system.Mod.Logger.InfoMessages[0].Contains("1/1")&&WorldGen.Positions.Single()==(20,24),"Exhaustive fallback finds legal ledge missed by every random sample");
var pedestal=type.GetMethod("TryPlacePedestal",BindingFlags.NonPublic|BindingFlags.Static);
Reset();Check((bool)pedestal.Invoke(null,new object[]{77,88,3,20,25})&&Main.tile[20,25].TileType==88,"Empty dry site receives matching pedestal and object");
Reset();Main.tile[20,23].HasTile=true;Main.tile[20,23].TileType=99;Check(!(bool)pedestal.Invoke(null,new object[]{77,88,3,20,25})&&Main.tile[20,23].TileType==99&&!Main.tile[20,25].HasTile,"Pedestal never overwrites occupied site");
Reset();WorldGen.Allow=false;Check(!(bool)pedestal.Invoke(null,new object[]{77,88,3,20,25})&&!Main.tile[20,25].HasTile&&!Main.tile[21,25].HasTile,"Failed object placement removes newly added pedestal");
var passes = new List<Terraria.WorldBuilding.GenPass> { new() { Name="Shinies" }, new() { Name="Cleanup" } }; double weight=0;
system.ModifyWorldGenTasks(passes,ref weight);
Check(passes.Select(pass => pass.Name).SequenceEqual(new[] {
    "Shinies", "XianXia Cultivation Biomes", "Cleanup", "XianXia Cultivation Objects"
}), "Without a vein pass, biome paint follows ore and object placement still follows cleanup");
var veins = new SpiritVeinWorldGenSystem();
var sharedRandom = new Terraria.Utilities.UnifiedRandom(1234);
WorldGen.genRand = sharedRandom;
int first = GeneratedBiomeWorldGenSystem.TerrainRandom(true, 7).Next(int.MaxValue);
int second = GeneratedBiomeWorldGenSystem.TerrainRandom(true, 7).Next(int.MaxValue);
Check(first == second && ReferenceEquals(sharedRandom, WorldGen.genRand)
    && WorldGen.genRand.Next(int.MaxValue) == new Terraria.Utilities.UnifiedRandom(1234).Next(int.MaxValue),
    "Isolated terrain draws are repeatable and leave the shared generator untouched.");
Check(ReferenceEquals(sharedRandom, GeneratedBiomeWorldGenSystem.TerrainRandom(false, 7)),
    "Non-Calamity worlds retain the original random stream.");
var veinProgress = new Terraria.GameContent.Generation.GenerationProgress();
var generateVeins = typeof(SpiritVeinWorldGenSystem).GetMethod("GenerateShallowSpiritVeins", BindingFlags.NonPublic | BindingFlags.Instance);
generateVeins.Invoke(veins, new object[] { veinProgress, new Terraria.IO.GameConfiguration() });
Check(veinProgress.Message == "Mods.XianXia.WorldGeneration.ShallowSpiritVeins",
    "Shallow vein generation reads progress text through localization.");
Check(veinProgress.Updates.Select(update => update.Value).SequenceEqual(new[] { 1d }),
    "A world with zero patch attempts still completes the generation pass.");
var patchProgress = new Terraria.GameContent.Generation.GenerationProgress();
var biomeProgress = new Terraria.GameContent.Generation.GenerationProgress();
int worldWidth = Main.maxTilesX;
int worldHeight = Main.maxTilesY;
try
{
    Main.maxTilesX = 660;
    Main.maxTilesY = 1200;
    generateVeins.Invoke(veins, new object[] { patchProgress, new Terraria.IO.GameConfiguration() });
    type.GetMethod("GenerateCultivationBiomes", BindingFlags.NonPublic | BindingFlags.Instance)
        .Invoke(new GeneratedBiomeWorldGenSystem(), new object[] { biomeProgress, new Terraria.IO.GameConfiguration() });
}
finally { Main.maxTilesX = worldWidth; Main.maxTilesY = worldHeight; }
Check(veins.Regions.Count == 0 && patchProgress.Updates.Select(update => update.Value).SequenceEqual(new[] { 0d, 1d / 3, 2d / 3, 1d }),
    "Progress counts attempted patches even when none falls inside the available tile fixture.");
string[] terrainBiomes = ["GreenwoodHerbGardenBiome", "SunkenFurnaceVeinBiome", "ThunderMarshCloudsBiome",
    "StarAbyssRiftBiome", "TenThousandSectsRuinsBiome", "FallenHeavenPalaceBiome", "MoonboneAbyssBiome"];
Check(biomeProgress.Updates.SequenceEqual(terrainBiomes.Select((biome, index) =>
    ($"Mods.XianXia.WorldGeneration.CultivationDomains (Mods.XianXia.Biomes.{biome}.DisplayName)", index / 7d))
    .Append(("Mods.XianXia.WorldGeneration.CultivationDomains (Mods.XianXia.Biomes.MoonboneAbyssBiome.DisplayName)", 1d))),
    "Terrain generation reports each localized biome in order and completes even when all candidate cells are unavailable.");
var structureProgress = new Terraria.GameContent.Generation.GenerationProgress();
type.GetMethod("PlaceCultivationObjects", BindingFlags.NonPublic | BindingFlags.Instance)
    .Invoke(new GeneratedBiomeWorldGenSystem(), new object[] { structureProgress, new Terraria.IO.GameConfiguration() });
string[] structures = ["SectRuins", "ThunderShrines", "StarBridges", "FallenCourts", "GreenwoodGardens",
    "FurnaceWorkshops", "MoonboneTerraces", "ShallowChambers"];
Check(structureProgress.Updates.SequenceEqual(structures.Select((name, index) =>
    ($"Mods.XianXia.WorldGeneration.CultivationStructure (Mods.XianXia.WorldGeneration.{name})", index / 8d))
    .Append(("Mods.XianXia.WorldGeneration.CultivationStructure (Mods.XianXia.WorldGeneration.ShallowChambers)", 1d))),
    "Structure placement reports distinct localized names and advances through every checkpoint to completion.");
foreach (bool veinsFirst in new[] { false, true })
{
    passes = [new() { Name = "Shinies" }];
    if (veinsFirst) veins.ModifyWorldGenTasks(passes, ref weight);
    system.ModifyWorldGenTasks(passes, ref weight);
    if (!veinsFirst) veins.ModifyWorldGenTasks(passes, ref weight);
    Check(passes.Select(pass => pass.Name).SequenceEqual(new[] {
        "Shinies", SpiritVeinWorldGenSystem.GenerationPassName, "XianXia Cultivation Biomes", "XianXia Cultivation Objects"
    }), "Final ore pass is handled safely and either registration order produces the same pipeline");
}
passes = [new() { Name = "Shinies" }, new() { Name = "Cleanup" }];
veins.ModifyWorldGenTasks(passes, ref weight);
passes.Insert(1, new() { Name = "Other mod's terrain pass" });
system.ModifyWorldGenTasks(passes, ref weight);
Check(passes.Select(pass => pass.Name).SequenceEqual(new[] {
    "Shinies", "Other mod's terrain pass", SpiritVeinWorldGenSystem.GenerationPassName,
    "XianXia Cultivation Biomes", "Cleanup", "XianXia Cultivation Objects"
}), "An intervening terrain pass does not displace the shallow vein dependency");
passes = [new() { Name = "Cleanup" }];
var retainedRegions = new[] { "furnace", "greenwood", "thunder", "star", "sect", "heaven", "moonbone" }
    .Select(name => (List<Rectangle>)type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(system))
    .ToArray();
foreach (var pending in retainedRegions) pending.Add(new Rectangle(12, 12, 20, 20));
system.PostWorldGen();
Check(GreenwoodGardenSystem.LastFinishedRegionCount == 1, "Final placement receives current world terrain regions.");
system.ModifyWorldGenTasks(passes, ref weight);
veins.ModifyWorldGenTasks(passes, ref weight);
Check(passes.Count == 1 && passes[0].Name == "Cleanup", "Neither generation system installs tasks without the ore anchor");
system.PostWorldGen();
Check(retainedRegions.All(pending => pending.Count == 0) && GreenwoodGardenSystem.LastFinishedRegionCount == 0,
    "A second generation pipeline without the ore anchor never hands inherited coordinates to final placement.");
Reset();SectRuinHallSystem.Fixtures.Add(new Rectangle(12,12,41,19));
for(int x=12;x<53;x++){Main.tile[x,28].HasTile=true;Main.tile[x,28].TileType=88;}
system=new();place.Invoke(system,new object[]{42,2,new List<Rectangle>{new(12,12,41,19)},88,3});
Check(WorldGen.Positions.SequenceEqual(new[]{(22,27),(41,27)}),"Sword tablets prefer two deliberate hall floor positions before random fallback");
SectRuinHallSystem.Fixtures.Clear();
// Link all three real paint paths; only the engine structure map and tile storage are mocked.
Reset();for(int x=10;x<30;x++)for(int y=10;y<30;y++){Main.tile[x,y].HasTile=true;Main.tile[x,y].TileType=2;Main.tile[x,y].WallType=7;}
var reserved=new Terraria.WorldBuilding.StructureMap();reserved.AddProtectedStructure(new Rectangle(19,10,3,20));
Check(GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(20,20,7,7,100,101,43,reserved)>0,"Ground ellipse still paints outside reservation");
Check(Enumerable.Range(19,3).All(x=>Enumerable.Range(10,20).All(y=>Main.tile[x,y].TileType==2&&Main.tile[x,y].WallType==7)),"Ground ellipse preserves reserved natural tiles and walls");
Reset();for(int x=10;x<30;x++)for(int y=10;y<30;y++){Main.tile[x,y].HasTile=true;Main.tile[x,y].TileType=2;}
Check(SpiritVeinWorldGenSystem.PaintVein(20,20,7,7,reserved)>0,"Shallow veins still paint outside reservation");
Check(Enumerable.Range(19,3).All(x=>Enumerable.Range(10,20).All(y=>Main.tile[x,y].TileType==2)),"Shallow veins preserve reserved natural cells");
Reset();Check(GeneratedBiomeWorldGenSystem.PaintCloudEllipse(20,20,7,7,42,reserved)>0,"Clouds still fill unreserved dry sky");
Check(Enumerable.Range(19,3).All(x=>Enumerable.Range(10,20).All(y=>!Main.tile[x,y].HasTile)),"Clouds preserve reserved empty structure space");
Reset();Check(!WorldGenerationProtection.CanChange(20,20,null),"Missing structure map does not grant permission");
Check(!WorldGenerationProtection.CanChange(-1,20,new()),"Out of world cell rejected");
var full=new Terraria.WorldBuilding.StructureMap();full.AddProtectedStructure(new Rectangle(10,10,20,20));
Check(GeneratedBiomeWorldGenSystem.PaintCloudEllipse(20,20,7,7,42,full)==0,"Fully protected clouds report zero placed cells");
Check(!WorldGenerationProtection.CanChange(18,20,reserved)&&WorldGenerationProtection.CanChange(17,20,reserved),"One-cell framing buffer respected");
Main.tile[20, 20].YellowWire = true;
var unreserved = new Terraria.WorldBuilding.StructureMap();
Check(!WorldGenerationProtection.CanChange(20, 20, unreserved)
    && !WorldGenerationProtection.CanChange(19, 20, unreserved)
    && !WorldGenerationProtection.CanChange(22, 22, unreserved),
    "Unregistered infrastructure is protected from both direct writes and neighbor framing.");
Check(WorldGenerationProtection.CanChange(23, 20, unreserved), "Natural terrain beyond the infrastructure buffer remains eligible.");
Main.wallHouse[7] = true;
Action<Tile>[] infrastructure = [
    tile => tile.RedWire = true, tile => tile.BlueWire = true,
    tile => tile.GreenWire = true, tile => tile.YellowWire = true,
    tile => tile.HasActuator = true, tile => tile.IsActuated = true,
    tile => tile.WallType = 7
];
for (int painter = 0; painter < 3; painter++)
{
    Reset();
    bool solid = painter != 2;
    for (int x = 14; x <= 26; x++)
        for (int y = 14; y <= 26; y++)
            Main.tile[x,y] = new Tile { HasTile = solid, TileType = 2 };
    for (int i = 0; i < infrastructure.Length; i++)
        infrastructure[i](Main.tile[17 + i,20]);
    var map = new Terraria.WorldBuilding.StructureMap();
    int count = painter switch {
        0 => GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(20,20,6,6,100,101,43,map),
        1 => SpiritVeinWorldGenSystem.PaintVein(20,20,6,6,map),
        _ => GeneratedBiomeWorldGenSystem.PaintCloudEllipse(20,20,6,6,42,map)
    };
    Check(count > 0, "Protection leaves ordinary cells available to each painter");
    Check(Enumerable.Range(17, infrastructure.Length).All(x => Main.tile[x,20].HasTile == solid
        && Main.tile[x,20].TileType == 2 && Main.tile[x,20].WallType == (x == 23 ? 7 : 0)),
        "Terrain paint preserves unreserved wiring, actuators and housing walls");
}
Main.wallHouse[7] = false;
Reset();var occupied=new Terraria.WorldBuilding.StructureMap();occupied.AddProtectedStructure(new Rectangle(20,20,2,6));
Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(77,88,3,20,25,occupied)&&WorldGen.Calls==0&&!Main.tile[20,25].HasTile,"Protected empty pedestal site never changes terrain or calls engine");
Reset();for(int x=20;x<22;x++){Main.tile[x,25].HasTile=true;Main.tile[x,25].TileType=88;}
Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(77,88,3,20,25,occupied)&&WorldGen.Calls==0,"Protected direct object placement rejected");
Reset();Main.tile[20,23].RedWire=true;
Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(77,88,3,20,25,new())&&WorldGen.Calls==0,"Wired empty site rejected");
Reset();Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(77,88,2,20,25,new())&&WorldGen.Calls==0,"Mismatched engine dimensions rejected before writing outside footprint");
foreach(int failure in new[]{0,1,2,3,4}) {
 Reset();var support=Main.tile[20,25];support.TileType=99;support.TileFrameX=36;support.TileFrameY=54;support.Slope=(Terraria.ID.SlopeType)1;support.IsHalfBlock=true;
 WorldGen.Allow=failure!=0;WorldGen.Partial=failure==1;WorldGen.BadFrames=failure==2;WorldGen.Throws=failure==3;WorldGen.FrameThrows=failure==4;
 bool failed=false;try{failed=!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(77,88,3,20,25,new());}catch(InvalidOperationException){failed=true;}
 Check(failed&&support.TileType==99&&support.TileFrameX==36&&support.TileFrameY==54&&support.Slope==(Terraria.ID.SlopeType)1&&support.IsHalfBlock
  &&Enumerable.Range(20,2).All(x=>Enumerable.Range(22,4).All(y=>!Main.tile[x,y].HasTile)),"Engine refusal/partial/wrong-frame/placement or frame exception restores full original footprint including foundation metadata");
}
Reset();SectRuinHallSystem.Fixtures.Add(new Rectangle(12,12,41,19));occupied=new();occupied.AddProtectedStructure(SectRuinHallSystem.Fixtures[0]);
for(int x=22;x<24;x++){Main.tile[x,28].HasTile=true;Main.tile[x,28].TileType=42;}
var ownedSupport = Main.tile[23,28];
ownedSupport.LiquidAmount = 1;
Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(42,42,3,22,28,occupied)
    && ownedSupport.LiquidAmount == 1 && WorldGen.Calls == 0,"Wet support rejected even in the owned hall");
ownedSupport.LiquidAmount = 0;
ownedSupport.IsActuated = true;
Check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(42,42,3,22,28,occupied)
    && ownedSupport.IsActuated && WorldGen.Calls == 0,"Actuated support rejected before placement");
ownedSupport.IsActuated = false;
Check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(42,42,3,22,28,occupied),"Owned hall interior allows its planned sword tablet despite own reservation");
SectRuinHallSystem.Fixtures.Clear();
Console.WriteLine($"Actual world-generation source regression passed: {assertions} assertions; mocked tile placement and structure-map boundaries, no full world generated.");
