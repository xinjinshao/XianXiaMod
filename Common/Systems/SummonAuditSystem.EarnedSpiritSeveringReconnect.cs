using System;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Stations;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedSpiritSeveringReconnect(Action<bool, string> check, XianXiaPlayer completed)
    {
        const string inspector = "broken_heaven_inspector";
        var summon = ModContent.GetInstance<SummonHeavenTabletRubbingBrokenHeavenInspector>();
        int summonSlot = AuditCraftInspectorSummon(check, completed.Player, summon.Type);
        Item furnace = AuditCraftHeavenFireFurnace(check, completed.Player);
        int furnaceSlot = Array.FindIndex(completed.Player.inventory, 0, 58, item => item.IsAir);
        check(furnaceSlot >= 0, "native Spirit Severing fixture has space for the crafted furnace");
        completed.Player.inventory[furnaceSlot] = furnace;
        Player player = ReloadEarnedCultivationFiles(check, completed, "SpiritSevering");
        var state = player.GetModPlayer<XianXiaPlayer>();
        var expected = completed.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        bool moonLord = NPC.downedMoonlord;
        check(state.CaptureSnapshot() == expected && state.maxSpiritualEnergy == completed.maxSpiritualEnergy
            && state.TribulationSession == 0 && !state.CanRetryTribulation(),
            "native earned Spirit Severing completion and spirit capacity survive reloading character files");
        int rubbing = ModContent.ItemType<HeavenTabletRubbing>();
        check(player.inventory[summonSlot].type == summon.Type && player.inventory[summonSlot].stack == 1
            && player.inventory[furnaceSlot].type == furnace.type && player.inventory[furnaceSlot].stack == 1
            && player.inventory.All(item => item.IsAir || item.type != rubbing),
            "native Spirit Severing files preserve the crafted Inspector summon and furnace without restoring the spent rubbing");

        try
        {
            Main.player[player.whoAmI] = player;
            check(state.TryInitializeNetwork(expected), "native earned Spirit Severing reconnect initializes authority");
            int moonbone = ModContent.ItemType<Moonbone>();
            DownedBossSystem.DownedBosses.Remove(inspector);
            int moonboneSlot = AuditPreInspectorMoonbone(check, player, moonbone, summonSlot);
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
            AuditEarnedFieldTrial(check, state, CultivationStage.Tribulation);
            Player restored = ReloadEarnedCultivationFiles(check, state, "Tribulation");
            check(restored.inventory[moonboneSlot].type == moonbone && restored.inventory[moonboneSlot].stack == moonboneCount - 1,
                "native Tribulation archive preserves the exact remaining moonbone");
            AuditEarnedTribulationReconnect(check, state, restored);
        }
        finally
        {
            Main.player[player.whoAmI] = completed.Player;
            NPC.downedMoonlord = moonLord;
        }
    }

    private static Item AuditCraftHeavenFireFurnace(Action<bool, string> check, Player player)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        int fragment = ModContent.ItemType<HeavenDaoFragment>(), furnace = ModContent.ItemType<HeavenFireFurnace>();
        bool anvil = player.adjTile[TileID.MythrilAnvil], left = Main.mouseLeft, release = Main.mouseLeftRelease;
        Item mouse = Main.mouseItem;
        int CountFragments() => player.inventory.Take(58).Where(item => item.type == fragment).Sum(item => item.stack);
        int before = CountFragments();
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.mouseItem = new Item();
            player.adjTile[TileID.MythrilAnvil] = true;
            int forgeSlot = Array.FindIndex(player.inventory, 0, 58, item => item.IsAir);
            player.inventory[forgeSlot] = new Item(ItemID.TitaniumForge);
            int slot = CraftProgressionAuditItem(check, player, furnace);
            check(CountFragments() == before - 12 && !player.HasItem(ItemID.TitaniumForge),
                "native Heaven Fire Furnace consumes twelve earned Guardian fragments and the titanium forge alternative");
            Item loaded = ItemIO.Load(ItemIO.Save(player.inventory[slot]));
            player.inventory[slot].TurnToAir();
            check(loaded.type == furnace && loaded.stack == 1, "native crafted Heaven Fire Furnace survives item serialization");
            return loaded;
        }
        finally
        {
            player.adjTile[TileID.MythrilAnvil] = anvil;
            Main.mouseItem = mouse;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static int AuditCraftInspectorSummon(Action<bool, string> check, Player player, int summon)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        int fragment = ModContent.ItemType<HeavenDaoFragment>(), stone = ModContent.ItemType<LowGradeSpiritStone>();
        int rubbing = ModContent.ItemType<HeavenTabletRubbing>();
        bool bench = player.adjTile[TileID.WorkBenches], altar = player.adjTile[TileID.DemonAltar];
        Item mouse = Main.mouseItem;
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease;
        int Count(int type) => player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
        int before = Count(fragment);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = player.whoAmI;
            Main.mouseItem = new Item();
            int reserve = Count(stone);
            player.inventory[Array.FindIndex(player.inventory, item => item.IsAir)] = new Item(stone, 37);
            player.adjTile[TileID.WorkBenches] = true;
            CraftProgressionAuditItem(check, player, rubbing);
            check(Count(fragment) == before - 4 && Count(stone) == reserve + 34 && Count(rubbing) == 1,
                "native Inspector rubbing uses four fragments left after the Guardian and three stones");

            player.adjTile[TileID.DemonAltar] = true;
            int slot = CraftProgressionAuditItem(check, player, summon);
            check(Count(rubbing) == 0 && Count(stone) == reserve,
                "native distinct Inspector summon consumes the real rubbing and thirty-four stones");
            check(player.inventory[slot].type == summon && player.inventory[slot].stack == 1,
                "native crafting stores one distinct Inspector summon in the character inventory");
            return slot;
        }
        finally
        {
            player.adjTile[TileID.WorkBenches] = bench;
            player.adjTile[TileID.DemonAltar] = altar;
            Main.mouseItem = mouse;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static int AuditPreInspectorMoonbone(Action<bool, string> check, Player player, int moonbone, int summonSlot = -1)
    {
        const int width = 20, height = 10;
        int x = Main.spawnTileX - 24, y = Main.spawnTileY + 4;
        var tiles = new AuditTileSnapshot[width, height];
        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                tiles[column, row] = AuditTileSnapshot.Capture(Main.tile[x + column, y + row]);
        int mode = Main.netMode, local = Main.myPlayer;
        Item[] savedItems = (Item[])Main.item.Clone();
        int[] savedReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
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
            Tile boundary = Main.tile[x + width - 1, y + height - 1];
            boundary.HasTile = false;
            biomeState.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(!player.InModBiome<MoonboneAbyssBiome>() && enemy.SpawnChance(spawn) == 0f,
                "native one-block deficit prevents cultivators even after Moon Lord");
            boundary.HasTile = true;
            biomeState.ResetScan();
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<MoonboneAbyssBiome>() && enemy.SpawnChance(spawn) > 0f,
                "native replacing the final artificial abyss block restores the Moonbone hunt");

            const int required = 21; // One for the breakthrough, three talismans at four each, and eight for the altar.
            // The progression audit can run in a loaded world with unrelated drops already occupying the pool.
            for (int itemSlot = 0; itemSlot < Main.item.Length; itemSlot++)
                Main.item[itemSlot] = new Item { whoAmI = itemSlot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            int byproducts = 0;
            for (int attempt = 0; attempt < 64 && collected < required; attempt++)
            {
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(new EntitySource_Misc("MoonboneBreakthroughAudit"),
                    (int)player.Center.X, (int)player.Center.Y, enemy.Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("No slot available for the Moonbone ingredient audit");
                NPC target = Main.npc[slot];
                target.life = 1;
                player.ApplyDamageToNPC(target, 100, 0f, 1, false, DamageClass.Generic);
                check(!target.active, "native pre-Inspector moonbone cultivator dies to the audit's finishing hit");
                Main.netMode = NetmodeID.SinglePlayer;
                Main.myPlayer = player.whoAmI;
                int harvest = 0;
                foreach (Item drop in Main.item.Where(item => item.active && !existing.Contains(item)))
                {
                    if (drop.type == moonbone)
                    {
                        harvest += drop.stack;
                        check(player.GetItem(player.whoAmI, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings).IsAir,
                            "native inventory accepts the pre-Inspector moonbone drop");
                    }
                    else
                        byproducts++;
                    drop.TurnToAir();
                }
                check(harvest is >= 0 and <= 2, "native single cultivator kill yields at most two Moonbone");
                collected += harvest;
                check(Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
                    "native moonbone harvest clears its byproducts while preserving existing world items");
                Main.netMode = mode;
                Main.myPlayer = local;
            }
            int carriedSlot = Array.FindIndex(player.inventory, 0, 58, item => item.type == moonbone && item.stack >= required);
            check(collected >= required && carriedSlot >= 0 && player.inventory[carriedSlot].stack == collected,
                $"native Moonbone Abyss loot supplies the breakthrough, ritual talisman, and later altar (collected={collected}, slot={carriedSlot}, "
                + $"byproducts={byproducts}, active slots={Main.item.Take(Main.maxItems).Count(item => item.active)}, "
                + $"actor active={player.active}, actor dead={player.dead}, actor life={player.statLife}, spawn={Main.spawnTileX},{Main.spawnTileY})");
            if (carriedSlot < 10)
                return carriedSlot;
            int hotbar = summonSlot == 0 ? 1 : 0;
            (player.inventory[hotbar], player.inventory[carriedSlot]) = (player.inventory[carriedSlot], player.inventory[hotbar]);
            check(player.inventory[hotbar].type == moonbone && player.inventory[hotbar].stack == collected,
                "native earned moonbone moves from a full hotbar's backpack to a selectable slot");
            return hotbar;
        }
        finally
        {
            savedItems.CopyTo(Main.item, 0);
            savedReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            check(Main.item.SequenceEqual(savedItems) && Main.timeItemSlotCannotBeReusedFor.SequenceEqual(savedReuse),
                "native Moonbone harvest restores every world item slot and reuse timer");
            for (int column = 0; column < width; column++)
                for (int row = 0; row < height; row++)
                    tiles[column, row].Restore(Main.tile[x + column, y + row]);
            Main.netMode = mode;
            Main.myPlayer = local;
            biomeState.ResetScan();
        }
    }
}
