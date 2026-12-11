using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static readonly (int Type, int Stack)[] MoonboneTravelKit =
        [(ItemID.RecallPotion, 2), (ItemID.Glowstick, 12), (ItemID.Rope, 30)];

    private static bool HasMoonboneTravelKit(Chest chest)
    {
        for (int slot = 0; slot < MoonboneTravelKit.Length; slot++)
            if ((chest.item[slot].type, chest.item[slot].stack) != MoonboneTravelKit[slot])
                return false;
        return true;
    }

    private static void AuditMoonboneSupplyTransfer(Action<bool, string> check, int index)
    {
        Chest original = Main.chest[index];
        WithSupplyChest(index, (actor, chest, click) =>
        {
            for (int slot = 0; slot < MoonboneTravelKit.Length; slot++)
            {
                var supply = MoonboneTravelKit[slot];
                click(chest.item, ItemSlot.Context.ChestItem, slot);
                check(chest.item[slot].IsAir && (Main.mouseItem.type, Main.mouseItem.stack) == supply,
                    $"native moonbone supply slot {slot} transfers the exact stack to the cursor");
                click(actor.inventory, ItemSlot.Context.InventoryItem, slot);
                check(Main.mouseItem.IsAir && (actor.inventory[slot].type, actor.inventory[slot].stack) == supply,
                    $"native moonbone supply slot {slot} enters the inventory intact");
                click(chest.item, ItemSlot.Context.ChestItem, slot);
                check(Main.mouseItem.IsAir && chest.item[slot].IsAir,
                    $"native moonbone supply slot {slot} cannot be collected twice");
            }
        });
        check(ReferenceEquals(Main.chest[index], original) && HasMoonboneTravelKit(original),
            "native moonbone supply transfer preserves the source chest");
    }

    private static void AuditMoonboneTerraces(Action<bool,string> check)
    {
        var area = new Rectangle(Main.maxTilesX / 2 + 80,30,47,23);
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,SlopeType Slope,bool Half)>();
        var previousChests = (Chest[])Main.chest.Clone();
        bool dry = true;
        for (int x = area.Left - 28; x < area.Right + 28; x++) for (int y = area.Top - 4; y < area.Bottom + 4; y++) {
            Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0 && tile.WallType == WallID.None && !tile.HasActuator
                && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire;
            saved.Add((x,y,tile.HasTile,tile.TileType,tile.TileFrameX,tile.TileFrameY,tile.Slope,tile.IsHalfBlock));
        }
        check(dry,"native moonbone terrace fixture dry unwired sky context");
        var system = ModContent.GetInstance<MoonboneTerraceSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; system.ClearWorld();
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = true; tile.TileType = TileID.Stone; tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; }
            config.EnableWorldGeneration = false;
            check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native disabled generation skips moonbone terraces"); config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native client cannot build moonbone terraces"); Main.netMode = NetmodeID.Server;
            var reserved = new StructureMap(); reserved.AddProtectedStructure(area,2);
            check(!MoonboneTerraceSystem.TryBuild(area,reserved),"native moonbone terrace preserves protected terrain");
            Tile obstacle = Main.tile[area.X + 5,area.Y + 5]; obstacle.TileType = TileID.Containers;
            try { check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native moonbone terrace preserves existing objects"); }
            finally { obstacle.TileType = TileID.Stone; }
            obstacle.LiquidAmount = 1;
            try { check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native moonbone terrace refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.BlueWire = true;
            try { check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native moonbone terrace refuses wiring"); } finally { obstacle.BlueWire = false; }
            obstacle.HasActuator = true;
            try { check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native moonbone terrace refuses actuators"); } finally { obstacle.HasActuator = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !MoonboneTerraceSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native MoonboneTerraces rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!MoonboneTerraceSystem.TryBuild(area,new StructureMap()),"native moonbone terrace preserves housing walls"); } finally { obstacle.WallType = WallID.None; }
            check(!MoonboneTerraceSystem.TryBuild(new Rectangle(-1,30,47,23),new StructureMap()),"native moonbone terrace rejects invalid bounds");
            check(!MoonboneTerraceSystem.TryBuild(new Rectangle(area.X,30,47,22),new StructureMap()),"native moonbone terrace rejects incorrect dimensions");
            Tile approachObstacle = Main.tile[area.Left - 2, area.Top + 17];
            approachObstacle.BlueWire = true;
            try { check(!MoonboneTerraceSystem.TryBuild(area, new StructureMap()) && approachObstacle.BlueWire,
                "native moonbone approach preserves wiring outside the terrace footprint"); }
            finally { approachObstacle.BlueWire = false; }
            Tile untouched = Main.tile[area.Left, area.Top];
            check(!MoonboneTerraceSystem.TryBuildConnected(area, new StructureMap(), out var sealedConnector)
                && sealedConnector == Rectangle.Empty && untouched.HasTile && untouched.TileType == TileID.Stone,
                "native connected terrace search leaves sealed natural terrain unmodified");
            int connectorFloor = area.Top + MoonboneTerraceSystem.FloorRow;
            var connector = new Rectangle(area.Right, connectorFloor - 4, 8, 5);
            for (int x = connector.Right; x < connector.Right + 12; x++)
            for (int y = connectorFloor - 8; y < connectorFloor; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.HasTile = false;
            }
            Tile trailingObstruction = Main.tile[connector.Right + 1, connectorFloor - 3];
            trailingObstruction.HasTile = true;
            check(MoonboneTerraceSystem.TryBuildConnected(area, new StructureMap(), out var alternateConnector)
                && alternateConnector == new Rectangle(connector.X, connector.Y, connector.Width + 2, connector.Height),
                "native moonbone terrace passes over an opening too narrow for the trailing player hitbox");
            foreach (var cell in saved)
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.HasTile = true;
                tile.TileType = TileID.Stone;
                tile.Slope = SlopeType.Solid;
                tile.IsHalfBlock = false;
            }
            for (int x = connector.Right; x < connector.Right + 12; x++)
            for (int y = connectorFloor - 8; y < connectorFloor; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.HasTile = false;
            }
            var map = new StructureMap(); check(MoonboneTerraceSystem.TryBuildConnected(area,map,out var generatedConnector) && generatedConnector == connector,"native moonbone terrace builds in approved natural terrain and records the selected passage");
            int bone = ModContent.TileType<MoonboneTile>(), count = 0; bool shape = true;
            for (int dx = 0; dx < 47; dx++) for (int dy = 0; dy < 23; dy++) {
                Tile tile = Main.tile[area.X + dx,area.Y + dy];
                bool expected = dy >= 19 || (dx >= 17 && dx <= 29 && dy >= 15) || (dx >= 13 && dx <= 33 && dy >= 17)
                    || (dy == 18 && (dx is 11 or 12 or 34 or 35)) || (dy == 16 && (dx is 15 or 16 or 30 or 31))
                    || (dy < 2 && (dx < 10 || dx >= 37)) || (dy >= 2 && dy <= 6 && (dx == 2 || dx == 3 || dx == 43 || dx == 44));
                shape &= tile.HasTile == expected && (!expected || (tile.TileType == bone && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
                if (tile.HasTile && tile.TileType == bone) count++;
            }
            check(shape && count == 324,"native moonbone terrace has 324 bone tiles with one-tile risers on both shoulders and broken ribs");
            foreach (var stand in new[] { (X:0,Y:19),(X:8,Y:19),(X:11,Y:18),(X:13,Y:17),(X:15,Y:16),(X:23,Y:15),(X:30,Y:16),(X:32,Y:17),(X:34,Y:18),(X:38,Y:19),(X:45,Y:19) }) {
                var feet = new Vector2((area.X + stand.X) * 16,(area.Y + stand.Y) * 16);
                check(!Collision.SolidCollision(feet - new Vector2(0,42),20,42,true) && Collision.SolidCollision(feet,20,16,true),
                    "native moonbone terrace fits a standing player with physical support on each level and approach");
            }
            foreach (int landingCenter in new[] { area.Left - 1, area.Right + 1 })
            {
                int floor = area.Top + MoonboneTerraceSystem.FloorRow;
                var feet = new Vector2(landingCenter * 16 - 10, floor * 16);
                check(!Collision.SolidCollision(feet - new Vector2(0, 42), 20, 42, true)
                    && Collision.SolidCollision(feet, 20, 16, true)
                    && Main.tile[landingCenter - 1, floor].TileType == bone && Main.tile[landingCenter, floor].TileType == bone,
                    "native moonbone terrace exterior landing provides standing clearance and level bone support");
            }
            check(WorldGenerationAccess.HasPathClearance(connector) && !map.CanPlace(connector, 0)
                && Main.tile[connector.Right, connectorFloor].TileType == TileID.Stone
                && Main.tile[area.Left - 3, connectorFloor - 2].HasTile,
                "native moonbone terrace connects to the supported dry cave and leaves its closed side intact");
            check(!map.CanPlace(area,2),"native moonbone terrace reserves protected footprint");
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + 23) * 16,(area.Y + 12) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.MoonboneAbyssBiome>().IsBiomeActive(visitor),"native moonbone terrace alone activates actual server lunar biome scan");
            int chestX = area.Left + MoonboneTerraceSystem.SupplyChestOffset;
            int chestY = connectorFloor - 2;
            Tile chestCell = Main.tile[chestX, chestY];
            chestCell.RedWire = true;
            try { check(MoonboneTerraceSystem.TryPlaceSupplyChest(area) < 0 && chestCell.RedWire,
                "native moonbone exploration chest refuses a wired cell"); }
            finally { chestCell.RedWire = false; }
            int chestIndex = MoonboneTerraceSystem.TryPlaceSupplyChest(area);
            check(chestIndex >= 0 && Chest.FindChest(chestX, chestY) == chestIndex,
                "native moonbone exploration chest uses actual engine placement");
            AuditSupplyGuide(check, chestX, chestY, "Terrace");
            Chest supplyChest = Main.chest[chestIndex];
            check(HasMoonboneTravelKit(supplyChest),
                "native moonbone chest contains bounded travel supplies");
            AuditMoonboneSupplyTransfer(check, chestIndex);
            for (int slot = 3; slot < supplyChest.item.Length; slot++)
                check(supplyChest.item[slot].IsAir, "native moonbone chest contains no progression-gated loot");
            foreach (Item stack in supplyChest.item)
                stack.TurnToAir();
            check(MoonboneTerraceSystem.TryPlaceSupplyChest(area) < 0 && supplyChest.item[0].IsAir,
                "native moonbone looted chest cannot be refilled by placement");
            system.Terraces.Add(area); system.Connectors.Add(area, generatedConnector); var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Terraces.Count == 1 && system.Terraces[0] == area,"native moonbone terrace bounds survive world data roundtrip");
            check(system.Connectors.TryGetValue(area, out var loadedConnector) && loadedConnector == connector,
                "native moonbone connection bounds survive world data roundtrip");
            Tile removed = Main.tile[area.X + 23,area.Y + 15]; removed.HasTile = false;
            Tile removedLanding = Main.tile[area.Left - 1, area.Top + MoonboneTerraceSystem.FloorRow];
            removedLanding.HasTile = false;
            system.LoadWorldData(tag);
            check(!removed.HasTile && !removedLanding.HasTile,"native moonbone terrace load never repairs player-removed platform or landing");
            tag["moonboneTerraces"] = new List<TagCompound> {
                new() { ["x"] = area.X, ["y"] = area.Y, ["connectorSpan"] = int.MinValue }, new() { ["x"] = area.X + 1, ["y"] = area.Y },
                new() { ["x"] = -1, ["y"] = area.Y }, new() { ["x"] = area.X, ["y"] = area.Y }
            };
            system.LoadWorldData(tag);
            check(system.Terraces.Count == 1 && system.Terraces[0] == area && system.Connectors.Count == 0,
                "native moonbone terrace load rejects overlapping records and invalid connector widths");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type;
                tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half; }
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
    }
}
