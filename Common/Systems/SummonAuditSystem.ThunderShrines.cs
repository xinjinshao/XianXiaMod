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
    private static void AuditThunderShrines(Action<bool,string> check)
    {
        var area = new Rectangle(Main.maxTilesX / 2 + 500,120,51,13);
        var previousChests = (Chest[])Main.chest.Clone();
        int floor = area.Bottom - 3, cloud = ModContent.TileType<ThunderCloudTile>();
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int x = area.Left - 4; x < area.Right + 4; x++) for (int y = area.Top - 5; y < area.Bottom + 4; y++) {
            saved.Add((x, y, AuditTileSnapshot.Capture(Main.tile[x, y])));
        }
        var system = ModContent.GetInstance<ThunderCloudShrineSystem>(); var original = new TagCompound(); system.SaveWorldData(original);
        int mode = Main.netMode; var config = ModContent.GetInstance<XianXiaConfig>(); bool enabled = config.EnableWorldGeneration;
        void Reset(int clouds = 20) {
            foreach (var cell in saved) Main.tile[cell.X, cell.Y].ClearEverything();
            for (int dx = 0; dx < clouds; dx++) { Tile tile = Main.tile[area.X + dx,area.Bottom - 1]; tile.HasTile = true; tile.TileType = (ushort)cloud; }
        }
        try {
            Main.netMode = NetmodeID.Server; config.EnableWorldGeneration = true; system.ClearWorld();
            Reset(0); check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine refuses empty sky without existing thunder clouds");
            Reset(19); check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine requires twenty pre-existing cloud tiles");
            Reset(); config.EnableWorldGeneration = false;
            check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native disabled generation skips thunder shrines");
            config.EnableWorldGeneration = true; Main.netMode = NetmodeID.MultiplayerClient;
            check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native client never builds thunder shrines"); Main.netMode = NetmodeID.Server;
            var reserved = new StructureMap(); reserved.AddProtectedStructure(area,2);
            check(!ThunderCloudShrineSystem.TryBuild(area,reserved),"native shrine respects protected sky structure");
            Tile obstacle = Main.tile[area.Left + 4,area.Top + 4];
            foreach (int type in new[] { TileID.Dirt, TileID.Cloud, TileID.Containers }) {
                obstacle.HasTile = true; obstacle.TileType = (ushort)type;
                check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()) && obstacle.HasTile && obstacle.TileType == type,
                    "native shrine preserves vanilla terrain clouds and chest objects even without reservations");
                obstacle.HasTile = false;
            }
            obstacle.LiquidAmount = 1;
            try { check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine refuses liquid"); } finally { obstacle.LiquidAmount = 0; }
            obstacle.RedWire = true;
            try { check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine refuses wires"); } finally { obstacle.RedWire = false; }
            obstacle.IsActuated = true;
            try { check(!obstacle.HasActuator && !ThunderCloudShrineSystem.TryBuild(area,new StructureMap()) && obstacle.IsActuated, "native ThunderShrines rejects actuated cells without an actuator"); }
            finally { obstacle.IsActuated = false; }
            obstacle.HasActuator = true;
            try { check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine refuses actuators"); } finally { obstacle.HasActuator = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!ThunderCloudShrineSystem.TryBuild(area,new StructureMap()),"native shrine preserves walls"); } finally { obstacle.WallType = WallID.None; }
            check(!ThunderCloudShrineSystem.TryBuild(new Rectangle(area.X,79,51,13),new StructureMap()),"native shrine refuses low sky-world margin");
            check(!ThunderCloudShrineSystem.TryBuild(new Rectangle(area.X,(int)Main.worldSurface - 25,51,13),new StructureMap()),"native shrine stays above the surface band");
            check(!ThunderCloudShrineSystem.TryBuild(new Rectangle(-1,120,51,13),new StructureMap()),"native shrine rejects invalid world bounds");
            var map = new StructureMap(); check(ThunderCloudShrineSystem.TryBuild(area,map),"native shrine builds a landing platform in its own clouds");
            bool shape = true; int cloudsBuilt = 0;
            for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) {
                Tile tile = Main.tile[x,y]; bool platform = y >= floor;
                shape &= tile.HasTile == platform && (!platform || (tile.TileType == cloud && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock));
                if (tile.HasTile && tile.TileType == cloud) cloudsBuilt++;
            }
            check(shape && cloudsBuilt == 153,"native shrine has fifty-one flat columns three foundation rows and ten clear rows");
            int landing = area.Left + 30;
            check(ThunderCloudShrineSystem.HasExteriorLandingClearance(area, landing), "native shrine accepts exterior descent onto the flat cloud floor");
            Tile overhang = Main.tile[landing + 1, area.Top - 4];
            overhang.HasTile = true;
            overhang.TileType = (ushort)cloud;
            check(!ThunderCloudShrineSystem.HasExteriorLandingClearance(area, landing) && overhang.HasTile,
                "native shrine exterior landing detects cloud obstruction at the player hitbox edge");
            overhang.HasTile = false;
            overhang.LiquidAmount = 1;
            check(!ThunderCloudShrineSystem.HasExteriorLandingClearance(area, landing),
                "native shrine exterior landing rejects liquid above the footprint");
            overhang.LiquidAmount = 0;
            check(!map.CanPlace(area,2),"native shrine registers its protected footprint");
            var visitor = new Player { active = true }; visitor.Center = new Vector2((area.X + 25) * 16,(floor - 3) * 16);
            check(ModContent.GetInstance<global::XianXia.Content.Biomes.ThunderMarshCloudsBiome>().IsBiomeActive(visitor),"native shrine alone activates actual server thunder biome scan");
            int stone = ModContent.TileType<SingingThunderStoneTile>(), stoneX = area.X + 24;
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(stone,cloud,2,stoneX,floor,map),"native reservation refuses stone placement without a registered shrine");
            system.Shrines.Add(area);
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(stone,cloud,2,stoneX + 3,floor,map),"native owned shrine exception applies only to its exact planned stone position");
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(stone,cloud,2,stoneX,floor,map) && ThunderCloudShrineSystem.StoneIntact(area),
                "native shrine accepts its real two-by-two thunder stone with complete engine frames");
            int chestX = area.Left + ThunderCloudShrineSystem.SupplyChestOffset, chestY = floor - 2;
            Tile chestCell = Main.tile[chestX, chestY];
            chestCell.RedWire = true;
            check(ThunderCloudShrineSystem.TryPlaceSupplyChest(area) < 0 && chestCell.RedWire,
                "native shrine supply chest preserves wired cells");
            chestCell.RedWire = false;
            config.EnableWorldGeneration = false;
            check(ThunderCloudShrineSystem.TryPlaceSupplyChest(area) < 0, "native disabled world generation skips shrine supplies");
            config.EnableWorldGeneration = true;
            Main.netMode = NetmodeID.MultiplayerClient;
            check(ThunderCloudShrineSystem.TryPlaceSupplyChest(area) < 0, "native clients cannot place shrine supplies");
            Main.netMode = NetmodeID.Server;
            int chestIndex = ThunderCloudShrineSystem.TryPlaceSupplyChest(area);
            check(chestIndex >= 0 && Chest.FindChest(chestX, chestY) == chestIndex,
                "native shrine places one supply chest away from the thunder stone");
            AuditSupplyGuide(check, chestX, chestY, "Shrine");
            Item[] supplies = Main.chest[chestIndex].item;
            check(supplies[0].type == ItemID.FeatherfallPotion && supplies[0].stack == 2
                && supplies[1].type == ItemID.RecallPotion && supplies[1].stack == 2
                && supplies[2].type == ItemID.Rope && supplies[2].stack == 30,
                "native shrine chest supplies a safe descent without granting boss materials");
            foreach (Item item in supplies)
                item.TurnToAir();
            check(ThunderCloudShrineSystem.TryPlaceSupplyChest(area) < 0 && supplies[0].IsAir,
                "native shrine cannot refill a chest after looting");
            var tag = new TagCompound(); system.SaveWorldData(tag); system.ClearWorld(); system.LoadWorldData(tag);
            check(system.Shrines.Count == 1 && system.Shrines[0] == area,"native shrine bounds survive world data roundtrip");
            check(Chest.FindChest(chestX, chestY) == chestIndex && supplies[0].IsAir,
                "native shrine metadata reload keeps the looted supply chest empty");
            Tile removed = Main.tile[stoneX,floor - 2]; removed.HasTile = false;
            Tile floorTile = Main.tile[area.X,floor]; floorTile.HasTile = false; system.LoadWorldData(tag);
            check(!removed.HasTile && !floorTile.HasTile && !ThunderCloudShrineSystem.StoneIntact(area),"native shrine load never restores removed stone or platform");
            tag["thunderCloudShrines"] = new List<TagCompound> {
                new() { ["x"] = area.X, ["y"] = area.Y }, new() { ["x"] = area.X + 1, ["y"] = area.Y },
                new() { ["x"] = -1, ["y"] = area.Y }, new() { ["x"] = area.X, ["y"] = area.Y }
            };
            system.LoadWorldData(tag);
            check(system.Shrines.Count == 1 && system.Shrines[0] == area,"native shrine load rejects overlapping duplicate and invalid bounds");
        } finally {
            previousChests.CopyTo(Main.chest, 0);
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            system.LoadWorldData(original); Main.netMode = mode; config.EnableWorldGeneration = enabled;
        }
        check(saved.TrueForAll(cell => cell.Tile.Matches(Main.tile[cell.X, cell.Y])),
            "native thunder shrine fixture restores the original tiles, walls, liquid and wiring");
    }
}
