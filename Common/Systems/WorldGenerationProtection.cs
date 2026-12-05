using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
namespace XianXia.Common.Systems;

internal static class WorldGenerationProtection
{
    private static bool[] allTypes;
    // Callers still validate their own terrain and occupancy.
    // The one-tile buffer also keeps SquareTileFrame away from reserved structure cells.
    internal static bool CanChange(int x, int y, StructureMap structures)
    {
        if (structures == null || !WorldGen.InWorld(x,y,10)) return false;
        // SquareTileFrame also rewrites neighboring tiles. Protect their infrastructure
        // even when it was not registered in the structure map.
        for (int offsetX = -1; offsetX <= 1; offsetX++)
        for (int offsetY = -1; offsetY <= 1; offsetY++)
            if (HasInfrastructure(Main.tile[x + offsetX, y + offsetY])) return false;
        if (allTypes == null || allTypes.Length != TileLoader.TileCount) {
            allTypes = new bool[TileLoader.TileCount]; Array.Fill(allTypes,true);
        }
        return structures.CanPlace(new Rectangle(x,y,1,1),allTypes,1);
    }

    internal static bool HasInfrastructure(Tile tile) =>
        Main.wallHouse[tile.WallType] || tile.HasActuator || tile.IsActuated
        || tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire;
}
