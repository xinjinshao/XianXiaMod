using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Common.Players;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditShallowChambers(Action<bool,string> check)
    {
        var area = new Rectangle(Main.maxTilesX / 2 + 80,30,29,15);
        int ore = ModContent.TileType<SpiritOreTile>(), moss = ModContent.TileType<SpiritMossTile>();
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,SlopeType Slope,bool Half)>(); bool dry = true;
        for (int x = area.Left - 20; x < area.Right + 20; x++) for (int y = area.Top - 4; y < area.Bottom + 4; y++) {
            Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0 && tile.WallType == WallID.None && !tile.HasActuator
                && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire;
            saved.Add((x,y,tile.HasTile,tile.TileType,tile.TileFrameX,tile.TileFrameY,tile.Slope,tile.IsHalfBlock));
        }
        check(dry,"native shallow chamber fixture dry unwired sky context");
        var system = ModContent.GetInstance<ShallowSpiritChamberSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode, local = Main.myPlayer; Player previousPlayer = Main.player[0];
        var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        var previousChests = (Chest[])Main.chest.Clone();
        var previousItems = Main.item.Where(item => item?.active == true).ToHashSet();
        void Reset(int ores = 12,int mosses = 40) {
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = true; tile.TileType = TileID.Stone; tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; }
            for (int i = 0; i < mosses; i++) { Tile tile = Main.tile[area.X + i % 29,area.Bottom - 1 - i / 29]; tile.TileType = (ushort)moss; }
            for (int i = 0; i < ores; i++) { Tile tile = Main.tile[area.X + i % 29,area.Y + 3 + i / 29]; tile.TileType = (ushort)ore; }
        }
        int OreCount(Rectangle? bounds = null)
        {
            Rectangle footprint = bounds ?? area;
            int result = 0;
            for (int x = footprint.Left; x < footprint.Right; x++)
            for (int y = footprint.Top; y < footprint.Bottom; y++)
                if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ore)
                    result++;
            return result;
        }
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; system.ClearWorld();
            Reset(0); check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber never invents ore in a moss-only vein");
            Reset(1,38); check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber requires forty existing spirit tiles");
            Reset(65); check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()) && OreCount() == 65,"native shallow chamber refuses a vein too rich to preserve all original ore");
            Reset(); config.EnableWorldGeneration = false;
            check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native disabled generation skips shallow chambers"); config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native client cannot build shallow chambers"); Main.netMode = NetmodeID.Server;
            var reserved = new StructureMap(); reserved.AddProtectedStructure(area,2);
            check(!ShallowSpiritChamberSystem.TryBuild(area,reserved),"native shallow chamber preserves protected terrain");
            Tile obstacle = Main.tile[area.X + 5,area.Y + 5]; obstacle.TileType = TileID.Containers;
            try { check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native shallow chamber preserves existing objects"); } finally { obstacle.TileType = TileID.Stone; }
            obstacle.LiquidAmount = 1;
            try { check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.RedWire = true;
            try { check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber refuses wiring"); } finally { obstacle.RedWire = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native ShallowChambers rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.HasActuator = true;
            try { check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber refuses actuators"); } finally { obstacle.HasActuator = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()),"native shallow chamber preserves housing walls"); } finally { obstacle.WallType = WallID.None; }
            check(!ShallowSpiritChamberSystem.TryBuild(new Rectangle(-1,30,29,15),new StructureMap()),"native shallow chamber rejects invalid bounds");
            check(!ShallowSpiritChamberSystem.TryBuild(new Rectangle(area.X,30,29,14),new StructureMap()),"native shallow chamber rejects incorrect dimensions");
            var map = new StructureMap(); check(ShallowSpiritChamberSystem.TryBuild(area,map),"native shallow chamber builds in its actual existing spirit vein");
            int solid = 0, exposed = 0; bool shape = true;
            for (int dx = 0; dx < 29; dx++) for (int dy = 0; dy < 15; dy++) {
                Tile tile = Main.tile[area.X + dx,area.Y + dy];
                bool expected = dy >= 12 || (dy < 2 && (dx < 5 || dx >= 24)) || ((dx == 0 || dx == 28) && dy >= 2 && dy < 8);
                bool oreCell = (dy == 12 && new[] {3,7,11,17,21,25}.Contains(dx)) || (dy == 13 && dx < 6);
                shape &= tile.HasTile == expected && (!expected || (tile.TileType == (oreCell ? ore : moss) && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
                if (tile.HasTile) solid++; if (tile.HasTile && tile.TileType == ore && dy == 12) exposed++;
            }
            check(shape && solid == 119 && exposed == 6 && OreCount() == 12 && ShallowSpiritChamberSystem.OreSeamIntact(area),
                "native shallow chamber retains twelve original ore cells with six exposed six buried and 119 total solid cells");
            bool intactLeftApproach = ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: true);
            Tile rightApproachBlock = Main.tile[area.Right + 1, area.Top + ShallowSpiritChamberSystem.FloorRow - 1];
            var originalApproach = new List<(int X, int Y, AuditTileSnapshot Snapshot)>();
            try
            {
                for (int x = area.Right; x < area.Right + 2; x++)
                for (int y = area.Top + ShallowSpiritChamberSystem.FloorRow - 4; y < area.Top + ShallowSpiritChamberSystem.FloorRow; y++)
                {
                    Tile tile = Main.tile[x, y];
                    originalApproach.Add((x, y, AuditTileSnapshot.Capture(tile)));
                    tile.ClearEverything();
                }
                check(ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: false), "native cleared external chamber approach is detected");
                check(ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: false), "native player-sized collision sweep reaches the chamber center");
                Tile interiorBlock = Main.tile[area.Right - 4, area.Top + ShallowSpiritChamberSystem.FloorRow - 2];
                AuditTileSnapshot originalInterior = AuditTileSnapshot.Capture(interiorBlock);
                try
                {
                    interiorBlock.TileType = TileID.Stone;
                    interiorBlock.HasTile = true;
                    check(ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: false)
                        && !ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: false),
                        "native sweep catches an interior obstruction beyond an open mouth");
                }
                finally { originalInterior.Restore(interiorBlock); }
                rightApproachBlock.HasTile = true;
                check(!ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: false)
                    && ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: true) == intactLeftApproach
                    && ShallowSpiritChamberSystem.OreSeamIntact(area), "native external obstruction blocks only one side and leaves chamber ore intact");
            }
            finally
            {
                foreach (var cell in originalApproach) cell.Snapshot.Restore(Main.tile[cell.X, cell.Y]);
            }
            foreach (int stand in new[] { 0,14,27 }) {
                var feet = new Vector2((area.X + stand) * 16,(area.Y + 12) * 16);
                check(!Collision.SolidCollision(feet - new Vector2(0,42),20,42,true) && Collision.SolidCollision(feet,20,16,true),
                    "native shallow chamber fits a standing player with support at both entrances and center");
            }
            check(!map.CanPlace(area,2),"native shallow chamber reserves protected footprint");
            var visitor = new Player { whoAmI = 0, active = true }; visitor.Center = new Vector2((area.X + 14) * 16,(area.Y + 9) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.ShallowSpiritVeinsBiome>().IsBiomeActive(visitor),"native shallow chamber alone activates actual server starter biome scan");
            system.Chambers.Add(area); var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Chambers.Count == 1 && system.Chambers[0] == area,"native shallow chamber bounds survive world data roundtrip");
            Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = 0; Main.player[0] = visitor;
            int mineX = area.X + 3, mineY = area.Y + 12; WorldGen.KillTile(mineX,mineY);
            int stone = ModContent.ItemType<global::XianXia.Content.Items.Materials.LowGradeSpiritStone>();
            Item[] drops = Main.item.Where(item => item?.active == true && !previousItems.Contains(item) && item.type == stone).ToArray();
            check(!Main.tile[mineX,mineY].HasTile && drops.Length == 1 && drops[0].stack == 1,"native actual mining of exposed chamber ore drops exactly one low-grade spirit stone");
            var state = visitor.GetModPlayer<XianXiaPlayer>(); var beforePickup = state.CaptureSnapshot();
            check(ItemLoader.OnPickup(drops[0],visitor) && state.CaptureSnapshot() == (beforePickup with { Discovered = true, Revision = beforePickup.Revision + 1u }),
                "native mined chamber stone passes official pickup dispatch and awakens spiritual-energy discovery once");
            system.LoadWorldData(tag); check(!Main.tile[mineX,mineY].HasTile,"native shallow chamber load does not regenerate mined ore");
            Main.netMode = NetmodeID.Server;
            Reset(1); check(ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()) && OreCount() == 1 && ShallowSpiritChamberSystem.OreSeamIntact(area),
                "native one-ore source exposes exactly one ore cell without minting others");
            Reset(64); check(ShallowSpiritChamberSystem.TryBuild(area,new StructureMap()) && OreCount() == 64 && ShallowSpiritChamberSystem.OreSeamIntact(area),
                "native maximum-capacity source preserves all sixty-four ore cells");
            void OpenNaturalCave(int floorOffset = 0, int distance = 6)
            {
                int floor = area.Top + ShallowSpiritChamberSystem.FloorRow + floorOffset;
                for (int x = area.Right + distance; x < area.Right + 20; x++)
                for (int y = floor - 7; y < floor; y++)
                {
                    Tile tile = Main.tile[x, y];
                    tile.HasTile = false;
                }
            }
            Reset();
            OpenNaturalCave();
            system.BuildPreferred(new List<Rectangle> { area }, new StructureMap());
            var routeData = new TagCompound();
            system.SaveWorldData(routeData);
            system.ClearWorld();
            system.LoadWorldData(routeData);
            check(system.Spans[area] == 6 && system.CanWalkFromCave(area, false) && !system.CanWalkFromCave(area, true),
                "native chamber retains the six-tile cave approach across metadata reload");
            Tile gap = Main.tile[area.Right + 6, area.Top + 12];
            Tile trailing = Main.tile[area.Right + 7, area.Top + 12];
            gap.HasTile = trailing.HasTile = false;
            check(ShallowSpiritChamberSystem.HasClearEntranceSweep(area, false) && !system.CanWalkFromCave(area, false),
                "native chamber detects missing footing beyond the door sweep");
            gap.HasTile = trailing.HasTile = true;
            Tile block = Main.tile[area.Right + 5, area.Top + 11];
            block.HasTile = true;
            check(!system.CanWalkFromCave(area, false), "native chamber detects a blocked outer connector");
            block.HasTile = false;
            foreach (int invalid in new[] { int.MinValue, -17, -2, 1, 17, int.MaxValue })
            {
                routeData.GetList<TagCompound>("shallowSpiritChambers")[0]["connectorSpan"] = invalid;
                system.LoadWorldData(routeData);
                check(system.Spans.Count == 0 && system.Chambers.Count == 1 && !block.HasTile,
                    "native chamber ignores invalid connector span without changing terrain");
            }
            system.ClearWorld();
            Reset();
            OpenNaturalCave();
            Tile outerLip = Main.tile[area.Right + 7, area.Top + 11];
            outerLip.HasTile = true;
            system.BuildPreferred(new List<Rectangle> { area }, new StructureMap());
            check(system.Spans[area] == 8 && system.CanWalkFromCave(area, false) && OreCount() == 12,
                "native shallow connector extends past a blocked second cave column to fit the entire player");
            system.ClearWorld();
            Reset();
            OpenNaturalCave();
            var connected = new StructureMap();
            check(ShallowSpiritChamberSystem.TryBuild(area, connected)
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: false) && OreCount() == 12
                && !connected.CanPlace(new Rectangle(area.Right + 5, area.Top + 8, 1, 1)),
                "native shallow chamber protects a dry entrance to a natural cave without altering its ore count");
            Reset();
            OpenNaturalCave();
            Tile externalOre = Main.tile[area.Right + 4, area.Top + 10];
            externalOre.TileType = (ushort)ore;
            check(ShallowSpiritChamberSystem.TryBuild(area, new StructureMap())
                && !ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: false)
                && externalOre.HasTile && externalOre.TileType == ore && OreCount() == 12,
                "native shallow chamber preserves external ore and leaves an obstructed cave route untouched");
            Reset();
            var search = new Rectangle(area.X, area.Y, area.Width, area.Height + 2);
            var siteMap = new StructureMap();
            check(ShallowSpiritChamberSystem.FindSite(search, siteMap) == area,
                "native shallow chamber retains its first safe site when every candidate is closed");
            OpenNaturalCave(floorOffset: 1);
            var betweenRows = new Rectangle(area.X, area.Y + 1, area.Width, area.Height);
            system.BuildPreferred(new List<Rectangle> { area, area, area, betweenRows }, new StructureMap());
            check(system.Chambers.SequenceEqual(new[] { betweenRows })
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(betweenRows, false) && OreCount(betweenRows) == 12,
                "native later connected vein takes priority and protects itself against deferred overlapping sites");
            Reset();
            system.BuildPreferred(new List<Rectangle> { area }, new StructureMap());
            check(system.Chambers.SequenceEqual(new[] { area }) && OreCount() == 12
                && !ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, false),
                "native sealed vein remains available when no connected site exists");
            system.Chambers.Clear();
            Reset();
            OpenNaturalCave(floorOffset: 1);
            check(ShallowSpiritChamberSystem.FindSite(search, siteMap) == betweenRows
                && siteMap.CanPlace(betweenRows, 2) && OreCount() == 12,
                "native shallow chamber finds an odd-row cave without reserving or mining it");
            check(ShallowSpiritChamberSystem.TryBuild(betweenRows, new StructureMap())
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(betweenRows, left: false)
                && OreCount(betweenRows) == 12, "native odd-row cave admits a player and retains its ore");
            Reset();
            OpenNaturalCave(floorOffset: 2);
            var expectedSite = new Rectangle(area.X, area.Y + 2, area.Width, area.Height);
            Rectangle site = ShallowSpiritChamberSystem.FindSite(search, siteMap);
            check(site == expectedSite && Main.tile[area.Right, area.Top + 11].HasTile
                && OreCount() == 12 && siteMap.CanPlace(site, 2),
                "native shallow chamber prefers a connected candidate without modifying the tiles or reservations");
            check(ShallowSpiritChamberSystem.TryBuild(site, siteMap)
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(site, left: false)
                && OreCount(site) == 12,
                "native preferred shallow chamber builds its dry entrance and preserves ore");
            Reset();
            OpenNaturalCave(distance: 0);
            int entranceFloor = area.Top + ShallowSpiritChamberSystem.FloorRow;
            Tile naturalFloor = Main.tile[area.Right + 2, entranceFloor];
            naturalFloor.TileType = TileID.Dirt;
            check(ShallowSpiritChamberSystem.TryBuild(area, new StructureMap())
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: false)
                && naturalFloor.HasTile && naturalFloor.TileType == TileID.Dirt && OreCount() == 12,
                "native shallow chamber keeps a natural dry entrance and its existing dirt floor");
            int chestX = area.Left + ShallowSpiritChamberSystem.SupplyChestOffset;
            Tile corner = Main.tile[chestX, entranceFloor - 2];
            corner.RedWire = true;
            try { check(ShallowSpiritChamberSystem.TryPlaceSupplyChest(area) < 0 && corner.RedWire,
                "native mining chest preserves wires"); } finally { corner.RedWire = false; }
            config.EnableWorldGeneration = false;
            check(ShallowSpiritChamberSystem.TryPlaceSupplyChest(area) < 0, "native disabled generation skips mining chest");
            config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(ShallowSpiritChamberSystem.TryPlaceSupplyChest(area) < 0, "native client cannot place mining chest");
            Main.netMode = NetmodeID.Server;
            Tile support = Main.tile[chestX, entranceFloor];
            support.TileType = (ushort)ore;
            try { check(ShallowSpiritChamberSystem.TryPlaceSupplyChest(area) < 0 && support.TileType == ore,
                "native mining chest never covers exposed ore"); } finally { support.TileType = (ushort)moss; }
            int index = ShallowSpiritChamberSystem.TryPlaceSupplyChest(area);
            check(index >= 0 && Chest.FindChest(chestX, entranceFloor - 2) == index
                && OreCount() == 12 && ShallowSpiritChamberSystem.OreSeamIntact(area)
                && ShallowSpiritChamberSystem.HasClearEntranceSweep(area, false),
                "native mining chest keeps the ore seam and passage intact");
            AuditSupplyGuide(check, chestX, entranceFloor - 2, "Chamber");
            Tile mined = Main.tile[area.X + ShallowSpiritChamberSystem.OreOffsets[0], entranceFloor];
            mined.HasTile = false;
            try {
                check(NearbySupplyGuide.Find(new Point(chestX, entranceFloor - 2)).Length > 0,
                    "native ledger keeps the mining chest visible after harvesting ore");
            } finally { mined.HasTile = true; }
            Item[] supplies = Main.chest[index].item;
            check(supplies[0].type == ItemID.Torch && supplies[0].stack == 12
                && supplies[1].type == ItemID.Rope && supplies[1].stack == 25
                && supplies[2].type == ItemID.MiningPotion && supplies[2].stack == 1 && supplies.Skip(3).All(item => item.IsAir),
                "native mining chest supplies light, rope and excavation speed without extra ore");
            foreach (Item item in supplies) item.TurnToAir();
            check(ShallowSpiritChamberSystem.TryPlaceSupplyChest(area) < 0 && supplies.All(item => item.IsAir),
                "native mining chest cannot be restocked");
            tag["shallowSpiritChambers"] = new List<TagCompound> {
                new() { ["x"] = area.X, ["y"] = area.Y }, new() { ["x"] = area.X + 1, ["y"] = area.Y },
                new() { ["x"] = -1, ["y"] = area.Y }, new() { ["x"] = area.X, ["y"] = area.Y }
            };
            system.LoadWorldData(tag);
            check(Chest.FindChest(chestX, entranceFloor - 2) == index && Main.chest[index].item.All(item => item.IsAir),
                "native shallow chamber reload preserves the looted chest");
            check(system.Chambers.Count == 1 && system.Chambers[0] == area,"native shallow chamber load rejects overlapping duplicate and invalid records");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type;
                tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half; }
            foreach (Item item in Main.item.Where(item => item?.active == true && !previousItems.Contains(item))) item.active = false;
            system.LoadWorldData(original); Main.player[0] = previousPlayer; Main.myPlayer = local; Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
    }
}
