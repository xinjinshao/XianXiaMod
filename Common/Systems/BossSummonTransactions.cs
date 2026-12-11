using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public static class BossSummonTransactions
{
    private const string CapacityFailure = "BossSummonCapacity";
    private const string DuplicateFailure = "BossAlreadyPresent";
    private const string SpawnFailure = "BossSummonSpawnFailed";
    private const string ProgressionPrefix = "Mods.XianXia.Progression.";

    internal static void ReportEligibilityFailure(Player player, NetworkText reason)
    {
        if (player.TryGetModPlayer<XianXiaPlayer>(out var state) && state.SummonFailureSink is { } sink)
            sink(reason);
        else if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            Main.NewText(reason.ToString(), 255, 210, 120);
    }

    internal static NetworkText PreviewEligibilityFailure(Player player, CultivationBossSummonItem summon) =>
        PreviewEligibilityFailure(player, summon, out _);

    internal static NetworkText PreviewEligibilityFailure(Player player, CultivationBossSummonItem summon, out bool encounterActive)
    {
        encounterActive = NPC.AnyNPCs(summon.BossType);
        if (player.ghost)
            return NetworkText.FromKey(ProgressionPrefix + "BossSummonGhost");
        if (encounterActive)
            return NetworkText.FromKey(ProgressionPrefix + DuplicateFailure);
        if (!CheckEligibility(player, () => summon.CanUseItem(player), out var reason))
            return reason;
        return HasFreeNpcSlot() ? null : NetworkText.FromKey(ProgressionPrefix + CapacityFailure);
    }

    private static bool HasFreeNpcSlot() =>
        Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active) >= 0;

    private static bool CheckEligibility(Player player, Func<bool> check, out NetworkText reason)
    {
        var state = player.GetModPlayer<XianXiaPlayer>();
        var previousSink = state.SummonFailureSink;
        NetworkText captured = null;
        state.SummonFailureSink = firstFailure => captured ??= firstFailure;
        try
        {
            return check();
        }
        finally
        {
            state.SummonFailureSink = previousSink;
            reason = captured;
        }
    }

    public static bool TrySummon(Player player, CultivationBossSummonItem summon)
    {
        bool spawned = TrySummon(player, summon, out string failure, out _);
        if (!spawned && Main.netMode == NetmodeID.SinglePlayer && player.whoAmI == Main.myPlayer
            && failure is CapacityFailure or DuplicateFailure or SpawnFailure)
            Main.NewText(Language.GetTextValue(ProgressionPrefix + failure), 255, 210, 120);
        return spawned;
    }

    private static bool TrySummon(Player player, CultivationBossSummonItem summon, out string failure, out NetworkText eligibilityFailure)
    {
        failure = "BossSummonFailed";
        eligibilityFailure = null;
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.ghost || player.noItems || player.CCed)
            return false;
        if (NPC.AnyNPCs(summon.BossType))
        {
            failure = DuplicateFailure;
            return false;
        }
        bool canUse = Main.netMode == NetmodeID.Server
            ? CheckEligibility(player, () => CombinedHooks.CanUseItem(player, summon.Item), out eligibilityFailure)
            : CombinedHooks.CanUseItem(player, summon.Item);
        if (!canUse) return false;
        if (!HasFreeNpcSlot())
        {
            failure = CapacityFailure;
            return false;
        }
        NPC.SpawnOnPlayer(player.whoAmI, summon.BossType);
        // The engine may still reject placement even when an NPC slot is free.
        if (NPC.AnyNPCs(summon.BossType)) return true;
        failure = SpawnFailure;
        return false;
    }

    public static void HandleRequest(Player player, int slot, int type)
    {
        XianXiaPlayer state = player.GetModPlayer<XianXiaPlayer>();
        if (Main.netMode != NetmodeID.Server || !player.active || player.dead || player.ghost || player.noItems || player.CCed
            || !state.NetworkInitialized || slot < 0 || slot != player.selectedItem
            || slot >= player.inventory.Length || state.BossSummonCooldown > 0) return;
        Item item = player.inventory[slot];
        if (item.type != type || item.stack <= 0
            || item.ModItem is not CultivationBossSummonItem summon) return;
        state.BossSummonCooldown = Math.Max(20, item.useTime);
        bool spawned = TrySummon(player, summon, out string failure, out NetworkText eligibilityFailure);
        if (spawned && item.consumable)
        {
            item.stack--;
            if (item.stack <= 0) item.TurnToAir();
        }
        AuthoritativeInventorySync.Send(player, slot);
        if (!spawned)
        {
            var reply = summon.Mod.GetPacket();
            reply.Write((byte)7);
            (eligibilityFailure ?? NetworkText.FromKey(ProgressionPrefix + failure)).Serialize(reply);
            reply.Send(player.whoAmI);
        }
    }
}
