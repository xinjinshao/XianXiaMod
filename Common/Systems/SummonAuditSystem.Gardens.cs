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
public partial class SummonAuditSystem
{
    private static int AuditSavedGreenwoodHarvest(Action<bool, string> check)
    {
        int soil = ModContent.TileType<GreenwoodSoilTile>();
        int cropType = ModContent.TileType<CultivatedSpiritHerbTile>();
        int tested = 0;
        foreach (Rectangle area in ModContent.GetInstance<GreenwoodGardenSystem>().Gardens)
        {
            int y = area.Bottom - GreenwoodGardenSystem.SoilDepth - 1;
            int chestIndex = Chest.FindChest(area.Left + GreenwoodGardenSystem.SupplyChestOffset, y - 1);
            if (chestIndex >= 0 && GreenwoodGardenSystem.ShelterIntact(area) && HasBrewingKit(Main.chest[chestIndex]))
                AuditGardenBrewing(check, area, chestIndex, pristine: false);
            // Players may have harvested a garden already, so only audit actual mature plants in the save.
            foreach (int offset in GreenwoodGardenSystem.CropOffsets)
            {
                int x = area.Left + offset;
                Tile crop = Main.tile[x, y];
                Tile bed = Main.tile[x, y + 1];
                if (!crop.HasTile || crop.TileType != cropType || SpiritHerbRules.Stage(crop.TileFrameX) != SpiritHerbRules.MatureStage
                    || !bed.HasTile || bed.TileType != soil)
                    continue;

                var saved = new List<(int X, int Y, AuditTileSnapshot Snapshot)>();
                for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    saved.Add((x + dx, y + dy, AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy])));
                try
                {
                    AuditHerbReplantCycle(check, x, y, soil);
                    AuditHerbReplantCycle(check, x, y, soil);
                }
                finally
                {
                    foreach (var cell in saved)
                        cell.Snapshot.Restore(Main.tile[cell.X, cell.Y]);
                }
                check(saved.All(cell => cell.Snapshot.Matches(Main.tile[cell.X, cell.Y])),
                    $"native saved Greenwood crop at {x},{y} supports two successive harvest and replant cycles, with terrain restored");
                tested++;
            }
        }
        return tested;
    }

    private static void AuditGreenwoodGardens(Action<bool,string> check)
    {
        var source = new Rectangle(800, 400, 68, 32);
        var shallow = GreenwoodGardenSystem.ShallowFallbackBounds(source);
        check(shallow.Left == 600 && shallow.Right == source.Right + 200
            && shallow.Top == 260 && shallow.Bottom - GreenwoodGardenSystem.Height < source.Top - 20,
            "native garden fallback searches shallower distinct origins with the same horizontal reach");
        check(GreenwoodGardenSystem.ShallowFallbackBounds(new Rectangle(800, 80, 68, 32)) == Rectangle.Empty
            && GreenwoodGardenSystem.ShallowFallbackBounds(new Rectangle(800, 110, 68, 32)).Top == 60,
            "native garden fallback is bounded by the sky border");
        var wider = GreenwoodGardenSystem.ShallowFallbackBounds(source, wider: true);
        check(wider.Contains(shallow) && wider.Left == source.Left - 440 && wider.Top == 180
            && wider.Bottom == shallow.Bottom
            && GreenwoodGardenSystem.ShallowFallbackBounds(new Rectangle(800, 110, 68, 32), wider: true).Top == 60,
            "native wider garden fallback searches new shallow origins without moving below the original band");
        var area = new Rectangle(Main.maxTilesX / 2 + 280,30,GreenwoodGardenSystem.Width,GreenwoodGardenSystem.Height);
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,SlopeType Slope,bool Half)>(); bool dry = true;
        for (int x = area.Left - 4; x < area.Right + 4; x++) for (int y = area.Top - 4; y < area.Bottom + 4; y++) {
            Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0 && tile.WallType == 0 && !tile.HasActuator && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire;
            saved.Add((x,y,tile.HasTile,tile.TileType,tile.TileFrameX,tile.TileFrameY,tile.Slope,tile.IsHalfBlock));
        }
        check(dry,"native garden fixture dry unoccupied sky");
        var previousChests = (Chest[])Main.chest.Clone();
        var system = ModContent.GetInstance<GreenwoodGardenSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration; int mode = Main.netMode; var random = Main.rand;
        void Reset(bool solid = true) { foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = solid; tile.TileType = TileID.Stone; tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; } }
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; Main.rand = new Terraria.Utilities.UnifiedRandom(20261020);
            Reset(false); check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native garden does not float in unsupported empty sky");
            Reset(); var protectedMap = new StructureMap(); protectedMap.AddProtectedStructure(area,2);
            check(!GreenwoodGardenSystem.TryBuild(area,protectedMap) && Main.tile[area.X,area.Y].TileType == TileID.Stone,"native garden preserves protected terrain");
            config.EnableWorldGeneration = false; check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native disabled generation skips garden");
            config.EnableWorldGeneration = true; Main.netMode = NetmodeID.MultiplayerClient;
            check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native client does not generate garden"); Main.netMode = NetmodeID.Server;
            Tile obstacle = Main.tile[area.X + 4,area.Y + 4]; obstacle.TileType = TileID.Containers;
            try { check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()) && obstacle.TileType == TileID.Containers,"native garden preserves existing chest tile"); } finally { obstacle.TileType = TileID.Stone; }
            obstacle.LiquidAmount = 1;
            try { check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native garden refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            Tile nearbyWater = Main.tile[area.Left - 3,area.Top]; nearbyWater.LiquidAmount = 1;
            try { check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native garden refuses nearby water outside immediate framing buffer"); } finally { nearbyWater.LiquidAmount = 0; }
            obstacle.RedWire = true;
            try { check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native garden refuses wiring"); } finally { obstacle.RedWire = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !GreenwoodGardenSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native Gardens rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!GreenwoodGardenSystem.TryBuild(area,new StructureMap()),"native garden refuses housing walls"); } finally { obstacle.WallType = 0; }
            check(!GreenwoodGardenSystem.TryBuild(new Rectangle(-1,30,31,13),new StructureMap()),"native garden rejects invalid bounds");
            check(!GreenwoodGardenSystem.TryBuild(new Rectangle(20,30,31,13),new StructureMap()),"native garden keeps dry cultivation clearings out of the coastal margin");
            var map = new StructureMap(); check(GreenwoodGardenSystem.TryBuild(area,map),"native garden builds approved terrain");
            int soil = ModContent.TileType<GreenwoodSoilTile>(), crop = ModContent.TileType<CultivatedSpiritHerbTile>(), soilCount = 0, plantCount = 0;
            int floor = area.Bottom - GreenwoodGardenSystem.SoilDepth; bool geometry = true;
            for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) {
                Tile tile = Main.tile[x,y];
                if (y >= floor) geometry &= tile.HasTile && tile.TileType == soil && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock;
                else {
                    int dx = x - area.X, dy = y - area.Y;
                    bool roof = dy == 1 && (dx == 13 || dx == 14 || dx == 15 || dx == 17) && tile.TileType == TileID.WoodBlock;
                    bool post = (dx == 13 || dx == 17) && dy >= 2 && dy <= 8 && tile.TileType == TileID.WoodenBeam;
                    bool bench = (dx == 14 || dx == 15) && dy == 8 && tile.TileType == TileID.WorkBenches;
                    bool bottle = dx == 14 && dy == 7 && tile.TileType == TileID.Bottles;
                    geometry &= !tile.HasTile || tile.TileType == crop || roof || post || bench || bottle;
                }
                if (tile.HasTile && tile.TileType == soil) soilCount++;
                if (tile.HasTile && tile.TileType == crop) plantCount++;
            }
            check(geometry && soilCount == 124 && plantCount == 6,"native garden flat four-row bed clear walking space and six actual crops");
            check(GreenwoodGardenSystem.ShelterIntact(area),"native garden has a broken wood roof non-solid posts and complete vanilla bench/bottle frames");
            check(!Main.tileSolid[TileID.WoodenBeam] && !Main.tile[area.X, floor - 2].HasTile && !Main.tile[area.Right - 1, floor - 2].HasTile,
                "native garden shelter posts do not block either walking approach");
            check(!GreenwoodGardenSystem.HasOpenEntranceApproach(area, left: true)
                && !GreenwoodGardenSystem.HasOpenEntranceApproach(area, left: false),
                "native garden detects natural rock outside both clear interior entrances");
            check(!GreenwoodGardenSystem.HasDryExteriorApproach(area, left: true)
                && !GreenwoodGardenSystem.HasDryExteriorApproach(area, left: false),
                "native garden worldgen preference rejects both rocky exterior approaches");
            for (int x = area.Left - 2; x < area.Left; x++)
            for (int y = floor - 4; y < floor; y++)
            {
                Tile cell = Main.tile[x, y];
                cell.HasTile = false;
            }
            check(GreenwoodGardenSystem.HasClearEntranceSweep(area, left: true)
                && !GreenwoodGardenSystem.HasClearEntranceSweep(area, left: false),
                "native garden runs a player-sized sweep only through the cleared approach");
            check(GreenwoodGardenSystem.HasLevelApproach(area, true)
                && GreenwoodGardenSystem.CanWalkToShelter(area, true)
                && !GreenwoodGardenSystem.CanWalkToShelter(area, false),
                "native garden reaches the bottle station through crops and beams from the supported side");
            Tile near = Main.tile[area.Left - 1, floor], far = Main.tile[area.Left - 2, floor];
            near.HasTile = far.HasTile = false;
            try {
                check(GreenwoodGardenSystem.HasClearEntranceSweep(area, true)
                    && !GreenwoodGardenSystem.HasLevelApproach(area, true)
                    && !GreenwoodGardenSystem.CanWalkToShelter(area, true),
                    "native garden distinguishes a dry cliff from continuous footing");
                check(!GreenwoodGardenSystem.TryExtendBed(area, true, map) && !near.HasTile,
                    "native garden does not fill a reserved approach");
                var free = new StructureMap();
                near.RedWire = true;
                try { check(!GreenwoodGardenSystem.TryExtendBed(area, true, free) && !near.HasTile,
                    "native garden leaves a wired approach empty"); } finally { near.RedWire = false; }
                check(GreenwoodGardenSystem.TryExtendBed(area, true, free) && near.TileType == soil && !far.HasTile
                    && GreenwoodGardenSystem.CanWalkToShelter(area, true),
                    "native garden needs only one soil tile to support the walk to the bottle station");
                check(!GreenwoodGardenSystem.TryExtendBed(area, true, free),
                    "native garden never replaces an occupied lip");
                near.IsHalfBlock = true;
                check(!GreenwoodGardenSystem.HasLevelApproach(area, true),
                    "native garden rejects a half-block lip as level ground");
            } finally { near.HasTile = far.HasTile = true; near.IsHalfBlock = false; }
            Tile beyondWing = Main.tile[area.Left + 10, floor - 2];
            beyondWing.HasTile = true;
            beyondWing.TileType = TileID.Stone;
            try {
                check(GreenwoodGardenSystem.HasClearEntranceSweep(area, true)
                    && !GreenwoodGardenSystem.CanWalkToShelter(area, true),
                    "native garden detects rock between the planting wing and the workbench");
            } finally { beyondWing.HasTile = false; }
            Tile insideDoor = Main.tile[area.Left, floor - 1];
            insideDoor.HasTile = true;
            insideDoor.TileType = TileID.Stone;
            try
            {
                check(GreenwoodGardenSystem.HasDryExteriorApproach(area, left: true)
                    && !GreenwoodGardenSystem.HasOpenEntranceApproach(area, left: true),
                    "native garden worldgen preference accepts a dry exterior before the plan clears the interior");
            }
            finally { insideDoor.HasTile = false; }
            Tile approach = Main.tile[area.Left - 1, floor - 1];
            approach.LiquidAmount = 1;
            try { check(!GreenwoodGardenSystem.HasOpenEntranceApproach(area, left: true)
                && !GreenwoodGardenSystem.HasDryExteriorApproach(area, left: true), "native garden detects liquid on the open approach"); }
            finally { approach.LiquidAmount = 0; }
            Tile obstruction = Main.tile[area.Left + 5, floor - 2];
            obstruction.HasTile = true;
            obstruction.TileType = TileID.Stone;
            try
            {
                check(GreenwoodGardenSystem.HasOpenEntranceApproach(area, left: true)
                    && !GreenwoodGardenSystem.HasClearEntranceSweep(area, left: true),
                    "native garden distinguishes an open approach from a blocked interior sweep");
            }
            finally { obstruction.HasTile = false; }
            Tile bottleTile = Main.tile[area.X + 14,floor - 2]; short bottleFrame = bottleTile.TileFrameX;
            bottleTile.TileFrameX = 18;
            try { check(!GreenwoodGardenSystem.ShelterIntact(area),"native garden shelter audit rejects a wrong bottle frame"); }
            finally { bottleTile.TileFrameX = bottleFrame; }
            for (int i = 0; i < GreenwoodGardenSystem.CropOffsets.Length; i++) {
                int x = area.X + GreenwoodGardenSystem.CropOffsets[i]; Tile plant = Main.tile[x,floor - 1];
                check(plant.HasTile && plant.TileType == crop && plant.TileFrameX == (i % 3) * 18 && plant.TileFrameY == 0
                    && ModContent.GetInstance<CultivatedSpiritHerbTile>().GetMapOption(x,floor - 1) == i % 3,"native garden plant frames match seedling growing and mature map options");
            }
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + area.Width / 2) * 16,(floor - 3) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.GreenwoodHerbGardenBiome>().IsBiomeActive(visitor),"native garden activates actual server herb biome scan");
            var drops = ModContent.GetInstance<CultivatedSpiritHerbTile>().GetItemDrops(area.X + 11,floor - 1).ToArray();
            check(drops.Length == 2 && drops.Any(item => item.type == ModContent.ItemType<global::XianXia.Content.Items.Materials.GreenwoodRoot>() && item.stack == 1)
                && drops.Any(item => item.type == ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.SpiritHerbSeeds>() && item.stack >= 1 && item.stack <= 3),"native mature garden crop uses existing root and seed harvest hooks");
            check(!map.CanPlace(area,2),"native garden reserves protected structure area");
            system.Gardens.Clear(); system.Gardens.Add(area);
            int chestX = area.X + GreenwoodGardenSystem.SupplyChestOffset;
            Tile corner = Main.tile[chestX, floor - 2];
            corner.RedWire = true;
            try { check(GreenwoodGardenSystem.TryPlaceSupplyChest(area) < 0 && corner.RedWire,
                "native garden supplies preserve wired cells"); } finally { corner.RedWire = false; }
            config.EnableWorldGeneration = false;
            check(GreenwoodGardenSystem.TryPlaceSupplyChest(area) < 0, "native disabled garden skips supplies");
            config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(GreenwoodGardenSystem.TryPlaceSupplyChest(area) < 0, "native client cannot stock a garden");
            Main.netMode = NetmodeID.Server;
            system.FinishGeneration(new List<Rectangle> { source });
            int index = Chest.FindChest(chestX, floor - 2);
            check(index >= 0 && GreenwoodGardenSystem.CanWalkToShelter(area, true)
                && GreenwoodGardenSystem.ShelterIntact(area)
                && GreenwoodGardenSystem.CropOffsets.All(dx => Main.tile[area.X + dx, floor - 1].HasTile
                    && Main.tile[area.X + dx, floor - 1].TileType == crop),
                "native garden supply chest leaves all six herbs and the walk to the shelter intact");
            AuditSupplyGuide(check, chestX, floor - 2, "Garden");
            Item[] items = Main.chest[index].item;
            check(items[0].type == ItemID.BottledWater && items[1].type == ItemID.Daybloom
                && items[2].type == ItemID.Mushroom && items.Take(3).All(item => item.stack == 2)
                && items.Skip(3).All(item => item.IsAir), "native garden contains two sets of brewing ingredients");
            AuditGardenBrewing(check, area, index, pristine: true);
            check(HasBrewingKit(Main.chest[index]), "native garden brewing probe restores the original stock");
            foreach (Item item in items) item.TurnToAir();
            check(GreenwoodGardenSystem.TryPlaceSupplyChest(area) < 0 && items.All(item => item.IsAir),
                "native garden refuses to restock a looted chest");
            check(system.Gardens.SequenceEqual(new[] { area }), "native shallow fallback does not add a second garden after local placement");
            var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Gardens.Count == 1 && system.Gardens[0] == area,"native garden bounds persist");
            check(Chest.FindChest(chestX, floor - 2) == index && Main.chest[index].item.All(item => item.IsAir),
                "native garden metadata reload preserves an empty chest");
            Tile removed = Main.tile[area.X + 11,floor - 1]; removed.HasTile = false; system.LoadWorldData(tag);
            check(!removed.HasTile,"native garden loading does not replant harvested crops");
            Player originalVisitor = Main.player[0]; int originalLocal = Main.myPlayer;
            try {
                Main.player[0] = new Player { whoAmI = 0, active = true };
                Main.player[0].Center = new Vector2((area.X + 15) * 16,(floor - 2) * 16);
                Main.myPlayer = 0; Main.netMode = NetmodeID.SinglePlayer;
                Main.player[0].AdjTiles();
                check(Main.player[0].adjTile[TileID.WorkBenches] && Main.player[0].adjTile[TileID.Bottles],
                    "native player adjacency recognizes both garden workbench and bottle crafting stations");
                bottleTile.HasTile = false; Main.player[0].AdjTiles();
                check(Main.player[0].adjTile[TileID.WorkBenches] && !Main.player[0].adjTile[TileID.Bottles],
                    "native player adjacency loses bottle recipes when the garden bottle is removed");
            } finally { Main.player[0] = originalVisitor; Main.myPlayer = originalLocal; Main.netMode = NetmodeID.Server; }
            var adjacent = new Rectangle(area.Right, area.Y, area.Width, area.Height);
            var third = new Rectangle(adjacent.Right, area.Y, area.Width, area.Height);
            system.Gardens.Add(area);
            system.Gardens.Add(new Rectangle(area.X, area.Y + 1, area.Width, area.Height));
            system.Gardens.Add(adjacent);
            system.Gardens.Add(third);
            system.Gardens.Add(new Rectangle(third.Right, area.Y, area.Width, area.Height));
            var mixedTag = new TagCompound();
            system.SaveWorldData(mixedTag);
            system.LoadWorldData(mixedTag);
            check(system.Gardens.Count == 3 && system.Gardens[0] == area && system.Gardens[1] == adjacent && system.Gardens[2] == third,
                "native garden load skips duplicate and partially overlapping records before applying capacity");
            check(!removed.HasTile,"native garden load filtering does not replant harvested crops");
            check(!bottleTile.HasTile && !GreenwoodGardenSystem.ShelterIntact(area),"native garden load never rebuilds a removed alchemy bottle");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type; tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half; }
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled; Main.rand = random;
        }
    }
}
