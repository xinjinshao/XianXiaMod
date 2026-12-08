using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Raised lunar landing with two-step shoulders and broken overhead ribs in new worlds.
public class MoonboneTerraceSystem : ModSystem
{
    internal const int Width = 47, Height = 23, FloorRow = 19, SupplyChestOffset = 40;
    private const int LandingWidth = 2, ProtectionPadding = LandingWidth + 1, ConnectorLimit = 24;
    internal readonly List<Rectangle> Terraces = new();
    internal readonly Dictionary<Rectangle, Rectangle> Connectors = new();

    public override void ClearWorld()
    {
        Terraces.Clear();
        Connectors.Clear();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag["moonboneTerraces"] = Terraces.ConvertAll(area =>
        {
            var entry = new TagCompound { ["x"] = area.X, ["y"] = area.Y };
            if (Connectors.TryGetValue(area, out var path))
                entry["connectorSpan"] = path.Right == area.Left ? -path.Width : path.Width;
            return entry;
        });
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (TagCompound entry in tag.GetList<TagCompound>("moonboneTerraces"))
        {
            var area = new Rectangle(entry.GetInt("x"), entry.GetInt("y"), Width, Height);
            if (Terraces.Count >= 2 || !WorldGen.InWorld(area.X, area.Y, 12)
                || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12
                || Terraces.Exists(other => other.Intersects(area)))
                continue;

            Terraces.Add(area);
            int span = entry.GetInt("connectorSpan");
            if (span < -ConnectorLimit || span > ConnectorLimit || System.Math.Abs(span) <= LandingWidth)
                continue;

            var path = new Rectangle(span < 0 ? area.Left + span : area.Right,
                area.Top + FloorRow - 4, System.Math.Abs(span), 5);
            if (WorldGen.InWorld(path.Left, path.Top, 12) && WorldGen.InWorld(path.Right - 1, path.Bottom - 1, 12))
                Connectors.Add(area, path);
        }
    }

