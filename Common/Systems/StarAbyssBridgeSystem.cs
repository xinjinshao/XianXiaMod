using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

// A broken crystal crossing above a dry lower landing, not a new damage source.
public class StarAbyssBridgeSystem : ModSystem
{
    internal const int Width = 45, Height = 27, BridgeRow = 15, MembraneOffset = 21;
    internal const int LowerLandingRow = 25, SupplyChestOffset = 15;
    internal const int MaximumExitDrop = 8;
    private const int ConnectorLimit = 24;
    internal readonly List<Rectangle> Bridges = new();
    internal readonly Dictionary<Rectangle, Rectangle> Connectors = new();
    public override void ClearWorld()
    {
        Bridges.Clear();
        Connectors.Clear();
    }
    public override void SaveWorldData(TagCompound tag) => tag["starAbyssBridges"] = Bridges.ConvertAll(area =>
    {
        var entry = new TagCompound { ["x"] = area.X, ["y"] = area.Y };
        if (Connectors.TryGetValue(area, out var path))
            entry["connectorSpan"] = path.Right == area.Left ? -path.Width : path.Width;
        return entry;
    });
    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (TagCompound entry in tag.GetList<TagCompound>("starAbyssBridges")) {
            var area = new Rectangle(entry.GetInt("x"),entry.GetInt("y"),Width,Height);
            if (Bridges.Count >= 3 || !WorldGen.InWorld(area.X, area.Y, 12)
                || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12
                || Bridges.Exists(other => other.Intersects(area)))
                continue;

            Bridges.Add(area);
            int span = entry.GetInt("connectorSpan");
            if (span < -ConnectorLimit || span > ConnectorLimit || System.Math.Abs(span) < 3)
                continue;
            var path = new Rectangle(span < 0 ? area.Left + span : area.Right,
                area.Top + LowerLandingRow - 4, System.Math.Abs(span), 5);
            if (WorldGen.InWorld(path.Left, path.Top, 12) && WorldGen.InWorld(path.Right - 1, path.Bottom - 1, 12))
                Connectors.Add(area, path);
        }
    }
    internal void Generate(List<Rectangle> regions)
    {
        ClearWorld();
        var refusals = new Dictionary<string,int>();
        bool preferRope = ModCompatibilitySystem.CalamityLoaded;
        // Only widen the search when the ordinary pass failed in every source region.
        for (int pass = 0; pass < 2 && Bridges.Count == 0; pass++)
        foreach (Rectangle source in regions) {
            bool fallback = pass == 1;
            if (Bridges.Count >= (fallback ? 1 : 3)) break;
            Rectangle search = BridgeSearchBounds(source, fallback);
            bool built = false;
            for (int y = search.Top; y <= search.Bottom - Height && !built; y += 3)
                for (int x = search.Left; x <= search.Right - Width && !built; x += 3) {
                    var area = new Rectangle(x,y,Width,Height);
                    if (TryBuild(area, GenVars.structures, out var connector, out string reason, preview: true))
                    {
                        bool useRope = false;
                        if (preferRope)
                        {
                            if (TryBuild(area, GenVars.structures, out var rope, out _, preview: true, requireDrop: true) && rope.Width > 0)
                                useRope = true;
                            else
                            {
                                Rectangle ropeSite = PreferConnectedSite(area, BridgeSearchBounds(source, fallback: true),
                                    GenVars.structures, requireDrop: true);
                                useRope = ropeSite != area;
                                area = ropeSite;
                            }
                        }
                        if (!useRope && connector.Width == 0)
                            area = PreferConnectedSite(area, search, GenVars.structures);
                        if (!TryBuild(area, GenVars.structures, out connector, out reason, requireDrop: useRope))
                            continue;
                        Bridges.Add(area);
                        if (connector.Width > 0)
                            Connectors.Add(area, connector);
                        if (useRope && connector.Width > 0)
                            preferRope = false;
                        TryPlaceSupplyChest(area);
                        built = true;
                    }
                    else refusals[reason] = refusals.GetValueOrDefault(reason) + 1;
                }
        }
        Mod.Logger.Info($"Star abyss bridges: {Bridges.Count}/{regions.Count} safely placed.");
        foreach (var refusal in refusals) Mod.Logger.Debug($"Star bridge rejected {refusal.Key}: {refusal.Value}");
    }

    internal static Rectangle BridgeSearchBounds(Rectangle source, bool fallback)
    {
        int horizontal = fallback ? 176 : 80, vertical = fallback ? 88 : 40;
        source.Inflate(horizontal, vertical);
        int rock = (int)Main.rockLayer;
        return Rectangle.Intersect(source, new Rectangle(12, rock, Main.maxTilesX - 24, Main.maxTilesY - 180 - rock));
    }

    internal static Rectangle PreferConnectedSite(Rectangle fallback, Rectangle search, StructureMap structures, bool requireDrop = false)
    {
        foreach (int offsetY in new[] { 0, 6, -6, 12, -12, 18, -18, 24, -24 })
        foreach (int offsetX in new[] { 0, 6, -6, 12, -12, 18, -18, 24, -24 })
        {
            if (offsetX == 0 && offsetY == 0)
                continue;

            var candidate = new Rectangle(fallback.X + offsetX, fallback.Y + offsetY, Width, Height);
            if (search.Contains(candidate) && TryBuild(candidate, structures, out var path, out _, preview: true, requireDrop: requireDrop)
                && path.Width > 0)
                return candidate;
        }
        // A dry cave may be farther from the fallback room or between the local search rows.
        for (int y = search.Top; y <= search.Bottom - Height; y += 3)
        for (int x = search.Left; x <= search.Right - Width; x += 3)
        {
            var candidate = new Rectangle(x, y, Width, Height);
            if (candidate != fallback && TryBuild(candidate, structures, out var path, out _, preview: true, requireDrop: requireDrop)
                && path.Width > 0)
                return candidate;
        }
        return fallback;
    }
    internal static bool IsCrystal(int x,int y)
    {
        bool upperDoor = y >= 11 && y < 15, lowerDoor = y >= 20 && y < 25;
        bool gap = (x >= 8 && x <= 10) || (x >= 34 && x <= 36);
        return y >= LowerLandingRow || (y < 2 && (x < 9 || x >= 36))
            || ((y == 15 || y == 16) && !gap)
            || ((x < 2 || x >= Width - 2) && !upperDoor && !lowerDoor);
    }
    internal static int TryPlaceSupplyChest(Rectangle area)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.Left, area.Top, 12)
            || area.Left > Main.maxTilesX - Width - 12 || area.Top > Main.maxTilesY - Height - 12)
            return -1;

        int index = StructureSupplyChest.TryPlace(area.Left + SupplyChestOffset, area.Top + LowerLandingRow,
            ModContent.TileType<StarAbyssCrystalTile>());
        if (index < 0)
            return -1;

        Item[] supplies = Main.chest[index].item;
        supplies[0] = new Item(ItemID.Rope, 40);
        supplies[1] = new Item(ItemID.Glowstick, 20);
        supplies[2] = new Item(ItemID.RecallPotion, 1);
        return index;
    }
    internal static bool TryBuild(Rectangle area,StructureMap structures) => TryBuild(area, structures, out _, out _);
    internal static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector)
        => TryBuild(area, structures, out connector, out _);
    private static bool TryBuild(Rectangle area, StructureMap structures, out Rectangle connector, out string reason, bool preview = false, bool requireDrop = false)
    {
        connector = default;
        reason = "configuration mode or bounds";
        if (structures == null || Main.netMode == NetmodeID.MultiplayerClient || !ModContent.GetInstance<XianXiaConfig>().EnableWorldGeneration
            || area.Width != Width || area.Height != Height || !WorldGen.InWorld(area.X,area.Y,12)
            || area.X > Main.maxTilesX - Width - 12 || area.Y > Main.maxTilesY - Height - 12) return false;
        int crystal = ModContent.TileType<StarAbyssCrystalTile>();
        var allowed = SectRuinHallSystem.NaturalTiles(); allowed[ModContent.TileType<SectRuinBrickTile>()] = false; allowed[crystal] = true;
        if (!structures.CanPlace(area,allowed,2)) {
            var any = new bool[allowed.Length]; System.Array.Fill(any,true);
            reason = structures.CanPlace(area,any,2) ? "non-natural tile" : "protected structure";
            if (reason == "non-natural tile")
                for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
                    Tile tile = Main.tile[x,y];
                    if (tile.TileType >= allowed.Length || !allowed[tile.TileType]) { reason = $"tile {tile.TileType} active={tile.HasTile}"; return false; }
                }
            return false;
        }
        for (int x = area.Left - 2; x < area.Right + 2; x++) for (int y = area.Top - 2; y < area.Bottom + 2; y++) {
            Tile tile = Main.tile[x,y];
            reason = tile.LiquidAmount > 0 ? "liquid" : "housing wall wiring or occupied tile";
            if (tile.LiquidAmount > 0 || WorldGenerationProtection.HasInfrastructure(tile)
                || (tile.HasTile && (tile.TileType >= allowed.Length || !allowed[tile.TileType]))) return false;
        }
        connector = WorldGenerationAccess.FindDrySideConnector(area, area.Top + LowerLandingRow, 3,
            ConnectorLimit, structures, allowed, MaximumExitDrop, requireOuterClearance: true, requireDrop: requireDrop);
        if (preview)
        {
            reason = "candidate";
            return true;
        }
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) {
            Tile tile = Main.tile[area.X + x,area.Y + y]; tile.HasTile = IsCrystal(x,y);
            if (tile.HasTile) tile.TileType = (ushort)crystal;
            tile.Slope = SlopeType.Solid; tile.IsHalfBlock = false; tile.TileFrameX = tile.TileFrameY = 0;
        }
        for (int x = area.Left; x < area.Right; x++) for (int y = area.Top; y < area.Bottom; y++) WorldGen.SquareTileFrame(x,y);
        if (connector.Width > 0)
        {
            bool left = connector.Right == area.Left;
            int exitX = left ? connector.Left - 1 : connector.Right;
            int floor = connector.Bottom - 1;
            int drop = WorldGenerationAccess.GetDryExitDrop(exitX, floor, left ? -1 : 1, MaximumExitDrop);
            WorldGenerationAccess.BuildSideApproach(connector, crystal);
            if (drop > 0)
            {
                for (int y = floor - 1; y < floor + drop; y++)
                {
                    Tile rope = Main.tile[exitX, y];
                    rope.HasTile = true;
                    rope.TileType = TileID.Rope;
                    rope.Slope = SlopeType.Solid;
                    rope.IsHalfBlock = false;
                    rope.TileFrameX = rope.TileFrameY = 0;
                }
                for (int y = floor - 1; y < floor + drop; y++)
                    WorldGen.SquareTileFrame(exitX, y);
                structures.AddProtectedStructure(new Rectangle(exitX, floor - 1, 1, drop + 1));
            }
            structures.AddProtectedStructure(connector, 2);
        }
        structures.AddProtectedStructure(area,2);
        reason = "placed";
        return true;
    }
    internal static bool HasExitRope(int exitX, int floor, int drop)
    {
        if (drop <= 0)
            return false;

        for (int y = floor - 1; y < floor + drop; y++)
        {
            Tile rope = Main.tile[exitX, y];
            if (!rope.HasTile || rope.TileType != TileID.Rope || rope.IsActuated)
                return false;
        }
        return true;
    }

    internal static bool IsPlannedMembrane(int x,int groundY)
    {
        foreach (Rectangle area in ModContent.GetInstance<StarAbyssBridgeSystem>().Bridges)
            if (x == area.X + MembraneOffset && groundY == area.Y + BridgeRow) return true;
        return false;
    }
    internal static bool MembraneIntact(Rectangle area)
    {
        int type = ModContent.TileType<RiftMembraneTile>();
        for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) {
            Tile tile = Main.tile[area.X + MembraneOffset + dx,area.Y + BridgeRow - 2 + dy];
            if (!tile.HasTile || tile.TileType != type || tile.TileFrameX != dx * 16 || tile.TileFrameY != dy * 16) return false;
        }
        return true;
    }
}
