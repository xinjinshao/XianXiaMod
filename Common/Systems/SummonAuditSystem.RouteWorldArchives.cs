using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.IO;
using Terraria.ModLoader;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void SaveRouteWorldArchive(Action<bool, string> check, DownedBossSystem.EndgameRoute route)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "RouteWorlds");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, route + ".wld");
        if (File.Exists(path)) return;

        WorldFileData original = Main.ActiveWorldFileData;
        var archive = new WorldFileData(path, false)
        {
            Metadata = FileMetadata.FromCurrentSettings(FileType.World),
            Name = original.Name,
            UniqueId = original.UniqueId,
            CreationTime = original.CreationTime,
            WorldGeneratorVersion = original.WorldGeneratorVersion,
            GameMode = Main.GameMode,
        };
        archive.SetWorldSize(Main.maxTilesX, Main.maxTilesY);
        archive.SetSeed(original.SeedText);
        try
        {
            Main.ActiveWorldFileData = archive;
            WorldFile.SaveWorld(false);
        }
        finally
        {
            Main.ActiveWorldFileData = original;
        }
        check(new FileInfo(path).Length > 0 && new FileInfo(Path.ChangeExtension(path, ".twld")).Length > 0,
            $"native {route} choice writes both world archive files");
    }

    private static void AuditReloadedRouteWorld(Action<bool, string> check)
    {
        string requested = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_ROUTE");
        check(Enum.TryParse(requested, out DownedBossSystem.EndgameRoute expected)
            && Enum.IsDefined(expected) && expected != DownedBossSystem.EndgameRoute.None,
            "expected saved endgame route is valid");
        check(DownedBossSystem.ChosenRoute == expected, $"native world file reload restores {expected}");
        check(DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"), "native world file reload retains the Core defeat");
        AuditReloadedRouteAltar(check);
        var other = expected == DownedBossSystem.EndgameRoute.RebuildHeaven
            ? DownedBossSystem.EndgameRoute.SeverHeaven : DownedBossSystem.EndgameRoute.RebuildHeaven;
        check(!DownedBossSystem.TryChooseRoute(other) && DownedBossSystem.ChosenRoute == expected,
            "native reloaded world refuses replacing its committed route");
    }

    private static void AuditReloadedRouteAltar(Action<bool, string> check)
    {
        int type = ModContent.TileType<DaoSeveringAltarTile>();
        const int width = 5, height = 3;
        var anchors = new List<Point>();
        for (int x = Math.Max(0, Main.spawnTileX - 16); x < Math.Min(Main.maxTilesX - width + 1, Main.spawnTileX + 17); x++)
            for (int y = Math.Max(0, Main.spawnTileY - 16); y < Math.Min(Main.maxTilesY - height + 1, Main.spawnTileY + 17); y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && tile.TileType == type && tile.TileFrameX == 0 && tile.TileFrameY == 0)
                    anchors.Add(new Point(x, y));
            }
        check(anchors.Count == 1, $"native reloaded world has one crafted Dao Severing Altar near spawn; found {anchors.Count}");
        Point origin = anchors[0];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                Tile tile = Main.tile[origin.X + x, origin.Y + y];
                check(tile.HasTile && tile.TileType == type && tile.TileFrameX == x * 16 && tile.TileFrameY == y * 16,
                    $"native reloaded Dao Severing Altar retains frame {x},{y}");
            }

        var observer = new Player();
        observer.Center = new Point(origin.X - 6, origin.Y + 1).ToWorldCoordinates();
        check(EndgameRouteTransactions.NearAltar(observer), "native reloaded altar is reachable at the route interaction boundary");
        observer.Center = new Point(origin.X - 7, origin.Y + 1).ToWorldCoordinates();
        check(!EndgameRouteTransactions.NearAltar(observer), "native reloaded altar is out of reach one tile past the route interaction boundary");
    }
}
