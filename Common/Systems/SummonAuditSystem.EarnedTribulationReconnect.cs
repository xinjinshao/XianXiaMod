using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles.Construction;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedTribulationReconnect(Action<bool, string> check, XianXiaPlayer completed)
    {
        const string immortal = "moonbone_immortal", core = "old_heaven_dao_core";
        Player player = ReloadCultivationAuditPlayer(completed);
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Tribulation completion and earlier rewards survive compressed character reload");

        const int width = 20, height = 10;
        int x = Main.spawnTileX - 24, y = Main.spawnTileY + 4;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + column, y + row]);
        bool day = Main.dayTime;
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native earned Tribulation reconnect initializes authority");
            Main.dayTime = false;
            DownedBossSystem.DownedBosses.Remove(immortal);
            DownedBossSystem.DownedBosses.Remove(core);
            ushort brick = (ushort)ModContent.TileType<MoonboneConstructedTile>();
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                {
                    Tile tile = Main.tile[x + column, y + row];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }

            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<MoonboneAbyssBiome>(), "native reloaded Tribulation realm qualifies in the artificial Moonbone Abyss");
            var coreSummon = ModContent.GetInstance<SummonMoonboneRitualTalismanOldHeavenDaoCore>();
            player.inventory[0] = new Item(coreSummon.Type);
            BossSummonTransactions.HandleRequest(player, 0, coreSummon.Type);
            check(player.inventory[0].stack == 1 && !NPC.AnyNPCs(coreSummon.BossType)
                && state.GetBreakthroughFailure(CultivationStage.DaoSevering) == "BreakthroughRequiresTrial",
                "native core summon is preserved before the Moonbone Immortal and Dao Severing remains gated");

            var immortalSummon = ModContent.GetInstance<SummonMoonboneRitualTalisman>();
            player.inventory[1] = new Item(immortalSummon.Type);
            Defeat(immortalSummon, 1, immortal);
            var existing = Main.item.Where(item => item.active).ToHashSet();
            Defeat(coreSummon, 0, core);

            int dust = ModContent.ItemType<DaoSeveringDust>();
            Item[] drops = Main.item.Where(item => item.active && item.type == dust && !existing.Contains(item)).ToArray();
            int routeMaterial = ModContent.ItemType<RouteMaterial>();
            Item[] routeDrops = Main.item.Where(item => item.active && item.type == routeMaterial && !existing.Contains(item)).ToArray();
            int count = drops.Sum(item => item.stack);
            check(count > 0, "native Old Heaven Dao Core defeat yields actual Dao Severing dust");
            check(routeDrops.Length == 1 && routeDrops[0].stack == 1, "native Old Heaven Dao Core yields one route material");
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            foreach (Item drop in drops)
                check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                    "native reloaded Tribulation realm character accepts the dust drop");
            check(player.GetItem(player.whoAmI, routeDrops.Single().Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                "native reloaded character accepts the actual Core route material");
            Main.netMode = mode;
            Main.myPlayer = local;
            int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == dust && !item.IsAir);
            check(slot >= 0, "native earned dust reaches an inventory slot for the final breakthrough");
            player.selectedItem = slot;
            CultivationItemTransactions.HandleRequest(player, slot, dust);
            var advanced = state.CaptureSnapshot();
            check(player.inventory.Take(58).Where(item => item.type == dust).Sum(item => item.stack) == count - 1
                && state.cultivationStage == CultivationStage.DaoSevering && state.TribulationSession > 0
                && advanced.Comprehension == expected.Comprehension && advanced.ClearedStages == expected.ClearedStages,
                "native core reward starts the final Dao Severing trial and retains earlier clear rewards");
            AuditEarnedFieldTrial(check, state, CultivationStage.DaoSevering);
            AuditEarnedRouteChoice(check, player, routeMaterial);
        }
        finally
        {
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + column, y + row]);
            Main.player[player.whoAmI] = completed.Player;
            Main.dayTime = day;
            Main.netMode = mode;
            Main.myPlayer = local;
        }

        void Defeat(CultivationBossSummonItem summon, int slot, string bossId)
        {
            player.selectedItem = slot;
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(player, slot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[slot].IsAir && bosses.Length == 1,
                $"native nighttime Moonbone Abyss consumes one summon and spawns {bossId}");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(bossId),
                $"native defeat sets the real {bossId} progression flag");
        }
    }

    private static void AuditEarnedRouteChoice(Action<bool, string> check, Player player, int material)
    {
        var center = player.Center.ToTileCoordinates();
        Tile tile = Main.tile[center.X + 3, center.Y];
        var original = AuditTileSnapshot.Capture(tile);
        int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == material && !item.IsAir);
        check(slot >= 0 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
            "native completed Dao Severing character has the earned route material in an uncommitted world");
        try
        {
            tile.ClearEverything();
            tile.HasTile = true;
            tile.TileType = (ushort)ModContent.TileType<DaoSeveringAltarTile>();
            player.selectedItem = slot;
            const DownedBossSystem.EndgameRoute route = DownedBossSystem.EndgameRoute.RebuildHeaven;
            EndgameRouteTransactions.Handle(player, slot, material, (byte)route);
            check(player.inventory[slot].IsAir && DownedBossSystem.ChosenRoute == route,
                "native altar consumes the earned Core material and commits the chosen route");
        }
        finally
        {
            original.Restore(tile);
        }
    }
}
