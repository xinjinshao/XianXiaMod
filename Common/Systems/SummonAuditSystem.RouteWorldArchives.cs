using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.IO;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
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
        Point altar = AuditReloadedRouteAltar(check);
        AuditReloadedRouteCraft(check, expected, altar);
        var other = expected == DownedBossSystem.EndgameRoute.RebuildHeaven
            ? DownedBossSystem.EndgameRoute.SeverHeaven : DownedBossSystem.EndgameRoute.RebuildHeaven;
        check(!DownedBossSystem.TryChooseRoute(other) && DownedBossSystem.ChosenRoute == expected,
            "native reloaded world refuses replacing its committed route");
    }

    private static Point AuditReloadedRouteAltar(Action<bool, string> check)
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
        return origin;
    }

    private static void AuditReloadedRouteCraft(Action<bool, string> check, DownedBossSystem.EndgameRoute route, Point altar)
    {
        var rewards = new[]
        {
            (DownedBossSystem.EndgameRoute.RebuildHeaven, ModContent.ItemType<RebuiltHeavenHeart>()),
            (DownedBossSystem.EndgameRoute.SeverHeaven, ModContent.ItemType<SeveredHeavenEdge>()),
            (DownedBossSystem.EndgameRoute.AcceptStarAbyss, ModContent.ItemType<StarAbyssPact>()),
        };
        var recipes = rewards.ToDictionary(entry => entry.Item1, entry => Main.recipe.Take(Recipe.numRecipes)
            .Single(recipe => !recipe.Disabled && recipe.createItem.type == entry.Item2));
        Recipe chosen = recipes[route];
        var materials = recipes.Values.SelectMany(recipe => recipe.requiredItem).GroupBy(item => item.type)
            .ToDictionary(group => group.Key, group => group.Max(item => item.stack));
        var actor = new Player { whoAmI = 0, active = true };
        int slot = 0;
        foreach (var (type, count) in materials)
            actor.inventory[slot++] = new Item(type, count);

        Player previous = Main.player[actor.whoAmI];
        var context = (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem);
        var recipeState = (Main.numAvailableRecipes, Main.focusRecipe);
        var availableRecipes = (int[])Main.availableRecipe.Clone();
        try
        {
            Main.player[actor.whoAmI] = actor;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.showItemText = false;
            Main.mouseItem = new Item();
            int altarType = ModContent.TileType<DaoSeveringAltarTile>();
            actor.Center = new Point(altar.X - 20, altar.Y + 1).ToWorldCoordinates();
            actor.AdjTiles();
            Recipe.FindRecipes();
            check(!actor.adjTile[altarType] && recipes.Values.All(recipe => !Available(recipe)),
                "native funded route recipes are unavailable away from the reloaded altar");
            actor.Center = new Point(altar.X - 2, altar.Y + 1).ToWorldCoordinates();
            actor.AdjTiles();
            Recipe.FindRecipes();
            check(actor.adjTile[altarType] && recipes.Values.All(recipe => Available(recipe) == (recipe == chosen)),
                $"native reloaded altar only enables the funded {route} recipe");

            int result = CraftProgressionAuditItem(check, actor, chosen.createItem.type);
            check(actor.inventory[result].accessory && materials.All(entry =>
                actor.inventory.Take(58).Where(item => item.type == entry.Key).Sum(item => item.stack)
                == entry.Value - chosen.requiredItem.Where(item => item.type == entry.Key).Sum(item => item.stack)),
                $"native reloaded altar crafts one {route} accessory and spends exactly its registered materials");
        }
        finally
        {
            Main.player[actor.whoAmI] = previous;
            (Main.netMode, Main.myPlayer, Main.showItemText, Main.mouseLeft, Main.mouseLeftRelease, Main.mouseItem) = context;
            (Main.numAvailableRecipes, Main.focusRecipe) = recipeState;
            availableRecipes.CopyTo(Main.availableRecipe, 0);
        }

        bool Available(Recipe recipe) => Main.availableRecipe.Take(Main.numAvailableRecipes).Contains(recipe.RecipeIndex);
    }
}
