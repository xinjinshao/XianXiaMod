using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Guides;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int summonStep;
    private bool persistSummons, reloadSummons;
    private int summonThresholdPhase, lastSummonThresholdMutation;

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
        "Greenwood", "FallenHeaven", "FallenHeaven", "Moonbone", "Moonbone", ""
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
        if (site.Length == 0) return;
        ushort tile = (ushort)Mod.Find<ModTile>(site + "ConstructedTile").Type;
        int x = Main.spawnTileX - 10, y = Main.spawnTileY + 6;
        bool threshold = summonStep == 0 && TestingSummonThreshold();
        int height = threshold ? 6 : 12;
        for (int i = x; i < x + 20; i++)
            for (int j = y; j < y + height; j++)
                Main.tile[i, j].ResetToType(tile);
        if (threshold) Main.tile[x + 19, y + height - 1].ClearTile();
        NetMessage.SendTileSquare(-1, x, y, 20, height);
    }

    private static bool TestingSummonThreshold() =>
        File.Exists(Path.Combine(Main.SavePath, "summon-site-threshold.enabled"));

    private bool CheckFirstSummonThreshold(bool server, CultivationBossSummonItem summon)
    {
        const int totalPhases = 4;
        if (summonThresholdPhase == totalPhases) return true;
        if (!File.Exists(Path.Combine(Main.SavePath, $"summon-site-count-{summonThresholdPhase}.enabled"))) return false;

        bool active = summonThresholdPhase % 2 == 1;
        if (server && lastSummonThresholdMutation < summonThresholdPhase)
        {
            int x = Main.spawnTileX + 9, y = Main.spawnTileY + 11;
            int tileType = Mod.Find<ModTile>("GreenwoodConstructedTile").Type;
            if (active) WorldGen.PlaceTile(x, y, tileType, mute: true, forced: true);
            else WorldGen.KillTile(x, y, noItem: true);
            Tile tile = Main.tile[x, y];
            if (active ? !tile.HasTile || tile.TileType != tileType : tile.HasTile)
            {
                FailWipe($"native threshold tile edit failed at phase {summonThresholdPhase}");
                return false;
            }
            NetMessage.SendTileSquare(-1, x, y, 1);
            lastSummonThresholdMutation = summonThresholdPhase;
        }

        int expected = GreenwoodHerbGardenBiome.RequiredTiles - (active ? 0 : 1);
        var actors = server ? Main.player.Take(2) : new[] { Main.LocalPlayer };
        foreach (Player actor in actors)
        {
            if (server) actor.GetModPlayer<ServerBiomePlayer>().InvalidateScan();
            if (GreenwoodHerbGardenBiome.CountNearbyTiles(actor) != expected) return false;
            var failure = BossSummonTransactions.PreviewEligibilityFailure(actor, summon);
            if ((failure is null) != active || (SectLedger.ArenaRecipeGuidance(summon.Type, actor).Length == 0) != active)
                return false;
        }
        Report($"Loopback summon threshold {role} phase={summonThresholdPhase} blocks={expected} ready={active}");
        summonThresholdPhase++;
        wormTicks = 30;
        return false;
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
        if (!matched && !File.Exists(Path.Combine(Main.SavePath, $"summon-{summonStep}.enabled"))) return;
        bool allowed = unlocked || summonStep == SummonItems.Length - 1;
        var summon = (CultivationBossSummonItem)Mod.Find<ModItem>(SummonItems[summonStep]);
        int type = summon.Type;
        if (unlocked && !prepared)
        {
            if (server && wormTicks == 0) PrepareSummonSite();
            if (++wormTicks > 600)
            {
                FailWipe($"summon site timeout {summonStep} night={!Main.dayTime} stage={Main.player[0].GetModPlayer<XianXiaPlayer>().cultivationStage}");
                return;
            }
            if (wormTicks < 30 || Main.npc.Any(n => n.active && n.boss)) return;
            if (summonStep == 0 && TestingSummonThreshold() && !CheckFirstSummonThreshold(server, summon)) return;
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
        }
        else if (++wormTicks > 360)
            FailWipe($"summon {summonStep} cooldown={cooldownSeen} stacks={a.stack},{b.stack} bosses={bosses} favorite={(!server && Main.LocalPlayer.inventory[0].favorited)}");
    }
}
