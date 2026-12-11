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

    private static bool Loaded(int x, int y) => Main.netMode != NetmodeID.MultiplayerClient
        || Main.sectionManager?.TileLoaded(x, y) == true;

    // These footprints are smaller than one section on both axes, so corners cover every intersected section.
    private static bool Loaded(Rectangle area) => Loaded(area.Left, area.Top) && Loaded(area.Right - 1, area.Top)
        && Loaded(area.Left, area.Bottom - 1) && Loaded(area.Right - 1, area.Bottom - 1);

    internal static string Find(Point origin)
    {
        if (!WorldGen.InWorld(origin.X, origin.Y, 1) || !Loaded(origin.X, origin.Y)) return "";
        int best = Radius * Radius + 1;
        string kind = null;
        Point target = default;
        for (int x = Math.Max(2, origin.X - Radius); x <= Math.Min(Main.maxTilesX - 3, origin.X + Radius); x++)
        for (int y = Math.Max(2, origin.Y - Radius); y <= Math.Min(Main.maxTilesY - 4, origin.Y + Radius); y++)
        {
            int dx = x - origin.X, dy = y - origin.Y;
            int distance = dx * dx + dy * dy;
            if (distance >= best || !Loaded(x, y)) continue;
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile || tile.TileType != TileID.Containers || tile.TileFrameX != 0 || tile.TileFrameY != 0)
                continue;
            string candidate = Identify(x, y);
            if (candidate == null) continue;
            best = distance;
            kind = candidate;
            target = new Point(x, y);
        }
        if (kind == null) return "";
        return Language.GetTextValue(Prefix + kind, RelativeLocation(origin, target));
    }

    internal static string RelativeLocation(Point origin, Point target)
    {
        int horizontal = target.X - origin.X, vertical = target.Y - origin.Y;
        string direction = Language.GetTextValue(Prefix + (horizontal < 0 ? "Left" : "Right"), Math.Abs(horizontal));
        string elevation = Language.GetTextValue(Prefix + (vertical < 0 ? "Up" : "Down"), Math.Abs(vertical));
        return horizontal * horizontal + vertical * vertical <= 4 ? Language.GetTextValue(Prefix + "Here")
            : horizontal == 0 ? elevation : vertical == 0 ? direction
            : Language.GetTextValue(Prefix + "Offset", direction, elevation);
    }

    private static string Identify(int x, int y)
    {
        if (!Loaded(new Rectangle(x, y, 2, 3))) return null;
        int support = Main.tile[x, y + 2].TileType;
        for (int dx = 0; dx < 2; dx++)
        {
            Tile ground = Main.tile[x + dx, y + 2];
            if (!ground.HasUnactuatedTile || ground.TileType != support || ground.IsHalfBlock
                || ground.Slope != SlopeType.Solid) return null;
            for (int dy = 0; dy < 2; dy++)
            {
                Tile cell = Main.tile[x + dx, y + dy];
                if (!cell.HasUnactuatedTile || cell.TileType != TileID.Containers
                    || cell.TileFrameX != dx * 18 || cell.TileFrameY != dy * 18) return null;
            }
        }
        bool Locate(int offset, int floorRow, int width, int height, out Rectangle area)
        {
            area = new Rectangle(x - offset, y + 2 - floorRow, width, height);
            return WorldGen.InWorld(area.Left, area.Top, 10) && WorldGen.InWorld(area.Right, area.Bottom, 10) && Loaded(area);
        }
        bool Matches(int column, int row)
        {
            Tile cell = Main.tile[column, row];
            return cell.HasTile && cell.TileType == support;
        }
        if (support == ModContent.TileType<SectRuinBrickTile>()
            && Locate(SectRuinHallSystem.SupplyChestOffset, SectRuinHallSystem.Height - 3,
                SectRuinHallSystem.Width, SectRuinHallSystem.Height, out var hall)
            && Matches(hall.Left, hall.Top + 4) && Matches(hall.Right - 1, hall.Top + 4)
            && Matches(hall.Center.X, hall.Top + 1))
            return "Hall";
        if (support == ModContent.TileType<ThunderCloudTile>()
            && Locate(ThunderCloudShrineSystem.SupplyChestOffset, ThunderCloudShrineSystem.Height - ThunderCloudShrineSystem.FloorDepth,
                ThunderCloudShrineSystem.Width, ThunderCloudShrineSystem.Height, out var shrine)
            && ThunderCloudShrineSystem.StoneIntact(shrine))
            return "Shrine";
        if (support == ModContent.TileType<FallenHeavenJadeTile>()
            && Locate(FallenHeavenCourtSystem.SupplyChestOffset, FallenHeavenCourtSystem.Height - FallenHeavenCourtSystem.FloorDepth,
                FallenHeavenCourtSystem.Width, FallenHeavenCourtSystem.Height, out var court)
            && (FallenHeavenCourtSystem.ObjectIntact(court, false) || FallenHeavenCourtSystem.ObjectIntact(court, true)))
            return "Court";
        if (support == ModContent.TileType<StarAbyssCrystalTile>()
            && Locate(StarAbyssBridgeSystem.SupplyChestOffset, StarAbyssBridgeSystem.LowerLandingRow,
                StarAbyssBridgeSystem.Width, StarAbyssBridgeSystem.Height, out var bridge)
            && StarAbyssBridgeSystem.MembraneIntact(bridge))
            return "Bridge";
        if (support == ModContent.TileType<MoonboneTile>()
            && Locate(MoonboneTerraceSystem.SupplyChestOffset, MoonboneTerraceSystem.FloorRow,
                MoonboneTerraceSystem.Width, MoonboneTerraceSystem.Height, out var terrace)
            && Matches(terrace.Left + 2, terrace.Top + 5) && Matches(terrace.Right - 3, terrace.Top + 5)
            && Matches(terrace.Center.X, terrace.Top + 15))
            return "Terrace";
        if (support == ModContent.TileType<GreenwoodSoilTile>()
            && Locate(GreenwoodGardenSystem.SupplyChestOffset, GreenwoodGardenSystem.Height - GreenwoodGardenSystem.SoilDepth,
                GreenwoodGardenSystem.Width, GreenwoodGardenSystem.Height, out var garden)
            && GreenwoodGardenSystem.ShelterIntact(garden)) return "Garden";
        if (support == ModContent.TileType<FurnaceSlagTile>()
            && Locate(FurnaceWorkshopSystem.SupplyChestOffset, FurnaceWorkshopSystem.Height - 4,
                FurnaceWorkshopSystem.Width, FurnaceWorkshopSystem.Height, out var room)
            && FurnaceWorkshopSystem.StationsIntact(room)) return "Workshop";
        if (support == ModContent.TileType<SpiritMossTile>()
            && Locate(ShallowSpiritChamberSystem.SupplyChestOffset, ShallowSpiritChamberSystem.FloorRow,
                ShallowSpiritChamberSystem.Width, ShallowSpiritChamberSystem.Height, out var chamber))
        {
            // The seam is meant to be mined. Identify the room by its two moss shoulders instead.
            for (int i = 0; i < 5; i++)
            {
                Tile west = Main.tile[chamber.Left + i, chamber.Top + 1];
                Tile east = Main.tile[chamber.Right - 1 - i, chamber.Top + 1];
                if (!west.HasTile || !east.HasTile || west.TileType != support || east.TileType != support)
                    return null;
            }
            return "Chamber";
        }
        return null;
    }
}
