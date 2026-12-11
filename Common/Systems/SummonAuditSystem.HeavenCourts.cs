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
    private static void AuditHeavenCourts(Action<bool,string> check)
    {
        var area = new Rectangle(Main.maxTilesX / 2 + 80,30,49,23);
        var previousChests = (Chest[])Main.chest.Clone();
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        bool dry = true;
        for (int x = area.Left - 4; x < area.Right + 30; x++) for (int y = area.Top - 4; y < area.Bottom + 4; y++) {
            Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0 && tile.WallType == WallID.None && !tile.HasActuator
                && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire;
            saved.Add((x, y, AuditTileSnapshot.Capture(tile)));
        }
        check(dry,"native heaven court fixture dry unwired sky context");
        var system = ModContent.GetInstance<FallenHeavenCourtSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; system.ClearWorld();
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = true; tile.TileType = TileID.Stone; tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; }
            config.EnableWorldGeneration = false;
            check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native disabled generation skips heaven courts"); config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native client cannot build heaven courts"); Main.netMode = NetmodeID.Server;
            var reserved = new StructureMap(); reserved.AddProtectedStructure(area,2);
            check(!FallenHeavenCourtSystem.TryBuild(area,reserved),"native heaven court preserves protected terrain");
            Tile obstacle = Main.tile[area.X + 5,area.Y + 5]; obstacle.TileType = TileID.Containers;
            try { check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native heaven court preserves existing objects"); }
            finally { obstacle.TileType = TileID.Stone; }
            obstacle.LiquidAmount = 1;
            try { check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native heaven court refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.BlueWire = true;
            try { check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native heaven court refuses wiring"); } finally { obstacle.BlueWire = false; }
            obstacle.HasActuator = true;
            try { check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native heaven court refuses actuators"); } finally { obstacle.HasActuator = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !FallenHeavenCourtSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native HeavenCourts rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!FallenHeavenCourtSystem.TryBuild(area,new StructureMap()),"native heaven court preserves housing walls"); } finally { obstacle.WallType = WallID.None; }
            check(!FallenHeavenCourtSystem.TryBuild(new Rectangle(-1,30,49,23),new StructureMap()),"native heaven court rejects invalid bounds");
            check(!FallenHeavenCourtSystem.TryBuild(new Rectangle(area.X,30,48,23),new StructureMap()),"native heaven court rejects incorrect dimensions");
            int floor = area.Bottom - FallenHeavenCourtSystem.FloorDepth;
            var expected = new Rectangle(area.Right, floor - 4, 8, 5);
            for (int x = expected.Right; x < expected.Right + 16; x++)
            for (int y = floor - 6; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.HasTile = false;
            }
            Tile wired = Main.tile[area.Right + 4, floor - 2];
            wired.RedWire = true;
            check(FallenHeavenCourtSystem.TryBuild(area, new StructureMap(), out var blocked)
                && blocked == Rectangle.Empty && wired.RedWire && wired.HasTile,
                "native heaven court keeps a wired cave approach sealed");
            wired.RedWire = false;
            var fallback = new Rectangle(area.X, area.Y - 6, area.Width, area.Height);
            var search = new Rectangle(area.X, area.Y - 6, area.Width, area.Height + 6);
            check(FallenHeavenCourtSystem.PreferConnectedSite(fallback, search, new StructureMap()) == area && wired.HasTile,
                "native heaven court prefers the connected candidate without carving during the search");
            var distantFallback = new Rectangle(area.X, area.Y + 30, area.Width, area.Height);
            var widerSearch = new Rectangle(area.X, area.Y, area.Width, area.Height + 30);
            check(FallenHeavenCourtSystem.PreferConnectedSite(distantFallback, widerSearch, new StructureMap()) == area && wired.HasTile,
                "native heaven court can find a connected candidate outside the nearby search window without carving");
            var map = new StructureMap();
            check(FallenHeavenCourtSystem.TryBuild(area, map, out var connector) && connector == expected
                && !map.CanPlace(connector, 0)
                && WorldGenerationAccess.CanWalkFromEdge(connector.Right, false, area.Right - 3, floor),
                "native heaven court builds and protects a walkable natural cave approach");
            int jade = ModContent.TileType<FallenHeavenJadeTile>(), count = 0; bool shape = true;
            for (int dx = 0; dx < 49; dx++) for (int dy = 0; dy < 23; dy++) {
                Tile tile = Main.tile[area.X + dx,area.Y + dy];
                bool shell = dy >= 20 || (dy < 2 && (dx < 12 || dx >= 37)) || ((dx < 2 || dx >= 47) && dy < 15);
                shape &= tile.HasTile == shell && (!shell || (tile.TileType == jade && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
                if (tile.HasTile && tile.TileType == jade) count++;
            }
            check(shape && count == 247,"native heaven court has 247 jade tiles broken roof five-high side entrances and flat floor");
            check(!map.CanPlace(area,2),"native heaven court reserves protected footprint");
            int tablet = ModContent.TileType<BrokenHeavenTabletTile>(), pillar = ModContent.TileType<ArchiveLightPillarTile>();
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + 24) * 16,(floor - 3) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.FallenHeavenPalaceBiome>().IsBiomeActive(visitor),"native heaven court alone activates actual server palace biome scan");
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(tablet,jade,4,area.X + 10,floor,map),"native court object requires registered court ownership");
            system.Courts.Add(area);
            system.Connectors.Add(area, connector);
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(tablet,jade,4,area.X + 35,floor,map)
                && !GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(pillar,jade,6,area.X + 10,floor,map),"native court object exception rejects swapped reserved positions");
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(tablet,jade,4,area.X + 10,floor,map)
                && FallenHeavenCourtSystem.ObjectIntact(area,false),"native court places actual two-by-four heaven tablet with complete frames");
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(pillar,jade,6,area.X + 35,floor,map)
                && FallenHeavenCourtSystem.ObjectIntact(area,true),"native court places actual two-by-six archive pillar with complete frames");
            Tile frame = Main.tile[area.X + 35,floor - 6]; short before = frame.TileFrameY; frame.TileFrameY = 16;
            try { check(!FallenHeavenCourtSystem.ObjectIntact(area,true),"native court object audit rejects incorrect pillar frames without relying on counts"); }
            finally { frame.TileFrameY = before; }
            int chestX = area.Left + FallenHeavenCourtSystem.SupplyChestOffset, chestY = floor - 2;
            Tile chestCell = Main.tile[chestX, chestY];
            chestCell.LiquidAmount = 1;
            check(FallenHeavenCourtSystem.TryPlaceSupplyChest(area) < 0 && chestCell.LiquidAmount == 1,
                "native court chest preserves liquid cells");
            chestCell.LiquidAmount = 0;
            Tile support = Main.tile[chestX, floor];
            support.IsHalfBlock = true;
            check(FallenHeavenCourtSystem.TryPlaceSupplyChest(area) < 0 && support.IsHalfBlock,
                "native court chest requires a full jade foundation");
            support.IsHalfBlock = false;
            int chestIndex = FallenHeavenCourtSystem.TryPlaceSupplyChest(area);
            check(chestIndex >= 0 && Chest.FindChest(chestX, chestY) == chestIndex
                && FallenHeavenCourtSystem.ObjectIntact(area, false) && FallenHeavenCourtSystem.ObjectIntact(area, true),
                "native court chest fits between intact structures");
            AuditSupplyGuide(check, chestX, chestY, "Court");
            Item[] supplies = Main.chest[chestIndex].item;
            check(supplies[0].type == ItemID.HunterPotion && supplies[0].stack == 2
                && supplies[1].type == ItemID.Torch && supplies[1].stack == 20
                && supplies[2].type == ItemID.RecallPotion && supplies[2].stack == 2,
                "native court chest supplies scouting items for the cavern");
            foreach (Item item in supplies)
                item.TurnToAir();
            check(FallenHeavenCourtSystem.TryPlaceSupplyChest(area) < 0 && supplies[0].IsAir,
                "native court chest cannot be refilled after looting");
            var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Courts.Count == 1 && system.Courts[0] == area,"native court bounds survive world data roundtrip");
            check(system.Connectors.TryGetValue(area, out var loadedConnector) && loadedConnector == connector,
                "native court cave approach survives world data roundtrip");
            check(Chest.FindChest(chestX, chestY) == chestIndex && supplies[0].IsAir,
                "native court metadata reload keeps the looted chest empty");
            frame.HasTile = false; Tile removedFloor = Main.tile[area.X,floor]; removedFloor.HasTile = false; system.LoadWorldData(tag);
            check(!frame.HasTile && !removedFloor.HasTile,"native court loading does not restore removed objects or floor");
            tag["fallenHeavenCourts"] = new List<TagCompound> {
                new() { ["x"] = area.X, ["y"] = area.Y }, new() { ["x"] = area.X + 1, ["y"] = area.Y },
                new() { ["x"] = -1, ["y"] = area.Y }, new() { ["x"] = area.X, ["y"] = area.Y }
            };
            system.LoadWorldData(tag);
            check(system.Courts.Count == 1 && system.Courts[0] == area && system.Connectors.Count == 0,
                "native legacy court data loads without a cave approach and rejects overlapping or invalid records");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
        check(saved.TrueForAll(cell => cell.Tile.Matches(Main.tile[cell.X, cell.Y])),
            "native court fixture restores terrain around the chest");
    }
}
