using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Guides;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int summonStep;
    private bool persistSummons, reloadSummons;
    private int summonThresholdPhase, lastSummonThresholdMutation;
    private int lastClientThresholdPlacement;
    private bool seededClientThresholdInventory;
    private int thresholdRecoveryDrop = -1;
    private Vector2? thresholdRecoveryReturn;

    private bool ValidSummonSave(Player actor, int step)
    {
        if (actor == null || actor.name != role) return false;
        Item slot = actor.inventory[0];
        return role == "Reader" + step % 2
            ? slot.IsAir && slot.type == 0 && slot.stack == 0 && slot.ModItem == null && !slot.favorited
            : slot.ModItem?.Name == SummonItems[step] && slot.stack == 1 && slot.favorited;
    }

    private void CheckSummonReload()
    {
        if (Main.player.Take(2).Any(p => !p.active)) return;
        if (++stable < 60) return;
        if (Main.player[0].name != "Reader1" || Main.player[1].name != "Reader0"
            || !ValidSummonSave(Main.LocalPlayer, SummonItems.Length - 1)
            || !Main.player[0].inventory[0].IsAir || Main.player[1].inventory[0].ModItem?.Name != SummonItems[^1]
            || Main.player[1].inventory[0].stack != 1)
        {
            FailWipe("rejoined summon inventory or slot mismatch");
            return;
        }
        for (int step = 0; step < SummonItems.Length; step++)
        {
            string path = Path.Combine(Main.SavePath, "snapshots", step.ToString(), role + ".plr");
            if (!ValidSummonSave(Player.LoadPlayer(path, false).Player, step))
            {
                FailWipe($"invalid summon save {step}");
                return;
            }
        }
        Report($"Loopback summon reload {role} slot={Main.myPlayer} snapshots={SummonItems.Length}");
        role = null;
    }
    private bool unlocked, prepared, lastSummon;
    private static readonly string[] SummonSites =
    {
        "Greenwood", "Furnace", "Thunder", "Thunder", "StarAbyss", "SectRuin",
        "Greenwood", "FallenHeaven", "FallenHeaven", "Moonbone", "Moonbone", "SpiritVein"
    };
    private const int SummonSiteWidth = 20, SummonSiteHeight = 12;

    private static (int Required, System.Func<Player, int> Count) SummonSiteThreshold(string site) => site switch
    {
        "Greenwood" => (GreenwoodHerbGardenBiome.RequiredTiles, GreenwoodHerbGardenBiome.CountNearbyTiles),
        "Furnace" => (SunkenFurnaceVeinBiome.RequiredTiles, SunkenFurnaceVeinBiome.CountNearbyTiles),
        "Thunder" => (ThunderMarshCloudsBiome.RequiredTiles, ThunderMarshCloudsBiome.CountNearbyTiles),
        "StarAbyss" => (StarAbyssRiftBiome.RequiredTiles, StarAbyssRiftBiome.CountNearbyTiles),
        "SectRuin" => (TenThousandSectsRuinsBiome.RequiredTiles, TenThousandSectsRuinsBiome.CountNearbyTiles),
        "FallenHeaven" => (FallenHeavenPalaceBiome.RequiredTiles, FallenHeavenPalaceBiome.CountNearbyTiles),
        "Moonbone" => (MoonboneAbyssBiome.RequiredTiles, MoonboneAbyssBiome.CountNearbyTiles),
        "SpiritVein" => (ShallowSpiritVeinsBiome.RequiredTiles, ShallowSpiritVeinsBiome.CountNearbyTiles),
        _ => throw new System.ArgumentOutOfRangeException(nameof(site), site, "Unknown constructed summon site")
    };

    private void PrepareSummonSite()
    {
        // Stand down the previous encounter without awarding kills or dropping loot.
        foreach (var npc in Main.ActiveNPCs)
            if (npc.ModNPC?.Mod == Mod && !npc.friendly)
            {
                npc.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }
        if (summonStep == 0)
        {
            Main.dayTime = false;
            Main.time = 7200;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            foreach (var encounter in Encounters) DownedBossSystem.DownedBosses.Add(encounter.Flag);
            NetMessage.SendData(MessageID.WorldData);
            foreach (var actor in Main.player.Take(2))
            {
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.ApplySnapshot(state.CaptureSnapshot() with { Stage = 8, Discovered = true, ClearedStages = 504 });
                state.SyncPlayer(-1, -1, false);
            }
        }
        string site = SummonSites[summonStep];
        bool threshold = TestingSummonThreshold();
        if (site == "SpiritVein" && !threshold) return;
        ushort tile = (ushort)Mod.Find<ModTile>(site + "ConstructedTile").Type;
        int x = Main.spawnTileX - 10, y = Main.spawnTileY + 6;
        int size = SummonSiteWidth * SummonSiteHeight;
        if (threshold) ClearSummonThresholdBackground(site, tile);
        int initialCount = threshold ? SummonSiteThreshold(site).Required - 1 : size;
        for (int offset = 0; offset < size; offset++)
        {
            Tile cell = Main.tile[x + offset % SummonSiteWidth, y + offset / SummonSiteWidth];
            if (offset < initialCount) cell.ResetToType(tile);
            else cell.ClearTile();
        }
        NetMessage.SendTileSquare(-1, x, y, SummonSiteWidth, SummonSiteHeight);
    }

    private static void ClearSummonThresholdBackground(string site, int constructed)
    {
        int natural = site switch
        {
            "Greenwood" => ModContent.TileType<GreenwoodSoilTile>(),
            "Furnace" => ModContent.TileType<FurnaceSlagTile>(),
            "Thunder" => ModContent.TileType<ThunderCloudTile>(),
            "StarAbyss" => ModContent.TileType<StarAbyssCrystalTile>(),
            "SectRuin" => ModContent.TileType<SectRuinBrickTile>(),
            "FallenHeaven" => ModContent.TileType<FallenHeavenJadeTile>(),
            "Moonbone" => ModContent.TileType<MoonboneTile>(),
            "SpiritVein" => ModContent.TileType<SpiritOreTile>(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(site), site, "Unknown built arena tile")
        };
        int secondary = site switch
        {
            "Greenwood" => ModContent.TileType<SpiritHerbTile>(),
            "SpiritVein" => ModContent.TileType<SpiritMossTile>(),
            _ => -1
        };
        var centers = Main.player.Take(2).Select(player => player.Center.ToTileCoordinates()).ToArray();
        int left = System.Math.Max(0, centers.Min(point => point.X) - Main.buffScanAreaWidth / 2);
        int top = System.Math.Max(0, centers.Min(point => point.Y) - Main.buffScanAreaHeight / 2);
        int right = System.Math.Min(Main.maxTilesX, left + Main.buffScanAreaWidth + centers.Max(point => point.X) - centers.Min(point => point.X));
        int bottom = System.Math.Min(Main.maxTilesY, top + Main.buffScanAreaHeight + centers.Max(point => point.Y) - centers.Min(point => point.Y));
        const int chunkSize = 32;
        for (int x = left; x < right; x += chunkSize)
            for (int y = top; y < bottom; y += chunkSize)
            {
                int width = System.Math.Min(chunkSize, right - x), height = System.Math.Min(chunkSize, bottom - y);
                bool changed = false;
                for (int dx = 0; dx < width; dx++)
                    for (int dy = 0; dy < height; dy++)
                    {
                        Tile cell = Main.tile[x + dx, y + dy];
                        int type = cell.TileType;
                        if (!cell.HasTile || type != natural && type != constructed && type != secondary) continue;
                        cell.ClearTile();
                        changed = true;
                    }
                if (changed) NetMessage.SendTileSquare(-1, x, y, width, height);
            }
    }

    private static bool TestingSummonThreshold() =>
        File.Exists(Path.Combine(Main.SavePath, "summon-site-threshold.enabled"));

    private bool CheckSummonThreshold(bool server, CultivationBossSummonItem summon)
    {
        const int totalPhases = 4;
        if (summonThresholdPhase == totalPhases) return true;
        if (!File.Exists(Path.Combine(Main.SavePath, $"summon-site-count-{summonStep}-{summonThresholdPhase}.enabled"))) return false;

        string site = SummonSites[summonStep];
        var (required, count) = SummonSiteThreshold(site);
        bool active = summonThresholdPhase % 2 == 1;
        bool clientRecovers = File.Exists(Path.Combine(Main.SavePath, "summon-player-recovery.enabled"));
        bool clientPlaces = clientRecovers || summonStep == 0 && File.Exists(Path.Combine(Main.SavePath, "summon-player-threshold.enabled"));
        bool clientMines = clientRecovers && summonThresholdPhase == 2;
        int brickType = Mod.Find<ModItem>(site + "BiomeBlock").Type;
        int tileType = Mod.Find<ModTile>(site + "ConstructedTile").Type;
        int offset = required - 1;
        int x = Main.spawnTileX - 10 + offset % SummonSiteWidth;
        int y = Main.spawnTileY + 6 + offset / SummonSiteWidth;
        if (clientPlaces && summonThresholdPhase == 0 && !server && role == "Reader0" && !seededClientThresholdInventory)
        {
            var actor = Main.LocalPlayer;
            actor.inventory[1] = new Item(brickType, 2);
            NetMessage.SendData(MessageID.SyncEquipment, number: actor.whoAmI, number2: 1);
            seededClientThresholdInventory = true;
        }
        if (active && clientPlaces && !server && role == "Reader0" && lastClientThresholdPlacement < summonThresholdPhase)
        {
            if (!PlaceSummonThresholdFromInventory(x, y, brickType, tileType)) return false;
            lastClientThresholdPlacement = summonThresholdPhase;
        }
        if (clientMines && !server && role == "Reader0" && Main.tile[x, y].HasTile && wormTicks % 8 == 0)
            Main.LocalPlayer.PickTile(x, y, new Item(ItemID.CopperPickaxe).pick);
        if (server && lastSummonThresholdMutation < summonThresholdPhase)
        {
            if (active && clientPlaces)
            {
                if (!Main.tile[x, y].HasTile) return false;
            }
            else if (clientMines)
            {
                if (Main.tile[x, y].HasTile) return false;
            }
            else if (active) WorldGen.PlaceTile(x, y, tileType, mute: true, forced: true);
            else WorldGen.KillTile(x, y, noItem: true);
            Tile tile = Main.tile[x, y];
            if (active ? !tile.HasTile || tile.TileType != tileType : tile.HasTile)
            {
                FailWipe($"native threshold tile edit failed for {site} at phase {summonThresholdPhase}");
                return false;
            }
            if (!clientMines && (!active || !clientPlaces)) NetMessage.SendTileSquare(-1, x, y, 1);
            lastSummonThresholdMutation = summonThresholdPhase;
        }

        int expected = required - (active ? 0 : 1);
        var actors = server ? Main.player.Take(2) : new[] { Main.LocalPlayer };
        foreach (Player actor in actors)
        {
            if (server) actor.GetModPlayer<ServerBiomePlayer>().InvalidateScan();
            if (count(actor) != expected) return false;
            var failure = BossSummonTransactions.PreviewEligibilityFailure(actor, summon);
            bool siteReady;
            if (site == "SpiritVein")
            {
                if (failure is not null) return false;
                siteReady = ModContent.GetInstance<WanderingSpiritSlime>().SpawnChance(new NPCSpawnInfo { Player = actor }) > 0;
            }
            else siteReady = failure is null;
            if (siteReady != active || (SectLedger.ArenaRecipeGuidance(summon.Type, actor).Length == 0) != active)
                return false;
        }
        if (clientPlaces)
        {
            Item bricks = Main.player[0].inventory[1];
            if (clientMines && !CheckSummonThresholdRecovery(server, x, y, brickType)) return false;
            int remaining = summonThresholdPhase == 0 || clientMines ? 2 : summonThresholdPhase < 3 || clientRecovers ? 1 : 0;
            if (remaining == 0 ? !bricks.IsAir : bricks.type != brickType || bricks.stack != remaining)
                return false;
            Report($"Loopback player arena bricks {role} step={summonStep} phase={summonThresholdPhase} stack={remaining}");
        }
        if (!server)
        {
            const string prefix = "Mods.XianXia.ConstructionGuide.";
            var tooltip = new System.Collections.Generic.List<TooltipLine>();
            new Item(brickType).ModItem.ModifyTooltips(tooltip);
            string key = active ? "BiomeReady" : "BiomeProgress";
            string label = Language.GetTextValue(prefix + key, expected, required, required - expected);
            bool place = clientPlaces && role == "Reader0" && !active;
            var inventory = tooltip.Where(line => line.Name == "BiomeInventory").ToArray();
            string placeHint = Language.GetTextValue(prefix + "BiomeInventoryReady", 1, 1);
            if (tooltip.Count(line => line.Name == "BiomeProgress" && line.Text == label) != 1
                || !label.Contains($"{expected}/{required}") || label.Contains("Mods.XianXia.")
                || (place ? inventory.Length != 1 || inventory[0].Text != placeHint : inventory.Length != 0))
            {
                FailWipe($"unexpected client construction tooltip for {site} at phase {summonThresholdPhase}, place={place}");
                return false;
            }
            Report($"Loopback summon construction tooltip {role} step={summonStep} phase={summonThresholdPhase} place={place} blocks={expected}/{required}");
        }
        Report($"Loopback summon threshold {role} step={summonStep} phase={summonThresholdPhase} site={site} blocks={expected} ready={active}");
        summonThresholdPhase++;
        wormTicks = 30;
        return false;
    }

    private bool CheckSummonThresholdRecovery(bool server, int x, int y, int type)
    {
        Vector2 target = new(x * 16 + 8, y * 16 + 8);
        if (thresholdRecoveryDrop < 0)
        {
            var drops = Enumerable.Range(0, Main.maxItems).Where(slot =>
            {
                Item item = Main.item[slot];
                return item.active && item.type == type && Vector2.DistanceSquared(item.Center, target) < 192 * 192;
            }).ToArray();
            if (drops.Length == 0) return false;
            if (drops.Length != 1 || Main.item[drops[0]].stack != 1)
            {
                FailWipe("mined arena brick did not drop exactly one item");
                return false;
            }
            thresholdRecoveryDrop = drops[0];
            Report($"Loopback player arena drop {role} step={summonStep} stack=1");
        }

        Item drop = Main.item[thresholdRecoveryDrop];
        if (!server && role == "Reader0" && File.Exists(Path.Combine(Main.SavePath, $"summon-site-recover-{summonStep}.enabled")))
        {
            Player actor = Main.LocalPlayer;
            if (drop.active && drop.type == type)
            {
                thresholdRecoveryReturn ??= actor.Center;
                actor.Center = drop.Center;
                actor.velocity = Vector2.Zero;
            }
            else if (thresholdRecoveryReturn is { } origin)
            {
                actor.Center = origin;
                thresholdRecoveryReturn = null;
            }
        }
        return !drop.active || drop.type != type;
    }

    private bool PlaceSummonThresholdFromInventory(int x, int y, int brickType, int tileType)
    {
        const int slot = 1;
        Player actor = Main.LocalPlayer;
        int before = actor.inventory[slot].stack;
        UseAuditItemOnTile(actor, slot, x, y);
        bool placed = Main.tile[x, y].HasTile && Main.tile[x, y].TileType == tileType
            && (actor.inventory[slot].IsAir ? 0 : actor.inventory[slot].stack) == before - 1;
        if (!placed) FailWipe($"native client placement failed at phase {summonThresholdPhase}: {before}/{actor.inventory[slot].stack}");
        return placed;
    }

    private static void UseAuditItemOnTile(Player actor, int slot, int x, int y, Vector2? useCenter = null)
    {
        var cursor = (Main.screenPosition, Main.mouseX, Main.mouseY, Main.playerInventory, Player.tileTargetX, Player.tileTargetY);
        var input = (actor.Center, actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem);
        try
        {
            Vector2 target = new(x * 16 + 8, y * 16 + 8);
            actor.Center = useCenter ?? target - new Vector2(0, 40);
            Main.screenPosition = actor.Center - new Vector2(400, 300);
            Main.mouseX = (int)(target.X - Main.screenPosition.X);
            Main.mouseY = (int)(target.Y - Main.screenPosition.Y);
            Main.playerInventory = false;
            (Player.tileTargetX, Player.tileTargetY) = (x, y);
            actor.selectedItem = slot;
            actor.itemAnimation = actor.itemTime = 0;
            actor.controlUseItem = actor.releaseUseItem = true;
            actor.ItemCheck();
        }
        finally
        {
            (Main.screenPosition, Main.mouseX, Main.mouseY, Main.playerInventory, Player.tileTargetX, Player.tileTargetY) = cursor;
            (actor.Center, actor.selectedItem, actor.itemAnimation, actor.itemTime, actor.controlUseItem, actor.releaseUseItem) = input;
        }
    }
    private static readonly string[] SummonItems =
    {
        "SummonGardenBrokenKey", "SummonOldFurnaceEmber", "SummonThunderCallingJade",
        "SummonThunderCallingJadeThunderMarshJiao", "SummonStarAbyssMembrane",
        "SummonSectTrialToken", "SummonSectTrialTokenGreenwoodMedicineKingEcho",
        "SummonHeavenTabletRubbing", "SummonHeavenTabletRubbingBrokenHeavenInspector",
        "SummonMoonboneRitualTalisman", "SummonMoonboneRitualTalismanOldHeavenDaoCore",
        "SpiritVeinIncense"
    };

    private void CheckSummonItems(bool server)
    {
        if (server) WatchFishingDisconnect();
        if (reloadSummons && !server)
        {
            CheckSummonReload();
            return;
        }
        if (Main.player.Take(2).Any(p => !p.active || p.dead ||
            server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (!server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = 2;
        }
        if (++stable <= 30)
        {
            if (stable == 30) Report($"Loopback summons ready {role}");
            return;
        }
        if (File.Exists(Path.Combine(Main.SavePath, "fishing-cast.enabled")))
        {
            CheckFishingCast(server);
            return;
        }
        if (File.Exists(Path.Combine(Main.SavePath, "fishing-crate.enabled")))
        {
            CheckFishingCrateOpening(server);
            return;
        }
        if (File.Exists(Path.Combine(Main.SavePath, "starter-natural-slime.enabled")))
        {
            CheckNaturalStarterSlime(server);
            return;
        }
        if (!matched && !File.Exists(Path.Combine(Main.SavePath, $"summon-{summonStep}.enabled"))) return;
        bool allowed = unlocked || summonStep == SummonItems.Length - 1;
        var summon = (CultivationBossSummonItem)Mod.Find<ModItem>(SummonItems[summonStep]);
        int type = summon.Type;
        if (unlocked && !prepared)
        {
            if (server && wormTicks == 0) PrepareSummonSite();
            if (++wormTicks > 600)
            {
                string site = SummonSites[summonStep];
                string counts = string.Join(",", (server ? Main.player.Take(2) : new[] { Main.LocalPlayer })
                    .Select(SummonSiteThreshold(site).Count));
                FailWipe($"summon site timeout {summonStep} phase={summonThresholdPhase} blocks={counts} night={!Main.dayTime} stage={Main.player[0].GetModPlayer<XianXiaPlayer>().cultivationStage}");
                return;
            }
            if (wormTicks < 30 || Main.npc.Any(n => n.active && n.boss)) return;
            if (TestingSummonThreshold() && !CheckSummonThreshold(server, summon)) return;
            if (server ? Main.player.Take(2).Any(p => !summon.CanUseItem(p))
                : BossSummonTransactions.PreviewEligibilityFailure(Main.LocalPlayer, summon) != null) return;
            prepared = true;
            wormTicks = 0;
            Report($"Loopback summon site {role} step={summonStep} ready");
        }
        if (unlocked && !matched && !File.Exists(Path.Combine(Main.SavePath, $"cast-{summonStep}.enabled"))) return;
        int expectedBoss = Mod.Find<ModNPC>(Encounters[(summonStep + 1) % Encounters.Length].Name).Type;
        int first = summonStep % 2;
        if (!matched && !server)
        {
            var actor = Main.LocalPlayer;
            if (Main.ActivePlayerFileData.IsCloudSave || Main.ActivePlayerFileData.Player != actor ||
                Path.GetFullPath(Main.ActivePlayerFileData.Path) != Path.Combine(Main.SavePath, "Players", role + ".plr"))
            {
                FailWipe("unexpected summon character");
                return;
            }
            // Alternate winners. The other client submits its stale request after observing the boss.
            if (lastSummon && actor.whoAmI != first && !NPC.AnyNPCs(expectedBoss)) return;
            actor.selectedItem = 0;
            actor.inventory[0] = new Item(type, lastSummon ? 1 : 2) { favorited = true };
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, actor.whoAmI);
            var item = (CultivationBossSummonItem)actor.HeldItem.ModItem;
            if (!allowed && item.CanUseItem(actor))
            {
                FailWipe($"unexpected local summon gate {item.Name}");
                return;
            }
            // Exercise duplicate requests even after the local eligibility check refuses use.
            item.UseItem(actor);
            item.UseItem(actor);
        }
        matched = true;
        int bosses = Main.npc.Count(n => n.active && n.boss);
        if (bosses > (allowed ? 1 : 0))
        {
            FailWipe($"unexpected boss count {bosses} at {summonStep}");
            return;
        }
        for (int i = 0; server && i < 2; i++)
            if (Main.player[i].GetModPlayer<XianXiaPlayer>().BossSummonCooldown > 0)
                cooldownSeen |= 1 << i;
        Item a = Main.player[0].inventory[0], b = Main.player[1].inventory[0];
        Item spent = first == 0 ? a : b, retained = first == 0 ? b : a;
        bool inventory = lastSummon
            ? spent.IsAir && spent.type == 0 && spent.stack == 0 && spent.ModItem == null
                && retained.type == type && retained.stack == 1
            : a.type == type && b.type == type
                && (allowed ? (a.stack, b.stack) is (1, 2) or (2, 1) : a.stack == 2 && b.stack == 2);
        bool valid = inventory && (server ? cooldownSeen == 3
                : Main.LocalPlayer.inventory[0].favorited == (!lastSummon || Main.myPlayer != first))
            && (!allowed || bosses == 1 && NPC.AnyNPCs(expectedBoss));
        matching = valid ? matching + 1 : 0;
        if (matching == 60)
        {
            if (persistSummons && !server)
            {
                var file = Main.ActivePlayerFileData;
                string path = Path.Combine(Main.SavePath, "Players", role + ".plr");
                if (file.IsCloudSave || file.Player != Main.LocalPlayer || Path.GetFullPath(file.Path) != Path.GetFullPath(path)
                    || !ValidSummonSave(file.Player, summonStep))
                {
                    FailWipe("invalid summon save target");
                    return;
                }
                Player.SavePlayer(file);
                string folder = Path.Combine(Main.SavePath, "snapshots", summonStep.ToString());
                Directory.CreateDirectory(folder);
                foreach (string extension in new[] { ".plr", ".tplr" })
                    File.Copy(Path.ChangeExtension(path, extension), Path.Combine(folder, role + extension));
            }
            Report($"Loopback summons {role} step={summonStep} item={SummonItems[summonStep]} stacks={a.stack},{b.stack} bosses={bosses}");
            if (++summonStep == SummonItems.Length) role = null;
            matched = prepared = false;
            matching = cooldownSeen = wormTicks = 0;
            summonThresholdPhase = lastSummonThresholdMutation = 0;
            lastClientThresholdPlacement = 0;
            seededClientThresholdInventory = false;
            thresholdRecoveryDrop = -1;
        }
        else if (++wormTicks > 360)
            FailWipe($"summon {summonStep} cooldown={cooldownSeen} stacks={a.stack},{b.stack} bosses={bosses} favorite={(!server && Main.LocalPlayer.inventory[0].favorited)}");
    }
}
