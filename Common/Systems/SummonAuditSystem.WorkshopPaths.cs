using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem {
    private static void AuditWorkshopPaths(Action<bool,string> check) {
        var room = new Rectangle(Main.maxTilesX / 2,60,FurnaceWorkshopSystem.Width,FurnaceWorkshopSystem.Height); int floor = room.Bottom - 4;
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int x = room.Left - 44; x < room.Right + 44; x++)
        for (int y = room.Top - 12; y < room.Bottom + 12; y++)
            saved.Add((x, y, AuditTileSnapshot.Capture(Main.tile[x, y])));
        var paths = ModContent.GetInstance<FurnaceWorkshopPathSystem>(); var original = new TagCompound(); paths.SaveWorldData(original); int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        try {
            foreach (var cell in saved)
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.ClearEverything();
                tile.HasTile = true;
                tile.TileType = TileID.Stone;
            }
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; var map = new StructureMap(); check(FurnaceWorkshopSystem.TryBuild(room,map,registerProtection:false),"native workshop path fixture builds actual room");
            check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native workshop path refuses solid terrain without a real cave");
            for(int x = room.Right + 5; x < room.Right + 10; x++)for(int y = floor - 4; y < floor; y++){Tile t = Main.tile[x,y];t.HasTile=false;}
            check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native workshop path refuses a tiny closed cavity");
            for(int x = room.Right + 10; x < room.Right + 26; x++)for(int y = floor - 10; y < floor; y++){Tile t = Main.tile[x,y];t.HasTile=false;}
            Tile lip = Main.tile[room.Right + 10, floor];
            lip.HasTile = false;
            try {
                var longer = FurnaceWorkshopPathSystem.FindPath(room, map);
                check(longer.Width == 11 && !lip.HasTile && WorldGenerationAccess.HasLevelLanding(longer, room),
                    "native workshop skips the shortest unsupported exit without changing terrain");
                for (int x = room.Right + 11; x < room.Right + 26; x++) { Tile t = Main.tile[x, floor]; t.HasTile = false; }
                check(FurnaceWorkshopPathSystem.FindPath(room, map).Width == 10,
                    "native workshop retains shortest safe tunnel when no level landing exists");
                Tile obstruction = Main.tile[room.Right + 11, floor - 1];
                obstruction.HasTile = true;
                try {
                    check(FurnaceWorkshopPathSystem.FindPath(room, map).Width == 17 && obstruction.HasTile,
                        "native workshop prefers a wider clear mouth before adding a landing");
                } finally { obstruction.HasTile = false; }
            } finally {
                for (int x = room.Right + 10; x < room.Right + 26; x++) { Tile t = Main.tile[x, floor]; t.HasTile = true; }
            }
            config.EnableWorldGeneration=false;check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native disabled generation never excavates workshop path");config.EnableWorldGeneration=true;
            Main.netMode=NetmodeID.MultiplayerClient;check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native client never excavates workshop path");Main.netMode=NetmodeID.Server;
            Tile obstacle=Main.tile[room.Right+2,floor-2];obstacle.RedWire=true;try{check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native workshop path preserves wired route");}finally{obstacle.RedWire=false;}
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !FurnaceWorkshopPathSystem.TryConnect(room,map,out _) && obstacle.IsActuated, "native WorkshopPaths rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.LiquidAmount=1;try{check(!FurnaceWorkshopPathSystem.TryConnect(room,map,out _),"native workshop path refuses liquid route");}finally{obstacle.LiquidAmount=0;}
            var protectedMap=new StructureMap();protectedMap.AddProtectedStructure(new Rectangle(room.Right+2,floor-4,2,4),2);check(!FurnaceWorkshopPathSystem.TryConnect(room,protectedMap,out _),"native workshop path preserves unrelated structure reservation");
            check(FurnaceWorkshopPathSystem.TryConnect(room,map,out Rectangle path)&&path.Width>=5&&path.Width<=40&&path.Height==6,"native workshop path connects within bounded excavation");
            bool shape=true;for(int x=path.Left;x<path.Right;x++)for(int y=path.Top;y<path.Bottom;y++){Tile t=Main.tile[x,y];bool shell=y==path.Top||y==path.Bottom-1;shape&=t.HasTile==shell&&(!shell||(t.TileType==ModContent.TileType<global::XianXia.Content.Tiles.FurnaceSlagTile>()&&t.Slope==SlopeType.Solid&&!t.IsHalfBlock));}
            check(shape&&FurnaceWorkshopPathSystem.HasOpenExit(path,room),"native path has four-cell walk space and real cave remains connected outside tunnel");
            check(FurnaceWorkshopPathSystem.HasOpenWorkshopEntrance(path,room),"native workshop path retains an open dry inner doorway");
            check(WorldGenerationAccess.HasPathClearance(path), "native workshop path passes a full player-sized sweep");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, room),
                "native workshop sweep crosses the cavity boundary and passes the anvil");
            check(WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true),
                "native level workshop entrance supports walking past the anvil");
            Tile lower = Main.tile[path.Right + 1, floor - 1];
            Tile upper = Main.tile[path.Right + 1, floor - 2];
            lower.HasTile = upper.HasTile = true;
            upper.TileType = TileID.Containers;
            var unreserved = new StructureMap();
            check(!FurnaceWorkshopPathSystem.TryClearMouth(path, room, unreserved) && lower.HasTile && upper.HasTile,
                "native workshop preserves the entire mouth if one obstruction is furniture");
            upper.TileType = TileID.Stone;
            check(!FurnaceWorkshopPathSystem.TryClearMouth(path, room, map) && lower.HasTile && upper.HasTile,
                "native workshop preserves reserved cave columns");
            check(FurnaceWorkshopPathSystem.TryClearMouth(path, room, unreserved) && !lower.HasTile && !upper.HasTile
                && WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true),
                "native workshop trims only the natural obstruction overlapping the player");
            Tile nearFoot = Main.tile[path.Right, floor];
            Tile farFoot = Main.tile[path.Right + 1, floor];
            try
            {
                farFoot.HasTile = false;
                check(WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true),
                    "native partial footprint remains supported at a ledge");
                nearFoot.HasTile = false;
                check(WorldGenerationAccess.HasCavityToCenterClearance(path, room)
                    && !WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true),
                    "native unsupported cave mouth has clearance but requires a jump");
                var free = new StructureMap();
                check(!FurnaceWorkshopPathSystem.TryAddLanding(path, room, map) && !nearFoot.HasTile,
                    "native landing cannot modify an already protected tunnel");
                nearFoot.RedWire = true;
                check(!FurnaceWorkshopPathSystem.TryAddLanding(path, room, free) && !nearFoot.HasTile,
                    "native landing respects wiring");
                nearFoot.RedWire = false;
                nearFoot.LiquidAmount = 1;
                check(!FurnaceWorkshopPathSystem.TryAddLanding(path, room, free) && !nearFoot.HasTile,
                    "native landing preserves liquids");
                nearFoot.LiquidAmount = 0;
                check(FurnaceWorkshopPathSystem.TryAddLanding(path, room, free) && nearFoot.HasTile
                    && nearFoot.TileType == ModContent.TileType<global::XianXia.Content.Tiles.FurnaceSlagTile>()
                    && !farFoot.HasTile && FurnaceWorkshopPathSystem.HasOpenExit(path,room)
                    && WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true),
                    "native one-tile landing restores footing while retaining the dry cave");
                check(!FurnaceWorkshopPathSystem.TryAddLanding(path, room, free), "native landing never replaces occupied ground");
            }
            finally { nearFoot.HasTile = farFoot.HasTile = true; }
            Tile trailingEdge = Main.tile[path.Right + 1, floor - 2];
            trailingEdge.HasTile = true;
            try {
                check(WorldGenerationAccess.HasPathClearance(path)
                    && !WorldGenerationAccess.HasCavityToCenterClearance(path, room),
                    "native tunnel alone misses the trailing edge of a player entering from the cavity");
            } finally { trailingEdge.HasTile = false; }
            Tile doorway = Main.tile[room.Right - 2,floor - 4];
            doorway.HasTile = true;
            try { check(!FurnaceWorkshopPathSystem.HasOpenWorkshopEntrance(path,room) && FurnaceWorkshopPathSystem.HasOpenExit(path,room),
                "native workshop doorway blockage fails the inner check despite a clear outer cave"); }
            finally { doorway.HasTile = false; }
            doorway.LiquidAmount = 1;
            try { check(!FurnaceWorkshopPathSystem.HasOpenWorkshopEntrance(path,room),"native workshop doorway rejects liquid"); }
            finally { doorway.LiquidAmount = 0; }
            check(FurnaceWorkshopSystem.StationsIntact(room)&&!map.CanPlace(path,2),"native path preserves workstations and reserves itself");
            paths.Paths.Clear();paths.Paths.Add(path);var tag=new TagCompound();paths.SaveWorldData(tag);paths.ClearWorld();paths.LoadWorldData(tag);check(paths.Paths.Count==1&&paths.Paths[0]==path,"native workshop path saves and loads its bounds");
            Tile removed=Main.tile[path.X,path.Bottom-1];removed.HasTile=false;paths.LoadWorldData(tag);check(!removed.HasTile,"native path load never repairs removed floor");
        }
        finally
        {
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            paths.LoadWorldData(original);
            Main.netMode = mode;
            config.EnableWorldGeneration = enabled;
        }
        check(saved.TrueForAll(cell => cell.Tile.Matches(Main.tile[cell.X, cell.Y])),
            "native workshop path fixture restores the original tiles, walls, liquid and wiring");
    }
}
