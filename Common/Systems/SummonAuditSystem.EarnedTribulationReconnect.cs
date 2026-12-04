using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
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
            int moonbone = ModContent.ItemType<Moonbone>();
            Item carried = completed.Player.inventory.Single(item => item.type == moonbone && !item.IsAir);
            player.inventory[2] = ItemIO.Load(ItemIO.Save(carried));
            check(player.inventory[2].type == moonbone && player.inventory[2].stack == carried.stack && carried.stack >= 8,
                "native unspent enemy moonbone survives inventory item serialization");
            Item furnace = completed.Player.inventory[9];
            player.inventory[9] = ItemIO.Load(ItemIO.Save(furnace));
            check(player.inventory[9].type == ModContent.ItemType<HeavenFireFurnace>() && player.inventory[9].stack == 1,
                "native earned Heaven Fire Furnace is available after the Tribulation reconnect");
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
            AuditEarnedRouteChoice(check, player, routeMaterial, dust, moonbone);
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

    private static void AuditEarnedRouteChoice(Action<bool, string> check, Player player, int material, int dust, int moonbone)
    {
        var center = player.Center.ToTileCoordinates();
        int x = center.X + 3, y = center.Y;
        var original = new AuditTileSnapshot[7, 5];
        for (int dx = 0; dx < 7; dx++)
            for (int dy = 0; dy < 5; dy++)
                original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx - 1, y + dy - 3]);
        int slot = Array.FindIndex(player.inventory, 0, 58, item => item.type == material && !item.IsAir);
        check(slot >= 0 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
            "native completed Dao Severing character has the earned route material in an uncommitted world");
        int mode = Main.netMode, local = Main.myPlayer;
        int furnace = ModContent.TileType<HeavenFireFurnaceTile>();
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease;
        Item mouse = Main.mouseItem;
        int Amount(int type) => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int dustBefore = Amount(dust), moonboneBefore = Amount(moonbone);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.mouseItem = new Item();
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 5; dy++)
                    Main.tile[x + dx - 1, y + dy - 3].ClearEverything();
            for (int dx = 0; dx < 5; dx++)
            {
                Tile ground = Main.tile[x + dx, y + 1];
                ground.HasTile = true;
                ground.TileType = TileID.Stone;
            }
            player.AdjTiles();
            check(!player.adjTile[furnace], "native cleared altar construction site lacks a Heaven Fire Furnace");
            WorldGen.PlaceObject(x, y, player.inventory[9].createTile);
            player.AdjTiles();
            check(player.adjTile[furnace] && Main.tile[x + 3, y - 3].HasTile && Main.tile[x + 3, y - 3].TileType == furnace,
                "native placed Heaven Fire Furnace registers real recipe adjacency");
            player.inventory[9].TurnToAir();
            int altarSlot = CraftProgressionAuditItem(check, player, ModContent.ItemType<DaoSeveringAltar>());
            check(Amount(dust) == dustBefore - 12 && Amount(moonbone) == moonboneBefore - 8,
                "native Dao Severing Altar spends twelve Core dust and eight earned moonbone");
            int tileType = player.inventory[altarSlot].createTile;
            for (int dx = 0; dx < 4; dx++)
                for (int dy = 0; dy < 4; dy++)
                    Main.tile[x + dx, y - dy].ClearEverything();
            WorldGen.PlaceObject(x, y, tileType);
            check(Enumerable.Range(0, 5).All(dx => Enumerable.Range(0, 3).All(dy =>
            {
                Tile cell = Main.tile[x + dx, y - 2 + dy];
                return cell.HasTile && cell.TileType == tileType && cell.TileFrameX == dx * 16 && cell.TileFrameY == dy * 16;
            })) && EndgameRouteTransactions.NearAltar(player), "native placement of the crafted altar provides the route site");
            player.inventory[altarSlot].TurnToAir();

            Main.netMode = mode;
            Main.myPlayer = local;
            player.selectedItem = slot;
            const DownedBossSystem.EndgameRoute route = DownedBossSystem.EndgameRoute.RebuildHeaven;
            EndgameRouteTransactions.Handle(player, slot, material, (byte)route);
            check(player.inventory[slot].IsAir && DownedBossSystem.ChosenRoute == route,
                "native altar consumes the earned Core material and commits the chosen route");
        }
        finally
        {
            for (int dx = 0; dx < 7; dx++)
                for (int dy = 0; dy < 5; dy++)
                    original[dx, dy].Restore(Main.tile[x + dx - 1, y + dy - 3]);
            Main.mouseItem = mouse;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
