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
        // Neighbor framing can also reframe an adjacent tile as its merge state changes.
        const int infrastructurePadding = 2;
        for (int offsetX = -infrastructurePadding; offsetX <= infrastructurePadding; offsetX++)
        for (int offsetY = -infrastructurePadding; offsetY <= infrastructurePadding; offsetY++)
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
