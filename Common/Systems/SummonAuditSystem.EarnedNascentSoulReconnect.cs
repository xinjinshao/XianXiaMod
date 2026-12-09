using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedNascentSoulReconnect(Action<bool, string> check, XianXiaPlayer completed,
        bool continueBeyondSpiritSevering)
    {
        const string guardian = "heaven_tablet_guardian";
        Player player = ReloadEarnedCultivationFiles(check, completed,
            continueBeyondSpiritSevering ? "NascentSoul" : "HoneyNascentSoul");
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Nascent Soul completion and capacity survive reloading character files");
        int spentScroll = ModContent.ItemType<OldHeavenDaoScroll>();
        check(player.inventory.All(item => item.IsAir || item.type != spentScroll),
            "native Nascent Soul file reload does not restore the consumed commission scroll");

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
            int fragment = ModContent.ItemType<HeavenDaoFragment>();
            int summonSlot = AuditCraftGuardianSummon(check, player, fragment, summon.Type);
            int unspent = player.inventory.Take(58).Where(item => item.type == fragment).Sum(item => item.stack);
            var beforeDefeat = Main.item.Where(item => item.active).ToHashSet();
            player.selectedItem = summonSlot;
            BossSummonTransactions.HandleRequest(player, summonSlot, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[summonSlot].IsAir && bosses.Length == 1,
                "native Fallen Heaven summon consumes one rubbing and creates its registered Guardian");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            Item[] drops = Main.item.Where(item => item.active && item.type == fragment && !beforeDefeat.Contains(item)).ToArray();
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
            check(player.inventory.Take(58).Where(item => item.type == fragment).Sum(item => item.stack) == unspent + count - 1
                && state.cultivationStage == CultivationStage.SpiritSevering && state.TribulationSession > 0
                && state.tribulationKind == XianXiaPlayer.TribulationKind.HeavenTablet
                && advanced.ClearedStages == expected.ClearedStages && advanced.Comprehension == expected.Comprehension,
                "native Guardian fragment starts the Heaven Tablet trial and preserves all earlier completion rewards");
            AuditEarnedFieldTrial(check, state, CultivationStage.SpiritSevering);
            if (continueBeyondSpiritSevering)
                AuditEarnedSpiritSeveringReconnect(check, state);
            else
            {
                Player restored = ReloadEarnedCultivationFiles(check, state, "HoneySpiritSevering");
                var restoredState = restored.GetModPlayer<XianXiaPlayer>();
                var settled = state.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
                check(restoredState.CaptureSnapshot() == settled && restoredState.maxSpiritualEnergy == state.maxSpiritualEnergy
                    && settled.Comprehension == expected.Comprehension + 1 && !restoredState.CanRetryTribulation()
                    && restored.inventory.Take(58).Where(item => item.type == fragment).Sum(item => item.stack) == unspent + count - 1,
                    "native honey-funded Spirit Severing archive retains the new completion and the exact unspent fragments");
            }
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

    private static int AuditCraftGuardianSummon(Action<bool, string> check, Player player, int fragment, int summon)
    {
        var puppet = ModContent.GetInstance<CelestialPuppet>();
        int mode = Main.netMode, local = Main.myPlayer;
        int stone = ModContent.ItemType<LowGradeSpiritStone>(), rubbing = ModContent.ItemType<HeavenTabletRubbing>();
        bool bench = player.adjTile[TileID.WorkBenches], altar = player.adjTile[TileID.DemonAltar];
        Item mouse = Main.mouseItem;
        bool mouseLeft = Main.mouseLeft, release = Main.mouseLeftRelease;
        int collected = 0;
        int Count(int type) => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        try
        {
            check(!DownedBossSystem.DownedBosses.Contains("heaven_tablet_guardian")
                && puppet.SpawnChance(new NPCSpawnInfo { Player = player }) > 0f,
                "native Fallen Heaven Palace offers fragment-dropping puppets before the Guardian is defeated");
            for (int attempt = 0; attempt < 64 && collected < 4; attempt++)
            {
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("HeavenTabletIngredientAudit"),
                    (int)player.Center.X, (int)player.Center.Y, puppet.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the Fallen Heaven ingredient audit");
                NPC enemy = Main.npc[slot];
                player.ApplyDamageToNPC(enemy, enemy.life + 100, 0f, 1, false, DamageClass.Generic);
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = player.whoAmI;
                foreach (Item drop in Main.item.Where(item => item.active && item.type == fragment && !existing.Contains(item)))
                {
                    collected += drop.stack;
                    check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                        "native inventory accepts a pre-boss Heaven Dao fragment drop");
                    drop.TurnToAir();
                }
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            check(collected >= 4 && Count(fragment) == collected, "native pre-boss Fallen Heaven enemies supply the rubbing ingredients");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.mouseItem = new Item();
            player.inventory[Array.FindIndex(player.inventory, item => item.IsAir)] = new Item(stone, 34);
            player.adjTile[TileID.WorkBenches] = true;
            CraftProgressionAuditItem(check, player, rubbing);
            check(Count(fragment) == collected - 4 && Count(stone) == 31 && Count(rubbing) == 1,
                "native rubbing crafting spends four pre-boss fragments and three stones");
            player.adjTile[TileID.DemonAltar] = true;
            int summonSlot = CraftProgressionAuditItem(check, player, summon);
            check(Count(rubbing) == 0 && Count(stone) == 0, "native Guardian summon crafting spends its actual rubbing and thirty-one stones");
            return summonSlot;
        }
        finally
        {
            player.adjTile[TileID.WorkBenches] = bench;
            player.adjTile[TileID.DemonAltar] = altar;
            Main.mouseItem = mouse;
            Main.mouseLeft = mouseLeft;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static int CraftProgressionAuditItem(Action<bool, string> check, Player player, int type)
    {
        Recipe.FindRecipes();
        Recipe recipe = Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
            .FirstOrDefault(candidate => candidate.createItem.type == type);
        check(recipe != null, $"native progression recipe {type} is available with its earned materials and station");
        Main.CraftItem(recipe!);
        int slot = Array.FindIndex(player.inventory, 0, 58, item => item.IsAir);
        check(slot >= 0, $"native progression recipe {type} has space in the character inventory after consuming ingredients");
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);
        check(player.inventory[slot].type == type && player.inventory[slot].stack == 1 && Main.mouseItem.IsAir,
            $"native progression recipe {type} delivers one crafted item to inventory slot {slot}");
        return slot;
    }
}
