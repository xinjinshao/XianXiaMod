using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;
namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    private static void AuditGenerationProtection(Action<bool,string> check)
    {
        int cx = Main.maxTilesX / 2 + 400, cy = 40;
        var saved = new List<(int X,int Y,AuditTileSnapshot Snapshot)>();
        for (int x = cx - 12; x <= cx + 12; x++) for (int y = cy - 12; y <= cy + 12; y++) {
            saved.Add((x,y,AuditTileSnapshot.Capture(Main.tile[x,y])));
        }
        var baselineFrames = new Dictionary<(int,int),(short,short)>();
        void Reset(bool solid) { foreach (var cell in saved) { Tile tile = Main.tile[cell.X,cell.Y]; tile.ClearEverything(); tile.HasTile = solid; tile.TileType = TileID.Stone; tile.WallType = WallID.DirtUnsafe; }
            // Fully frame the natural fixture before measuring whether a later paint changes reserved cells.
            for (int x = cx - 10; x <= cx + 10; x++) for (int y = cy - 10; y <= cy + 10; y++) WorldGen.SquareTileFrame(x,y);
            baselineFrames.Clear();
            for (int x = cx - 1; x <= cx + 1; x++) for (int y = cy - 10; y <= cy + 10; y++) {
                Tile tile = Main.tile[x,y]; baselineFrames[(x,y)] = (tile.TileFrameX,tile.TileFrameY);
            }
        }
        string mismatch = "";
        bool Untouched(bool solid) {
            for (int x = cx - 1; x <= cx + 1; x++) for (int y = cy - 10; y <= cy + 10; y++) {
                Tile tile = Main.tile[x,y]; if (tile.HasTile != solid || tile.TileType != TileID.Stone || tile.WallType != WallID.DirtUnsafe || tile.TileFrameX != baselineFrames[(x,y)].Item1 || tile.TileFrameY != baselineFrames[(x,y)].Item2) { mismatch = $"at {x - cx},{y - cy}: has={tile.HasTile} type={tile.TileType} wall={tile.WallType} frame={tile.TileFrameX},{tile.TileFrameY}"; return false; }
            }
            return true;
        }
        var map = new StructureMap(); map.AddProtectedStructure(new Rectangle(cx - 1,cy - 10,3,21),0);
        var full = new StructureMap(); full.AddProtectedStructure(new Rectangle(cx - 12,cy - 12,25,25),0);
        int slag = ModContent.TileType<FurnaceSlagTile>(), wall = ModContent.WallType<BlackFurnaceWall>(), cloud = ModContent.TileType<ThunderCloudTile>();
        void MarkInfrastructure() {
            Tile wired = Main.tile[cx + 4,cy]; wired.BlueWire = true;
            Tile actuated = Main.tile[cx + 4,cy + 1]; actuated.HasActuator = true;
            Tile housing = Main.tile[cx + 4,cy + 2]; housing.WallType = WallID.Stone;
            wired.TileFrameX = actuated.TileFrameX = housing.TileFrameX = 162;
        }
        bool InfrastructureIntact(bool solid) {
            Tile wired = Main.tile[cx + 4,cy], actuated = Main.tile[cx + 4,cy + 1], housing = Main.tile[cx + 4,cy + 2];
            return wired.BlueWire && wired.HasTile == solid && wired.TileType == TileID.Stone && wired.WallType == WallID.DirtUnsafe
                && actuated.HasActuator && actuated.HasTile == solid && actuated.TileType == TileID.Stone && actuated.WallType == WallID.DirtUnsafe
                && housing.HasTile == solid && housing.TileType == TileID.Stone && housing.WallType == WallID.Stone
                && wired.TileFrameX == 162 && actuated.TileFrameX == 162 && housing.TileFrameX == 162;
        }
        string InfrastructureFrames() => $"wire={Main.tile[cx + 4,cy].TileFrameX}, actuator={Main.tile[cx + 4,cy + 1].TileFrameX}, housing={Main.tile[cx + 4,cy + 2].TileFrameX}";
        try {
            Reset(true); MarkInfrastructure();
            check(GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(cx,cy,8,6,slag,slag,wall,map) > 0,"native unreserved ecological terrain still painted");
            check(Untouched(true),"native ecological paint preserves reserved natural tiles walls and frames " + mismatch);
            check(InfrastructureIntact(true),"native ecological painting preserves unreserved infrastructure: " + InfrastructureFrames());
            Reset(true); MarkInfrastructure(); check(SpiritVeinWorldGenSystem.PaintVein(cx,cy,8,6,map) > 0,"native unreserved shallow vein terrain still painted");
            check(Untouched(true),"native shallow vein paint preserves reserved natural tiles walls and frames");
            check(InfrastructureIntact(true),"native vein painting preserves unreserved infrastructure: " + InfrastructureFrames());
            Reset(false); MarkInfrastructure(); check(GeneratedBiomeWorldGenSystem.PaintCloudEllipse(cx,cy,8,6,cloud,map) > 0,"native clouds still fill unreserved empty sky");
            check(Untouched(false),"native cloud fill preserves reserved empty space walls and frames");
            check(InfrastructureIntact(false),"native cloud painting preserves unreserved infrastructure: " + InfrastructureFrames());
            check(!WorldGenerationProtection.CanChange(cx - 2,cy,map) && WorldGenerationProtection.CanChange(cx - 3,cy,map),"native reservation buffer keeps tile framing away from protected cells");
            Reset(true);
            check(GeneratedBiomeWorldGenSystem.PaintProtectedEllipse(cx,cy,8,6,slag,slag,wall,full) == 0 && Untouched(true),"native fully reserved ecological patch has zero changes");
            check(SpiritVeinWorldGenSystem.PaintVein(cx,cy,8,6,full) == 0 && Untouched(true),"native fully reserved shallow vein has zero changes");
            Reset(false); check(GeneratedBiomeWorldGenSystem.PaintCloudEllipse(cx,cy,8,6,cloud,full) == 0 && Untouched(false),"native fully reserved cloud patch has zero changes");
            check(!WorldGenerationProtection.CanChange(cx,cy,null) && !WorldGenerationProtection.CanChange(-1,cy,map),"native absent protection map and bad coordinates do not authorize writes");
        } finally {
            foreach (var cell in saved) cell.Snapshot.Restore(Main.tile[cell.X,cell.Y]);
        }
    }
}
