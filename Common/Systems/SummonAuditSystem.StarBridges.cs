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
    private static void AuditStarBridges(Action<bool,string> check)
    {
        var area = new Rectangle(Main.maxTilesX / 2 + 80,30,45,27);
        var previousChests = (Chest[])Main.chest.Clone();
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int x = area.Left - 30; x < area.Right + 30; x++) for (int y = area.Top - 4; y < area.Bottom + 34; y++) {
            saved.Add((x, y, AuditTileSnapshot.Capture(Main.tile[x, y])));
        }
        var system = ModContent.GetInstance<StarAbyssBridgeSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; system.ClearWorld();
            var edgeSource = new Rectangle(120, (int)Main.rockLayer + 55, 70, 40);
            Rectangle ordinarySearch = StarAbyssBridgeSystem.BridgeSearchBounds(edgeSource, fallback: false);
            Rectangle fallbackSearch = StarAbyssBridgeSystem.BridgeSearchBounds(edgeSource, fallback: true);
            check(fallbackSearch.Contains(ordinarySearch) && fallbackSearch.Right > ordinarySearch.Right
                && fallbackSearch.Left == 12 && fallbackSearch.Top == (int)Main.rockLayer,
                "native fallback bridge search widens without passing above the cavern bounds or outside world margins");
            foreach (var cell in saved)
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.ClearEverything();
                tile.HasTile = true;
                tile.TileType = TileID.Stone;
            }
            config.EnableWorldGeneration = false;
            check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native disabled generation skips star bridges"); config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native client cannot build star bridges"); Main.netMode = NetmodeID.Server;
            var protectedMap = new StructureMap(); protectedMap.AddProtectedStructure(area,2);
            check(!StarAbyssBridgeSystem.TryBuild(area,protectedMap),"native star bridge preserves protected terrain");
            Tile obstacle = Main.tile[area.X + 5,area.Y + 5]; obstacle.TileType = TileID.Containers;
            try { check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native star bridge preserves existing objects"); }
            finally { obstacle.TileType = TileID.Stone; }
            obstacle.LiquidAmount = 1;
            try { check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native star bridge refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.YellowWire = true;
            try { check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native star bridge refuses wiring"); } finally { obstacle.YellowWire = false; }
            obstacle.HasActuator = true;
            try { check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native star bridge refuses actuators"); } finally { obstacle.HasActuator = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !StarAbyssBridgeSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native StarBridges rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!StarAbyssBridgeSystem.TryBuild(area,new StructureMap()),"native star bridge preserves housing walls"); } finally { obstacle.WallType = WallID.None; }
            check(!StarAbyssBridgeSystem.TryBuild(new Rectangle(-1,30,45,27),new StructureMap()),"native star bridge rejects invalid bounds");
            check(!StarAbyssBridgeSystem.TryBuild(new Rectangle(area.X,30,45,26),new StructureMap()),"native star bridge rejects incorrect dimensions");
            var map = new StructureMap(); check(StarAbyssBridgeSystem.TryBuild(area,map),"native star bridge builds in approved natural terrain");
            int crystal = ModContent.TileType<StarAbyssCrystalTile>(), count = 0; bool shape = true;
            for (int dx = 0; dx < 45; dx++) for (int dy = 0; dy < 27; dy++) {
                Tile tile = Main.tile[area.X + dx,area.Y + dy];
                bool crossing = (dy == 15 || dy == 16) && !(dx >= 8 && dx <= 10) && !(dx >= 34 && dx <= 36);
                bool side = (dx < 2 || dx >= 43) && !(dy >= 11 && dy <= 14) && !(dy >= 20 && dy <= 24);
                bool expected = dy >= 25 || (dy < 2 && (dx < 9 || dx >= 36)) || crossing || side;
                shape &= tile.HasTile == expected && (!expected || (tile.TileType == crystal && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
                if (tile.HasTile && tile.TileType == crystal) count++;
            }
            check(shape && count == 252,"native star bridge has 252 crystals broken upper crossing and complete lower landing");
            foreach (int gap in new[] { 8,34 })
                check(!Collision.SolidCollision(new Vector2((area.X + gap) * 16,(area.Y + 15) * 16),48,32,true),"native engine confirms three-column bridge gap through both deck rows");
            foreach (int row in new[] { 11,20 }) foreach (int side in new[] { 0,43 })
                check(!Collision.SolidCollision(new Vector2((area.X + side) * 16,(area.Y + row) * 16),20,42,true),"native engine fits a player-sized body through each upper and lower side entrance");
            check(Collision.SolidCollision(new Vector2((area.X + 21) * 16,(area.Y + 15) * 16),32,32,true)
                && Collision.SolidCollision(new Vector2(area.X * 16,(area.Y + 25) * 16),45 * 16,32,true),"native engine confirms center bridge support and lower crystal landing");
            check(!map.CanPlace(area,2),"native star bridge reserves protected footprint");
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + 22) * 16,(area.Y + 12) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.StarAbyssRiftBiome>().IsBiomeActive(visitor),"native star bridge alone activates actual server rift biome scan");
            int membrane = ModContent.TileType<RiftMembraneTile>(), stoneX = area.X + 21, floor = area.Y + 15;
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(membrane,crystal,2,stoneX,floor,map),"native bridge membrane requires registered ownership");
            system.Bridges.Add(area);
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(membrane,crystal,2,stoneX + 3,floor,map),"native bridge exception rejects a different protected position");
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(membrane,crystal,2,stoneX,floor,map) && StarAbyssBridgeSystem.MembraneIntact(area),
                "native bridge places actual two-by-two rift membrane with complete frames");
            Tile frame = Main.tile[stoneX,floor - 2]; short before = frame.TileFrameX; frame.TileFrameX = 16;
            try { check(!StarAbyssBridgeSystem.MembraneIntact(area),"native membrane audit rejects wrong frames without relying on counts"); } finally { frame.TileFrameX = before; }
            int landing = area.Top + StarAbyssBridgeSystem.LowerLandingRow;
            int chestX = area.Left + StarAbyssBridgeSystem.SupplyChestOffset, chestY = landing - 2;
            Tile chestCell = Main.tile[chestX, chestY];
            chestCell.HasTile = true;
            chestCell.TileType = TileID.Stone;
            check(StarAbyssBridgeSystem.TryPlaceSupplyChest(area) < 0 && chestCell.HasTile && chestCell.TileType == TileID.Stone,
                "native star bridge supplies preserve an occupied chest position");
            chestCell.ClearEverything();
            int chestIndex = StarAbyssBridgeSystem.TryPlaceSupplyChest(area);
            check(chestIndex >= 0 && Chest.FindChest(chestX, chestY) == chestIndex && StarAbyssBridgeSystem.MembraneIntact(area),
                "native star bridge places a supply chest on the lower landing without disturbing the membrane");
            check(WorldGenerationAccess.HasPathClearance(new Rectangle(area.Left + 1, landing - 5, area.Width - 2, 6)),
                "native player-sized collision sweep crosses the entire lower landing with the chest in place");
            AuditSupplyGuide(check, chestX, chestY, "Bridge");
            Item[] supplies = Main.chest[chestIndex].item;
            check(supplies[0].type == ItemID.Rope && supplies[0].stack == 40
                && supplies[1].type == ItemID.Glowstick && supplies[1].stack == 20
                && supplies[2].type == ItemID.RecallPotion && supplies[2].stack == 1,
                "native star bridge chest supplies traversal and a return potion");
            foreach (Item item in supplies)
                item.TurnToAir();
            check(StarAbyssBridgeSystem.TryPlaceSupplyChest(area) < 0 && supplies[0].IsAir,
                "native star bridge chest cannot be refilled");
            var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Bridges.Count == 1 && system.Bridges[0] == area,"native bridge bounds survive world data roundtrip");
            check(Chest.FindChest(chestX, chestY) == chestIndex && supplies[0].IsAir,
                "native star bridge metadata preserves the looted chest");
            frame.HasTile = false; Tile lower = Main.tile[area.X,area.Y + 25]; lower.HasTile = false; system.LoadWorldData(tag);
            check(!frame.HasTile && !lower.HasTile,"native bridge loading does not restore removed membrane or landing");
            tag["starAbyssBridges"] = new List<TagCompound> {
                new() { ["x"] = area.X, ["y"] = area.Y }, new() { ["x"] = area.X + 1, ["y"] = area.Y },
                new() { ["x"] = -1, ["y"] = area.Y }, new() { ["x"] = area.X, ["y"] = area.Y }
            };
            system.LoadWorldData(tag);
            check(system.Bridges.Count == 1 && system.Bridges[0] == area,"native bridge load rejects overlapping duplicate and invalid records");
            check(system.Connectors.Count == 0, "native legacy bridge records do not create a connector on load");

            foreach (bool left in new[] { true, false })
            {
                void ResetCave()
                {
                    foreach (var cell in saved)
                    {
                        Tile tile = Main.tile[cell.X, cell.Y];
                        tile.ClearEverything();
                        tile.HasTile = true;
                        tile.TileType = TileID.Stone;
                    }
                    int caveStart = left ? area.Left - 28 : area.Right + 8;
                    for (int x = caveStart; x < caveStart + 20; x++)
                    for (int y = landing - 6; y < landing; y++)
                    {
                        Tile cavity = Main.tile[x, y];
                        cavity.HasTile = false;
                    }
                }
                ResetCave();
                int blockX = left ? area.Left - 5 : area.Right + 5;
                Tile wired = Main.tile[blockX, landing - 2];
                wired.RedWire = true;
                check(StarAbyssBridgeSystem.TryBuild(area, new StructureMap(), out var blocked) && blocked.Width == 0
                    && Main.tile[blockX, landing - 2].RedWire,
                    "native star bridge omits a cable-obstructed connector without changing the wiring");
                ResetCave();
                int outside = left ? -1 : 1;
                int exit = left ? area.Left - 9 : area.Right + 8;
                Tile pinch = Main.tile[exit + outside, landing - 3];
                pinch.HasTile = true;
                check(StarAbyssBridgeSystem.TryBuild(area, new StructureMap(), out var wider)
                    && wider.Width == 10 && WorldGenerationAccess.HasLevelLanding(wider, area),
                    "native star bridge skips an exit that blocks the trailing edge of the player hitbox");
                ResetCave();
                if (!left)
                {
                    var fallback = new Rectangle(area.X, area.Y - 6, area.Width, area.Height);
                    var search = new Rectangle(area.X - 24, area.Y - 24, area.Width + 48, area.Height + 48);
                    var preferred = StarAbyssBridgeSystem.PreferConnectedSite(fallback, search, new StructureMap());
                    check(preferred == area && Main.tile[area.Right, landing - 2].HasTile,
                        "native bridge prefers a nearby connected site without carving during the search");
                    var distant = new Rectangle(area.X, area.Y + 30, area.Width, area.Height);
                    var column = new Rectangle(area.X, area.Y, area.Width, area.Height + 30);
                    check(StarAbyssBridgeSystem.PreferConnectedSite(distant, column, new StructureMap()) == area
                        && Main.tile[area.Right, landing - 2].HasTile,
                        "native bridge finds a connected site outside the local search radius without carving");
                    check(StarAbyssBridgeSystem.PreferConnectedSite(distant, column, new StructureMap(), requireDrop: true) == distant,
                        "native rope search skips exits that lead to level ground");
                    var reservedCave = new StructureMap();
                    reservedCave.AddProtectedStructure(new Rectangle(area.Right, landing - 6, 20, 7));
                    check(StarAbyssBridgeSystem.PreferConnectedSite(distant, column, reservedCave) == distant,
                        "native bridge retains its fallback when the wider search only finds a protected approach");

                    void OpenDrop()
                    {
                        for (int x = area.Right + 8; x < area.Right + 12; x++)
                        for (int y = landing; y < landing + 4; y++)
                        {
                            Tile cell = Main.tile[x, y];
                            cell.HasTile = false;
                        }
                    }

                    OpenDrop();
                    Tile wet = Main.tile[area.Right + 8, landing + 2];
                    wet.LiquidAmount = 1;
                    check(StarAbyssBridgeSystem.TryBuild(area, new StructureMap(), out var wetPath)
                        && wetPath.Width == 0 && wet.LiquidAmount == 1,
                        "native star bridge leaves a wet descent untouched");
                    ResetCave();
                    OpenDrop();
                    var protectedDrop = new StructureMap();
                    protectedDrop.AddProtectedStructure(new Rectangle(area.Right + 8, landing + 3, 1, 1));
                    check(StarAbyssBridgeSystem.TryBuild(area, protectedDrop, out var protectedPath)
                        && protectedPath.Width != 8 && !Main.tile[area.Right + 8, landing + 3].HasTile,
                        "native star bridge respects structure protection below the connector");
                    ResetCave();
                    OpenDrop();
                    check(StarAbyssBridgeSystem.PreferConnectedSite(distant, column, new StructureMap(), requireDrop: true) == area,
                        "native rope search accepts the same cavity after a safe dry drop opens");
                    check(StarAbyssBridgeSystem.TryBuild(area, new StructureMap(), out var dryPath)
                        && dryPath.Width == 8 && WorldGenerationAccess.HasPathClearance(dryPath)
                        && WorldGenerationAccess.GetDryExitDrop(dryPath.Right, landing, 1,
                            StarAbyssBridgeSystem.MaximumExitDrop, allowRope: true) == 4
                        && Main.tileRope[TileID.Rope]
                        && StarAbyssBridgeSystem.HasExitRope(dryPath.Right, landing, 4),
                        "native star bridge connects to a dry four-tile drop with a continuous climbable rope");
                    system.Connectors.Add(area, dryPath);
                    var ropeTag = new TagCompound();
                    system.SaveWorldData(ropeTag);
                    Tile removedRope = Main.tile[dryPath.Right, landing + 2];
                    removedRope.HasTile = false;
                    system.LoadWorldData(ropeTag);
                    check(system.Connectors.TryGetValue(area, out var loadedDryPath) && loadedDryPath == dryPath
                        && !StarAbyssBridgeSystem.HasExitRope(dryPath.Right, landing, 4),
                        "native star bridge reload does not replace a missing rope tile");
                    system.LoadWorldData(tag);
                    ResetCave();
                }
                var connectedMap = new StructureMap();
                var expected = new Rectangle(left ? area.Left - 8 : area.Right, landing - 4, 8, 5);
                check(StarAbyssBridgeSystem.TryBuild(area, connectedMap, out var connector) && connector == expected
                    && WorldGenerationAccess.HasPathClearance(connector) && !connectedMap.CanPlace(connector, 2)
                    && WorldGenerationAccess.CanWalkFromEdge(left ? connector.Left : connector.Right, left,
                        left ? area.Left + 3 : area.Right - 3, landing),
                    "native star bridge protects the shortest dry, walkable side connector");
                int flatExit = left ? connector.Left - 1 : connector.Right;
                check(!Main.tile[flatExit, landing - 1].HasTile, "native flat star bridge exit has no climbing rope");
                system.Connectors.Add(area, connector);
                var connectedTag = new TagCompound();
                system.SaveWorldData(connectedTag);
                Tile removedSupport = Main.tile[connector.Left, landing];
                removedSupport.HasTile = false;
                system.LoadWorldData(connectedTag);
                check(system.Connectors.TryGetValue(area, out var loaded) && loaded == connector
                    && !Main.tile[connector.Left, landing].HasTile,
                    "native connected bridge saves side and width without rebuilding a removed connector tile");
                system.LoadWorldData(tag);
            }
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
        check(saved.TrueForAll(cell => cell.Tile.Matches(Main.tile[cell.X, cell.Y])),
            "native star bridge fixture restores the original tiles, walls, liquid and wiring");
    }
}
