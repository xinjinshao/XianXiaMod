using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditSectRuinPaths(Action<bool,string> check)
    {
        var hall = new Rectangle(Main.maxTilesX / 2 + 80,30,41,19); int floor = hall.Bottom - 3;
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,SlopeType Slope,bool Half)>();
        bool dryFixture = true;
        for (int x = hall.Left - 56; x < hall.Right + 56; x++) for (int y = hall.Top - 4; y < hall.Bottom + 4; y++) {
            Tile tile = Main.tile[x,y];
            dryFixture &= tile.LiquidAmount == 0 && tile.WallType == 0 && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire && !tile.HasActuator;
            saved.Add((x,y,tile.HasTile,tile.TileType,tile.TileFrameX,tile.TileFrameY,tile.Slope,tile.IsHalfBlock));
        }
        check(dryFixture, "native path fixture dry empty unmodified sky context");
        var system = ModContent.GetInstance<SectRuinPathSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        void Reset() {
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = true; tile.TileType = TileID.Stone; tile.IsHalfBlock = false; tile.Slope = SlopeType.Solid; }
            if (!SectRuinHallSystem.TryBuild(hall,new StructureMap())) throw new InvalidOperationException("path parent fixture failed");
        }
        void Cavity(int direction,int start,int width,int height) {
            for (int d = start; d < start + width; d++) for (int y = floor - height; y < floor; y++) {
                Tile tile = Main.tile[direction < 0 ? hall.Left - d : hall.Right + d - 1,y]; tile.HasTile = false;
            }
        }
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true;
            Reset(); check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _,out var failure)
                && failure == SectRuinPathSystem.ConnectionFailure.NoDryCave, "native sealed terrain reports no dry natural cave");
            Cavity(1,50,7,12); check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _), "native cave beyond the maximum tunnel exit is not excavated");
            var search = new Rectangle(hall.X,hall.Y,hall.Width + 3,hall.Height);
            var site = SectRuinHallSystem.FindPreferredSite(search,new StructureMap(),new Dictionary<string,int>());
            check(site.X == hall.X + 3 && site.Y == hall.Y && Main.tile[hall.Right + 3,floor - 3].HasTile,
                "native hall preflight selects the later cave-connected site without carving");
            Reset();
            check(SectRuinHallSystem.FindPreferredSite(search,new StructureMap(),new Dictionary<string,int>()) == hall,
                "native hall preflight retains the first safe site when no cave can be reached");
            Reset(); Cavity(1,49,8,10);
            check(SectRuinPathSystem.TryConnect(hall,new StructureMap(),out Rectangle limitPath)
                && limitPath.Width == SectRuinPathSystem.Limit && SectRuinPathSystem.HasOpenExit(limitPath,hall),
                "native path may stop at the maximum length when a full cave begins immediately outside");
            Reset(); Cavity(1,6,5,5); check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _), "native tiny void fails minimum connected natural cavity size");
            Reset(); Cavity(1,6,5,16);
            check(SectRuinPathSystem.TryConnect(hall,new StructureMap(),out Rectangle narrowPath)
                && narrowPath.Width == 5 && SectRuinPathSystem.HasOpenExit(narrowPath,hall),
                "native path ends before a narrow tall cave and preserves its full connected exit");
            Reset(); Cavity(-1,6,8,10);
            Tile missing = Main.tile[hall.Left - 6, floor];
            missing.HasTile = false;
            check(SectRuinPathSystem.TryConnect(hall, new StructureMap(), out var bridged)
                && missing.HasTile && missing.TileType == ModContent.TileType<SectRuinBrickTile>()
                && SectRuinPathSystem.HasOpenExit(bridged, hall)
                && WorldGenerationAccess.HasCavityToCenterClearance(bridged, hall, requireFooting: true),
                "native left ruin adds a brick landing and preserves exactly eighty dry cave cells");
            Reset(); Cavity(1,2,8,10);
            check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _),
                "native cavity minimum excludes the proposed tunnel footprint");
            Reset(); Cavity(-1,10,16,10); Cavity(1,6,16,10);
            Tile lip = Main.tile[hall.Right + 5, floor];
            lip.HasTile = false;
            try {
                check(SectRuinPathSystem.TryFindConnection(hall, new StructureMap(), out var supported, out _)
                    && supported.Left == hall.Right && supported.Width == 6 && !lip.HasTile,
                    "native ruin extends past an unsupported mouth to the nearest level landing without excavation");
            } finally { lip.HasTile = true; }
            config.EnableWorldGeneration = false; check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _), "native disabled generation skips paths");
            config.EnableWorldGeneration = true; Main.netMode = NetmodeID.MultiplayerClient;
            check(!SectRuinPathSystem.TryConnect(hall,new StructureMap(),out _), "native client does not excavate paths"); Main.netMode = NetmodeID.Server;
            var blocked = new StructureMap(); blocked.AddProtectedStructure(new Rectangle(hall.Left - 1,floor - 6,1,7),2); blocked.AddProtectedStructure(new Rectangle(hall.Right,floor - 6,1,7),2);
            check(!SectRuinPathSystem.TryConnect(hall,blocked,out _,out failure)
                && failure == SectRuinPathSystem.ConnectionFailure.UnsafeApproach
                && Main.tile[hall.Right,floor - 3].HasTile, "native protected approaches report unsafe terrain without carving");
            var leftBlocked = new StructureMap(); leftBlocked.AddProtectedStructure(new Rectangle(hall.Left - 1,floor - 6,1,7),2);
            Tile obstacle = Main.tile[hall.Right,floor - 3]; obstacle.LiquidAmount = 1;
            try { check(!SectRuinPathSystem.TryConnect(hall,leftBlocked,out _), "native path refuses wet approach"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.RedWire = true;
            try { check(!SectRuinPathSystem.TryConnect(hall,leftBlocked,out _), "native path refuses wired approach"); } finally { obstacle.RedWire = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !SectRuinPathSystem.TryConnect(hall,leftBlocked,out _) && obstacle.IsActuated, "native Paths rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!SectRuinPathSystem.TryConnect(hall,leftBlocked,out _), "native path refuses housing wall approach"); } finally { obstacle.WallType = 0; }
            obstacle.TileType = TileID.Containers;
            try { check(!SectRuinPathSystem.TryConnect(hall,leftBlocked,out _) && obstacle.TileType == TileID.Containers, "native path refuses and preserves existing object"); } finally { obstacle.TileType = TileID.Stone; }
            var map = new StructureMap();
            check(SectRuinPathSystem.TryConnect(hall,map,out Rectangle path) && path == new Rectangle(hall.Right,floor - 6,5,7), "native path chooses shortest safe approach to actual pre-existing cave");
            bool geometry = true;
            for (int x = path.Left; x < path.Right; x++) for (int y = path.Top; y < path.Bottom; y++) {
                Tile tile = Main.tile[x,y]; bool shell = y == path.Top || y == path.Bottom - 1;
                geometry &= tile.HasTile == shell && (!shell || (tile.TileType == ModContent.TileType<SectRuinBrickTile>() && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
            }
            check(geometry, "native connector has flat floor roof and five clear interior rows");
            check(SectRuinPathSystem.HasOpenExit(path,hall), "native completed right connector still reaches an existing cave outside its footprint");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, hall),
                "native right sect connector admits a player from the cave to the hall center");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, hall, requireFooting: true),
                "native right sect path provides continuous footing");
            check(SectRuinPathSystem.HasOpenHallEntrance(path,hall), "native right connector has a clear dry hall doorway");
            check(WorldGenerationAccess.HasPathClearance(path), "native right connector passes a full player-sized sweep");
            Tile pathObstacle = Main.tile[path.Center.X, path.Bottom - 2];
            AuditTileSnapshot savedPathObstacle = AuditTileSnapshot.Capture(pathObstacle);
            try
            {
                pathObstacle.TileType = TileID.Stone;
                pathObstacle.HasTile = true;
                check(!WorldGenerationAccess.HasPathClearance(path), "native full path sweep detects a middle obstruction");
            }
            finally { savedPathObstacle.Restore(pathObstacle); }
            Tile doorway = Main.tile[hall.Right - 2,floor - 5];
            doorway.HasTile = true;
            try { check(!SectRuinPathSystem.HasOpenHallEntrance(path,hall) && SectRuinPathSystem.HasOpenExit(path,hall),
                "native connector audit rejects a blocked inner doorway even with an open cave exit"); }
            finally { doorway.HasTile = false; }
            doorway.LiquidAmount = 1;
            try { check(!SectRuinPathSystem.HasOpenHallEntrance(path,hall), "native connector audit rejects a wet hall doorway"); }
            finally { doorway.LiquidAmount = 0; }
            Tile exit = Main.tile[path.Right,floor - 5];
            exit.HasTile = true;
            try { check(!SectRuinPathSystem.HasOpenExit(path,hall), "native read-only connector audit rejects a blocked exit row"); }
            finally { exit.HasTile = false; }
            exit.LiquidAmount = 1;
            try { check(!SectRuinPathSystem.HasOpenExit(path,hall), "native read-only connector audit rejects a wet exit row"); }
            finally { exit.LiquidAmount = 0; }
            check(!map.CanPlace(path,2), "native connector reserves its protected structure area");
            check(!Main.tile[hall.Right - 1,floor - 3].HasTile && !Main.tile[hall.Right,floor - 3].HasTile, "native connector joins open hall doorway directly");
            system.Paths.Clear(); system.Paths.Add(path); var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Paths.Count == 1 && system.Paths[0] == path, "native connector bounds survive world data roundtrip");
            check(SectRuinPathSystem.HasOpenExit(system.Paths[0],hall), "native saved connector retains its open natural cave exit");
            Tile changed = Main.tile[path.X + 1,path.Y + 2]; changed.HasTile = true;
            system.LoadWorldData(tag); check(changed.HasTile, "native connector loading does not repair or excavate player changes");
            var overlapping = new Rectangle(path.X + 1, path.Y, path.Width, path.Height);
            var adjacent = new Rectangle(path.Right, path.Y, path.Width, path.Height);
            system.Paths.Add(path);
            system.Paths.Add(overlapping);
            system.Paths.Add(adjacent);
            var mixedTag = new TagCompound();
            system.SaveWorldData(mixedTag);
            system.LoadWorldData(mixedTag);
            check(system.Paths.Count == 2 && system.Paths[0] == path && system.Paths[1] == adjacent,
                "native connector load skips duplicate and overlapping records without consuming capacity for a non-overlapping record");
            check(changed.HasTile, "native connector load filtering leaves edited terrain untouched");
            Reset(); Cavity(-1,10,16,10); Cavity(1,6,16,10); Main.tile[hall.Right,floor - 3].TileType = TileID.Containers;
            check(SectRuinPathSystem.TryConnect(hall,new StructureMap(),out path) && path.Right == hall.Left && path.Width == 9
                && Main.tile[hall.Right,floor - 3].TileType == TileID.Containers, "native blocked short approach falls back to safe other-side cave without touching object");
            check(SectRuinPathSystem.HasOpenExit(path,hall), "native completed left connector retains a cave beyond its endpoint");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, hall),
                "native left sect connector admits a player from the cave to the hall center");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, hall, requireFooting: true),
                "native left sect path provides continuous footing");
            check(SectRuinPathSystem.HasOpenHallEntrance(path,hall), "native left connector has a clear dry hall doorway");
        } finally {
            foreach (var cell in saved) {
                Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type;
                tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half;
            }
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
    }
}
