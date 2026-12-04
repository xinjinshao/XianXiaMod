using System;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Materials;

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
            player.inventory[0] = new Item(moonbone, 2);
            NPC.downedMoonlord = false;
            DownedBossSystem.DownedBosses.Remove(inspector);
            CultivationItemTransactions.HandleRequest(player, 0, moonbone);
            check(state.GetBreakthroughFailure(CultivationStage.Tribulation) == "BreakthroughRequiresMoonLord"
                && state.CaptureSnapshot() == expected && player.inventory[0].stack == 2,
                "native reloaded Spirit Severing retains the moonbone before Moon Lord");

            NPC.downedMoonlord = true;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, 0, moonbone);
            check(state.GetBreakthroughFailure(CultivationStage.Tribulation) == "BreakthroughRequiresTrial"
                && state.CaptureSnapshot() == expected && player.inventory[0].stack == 2,
                "native Moon Lord alone preserves the moonbone until Broken Heaven Inspector is defeated");

            LoaderManager.Get<BiomeLoader>().UpdateBiomes(player);
            check(player.InModBiome<FallenHeavenPalaceBiome>(), "native reloaded Spirit Severing can reuse the artificial Fallen Heaven Palace site");
            var summon = ModContent.GetInstance<SummonHeavenTabletRubbingBrokenHeavenInspector>();
            player.inventory[1] = new Item(summon.Type);
            player.selectedItem = 1;
            BossSummonTransactions.HandleRequest(player, 1, summon.Type);
            NPC[] bosses = Main.npc.Where(npc => npc.active && npc.type == summon.BossType).ToArray();
            check(player.inventory[1].IsAir && bosses.Length == 1,
                "native Broken Heaven Inspector request consumes its distinct rubbing and creates one registered boss");
            NPC boss = bosses.Single();
            boss.life = 1;
            player.ApplyDamageToNPC(boss, 100, 0f, 1, false, DamageClass.Generic);
            check(!boss.active && DownedBossSystem.DownedBosses.Contains(inspector),
                "native Inspector defeat establishes its real Tribulation breakthrough prerequisite");

            player.selectedItem = 0;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(player, 0, moonbone);
            var advanced = state.CaptureSnapshot();
            check(player.inventory[0].type == moonbone && player.inventory[0].stack == 1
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
}
