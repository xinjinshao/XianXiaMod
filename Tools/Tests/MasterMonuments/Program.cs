using Terraria;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ObjectData;
using XianXia.Common.Items;
int assertions=0;void Check(bool ok,string message){assertions++;if(!ok)throw new Exception(message);}
var item=new TestItem();item.SetStaticDefaults();item.SetDefaults();var i=item.Item;
Check(i.master&&i.rare==ItemRarityID.Master,"Master collectible identity");Check(i.ResearchUnlockCount==1,"Research one collectible");Check(i.createTile==7&&i.consumable,"Placement consumes one item");Check(i.useStyle==ItemUseStyleID.Swing&&i.useTime==10&&i.useAnimation==15,"Native placement timings");Check(i.autoReuse&&i.useTurn&&i.maxStack==Item.CommonMaxStack,"Normal furniture behavior");
var tile=new TestTile();tile.SetStaticDefaults();var d=TileObjectData.Registered;
Check(d.Width==2&&d.Height==3,"2x3 object footprint");Check(d.Origin.X==0&&d.Origin.Y==2,"Placement origin at bottom");Check(d.CoordinatePadding==0&&d.CoordinateWidth==16&&d.CoordinateHeights.SequenceEqual(new[]{16,16,16}),"32x48 unpadded source matches six frames");Check(d.AnchorBottom.Width==2&&d.AnchorBottom.Offset==0&&d.AnchorBottom.Type==(AnchorType.SolidTile|AnchorType.SolidWithTop|AnchorType.Table),"Two supporting cells required");Check(Main.tileFrameImportant[7]&&Main.tileNoAttach[7],"Furniture frame flags");Check(!Main.tileLavaDeath[7]&&!d.LavaDeath,"Collectible survives lava");Check(tile.Drop==91,"Native destruction returns original collectible");
var lamp=new XianXia.Content.Tiles.BossDecorations.AbyssalStarWombLampTile();lamp.SetStaticDefaults();float r=0,g=0,b=0;lamp.ModifyLight(0,0,ref r,ref g,ref b);Check(Main.tileLighted[lamp.Type]&&Math.Abs(r-.18f)<.001f&&Math.Abs(g-.10f)<.001f&&Math.Abs(b-.35f)<.001f,"Lamp registers violet emission");
for (int x = 0; x < 2; x++)
for (int y = 0; y < 3; y++)
    Main.tile[3 + x, 3 + y] = new Tile { HasTile = true, TileType = (ushort)lamp.Type, TileFrameX = (short)(16 * x), TileFrameY = (short)(16 * y) };
Main.netMode = NetmodeID.MultiplayerClient;
lamp.HitWire(4, 5);
Check(Main.tile[4, 5].TileFrameX == 16 && NetMessage.Updates.Count == 0, "Clients do not toggle or send lamp tiles");
Main.netMode = NetmodeID.Server;
Main.tile[3, 3].HasTile = false;
lamp.HitWire(4, 5);
Check(Main.tile[4, 5].TileFrameX == 16 && NetMessage.Updates.Count == 0, "Incomplete lamp ignores the wire pulse");
Main.tile[3, 3].HasTile = true;
Wiring.running = true;
lamp.HitWire(4, 5);
lamp.ModifyLight(3, 3, ref r, ref g, ref b);
Check(r == 0 && g == 0 && b == 0 && Main.tile[4, 5].TileFrameX == 48
    && Wiring.Skipped.Distinct().Count() == 6 && NetMessage.Updates.SequenceEqual(new[] { (3, 3, 2, 3) }),
    "One lamp pulse toggles the entire footprint and suppresses repeated wire callbacks");