    internal void Generate(List<Rectangle> regions)
    {
        ClearWorld();
        const int localMargin = 80, fallbackMargin = 200;
        var refusals = new Dictionary<string, int>();
        var missed = new List<Rectangle>();
        var cavern = new Rectangle(12, (int)Main.rockLayer, Main.maxTilesX - 24,
            Main.maxTilesY - 180 - (int)Main.rockLayer);

        Rectangle SearchBounds(Rectangle source, int margin)
        {
            source.Inflate(margin, margin);
            return Rectangle.Intersect(source, cavern);
        }

        bool TryPlace(Rectangle search, Rectangle alreadySearched)
        {
            for (int y = search.Top; y <= search.Bottom - Height; y += 3)
            for (int x = search.Left; x <= search.Right - Width; x += 3)
            {
                var area = new Rectangle(x, y, Width, Height);
                if (alreadySearched.Contains(area)) continue;
                if (!TryBuild(area, GenVars.structures, out var connector, out string reason))
                {
                    refusals[reason] = refusals.GetValueOrDefault(reason) + 1;
                    continue;
                }

                Terraces.Add(area);
                if (connector.Width > 0)
                    Connectors.Add(area, connector);
                TryPlaceSupplyChest(area);
                return true;
            }
            return false;
        }

        foreach (Rectangle source in regions)
        {
            if (Terraces.Count == 2) break;
            if (!TryPlace(SearchBounds(source, localMargin), Rectangle.Empty))
                missed.Add(source);
        }
        foreach (Rectangle source in missed)
        {
            if (Terraces.Count == 2) break;
            TryPlace(SearchBounds(source, fallbackMargin), SearchBounds(source, localMargin));
        }
        Mod.Logger.Info($"Moonbone terraces: {Terraces.Count}/{regions.Count} safely placed.");
        foreach (var refusal in refusals) Mod.Logger.Debug($"Moonbone terrace rejected {refusal.Key}: {refusal.Value}");
    }
    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12)
            return -1;

        int x = area.Left + SupplyChestOffset, floor = area.Top + FloorRow;
        if (Chest.FindChest(x, floor - 2) >= 0)
            return -1;

        for (int column = x; column < x + 2; column++)
        {
            Tile support = Main.tile[column, floor];
            if (!support.HasTile || support.TileType != ModContent.TileType<MoonboneTile>()
                || support.IsHalfBlock || support.Slope != SlopeType.Solid || WorldGenerationProtection.HasInfrastructure(support)
                || support.LiquidAmount > 0)
                return -1;

            for (int row = floor - 2; row < floor; row++)
            {
                Tile cell = Main.tile[column, row];
                if (cell.HasTile || cell.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(cell))
                    return -1;
            }
        }

        int index = WorldGen.PlaceChest(x, floor - 1, TileID.Containers, false, 0);
        if (index < 0)
            return -1;

        Item[] supplies = Main.chest[index].item;
        supplies[0] = new Item(ItemID.RecallPotion, 2);
        supplies[1] = new Item(ItemID.Glowstick, 12);
        supplies[2] = new Item(ItemID.Rope, 30);
        return index;
    }

    internal static bool IsBone(int x, int y) => IsLegacyBone(x, y)
        || (y == 18 && (x is 11 or 12 or 34 or 35))
        || (y == 16 && (x is 15 or 16 or 30 or 31));

    internal static bool IsLegacyBone(int x,int y) => y >= FloorRow
        || (x >= 17 && x <= 29 && y >= 15)
        || (x >= 13 && x <= 33 && y >= 17)
        || (y < 2 && (x < 10 || x >= 37))
        || (y >= 2 && y <= 6 && ((x >= 2 && x <= 3) || (x >= 43 && x <= 44)));

    internal static bool TryBuild(Rectangle area,StructureMap structures) => TryBuild(area, structures, out _, out _);
    internal static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector)
        => TryBuild(area, structures, out connector, out _);
    private static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector, out string reason)
    {
        connector = default;
        reason = "configuration mode or bounds";
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.X,area.Y,12)
            || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12) return false;
        int bone = ModContent.TileType<MoonboneTile>();
        var allowed = SectRuinHallSystem.NaturalTiles(); allowed[ModContent.TileType<SectRuinBrickTile>()] = false; allowed[bone] = true;
        if (!structures.CanPlace(area,allowed,ProtectionPadding)) {
            var any = new bool[allowed.Length]; System.Array.Fill(any,true);
            reason = structures.CanPlace(area,any,ProtectionPadding) ? "non-natural tile" : "protected structure";
            if (reason == "non-natural tile")
                for (int x = area.Left - ProtectionPadding; x < area.Right + ProtectionPadding; x++) for (int y = area.Top - ProtectionPadding; y < area.Bottom + ProtectionPadding; y++) {
                    Tile tile = Main.tile[x,y];
                    if (tile.TileType >= allowed.Length || !allowed[tile.TileType]) { reason = $"tile {tile.TileType} active={tile.HasTile}"; return false; }
                }
            return false;
        }
        for (int x = area.Left - ProtectionPadding; x < area.Right + ProtectionPadding; x++) for (int y = area.Top - ProtectionPadding; y < area.Bottom + ProtectionPadding; y++) {
            Tile tile = Main.tile[x,y]; reason = tile.LiquidAmount > 0 ? "liquid" : "housing wall wiring or occupied tile";
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || (tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType]))) return false;
        }
        connector = FindConnector(area, structures, allowed);
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.HasTile = IsBone(x,y);
            if (tile.HasTile) tile.TileType = (ushort)bone;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        int leftWidth = connector.Right == area.Left ? connector.Width : LandingWidth;
        int rightWidth = connector.Left == area.Right ? connector.Width : LandingWidth;
        BuildApproach(area.Left - leftWidth, leftWidth, area.Top + FloorRow, bone);
        BuildApproach(area.Right, rightWidth, area.Top + FloorRow, bone);
        if (connector.Width > 0)
            structures.AddProtectedStructure(connector, 2);
        structures.AddProtectedStructure(area,ProtectionPadding); reason = "placed";
        return true;
    }

    private static Rectangle FindConnector(Rectangle area, StructureMap structures, bool[] allowed)
    {
        int floor = area.Top + FloorRow;
        for (int width = LandingWidth + 1; width <= ConnectorLimit; width++)
        foreach (bool left in new[] { true, false })
        {
            int entrance = left ? area.Left : area.Right;
            int exit = entrance + (left ? -width - 1 : width);
            if (!WorldGen.InWorld(exit, floor - 4, 14) || !WorldGen.InWorld(exit, floor, 14))
                continue;

            var path = new Rectangle(left ? exit + 1 : entrance, floor - 4, width, 5);
            Tile support = Main.tile[exit, floor];
            if (!support.HasTile || !Main.tileSolid[support.TileType] || Main.tileSolidTop[support.TileType]
                || support.IsActuated || support.IsHalfBlock || support.Slope != SlopeType.Solid || support.LiquidAmount > 0)
                continue;

            bool safe = structures.CanPlace(path, allowed, 2);
            for (int y = floor - 4; y < floor && safe; y++)
                safe = !Main.tile[exit, y].HasTile && Main.tile[exit, y].LiquidAmount == 0;
            for (int x = path.Left - 2; x < path.Right + 2 && safe; x++)
            for (int y = path.Top - 2; y < path.Bottom + 2 && safe; y++)
            {
                Tile tile = Main.tile[x, y];
                safe = tile.LiquidAmount == 0 && !WorldGenerationProtection.HasInfrastructure(tile)
                    && (!tile.HasTile || (tile.TileType < allowed.Length && allowed[tile.TileType]));
            }
            if (safe && WorldGenerationAccess.HasDryCavity(exit, floor - 2, area, path))
                return path;
        }
        return default;
    }

    private static void BuildApproach(int left, int width, int floor, int bone)
    {
        const int headroom = 4;
        for (int x = left; x < left + width; x++)
        for (int y = floor - headroom; y <= floor; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.HasTile = y == floor;
            if (tile.HasTile)
                tile.TileType = (ushort)bone;
            tile.Slope = SlopeType.Solid;
            tile.IsHalfBlock = false;
            tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = left; x < left + width; x++)
        for (int y = floor - headroom; y <= floor; y++)
            WorldGen.SquareTileFrame(x, y);
    }
}
