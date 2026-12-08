using System;
using System.IO;
using Terraria;
using Terraria.IO;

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
        var other = expected == DownedBossSystem.EndgameRoute.RebuildHeaven
            ? DownedBossSystem.EndgameRoute.SeverHeaven : DownedBossSystem.EndgameRoute.RebuildHeaven;
        check(!DownedBossSystem.TryChooseRoute(other) && DownedBossSystem.ChosenRoute == expected,
            "native reloaded world refuses replacing its committed route");
    }
}