int frameX = 0, frameY = 0;
lamp.AnimateIndividualTile(lamp.Type, 4, 5, ref frameX, ref frameY);
Check(frameX == 0 && frameY == 0, "The lamp draws its dark sprite directly from saved off-state tile frames");
lamp.HitWire(3, 3);
lamp.ModifyLight(4, 5, ref r, ref g, ref b);
Check(b > r && Main.tile[4, 5].TileFrameX == 16 && NetMessage.Updates.Count == 2, "A later pulse restores the light from another cell");
Wiring.running = false;
Main.netMode = 0;
var tileSpiritVeinWyrmTrophy=new XianXia.Content.Tiles.BossDecorations.SpiritVeinWyrmTrophyTile();tileSpiritVeinWyrmTrophy.SetStaticDefaults();Check(tileSpiritVeinWyrmTrophy.Drop==Terraria.ModLoader.ModContent.ItemType<XianXia.Content.Items.HandGenerated.SpiritVeinWyrmTrophy>(),"SpiritVeinWyrmTrophy returns same item");
var tileAbyssalStarWombLamp=new XianXia.Content.Tiles.BossDecorations.AbyssalStarWombLampTile();tileAbyssalStarWombLamp.SetStaticDefaults();Check(tileAbyssalStarWombLamp.Drop==Terraria.ModLoader.ModContent.ItemType<XianXia.Content.Items.HandGenerated.AbyssalStarWombLamp>(),"AbyssalStarWombLamp returns same item");
var tileMedicineKingCauldronDecoration=new XianXia.Content.Tiles.BossDecorations.MedicineKingCauldronDecorationTile();tileMedicineKingCauldronDecoration.SetStaticDefaults();Check(tileMedicineKingCauldronDecoration.Drop==Terraria.ModLoader.ModContent.ItemType<XianXia.Content.Items.HandGenerated.MedicineKingCauldronDecoration>(),"MedicineKingCauldronDecoration returns same item");
var tileSilentTabletDecoration=new XianXia.Content.Tiles.BossDecorations.SilentTabletDecorationTile();tileSilentTabletDecoration.SetStaticDefaults();Check(tileSilentTabletDecoration.Drop==Terraria.ModLoader.ModContent.ItemType<XianXia.Content.Items.HandGenerated.SilentTabletDecoration>(),"SilentTabletDecoration returns same item");
var frame=new XianXia.Content.Tiles.BossDecorations.EndgameRouteFrameTile();frame.SetStaticDefaults();
Check(frame.Drop==Terraria.ModLoader.ModContent.ItemType<XianXia.Content.Items.HandGenerated.EndgameRouteFrame>(),"Frame drops original item");
Check(TileObjectData.Registered.Width==2&&TileObjectData.Registered.Height==3&&Main.tileLighted[frame.Type],"Frame registers footprint and light");
Check(tile.MapName == null && frame.MapName != null, "Only the route frame registers dynamic map text");
for (int cell = 0; cell < 6; cell++)
{
 int x = cell % 2, y = cell / 2;
 Main.LocalPlayer = new Player();
 Check(frame.HasSmartInteract(x, y, default), "All frame cells offer smart interaction");
 frame.MouseOver(x, y);
 Check(Main.LocalPlayer.cursorItemIconEnabled && Main.LocalPlayer.cursorItemIconID == frame.Drop
   && Main.LocalPlayer.noThrow == 2, "Hover uses the route-frame item icon with throw suppression");
}
var colors=new[]{(.08f,.08f,.08f),(.12f,.3f,.18f),(.32f,.08f,.06f),(.18f,.1f,.35f)};
for(int route=0;route<4;route++){
 XianXia.Common.Systems.DownedBossSystem.ChosenRoute=(XianXia.Common.Systems.DownedBossSystem.EndgameRoute)route;
 frame.ModifyLight(0,0,ref r,ref g,ref b);var color=colors[route];
 Check(Math.Abs(r-color.Item1)<.001f&&Math.Abs(g-color.Item2)<.001f&&Math.Abs(b-color.Item3)<.001f,"Live route color "+route);
 Check(frame.MapName("Route frame", 0, 0).StartsWith("Route frame · Mods.XianXia.Routes." + XianXia.Common.Systems.DownedBossSystem.ChosenRoute), "Map callback shows the current route " + route);
 Main.Chat.Clear();Check(frame.RightClick(0,0),"Right click handled "+route);
 Check(Main.Chat.Count==(route==0?1:2)&&Main.Chat[0].Contains("Routes."+XianXia.Common.Systems.DownedBossSystem.ChosenRoute),"Current route text "+route);
 if(route>0)Check(Main.Chat[1].Contains(XianXia.Common.Systems.DownedBossSystem.ChosenRoute+"Description"),"Uses route effect key "+route);
 Check((int)XianXia.Common.Systems.DownedBossSystem.ChosenRoute==route,"Read does not change route "+route);
}
XianXia.Common.Systems.DownedBossSystem.ChosenRoute = XianXia.Common.Systems.DownedBossSystem.EndgameRoute.None;
Main.LocalPlayer.active = true;
Main.Chat.Clear();
Check(frame.RightClick(0, 0) && Main.Chat.Count == 2 && Main.Chat[1] == "Current preparation for active player",
 "Uncommitted frame emits the current preparation after the world status");
XianXia.Common.Systems.DownedBossSystem.ChosenRoute = XianXia.Common.Systems.DownedBossSystem.EndgameRoute.RebuildHeaven;
Main.Chat.Clear();
Check(frame.RightClick(0, 0) && Main.Chat.Count == 3 && Main.Chat[1].Contains("RebuildHeavenDescription")
    && Main.Chat[2] == "Current reward recipe",
 "Committed frame emits the recipe after the world ending description");
Main.LocalPlayer.dead = true;
Main.Chat.Clear();
Check(frame.RightClick(0, 0) && Main.Chat.Count == 2 && Main.Chat[1].Contains("RebuildHeavenDescription"),
 "Dead viewer sees the committed world description without personal recipe advice");
XianXia.Common.Systems.DownedBossSystem.OldHeavenDaoCoreDefeated = false;
Main.Chat.Clear();
Check(frame.RightClick(0, 0) && Main.Chat.Count == 3 && Main.Chat[2].Contains("LockedRewardNeedsCore"),
 "Dead viewer can still read the public route reward prerequisite");
XianXia.Common.Systems.DownedBossSystem.OldHeavenDaoCoreDefeated = true;
XianXia.Common.Systems.DownedBossSystem.ChosenRoute = XianXia.Common.Systems.DownedBossSystem.EndgameRoute.None;
Main.Chat.Clear();
Check(frame.RightClick(0, 0) && Main.Chat.Count == 1, "Dead viewer sees only the uncommitted world status");
Main.LocalPlayer.dead = false;
Main.dedServ=true;Main.Chat.Clear();Check(frame.RightClick(0,0)&&Main.Chat.Count==0,"Dedicated server produces no chat");Main.dedServ=false;
Console.WriteLine($"Master monument actual-hook regression passed: {assertions} assertions; mocked engine registration boundary.");
class TestItem:MasterBossMonument { protected override int MonumentTile=>7; }
class TestTile:MasterBossMonumentTile { protected override int MonumentItem=>91; }
