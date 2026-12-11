using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Read only loaded tile frames. Multiplayer clients need neither chest contents nor worldgen registries.
internal static class NearbySupplyGuide
{
    internal const int Radius = 48;
    private const string Prefix = "Mods.XianXia.Items.SectLedger.Guidance.Supply";

    internal static string Find(Point origin)
    {
        if (!WorldGen.InWorld(origin.X, origin.Y, 1)) return "";
        int best = Radius * Radius + 1;
        string kind = null;
        Point target = default;
        for (int x = Math.Max(2, origin.X - Radius); x <= Math.Min(Main.maxTilesX - 3, origin.X + Radius); x++)
        for (int y = Math.Max(2, origin.Y - Radius); y <= Math.Min(Main.maxTilesY - 4, origin.Y + Radius); y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile || tile.TileType != TileID.Containers || tile.TileFrameX != 0 || tile.TileFrameY != 0)
                continue;
            int dx = x - origin.X, dy = y - origin.Y;
            int distance = dx * dx + dy * dy;
            if (distance >= best) continue;
            string candidate = Identify(x, y);
            if (candidate == null) continue;
            best = distance;
            kind = candidate;
            target = new Point(x, y);
        }
        if (kind == null) return "";
        int horizontal = target.X - origin.X, vertical = target.Y - origin.Y;
        string direction = Language.GetTextValue(Prefix + (horizontal < 0 ? "Left" : "Right"), Math.Abs(horizontal));
        string elevation = Language.GetTextValue(Prefix + (vertical < 0 ? "Up" : "Down"), Math.Abs(vertical));
        string location = best <= 4 ? Language.GetTextValue(Prefix + "Here")
            : horizontal == 0 ? elevation : vertical == 0 ? direction
            : Language.GetTextValue(Prefix + "Offset", direction, elevation);
        return Language.GetTextValue(Prefix + kind, location);
    }

    private static string Identify(int x, int y)
    {
        int support = Main.tile[x, y + 2].TileType;
        for (int dx = 0; dx < 2; dx++)
        {
            Tile ground = Main.tile[x + dx, y + 2];
            if (!ground.HasTile || ground.TileType != support) return null;
            for (int dy = 0; dy < 2; dy++)
            {
                Tile cell = Main.tile[x + dx, y + dy];
                if (!cell.HasTile || cell.TileType != TileID.Containers
                    || cell.TileFrameX != dx * 18 || cell.TileFrameY != dy * 18) return null;
            }
        }
        if (support == ModContent.TileType<GreenwoodSoilTile>())
        {
            var garden = new Rectangle(x - GreenwoodGardenSystem.SupplyChestOffset,
                y + 2 + GreenwoodGardenSystem.SoilDepth - GreenwoodGardenSystem.Height,
                GreenwoodGardenSystem.Width, GreenwoodGardenSystem.Height);
            if (GreenwoodGardenSystem.ShelterIntact(garden)) return "Garden";
        }
        if (support == ModContent.TileType<FurnaceSlagTile>())
        {
            var room = new Rectangle(x - FurnaceWorkshopSystem.SupplyChestOffset,
                y + 6 - FurnaceWorkshopSystem.Height, FurnaceWorkshopSystem.Width, FurnaceWorkshopSystem.Height);
            if (WorldGen.InWorld(room.Left, room.Top, 10) && WorldGen.InWorld(room.Right, room.Bottom, 10)
                && FurnaceWorkshopSystem.StationsIntact(room)) return "Workshop";
        }
        if (support == ModContent.TileType<SpiritMossTile>())
        {
            var chamber = new Rectangle(x - ShallowSpiritChamberSystem.SupplyChestOffset,
                y + 2 - ShallowSpiritChamberSystem.FloorRow, ShallowSpiritChamberSystem.Width, ShallowSpiritChamberSystem.Height);
            // The seam is meant to be mined. Identify the room by its two moss shoulders instead.
            if (WorldGen.InWorld(chamber.Left, chamber.Top, 10) && WorldGen.InWorld(chamber.Right, chamber.Bottom, 10))
            {
                for (int i = 0; i < 5; i++)
                {
                    Tile west = Main.tile[chamber.Left + i, chamber.Top + 1];
                    Tile east = Main.tile[chamber.Right - 1 - i, chamber.Top + 1];
                    if (!west.HasTile || !east.HasTile || west.TileType != support || east.TileType != support)
                        return null;
                }
                return "Chamber";
            }
        }
        return null;
    }
}
