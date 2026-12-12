using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Armor;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;
using XianXia.Content.NPCs.Town;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCompletedFoundationSave(Action<bool, string> check, XianXiaPlayer originalState)
    {
        int owner = originalState.Player.whoAmI;
        Player original = Main.player[owner];
        var expected = originalState.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        Player reloaded = ReloadFoundationPlayerFiles(check, originalState.Player);
        var state = reloaded.GetModPlayer<XianXiaPlayer>();
        check(state.CaptureSnapshot() == expected && state.TribulationSession == 0 && !state.CanRetryTribulation()
            && state.maxSpiritualEnergy == originalState.maxSpiritualEnergy,
            "native earned Foundation completion and comprehension survive compressed character data");
        check(original.inventory.Select(item => (item.type, item.stack, item.prefix))
            .SequenceEqual(reloaded.inventory.Select(item => (item.type, item.stack, item.prefix))),
            "native earned Foundation character archive preserves every inventory slot alongside cultivation data");
        int robe = ModContent.ItemType<SpiritweaveRobe>();
        int root = ModContent.ItemType<GreenwoodRoot>();
        int[] spent = { ModContent.ItemType<QiDrawingTalisman>(), ModContent.ItemType<SpiritVeinIncense>(),
            ModContent.ItemType<QiCondensingPill>(), ModContent.ItemType<SummonGardenBrokenKey>(),
            ModContent.ItemType<SummonThunderCallingJade>(), ModContent.ItemType<FoundationPill>() };
        check(reloaded.inventory.Any(item => item.type == robe && item.stack == 1)
            && reloaded.inventory.Any(item => item.type == root && !item.IsAir)
            && reloaded.inventory.All(item => item.IsAir || !spent.Contains(item.type)),
            "native earned robe and roots survive Foundation reload without restoring consumed progression items");
        AuditReloadedGoldenCore(check, reloaded);
    }

    private static void AuditReloadedGoldenCore(Action<bool, string> check, Player reloaded, bool earnFurnaceVictory = false)
    {
        const string abyssalWomb = "abyssal_star_womb";
        int owner = reloaded.whoAmI;
        Player original = Main.player[owner];
        var state = reloaded.GetModPlayer<XianXiaPlayer>();
        bool originalHardmode = Main.hardMode;
        var world = ModContent.GetInstance<DownedBossSystem>();
        var worldData = new TagCompound();
        world.SaveWorldData(worldData);
        int mode = Main.netMode, local = Main.myPlayer;
        int[] killCounts = (int[])NPC.killCount.Clone();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        RemoteClient previousClient = Netplay.Clients[owner];
        try
        {
            if (previousClient?.Socket == null)
                Netplay.Clients[owner] = new RemoteClient
                {
                    Id = owner, State = 10, IsActive = true, Socket = new AuditOutputSocket(true)
                };
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.player[owner] = reloaded;
            check(state.TryInitializeNetwork(state.CaptureSnapshot()),
                "native reconnect accepts the actual reloaded Foundation completion as its initial state");
            int crystal = ModContent.ItemType<StarEclipseCrystal>();
            int probeSlot = Array.FindIndex(reloaded.inventory, 0, 50, item => item.IsAir);
            check(probeSlot >= 0, "native reloaded starter retains a free slot for the next realm gate probe");
            reloaded.selectedItem = probeSlot;
            reloaded.inventory[probeSlot] = new Item(crystal);
            Main.hardMode = false;
            DownedBossSystem.DownedBosses.Remove(abyssalWomb);
            var before = state.CaptureSnapshot();
            CultivationItemTransactions.HandleRequest(reloaded, probeSlot, crystal);
            check(state.GetBreakthroughFailure(CultivationStage.GoldenCore) == "BreakthroughRequiresHardmode"
                && state.CaptureSnapshot() == before && reloaded.inventory[probeSlot].stack == 1,
                "native reloaded Foundation completion clears the trial gate but preserves the Hardmode gate");

            Main.hardMode = true;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(reloaded, probeSlot, crystal);
            check(state.GetBreakthroughFailure(CultivationStage.GoldenCore) == "BreakthroughRequiresTrial"
                && state.CaptureSnapshot() == before && reloaded.inventory[probeSlot].stack == 1,
                "native reloaded Foundation character still needs the first Star Abyss boss");

            reloaded.inventory[probeSlot].TurnToAir();
            int crystalCount = AuditStarAbyssCrystalSource(check, reloaded, crystal, earnFurnaceVictory);
            int crystalSlot = Array.FindIndex(reloaded.inventory, 0, 58, item => item.type == crystal && !item.IsAir);
            check(crystalSlot >= 0, "native first Star Abyss boss drop is available in the reloaded character's inventory");
            reloaded.selectedItem = crystalSlot;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(reloaded, crystalSlot, crystal);
            var after = state.CaptureSnapshot();
            check(reloaded.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack) == crystalCount - 1
                && state.cultivationStage == CultivationStage.GoldenCore
                && after.Comprehension == before.Comprehension && after.ClearedStages == before.ClearedStages
                && state.tribulationStage == (int)CultivationStage.GoldenCore && state.TribulationSession > 0,
                "native reloaded character can consume one crystal and enter a new Golden Core trial without losing Foundation progress");
            check(state.maxSpiritualEnergy == XianXiaPlayer.GetMaxSpiritualEnergy(CultivationStage.GoldenCore) + before.Comprehension * 5,
                "native Golden Core breakthrough immediately retains the Foundation comprehension capacity");
            check(state.GetBreakthroughFailure(CultivationStage.NascentSoul) == "TribulationUnfinished",
                "native active Golden Core trial blocks the next breakthrough before world gates are checked");
            AuditFullMinorTrial(check, state, CultivationStage.GoldenCore);
            check(reloaded.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack) == crystalCount - 1
                && state.GetBreakthroughFailure(CultivationStage.NascentSoul) != "TribulationUnfinished",
                "native Golden Core survival clears its trial gate without spending another crystal");
            AuditGoldenCoreReconnect(check, state);
        }
        finally
        {
            Main.player[owner] = original;
            Netplay.Clients[owner] = previousClient;
            Main.hardMode = originalHardmode;
            Main.netMode = mode;
            Main.myPlayer = local;
            killCounts.CopyTo(NPC.killCount, 0);
            world.LoadWorldData(worldData);
            foreach (Item item in Main.item)
                if (item.active && !existingItems.Contains(item))
                    item.TurnToAir();
        }
    }

    private static Player ReloadFoundationPlayerFiles(Action<bool, string> check, Player original)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "FoundationCharacter");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "Foundation-" + Guid.NewGuid().ToString("N") + ".plr");
        WriteFoundationPlayerFiles(check, original, path);
        var loaded = Player.LoadPlayer(path, false);
        check(loaded?.Player != null && loaded.customDataFail == null,
            "native foundation character file and mod companion load without errors");
        AuditStandalonePlayerFile(check, path, original);
        AuditLegacyFoundationPlayerFile(check, path, original.GetModPlayer<XianXiaPlayer>());
        var player = loaded.Player;
        player.whoAmI = original.whoAmI;
        player.active = true;
        player.selectedItem = 0;
        player.Center = original.Center;
        return player;
    }

    private static void WriteFoundationPlayerFiles(Action<bool, string> check, Player original, string path)
    {
        WriteCultivationPlayerFiles(original, path);
        check(new FileInfo(path).Length > 0 && new FileInfo(Path.ChangeExtension(path, ".tplr")).Length > 0,
            $"native foundation save writes both nonempty character files: {Path.GetFileName(path)}");
    }

    private static void WriteCultivationPlayerFiles(Player original, string path)
    {
        var data = new PlayerFileData(path, false)
        {
            Player = original,
            Metadata = FileMetadata.FromCurrentSettings(FileType.Player)
        };
        string companion = Path.ChangeExtension(path, ".tplr");
        // Use the engine serializers without the client-only save orchestration.
        Type playerIO = typeof(Mod).Assembly.GetType("Terraria.ModLoader.IO.PlayerIO", throwOnError: true)!;
        var saveModData = playerIO.GetMethod("SaveData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        File.WriteAllBytes(path, Player.SavePlayerFile_Vanilla(data));
        TagIO.ToFile((TagCompound)saveModData.Invoke(null, new object[] { original }), companion);
    }

    private static void AuditLegacyFoundationPlayerFile(Action<bool, string> check, string pairedPath, XianXiaPlayer original)
    {
        // These are the fields written by XianXiaPlayer before the saveVersion tag was added.
        string[] legacyFields = { "spiritualEnergy", "spiritPressure", "tribulationTimer", "tribulationIntensity",
            "tribulationStage", "tribulationComprehension", "tribulationKind", "tribulationAttempts",
            "clearedTribulationStages", "discoveredSpiritualEnergy", "cultivationStage" };
        foreach (bool finished in new[] { true, false })
        {
            string legacyPath = Path.Combine(Path.GetDirectoryName(pairedPath),
                Path.GetFileNameWithoutExtension(pairedPath) + (finished ? "-legacy-cleared.plr" : "-legacy-active.plr"));
            File.Copy(pairedPath, legacyPath);
            var modFile = TagIO.FromFile(Path.ChangeExtension(pairedPath, ".tplr"));
            var entry = modFile.GetList<TagCompound>("modData")
                .Single(tag => tag.GetString("mod") == original.Mod.Name && tag.GetString("name") == original.Name);
            var current = entry.GetCompound("data");
            var legacy = new TagCompound();
            foreach (string key in legacyFields)
                legacy[key] = current[key];
            if (!finished)
            {
                legacy["clearedTribulationStages"] = Array.Empty<int>().ToList();
                legacy["tribulationComprehension"] = 0;
                legacy["tribulationTimer"] = 120;
                legacy["tribulationStage"] = (int)CultivationStage.Foundation;
                legacy["tribulationKind"] = (int)XianXiaPlayer.TribulationKind.Minor;
                legacy["tribulationIntensity"] = 2;
            }
            entry["data"] = legacy;
            TagIO.ToFile(modFile, Path.ChangeExtension(legacyPath, ".tplr"));
            var loaded = Player.LoadPlayer(legacyPath, false);
            check(loaded?.Player != null && loaded.customDataFail == null,
                $"native loader accepts unversioned Foundation character data: finished={finished}");
            var state = loaded.Player.GetModPlayer<XianXiaPlayer>();
            var snapshot = state.CaptureSnapshot();
            int baseEnergy = XianXiaPlayer.GetMaxSpiritualEnergy(CultivationStage.Foundation);
            check(state.cultivationStage == CultivationStage.Foundation && state.discoveredSpiritualEnergy
                && state.maxSpiritualEnergy == baseEnergy + (finished ? 5 : 0)
                && state.spiritualEnergy == Math.Min(original.spiritualEnergy, state.maxSpiritualEnergy)
                && snapshot.ClearedStages == (finished ? 1 << (int)CultivationStage.Foundation : 0)
                && state.tribulationComprehension == (finished ? 1 : 0)
                && state.tribulationTimer == (finished ? 0 : 120)
                && state.tribulationKind == (finished ? XianXiaPlayer.TribulationKind.None : XianXiaPlayer.TribulationKind.Minor),
                $"native unversioned save reconstructs Foundation capacity, completed stages and trial timer: finished={finished}");
            var currentFormat = new TagCompound();
            state.SaveData(currentFormat);
            check(currentFormat.GetInt("saveVersion") == 3 && currentFormat.GetInt("tribulationTimer") == (finished ? 0 : 120)
                && !currentFormat.ContainsKey("tribulationSession"),
                "native migrated character saves the current format without persisting a runtime trial identifier");
            if (!finished)
            {
                AuditLegacyFoundationResume(check, original.Player, snapshot);
                AuditLegacyFoundationFailureReload(check, original.Player, snapshot, legacyPath);
            }
        }
    }

    private static void AuditLegacyFoundationFailureReload(Action<bool, string> check, Player original,
        CultivationSnapshot saved, string legacyPath)
    {
        int owner = original.whoAmI;
        Player previous = Main.player[owner];
        var random = Main.rand;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1543);
            var actor = new Player { whoAmI = owner, active = true, statLife = 100 };
            actor.Center = original.Center;
            Main.player[owner] = actor;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            check(state.TryInitializeNetwork(saved), "native migrated active snapshot initializes the failure branch");
            long retired = state.TribulationSession;
            int token = ModContent.ItemType<TribulationTrainingToken>();
            actor.inventory[0] = new Item(token);
            state.HandleTribulationFailure();
            var failed = state.CaptureSnapshot() with { Revision = 0 };
            check(failed.Timer == 0 && failed.Weakness == 10800 && failed.Attempts == saved.Attempts + 1
                && failed.ClearedStages == saved.ClearedStages && state.TribulationSession == 0,
                "native failure of a migrated trial records weakness and one attempt without awarding completion");

            string path = Path.ChangeExtension(legacyPath, ".failed.plr");
            WriteFoundationPlayerFiles(check, actor, path);
            var file = Player.LoadPlayer(path, false);
            check(file?.Player != null && file.customDataFail == null, "native failed migrated trial reloads from its new character files");
            var reloaded = file.Player;
            reloaded.whoAmI = owner;
            reloaded.active = true;
            reloaded.selectedItem = 0;
            reloaded.Center = original.Center;
            Main.player[owner] = reloaded;
            var retry = reloaded.GetModPlayer<XianXiaPlayer>();
            check(retry.CaptureSnapshot() == failed && retry.TryInitializeNetwork(failed) && retry.CanRetryTribulation()
                && reloaded.inventory[0].type == token && reloaded.inventory[0].stack == 1,
                "native failed archive retains the reusable token, attempt and weakness and can be imported again");
            CultivationItemTransactions.HandleRequest(reloaded, 0, token);
            check(retry.TribulationSession > retired && retry.tribulationWeakness == failed.Weakness
                && retry.tribulationAttempts == failed.Attempts && reloaded.inventory[0].stack == 1,
                "native held retry token starts a new session without consuming the token or clearing the saved penalty");
            AuditFullMinorTrial(check, retry, CultivationStage.Foundation);

            var completed = retry.CaptureSnapshot() with { Revision = 0 };
            string completedPath = Path.ChangeExtension(legacyPath, ".retried.plr");
            WriteFoundationPlayerFiles(check, reloaded, completedPath);
            var completedFile = Player.LoadPlayer(completedPath, false);
            check(completedFile?.Player != null && completedFile.customDataFail == null,
                "native migrated character reloads again after completing the retry");
            var survivor = completedFile.Player;
            survivor.whoAmI = owner;
            survivor.active = true;
            survivor.selectedItem = 0;
            survivor.Center = original.Center;
            Main.player[owner] = survivor;
            var survived = survivor.GetModPlayer<XianXiaPlayer>();
            check(survived.CaptureSnapshot() == completed && completed.Comprehension == failed.Comprehension + 1
                && completed.ClearedStages == (failed.ClearedStages | 1 << (int)CultivationStage.Foundation)
                && completed.Attempts == 0 && survived.maxSpiritualEnergy == reloaded.GetModPlayer<XianXiaPlayer>().maxSpiritualEnergy
                && survivor.inventory[0].type == token && survivor.inventory[0].stack == 1,
                "native retry completion archive retains one comprehension, cleared attempts and the actual reusable token");
            check(survived.TryInitializeNetwork(completed) && !survived.CanRetryTribulation(),
                "native server import retains the completed retry gate from the rewritten character files");
            CultivationItemTransactions.HandleRequest(survivor, 0, token);
            check(survived.CaptureSnapshot() == completed && survived.TribulationSession == 0
                && survivor.inventory[0].type == token && survivor.inventory[0].stack == 1,
                "native reusable token cannot restart the completed retry or change resources after disk reload");
        }
        finally
        {
            Main.player[owner] = previous;
            Main.rand = random;
        }
    }

    private static void AuditLegacyFoundationResume(Action<bool, string> check, Player original, CultivationSnapshot saved)
    {
        int owner = original.whoAmI;
        Player previous = Main.player[owner];
        var random = Main.rand;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(1542);
            var actor = new Player { whoAmI = owner, active = true, statLife = 100 };
            actor.Center = original.Center;
            Main.player[owner] = actor;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            check(state.TryInitializeNetwork(saved) && state.CaptureSnapshot() == saved && state.TribulationSession > 0,
                "native server accepts the unfinished old disk snapshot and allocates a new trial identity");
            AuditFullMinorTrial(check, state, CultivationStage.Foundation, resumedTicks: saved.Timer);
            var completed = state.CaptureSnapshot();
            check(!state.TryInitializeNetwork(saved) && state.CaptureSnapshot() == completed
                && state.TribulationSession == 0 && !state.CanRetryTribulation(),
                "native repeated old character import cannot restart the completed migrated trial");
        }
        finally
        {
            Main.player[owner] = previous;
            Main.rand = random;
        }
    }

    private static void AuditStandalonePlayerFile(Action<bool, string> check, string pairedPath, Player original)
    {
        string standalone = Path.Combine(Path.GetDirectoryName(pairedPath),
            Path.GetFileNameWithoutExtension(pairedPath) + "-vanilla-only.plr");
        File.Copy(pairedPath, standalone);
        var loaded = Player.LoadPlayer(standalone, false);
        check(loaded?.Player != null && loaded.customDataFail == null
            && !File.Exists(Path.ChangeExtension(standalone, ".tplr")),
            "native player loader accepts a standalone vanilla-format file without generating a mod companion");
        var restored = loaded.Player;
        var cultivation = restored.GetModPlayer<XianXiaPlayer>();
        var initial = new Player().GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
        check(cultivation.CaptureSnapshot() == initial && cultivation.TribulationSession == 0 && !cultivation.CanRetryTribulation(),
            "native standalone vanilla-format player begins with default cultivation and no inherited trial");
        var vanillaSlots = Enumerable.Range(0, original.inventory.Length)
            .Where(slot => !original.inventory[slot].IsAir && original.inventory[slot].ModItem == null).ToArray();
        check(vanillaSlots.Length > 0 && vanillaSlots.All(slot =>
            (restored.inventory[slot].type, restored.inventory[slot].stack, restored.inventory[slot].prefix)
                == (original.inventory[slot].type, original.inventory[slot].stack, original.inventory[slot].prefix)),
            "native standalone vanilla-format player retains actual vanilla inventory slots and counts");
        check(restored.inventory.All(item => item.ModItem == null), "native standalone vanilla-format player gains no mod inventory");
    }

    private static Player ReloadCultivationAuditPlayer(XianXiaPlayer source)
    {
        var payload = new TagCompound();
        source.SaveData(payload);
        using var file = new MemoryStream();
        TagIO.ToStream(payload, file, true);
        file.Position = 0;
        var player = new Player { whoAmI = source.Player.whoAmI, active = true, selectedItem = 0, statLife = 100 };
        player.Center = source.Player.Center;
        player.GetModPlayer<XianXiaPlayer>().LoadData(TagIO.FromStream(file, true));
        return player;
    }

    private static Player ReloadEarnedCultivationFiles(Action<bool, string> check, XianXiaPlayer completed, string realm)
    {
        string path = WriteEarnedCultivationFiles(completed, realm);
        return ReloadEarnedCultivationFiles(check, completed, realm, path);
    }

    private static string WriteEarnedCultivationFiles(XianXiaPlayer completed, string realm)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", realm + "Character");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, realm + "-" + Guid.NewGuid().ToString("N") + ".plr");
        WriteCultivationPlayerFiles(completed.Player, path);
        return path;
    }

    private static Player ReloadEarnedCultivationFiles(Action<bool, string> check, XianXiaPlayer completed, string realm, string path)
    {
        var file = Player.LoadPlayer(path, false);
        check(file?.Player != null && file.customDataFail == null && new FileInfo(path).Length > 0
            && new FileInfo(Path.ChangeExtension(path, ".tplr")).Length > 0,
            $"native {realm} character saves and reloads both files: {Path.GetFileName(path)}");
        Player player = file.Player;
        player.whoAmI = completed.Player.whoAmI;
        player.active = true;
        player.selectedItem = 0;
        player.Center = completed.Player.Center;
        var originalInventory = completed.Player.inventory.Select(InventorySlot).ToArray();
        var reloadedInventory = player.inventory.Select(InventorySlot).ToArray();
        string differences = string.Join(", ", originalInventory.Zip(reloadedInventory)
            .Select((pair, slot) => (pair.First, pair.Second, Slot: slot))
            .Where(entry => entry.First != entry.Second)
            .Select(entry => $"{entry.Slot}: {entry.First} -> {entry.Second}"));
        check(originalInventory.SequenceEqual(reloadedInventory),
            $"native {realm} file reload preserves actual inventory slots and counts{(differences.Length == 0 ? "" : $"; {differences}")}");
        return player;

        static (int Type, int Stack, int Prefix) InventorySlot(Item item) =>
            item.IsAir ? default : (item.type, item.stack, item.prefix);
    }

    private static void AuditGoldenCoreReconnect(Action<bool, string> check, XianXiaPlayer completed)
    {
        const string swordSoul = "formless_sword_soul";
        bool planteraDowned = NPC.downedPlantBoss;
        int reputation = DownedBossSystem.SectReputation;
        var world = ModContent.GetInstance<DownedBossSystem>();
        var worldData = new TagCompound();
        world.SaveWorldData(worldData);
        Player player = ReloadEarnedCultivationFiles(check, completed, "GoldenCore");
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native Golden Core reload preserves both earned completions and their spirit capacity");
        try
        {
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native completed Golden Core reconnect initializes authority");
            int scroll = ModContent.ItemType<OldHeavenDaoScroll>();
            AuditArchiveCommissionScroll(check, player, scroll);
            int scrollSlot = player.selectedItem;
            NPC.downedPlantBoss = false;
            check(DownedBossSystem.DownedBosses.Remove(swordSoul),
                "native archive reward follows an earned Sword Soul victory before testing the missing gate");
            CultivationItemTransactions.HandleRequest(player, scrollSlot, scroll);
            check(state.GetBreakthroughFailure(CultivationStage.NascentSoul) == "BreakthroughRequiresPlantera"
                && state.CaptureSnapshot() == expected && player.inventory[scrollSlot].stack == 1,
                "native reloaded Golden Core character retains the scroll before Plantera");

            NPC.downedPlantBoss = true;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, scrollSlot, scroll);
            check(state.GetBreakthroughFailure(CultivationStage.NascentSoul) == "BreakthroughRequiresTrial"
                && state.CaptureSnapshot() == expected && player.inventory[scrollSlot].stack == 1,
                "native Plantera alone leaves the Formless Sword Soul gate and the scroll intact");

            DownedBossSystem.DownedBosses.Add(swordSoul);
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, scrollSlot, scroll);
            var advanced = state.CaptureSnapshot();
            check(player.inventory[scrollSlot].IsAir && state.cultivationStage == CultivationStage.NascentSoul
                && state.tribulationKind == XianXiaPlayer.TribulationKind.HeartDemon && state.TribulationSession > 0
                && advanced.Comprehension == expected.Comprehension && advanced.ClearedStages == expected.ClearedStages,
                "native eligible reconnect consumes the scroll and starts the Nascent Soul Heart Demon trial");
            check(state.maxSpiritualEnergy == XianXiaPlayer.GetMaxSpiritualEnergy(CultivationStage.NascentSoul) + expected.Comprehension * 5,
                "native Nascent Soul breakthrough immediately retains both earned comprehension bonuses");
            AuditEarnedNascentSoulTrial(check, state);
            AuditEarnedNascentSoulReconnect(check, state);
        }
        finally
        {
            Main.player[player.whoAmI] = completed.Player;
            NPC.downedPlantBoss = planteraDowned;
            world.LoadWorldData(worldData);
            typeof(DownedBossSystem).GetProperty(nameof(DownedBossSystem.SectReputation))!.SetValue(null, reputation);
        }
    }

    private static void AuditArchiveCommissionScroll(Action<bool, string> check, Player player, int scroll)
    {
        const string swordSoul = "formless_sword_soul", commission = "archive_scroll_spirit_trial";
        int slot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        NPC originalNpc = Main.npc[slot];
        int originalTalk = player.talkNPC, mode = Main.netMode, local = Main.myPlayer;
        Item[] originalItems = (Item[])Main.item.Clone();
        int[] reuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            var npc = new NPC();
            Main.npc[slot] = npc;
            npc.SetDefaults(ModContent.NPCType<ArchiveScrollSpirit>());
            npc.whoAmI = slot;
            npc.active = true;
            npc.Center = player.Center;
            player.SetTalkNPC(slot);
            var archivist = (ArchiveScrollSpirit)npc.ModNPC;
            check(archivist.CanTownNPCSpawn(0), "native reloaded Golden Core realm qualifies the Archive Scroll Spirit to move in");
            DownedBossSystem.ClaimedCommissions.Remove(commission);
            DownedBossSystem.DownedBosses.Remove(swordSoul);
            Item[] ScrollDrops() => Main.item.Where(item => item.active && item.type == scroll && !existingItems.Contains(item)).ToArray();
            archivist.ClaimCommissionOnServer(player);
            check(!DownedBossSystem.ClaimedCommissions.Contains(commission) && ScrollDrops().Length == 0,
                "native archive commission withholds its breakthrough scroll before Formless Sword Soul");

            AuditFormlessSwordSoulDefeat(check, player);
            int reputation = DownedBossSystem.SectReputation;
            archivist.ClaimCommissionOnServer(player);
            archivist.ClaimCommissionOnServer(player);
            Item[] drops = ScrollDrops();
            check(DownedBossSystem.ClaimedCommissions.Contains(commission) && DownedBossSystem.SectReputation == reputation + 16
                && drops.Length == 1 && drops[0].stack == 1 && drops[0].playerIndexTheItemIsReservedFor == player.whoAmI,
                "native archive commission reserves exactly one breakthrough scroll and pays reputation once");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Item remaining = player.GetItem(player.whoAmI, drops.Single().Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
            int scrollSlot = Array.FindIndex(player.inventory, 0, 10, item => item.type == scroll && !item.IsAir);
            check(remaining.IsAir && scrollSlot >= 0, "native archive reward reaches the reloaded character's hotbar");
            player.selectedItem = scrollSlot;
        }
        finally
        {
            Main.npc[slot] = originalNpc;
            player.SetTalkNPC(originalTalk);
            originalItems.CopyTo(Main.item, 0);
            reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static void AuditFormlessSwordSoulDefeat(Action<bool, string> check, Player player)
    {
        const string swordSoul = "formless_sword_soul", marshJiao = "thunder_marsh_jiao";
        bool planteraDowned = NPC.downedPlantBoss;
        bool marshDowned = DownedBossSystem.DownedBosses.Contains(marshJiao);
        int difficulty = Main.GameMode;
        Vector2 center = player.Center;
        int slot = player.selectedItem;
        var state = player.GetModPlayer<XianXiaPlayer>();
        int cooldown = state.BossSummonCooldown;
        int x = Main.spawnTileX, y = Main.spawnTileY;
        const int width = 18, height = 10;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + 4 + column, y + 4 + row]);

        try
        {
            NPC.downedPlantBoss = true;
            Main.GameMode = 0;
            DownedBossSystem.DownedBosses.Add(marshJiao);
            ushort brick = (ushort)ModContent.TileType<SectRuinConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + 4 + column, y + 4 + row];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }

            player.Center = new Vector2(x * 16, y * 16 - 32);
            player.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<TenThousandSectsRuinsBiome>(), "native artificial sect ruins qualify the Golden Core character's summon site");
            var summon = ModContent.GetInstance<SummonSectTrialToken>();
            AuditCraftSwordSoulSummon(check, player, slot, summon.Type);
            state.BossSummonCooldown = 0;
            int summonSlot = player.selectedItem;
            BossSummonTransactions.HandleRequest(player, summonSlot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[summonSlot].IsAir && bosses.Length == 1,
                "native sect ruins summon consumes the token and creates one Formless Sword Soul");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(swordSoul),
                "native Formless Sword Soul defeat establishes the actual archive commission prerequisite");
        }
        finally
        {
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + 4 + column, y + 4 + row]);
            player.Center = center;
            player.GetModPlayer<ServerBiomePlayer>().ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            NPC.downedPlantBoss = planteraDowned;
            Main.GameMode = difficulty;
            player.selectedItem = slot;
            state.BossSummonCooldown = cooldown;
            if (!marshDowned) DownedBossSystem.DownedBosses.Remove(marshJiao);
        }
    }

    private static void AuditCraftSwordSoulSummon(Action<bool, string> check, Player player, int slot, int summonType)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        bool altar = player.adjTile[TileID.DemonAltar], mouseLeft = Main.mouseLeft, release = Main.mouseLeftRelease;
        Item mouseItem = Main.mouseItem;
        var cultivator = ModContent.GetInstance<ObsessedSwordCultivator>();
        int token = ModContent.ItemType<SectTrialToken>();
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        Item reward = null;
        try
        {
            var spawn = new NPCSpawnInfo { Player = player };
            check(!DownedBossSystem.DownedBosses.Contains("formless_sword_soul") && cultivator.SpawnChance(spawn) > 0f,
                "native sect ruins offer trial-token enemies before Formless Sword Soul is defeated");
            for (int attempt = 0; attempt < 48 && reward == null; attempt++)
            {
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int enemySlot = NPC.NewNPC(new EntitySource_Misc("SwordSoulIngredientAudit"),
                    (int)player.Center.X, (int)player.Center.Y, cultivator.Type);
                if (enemySlot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the sect ruins ingredient audit");
                NPC enemy = Main.npc[enemySlot];
                player.ApplyDamageToNPC(enemy, enemy.life + 100, 0f, 1, false, DamageClass.Generic);
                reward = Main.item.FirstOrDefault(item => item.active && item.type == token && !existing.Contains(item));
            }
            check(reward != null, "native pre-boss sect ruins enemy loot supplies a trial token");
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            int tokenCount = reward!.stack;
            Item remaining = player.GetItem(player.whoAmI, reward.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
            reward.TurnToAir();
            check(remaining.IsAir && player.inventory.Take(58).Where(item => item.type == token).Sum(item => item.stack) == tokenCount,
                "native inventory accepts the actual sect enemy trial-token drop");

            int budget = AuditSupplyMissingSpiritStones(check, player, SwordSoulAuditStoneCost);
            Main.mouseItem = new Item();
            Recipe AvailableRecipe() => Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
                .FirstOrDefault(recipe => recipe.createItem.type == summonType);
            player.adjTile[TileID.DemonAltar] = false;
            Recipe.FindRecipes();
            check(AvailableRecipe() == null, "native Sword Soul recipe requires its altar with the full ingredients present");
            player.adjTile[TileID.DemonAltar] = true;
            Recipe.FindRecipes();
            Recipe recipe = AvailableRecipe();
            check(recipe != null, "native altar offers the Sword Soul summon with the earned trial token");
            Main.CraftItem(recipe!);
            int summonSlot = player.inventory[slot].IsAir ? slot : Array.FindIndex(player.inventory, 0, 58, item => item.IsAir);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, summonSlot);
            check(player.inventory[summonSlot].type == summonType && player.inventory[summonSlot].stack == 1
                && Main.mouseItem.IsAir && player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack)
                    == budget - SwordSoulAuditStoneCost
                && player.inventory.Take(58).Where(item => item.type == token).Sum(item => item.stack) == tokenCount - 1,
                "native Sword Soul crafting spends one earned token and twenty-five stones for one summon");
            player.selectedItem = summonSlot;
        }
        finally
        {
            player.adjTile[TileID.DemonAltar] = altar;
            Main.mouseItem = mouseItem;
            Main.mouseLeft = mouseLeft;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private const int SwordSoulAuditStoneCost = 25;
    private const int GuardianAuditStoneCost = 34;
    private const int InspectorAuditStoneCost = 37;

    private static int AuditSupplyMissingSpiritStones(Action<bool, string> check, Player player, int cost)
    {
        int stone = ModContent.ItemType<LowGradeSpiritStone>();
        int reserve = player.inventory.Take(58).Where(item => item.type == stone).Sum(item => item.stack);
        if (reserve >= cost) return reserve;

        int slot = Array.FindIndex(player.inventory, 0, 58, item => item.IsAir);
        check(slot >= 0, "native summon audit has inventory space for any spirit stone shortfall");
        player.inventory[slot] = new Item(stone, cost - reserve);
        return cost;
    }
}
