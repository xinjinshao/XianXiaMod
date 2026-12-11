namespace Microsoft.Xna.Framework {public record struct Rectangle(int X,int Y,int Width,int Height){public int Left=>X;public int Right=>X+Width;public int Top=>Y;public int Bottom=>Y+Height;}}
namespace Terraria {public class Tile{public bool HasTile,IsHalfBlock,HasActuator,IsActuated,RedWire,BlueWire,GreenWire,YellowWire;public short TileFrameX,TileFrameY;public ushort TileType,WallType;public byte LiquidAmount;public Terraria.ID.SlopeType Slope;}public class WorldFileData{public int Seed;}public static class Main{public static WorldFileData ActiveWorldFileData=new();public static int maxTilesX=60,maxTilesY=60;public static bool[] wallHouse=new bool[1000];public static double worldSurface=20,rockLayer=30;public static Tile[,] tile=new Tile[60,60];}public static class Utils{public static int Clamp(int v,int lo,int hi)=>Math.Clamp(v,lo,hi);}public static class WorldGen{public static Utilities.UnifiedRandom genRand=new();public static int Calls;public static bool Allow=true,Partial,BadFrames,Throws,FrameThrows;public static List<(int X,int Y)> Positions=new();public static bool InWorld(int x,int y,int margin)=>x>=margin&&y>=margin&&x<60-margin&&y<60-margin;public static void SquareTileFrame(int x,int y){if(FrameThrows)throw new InvalidOperationException("fixture frame fault");}public static void PlaceObject(int x,int y,int type){Calls++;Positions.Add((x,y));if(!Allow)return;for(int col=0;col<2;col++)for(int row=0;row<3;row++){Main.tile[x+col,y-row].HasTile=true;Main.tile[x+col,y-row].TileType=(ushort)type;Main.tile[x+col,y-row].TileFrameX=(short)(BadFrames?99:col*16);Main.tile[x+col,y-row].TileFrameY=(short)((2-row)*16);if(Throws)throw new InvalidOperationException("fixture engine placement fault");if(Partial)return;}}}}
namespace Terraria.Utilities {public class UnifiedRandom{private readonly Random r;public UnifiedRandom(int seed=123){r=new(seed);}public bool LowOnly;public int Next(int lo,int hi)=>LowOnly?lo:r.Next(lo,hi);public int Next(int max)=>LowOnly?0:r.Next(max);public bool NextBool(int n)=>r.Next(n)==0;}}
namespace XianXia.Common.Systems {public static class ModCompatibilitySystem{public static bool CalamityLoaded=>false;}}
namespace Terraria.ID{public enum SlopeType:byte{Solid=0,Down=1} public static class TileID{public const int Dirt=1,Stone=2,ClayBlock=3,Mud=4,SnowBlock=5,IceBlock=6,Ash=7,Ebonstone=8,Crimstone=9,Pearlstone=10;}}
namespace Terraria.IO{public class GameConfiguration{}}
namespace Terraria.WorldBuilding{public static class GenVars{public static StructureMap structures=new();} public class StructureMap {public List<Microsoft.Xna.Framework.Rectangle> Areas=new(); public bool CanPlace(Microsoft.Xna.Framework.Rectangle area,bool[] allowed,int padding){int l=area.Left-padding,r=area.Right+padding,t=area.Top-padding,b=area.Bottom+padding;return !Areas.Any(p=>l<p.Right&&r>p.Left&&t<p.Bottom&&b>p.Top);} public void AddProtectedStructure(Microsoft.Xna.Framework.Rectangle area,int padding=0)=>Areas.Add(new(area.X-padding,area.Y-padding,area.Width+2*padding,area.Height+2*padding));} public class GenPass{public string Name;}}
namespace Terraria.GameContent.Generation{public class GenerationProgress{public string Message;public List<(string Message, double Value)> Updates=new();public void Set(double value)=>Updates.Add((Message,value));}public class PassLegacy:Terraria.WorldBuilding.GenPass{public PassLegacy(string name,Action<GenerationProgress,Terraria.IO.GameConfiguration> action){Name=name;}}}
namespace Terraria.Localization{public static class Language{public static string GetTextValue(string key)=>key;public static string GetTextValue(string key,object argument)=>$"{key} ({argument})";}}
namespace Terraria.ModLoader{public static class TileLoader{public static int TileCount=1000;}public class Logger{public List<string> InfoMessages=new(),WarnMessages=new();public void Info(string msg)=>InfoMessages.Add(msg);public void Warn(string msg)=>WarnMessages.Add(msg);}public class Mod{public Logger Logger=new();}public class ModSystem{public Mod Mod=new();public virtual void ClearWorld() {} public virtual void PostWorldGen() {} public virtual void ModifyWorldGenTasks(List<Terraria.WorldBuilding.GenPass> t,ref double weight){}}public static class ModContent{public static int TileType<T>()=>42;public static int WallType<T>()=>43;public static T GetInstance<T>() where T:new()=>new();}}
namespace XianXia{public class XianXiaConfig{public bool EnableWorldGeneration=true;}}
namespace XianXia.Content.Tiles{public class SpiritOreTile{}public class SpiritMossTile{}public class GreenwoodSoilTile{}public class SpiritHerbTile{}public class FurnaceSlagTile{}public class BlackFurnaceWall{}public class ThunderCloudTile{}public class StarAbyssCrystalTile{}public class SectRuinBrickTile{}public class FallenHeavenJadeTile{}public class MoonboneTile{}public class SwordTabletTile{}public class SingingThunderStoneTile{}public class RiftMembraneTile{}public class BrokenHeavenTabletTile{}public class ArchiveLightPillarTile{}}

