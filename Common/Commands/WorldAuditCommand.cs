using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Systems;
using XianXia.Content.Biomes;
using XianXia.Content.Tiles;

namespace XianXia.Common.Commands;

// Console-only, explicit read-only scan. No work is done during normal play.
public class WorldAuditCommand : ModCommand
{
    public override string Command => "xianxia-world-audit";
    public override CommandType Type => CommandType.Console;
    public override string Description => Language.GetTextValue("Mods.XianXia.WorldAudit.Description");
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        string report = BuildReport();
        Mod.Logger.Info("SavedWorldAudit: " + report);
        caller.Reply(report);
    }

    internal static (bool DrunkWorld, bool GoodWorld, bool NotTheBeesWorld, bool RemixWorld, bool DontStarveWorld,
        bool NoTrapsWorld, bool TenthAnniversaryWorld, bool ZenithWorld) CaptureSpecialWorldFlags() =>
        (Main.drunkWorld, Main.getGoodWorld, Main.notTheBeesWorld, Main.remixWorld, Main.dontStarveWorld,
            Main.noTrapsWorld, Main.tenthAnniversaryWorld, Main.zenithWorld);

    internal static string BuildReport()
    {
        var objects = new Dictionary<int, ObjectCount>();
        void Add<T,TGround>(int height) where T : ModTile where TGround : ModTile =>
            objects.Add(ModContent.TileType<T>(), new ObjectCount { Name = typeof(T).Name, Height = height, GroundType = ModContent.TileType<TGround>() });
        Add<SwordTabletTile,SectRuinBrickTile>(3);
        Add<SingingThunderStoneTile,ThunderCloudTile>(2);
        Add<RiftMembraneTile,StarAbyssCrystalTile>(2);
        Add<BrokenHeavenTabletTile,FallenHeavenJadeTile>(4);
        Add<ArchiveLightPillarTile,FallenHeavenJadeTile>(6);
        var mod = ModLoader.GetMod("XianXia");
        var tileTypes = mod.GetContent<ModTile>().Select(tile => tile.Type).ToHashSet();
        var wallTypes = mod.GetContent<ModWall>().Select(wall => wall.Type).ToHashSet();
        int modTiles = 0, modWalls = 0;
        for (int x = 0; x < Main.maxTilesX; x++)
            for (int y = 0; y < Main.maxTilesY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.WallType >= WallID.Count && wallTypes.Contains(tile.WallType)) modWalls++;
                if (tile.HasTile && tile.TileType >= TileID.Count && tileTypes.Contains(tile.TileType)) modTiles++;
                if (!tile.HasTile || !objects.TryGetValue(tile.TileType, out ObjectCount count)) continue;
                count.Cells++;
                if (tile.TileFrameX != 0 || tile.TileFrameY != 0) continue;
                count.Origins++;
                bool complete = x + 1 < Main.maxTilesX && y + count.Height <= Main.maxTilesY;
                if (complete)
                    for (int column = 0; column < 2; column++)
                        for (int row = 0; row < count.Height; row++)
                        {
                            Tile part = Main.tile[x + column, y + row];
                            if (!part.HasTile || part.TileType != tile.TileType
                                || part.TileFrameX != column * 16 || part.TileFrameY != row * 16) complete = false;
                        }
                if (complete) {
                    count.Complete++;
                    int groundY = y + count.Height;
                    if (groundY < Main.maxTilesY && GeneratedBiomeWorldGenSystem.SupportsObject(Main.tile[x,groundY],count.GroundType)
                        && GeneratedBiomeWorldGenSystem.SupportsObject(Main.tile[x + 1,groundY],count.GroundType))
                        count.Supported++;
                }
            }
        int supplyChests = 0, spiritStones = 0;
        var goldChestSupplies = new List<object>();
        int stone = ModContent.ItemType<global::XianXia.Content.Items.Materials.LowGradeSpiritStone>();
        foreach (Chest chest in Main.chest.Distinct()) {
            if (chest?.item == null) continue;
            bool found = false;
            foreach (Item item in chest.item)
                if (item != null && item.type == stone && !item.IsAir) { found = true; spiritStones += item.stack; }
            if (found) supplyChests++;
            if (found && SpiritChestSuppliesSystem.IsEligibleGoldChest(chest))
            {
                var slots = Enumerable.Range(0, chest.item.Length)
                    .Where(index => chest.item[index] is Item item && item.type == stone && !item.IsAir).ToArray();
                goldChestSupplies.Add(new { X = chest.x, Y = chest.y, Slots = slots,
                    Stacks = slots.Select(index => chest.item[index].stack).ToArray() });
            }
        }
        var hallReports = new List<object>();
        foreach (var area in ModContent.GetInstance<global::XianXia.Common.Systems.SectRuinHallSystem>().Halls) {
            int bricks = 0, blockedInterior = 0, tablets = 0; bool entrances = true, dry = true;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile tile = Main.tile[area.X + x,area.Y + y];
                dry &= tile.LiquidAmount == 0;
                if (tile.HasTile && tile.TileType == ModContent.TileType<SectRuinBrickTile>()) bricks++;
                bool shell = global::XianXia.Common.Systems.SectRuinHallSystem.IsBrick(x,y);
                if (!shell && tile.HasTile && Main.tileSolid[tile.TileType]) blockedInterior++;
                if (!shell && (x < 2 || x >= area.Width - 2)) entrances &= !tile.HasTile;
                if (tile.HasTile && tile.TileType == ModContent.TileType<SwordTabletTile>() && tile.TileFrameX == 0 && tile.TileFrameY == 0) tablets++;
            }
            var hallChests = new List<object>();
            foreach (Chest chest in Main.chest) {
                if (chest == null || chest.x != area.X + 19 || chest.y != area.Bottom - 5) continue;
                bool intact = true;
                for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) {
                    Tile tile = Main.tile[chest.x + dx,chest.y + dy];
                    intact &= tile.HasTile && tile.TileType == Terraria.ID.TileID.Containers && tile.TileFrameX == dx * 18 && tile.TileFrameY == dy * 18;
                }
                hallChests.Add(new { chest.x, chest.y, Intact = intact, Items = chest.item.Where(item => item != null && !item.IsAir)
                    .Select(item => new { Name = item.ModItem?.Name ?? Terraria.ID.ItemID.Search.GetName(item.type), Stack = item.stack }).ToArray() });
            }
            bool biomeActive = IsBiomeActiveAt<TenThousandSectsRuinsBiome>(area.Center);
            hallReports.Add(new { area.X, area.Y, area.Width, area.Height, Bricks = bricks, BlockedInterior = blockedInterior, EntrancesOpen = entrances, Dry = dry, SwordTablets = tablets, SupplyChests = hallChests, BiomeActive = biomeActive,
                LeftApproachOpen = global::XianXia.Common.Systems.SectRuinPathSystem.HasOpenEntranceApproach(area, left: true),
                RightApproachOpen = global::XianXia.Common.Systems.SectRuinPathSystem.HasOpenEntranceApproach(area, left: false),
                LeftSweepClear = global::XianXia.Common.Systems.SectRuinPathSystem.HasClearEntranceSweep(area, left: true),
                RightSweepClear = global::XianXia.Common.Systems.SectRuinPathSystem.HasClearEntranceSweep(area, left: false) });
        }
        var pathReports = new List<object>();
        var halls = ModContent.GetInstance<global::XianXia.Common.Systems.SectRuinHallSystem>().Halls;
        foreach (var path in ModContent.GetInstance<global::XianXia.Common.Systems.SectRuinPathSystem>().Paths) {
            bool clear = true, shell = true, dry = true;
            for (int x = path.Left; x < path.Right; x++) for (int y = path.Top; y < path.Bottom; y++) {
                Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0;
                if (y == path.Top || y == path.Bottom - 1) shell &= tile.HasTile && tile.TileType == ModContent.TileType<SectRuinBrickTile>() && !tile.IsHalfBlock && tile.Slope == 0;
                else clear &= !tile.HasTile;
            }
            bool attached = halls.Any(hall => path.Y == hall.Bottom - 9 && (path.Right == hall.Left || path.Left == hall.Right));
            bool exit = halls.Any(hall => global::XianXia.Common.Systems.SectRuinPathSystem.HasOpenExit(path,hall));
            bool entrance = halls.Any(hall => global::XianXia.Common.Systems.SectRuinPathSystem.HasOpenHallEntrance(path,hall));
            bool Traversable(bool footing) => clear && dry && shell && halls.Any(room =>
                SectRuinPathSystem.HasOpenHallEntrance(path, room) && SectRuinPathSystem.HasOpenExit(path, room)
                && WorldGenerationAccess.HasCavityToCenterClearance(path, room, footing));
            bool continuous = Traversable(false);
            pathReports.Add(new { path.X, path.Y, path.Width, path.Height, InteriorClear = clear, ShellIntact = shell, Dry = dry, AttachedHall = attached, OpenHallEntrance = entrance, OpenCavityExit = exit,
                PathSweepClear = clear && dry && WorldGenerationAccess.HasPathClearance(path),
                CavityToCenterClear = continuous, CavityToCenterWalkable = continuous && Traversable(true) });
        }
        var gardenReports = new List<object>();
        foreach (var garden in ModContent.GetInstance<global::XianXia.Common.Systems.GreenwoodGardenSystem>().Gardens) {
            int floor = garden.Bottom - global::XianXia.Common.Systems.GreenwoodGardenSystem.SoilDepth, soils = 0, crops = 0;
            int chestX = garden.Left + GreenwoodGardenSystem.SupplyChestOffset;
            int chestIndex = Chest.FindChest(chestX, floor - 2);
            bool chestIntact = chestIndex >= 0;
            bool bed = true, clear = true, dry = true; var frames = new List<int>();
            for (int x = garden.Left; x < garden.Right; x++) for (int y = garden.Top; y < garden.Bottom; y++) {
                Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0;
                bool soil = tile.HasTile && tile.TileType == ModContent.TileType<GreenwoodSoilTile>();
                bool crop = tile.HasTile && tile.TileType == ModContent.TileType<CultivatedSpiritHerbTile>();
                if (soil) soils++; if (crop) { crops++; frames.Add(tile.TileFrameX); }
                if (y >= floor) bed &= soil && tile.Slope == 0 && !tile.IsHalfBlock;
                else if (chestIndex >= 0 && x >= chestX && x < chestX + 2 && y >= floor - 2)
                {
                    chestIntact &= tile.HasTile && tile.TileType == TileID.Containers
                        && tile.TileFrameX == (x - chestX) * 18 && tile.TileFrameY == (y - floor + 2) * 18;
                    clear &= chestIntact;
                }
                else clear &= !tile.HasTile || crop || tile.TileType == global::XianXia.Common.Systems.GreenwoodGardenSystem.ShelterTile(x - garden.Left,y - garden.Top);
            }
            bool biomeActive = IsBiomeActiveAt<GreenwoodHerbGardenBiome>(new Point(garden.Center.X, floor - 3));
            gardenReports.Add(new {
                garden.X, garden.Y, garden.Width, garden.Height, SoilTiles = soils, Crops = crops, CropFrames = frames,
                BiomeActive = biomeActive, BedIntact = bed, WalkwayClear = clear, Dry = dry,
                BrewingSupplies = chestIntact ? Main.chest[chestIndex].item.Where(item => item != null && !item.IsAir)
                    .Select(item => new { Name = ItemID.Search.GetName(item.type), item.stack }).ToArray() : null,
                ShelterIntact = GreenwoodGardenSystem.ShelterIntact(garden),
                LeftApproachOpen = GreenwoodGardenSystem.HasOpenEntranceApproach(garden, left: true),
                RightApproachOpen = GreenwoodGardenSystem.HasOpenEntranceApproach(garden, left: false),
                LeftSweepClear = GreenwoodGardenSystem.HasClearEntranceSweep(garden, left: true),
                RightSweepClear = GreenwoodGardenSystem.HasClearEntranceSweep(garden, left: false),
                LeftShelterWalkable = GreenwoodGardenSystem.CanWalkToShelter(garden, left: true),
                RightShelterWalkable = GreenwoodGardenSystem.CanWalkToShelter(garden, left: false)
            });
        }
        var workshopReports = new List<object>();
        foreach (var room in ModContent.GetInstance<global::XianXia.Common.Systems.FurnaceWorkshopSystem>().Workshops) {
            const int chestX = FurnaceWorkshopSystem.SupplyChestOffset, chestY = FurnaceWorkshopSystem.Height - 6;
            int chestIndex = Chest.FindChest(room.Left + chestX, room.Top + chestY);
            bool chestIntact = chestIndex >= 0;
            int slag = 0, furnaces = 0, anvils = 0, blocked = 0; bool dry = true, shell = true;
            for (int x = 0; x < room.Width; x++) for (int y = 0; y < room.Height; y++) {
                Tile tile = Main.tile[room.X + x,room.Y + y]; dry &= tile.LiquidAmount == 0;
                bool expected = global::XianXia.Common.Systems.FurnaceWorkshopSystem.IsSlag(x,y);
                bool isSlag = tile.HasTile && tile.TileType == ModContent.TileType<FurnaceSlagTile>();
                if (isSlag) slag++; if (expected) shell &= isSlag && tile.Slope == 0 && !tile.IsHalfBlock;
                else if (chestIndex >= 0 && x >= chestX && x < chestX + 2 && y >= chestY && y < chestY + 2) {
                    bool valid = tile.HasTile && tile.TileType == TileID.Containers
                        && tile.TileFrameX == (x - chestX) * 18 && tile.TileFrameY == (y - chestY) * 18;
                    chestIntact &= valid;
                    if (!valid) blocked++;
                }
                else if (tile.HasTile) { if (tile.TileType == TileID.Furnaces) furnaces++; else if (tile.TileType == TileID.Anvils) anvils++; else blocked++; }
            }
            bool biomeActive = IsBiomeActiveAt<SunkenFurnaceVeinBiome>(room.Center);
            workshopReports.Add(new { room.X,room.Y,room.Width,room.Height,SlagTiles = slag,FurnaceCells = furnaces,AnvilCells = anvils,BlockedInterior = blocked,ShellIntact = shell,Dry = dry,StationsIntact = global::XianXia.Common.Systems.FurnaceWorkshopSystem.StationsIntact(room), BiomeActive = biomeActive,
                WorkshopSupplies = chestIntact ? Main.chest[chestIndex].item.Where(item => item != null && !item.IsAir)
                    .Select(item => new { Name = item.ModItem?.Name ?? ItemID.Search.GetName(item.type), item.stack }).ToArray() : null,
                LeftApproachOpen = global::XianXia.Common.Systems.FurnaceWorkshopSystem.HasOpenEntranceApproach(room, left: true),
                RightApproachOpen = global::XianXia.Common.Systems.FurnaceWorkshopSystem.HasOpenEntranceApproach(room, left: false),
                LeftSweepClear = global::XianXia.Common.Systems.FurnaceWorkshopSystem.HasClearEntranceSweep(room, left: true),
                RightSweepClear = global::XianXia.Common.Systems.FurnaceWorkshopSystem.HasClearEntranceSweep(room, left: false) });
        }
        var workshopPaths = new List<object>();
        foreach (var path in ModContent.GetInstance<global::XianXia.Common.Systems.FurnaceWorkshopPathSystem>().Paths) {
            bool clear = true,shell = true,dry = true;
            for (int x = path.Left; x < path.Right; x++) for (int y = path.Top; y < path.Bottom; y++) {
                Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0;
                if (y == path.Top || y == path.Bottom - 1) shell &= tile.HasTile && tile.TileType == ModContent.TileType<FurnaceSlagTile>() && tile.Slope == 0 && !tile.IsHalfBlock;
                else clear &= !tile.HasTile;
            }
            var rooms = ModContent.GetInstance<global::XianXia.Common.Systems.FurnaceWorkshopSystem>().Workshops;
            bool exit = rooms.Any(room => global::XianXia.Common.Systems.FurnaceWorkshopPathSystem.HasOpenExit(path,room));
            bool entrance = rooms.Any(room => global::XianXia.Common.Systems.FurnaceWorkshopPathSystem.HasOpenWorkshopEntrance(path,room));
            bool Traversable(bool footing) => clear && dry && shell && rooms.Any(room =>
                FurnaceWorkshopPathSystem.HasOpenWorkshopEntrance(path, room) && FurnaceWorkshopPathSystem.HasOpenExit(path, room)
                && WorldGenerationAccess.HasCavityToCenterClearance(path, room, footing));
            bool continuous = Traversable(false);
            workshopPaths.Add(new { path.X,path.Y,path.Width,path.Height,InteriorClear = clear,ShellIntact = shell,Dry = dry,OpenWorkshopEntrance = entrance,OpenCavityExit = exit,
                PathSweepClear = clear && dry && WorldGenerationAccess.HasPathClearance(path),
                CavityToCenterClear = continuous, CavityToCenterWalkable = continuous && Traversable(true) });
        }
        var shrineReports = new List<object>();
        foreach (var area in ModContent.GetInstance<global::XianXia.Common.Systems.ThunderCloudShrineSystem>().Shrines) {
            int floor = area.Bottom - global::XianXia.Common.Systems.ThunderCloudShrineSystem.FloorDepth, clouds = 0;
            int chestX = area.Left + global::XianXia.Common.Systems.ThunderCloudShrineSystem.SupplyChestOffset;
            int chestIndex = Chest.FindChest(chestX, floor - 2);
            Item[] supplies = chestIndex < 0 ? System.Array.Empty<Item>() : Main.chest[chestIndex].item;
            bool platform = true, clear = true, dry = true;
            for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) {
                Tile tile = Main.tile[x,y]; dry &= tile.LiquidAmount == 0;
                bool cloud = tile.HasTile && tile.TileType == ModContent.TileType<ThunderCloudTile>();
                if (cloud) clouds++;
                if (y >= floor) platform &= cloud && tile.Slope == 0 && !tile.IsHalfBlock;
                else clear &= !tile.HasTile || (tile.TileType == ModContent.TileType<SingingThunderStoneTile>()
                    && x >= area.X + 24 && x < area.X + 26 && y >= floor - 2)
                    || (chestIndex >= 0 && tile.TileType == TileID.Containers && x >= chestX && x < chestX + 2 && y >= floor - 2);
            }
            bool biomeActive = IsBiomeActiveAt<ThunderMarshCloudsBiome>(new Point(area.Center.X, floor - 3));
            int[] landingColumns = Enumerable.Range(area.Left + 1, area.Width - 2)
                .Where(x => ThunderCloudShrineSystem.HasExteriorLandingClearance(area, x)).ToArray();
            shrineReports.Add(new { area.X,area.Y,area.Width,area.Height,BiomeActive = biomeActive,CloudTiles = clouds,PlatformIntact = platform,AirspaceClear = clear,Dry = dry,
                ExteriorLandingColumns = landingColumns,
                SupplyChestPresent = chestIndex >= 0,
                FeatherfallPotions = supplies.Where(item => item?.type == ItemID.FeatherfallPotion).Sum(item => item.stack),
                RecallPotions = supplies.Where(item => item?.type == ItemID.RecallPotion).Sum(item => item.stack),
                Rope = supplies.Where(item => item?.type == ItemID.Rope).Sum(item => item.stack),
                StoneIntact = global::XianXia.Common.Systems.ThunderCloudShrineSystem.StoneIntact(area) });
        }
        var courtReports = new List<object>();
        var courts = ModContent.GetInstance<FallenHeavenCourtSystem>();
        foreach (var area in courts.Courts) {
            int jade = 0; bool shell = true, clear = true, entrances = true, dry = true;
            int floor = area.Bottom - global::XianXia.Common.Systems.FallenHeavenCourtSystem.FloorDepth;
            int chestOffset = global::XianXia.Common.Systems.FallenHeavenCourtSystem.SupplyChestOffset;
            int chestIndex = Chest.FindChest(area.Left + chestOffset, floor - 2);
            Item[] supplies = chestIndex < 0 ? System.Array.Empty<Item>() : Main.chest[chestIndex].item;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile tile = Main.tile[area.X + x,area.Y + y]; dry &= tile.LiquidAmount == 0;
                bool isJade = tile.HasTile && tile.TileType == ModContent.TileType<FallenHeavenJadeTile>();
                if (isJade) jade++;
                if (global::XianXia.Common.Systems.FallenHeavenCourtSystem.IsJade(x,y)) shell &= isJade && tile.Slope == 0 && !tile.IsHalfBlock;
                else {
                    bool tablet = x >= 10 && x < 12 && area.Y + y >= floor - 4 && tile.TileType == ModContent.TileType<BrokenHeavenTabletTile>();
                    bool pillar = x >= 35 && x < 37 && area.Y + y >= floor - 6 && tile.TileType == ModContent.TileType<ArchiveLightPillarTile>();
                    bool chest = chestIndex >= 0 && x >= chestOffset && x < chestOffset + 2
                        && area.Y + y >= floor - 2 && tile.TileType == TileID.Containers;
                    clear &= !tile.HasTile || tablet || pillar || chest;
                    if (x < 2 || x >= area.Width - 2) entrances &= !tile.HasTile;
                }
            }
            bool biomeActive = IsBiomeActiveAt<FallenHeavenPalaceBiome>(new Point(area.Center.X, floor - 3));
            object connector = null;
            if (courts.Connectors.TryGetValue(area, out var path))
            {
                bool left = path.Right == area.Left;
                connector = new { path.X, path.Y, path.Width, path.Height,
                    CaveToLandingWalkable = WorldGenerationAccess.HasLevelLanding(path, area)
                        && WorldGenerationAccess.CanWalkFromEdge(left ? path.Left : path.Right, left,
                            left ? area.Left + 3 : area.Right - 3, floor) };
            }
            courtReports.Add(new { area.X,area.Y,area.Width,area.Height,BiomeActive = biomeActive,JadeTiles = jade,ShellIntact = shell,InteriorClear = clear,EntrancesOpen = entrances,Dry = dry,
                Connector = connector,
                SupplyChestPresent = chestIndex >= 0,
                HunterPotions = supplies.Where(item => item?.type == ItemID.HunterPotion).Sum(item => item.stack),
                Torches = supplies.Where(item => item?.type == ItemID.Torch).Sum(item => item.stack),
                RecallPotions = supplies.Where(item => item?.type == ItemID.RecallPotion).Sum(item => item.stack),
                TabletIntact = global::XianXia.Common.Systems.FallenHeavenCourtSystem.ObjectIntact(area,false),
                PillarIntact = global::XianXia.Common.Systems.FallenHeavenCourtSystem.ObjectIntact(area,true) });
        }
        var bridgeReports = new List<object>();
        var starBridges = ModContent.GetInstance<StarAbyssBridgeSystem>();
        foreach (var area in starBridges.Bridges) {
            int crystals = 0; bool geometry = true, clear = true, dry = true;
            int chestOffsetX = StarAbyssBridgeSystem.SupplyChestOffset, chestOffsetY = StarAbyssBridgeSystem.LowerLandingRow - 2;
            int chestIndex = Chest.FindChest(area.X + chestOffsetX, area.Y + chestOffsetY);
            Item[] supplies = chestIndex < 0 ? System.Array.Empty<Item>() : Main.chest[chestIndex].item;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile tile = Main.tile[area.X + x,area.Y + y]; dry &= tile.LiquidAmount == 0;
                bool crystal = tile.HasTile && tile.TileType == ModContent.TileType<StarAbyssCrystalTile>();
                if (crystal) crystals++;
                if (global::XianXia.Common.Systems.StarAbyssBridgeSystem.IsCrystal(x,y)) geometry &= crystal && tile.Slope == 0 && !tile.IsHalfBlock;
                else clear &= !tile.HasTile || (x >= 21 && x < 23 && y >= 13 && y < 15 && tile.TileType == ModContent.TileType<RiftMembraneTile>())
                    || (chestIndex >= 0 && x >= chestOffsetX && x < chestOffsetX + 2 && y >= chestOffsetY
                        && y < chestOffsetY + 2 && tile.TileType == TileID.Containers);
            }
            bool biomeActive = IsBiomeActiveAt<StarAbyssRiftBiome>(new Point(area.Center.X, area.Y + 12));
            object connector = null;
            if (starBridges.Connectors.TryGetValue(area, out var path))
            {
                bool supported = true, pathDry = true;
                int floor = path.Bottom - 1;
                for (int x = path.Left; x < path.Right; x++)
                {
                    Tile support = Main.tile[x, floor];
                    supported &= support.HasTile && support.TileType == ModContent.TileType<StarAbyssCrystalTile>()
                        && support.Slope == SlopeType.Solid && !support.IsHalfBlock && !support.IsActuated;
                    for (int y = path.Top; y < path.Bottom; y++)
                        pathDry &= Main.tile[x, y].LiquidAmount == 0;
                }
                int exitX = path.Right == area.Left ? path.Left - 1 : path.Right;
                int exitDrop = WorldGenerationAccess.GetDryExitDrop(exitX, floor, path.Right == area.Left ? -1 : 1,
                    StarAbyssBridgeSystem.MaximumExitDrop, allowRope: true);
                connector = new { path.X, path.Y, path.Width, path.Height, Supported = supported, Dry = pathDry,
                    Clear = WorldGenerationAccess.HasPathClearance(path),
                    OpenCavityExit = WorldGenerationAccess.HasDryCavity(exitX, floor - 2, area, path),
                    ExitDrop = exitDrop, RopeIntact = StarAbyssBridgeSystem.HasExitRope(exitX, floor, exitDrop) };
            }
            bridgeReports.Add(new { area.X,area.Y,area.Width,area.Height,BiomeActive = biomeActive,CrystalTiles = crystals,GeometryIntact = geometry,InteriorClear = clear,Dry = dry,
                Connector = connector,
                SupplyChestPresent = chestIndex >= 0,
                Rope = supplies.Where(item => item?.type == ItemID.Rope).Sum(item => item.stack),
                Glowsticks = supplies.Where(item => item?.type == ItemID.Glowstick).Sum(item => item.stack),
                RecallPotions = supplies.Where(item => item?.type == ItemID.RecallPotion).Sum(item => item.stack),
                MembraneIntact = global::XianXia.Common.Systems.StarAbyssBridgeSystem.MembraneIntact(area) });
        }
        var terraceReports = new List<object>();
        var moonbone = ModContent.GetInstance<MoonboneTerraceSystem>();
        foreach (var area in moonbone.Terraces) {
            int chestOffsetX = MoonboneTerraceSystem.SupplyChestOffset;
            int chestOffsetY = MoonboneTerraceSystem.FloorRow - 2;
            int chestIndex = Chest.FindChest(area.X + chestOffsetX, area.Y + chestOffsetY);
            bool chestIntact = chestIndex >= 0;
            if (chestIntact)
                for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                {
                    Tile chestTile = Main.tile[area.X + chestOffsetX + dx, area.Y + chestOffsetY + dy];
                    chestIntact &= chestTile.HasTile && chestTile.TileType == TileID.Containers
                        && chestTile.TileFrameX == dx * 18 && chestTile.TileFrameY == dy * 18;
                }
            int bones = 0; bool geometry = true, clear = true, legacyGeometry = true, legacyClear = true, dry = true;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile tile = Main.tile[area.X + x,area.Y + y]; dry &= tile.LiquidAmount == 0;
                bool bone = tile.HasTile && tile.TileType == ModContent.TileType<MoonboneTile>();
                if (bone) bones++;
                bool furniture = chestIntact && x >= chestOffsetX && x < chestOffsetX + 2
                    && y >= chestOffsetY && y < chestOffsetY + 2;
                if (MoonboneTerraceSystem.IsBone(x,y)) geometry &= bone && tile.Slope == 0 && !tile.IsHalfBlock;
                else clear &= !tile.HasTile || furniture;
                if (MoonboneTerraceSystem.IsLegacyBone(x,y)) legacyGeometry &= bone && tile.Slope == 0 && !tile.IsHalfBlock;
                else legacyClear &= !tile.HasTile || furniture;
            }
            bool biomeActive = IsBiomeActiveAt<MoonboneAbyssBiome>(new Point(area.Center.X, area.Y + 12));
            object connectorReport = null;
            if (moonbone.Connectors.TryGetValue(area, out var path))
            {
                bool supported = true, pathDry = true;
                for (int x = path.Left; x < path.Right; x++)
                {
                    Tile floor = Main.tile[x, path.Bottom - 1];
                    supported &= floor.HasTile && floor.TileType == ModContent.TileType<MoonboneTile>()
                        && floor.Slope == SlopeType.Solid && !floor.IsHalfBlock && !floor.IsActuated;
                    for (int y = path.Top; y < path.Bottom; y++)
                        pathDry &= Main.tile[x, y].LiquidAmount == 0;
                }
                bool left = path.Right == area.Left;
                int innerLanding = left ? area.Left + 3 : area.Right - 3;
                bool walkable = WorldGenerationAccess.HasLevelLanding(path, area)
                    && WorldGenerationAccess.CanWalkFromEdge(left ? path.Left : path.Right, left, innerLanding, path.Bottom - 1);
                connectorReport = new { path.X, path.Y, path.Width, path.Height,
                    Supported = supported, Dry = pathDry, Clear = WorldGenerationAccess.HasPathClearance(path),
                    CaveToLandingWalkable = walkable };
            }
            terraceReports.Add(new { area.X,area.Y,area.Width,area.Height,BiomeActive = biomeActive,BoneTiles = bones,GeometryIntact = geometry || legacyGeometry,InteriorClear = geometry ? clear : legacyGeometry && legacyClear,Dry = dry, Connector = connectorReport, SupplyChest = chestIntact ? Main.chest[chestIndex].item.Where(item => !item.IsAir).Select(item => new { item.type, item.stack }).ToArray() : null });
        }
        var chamberReports = new List<object>();
        var chambers = ModContent.GetInstance<ShallowSpiritChamberSystem>();
        foreach (var area in chambers.Chambers) {
            chambers.Spans.TryGetValue(area, out int span);
            const int chestX = ShallowSpiritChamberSystem.SupplyChestOffset, chestY = ShallowSpiritChamberSystem.FloorRow - 2;
            int chestIndex = Chest.FindChest(area.X + chestX, area.Y + chestY);
            bool chestIntact = chestIndex >= 0;
            int ores = 0, mosses = 0, exposed = 0; bool geometry = true, clear = true, dry = true;
            for (int x = 0; x < area.Width; x++) for (int y = 0; y < area.Height; y++) {
                Tile tile = Main.tile[area.X + x,area.Y + y]; dry &= tile.LiquidAmount == 0;
                bool ore = tile.HasTile && tile.TileType == ModContent.TileType<SpiritOreTile>();
                bool moss = tile.HasTile && tile.TileType == ModContent.TileType<SpiritMossTile>();
                if (ore) { ores++; if (y == 12) exposed++; } if (moss) mosses++;
                if (global::XianXia.Common.Systems.ShallowSpiritChamberSystem.IsSolid(x,y)) {
                    bool seam = y > 12 || (y == 12 && System.Array.IndexOf(global::XianXia.Common.Systems.ShallowSpiritChamberSystem.OreOffsets,x) >= 0);
                    geometry &= (moss || (ore && seam)) && tile.Slope == 0 && !tile.IsHalfBlock;
                } else if (chestIndex >= 0 && x >= chestX && x < chestX + 2 && y >= chestY && y < chestY + 2) {
                    chestIntact &= tile.HasTile && tile.TileType == TileID.Containers
                        && tile.TileFrameX == (x - chestX) * 18 && tile.TileFrameY == (y - chestY) * 18;
                    clear &= chestIntact;
                } else clear &= !tile.HasTile;
            }
            bool biomeActive = IsBiomeActiveAt<ShallowSpiritVeinsBiome>(new Point(area.Center.X, area.Y + 9));
            chamberReports.Add(new { area.X,area.Y,area.Width,area.Height,BiomeActive = biomeActive,OreTiles = ores,MossTiles = mosses,ExposedOreTiles = exposed,GeometryIntact = geometry,InteriorClear = clear,Dry = dry,
                ConnectorSpan = span,
                LeftCaveWalkable = chambers.CanWalkFromCave(area, true),
                RightCaveWalkable = chambers.CanWalkFromCave(area, false),
                MiningSupplies = chestIntact ? Main.chest[chestIndex].item.Where(item => item != null && !item.IsAir)
                    .Select(item => new { Name = ItemID.Search.GetName(item.type), item.stack }).ToArray() : null,
                OreSeamIntact = global::XianXia.Common.Systems.ShallowSpiritChamberSystem.OreSeamIntact(area),
                LeftApproachOpen = global::XianXia.Common.Systems.ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: true),
                RightApproachOpen = global::XianXia.Common.Systems.ShallowSpiritChamberSystem.HasOpenEntranceApproach(area, left: false),
                LeftSweepClear = global::XianXia.Common.Systems.ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: true),
                RightSweepClear = global::XianXia.Common.Systems.ShallowSpiritChamberSystem.HasClearEntranceSweep(area, left: false) });
        }
        var flags = CaptureSpecialWorldFlags();
        return JsonSerializer.Serialize(new { Width = Main.maxTilesX, Height = Main.maxTilesY, Surface = Main.worldSurface, Objects = objects.Values,
            ShallowSpiritChambers = chamberReports,MoonboneTerraces = terraceReports,StarAbyssBridges = bridgeReports,FallenHeavenCourts = courtReports,ThunderCloudShrines = shrineReports,FurnaceWorkshops = workshopReports,FurnaceWorkshopPaths = workshopPaths, SectRuinHalls = hallReports, SectRuinPaths = pathReports, GreenwoodGardens = gardenReports, ChestsWithSpiritStones = supplyChests, ChestSpiritStoneTotal = spiritStones,
            GoldChestSupplies = goldChestSupplies, ModTiles = modTiles, ModWalls = modWalls,
            WorldDifficulty = Main.GameMode, WorldSeed = Main.ActiveWorldFileData?.SeedText,
            flags.DrunkWorld, flags.GoodWorld, flags.NotTheBeesWorld, flags.RemixWorld, flags.DontStarveWorld,
            flags.NoTrapsWorld, flags.TenthAnniversaryWorld, flags.ZenithWorld,
            WorldGenerationEnabled = ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration });
    }

    private static bool IsBiomeActiveAt<TBiome>(Point tile) where TBiome : ModBiome
    {
        var visitor = new Player { active = true, Center = new Vector2(tile.X * 16, tile.Y * 16) };
        return ModContent.GetInstance<TBiome>().IsBiomeActive(visitor);
    }

    private sealed class ObjectCount
    {
        public string Name { get; set; }
        public int Height { get; set; }
        public int Cells { get; set; }
        public int Origins { get; set; }
        public int Complete { get; set; }
        public int Supported { get; set; }
        internal int GroundType { get; set; }
    }
}
