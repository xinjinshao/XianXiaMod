using System;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCompletedFoundationSave(Action<bool, string> check, XianXiaPlayer originalState)
    {
        const string abyssalWomb = "abyssal_star_womb";
        int owner = originalState.Player.whoAmI;
        Player original = Main.player[owner];
        bool originalHardmode = Main.hardMode, originallyDowned = DownedBossSystem.DownedBosses.Contains(abyssalWomb);
        var expected = originalState.CaptureSnapshot() with { Revision = 0, WardTimer = 0 };
        var payload = new TagCompound();
        originalState.SaveData(payload);
        using var file = new MemoryStream();
        TagIO.ToStream(payload, file, true);
        file.Position = 0;
        var reloaded = new Player { whoAmI = owner, active = true, selectedItem = 0, statLife = 100 };
        reloaded.Center = original.Center;
        var state = reloaded.GetModPlayer<XianXiaPlayer>();
        state.LoadData(TagIO.FromStream(file, true));
        check(state.CaptureSnapshot() == expected && state.TribulationSession == 0 && !state.CanRetryTribulation()
            && state.maxSpiritualEnergy == originalState.maxSpiritualEnergy,
            "native earned Foundation completion and comprehension survive compressed character data");
        try
        {
            Main.player[owner] = reloaded;
            check(state.TryInitializeNetwork(state.CaptureSnapshot()),
                "native reconnect accepts the actual reloaded Foundation completion as its initial state");
            int crystal = ModContent.ItemType<StarEclipseCrystal>();
            reloaded.inventory[0] = new Item(crystal);
            Main.hardMode = false;
            DownedBossSystem.DownedBosses.Remove(abyssalWomb);
            var before = state.CaptureSnapshot();
            CultivationItemTransactions.HandleRequest(reloaded, 0, crystal);
            check(state.GetBreakthroughFailure(CultivationStage.GoldenCore) == "BreakthroughRequiresHardmode"
                && state.CaptureSnapshot() == before && reloaded.inventory[0].stack == 1,
                "native reloaded Foundation completion clears the trial gate but preserves the Hardmode gate");

            Main.hardMode = true;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(reloaded, 0, crystal);
            check(state.GetBreakthroughFailure(CultivationStage.GoldenCore) == "BreakthroughRequiresTrial"
                && state.CaptureSnapshot() == before && reloaded.inventory[0].stack == 1,
                "native reloaded Foundation character still needs the first Star Abyss boss");

            reloaded.inventory[0].TurnToAir();
            int crystalCount = AuditStarAbyssCrystalSource(check, reloaded, crystal);
            int crystalSlot = Array.FindIndex(reloaded.inventory, 0, 58, item => item.type == crystal && !item.IsAir);
            check(crystalSlot >= 0, "native first Star Abyss boss drop is available in the reloaded character's inventory");
            reloaded.selectedItem = crystalSlot;
            state.ProgressionItemCooldown = 0;
            CultivationItemTransactions.HandleRequest(reloaded, crystalSlot, crystal);
            var after = state.CaptureSnapshot();
            check(reloaded.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack) == crystalCount - 1
                && state.cultivationStage == CultivationStage.GoldenCore
                && after.Comprehension == before.Comprehension && after.ClearedStages == before.ClearedStages
                && state.tribulationStage == (int)CultivationStage.GoldenCore && state.TribulationSession > 0,
                "native reloaded character can consume one crystal and enter a new Golden Core trial without losing Foundation progress");
            check(state.GetBreakthroughFailure(CultivationStage.NascentSoul) == "TribulationUnfinished",
                "native active Golden Core trial blocks the next breakthrough before world gates are checked");
            AuditFullMinorTrial(check, state, CultivationStage.GoldenCore);
            check(reloaded.inventory.Take(58).Where(item => item.type == crystal).Sum(item => item.stack) == crystalCount - 1
                && state.GetBreakthroughFailure(CultivationStage.NascentSoul) != "TribulationUnfinished",
                "native Golden Core survival clears its trial gate without spending another crystal");
        }
        finally
        {
            Main.player[owner] = original;
            Main.hardMode = originalHardmode;
            if (originallyDowned) DownedBossSystem.DownedBosses.Add(abyssalWomb);
            else DownedBossSystem.DownedBosses.Remove(abyssalWomb);
        }
    }
}
