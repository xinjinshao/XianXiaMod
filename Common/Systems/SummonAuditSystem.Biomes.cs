using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Common.Players;
using XianXia.Common.Items;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Construction;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditBiomeLocalization(Action<bool, string> check)
    {
        var wall = ModContent.GetInstance<BlackFurnaceWall>();
        var biomes = wall.Mod.GetContent<ModBiome>().ToArray();
        check(biomes.Length == 8, "native biome dialogue localization covers all eight registered biomes");

        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                bool chinese = culture == GameCulture.CultureName.Chinese;
                foreach (var biome in biomes)
                {
                    string display = biome.DisplayName.Value;
                    string dialogue = Language.GetTextValue(((IShoppingBiome)biome).NameKey);
                    check(!display.Contains("Mods.XianXia.") &&
                        (chinese ? display.Any(character => character >= '\u4e00' && character <= '\u9fff') : display.Length > 0) &&
                        dialogue == (chinese ? display : $"the {display} Biome"),
                        $"native shopping biome {biome.Name} resolves its {culture} dialogue name ({dialogue})");
                }
                string mapName = Language.GetTextValue($"Mods.{wall.Mod.Name}.Walls.{wall.Name}.MapEntry");
                check(mapName == (chinese ? "玄炉墙" : "Black Furnace Wall"),
                    $"native black furnace wall resolves its {culture} map name ({mapName})");
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }

    private static void AuditConstructionTooltips(Action<bool, string> check)
    {
        var blocks = new (int Type, int Threshold)[] {
            (ModContent.ItemType<SpiritVeinBiomeBlock>(), 40), (ModContent.ItemType<GreenwoodBiomeBlock>(), 120),
            (ModContent.ItemType<FurnaceBiomeBlock>(), 120), (ModContent.ItemType<ThunderBiomeBlock>(), 100),
            (ModContent.ItemType<StarAbyssBiomeBlock>(), 140), (ModContent.ItemType<SectRuinBiomeBlock>(), 180),
            (ModContent.ItemType<FallenHeavenBiomeBlock>(), 160), (ModContent.ItemType<MoonboneBiomeBlock>(), 200)
        };
        var oldCulture = Language.ActiveCulture;
        var oldProgress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                var counts = ModContent.GetInstance<GeneratedBiomeTileCountSystem>();
                var spiritVein = ModContent.GetInstance<SpiritVeinTileCountSystem>();
                AuditBiomeBrickProgress<SpiritVeinBiomeBlock>(check, ShallowSpiritVeinsBiome.RequiredTiles, ref spiritVein.spiritVeinTileCount);
                AuditBiomeBrickProgress<GreenwoodBiomeBlock>(check, GreenwoodHerbGardenBiome.RequiredTiles, ref counts.greenwoodHerbGardenBiomeTileCount);
                AuditBiomeBrickProgress<FurnaceBiomeBlock>(check, SunkenFurnaceVeinBiome.RequiredTiles, ref counts.sunkenFurnaceVeinBiomeTileCount);
                AuditBiomeBrickProgress<ThunderBiomeBlock>(check, ThunderMarshCloudsBiome.RequiredTiles, ref counts.thunderMarshCloudsBiomeTileCount);
                AuditBiomeBrickProgress<StarAbyssBiomeBlock>(check, StarAbyssRiftBiome.RequiredTiles, ref counts.starAbyssRiftBiomeTileCount);
                AuditBiomeBrickProgress<SectRuinBiomeBlock>(check, TenThousandSectsRuinsBiome.RequiredTiles, ref counts.tenThousandSectsRuinsBiomeTileCount);
                AuditBiomeBrickProgress<FallenHeavenBiomeBlock>(check, FallenHeavenPalaceBiome.RequiredTiles, ref counts.fallenHeavenPalaceBiomeTileCount);
                AuditBiomeBrickProgress<MoonboneBiomeBlock>(check, MoonboneAbyssBiome.RequiredTiles, ref counts.moonboneAbyssBiomeTileCount);
                foreach (int itemType in new[] { ModContent.ItemType<SwordTabletPlaceable>(), ModContent.ItemType<SingingThunderStonePlaceable>(),
                    ModContent.ItemType<RiftMembranePlaceable>(), ModContent.ItemType<BrokenHeavenTabletPlaceable>(),
                    ModContent.ItemType<ArchiveLightPillarPlaceable>() })
                {
                    var item = new Item(itemType);
                    var lines = new List<TooltipLine>();
                    item.ModItem.ModifyTooltips(lines);
                    int requiredPick = TileLoader.GetTile(item.createTile).MinPick;
                    var data = TileObjectData.GetTileData(item.createTile, 0);
                    string expected = Language.GetTextValue("Mods.XianXia.ConstructionGuide.RecoveryPickPower", requiredPick);
                    check(lines.Count == 2 && lines[1].Name == "RecoveryPickPower" && lines[1].Text == expected
                        && expected.Contains($"{requiredPick}%") && !expected.Contains("Mods.XianXia."),
                        $"native {culture} recovery tooltip matches the placed tile's registered pickaxe power");
                    string footprint = Language.GetTextValue("Mods.XianXia.ConstructionGuide.ObjectFootprint", data.Width, data.Height);
                    string description = item.ModItem.GetLocalization("Tooltip").Value;
                    check(lines[0].Name == "ObjectFootprint" && lines[0].Text == footprint && !footprint.Contains("Mods.XianXia.")
                        && !string.IsNullOrWhiteSpace(description) && !description.Contains('\n'),
                        $"native {culture} tooltip adds the registered footprint once and preserves the object description");
                }
                foreach (var (type, threshold) in blocks)
                {
                    var recipe = Main.recipe.Take(Recipe.numRecipes).Single(entry => entry.createItem.type == type && !entry.Disabled);
                    var item = new Item(type);
                    int output = recipe.createItem.stack;
                    int batches = (threshold + output - 1) / output;
                    var baseMaterial = recipe.requiredItem[0];
                    var catalyst = recipe.requiredItem[1];
                    foreach (bool unlocked in new[] { false, true })
                    {
                        Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = unlocked;
                        var lines = new List<TooltipLine>();
                        item.ModItem.ModifyTooltips(lines);
                        string workbench = Lang.GetItemNameValue(ItemID.WorkBench);
                        string activation = Language.GetTextValue("Mods.XianXia.ConstructionGuide.Activation", threshold, batches, output, workbench);
                        string materials = Language.GetTextValue("Mods.XianXia.ConstructionGuide.Materials",
                            Lang.GetItemNameValue(baseMaterial.type), baseMaterial.stack * batches,
                            Lang.GetItemNameValue(catalyst.type), catalyst.stack * batches);
                        check(lines.Any(line => line.Name == "BiomeActivation" && line.Text == activation)
                            && lines.Any(line => line.Name == "BiomeMaterials" && line.Text == materials)
                            && recipe.HasTile(TileID.WorkBenches) && activation.Contains(workbench)
                            && !activation.Contains("Mods.XianXia.") && !materials.Contains("Mods.XianXia."),
                            "native construction tooltip matches the registered workstation, recipe and activation threshold");
                        var gate = recipe.Conditions.SingleOrDefault(condition => !condition.IsMet());
                        var locks = lines.Where(line => line.Name == "BiomeRecipeGate").ToArray();
                        check(gate == null ? locks.Length == 0 : locks.Length == 1 && locks[0].Text ==
                            Language.GetTextValue("Mods.XianXia.ConstructionGuide.RecipeGate", gate.Description.Value),
                            "native construction tooltip follows the actual world crafting condition");
                        if (item.ModItem is MoonboneBiomeBlock)
                        {
                            string enemy = Lang.GetNPCNameValue(ModContent.NPCType<MoonboneCultivator>());
                            string drop = Lang.GetItemNameValue(ModContent.ItemType<Moonbone>());
                            var hunt = lines.Single(line => line.Name == "MoonboneHunt");
                            string gateText = culture == GameCulture.CultureName.Chinese ? "击败月亮领主后" : "After defeating Moon Lord";
                            check(hunt.Text.Contains(enemy, StringComparison.Ordinal)
                                && hunt.Text.Contains(drop, StringComparison.Ordinal)
                                && hunt.Text.Contains(gateText, StringComparison.Ordinal)
                                && !hunt.Text.Contains("Mods.XianXia.") && !hunt.Text.Contains("{"),
                                "native Moonbone brick tooltip identifies the hunt, material and world gate before and after unlocking");
                        }
                    }
                }
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(oldCulture);
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = oldProgress;
        }
    }

    private static void AuditBiomeBrickProgress<TBrick>(Action<bool, string> check, int threshold, ref int tileCount)
        where TBrick : ConstructedBiomeBlock
    {
        var brick = new Item(ModContent.ItemType<TBrick>()).ModItem;
        var previous = (Main.netMode, Main.myPlayer, Main.gameMenu, Main.player[0], Main.mouseItem, tileCount, NPC.downedMoonlord);
        try
        {
            Main.gameMenu = false;
            Main.myPlayer = 0;
            Main.player[0] = new Player { active = true, Center = new Vector2(320, 320) };
            foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
            {
                Main.netMode = mode;
                foreach (int count in new[] { 0, threshold - 1, threshold, threshold + 1 })
                {
                    tileCount = count;
                    var lines = new List<TooltipLine>();
                    brick.ModifyTooltips(lines);
                    string key = count < threshold ? "BiomeProgress" : "BiomeReady";
                    string expected = Language.GetTextValue("Mods.XianXia.ConstructionGuide." + key,
                        count, threshold, Math.Max(0, threshold - count));
                    check(lines.Single(line => line.Name == "BiomeProgress").Text == expected
                        && expected.Contains($"{count}/{threshold}") && !expected.Contains("Mods.XianXia."),
                        $"native {brick.Name} reports live local scene counts below, at and above the threshold");
                }
            }
            if (brick is MoonboneBiomeBlock)
            {
                var actor = Main.LocalPlayer;
                var recipe = Main.recipe.Take(Recipe.numRecipes).Single(candidate => !candidate.Disabled && candidate.createItem.type == brick.Type);
                int output = recipe.createItem.stack;
                tileCount = threshold - 6;
                actor.inventory[0] = new Item(brick.Type, 2);
                actor.inventory[58] = new Item(brick.Type, 20);
                Main.mouseItem = new Item(brick.Type, 20);
                foreach (bool unlocked in new[] { false, true })
                {
                    NPC.downedMoonlord = unlocked;
                    var lines = new List<TooltipLine>();
                    brick.ModifyTooltips(lines);
                    string key = unlocked ? "BiomeInventoryCraft" : "BiomeInventory";
                    check(lines.Single(line => line.Name == "BiomeInventory").Text
                        == Language.GetTextValue("Mods.XianXia.ConstructionGuide." + key, 2, 6, 1, output),
                        "native construction inventory guidance uses carried blocks and respects the world crafting gate");
                }
                actor.inventory[1] = new Item(brick.Type, 4);
                var ready = new List<TooltipLine>();
                brick.ModifyTooltips(ready);
                check(ready.Single(line => line.Name == "BiomeInventory").Text
                    == Language.GetTextValue("Mods.XianXia.ConstructionGuide.BiomeInventoryReady", 6, 6)
                    && actor.inventory[0].stack == 2 && actor.inventory[1].stack == 4 && Main.mouseItem.stack == 20,
                    "native split carried bricks suppress batch guidance without moving inventory or cursor items");
            }
            Main.player[0].ghost = true;
            var hidden = new List<TooltipLine>();
            brick.ModifyTooltips(hidden);
            check(hidden.All(line => line.Name != "BiomeProgress"),
                $"native {brick.Name} suppresses local scene progress for spectators");
            Main.player[0].ghost = false;
            Main.netMode = NetmodeID.Server;
            hidden.Clear();
            brick.ModifyTooltips(hidden);
            check(hidden.All(line => line.Name != "BiomeProgress"),
                $"native {brick.Name} does not present client scene counts on the server");
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.gameMenu, Main.player[0], Main.mouseItem, tileCount, NPC.downedMoonlord) = previous;
        }
    }

    private static void AuditGhostBossRequests(Action<bool, string> check)
    {
        var actor = new Player { active = true, whoAmI = 0, selectedItem = 0 };
        Main.player[0] = actor;
        var state = actor.GetModPlayer<XianXiaPlayer>();
        check(state.TryInitializeNetwork(state.CaptureSnapshot() with { Discovered = true }), "native summon sender initialized");
        const string key = "Mods.XianXia.Progression.BossSummonGhost";
        var summons = ModContent.GetInstance<BlackFurnaceWall>().Mod.GetContent<ModItem>().OfType<CultivationBossSummonItem>().ToArray();
        check(summons.Length == 12 && Language.Exists(key), "native ghost gate covers twelve summons with localized feedback");
        foreach (var template in summons)
        {
            actor.ghost = false;
            var item = actor.inventory[0] = new Item(template.Type, 2);
            var summon = (CultivationBossSummonItem)item.ModItem;
            using var request = new MemoryStream();
            using var writer = new BinaryWriter(request);
            writer.Write((byte)6);
            writer.Write((byte)0);
            writer.Write(item.type);
            request.Position = 0;
            actor.ghost = true;
            using var reader = new BinaryReader(request);
            summon.Mod.HandlePacket(reader, 0);
            check(state.BossSummonCooldown == 0 && item.stack == 2 && actor.inventory[0] == item
                && !NPC.AnyNPCs(summon.BossType), $"native delayed ghost request has no cost or spawn for {summon.Name}");
            check(BossSummonTransactions.PreviewEligibilityFailure(actor, summon)?.ToString() == Language.GetTextValue(key)
                && !BossSummonTransactions.TrySummon(actor, summon), $"native ghost preview and execution agree for {summon.Name}");
        }
    }

    private static void AuditLocalSummonSiteRefresh(Action<bool, string> check)
    {
        var counts = ModContent.GetInstance<GeneratedBiomeTileCountSystem>();
        var biome = ModContent.GetInstance<MoonboneAbyssBiome>();
        var player = new Player { active = true, whoAmI = 0 };
        var state = player.GetModPlayer<XianXiaPlayer>();
        state.SummonFailureSink = _ => { };
        var previous = (Main.netMode, Main.myPlayer, Main.dayTime, Main.hardMode, NPC.downedPlantBoss,
            NPC.downedGolemBoss, NPC.downedMoonlord, counts.moonboneAbyssBiomeTileCount);
        int summon = ModContent.ItemType<SummonMoonboneRitualTalismanOldHeavenDaoCore>();
        const string boss = "old_heaven_dao_core";
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = player.whoAmI;
            Main.dayTime = false;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            counts.moonboneAbyssBiomeTileCount = MoonboneAbyssBiome.RequiredTiles;
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            counts.moonboneAbyssBiomeTileCount--;
            check(player.InModBiome(biome) && !BossSummonRules.CanUseGeneratedBossSummon(player, boss)
                && SectLedger.ArenaRecipeGuidance(summon, player).Length > 0,
                "native local summon and ledger reject a removed arena tile before the stored biome flag updates");

            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            counts.moonboneAbyssBiomeTileCount++;
            check(!player.InModBiome(biome) && BossSummonRules.CanUseGeneratedBossSummon(player, boss)
                && SectLedger.ArenaRecipeGuidance(summon, player).Length == 0,
                "native local summon and ledger accept a rebuilt arena before the stored biome flag updates");
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.dayTime, Main.hardMode, NPC.downedPlantBoss,
                NPC.downedGolemBoss, NPC.downedMoonlord, counts.moonboneAbyssBiomeTileCount) = previous;
        }
    }

    private static void AuditBiomeScans(Action<bool, string> check)
    {
        AuditBiomeLocalization(check);
        AuditConstructionTooltips(check);
        AuditLocalSummonSiteRefresh(check);
        AuditConstructedBiome<GreenwoodBiomeBlock, GreenwoodConstructedTile, GreenwoodHerbGardenBiome, HerbGardenVineSpirit>(
            check, GreenwoodHerbGardenBiome.RequiredTiles, 0,
            (ModContent.GetInstance<SummonGardenBrokenKey>(), false),
            (ModContent.GetInstance<SummonSectTrialTokenGreenwoodMedicineKingEcho>(), false));
        AuditConstructedBiome<FurnaceBiomeBlock, FurnaceConstructedTile, SunkenFurnaceVeinBiome, FurnaceAshGolem>(
            check, SunkenFurnaceVeinBiome.RequiredTiles, 0, (ModContent.GetInstance<SummonOldFurnaceEmber>(), false));
        AuditConstructedBiome<ThunderBiomeBlock, ThunderConstructedTile, ThunderMarshCloudsBiome, ThunderPatternHawk>(
            check, ThunderMarshCloudsBiome.RequiredTiles, 1,
            (ModContent.GetInstance<SummonThunderCallingJade>(), false),
            (ModContent.GetInstance<SummonThunderCallingJadeThunderMarshJiao>(), false));
        AuditConstructedBiome<StarAbyssBiomeBlock, StarAbyssConstructedTile, StarAbyssRiftBiome, StarEclipsedCultivator>(
            check, StarAbyssRiftBiome.RequiredTiles, 1, (ModContent.GetInstance<SummonStarAbyssMembrane>(), true));
        AuditConstructedBiome<SectRuinBiomeBlock, SectRuinConstructedTile, TenThousandSectsRuinsBiome, ObsessedSwordCultivator>(
            check, TenThousandSectsRuinsBiome.RequiredTiles, 2, (ModContent.GetInstance<SummonSectTrialToken>(), false));
        AuditConstructedBiome<FallenHeavenBiomeBlock, FallenHeavenConstructedTile, FallenHeavenPalaceBiome, CelestialPuppet>(
            check, FallenHeavenPalaceBiome.RequiredTiles, 3,
            (ModContent.GetInstance<SummonHeavenTabletRubbing>(), false),
            (ModContent.GetInstance<SummonHeavenTabletRubbingBrokenHeavenInspector>(), false));
        AuditConstructedBiome<MoonboneBiomeBlock, MoonboneConstructedTile, MoonboneAbyssBiome, MoonboneCultivator>(
            check, MoonboneAbyssBiome.RequiredTiles, 4,
            (ModContent.GetInstance<SummonMoonboneRitualTalisman>(), true),
            (ModContent.GetInstance<SummonMoonboneRitualTalismanOldHeavenDaoCore>(), true));
        Player[] previousPlayers = Main.player.Take(3).ToArray();
        RemoteClient[] previousClients = (RemoteClient[])Netplay.Clients.Clone();
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        bool[] previousBroadcast = NetMessage.buffer.Take(3).Select(buffer => buffer.broadcast).ToArray();
        int tx = Main.maxTilesX / 2, ty = 20;
        int[] types = { ModContent.TileType<SwordTabletTile>(), ModContent.TileType<SingingThunderStoneTile>(), ModContent.TileType<RiftMembraneTile>() };
        var tiles = new List<(int X, bool HasTile, ushort Type)>();
        for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tiles.Add((tx + i, tile.HasTile, tile.TileType)); }
        try {
            Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = new AuditOutputSocket(i < 3), IsActive = i < 3, State = i < 3 ? 10 : 0 };
            AuditGhostBossRequests(check);
            for (int i = 0; i < 3; i++) {
                NetMessage.buffer[i].broadcast = true;
                Main.player[i] = new Player { whoAmI = i, active = true, dead = false };
                Main.player[i].Center = new Vector2((tx + (i == 1 ? Main.buffScanAreaWidth * 2 : i) + 0.5f) * 16, (ty + 0.5f) * 16);
                foreach (int tileType in types) check(Main.player[i].GetModPlayer<ServerBiomePlayer>().Count(tileType) == 0, "native biome scan fixture starts without nearby test objects");
            }
            for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tile.HasTile = true; tile.TileType = (ushort)types[i / 2]; }
            var caches = new BiomeScanCacheSystem(); caches.OnWorldLoad();
            int buff = ModContent.BuffType<global::XianXia.Content.Buffs.TribulationResistanceBuff>();
            int pressureStep = Main.GameUpdateCount % 120 == 0 ? 1 : 0;
            for (int i = 0; i < 3; i++) {
                Player actor = Main.player[i]; var state = actor.GetModPlayer<XianXiaPlayer>();
                state.spiritPressure = 50; state.spiritualEnergyRegenBonus = 0;
                actor.GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
                bool near = i != 1;
                foreach (int tileType in types) check(actor.GetModPlayer<ServerBiomePlayer>().Count(tileType) == (near ? 2 : 0), "native per-player tile scan counts two objects independently");
                check(state.spiritualEnergyRegenBonus == (near ? 1 : 0), "native nearby thunder stones grant one regen bonus without stacking");
                check(state.spiritPressure == 50 + (near ? pressureStep : 0), "native nearby rift objects apply bounded pressure only at cadence");
                check(actor.HasBuff(buff) == near, "native sword tablets apply registered resistance buff only nearby");
            }
            var buffOutput = (AuditOutputSocket)Netplay.Clients[0].Socket;
            byte[][] resistancePackets = buffOutput.Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff).ToArray();
            check(resistancePackets.Length == 1, "native server sword tablet sends one registered buff packet to the owner; captured=" + string.Join(",", buffOutput.Sent.Select(packet => packet.Length > 3 ? $"{packet[2]}:{packet[3]}" : "short")));
            Player buffActor = Main.player[0]; var buffEffects = buffActor.GetModPlayer<BiomeObjectEffectsPlayer>();
            int buffIndex = buffActor.FindBuffIndex(buff);
            check(buffIndex >= 0 && buffActor.buffTime[buffIndex] == BiomeObjectEffectsPlayer.SwordBuffDuration, "native server applies thirty-frame sword buff lease");
            buffEffects.PostUpdateEquips();
            check(buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 1, "native healthy sword buff does not broadcast each frame");
            buffActor.buffTime[buffIndex] = BiomeObjectEffectsPlayer.SwordBuffRefreshThreshold;
            buffEffects.PostUpdateEquips();
            check(buffActor.buffTime[buffIndex] == BiomeObjectEffectsPlayer.SwordBuffDuration
                && buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 2, "native sword buff refresh threshold emits one renewal");
            buffActor.buffTime[buffIndex] = 180; buffEffects.PostUpdateEquips();
            check(buffActor.buffTime[buffIndex] == 180 && buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 2,
                "native sword tablet neither shortens a longer resistance buff nor resends it");
            var savedConnection = Netplay.Connection;
            try {
                Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = 0; Netplay.Connection = new RemoteServer();
                var buffReceiver = new Player { whoAmI = 0, active = true, dead = false }; Main.player[0] = buffReceiver;
                byte[] payload = resistancePackets[0].Skip(2).ToArray();
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = new System.IO.BinaryReader(new System.IO.MemoryStream(payload)) };
                try { buffer.GetData(0, payload.Length, out int messageType); check(messageType == MessageID.AddPlayerBuff, "official owner decoder parses server sword buff packet"); }
                finally { buffer.reader.Dispose(); }
                int receivedBuff = buffReceiver.FindBuffIndex(buff);
                check(receivedBuff >= 0 && buffReceiver.buffTime[receivedBuff] == BiomeObjectEffectsPlayer.SwordBuffDuration, "official owner decoder applies registered sword resistance with usable duration");
                var clientState = buffReceiver.GetModPlayer<XianXiaPlayer>(); clientState.ResetEffects(); clientState.spiritPressure = 50;
                ModContent.GetInstance<global::XianXia.Content.Buffs.TribulationResistanceBuff>().Update(buffReceiver, ref receivedBuff);
                check(Math.Abs(buffReceiver.endurance - 0.08f) < 0.0001f && clientState.spiritPressure == 50, "native received buff grants client defense without mutating authoritative pressure");
            } finally { Main.player[0] = buffActor; Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers; Netplay.Connection = savedConnection; }
            var authorityState = buffActor.GetModPlayer<XianXiaPlayer>(); authorityState.spiritPressure = 50; buffActor.endurance = 0;
            ModContent.GetInstance<global::XianXia.Content.Buffs.TribulationResistanceBuff>().Update(buffActor, ref buffIndex);
            check(Math.Abs(buffActor.endurance - 0.08f) < 0.0001f && authorityState.spiritPressure == 49, "native authority resistance buff applies defense and pressure reduction");

            Vector2 buffCenter = buffActor.Center; buffActor.Center = Main.player[1].Center;
            buffActor.buffTime[buffIndex] = 15; buffEffects.PostUpdateEquips();
            check(buffActor.buffTime[buffIndex] == 15 && buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 2,
                "native leaving sword tablet range stops buff renewal");
            buffActor.Center = buffCenter;
            buffActor.buffImmune[buff] = true;
            buffEffects.PostUpdateEquips();
            check(buffActor.buffTime[buffIndex] == 15
                && buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 2,
                "native existing sword lease blocked by immunity keeps its remaining time without sending a refresh");
            buffActor.ClearBuff(buff); buffEffects.PostUpdateEquips();
            check(!buffActor.HasBuff(buff) && buffOutput.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff) == 2,
                "native immune player receives neither resistance buff nor misleading packet");
            buffActor.buffImmune[buff] = false;
            for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tile.HasTile = false; }
            check(Main.player[0].GetModPlayer<ServerBiomePlayer>().Count(types[0]) == 2, "native tile counts retain the normal same-tick scan cache");
            foreach (string reset in new[] { "load", "unload", "disconnect", "initialize", "enter", "death", "ghost" }) {
                Player actor = Main.player[0]; var effects = actor.GetModPlayer<BiomeObjectEffectsPlayer>(); var scan = actor.GetModPlayer<ServerBiomePlayer>();
                // Prime with actual loaded tile storage, then remove without advancing the world clock.
                for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tile.HasTile = true; }
                scan.Initialize(); effects.Initialize();
                check(scan.Count(types[0]) == 2, "native lifecycle fixture primes real tile cache"); effects.PostUpdateEquips();
                for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tile.HasTile = false; }
                switch (reset) {
                    case "load": caches.OnWorldLoad(); break;
                    case "unload": caches.OnWorldUnload(); break;
                    case "disconnect": actor.active = false; caches.PostUpdatePlayers(); actor.active = true; break;
                    case "initialize": scan.Initialize(); effects.Initialize(); break;
                    case "enter": scan.OnEnterWorld(); effects.OnEnterWorld(); break;
                    case "ghost":
                        actor.ghost = true;
                        caches.PostUpdatePlayers();
                        actor.ghost = false;
                        break;
                    case "death":
                        actor.dead = true;
                        scan.UpdateDead(); effects.UpdateDead();
                        check(scan.Count(types[0]) == 0, "native dead player cannot prime a server biome cache");
                        actor.dead = false;
                        break;
                }
                var state = actor.GetModPlayer<XianXiaPlayer>(); state.spiritualEnergyRegenBonus = 0; state.spiritPressure = 50;
                Array.Clear(actor.buffType); Array.Clear(actor.buffTime);
                effects.PostUpdateEquips();
                check(scan.Count(types[0]) == 0 && state.spiritualEnergyRegenBonus == 0 && state.spiritPressure == 50 && !actor.HasBuff(buff), "native lifecycle invalidation refreshes removed objects without old effects");
            }
            Player subject = Main.player[0];
            for (int i = 0; i < 6; i++) { Tile tile = Main.tile[tx + i, ty]; tile.HasTile = true; }
            subject.GetModPlayer<BiomeObjectEffectsPlayer>().Initialize(); subject.GetModPlayer<ServerBiomePlayer>().Initialize();
            subject.dead = true; subject.GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
            check(subject.GetModPlayer<XianXiaPlayer>().spiritualEnergyRegenBonus == 0 && !subject.HasBuff(buff), "native dead player receives no nearby object effects");
            subject.dead = false;
            subject.ghost = true;
            var exposure = subject.GetModPlayer<BiomeEffectsPlayer>();
            exposure.starAbyssCorruption = 1799;
            exposure.thunderCloudTimer = 419;
            exposure.PostUpdate();
            subject.GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
            check(subject.GetModPlayer<ServerBiomePlayer>().Count(types[0]) == 0
                && subject.GetModPlayer<XianXiaPlayer>().spiritualEnergyRegenBonus == 0 && !subject.HasBuff(buff)
                && exposure.starAbyssCorruption == 0 && exposure.thunderCloudTimer == 0,
                "native active ghost skips nearby effects and clears both exposure timers before a strike");
            subject.ghost = false;
            check(subject.GetModPlayer<ServerBiomePlayer>().Count(types[0]) == 2,
                "native leaving ghost mode scans the current terrain immediately");
            Main.netMode = NetmodeID.MultiplayerClient;
            subject.GetModPlayer<BiomeObjectEffectsPlayer>().PostUpdateEquips();
            check(subject.GetModPlayer<ServerBiomePlayer>().Count(types[0]) == 0 && subject.GetModPlayer<XianXiaPlayer>().spiritualEnergyRegenBonus == 0 && !subject.HasBuff(buff), "native client cannot apply server biome scans or object effects");
        } finally {
            foreach (var saved in tiles) { Tile tile = Main.tile[saved.X, ty]; tile.HasTile = saved.HasTile; tile.TileType = saved.Type; }
            for (int i = 0; i < previousPlayers.Length; i++) Main.player[i] = previousPlayers[i];
            previousClients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < 3; i++) NetMessage.buffer[i].broadcast = previousBroadcast[i];
            Main.netMode = previousMode; Main.myPlayer = previousLocal;
        }
        check(tiles.All(saved => Main.tile[saved.X, ty].HasTile == saved.HasTile && Main.tile[saved.X, ty].TileType == saved.Type)
            && Main.player.Take(3).SequenceEqual(previousPlayers) && Netplay.Clients.SequenceEqual(previousClients)
            && Main.netMode == previousMode && Main.myPlayer == previousLocal
            && NetMessage.buffer.Take(3).Select(buffer => buffer.broadcast).SequenceEqual(previousBroadcast), "native biome audit restores tile fields player/client slots and engine context");
    }

    private static void AuditConstructedBiome<TItem, TTile, TBiome, TEnemy>(Action<bool, string> check, int threshold, int worldTier,
        params (CultivationBossSummonItem Item, bool NightOnly)[] summons)
        where TItem : ModItem where TTile : ModTile where TBiome : ModBiome where TEnemy : ModNPC
    {
        const int width = 80;
        const int y = 20;
        int x = Main.maxTilesX / 2 - width / 2;
        int top = y - (threshold - 1) / width;
        int type = new Item(ModContent.ItemType<TItem>()).createTile;
        string name = typeof(TBiome).Name;
        check(type == ModContent.TileType<TTile>(), $"native {name} block places the registered constructed tile");
        var saved = new List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int column = x - 2; column < x + width + 2; column++)
            for (int row = top - 2; row <= y + 3; row++)
                saved.Add((column, row, AuditTileSnapshot.Capture(Main.tile[column, row])));

        int previousMode = Main.netMode;
        bool previousDay = Main.dayTime;
        var previousBosses = DownedBossSystem.DownedBosses.ToArray();
        var previousProgress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        try
        {
            Main.netMode = NetmodeID.Server;
            DownedBossSystem.DownedBosses.UnionWith(new[] { "spirit_vein_wyrm", "garden_warden", "tribulation_cloud_avatar",
                "black_furnace_iron_golem", "thunder_marsh_jiao", "formless_sword_soul", "heaven_tablet_guardian",
                "broken_heaven_inspector", "moonbone_immortal" });
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) =
                (worldTier >= 1, worldTier >= 2, worldTier >= 3, worldTier >= 4);
            foreach (var cell in saved)
                Main.tile[cell.X, cell.Y].ClearEverything();
            for (int offset = 0; offset < width; offset++)
            {
                Tile support = Main.tile[x + offset, y + 1];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            var actor = new Player { active = true, Center = new Vector2((x + width / 2) * 16, (y - 4) * 16) };
            var distant = new Player { active = true, Center = actor.Center + new Vector2(Main.buffScanAreaWidth * 16, 0) };
            actor.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Tribulation;
            distant.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Tribulation;
            var scan = actor.GetModPlayer<ServerBiomePlayer>();
            var biome = ModContent.GetInstance<TBiome>();
            var enemy = ModContent.GetInstance<TEnemy>();
            var loader = LoaderManager.Get<BiomeLoader>();
            var spawn = new NPCSpawnInfo { Player = actor };
            check(!biome.IsBiomeActive(actor), $"native {name} fixture starts outside the natural biome");
            string wrongSite = Language.GetTextValue("Mods.XianXia.Progression.BossSummonSiteRequired", biome.DisplayName.Value);
            string wrongTime = Language.GetTextValue("Mods.XianXia.Progression.BossSummonNightRequired");
            void CheckSummons(Player player, bool validSite, string context)
            {
                // Isolate the location and time checks from the already-tested progress gates.
                var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                foreach (var (summon, nightOnly) in summons)
                {
                    Main.dayTime = false;
                    string nightFailure = BossSummonTransactions.PreviewEligibilityFailure(player, summon)?.ToString();
                    check(nightFailure == (validSite ? null : wrongSite),
                        $"native {summon.Name} checks location at night: {context}");
                    if (!validSite)
                        continue;

                    Main.dayTime = true;
                    string dayFailure = BossSummonTransactions.PreviewEligibilityFailure(player, summon)?.ToString();
                    check(dayFailure == (nightOnly ? wrongTime : null),
                        $"native {summon.Name} checks daylight in the active {name}");
                }
                (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            }

            for (int offset = 0; offset < threshold; offset++)
            {
                int column = x + offset % width;
                int row = y - offset / width;
                WorldGen.PlaceTile(column, row, type, mute: true);
                Tile placed = Main.tile[column, row];
                check(placed.HasTile && placed.TileType == type, $"native {name} brick placement succeeds at offset {offset}");
                if (offset < threshold - 2)
                    continue;

                scan.ResetScan();
                loader.UpdateBiomes(actor);
                bool active = offset == threshold - 1;
                check(scan.Count(type) == offset + 1 && actor.InModBiome<TBiome>() == active
                    && (enemy.SpawnChance(spawn) > 0f) == active,
                    $"native {name} and {enemy.Name} spawn respect the threshold with {offset + 1} placed bricks");
                CheckSummons(actor, active, $"{offset + 1} placed bricks");
                if (active)
                    CheckConstructedSummonRequests(check, actor, summons, wrongSite, validSite: true);
            }
            loader.UpdateBiomes(distant);
            check(!distant.InModBiome<TBiome>(), $"native {name} does not activate for a distant player");
            CheckSummons(distant, false, "distant player");
            if (worldTier > 0)
            {
                var unlockedProgress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
                (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) =
                    (worldTier > 1, worldTier > 2, worldTier > 3, false);
                check(actor.InModBiome<TBiome>() && enemy.SpawnChance(spawn) == 0f,
                    $"native {enemy.Name} rejects a constructed arena before its world unlock");
                (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = unlockedProgress;
            }
            int last = threshold - 1;
            int lastX = x + last % width, lastY = y - last / width;
            int blockItemType = ModContent.ItemType<TItem>();
            AuditPlacedItemRecovery(check, actor, lastX, lastY, blockItemType);
            loader.UpdateBiomes(actor);
            check(scan.Count(type) == threshold && actor.InModBiome<TBiome>(),
                $"native stationary {name} scan retains its last result within the cache interval after removal");
            scan.InvalidateScan();
            AuditServerArenaCorrection(check, actor, summons[0].Item.Type, blockItemType, threshold, actor.InModBiome<TBiome>());
            CheckConstructedSummonRequests(check, actor, summons, wrongSite, validSite: false);
            loader.UpdateBiomes(actor);
            check(scan.Count(type) == threshold - 1 && !actor.InModBiome<TBiome>() && enemy.SpawnChance(spawn) == 0f,
                $"native removal below the threshold disables {name} and its enemy spawn");
            CheckSummons(actor, false, "after removal");

            Item recovered = actor.inventory.Single(item => item.type == blockItemType && item.stack == 1);
            WorldGen.PlaceTile(lastX, lastY, recovered.createTile, mute: true);
            check(Main.tile[lastX, lastY].HasTile && Main.tile[lastX, lastY].TileType == type,
                $"native recovered {name} block replaces the missing terrain");
            loader.UpdateBiomes(actor);
            check(scan.Count(type) == threshold - 1 && !actor.InModBiome<TBiome>(),
                $"native stationary {name} scan retains its last result within the cache interval after rebuilding");
            CheckConstructedSummonRequests(check, actor, summons, wrongSite, validSite: true);
            Vector2 center = actor.Center;
            actor.Center += new Vector2(9 * 16, 0);
            scan.Count(type);
            actor.Center = center;
            loader.UpdateBiomes(actor);
            check(scan.Count(type) == threshold && actor.InModBiome<TBiome>() && enemy.SpawnChance(spawn) > 0f,
                $"native movement refreshes the rebuilt {name} and restores its enemy spawn eligibility");
            CheckSummons(actor, true, "after rebuilding");

            if (typeof(TBiome) == typeof(MoonboneAbyssBiome))
            {
                int natural = ModContent.TileType<MoonboneTile>();
                Main.tile[lastX, lastY].TileType = (ushort)natural;
                actor.Center += new Vector2(9 * 16, 0);
                scan.Count(natural);
                actor.Center = center;
                loader.UpdateBiomes(actor);
                check(scan.Count(type) == threshold - 1 && scan.Count(natural) == 1 && actor.InModBiome<TBiome>(),
                    "native Moonbone Abyss counts a mix of natural and constructed tiles at its threshold");
                AuditConstructedSceneTooltip<TItem, TBiome>(check, actor, lastX, lastY, threshold, summons[0].Item.Type);
                NPC.downedMoonlord = false;
                var pickaxe = new Item(ItemID.CopperPickaxe);
                AuditPlacedItemRecovery(check, actor, lastX, lastY, ModContent.ItemType<Moonbone>(), pickPower: pickaxe.pick);
                check(actor.inventory.Count(item => item.type == ModContent.ItemType<Moonbone>() && item.stack == 1) == 1
                    && recovered.type == blockItemType && recovered.stack == 1,
                    "native pre-Moon Lord mining yields Moonbone from natural terrain and preserves the distinct constructed block refund");
            }
            else
                AuditConstructedSceneTooltip<TItem, TBiome>(check, actor, lastX, lastY, threshold, summons[0].Item.Type);
        }
        finally
        {
            foreach (var cell in saved)
                cell.Tile.Restore(Main.tile[cell.X, cell.Y]);
            Main.netMode = previousMode;
            Main.dayTime = previousDay;
            DownedBossSystem.DownedBosses.Clear();
            DownedBossSystem.DownedBosses.UnionWith(previousBosses);
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = previousProgress;
        }
    }

    private static void AuditServerArenaCorrection(Action<bool, string> check, Player actor, int summonType, int blockType,
        int threshold, bool cachedBiomeActive)
    {
        string nearby = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.ArtificialArenaNearby")
            .Format(threshold - 1, threshold, 1, Lang.GetItemNameValue(blockType));
        check(cachedBiomeActive && SectLedger.ArenaRecipeGuidance(summonType, actor).StartsWith("\n" + nearby, StringComparison.Ordinal),
            $"native dedicated-server ledger uses the refreshed {threshold - 1}/{threshold} count while the old biome flag is active");
    }

    private static void AuditConstructedSceneTooltip<TItem, TBiome>(Action<bool, string> check, Player actor, int x, int y,
        int threshold, int summonType) where TItem : ModItem where TBiome : ModBiome
    {
        var counts = ModContent.GetInstance<GeneratedBiomeTileCountSystem>();
        var spiritVein = ModContent.GetInstance<SpiritVeinTileCountSystem>();
        var previousCounts = (counts.greenwoodHerbGardenBiomeTileCount, counts.sunkenFurnaceVeinBiomeTileCount,
            counts.thunderMarshCloudsBiomeTileCount, counts.starAbyssRiftBiomeTileCount, counts.tenThousandSectsRuinsBiomeTileCount,
            counts.fallenHeavenPalaceBiomeTileCount, counts.moonboneAbyssBiomeTileCount, spiritVein.spiritVeinTileCount);
        var previousContext = (Main.netMode, Main.myPlayer, Main.gameMenu, Main.player[actor.whoAmI]);
        Tile tile = Main.tile[x, y];
        AuditTileSnapshot previousTile = AuditTileSnapshot.Capture(tile);
        var scene = new SceneMetrics();
        var brick = ModContent.GetInstance<TItem>();
        var biome = ModContent.GetInstance<TBiome>();
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Main.gameMenu = false;
            Main.player[actor.whoAmI] = actor;
            foreach (bool present in new[] { true, false, true })
            {
                tile.HasTile = present;
                scene.ScanAndExportToMain(new SceneMetricsScanSettings { BiomeScanCenterPositionInWorld = actor.Center });
                var lines = new List<TooltipLine>();
                brick.ModifyTooltips(lines);
                int expectedCount = present ? threshold : threshold - 1;
                string key = present ? "BiomeReady" : "BiomeProgress";
                string expected = Language.GetTextValue("Mods.XianXia.ConstructionGuide." + key,
                    expectedCount, threshold, threshold - expectedCount);
                check(biome.IsBiomeActive(actor) == present
                    && lines.Single(line => line.Name == "BiomeProgress").Text == expected,
                    $"native {biome.Name} scene scan updates the tooltip and biome together when the final tile changes");
                string arena = SectLedger.ArenaRecipeGuidance(summonType, actor);
                string nearby = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.ArtificialArenaNearby")
                    .Format(expectedCount, threshold, threshold - expectedCount, Lang.GetItemNameValue(brick.Type));
                check(actor.InModBiome(biome)
                    && (present ? arena.Length == 0 : arena.StartsWith("\n" + nearby, StringComparison.Ordinal)),
                    $"native {biome.Name} single-player ledger follows current tile counts before the cached biome flag updates");
            }
        }
        finally
        {
            previousTile.Restore(tile);
            (Main.netMode, Main.myPlayer, Main.gameMenu, Main.player[actor.whoAmI]) = previousContext;
            (counts.greenwoodHerbGardenBiomeTileCount, counts.sunkenFurnaceVeinBiomeTileCount,
                counts.thunderMarshCloudsBiomeTileCount, counts.starAbyssRiftBiomeTileCount, counts.tenThousandSectsRuinsBiomeTileCount,
                counts.fallenHeavenPalaceBiomeTileCount, counts.moonboneAbyssBiomeTileCount, spiritVein.spiritVeinTileCount) = previousCounts;
        }
    }

    private static void AuditPlacedItemRecovery(Action<bool, string> check, Player actor, int x, int y, int itemType,
        int requiredPick = 0, int pickPower = 0)
    {
        var previousItems = (Item[])Main.item.Clone();
        var previousReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var existing = previousItems.Where(item => item.active).ToHashSet();
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[actor.whoAmI];
        string name = Lang.GetItemNameValue(itemType);
        try
        {
            // Keep existing drops and reserve temporary item slots for the mining result.
            for (int slot = 0; slot < Main.maxItems; slot++)
                if (!previousItems[slot].active)
                    Main.item[slot] = new Item { whoAmI = slot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);

            if (requiredPick > 0 || pickPower > 0)
            {
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = actor.whoAmI;
                Main.player[actor.whoAmI] = actor;
                if (requiredPick > 0)
                {
                    for (int attempt = 0; attempt < 32 && Main.tile[x, y].HasTile; attempt++)
                        actor.PickTile(x, y, requiredPick - 1);
                    check(Main.tile[x, y].HasTile && Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
                        $"native {requiredPick - 1} pickaxe power cannot break {name}");
                }
                for (int attempt = 0; attempt < 32 && Main.tile[x, y].HasTile; attempt++)
                    actor.PickTile(x, y, Math.Max(requiredPick, pickPower));
            }
            else
            {
                WorldGen.KillTile(x, y, fail: true);
                check(Main.tile[x, y].HasTile && Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
                    $"native failed mining leaves {name} intact without spawning a refund");
                WorldGen.KillTile(x, y);
            }
            var drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
            check(!Main.tile[x, y].HasTile && drops.Length == 1 && drops[0].type == itemType && drops[0].stack == 1,
                $"native mining returns exactly one {name} and no natural materials");
            WorldGen.KillTile(x, y);
            check(Main.item.Where(item => item.active && !existing.Contains(item)).SequenceEqual(drops),
                $"native mining an already-empty tile cannot duplicate {name}");

            int before = actor.inventory.Where(item => item.type == itemType).Sum(item => item.stack);
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            Item remainder = actor.GetItem(actor.whoAmI, drops.Single().Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
            check(remainder.IsAir && actor.inventory.Where(item => item.type == itemType).Sum(item => item.stack) == before + 1,
                $"native inventory accepts the one recovered {name}");
        }
        finally
        {
            previousItems.CopyTo(Main.item, 0);
            previousReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.player[actor.whoAmI] = previousPlayer;
            Main.myPlayer = previousLocal;
            Main.netMode = previousMode;
        }
    }

    private static void CheckConstructedSummonRequests(Action<bool, string> check, Player actor,
        (CultivationBossSummonItem Item, bool NightOnly)[] summons, string wrongSite, bool validSite)
    {
        const int playerSlot = 0, inventorySlot = 0;
        var oldPlayer = Main.player[playerSlot];
        var oldClient = Netplay.Clients[playerSlot];
        var oldNpcs = (NPC[])Main.npc.Clone();
        var oldProgress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        bool oldDay = Main.dayTime;
        var output = new AuditOutputSocket(true);
        try
        {
            actor.whoAmI = playerSlot;
            actor.selectedItem = inventorySlot;
            Main.player[playerSlot] = actor;
            Netplay.Clients[playerSlot] = new RemoteClient
            {
                Id = playerSlot, Socket = output, State = 10, IsActive = true
            };
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            Main.dayTime = false;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            if (!state.NetworkInitialized)
                check(state.TryInitializeNetwork(state.CaptureSnapshot() with { Discovered = true }),
                    "native constructed arena actor initializes the summon request state");

            foreach (var (summon, _) in summons)
            {
                // Use temporary inactive slots so spawned NPC state cannot leak to the next case.
                for (int slot = 0; slot < Main.maxNPCs; slot++)
                    if (!oldNpcs[slot].active)
                        Main.npc[slot] = new NPC { whoAmI = slot };

                actor.inventory[inventorySlot] = new Item(summon.Type, 2);
                var owner = new Player { whoAmI = playerSlot, active = true };
                owner.inventory[inventorySlot] = new Item(summon.Type, 2) { favorited = true };
                SubmitAndCheckPackets(summon, owner, validSite ? null : wrongSite);
                int created = Main.npc.Count(npc => npc.active && npc.type == summon.BossType);
                check(created == (validSite ? 1 : 0)
                    && actor.inventory[inventorySlot].type == summon.Type
                    && actor.inventory[inventorySlot].stack == (validSite ? 1 : 2),
                    $"native {summon.Name} request preserves inventory outside its arena and creates one boss for one item inside: {validSite}");

                if (validSite)
                {
                    string duplicateReason = Language.GetTextValue("Mods.XianXia.Progression.BossAlreadyPresent");
                    check(BossSummonTransactions.PreviewEligibilityFailure(actor, summon)?.ToString() == duplicateReason
                        && actor.inventory[inventorySlot].stack == 1,
                        $"native {summon.Name} preview identifies the active encounter without spending another summon");
                    SubmitAndCheckPackets(summon, owner, duplicateReason);
                    check(actor.inventory[inventorySlot].stack == 1
                        && Main.npc.Count(npc => npc.active && npc.type == summon.BossType) == 1,
                        $"native repeated {summon.Name} request cannot consume another item or create a duplicate boss");
                }
            }
        }
        finally
        {
            oldNpcs.CopyTo(Main.npc, 0);
            Main.player[playerSlot] = oldPlayer;
            Netplay.Clients[playerSlot] = oldClient;
            Main.dayTime = oldDay;
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = oldProgress;
        }

        void SubmitAndCheckPackets(CultivationBossSummonItem summon, Player owner, string expectedFailure)
        {
            using var headerProbe = summon.Mod.GetPacket();
            int offset = (int)headerProbe.BaseStream.Position;
            byte messageType = ((MemoryStream)headerProbe.BaseStream).ToArray()[2];
            output.Sent.Clear();
            actor.GetModPlayer<XianXiaPlayer>().BossSummonCooldown = 0;
            using var request = new MemoryStream();
            using var writer = new BinaryWriter(request);
            writer.Write((byte)6);
            writer.Write((byte)inventorySlot);
            writer.Write(summon.Type);
            request.Position = 0;
            using var incoming = new BinaryReader(request);
            summon.Mod.HandlePacket(incoming, playerSlot);

            var packets = output.Sent.Where(packet => packet.Length > offset && packet[2] == messageType).ToArray();
            var failures = packets.Where(packet => packet[offset] == 7).ToArray();
            int expectedFailures = expectedFailure == null ? 0 : 1;
            check(failures.Length == expectedFailures, $"native {summon.Name} sends feedback only on a rejected request");
            if (expectedFailures != 0)
            {
                using var reply = new BinaryReader(new MemoryStream(failures.Single()[(offset + 1)..]));
                check(NetworkText.Deserialize(reply).ToString() == expectedFailure,
                    $"native {summon.Name} rejection carries the expected localized reason");
            }

            byte[] slotPacket = packets.Single(packet => packet[offset] == 13);
            int oldLocal = Main.myPlayer;
            try
            {
                Main.player[playerSlot] = owner;
                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = playerSlot;
                using var correction = new BinaryReader(new MemoryStream(slotPacket[offset..]));
                summon.Mod.HandlePacket(correction, 256);
                Item applied = owner.inventory[inventorySlot];
                check(applied.type == summon.Type && applied.stack == actor.inventory[inventorySlot].stack && applied.favorited,
                    $"native {summon.Name} owner receives the server's stack and retains its local favorite");
                using var replay = new BinaryReader(new MemoryStream(slotPacket[offset..]));
                summon.Mod.HandlePacket(replay, 256);
                check(ReferenceEquals(applied, owner.inventory[inventorySlot]),
                    $"native {summon.Name} repeated slot packet does not reapply the correction");
            }
            finally
            {
                Main.player[playerSlot] = actor;
                Main.netMode = NetmodeID.Server;
                Main.myPlayer = oldLocal;
            }
        }
    }
}
