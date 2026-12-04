using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static int AuditStarAbyssCrystalSource(Action<bool, string> check, Player actor, int crystalType)
    {
        const string furnaceGolem = "black_furnace_iron_golem";
        bool wasDay = Main.dayTime, furnaceWasDowned = DownedBossSystem.DownedBosses.Contains(furnaceGolem);
        int difficulty = Main.GameMode, localPlayer = Main.myPlayer, netMode = Main.netMode;
        Vector2 previousCenter = actor.Center;
        var savedTiles = new List<(int X, int Y, AuditTileSnapshot Original)>();
        var existingItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            Main.GameMode = 0;
            Main.dayTime = false;
            DownedBossSystem.DownedBosses.Add(furnaceGolem);
            int x = Main.spawnTileX, y = Main.spawnTileY;
            ushort tileType = (ushort)ModContent.TileType<StarAbyssConstructedTile>();
            for (int column = x + 4; column < x + 18; column++)
                for (int row = y + 4; row < y + 14; row++)
                {
                    Tile tile = Main.tile[column, row];
                    savedTiles.Add((column, row, AuditTileSnapshot.Capture(tile)));
                    tile.ClearEverything();
                    tile.TileType = tileType;
                    tile.HasTile = true;
                }
            actor.Center = new Vector2(x * 16, y * 16 - 32);
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<StarAbyssRiftBiome>(), "native constructed Star Abyss qualifies the reloaded character's summon site");

            int summonType = ModContent.ItemType<SummonStarAbyssMembrane>();
            int bossType = ModContent.GetInstance<SummonStarAbyssMembrane>().BossType;
            actor.inventory[0] = new Item(summonType);
            actor.selectedItem = 0;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            state.BossSummonCooldown = 0;
            BossSummonTransactions.HandleRequest(actor, 0, summonType);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == bossType).ToArray();
            check(actor.inventory[0].IsAir && bosses.Length == 1,
                "native nighttime Star Abyss request consumes one summon and creates its registered boss");
            NPC boss = bosses.Single();
            boss.life = 1;
            actor.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            Item[] crystals = Main.item.Where(item => item.active && !existingItems.Contains(item) && item.type == crystalType).ToArray();
            int amount = crystals.Sum(item => item.stack);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains("abyssal_star_womb") && amount > 0,
                "native Star Abyss boss defeat establishes its real progression flag and crystal reward");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = actor.whoAmI;
            foreach (Item drop in crystals)
            {
                Item overflow = actor.GetItem(actor.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(overflow.IsAir, "native inventory accepts the Star Abyss crystal reward");
                drop.TurnToAir();
            }
            return amount;
        }
        finally
        {
            foreach (var cell in savedTiles) cell.Original.Restore(Main.tile[cell.X, cell.Y]);
            actor.Center = previousCenter;
            actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
            Main.GameMode = difficulty;
            Main.myPlayer = localPlayer;
            Main.netMode = netMode;
            Main.dayTime = wasDay;
            if (!furnaceWasDowned) DownedBossSystem.DownedBosses.Remove(furnaceGolem);
        }
    }
}
