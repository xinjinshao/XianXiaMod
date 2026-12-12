using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Systems;
int checks=0;void Check(bool valid,string name){checks++;if(!valid)throw new Exception(name);}
SpiritChestSuppliesSystem Setup(){Main.netMode=0;Main.chest=new Chest[20];Main.tile=new Tile[840,600];WorldGen.genRand=new();ModContent.GetInstance<XianXia.XianXiaConfig>().EnableWorldGeneration=true;return new();}
Chest Gold(int index,int x=20,int y=120){var chest=new Chest{x=x,y=y};Main.chest[index]=chest;for(int c=0;c<2;c++)for(int r=0;r<2;r++)if(x+c>=0&&x+c<840&&y+r>=0&&y+r<600)Main.tile[x+c,y+r]=new Tile{HasTile=true,TileType=21,TileFrameX=(short)(36+c*18),TileFrameY=(short)(r*18)};return chest;}
foreach(int amount in new[]{4,8}){var system=Setup();var chest=Gold(0);var old=new Item{type=1,stack=3,prefix=7};chest.item[0]=old;WorldGen.genRand.PickMaximum=amount==8;system.GenerateSupplies(WorldGen.genRand);Check(ReferenceEquals(chest.item[0],old)&&old.stack==3&&old.prefix==7,"Existing loot is untouched");Check(chest.item[1].type==900&&chest.item[1].stack==amount,"Supply uses only first empty slot and bounded quantity");int calls=WorldGen.genRand.Calls;system.GenerateSupplies(WorldGen.genRand);Check(WorldGen.genRand.Calls==calls&&chest.item.Count(i=>i.type==900)==1,"Repeated generation hook is idempotent");}
foreach(int invalid in Enumerable.Range(0,12)){var system=Setup();var chest=Gold(0);switch(invalid){case 0:chest.x=-1;break;case 1:chest.x=839;break;case 2:chest.y=99;break;case 3:chest.y=400;break;case 4:Main.tile[20,120].TileFrameX=72;break;case 5:Main.tile[21,121].HasTile=false;break;case 6:Main.tile[20,120].TileType=467;break;case 7:chest.item=Enumerable.Range(0,40).Select(_=>new Item{type=1,stack=1}).ToArray();break;case 8:chest.item[0]=new Item{type=900,stack=1};break;case 9:chest.item=null;break;case 10:Main.tile[21,121].TileFrameY=0;break;case 11:chest.x=int.MaxValue;break;}int count=chest.item?.Count(i=>i.type==900)??0;system.GenerateSupplies(WorldGen.genRand);Check((chest.item?.Count(i=>i.type==900)??0)==count&&WorldGen.genRand.Calls==0,"Invalid protected full or already supplied chests never consume loot roll");}
{var system=Setup();for(int i=0;i<10;i++)Gold(i,20+i*3);system.GenerateSupplies(WorldGen.genRand);Check(Main.chest.Where(c=>c!=null).Count(c=>c.item.Any(i=>i.type==900))==2,"World width caps added supply chests");}
{var system=Setup();var chest=Gold(0);WorldGen.genRand.Win=false;system.GenerateSupplies(WorldGen.genRand);Check(chest.item.All(i=>i.IsAir),"Failed probability roll adds nothing");}
foreach(int gate in new[]{0,1}){var system=Setup();var chest=Gold(0);if(gate==0)Main.netMode=1;else ModContent.GetInstance<XianXia.XianXiaConfig>().EnableWorldGeneration=false;system.GenerateSupplies(WorldGen.genRand);Check(chest.item.All(i=>i.IsAir)&&WorldGen.genRand.Calls==0,"Client and disabled world generation never change loot");}
{var system=Setup();Gold(0);system.GenerateSupplies(WorldGen.genRand);Main.chest=new Chest[20];var next=Gold(0);system.ClearWorld();system.GenerateSupplies(WorldGen.genRand);Check(next.item.Any(i=>i.type==900),"New world reset releases generation guard");}
Console.WriteLine($"Spirit chest supply generation: {checks} checks; chest/tile/random engine boundary mocked.");

foreach(bool maximum in new[]{false,true}) {
 var system=Setup();WorldGen.genRand.PickMaximum=maximum;
 for(int i=0;i<10;i++){var chest=Gold(i,20+i*3);chest.item[0]=new Item{type=1,stack=i+1,prefix=7};}
 var originals=Main.chest.Where(c=>c!=null).Select(c=>c.item[0]).ToArray();system.GenerateSupplies(WorldGen.genRand);
 Check(WorldGen.genRand.Calls==10,"Every eligible chest rolls even after the reservoir reaches its cap");
 Check(Main.chest.Where(c=>c!=null).Count(c=>c.item.Any(i=>i.type==900))==2,"Reservoir preserves the world supply cap");
 Check(maximum?Main.chest[0].item.Any(i=>i.type==900)&&Main.chest[1].item.Any(i=>i.type==900):Main.chest[9].item.Any(i=>i.type==900),"Random retention can keep early candidates or select the last candidate");
 Check(Main.chest.Where(c=>c!=null).Select(c=>c.item[0]).SequenceEqual(originals),"Deferred supply allocation never replaces existing chest items");
}
{var system=Setup();var duplicate=Gold(0);Main.chest[1]=duplicate;system.GenerateSupplies(WorldGen.genRand);Check(WorldGen.genRand.Calls==1&&duplicate.item.Count(i=>i.type==900)==1,"Duplicate chest references enter selection only once");}
Console.WriteLine($"Including unbiased capped chest selection: {checks} checks.");