// Hall construction is verified against the native engine; this project isolates object placement.
namespace XianXia.Common.Systems { public class SectRuinHallSystem { public static List<Microsoft.Xna.Framework.Rectangle> Fixtures=new(); public List<Microsoft.Xna.Framework.Rectangle> Halls=>Fixtures; public List<Microsoft.Xna.Framework.Rectangle> Generate(List<Microsoft.Xna.Framework.Rectangle> regions)=>regions; } }

// Garden terrain/crops are verified by the native audit; this harness isolates object placement.
namespace XianXia.Common.Systems
{
    public class GreenwoodGardenSystem
    {
        public static int LastFinishedRegionCount;
        public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {}
        public void FinishGeneration(List<Microsoft.Xna.Framework.Rectangle> regions) => LastFinishedRegionCount = regions.Count;
    }
}

namespace Terraria.ObjectData { public class TileObjectData {public int Width=2,Height=3,CoordinateWidth=16,CoordinatePadding=0;public (int X,int Y) Origin=(0,2);public static TileObjectData GetTileData(int type,int style)=>new();} }

namespace XianXia.Common.Systems
{
    public class FurnaceWorkshopSystem
    {
        public readonly List<Microsoft.Xna.Framework.Rectangle> Workshops = [new(12, 12, 35, 17)];
        public static int Attempts;
        public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {}
        public static int TryPlaceSupplyChest(Microsoft.Xna.Framework.Rectangle room) => Attempts++;
    }
}

// Shrine terrain and actual two-row stone placement are covered by the loaded native audit.
namespace XianXia.Common.Systems { public class ThunderCloudShrineSystem { public const int StoneOffset=24,FloorDepth=3; public List<Microsoft.Xna.Framework.Rectangle> Shrines=new(); public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {} public static bool IsPlannedStone(int x,int y)=>false; } }

namespace XianXia.Common.Systems { public class FallenHeavenCourtSystem { public const int TabletOffset=10,PillarOffset=35,FloorDepth=3; public List<Microsoft.Xna.Framework.Rectangle> Courts=new(); public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {} public static bool IsPlannedObject(int type,int height,int x,int y)=>false; } }

namespace XianXia.Common.Systems { public class StarAbyssBridgeSystem { public const int MembraneOffset=21,BridgeRow=15; public List<Microsoft.Xna.Framework.Rectangle> Bridges=new(); public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {} public static bool IsPlannedMembrane(int x,int y)=>false; } }

namespace XianXia.Common.Systems { public class MoonboneTerraceSystem { public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {} } }

namespace XianXia.Common.Systems
{
    public class ShallowSpiritChamberSystem
    {
        public readonly List<Microsoft.Xna.Framework.Rectangle> Chambers = [new(12, 12, 29, 15), new(48, 12, 29, 15)];
        public static readonly List<int> Attempts = new();
        public void Generate(List<Microsoft.Xna.Framework.Rectangle> regions) {}
        public static int TryPlaceSupplyChest(Microsoft.Xna.Framework.Rectangle area)
        {
            Attempts.Add(area.X);
            return area.X == 12 ? -1 : 0;
        }
    }
}

namespace XianXia.Common.Systems
{
    public class SpiritChestSuppliesSystem
    {
        public static int LastWorldSeed;
        public void GenerateWorldSupplies(int worldSeed) => LastWorldSeed = worldSeed;
    }
}
