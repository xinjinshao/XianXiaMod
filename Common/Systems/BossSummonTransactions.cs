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

    public static bool TrySummon(Player player, CultivationBossSummonItem summon)
    {
        bool spawned = TrySummon(player, summon, out string failure);
        if (!spawned && Main.netMode == NetmodeID.SinglePlayer && player.whoAmI == Main.myPlayer && failure == CapacityFailure)
            Main.NewText(Language.GetTextValue("Mods.XianXia.Progression.BossSummonCapacity"), 255, 210, 120);
        return spawned;
    }

    private static bool TrySummon(Player player, CultivationBossSummonItem summon, out string failure)
    {
        failure = "BossSummonFailed";
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.noItems || player.CCed)
            return false;
        if (NPC.AnyNPCs(summon.BossType))
        {
            failure = "BossAlreadyPresent";
            return false;
        }
        if (!CombinedHooks.CanUseItem(player, summon.Item)) return false;
        if (Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active) < 0)
        {
            failure = CapacityFailure;
            return false;
        }
        NPC.SpawnOnPlayer(player.whoAmI, summon.BossType);
        // SpawnOnPlayer can fail when all NPC slots are occupied. A failed
        // spawn must not consume the item even if its eligibility check passed.
        return NPC.AnyNPCs(summon.BossType);
    }

    public static void HandleRequest(Player player, int slot, int type)
    {
        XianXiaPlayer state = player.GetModPlayer<XianXiaPlayer>();
        if (Main.netMode != NetmodeID.Server || !player.active || player.dead || player.noItems || player.CCed
            || !state.NetworkInitialized || slot < 0 || slot != player.selectedItem
            || slot >= player.inventory.Length || state.BossSummonCooldown > 0) return;
        Item item = player.inventory[slot];
        if (item.type != type || item.stack <= 0
            || item.ModItem is not CultivationBossSummonItem summon) return;
        state.BossSummonCooldown = Math.Max(20, item.useTime);
        bool spawned = TrySummon(player, summon, out string failure);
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
            NetworkText.FromKey("Mods.XianXia.Progression." + failure).Serialize(reply);
            reply.Send(player.whoAmI);
        }
    }
}