foreach(int mode in new[]{0,1,2}) {
 Main.netMode=mode;var actor=new Player();var stone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();stone.SetDefaults();stone.Item.type=900;stone.Item.stack=5;
 stone.UpdateInventory(actor);
 Check(actor.State.discoveredSpiritualEnergy==(mode!=1)&&actor.State.Revisions==(mode!=1?1:0),"Inventory awareness is discovered once by authority only");
 stone.UpdateInventory(actor);Check(actor.State.Revisions==(mode!=1?1:0)&&stone.Item.stack==5,"Carried stones are not consumed and repeated ticks do not change revision");
}
Main.netMode=2;
foreach(int invalid in Enumerable.Range(0,5)) {
 var actor=new Player();var stone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();stone.Item.type=900;stone.Item.stack=1;
 switch(invalid){case 0:actor=null;break;case 1:actor.active=false;break;case 2:actor.dead=true;break;case 3:actor.Ready=false;break;case 4:stone.Item.stack=0;break;}
 stone.UpdateInventory(actor);Check(actor==null||!actor.State.discoveredSpiritualEnergy,"Invalid inventory lifecycle cannot grant awareness");
}
{var actor=new Player();var stone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();stone.Item.type=900;stone.Item.stack=1;Check(stone.OnPickup(actor)&&actor.State.discoveredSpiritualEnergy,"Existing ground pickup behavior remains available");}
Console.WriteLine($"Including carried stone awareness: {checks} checks; player inventory boundary mocked.");

foreach(int invalid in Enumerable.Range(0,5)) {
 Main.netMode=2;var actor=new Player();var stone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();stone.Item.type=900;stone.Item.stack=1;
 switch(invalid){case 0:actor=null;break;case 1:actor.active=false;break;case 2:actor.dead=true;break;case 3:actor.Ready=false;break;case 4:stone.Item.stack=0;break;}
 Check(stone.OnPickup(actor)&&(actor==null||!actor.State.discoveredSpiritualEnergy),"Unavailable pickup recipient safely skips awareness without changing pickup permission");
}
foreach(int mode in new[]{0,1,2}) {
 Main.netMode=mode;var actor=new Player();var stone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();stone.Item.type=900;stone.Item.stack=2;
 actor.ghost=true;stone.UpdateInventory(actor);
 Check(stone.OnPickup(actor)&&!actor.State.discoveredSpiritualEnergy&&actor.State.Revisions==0&&stone.Item.stack==2,
    "A ghost cannot discover through inventory or pickup, and the item remains intact.");
 actor.ghost=false;
 Check(stone.OnPickup(actor)&&actor.State.discoveredSpiritualEnergy&&actor.State.Revisions==(mode==1?0:1),"Pickup retains immediate awareness and authority revision");
 stone.UpdateInventory(actor);stone.OnPickup(actor);
 Check(actor.State.Revisions==(mode==1?0:1)&&stone.Item.stack==2,"Pickup followed by inventory and repeated pickup grants no duplicate revision");
}
Console.WriteLine($"Including safe pickup awareness: {checks} checks.");
var sourceStone=new XianXia.Content.Items.Materials.LowGradeSpiritStone();sourceStone.Item.type=900;sourceStone.Item.stack=4;
var sourceLines=new List<Terraria.ModLoader.TooltipLine>();
XianXia.Common.Systems.CalamityRecipeSystem.SourceHint="";sourceStone.ModifyTooltips(sourceLines);
Check(sourceLines.Count==1 && sourceLines[0].Text=="Mods.XianXia.Items.LowGradeSpiritStone.FishingSource: registered item 900",
    "Spirit stone always advertises the registered fishing crate without an unavailable compatibility source");
sourceLines.Clear();
XianXia.Common.Systems.CultivationFishingRules.AllowsHoney=true;
sourceStone.ModifyTooltips(sourceLines);
Check(sourceLines.Count==1 && sourceLines[0].Text=="Mods.XianXia.Items.LowGradeSpiritStone.HoneyFishingSource: registered item 900",
    "Hive stone source uses the localized honey hint and the same registered crate");
sourceLines.Clear();
XianXia.Common.Systems.CultivationFishingRules.AllowsHoney=false;
XianXia.Common.Systems.CalamityRecipeSystem.SourceHint="localized registered recipe source";sourceStone.ModifyTooltips(sourceLines);
Check(sourceLines.Count==2&&sourceLines[1].Text==XianXia.Common.Systems.CalamityRecipeSystem.SourceHint,
    "Optional source is displayed alongside the native fishing source");
Check(sourceStone.Item.type==900&&sourceStone.Item.stack==4,"Reading source hint does not consume or replace the stone");
Console.WriteLine($"Including optional source tooltip: {checks} checks.");
