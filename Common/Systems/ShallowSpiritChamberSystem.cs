using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Expose a small seam from existing ore; never create additional spirit ore.
public class ShallowSpiritChamberSystem : ModSystem
{
    internal const int Width = 29, Height = 15, FloorRow = 12;
    internal const int SupplyChestOffset = 13;
    internal static readonly int[] OreOffsets = { 3,7,11,17,21,25 };
    internal readonly List<Rectangle> Chambers = new();
    internal const int ConnectorLimit = 16;
    internal readonly Dictionary<Rectangle, int> Spans = new();
    public override void ClearWorld()
    {
        Chambers.Clear();
        Spans.Clear();
    }
    public override void SaveWorldData(TagCompound tag) => tag["shallowSpiritChambers"] = Chambers.ConvertAll(area =>
    {
        var entry = new TagCompound { ["x"] = area.X, ["y"] = area.Y };
        if (Spans.TryGetValue(area, out int span)) entry["connectorSpan"] = span;
        return entry;
    });
    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (TagCompound entry in tag.GetList<TagCompound>("shallowSpiritChambers")) {
            var area = new Rectangle(entry.GetInt("x"),entry.GetInt("y"),Width,Height);
            if (Chambers.Count < 3 && WorldGen.InWorld(area.X,area.Y,12)
                && area.X <= Main.maxTilesX - Width - 12 && area.Y <= Main.maxTilesY - Height - 12
                && !Chambers.Exists(other => other.Intersects(area)))
            {
                Chambers.Add(area);
                int span = entry.GetInt("connectorSpan");
                if (span < -ConnectorLimit || span > ConnectorLimit || System.Math.Abs(span) < 3) continue;
                int outer = span < 0 ? area.Left + span - 2 : area.Right + span + 1;
                if (WorldGen.InWorld(outer, area.Top + FloorRow, 12)) Spans[area] = span;
            }
        }
    }
    internal void Generate(List<Rectangle> regions)
    {
        var searches = new List<Rectangle>();
        foreach (Rectangle source in regions) {
            int minY = (int)Main.worldSurface + 20, maxY = System.Math.Min((int)Main.rockLayer + 80,Main.maxTilesY - 200);
            Rectangle search = Rectangle.Intersect(new Rectangle(source.X - 24,source.Y - 12,source.Width + 48,source.Height + 24),
                new Rectangle(12,minY,Main.maxTilesX - 24,System.Math.Max(0,maxY - minY)));
            searches.Add(search);
        }
        BuildPreferred(searches, GenVars.structures);
        Mod.Logger.Info($"Shallow spirit chambers: {Chambers.Count}/{regions.Count} safely placed.");
    }

    internal void BuildPreferred(List<Rectangle> searches, StructureMap structures)
    {
        ClearWorld();
        var deferred = new List<Rectangle>();
        foreach (Rectangle search in searches)
        {
            if (Chambers.Count == 3) return;
            Rectangle area = FindSite(search, structures);
            if (area.Width == 0 || !TryPlan(area, structures, out int ore, out Rectangle connector, out bool natural))
                continue;
            if (!natural && connector.Width == 0)
            {
                deferred.Add(search);
                continue;
            }
            BuildRegistered(area, structures, ore, connector);
        }

        // Later connected rooms may now protect part of a deferred vein. Re-plan before digging.
        foreach (Rectangle search in deferred)
        {
            if (Chambers.Count == 3) break;
            Rectangle area = FindSite(search, structures);
            if (area.Width > 0 && TryPlan(area, structures, out int ore, out Rectangle connector, out _))
                BuildRegistered(area, structures, ore, connector);
        }
    }

    private void BuildRegistered(Rectangle area, StructureMap structures, int ore, Rectangle connector)
    {
        Build(area, structures, ore, connector);
        Chambers.Add(area);
        if (connector.Width > 0)
            Spans[area] = connector.Right == area.Left ? -connector.Width : connector.Width;
    }

    internal bool CanWalkFromCave(Rectangle area, bool left)
    {
        if (!HasOpenEntranceApproach(area, left)) return false;
        int floor = area.Top + FloorRow;
        Spans.TryGetValue(area, out int span);
        int distance = (left ? span < 0 : span > 0) ? System.Math.Abs(span) : 0;
        int edge = left ? area.Left - distance : area.Right + distance;
        int exit = left ? edge - 1 : edge;
        var path = new Rectangle(left ? edge : area.Right, floor - 4, distance, 5);
        if (!WorldGen.InWorld(exit + (left ? -1 : 1), floor, 12)
            || !WorldGenerationAccess.HasDryCavity(exit, floor - 2, area, path)) return false;
        // Ignore the opposite approach when locating the start of this sweep.
        return WorldGenerationAccess.CanWalkFromEdge(edge, left, area.Center.X, floor);
    }

    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12
            || !OreSeamIntact(area)) return -1;

        // Between the two central ore pockets so every exposed ore remains mineable.
        int index = StructureSupplyChest.TryPlace(area.Left + SupplyChestOffset, area.Top + FloorRow,
            ModContent.TileType<SpiritMossTile>());
        if (index < 0) return -1;
        Item[] supplies = Main.chest[index].item;
        supplies[0] = new Item(ItemID.Torch, 12);
        supplies[1] = new Item(ItemID.Rope, 25);
        supplies[2] = new Item(ItemID.MiningPotion);
        return index;
    }

    internal static Rectangle FindSite(Rectangle search, StructureMap structures)
    {
        Rectangle fallback = default;
        Rectangle connected = default;
        // Keep existing connected sites stable. A cave floor can lie between sampled rows.
        for (int stride = 2; stride >= 1 && connected.Width == 0; stride--)
        for (int y = search.Top; y <= search.Bottom - Height; y += stride)
        for (int x = search.Left; x <= search.Right - Width; x += stride)
        {
            if (stride == 1 && ((x - search.Left) | (y - search.Top)) % 2 == 0)
                continue;
            var area = new Rectangle(x, y, Width, Height);
            if (!TryPlan(area, structures, out _, out Rectangle connector, out bool naturalEntrance))
                continue;
            if (naturalEntrance)
                return area;
            if (connector.Width > 0 && connected.Width == 0)
                connected = area;
            if (fallback.Width == 0)
                fallback = area;
        }
        return connected.Width > 0 ? connected : fallback;
    }
    internal static bool IsSolid(int x,int y) => y >= FloorRow || (y < 2 && (x < 5 || x >= Width - 5))
        || ((x == 0 || x == Width - 1) && y >= 2 && y < 8);

    internal static bool HasOpenEntranceApproach(Rectangle area, bool left)
    {
        int floor = area.Top + FloorRow;
        int firstColumn = left ? area.Left - 2 : area.Right - 2;
        if (area.Width != Width || area.Height != Height || !WorldGen.InWorld(firstColumn, floor - 4, 12)
            || !WorldGen.InWorld(firstColumn + 3, floor - 1, 12)) return false;
        for (int x = firstColumn; x < firstColumn + 4; x++)
        for (int y = floor - 4; y < floor; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasTile || tile.LiquidAmount > 0) return false;
        }
        return true;
    }

    internal static bool HasClearEntranceSweep(Rectangle area, bool left)
        => HasOpenEntranceApproach(area, left) && WorldGenerationAccess.HasHorizontalClearance(area, area.Top + FloorRow, left);

    internal static bool TryBuild(Rectangle area,StructureMap structures)
    {
        if (!TryPlan(area, structures, out int originalOre, out Rectangle connector, out _))
            return false;

        Build(area, structures, originalOre, connector);
        return true;
    }

    private static bool TryPlan(Rectangle area, StructureMap structures, out int originalOre, out Rectangle connector,
        out bool naturalEntrance)
    {
        originalOre = 0;
        connector = default;
        naturalEntrance = false;
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.X,area.Y,12)
            || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12) return false;
        int moss = ModContent.TileType<SpiritMossTile>(), ore = ModContent.TileType<SpiritOreTile>();
        var allowed = SectRuinHallSystem.NaturalTiles();
        allowed[ModContent.TileType<SectRuinBrickTile>()] = false;
        allowed[moss] = allowed[ore] = true;
        if (!structures.CanPlace(area,allowed,2)) return false;
        int originalSpirit = 0;
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || (tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType]))) return false;
            if (area.Contains(x,y) && tile.HasTile) {
                if (tile.TileType == ore) originalOre++;
                if (tile.TileType == ore || tile.TileType == moss) originalSpirit++;
            }
        }
        // Six exposed cells plus two complete buried rows: retain every original ore cell or skip.
        if (originalSpirit < 40 || originalOre < 1 || originalOre > OreOffsets.Length + Width * 2) return false;
        naturalEntrance = HasNaturalEntrance(area, left: true) || HasNaturalEntrance(area, left: false);
        if (naturalEntrance)
            return true;

        var exteriorTiles = (bool[])allowed.Clone();
        exteriorTiles[moss] = exteriorTiles[ore] = false;
        connector = WorldGenerationAccess.FindDrySideConnector(area, area.Top + FloorRow, 3, ConnectorLimit,
            structures, allowed, exteriorTiles: exteriorTiles, requireOuterClearance: true);
        return true;
    }

    private static bool HasNaturalEntrance(Rectangle area, bool left)
    {
        int floor = area.Top + FloorRow;
        int first = left ? area.Left - 1 : area.Right;
        int outward = left ? -1 : 1;
        for (int offset = 0; offset < 2; offset++)
        {
            int x = first + offset * outward;
            if (WorldGenerationAccess.GetDryExitDrop(x, floor, outward, 0) != 0)
                return false;
            for (int y = floor - 4; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.LiquidAmount > 0)
                    return false;
            }
        }
        return WorldGenerationAccess.HasDryCavity(first, floor - 2, area, default);
    }

    private static void Build(Rectangle area, StructureMap structures, int originalOre, Rectangle connector)
    {
        int moss = ModContent.TileType<SpiritMossTile>(), ore = ModContent.TileType<SpiritOreTile>();
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.HasTile = IsSolid(x,y);
            if (tile.HasTile) tile.TileType = (ushort)moss;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int i = 0; i < System.Math.Min(originalOre,OreOffsets.Length); i++) {
            Tile tile = Main.tile[area.X + OreOffsets[i],area.Y + FloorRow]; tile.TileType = (ushort)ore;
        }
        int buried = originalOre - System.Math.Min(originalOre,OreOffsets.Length);
        for (int y = FloorRow + 1; y < Height && buried > 0; y++) for (int x = 0; x < Width && buried > 0; x++,buried--) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.TileType = (ushort)ore;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        if (connector.Width > 0)
        {
            WorldGenerationAccess.BuildSideApproach(connector, TileID.Stone);
            structures.AddProtectedStructure(connector, 2);
        }
        structures.AddProtectedStructure(area,2);
    }
    internal static bool OreSeamIntact(Rectangle area)
    {
        int ore = ModContent.TileType<SpiritOreTile>(), moss = ModContent.TileType<SpiritMossTile>(), found = 0; bool end = false;
        foreach (int offset in OreOffsets) {
            Tile tile = Main.tile[area.X + offset,area.Y + FloorRow];
            if (!tile.HasTile || tile.Slope != SlopeType.Solid || tile.IsHalfBlock) return false;
            if (tile.TileType == ore && !end) found++;
            else if (tile.TileType == moss) end = true;
            else return false;
        }
        return found > 0;
    }
}
