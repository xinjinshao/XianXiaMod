using Terraria;
using Terraria.ID;

namespace XianXia.Common.Systems;

internal static class StructureSupplyChest
{
    internal static int TryPlace(int x, int floor, int supportType)
    {
        if (Chest.FindChest(x, floor - 2) >= 0)
            return -1;

        for (int column = x; column < x + 2; column++)
        {
            Tile support = Main.tile[column, floor];
            if (!support.HasTile || support.TileType != supportType || support.IsHalfBlock
                || support.Slope != SlopeType.Solid || WorldGenerationProtection.HasInfrastructure(support)
                || support.LiquidAmount > 0)
                return -1;

            for (int row = floor - 2; row < floor; row++)
            {
                Tile cell = Main.tile[column, row];
                if (cell.HasTile || cell.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(cell))
                    return -1;
            }
        }

        return WorldGen.PlaceChest(x, floor - 1, TileID.Containers, false, 0);
    }
}
