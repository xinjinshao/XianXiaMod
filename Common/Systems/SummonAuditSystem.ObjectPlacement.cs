using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.WorldBuilding;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Content.Items.Construction;
using XianXia.Content.Tiles;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditProtectedObjectPlacement(Action<bool,string> check)
    {
        AuditCraftableBiomeObjectRecovery(check);
        var hall = new Rectangle(Main.maxTilesX / 2 + 500,30,41,19); int x = hall.X + 10, ground = hall.Bottom - 3;
        int sword = ModContent.TileType<SwordTabletTile>(), brick = ModContent.TileType<SectRuinBrickTile>();
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,SlopeType Slope,bool Half)>(); bool dry = true;
        for (int tx = hall.Left - 4; tx < hall.Right + 4; tx++) for (int ty = hall.Top - 4; ty < hall.Bottom + 4; ty++) {
            Tile tile = Main.tile[tx,ty]; dry &= tile.LiquidAmount == 0 && tile.WallType == 0 && !tile.RedWire && !tile.BlueWire && !tile.GreenWire && !tile.YellowWire && !tile.HasActuator;
            saved.Add((tx,ty,tile.HasTile,tile.TileType,tile.TileFrameX,tile.TileFrameY,tile.Slope,tile.IsHalfBlock));
        }
        check(dry,"native protected object fixture dry empty sky");
        var halls = ModContent.GetInstance<SectRuinHallSystem>(); var original = new TagCompound(); halls.SaveWorldData(original);
        void Reset() { foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = false; tile.TileType = TileID.Stone; tile.TileFrameX = tile.TileFrameY = 0; tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; } }
        bool Complete() { for (int col = 0; col < 2; col++) for (int row = 0; row < 3; row++) { Tile tile = Main.tile[x + col,ground - 3 + row]; if (!tile.HasTile || tile.TileType != sword || tile.TileFrameX != col * 16 || tile.TileFrameY != row * 16) return false; } return true; }
        try {
            halls.ClearWorld(); Reset(); var protectedMap = new StructureMap(); protectedMap.AddProtectedStructure(new Rectangle(x,ground - 3,2,4),0);
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,3,x,ground,protectedMap) && !Main.tile[x,ground].HasTile,"native protected empty pedestal leaves no foundation");
            for (int col = 0; col < 2; col++) { Tile support = Main.tile[x + col,ground]; support.HasTile = true; support.TileType = (ushort)brick; }
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,x,ground,protectedMap) && !Main.tile[x,ground - 1].HasTile,"native direct placement cannot populate reserved foreign space");
            Tile wetSupport = Main.tile[x + 1,ground];
            wetSupport.LiquidAmount = 1;
            try {
                check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,x,ground,new StructureMap())
                    && wetSupport.LiquidAmount == 1 && !Main.tile[x,ground - 1].HasTile,
                    "native direct placement rejects a wet support without modifying terrain");
            } finally { wetSupport.LiquidAmount = 0; }
            Reset(); Tile obstacle = Main.tile[x,ground - 2]; obstacle.RedWire = true;
            try { check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,3,x,ground,new StructureMap()),"native fallback pedestal refuses wiring"); } finally { obstacle.RedWire = false; }
            obstacle.HasActuator = true;
            try { check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,3,x,ground,new StructureMap()),"native fallback pedestal refuses actuator"); } finally { obstacle.HasActuator = false; }
            obstacle.WallType = WallID.Wood;
            try { check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,3,x,ground,new StructureMap()),"native fallback pedestal refuses housing walls"); } finally { obstacle.WallType = 0; }
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,2,x,ground,new StructureMap()) && !Main.tile[x,ground].HasTile,"native registered dimensions prevent incorrect footprint placement");
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,brick,3,x,ground,new StructureMap()) && Complete()
                && Main.tile[x,ground].HasTile && Main.tile[x,ground].TileType == brick,"native safe pedestal creates full framed sword and flat support");
            Reset(); Tile stale = Main.tile[x,ground]; stale.TileFrameX = 36; stale.TileFrameY = 54; stale.Slope = (SlopeType)1; stale.IsHalfBlock = true;
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedPedestal(sword,ModContent.TileType<CultivatedSpiritHerbTile>(),3,x,ground,new StructureMap()),"native engine rejects unsupported non-solid pedestal anchor");
            bool empty = true; for (int col = 0; col < 2; col++) for (int row = 0; row <= 3; row++) empty &= !Main.tile[x + col,ground - row].HasTile;
            check(empty && stale.TileType == TileID.Stone && stale.TileFrameX == 36 && stale.TileFrameY == 54 && stale.Slope == (SlopeType)1 && stale.IsHalfBlock,
                "native failed pedestal restores full footprint and original type frame slope half-block metadata");
            Reset(); var ownMap = new StructureMap(); check(SectRuinHallSystem.TryBuild(hall,ownMap),"native owned hall reservation fixture built");
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,x,ground,ownMap),"native unrecognized hall reservation still rejects placement");
            halls.Halls.Add(hall);
            Tile inactiveSupport = Main.tile[x,ground];
            inactiveSupport.IsActuated = true;
            try {
                check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,x,ground,ownMap)
                    && inactiveSupport.IsActuated && !Main.tile[x,ground - 1].HasTile,
                    "native owned structure placement rejects an actuated support without altering it");
            } finally { inactiveSupport.IsActuated = false; }
            check(GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,x,ground,ownMap) && Complete(),"native owned hall interior accepts its complete planned sword tablet");
            Tile placedSupport = Main.tile[x + 1,ground];
            check(GeneratedBiomeWorldGenSystem.SupportsObject(placedSupport,brick),"native complete object has a dry flat matching support");
            placedSupport.HasTile = false;
            try { check(Complete() && !GeneratedBiomeWorldGenSystem.SupportsObject(placedSupport,brick),
                "native missing support is detected independently of complete object frames"); }
            finally { placedSupport.HasTile = true; }
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,hall.Left,ground,ownMap) && !Main.tile[hall.Left,ground - 1].HasTile,"native owned hall exemption keeps entrance columns empty");
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,hall.Right - 1,ground,ownMap),"native hall exemption cannot spill outside its bounds");
            obstacle = Main.tile[hall.X + 20,ground - 2]; obstacle.RedWire = true;
            try { check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,hall.X + 20,ground,ownMap),"native owned hall exemption still refuses wiring"); } finally { obstacle.RedWire = false; }
            check(!GeneratedBiomeWorldGenSystem.TryPlaceProtectedObject(sword,brick,3,hall.X + 20,ground,null),"native missing map refused even in recognized hall");
        } finally {
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type; tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half; }
            halls.LoadWorldData(original);
        }
    }

    private static void AuditCraftableBiomeObjectRecovery(Action<bool, string> check)
    {
        int x = Main.maxTilesX / 2 + 500;
        const int floor = 40;
        var saved = new List<(int X, int Y, AuditTileSnapshot Original)>();
        for (int column = x - 2; column <= x + 3; column++)
            for (int row = floor - 8; row <= floor + 2; row++)
                saved.Add((column, row, AuditTileSnapshot.Capture(Main.tile[column, row])));
        int distantX = x + 80;
        var distantTile = AuditTileSnapshot.Capture(Main.tile[distantX, floor]);
        Player oldActor = Main.player[0], oldObserver = Main.player[1], oldDistant = Main.player[2];
        int mode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.Server;
            var actor = new Player { whoAmI = 0, active = true, Center = new Vector2((x + 1) * 16, (floor - 3) * 16) };
            var observer = new Player { whoAmI = 1, active = true };
            var distant = new Player { whoAmI = 2, active = true, Center = new Vector2(distantX * 16, floor * 16) };
            Main.player[0] = actor;
            Main.player[1] = observer;
            Main.player[2] = distant;
            int thunderType = ModContent.TileType<SingingThunderStoneTile>();
            foreach (var (itemType, requiredPick) in new[] { (ModContent.ItemType<SwordTabletPlaceable>(), 150),
                (ModContent.ItemType<SingingThunderStonePlaceable>(), 110), (ModContent.ItemType<RiftMembranePlaceable>(), 110),
                (ModContent.ItemType<BrokenHeavenTabletPlaceable>(), 200), (ModContent.ItemType<ArchiveLightPillarPlaceable>(), 225) })
            {
                foreach (var cell in saved)
                    Main.tile[cell.X, cell.Y].ClearEverything();
                int type = new Item(itemType).createTile;
                var data = TileObjectData.GetTileData(type, 0);
                string name = Lang.GetItemNameValue(itemType);
                check(TileLoader.GetTile(type).MinPick == requiredPick, $"native {name} registers its expected pickaxe requirement");
                int top = floor - data.Height;
                int originX = x + data.Origin.X, originY = top + data.Origin.Y;
                WorldGen.PlaceObject(originX, originY, type, mute: true);
                check(!Main.tile[originX, originY].HasTile, $"native {name} placement requires support");

                for (int column = 0; column < data.Width; column++)
                {
                    Tile anchor = Main.tile[x + column, floor];
                    anchor.HasTile = true;
                    anchor.TileType = TileID.Stone;
                }
                if (type == thunderType)
                {
                    AuditPlacedObjectEffects(check, observer, type, expected: false, "before the player places a thunder stone");
                    actor.inventory[0] = new Item(itemType);
                    using (MuteAuditItemInstruments())
                        UseCraftedArenaPlaceable(actor, 0, originX, originY);
                    check(actor.inventory[0].IsAir, "native thunder stone placement consumes the item");
                    AuditPlacedObjectEffects(check, observer, type, expected: true, "immediately after local item placement");
                }
                else
                    WorldGen.PlaceObject(originX, originY, type, mute: true);
                for (int column = 0; column < data.Width; column++)
                    for (int row = 0; row < data.Height; row++)
                    {
                        Tile tile = Main.tile[x + column, top + row];
                        check(tile.HasTile && tile.TileType == type && tile.TileFrameX == column * 16 && tile.TileFrameY == row * 16,
                            $"native {name} places the registered frame at {column},{row}");
                    }

                AuditPlacedObjectRange(check, actor, x, top, type);
                AuditPlacedObjectEffects(check, actor, type, expected: true, "before mining without moving");
                observer.Center = new Vector2((x - BiomeObjectEffectsPlayer.RadiusX) * 16, top * 16);
                observer.GetModPlayer<BiomeObjectEffectsPlayer>().ResetScan();
                AuditPlacedObjectEffects(check, observer, type, expected: true, "for a stationary player at the outer edge before mining");
                WorldGen.KillTile(x, top, fail: true);
                AuditPlacedObjectEffects(check, observer, type, expected: true, "after failed mining");
                if (type == thunderType)
                {
                    Tile marker = Main.tile[distantX, floor];
                    marker.ClearEverything();
                    marker.HasTile = true;
                    marker.TileType = (ushort)thunderType;
                    AuditPlacedObjectEffects(check, distant, thunderType, expected: true, "while warming the distant cache");
                    // Change the distant fixture without firing a removal hook to detect an unnecessary rescan.
                    marker.HasTile = false;
                }
                AuditPlacedItemRecovery(check, actor, x + data.Width - 1, top, itemType, requiredPick);
                AuditPlacedObjectEffects(check, actor, type, expected: false, "after the entire object is mined");
                AuditPlacedObjectEffects(check, observer, type, expected: false, "for a second stationary player after mining");
                if (type == thunderType)
                    AuditPlacedObjectEffects(check, distant, thunderType, expected: true, "while retaining the distant cache after unrelated mining");
                for (int column = 0; column < data.Width; column++)
                {
                    for (int row = 0; row < data.Height; row++)
                        check(!Main.tile[x + column, top + row].HasTile, $"native {name} mining clears frame {column},{row}");
                    Tile anchor = Main.tile[x + column, floor];
                    check(anchor.HasTile && anchor.TileType == TileID.Stone, $"native {name} mining leaves support intact");
                }
            }
        }
        finally
        {
            foreach (var cell in saved)
                cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            distantTile.Restore(Main.tile[distantX, floor]);
            Main.player[0] = oldActor;
            Main.player[1] = oldObserver;
            Main.player[2] = oldDistant;
            Main.netMode = mode;
        }
    }

    private static void AuditPlacedObjectRange(Action<bool, string> check, Player actor, int x, int y, int type)
    {
        var originalCenter = actor.Center;
        try
        {
            // The closest occupied column is x, so this crosses the scan edge by exactly one tile.
            actor.Center = new Vector2((x - BiomeObjectEffectsPlayer.RadiusX) * 16, y * 16);
            AuditPlacedObjectEffects(check, actor, type, expected: true, "at the inclusive range edge");
            actor.Center -= new Vector2(16, 0);
            AuditPlacedObjectEffects(check, actor, type, expected: false, "one tile beyond range");
            actor.Center += new Vector2(16, 0);
            AuditPlacedObjectEffects(check, actor, type, expected: true, "after returning to range");
        }
        finally
        {
            actor.Center = originalCenter;
        }
    }

    private static void AuditPlacedObjectEffects(Action<bool, string> check, Player actor, int type, bool expected, string context)
    {
        int resistance = ModContent.BuffType<TribulationResistanceBuff>();
        var state = actor.GetModPlayer<XianXiaPlayer>();
        actor.ClearBuff(resistance);
        state.spiritualEnergyRegenBonus = 0;
        state.spiritPressure = 50;
        actor.GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
        bool sword = expected && type == ModContent.TileType<SwordTabletTile>();
        bool thunder = expected && type == ModContent.TileType<SingingThunderStoneTile>();
        bool rift = expected && type == ModContent.TileType<RiftMembraneTile>() && Main.GameUpdateCount % 120 == 0;
        check(actor.HasBuff(resistance) == sword && state.spiritualEnergyRegenBonus == (thunder ? 1 : 0)
            && state.spiritPressure == (rift ? 51 : 50),
            $"native placed {TileLoader.GetTile(type).Name} applies only its registered nearby effect {context}");
    }
}
