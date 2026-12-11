using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem {
    private static void AuditFurnaceWorkshops(Action<bool,string> check) {
        var area = new Rectangle(Main.maxTilesX / 400 * 200 - FurnaceWorkshopSystem.SupplyChestOffset - 1,
            148 + 6 - FurnaceWorkshopSystem.Height,FurnaceWorkshopSystem.Width,FurnaceWorkshopSystem.Height);
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int x = area.Left - 3; x < area.Right + 3; x++) for (int y = area.Top - 3; y < area.Bottom + 3; y++) {
            saved.Add((x, y, AuditTileSnapshot.Capture(Main.tile[x, y])));
        }
        var previousChests = (Chest[])Main.chest.Clone();
        var rooms = ModContent.GetInstance<FurnaceWorkshopSystem>(); var original = new TagCompound(); rooms.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        try {
            foreach (var cell in saved) Main.tile[cell.X, cell.Y].ClearEverything();
            config.EnableWorldGeneration = false; check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()),"native disabled generation never builds workshops"); config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient; check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()),"native client cannot build workshop"); Main.netMode = NetmodeID.Server;
            var blocked = new StructureMap(); blocked.AddProtectedStructure(area,2); check(!FurnaceWorkshopSystem.TryBuild(area,blocked),"native workshop preserves reserved structures");
            Tile obstacle = Main.tile[area.X + 5,area.Y + 5]; obstacle.HasTile = true; obstacle.TileType = TileID.Containers;
            check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native workshop preserves artificial objects"); obstacle.HasTile = false;
            obstacle.LiquidAmount = 1; try { check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()),"native workshop refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.RedWire = true; try { check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()),"native workshop refuses wire"); } finally { obstacle.RedWire = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !FurnaceWorkshopSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native Workshops rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood; try { check(!FurnaceWorkshopSystem.TryBuild(area,new StructureMap()),"native workshop preserves housing walls"); } finally { obstacle.WallType = 0; }
            check(!FurnaceWorkshopSystem.TryBuild(new Rectangle(-1,100,35,17),new StructureMap()),"native workshop rejects malformed bounds");
            var map = new StructureMap(); check(FurnaceWorkshopSystem.TryBuild(area,map),"native workshop builds dry natural room"); int slag = 0, furnace = 0, anvil = 0; bool clear = true;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile t = Main.tile[area.X + x,area.Y + y]; bool shell = FurnaceWorkshopSystem.IsSlag(x,y);
                if (shell) { check(t.HasTile && t.TileType == ModContent.TileType<FurnaceSlagTile>() && t.Slope == SlopeType.Solid && !t.IsHalfBlock,"native workshop shell is complete flat slag"); slag++; }
                else if(t.HasTile) { if(t.TileType == TileID.Furnaces) furnace++; else if(t.TileType == TileID.Anvils) anvil++; else clear = false; }
            }
            check(clear && slag == 238 && furnace == 6 && anvil == 2,"native workshop keeps two entrances and complete furnace/anvil footprints");
            check(FurnaceWorkshopSystem.StationsIntact(area),"native furnace and anvil exact vanilla multi-tile frames intact");
            check(FurnaceWorkshopSystem.HasOpenEntranceApproach(area, left: true)
                && FurnaceWorkshopSystem.HasOpenEntranceApproach(area, left: false), "native dry workshop has two clear immediate approaches");
            check(FurnaceWorkshopSystem.HasClearEntranceSweep(area, left: true)
                && FurnaceWorkshopSystem.HasClearEntranceSweep(area, left: false),
                "native workshop permits walking past intact vanilla furnace and anvil from both sides");
            foreach (bool left in new[] { true, false })
            {
                Tile sweepObstacle = Main.tile[left ? area.Left + 4 : area.Right - 5, area.Bottom - 6];
                AuditTileSnapshot sweepSnapshot = AuditTileSnapshot.Capture(sweepObstacle);
                try
                {
                    sweepObstacle.TileType = TileID.Stone;
                    sweepObstacle.HasTile = true;
                    check(FurnaceWorkshopSystem.HasOpenEntranceApproach(area, left)
                        && !FurnaceWorkshopSystem.HasClearEntranceSweep(area, left)
                        && FurnaceWorkshopSystem.HasClearEntranceSweep(area, !left),
                        "native workshop sweep detects a solid obstruction beyond the entrance mouth");
                }
                finally { sweepSnapshot.Restore(sweepObstacle); }
            }
            Tile approach = Main.tile[area.Left - 2, area.Bottom - 5];
            approach.LiquidAmount = 1;
            try
            {
                check(!FurnaceWorkshopSystem.HasOpenEntranceApproach(area, left: true)
                    && FurnaceWorkshopSystem.HasOpenEntranceApproach(area, left: false),
                    "native liquid outside the room blocks only the affected approach");
            }
            finally { approach.LiquidAmount = 0; }
            Tile badFrame = Main.tile[area.X + 8,area.Bottom - 6]; short frame = badFrame.TileFrameX; badFrame.TileFrameX += 18;
            try { check(!FurnaceWorkshopSystem.StationsIntact(area),"native station audit rejects corrupt frame despite unchanged cell counts"); } finally { badFrame.TileFrameX = frame; }
            int chestX = area.Left + FurnaceWorkshopSystem.SupplyChestOffset;
            Tile corner = Main.tile[chestX, area.Bottom - 6];
            corner.RedWire = true;
            try { check(FurnaceWorkshopSystem.TryPlaceSupplyChest(area) < 0 && corner.RedWire,
                "native workshop supplies preserve wiring"); } finally { corner.RedWire = false; }
            config.EnableWorldGeneration = false;
            check(FurnaceWorkshopSystem.TryPlaceSupplyChest(area) < 0, "native disabled generation skips workshop supplies");
            config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(FurnaceWorkshopSystem.TryPlaceSupplyChest(area) < 0, "native client cannot stock a workshop");
            Main.netMode = NetmodeID.Server;
            badFrame.TileFrameX += 18;
            try { check(FurnaceWorkshopSystem.TryPlaceSupplyChest(area) < 0,
                "native workshop requires intact stations before stocking"); } finally { badFrame.TileFrameX = frame; }
            int index = FurnaceWorkshopSystem.TryPlaceSupplyChest(area);
            check(index >= 0 && Chest.FindChest(chestX, area.Bottom - 6) == index
                && FurnaceWorkshopSystem.StationsIntact(area)
                && FurnaceWorkshopSystem.HasClearEntranceSweep(area, true)
                && FurnaceWorkshopSystem.HasClearEntranceSweep(area, false),
                "native central workshop chest leaves both stations and approaches usable");
            AuditSupplyGuide(check, chestX, area.Bottom - 6, "Workshop");
            Item[] items = Main.chest[index].item;
            check(items[0].type == ItemID.IronOre && items[0].stack == 9
                && items[1].type == ItemID.Wood && items[1].stack == 10
                && items[2].type == ItemID.RecallPotion && items[2].stack == 1 && items.Skip(3).All(item => item.IsAir),
                "native workshop stocks only common materials and a return potion");
            foreach (Item item in items) item.TurnToAir();
            check(FurnaceWorkshopSystem.TryPlaceSupplyChest(area) < 0 && items.All(item => item.IsAir),
                "native workshop never refills an existing chest");
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + area.Width / 2) * 16,(area.Y + area.Height / 2) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.SunkenFurnaceVeinBiome>().IsBiomeActive(visitor),"native workshop alone activates real furnace biome threshold");
            check(!map.CanPlace(area,2),"native workshop reserves built footprint");
            rooms.Workshops.Clear(); rooms.Workshops.Add(area); var tag = new TagCompound(); rooms.SaveWorldData(tag); rooms.ClearWorld(); rooms.LoadWorldData(tag);
            check(rooms.Workshops.Count == 1 && rooms.Workshops[0] == area,"native workshop bounds persist through actual TagCompound");
            check(Chest.FindChest(chestX, area.Bottom - 6) == index && Main.chest[index].item.All(item => item.IsAir),
                "native workshop metadata reload preserves looted supplies");
            var invalid = new TagCompound { ["furnaceWorkshops"] = new List<TagCompound> {
                new() { ["x"] = area.X,["y"] = area.Y }, new() { ["x"] = area.X,["y"] = area.Y }, new() { ["x"] = area.X + 1,["y"] = area.Y },
                new() { ["x"] = -1,["y"] = area.Y }, new() { ["x"] = Main.maxTilesX - 10,["y"] = area.Y },
                new() { ["x"] = area.X + 100,["y"] = area.Y }, new() { ["x"] = area.X + 200,["y"] = area.Y }, new() { ["x"] = area.X + 300,["y"] = area.Y } } };
            rooms.LoadWorldData(invalid); check(rooms.Workshops.Count == 3 && rooms.Workshops[0] == area && rooms.Workshops[1].X == area.X + 100 && rooms.Workshops[2].X == area.X + 200,"native workshop load rejects overlap duplicates bad bounds and excess records");
            Tile removed = Main.tile[area.X + 8,area.Bottom - 6]; removed.HasTile = false; rooms.LoadWorldData(tag); check(!removed.HasTile,"native workshop load never repairs removed station tiles");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            rooms.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
        check(saved.TrueForAll(cell => cell.Tile.Matches(Main.tile[cell.X, cell.Y])),
            "native workshop fixture restores the original tiles, walls, liquid and wiring");
    }
}
