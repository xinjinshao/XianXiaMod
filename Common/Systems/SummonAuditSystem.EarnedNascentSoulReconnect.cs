using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedNascentSoulReconnect(Action<bool, string> check, XianXiaPlayer completed)
    {
        const string guardian = "heaven_tablet_guardian";
        Player player = ReloadCultivationAuditPlayer(completed);
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Nascent Soul completion and capacity survive compressed character reload");

        int x = Main.spawnTileX + 4, y = Main.spawnTileY + 4;
        const int width = 16, height = 10;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + column, y + row]);
        bool golem = NPC.downedGolemBoss;
        int difficulty = Main.GameMode, mode = Main.netMode, local = Main.myPlayer;
        Item[] items = (Item[])Main.item.Clone();
        int[] reuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var existing = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native earned Nascent Soul reconnect initializes authority");
            DownedBossSystem.DownedBosses.Remove(guardian);
            NPC.downedGolemBoss = false;
            check(state.GetBreakthroughFailure(CultivationStage.SpiritSevering) == "BreakthroughRequiresGolem",
                "native reloaded Nascent Soul character still needs Golem before Spirit Severing");
            NPC.downedGolemBoss = true;
            check(state.GetBreakthroughFailure(CultivationStage.SpiritSevering) == "BreakthroughRequiresTrial",
                "native Golem alone does not clear the Heaven Tablet Guardian gate");

            Main.GameMode = 0;
            ushort brick = (ushort)ModContent.TileType<FallenHeavenConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + column, y + row];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }

            player.Center = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 32);
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<FallenHeavenPalaceBiome>(), "native artificial Fallen Heaven Palace qualifies the reloaded player's summon site");
            var summon = ModContent.GetInstance<SummonHeavenTabletRubbing>();
            player.inventory[0] = new Item(summon.Type);
            BossSummonTransactions.HandleRequest(player, 0, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[0].IsAir && bosses.Length == 1,
                "native Fallen Heaven summon consumes one rubbing and creates its registered Guardian");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            int fragment = ModContent.ItemType<HeavenDaoFragment>();
            Item[] drops = Main.item.Where(item => item.active && item.type == fragment && !existing.Contains(item)).ToArray();
            int count = drops.Sum(item => item.stack);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(guardian) && count > 0,
                "native Guardian defeat establishes its progression flag and awards actual Heaven Dao fragments");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            foreach (Item drop in drops)
                check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded character accepts the Guardian fragment reward");
            Main.netMode = mode;
            Main.myPlayer = local;
            int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == fragment && !item.IsAir);
            check(slot >= 0, "native Guardian fragment becomes available for breakthrough");
            player.selectedItem = slot;
            CultivationItemTransactions.HandleRequest(player, slot, fragment);
            var advanced = state.CaptureSnapshot();
            check(player.inventory.Take(58).Where(item => item.type == fragment).Sum(item => item.stack) == count - 1
                && state.cultivationStage == CultivationStage.SpiritSevering && state.TribulationSession > 0
                && state.tribulationKind == XianXiaPlayer.TribulationKind.HeavenTablet
                && advanced.ClearedStages == expected.ClearedStages && advanced.Comprehension == expected.Comprehension,
                "native Guardian fragment starts the Heaven Tablet trial and preserves all earlier completion rewards");
        }
        finally
        {
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + column, y + row]);
            items.CopyTo(Main.item, 0);
            reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.player[player.whoAmI] = completed.Player;
            NPC.downedGolemBoss = golem;
            Main.GameMode = difficulty;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
