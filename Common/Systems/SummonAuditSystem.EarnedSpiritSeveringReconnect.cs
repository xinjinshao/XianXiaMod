using System;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedSpiritSeveringReconnect(Action<bool, string> check, XianXiaPlayer completed)
    {
        const string inspector = "broken_heaven_inspector";
        Player player = ReloadCultivationAuditPlayer(completed);
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        bool moonLord = NPC.downedMoonlord;
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Spirit Severing completion and spirit capacity survive compressed character reload");

        try
        {
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native earned Spirit Severing reconnect initializes authority");
            int moonbone = ModContent.ItemType<Moonbone>();
            DownedBossSystem.DownedBosses.Remove(inspector);
            int moonboneSlot = AuditPreInspectorMoonbone(check, player, moonbone);
            int moonboneCount = player.inventory[moonboneSlot].stack;
            player.selectedItem = moonboneSlot;
            NPC.downedMoonlord = false;
            CultivationItemTransactions.HandleRequest(player, moonboneSlot, moonbone);
            check(state.GetBreakthroughFailure(CultivationStage.Tribulation) == "BreakthroughRequiresMoonLord"
                && state.CaptureSnapshot() == expected && player.inventory[moonboneSlot].stack == moonboneCount,
                "native reloaded Spirit Severing retains the moonbone before Moon Lord");

            NPC.downedMoonlord = true;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, moonboneSlot, moonbone);
            check(state.GetBreakthroughFailure(CultivationStage.Tribulation) == "BreakthroughRequiresTrial"
                && state.CaptureSnapshot() == expected && player.inventory[moonboneSlot].stack == moonboneCount,
                "native Moon Lord alone preserves the moonbone until Broken Heaven Inspector is defeated");

            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<FallenHeavenPalaceBiome>(), "native reloaded Spirit Severing can reuse the artificial Fallen Heaven Palace site");
            var summon = ModContent.GetInstance<SummonHeavenTabletRubbingBrokenHeavenInspector>();
            int summonSlot = Array.FindIndex(player.inventory, 0, 10, item => item.IsAir);
            player.inventory[summonSlot] = new Item(summon.Type);
            player.selectedItem = summonSlot;
            BossSummonTransactions.HandleRequest(player, summonSlot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[summonSlot].IsAir && bosses.Length == 1,
                "native Broken Heaven Inspector request consumes its distinct rubbing and creates one registered boss");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(inspector),
                "native Inspector defeat establishes its real Tribulation breakthrough prerequisite");

            player.selectedItem = moonboneSlot;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, moonboneSlot, moonbone);
            var advanced = state.CaptureSnapshot();
            check(player.inventory[moonboneSlot].type == moonbone && player.inventory[moonboneSlot].stack == moonboneCount - 1
                && state.cultivationStage == CultivationStage.Tribulation && state.TribulationSession > 0
                && state.tribulationKind == XianXiaPlayer.TribulationKind.DaoSevering
                && advanced.Comprehension == expected.Comprehension && advanced.ClearedStages == expected.ClearedStages,
                "native Inspector defeat permits exactly one moonbone to start the Tribulation realm trial");
        }
        finally
        {
            Main.player[player.whoAmI] = completed.Player;
            NPC.downedMoonlord = moonLord;
        }
    }

    private static int AuditPreInspectorMoonbone(Action<bool, string> check, Player player, int moonbone)
    {
        const int width = 20, height = 10;
        int x = Main.spawnTileX - 24, y = Main.spawnTileY + 4;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + column, y + row]);
        int mode = Main.netMode, local = Main.myPlayer;
        int collected = 0;
        var biomeState = player.GetModPlayer<ServerBiomePlayer>();
        try
        {
            ushort brick = (ushort)ModContent.TileType<MoonboneConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + column, y + row];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }
            biomeState.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            var enemy = ModContent.GetInstance<MoonboneCultivator>();
            var spawn = new NPCSpawnInfo { Player = player };
            NPC.downedMoonlord = false;
            check(player.InModBiome<MoonboneAbyssBiome>() && enemy.SpawnChance(spawn) == 0f,
                "native artificial Moonbone Abyss does not expose its cultivator before Moon Lord");
            NPC.downedMoonlord = true;
            check(!DownedBossSystem.DownedBosses.Contains("broken_heaven_inspector") && enemy.SpawnChance(spawn) > 0f,
                "native Moon Lord unlocks moonbone-dropping cultivators before the Inspector defeat");

            for (int attempt = 0; attempt < 32 && collected < 2; attempt++)
            {
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("MoonboneBreakthroughAudit"),
                    (int)player.Center.X, (int)player.Center.Y, enemy.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the Moonbone ingredient audit");
                NPC target = Main.npc[slot];
                player.ApplyDamageToNPC(target, target.life + 100, 0f, 1, false, DamageClass.Generic);
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = player.whoAmI;
                foreach (Item drop in Main.item.Where(item => item.active && item.type == moonbone && !existing.Contains(item)))
                {
                    collected += drop.stack;
                    check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native inventory accepts the pre-Inspector moonbone drop");
                    drop.TurnToAir();
                }
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            int hotbar = Array.FindIndex(player.inventory, 0, 10, item => item.type == moonbone && item.stack >= 2);
            check(collected >= 2 && hotbar >= 0 && player.inventory[hotbar].stack == collected,
                "native Moonbone Abyss loot supplies the actual breakthrough stack");
            return hotbar;
        }
        finally
        {
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + column, y + row]);
            Main.netMode = mode;
            Main.myPlayer = local;
            biomeState.ResetScan();
        }
    }
}
