using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// Ruined exploration courts on final new-world terrain; saved descriptions never repair tiles.
public class FallenHeavenCourtSystem : ModSystem
{
    internal const int Width = 49, Height = 23, FloorDepth = 3, TabletOffset = 10, PillarOffset = 35, SupplyChestOffset = 21;
    private const int ConnectorLimit = 24;
    private const int SiteSearchStep = 3;
    internal readonly List<Rectangle> Courts = new();
    internal readonly Dictionary<Rectangle, Rectangle> Connectors = new();
    public override void ClearWorld()
    {
        Courts.Clear();
        Connectors.Clear();
    }
    public override void SaveWorldData(TagCompound tag) => tag["fallenHeavenCourts"] = Courts.ConvertAll(area =>
    {
        var entry = new TagCompound { ["x"] = area.X, ["y"] = area.Y };
        if (Connectors.TryGetValue(area, out var path))
            entry["connectorSpan"] = path.Right == area.Left ? -path.Width : path.Width;
        return entry;
    });
    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (TagCompound entry in tag.GetList<TagCompound>("fallenHeavenCourts")) {
            var area = new Rectangle(entry.GetInt("x"),entry.GetInt("y"),Width,Height);
            if (Courts.Count < 2 && WorldGen.InWorld(area.X,area.Y,12)
                && area.X <= Main.maxTilesX - Width - 12 && area.Y <= Main.maxTilesY - Height - 12
                && !Courts.Exists(other => other.Intersects(area)))
            {
                Courts.Add(area);
                int span = entry.GetInt("connectorSpan");
                if (span < -ConnectorLimit || span > ConnectorLimit || System.Math.Abs(span) < 3)
                    continue;
                var path = new Rectangle(span < 0 ? area.Left + span : area.Right, area.Bottom - FloorDepth - 4, System.Math.Abs(span), 5);
                if (WorldGen.InWorld(path.Left, path.Top, 12) && WorldGen.InWorld(path.Right - 1, path.Bottom - 1, 12))
                    Connectors.Add(area, path);
            }
        }
    }
    internal void Generate(List<Rectangle> regions)
    {
        ClearWorld();
        var refusals = new Dictionary<string, int>();
        var cavern = new Rectangle(12, (int)Main.rockLayer, Main.maxTilesX - 24,
            Main.maxTilesY - 200 - (int)Main.rockLayer);

        bool TryPlace(Rectangle search, Rectangle searched)
        {
            for (int y = search.Top; y <= search.Bottom - Height; y += SiteSearchStep)
            for (int x = search.Left; x <= search.Right - Width; x += SiteSearchStep)
            {
                var area = new Rectangle(x, y, Width, Height);
                if (searched.Contains(area)) continue;
                if (!TryBuild(area, GenVars.structures, out var connector, out string reason, preview: true))
                {
                    refusals[reason] = refusals.GetValueOrDefault(reason) + 1;
                    continue;
                }
                if (connector.Width == 0)
                    area = PreferConnectedSite(area, search, GenVars.structures);
                if (!TryBuild(area, GenVars.structures, out connector, out _))
                    continue;
                Courts.Add(area);
                if (connector.Width > 0)
                    Connectors.Add(area, connector);
                TryPlaceSupplyChest(area);
                return true;
            }
            return false;
        }

        foreach (Rectangle source in regions)
        {
            if (Courts.Count == 2) break;
            Rectangle local = source;
            local.Inflate(80, 40);
            local = Rectangle.Intersect(local, cavern);
            if (TryPlace(local, Rectangle.Empty)) continue;
            Rectangle expanded = source;
            expanded.Inflate(160, 100);
            TryPlace(Rectangle.Intersect(expanded, cavern), local);
        }
        Mod.Logger.Info($"Fallen heaven courts: {Courts.Count}/{regions.Count} safely placed.");
        foreach (var refusal in refusals) Mod.Logger.Debug($"Heaven court rejected {refusal.Key}: {refusal.Value}");
    }

    internal static Rectangle PreferConnectedSite(Rectangle fallback, Rectangle search, StructureMap structures)
    {
        int[] offsets = [0, 6, -6, 12, -12, 18, -18, 24, -24];
        foreach (int offsetY in offsets)
        foreach (int offsetX in offsets)
        {
            if (offsetX == 0 && offsetY == 0) continue;
            var candidate = new Rectangle(fallback.X + offsetX, fallback.Y + offsetY, Width, Height);
            if (search.Contains(candidate) && TryBuild(candidate, structures, out var path, out _, preview: true) && path.Width > 0)
                return candidate;
        }
        for (int y = search.Top; y <= search.Bottom - Height; y += SiteSearchStep)
        for (int x = search.Left; x <= search.Right - Width; x += SiteSearchStep)
        {
            var candidate = new Rectangle(x, y, Width, Height);
            if (candidate != fallback && TryBuild(candidate, structures, out var path, out _, preview: true) && path.Width > 0)
                return candidate;
        }
        return fallback;
    }
    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12)
            return -1;

        int index = StructureSupplyChest.TryPlace(area.Left + SupplyChestOffset, area.Bottom - FloorDepth,
            ModContent.TileType<FallenHeavenJadeTile>());
        if (index < 0)
            return -1;

        Item[] supplies = Main.chest[index].item;
        supplies[0] = new Item(ItemID.HunterPotion, 2);
        supplies[1] = new Item(ItemID.Torch, 20);
        supplies[2] = new Item(ItemID.RecallPotion, 2);
        return index;
    }
    internal static bool IsJade(int x,int y) => y >= Height - FloorDepth
        || (y < 2 && (x < 12 || x >= Width - 12))
        || ((x < 2 || x >= Width - 2) && y < Height - 8);

    internal static bool TryBuild(Rectangle area, StructureMap structures) => TryBuild(area, structures, out _);
    internal static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector) =>
        TryBuild(area, structures, out connector, out _);
    private static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector, out string reason, bool preview = false)
    {
        connector = default;
        reason = "configuration mode or bounds";
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.X,area.Y,12)
            || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12) return false;
        int jade = ModContent.TileType<FallenHeavenJadeTile>();
        var allowed = SectRuinHallSystem.NaturalTiles(); allowed[ModContent.TileType<SectRuinBrickTile>()] = false; allowed[jade] = true;
        if (!structures.CanPlace(area,allowed,2)) {
            var any = new bool[allowed.Length]; System.Array.Fill(any,true);
            reason = structures.CanPlace(area,any,2) ? "non-natural tile" : "protected structure";
            if (reason == "non-natural tile")
                for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
                    Tile tile = Main.tile[x,y];
                    if (tile.TileType >= allowed.Length || !allowed[tile.TileType]) {
                        reason = $"tile {tile.TileType} active={tile.HasTile}";
                        return false;
                    }
                }
            return false;
        }
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            reason = tile.LiquidAmount > 0 ? "liquid" : "housing wall wiring or occupied tile";
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || (tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType]))) return false;
        }
        connector = WorldGenerationAccess.FindDrySideConnector(area, area.Bottom - FloorDepth, 3,
            ConnectorLimit, structures, allowed, requireOuterClearance: true);
        if (preview) return true;
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.HasTile = IsJade(x,y);
            if (tile.HasTile) tile.TileType = (ushort)jade;
            tile.IsHalfBlock = false; tile.Slope = SlopeType.Solid; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        if (connector.Width > 0)
        {
            WorldGenerationAccess.BuildSideApproach(connector, jade);
            structures.AddProtectedStructure(connector, 2);
        }
        structures.AddProtectedStructure(area,2);
        reason = "placed";
        return true;
    }
    internal static bool IsPlannedObject(int tileType,int height,int x,int groundY)
    {
        int offset = tileType == ModContent.TileType<BrokenHeavenTabletTile>() && height == 4 ? TabletOffset
            : tileType == ModContent.TileType<ArchiveLightPillarTile>() && height == 6 ? PillarOffset : -1;
        if (offset < 0) return false;
        foreach (Rectangle area in ModContent.GetInstance<FallenHeavenCourtSystem>().Courts)
            if (x == area.X + offset && groundY == area.Bottom - FloorDepth) return true;
        return false;
    }
    internal static bool ObjectIntact(Rectangle area,bool pillar)
    {
        int height = pillar ? 6 : 4, offset = pillar ? PillarOffset : TabletOffset;
        int type = pillar ? ModContent.TileType<ArchiveLightPillarTile>() : ModContent.TileType<BrokenHeavenTabletTile>();
        int top = area.Bottom - FloorDepth - height;
        for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < height; dy++) {
            Tile tile = Main.tile[area.X + offset + dx,top + dy];
            if (!tile.HasTile || tile.TileType != type || tile.TileFrameX != dx * 16 || tile.TileFrameY != dy * 16) return false;
        }
        return true;
    }
}
