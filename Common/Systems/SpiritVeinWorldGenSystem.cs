using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public class SpiritVeinWorldGenSystem : ModSystem
{
    internal const string GenerationPassName = "XianXia Shallow Spirit Veins";
    internal readonly List<Rectangle> Regions = new();
    public override void ClearWorld() => Regions.Clear();
    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        if (!ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration)
        {
            return;
        }

        int index = tasks.FindIndex(pass => pass.Name == "Shinies");
        if (index == -1)
        {
            return;
        }

        tasks.Insert(index + 1, new PassLegacy(GenerationPassName, GenerateShallowSpiritVeins));
    }

    private void GenerateShallowSpiritVeins(GenerationProgress progress, GameConfiguration configuration)
    {
        Regions.Clear();
        progress.Message = Language.GetTextValue("Mods.XianXia.WorldGeneration.ShallowSpiritVeins");
        int patches = Main.maxTilesX / 220;
        for (int i = 0; i < patches; i++)
        {
            progress.Set((double)i / patches);
            int x = WorldGen.genRand.Next(120, Main.maxTilesX - 120);
            int y = WorldGen.genRand.Next((int)Main.worldSurface, (int)Main.rockLayer);
            int radiusX = WorldGen.genRand.Next(10, 24);
            int radiusY = WorldGen.genRand.Next(7, 16);

            if (PaintVein(x,y,radiusX,radiusY,GenVars.structures) > 0)
                Regions.Add(new Rectangle(x - radiusX,y - radiusY,radiusX * 2 + 1,radiusY * 2 + 1));
        }
        progress.Set(1d);
    }

    internal static int PaintVein(int x,int y,int radiusX,int radiusY,StructureMap structures)
    {
        int painted = 0;
        for (int tx = x - radiusX; tx <= x + radiusX; tx++) for (int ty = y - radiusY; ty <= y + radiusY; ty++) {
            if (!WorldGen.InWorld(tx,ty,10)) continue;
            float nx = (tx - x) / (float)radiusX, ny = (ty - y) / (float)radiusY;
            if (nx * nx + ny * ny > 1f || !Main.tile[tx,ty].HasTile) continue;
            ushort type = WorldGen.genRand.NextBool(4) ? (ushort)ModContent.TileType<SpiritOreTile>() : (ushort)ModContent.TileType<SpiritMossTile>();
            Tile tile = Main.tile[tx,ty];
            if ((tile.TileType == TileID.Stone || tile.TileType == TileID.Dirt || tile.TileType == TileID.ClayBlock)
                && WorldGenerationProtection.CanChange(tx,ty,structures)) {
                tile.TileType = type; painted++; WorldGen.SquareTileFrame(tx,ty);
            }
        }
        return painted;
    }
}
