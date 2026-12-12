using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.IO;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void SaveRouteWorldArchive(Action<bool, string> check, DownedBossSystem.EndgameRoute route)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "RouteWorlds");
        SaveAuditWorldArchive(check, directory, route.ToString());
    }

    private static void SaveAuditWorldArchive(Action<bool, string> check, string directory, string name)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name + ".wld");
        if (File.Exists(path)) return;

        WorldFileData original = Main.ActiveWorldFileData;
        int fixtureDifficulty = Main.GameMode;
        // NPC drop fixtures change Main.GameMode and update the active world metadata in memory.
        int savedDifficulty = WorldFile.GetAllMetadata(original.Path, original.IsCloudSave).GameMode;
        var archive = new WorldFileData(path, false)
        {
            Metadata = FileMetadata.FromCurrentSettings(FileType.World),
            Name = original.Name,
            UniqueId = original.UniqueId,
            CreationTime = original.CreationTime,
            WorldGeneratorVersion = original.WorldGeneratorVersion,
            GameMode = savedDifficulty,
        };
        archive.SetWorldSize(Main.maxTilesX, Main.maxTilesY);
        archive.SetSeed(original.SeedText);
        try
        {
            Main.GameMode = archive.GameMode;
            Main.ActiveWorldFileData = archive;
            WorldFile.SaveWorld(false);
        }
        finally
        {
            Main.ActiveWorldFileData = original;
            Main.GameMode = fixtureDifficulty;
        }
        check(new FileInfo(path).Length > 0 && new FileInfo(Path.ChangeExtension(path, ".twld")).Length > 0,
            $"native {name} writes both world archive files");
    }

    private static void AuditReloadedRouteWorld(Action<bool, string> check)
    {
        string requested = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_ROUTE");
        check(Enum.TryParse(requested, out DownedBossSystem.EndgameRoute expected)
            && Enum.IsDefined(expected) && expected != DownedBossSystem.EndgameRoute.None,
            "expected saved endgame route is valid");
        check(DownedBossSystem.ChosenRoute == expected, $"native world file reload restores {expected}");
        check(Main.ActiveWorldFileData != null,
            $"native route archive loaded seed {Main.ActiveWorldFileData?.SeedText}; hive={Main.notTheBeesWorld}");
        check(DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"), "native world file reload retains the Core defeat");
        Point altar = AuditReloadedRouteAltar(check);
        string anglerArchive = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_ANGLER_CHARACTER");
        if (!string.IsNullOrWhiteSpace(anglerArchive))
        {
            var file = Player.LoadPlayer(anglerArchive, false);
            check(file?.Player != null && file.customDataFail == null,
                "native restarted world loads the original angler's paired character files");
            var angler = file.Player;
            var state = angler.GetModPlayer<XianXiaPlayer>();
            var snapshot = state.CaptureSnapshot();
            var trialStages = Enum.GetValues<CultivationStage>().Where(stage => stage >= CultivationStage.Foundation);
            check(state.cultivationStage == CultivationStage.DaoSevering && state.TribulationSession == 0
                && !state.CanRetryTribulation() && trialStages.All(stage => (snapshot.ClearedStages & (1 << (int)stage)) != 0),
                "native restarted original angler retains every completed trial through Dao Severing");
            check(angler.inventory.Take(58).Count(item => item.type == ItemID.WorkBench && item.stack == 1) == 1
                && angler.inventory.Take(58).Count(item => item.type == ItemID.WoodFishingPole && item.stack == 1) == 1
                && angler.inventory.All(item => item.IsAir || item.type != ModContent.ItemType<RouteMaterial>()),
                "native restarted original angler retains the starter gear without regaining spent route material");
            string[] earned = ["spirit_vein_wyrm", "garden_warden", "tribulation_cloud_avatar", "black_furnace_iron_golem",
                "abyssal_star_womb", "thunder_marsh_jiao", "formless_sword_soul", "heaven_tablet_guardian",
                "broken_heaven_inspector", "moonbone_immortal", "old_heaven_dao_core"];
            check(earned.All(DownedBossSystem.DownedBosses.Contains)
                && DownedBossSystem.ClaimedCommissions.Contains("archive_scroll_spirit_trial")
                && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.SeverHeaven,
                "native restarted original world retains all earned boss flags, archive commission, and Sever Heaven");
        }
        AuditReloadedRouteRefusal(check, expected, altar);
        AuditRouteCraft(check, expected, altar);
        if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_ROUTE_CHARACTERS") == "1")
            AuditVisitingRouteCharacters(check, expected);
        var other = expected == DownedBossSystem.EndgameRoute.RebuildHeaven
            ? DownedBossSystem.EndgameRoute.SeverHeaven : DownedBossSystem.EndgameRoute.RebuildHeaven;
        check(!DownedBossSystem.TryChooseRoute(other) && DownedBossSystem.ChosenRoute == expected,
            "native reloaded world refuses replacing its committed route");
    }

    private static void AuditReloadedRouteRefusal(Action<bool, string> check, DownedBossSystem.EndgameRoute committed, Point altar)
    {
        const int peer = 0;
        var previousPlayer = Main.player[peer];
        var previousClient = Netplay.Clients[peer];
        var socket = new AuditOutputSocket(true);
        var mod = ModContent.GetInstance<global::XianXia.XianXia>();
        using var probe = mod.GetPacket();
        int offset = (int)probe.BaseStream.Position;
        int type = ModContent.ItemType<RouteMaterial>();
        try
        {
            Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = socket, IsActive = true, State = 10 };
            var actor = new Player { whoAmI = peer, active = true, selectedItem = 0 };
            Main.player[peer] = actor;
            actor.Center = altar.ToWorldCoordinates();
            var material = new Item(type) { favorited = true };
            actor.inventory[0] = material;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            state.cultivationStage = CultivationStage.Tribulation;
            state.discoveredSpiritualEnergy = true;
            check(state.TryInitializeNetwork(state.CaptureSnapshot()) && EndgameRouteTransactions.NearAltar(actor),
                "native restarted route refusal starts with a funded and initialized visitor beside the altar");
            var before = state.CaptureSnapshot();
            foreach (var other in Enum.GetValues<DownedBossSystem.EndgameRoute>()
                .Where(route => route != committed && route != DownedBossSystem.EndgameRoute.None))
            {
                actor.GetModPlayer<InscriptionPlayer>().Initialize();
                socket.Sent.Clear();
                uint requestId = 100u + (uint)other;
                using var payload = new MemoryStream();
                using var writer = new BinaryWriter(payload);
                writer.Write((byte)16);
                writer.Write((byte)0);
                writer.Write(type);
                writer.Write((byte)other);
                writer.Write(requestId);
                payload.Position = 0;
                using var reader = new BinaryReader(payload);
                mod.HandlePacket(reader, peer);
                check(socket.Sent.Count == 1 && socket.Sent[0].Length > offset && socket.Sent[0][offset] == 15,
                    $"native restarted route replies only with a refusal for the funded {other} request");
                using var reply = new BinaryReader(new MemoryStream(socket.Sent[0][(offset + 1)..]));
                check(reply.ReadUInt32() == requestId && NetworkText.Deserialize(reply).ToString()
                    == Language.GetTextValue("Mods.XianXia.Routes.AlreadyChosen"),
                    "native restarted route replies with the original request number and permanent lock");
                check(ReferenceEquals(actor.inventory[0], material) && material.stack == 1 && material.favorited
                    && state.CaptureSnapshot() == before && DownedBossSystem.ChosenRoute == committed,
                    $"native restarted {committed} world preserves the competing material and visitor progress");
            }
        }
        finally
        {
            Main.player[peer] = previousPlayer;
            Netplay.Clients[peer] = previousClient;
        }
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

    private static void AuditRouteCraft(Action<bool, string> check, DownedBossSystem.EndgameRoute route, Point altar,
        int? receivingPlayer = null, Action<Player, int> onCrafted = null)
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
        var actor = new Player { whoAmI = receivingPlayer ?? 0, active = true };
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
            Main.netMode = receivingPlayer.HasValue ? NetmodeID.MultiplayerClient : NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.showItemText = false;
            Main.mouseItem = new Item();
            int altarType = ModContent.TileType<DaoSeveringAltarTile>();
            actor.Center = new Point(altar.X - 20, altar.Y + 1).ToWorldCoordinates();
            actor.AdjTiles();
            Recipe.FindRecipes();
            check(!actor.adjTile[altarType] && recipes.Values.All(recipe => !Available(recipe)),
                "native funded route recipes are unavailable away from the altar");
            actor.Center = new Point(altar.X - 2, altar.Y + 1).ToWorldCoordinates();
            actor.AdjTiles();
            Recipe.FindRecipes();
            check(actor.adjTile[altarType] && recipes.Values.All(recipe => Available(recipe) == (recipe == chosen)),
                $"native altar only enables the funded {route} recipe");

            int result = CraftProgressionAuditItem(check, actor, chosen.createItem.type);
            check(actor.inventory[result].accessory && materials.All(entry =>
                actor.inventory.Take(58).Where(item => item.type == entry.Key).Sum(item => item.stack)
                == entry.Value - chosen.requiredItem.Where(item => item.type == entry.Key).Sum(item => item.stack)),
                $"native altar crafts one {route} accessory and spends exactly its registered materials");
            if (!receivingPlayer.HasValue)
                AuditSavedRouteAccessory(check, actor, result, route);
            onCrafted?.Invoke(actor, result);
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

    private static void AuditSavedRouteAccessory(Action<bool, string> check, Player actor, int slot, DownedBossSystem.EndgameRoute route)
    {
        Item crafted = actor.inventory[slot];
        Player carried = ReloadEarnedCultivationFiles(check, actor.GetModPlayer<XianXiaPlayer>(), "RouteRewardCarried");
        check(carried.inventory[slot].accessory && carried.armor[3].IsAir,
            $"native {route} character reload retains the crafted accessory in its original inventory slot");
        carried.armor[3] = carried.inventory[slot];
        carried.inventory[slot] = new Item();
        Player equipped = ReloadEarnedCultivationFiles(check, carried.GetModPlayer<XianXiaPlayer>(), "RouteRewardEquipped");
        check(equipped.inventory[slot].IsAir && equipped.armor[3].accessory
            && (equipped.armor[3].type, equipped.armor[3].stack, equipped.armor[3].prefix) == (crafted.type, crafted.stack, crafted.prefix)
            && equipped.inventory.All(item => item.IsAir || item.type != crafted.type),
            $"native {route} equipped character reload retains the item and prefix without a backpack duplicate");

        Main.player[equipped.whoAmI] = equipped;
        var bonuses = ReadRouteAccessoryBonuses(equipped);
        Item accessory = equipped.armor[3];
        equipped.armor[3] = new Item();
        var unequipped = ReadRouteAccessoryBonuses(equipped);
        equipped.armor[3] = accessory;
        var restored = ReadRouteAccessoryBonuses(equipped);
        check(restored == bonuses, $"native re-equipping the saved {route} accessory restores the same bonuses");

        // Neutralize the rolled prefix in a disposable copy to measure the route effect by itself.
        equipped.armor[3] = new Item(accessory.type);
        CheckRouteAccessoryBonuses(check, route, true, unequipped, ReadRouteAccessoryBonuses(equipped));
    }

    private static void AuditVisitingRouteCharacters(Action<bool, string> check, DownedBossSystem.EndgameRoute worldRoute)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "RouteCharacterInputs");
        var remaining = new Dictionary<int, DownedBossSystem.EndgameRoute>
        {
            [ModContent.ItemType<RebuiltHeavenHeart>()] = DownedBossSystem.EndgameRoute.RebuildHeaven,
            [ModContent.ItemType<SeveredHeavenEdge>()] = DownedBossSystem.EndgameRoute.SeverHeaven,
            [ModContent.ItemType<StarAbyssPact>()] = DownedBossSystem.EndgameRoute.AcceptStarAbyss,
        };
        var previous = Main.player[0];
        int local = Main.myPlayer;
        try
        {
            Main.myPlayer = 0;
            for (int index = 0; index < 3; index++)
            {
                var file = Player.LoadPlayer(Path.Combine(directory, index + ".plr"), false);
                check(file?.Player != null && file.customDataFail == null, $"native visiting character {index} loads from its files");
                Player actor = file.Player;
                actor.whoAmI = 0;
                actor.active = true;
                Main.player[0] = actor;
                Item original = actor.armor[3];
                check(original.accessory && original.stack == 1 && remaining.ContainsKey(original.type),
                    $"native {worldRoute} visits with a distinct equipped route accessory in character {index}");
                var itemRoute = remaining[original.type];
                remaining.Remove(original.type);
                actor.armor[3] = new Item();
                var baseline = ReadRouteAccessoryBonuses(actor);
                actor.armor[3] = new Item(original.type);
                CheckRouteAccessoryBonuses(check, itemRoute, itemRoute == worldRoute, baseline, ReadRouteAccessoryBonuses(actor));
                actor.armor[3] = original;
                check(DownedBossSystem.ChosenRoute == worldRoute && actor.inventory.All(item => item.IsAir || item.type != original.type),
                    $"native equipped {itemRoute} character retains a single copy when visiting {worldRoute}");
            }
        }
        finally
        {
            Main.player[0] = previous;
            Main.myPlayer = local;
        }
    }
}
