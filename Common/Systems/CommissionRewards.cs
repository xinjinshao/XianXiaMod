using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public static class CommissionRewards
{
    internal static NetworkText Describe((int Type, int Stack)[] rewards)
    {
        const string prefix = "Mods.XianXia.FollowupCommissions.Feedback.";
        return rewards.Select(reward => NetworkText.FromKey(prefix + "RewardStack",
            NetworkText.FromKey(Lang.GetItemName(reward.Type).Key), reward.Stack))
            .Aggregate((list, reward) => NetworkText.FromKey(prefix + "RewardList", list, reward));
    }

    // World drops need one reusable slot per stack. Local commissions use character storage instead.
    public static bool HasCapacity(int stacks) => stacks >= 0 && MissingSlots(stacks) == 0;

    internal static int MissingDeliverySlots(Player player, int stacks) => UsesCharacterQueue(player) ? 0 : MissingSlots(stacks);

    private static bool UsesCharacterQueue(Player player) => Main.netMode == NetmodeID.SinglePlayer && player.whoAmI == Main.myPlayer;

    private static int MissingSlots(int stacks)
    {
        if (Main.item == null || Main.timeItemSlotCannotBeReusedFor == null) return stacks;
        int slots = Math.Min(Main.maxItems, Math.Min(Main.item.Length, Main.timeItemSlotCannotBeReusedFor.Length));
        int available = 0;
        for (int i = 0; i < slots && available < stacks; i++)
            if (Main.item[i] != null && !Main.item[i].active && Main.timeItemSlotCannotBeReusedFor[i] == 0) available++;
        return stacks - available;
    }
    internal static NetworkText Deliver(Player player, NPC npc, (int Type, int Stack)[] rewards)
    {
        const string prefix = "Mods.XianXia.NPCs.Commission.";
        int queued = 0;
        foreach (var reward in rewards)
        {
            if (UsesCharacterQueue(player))
            {
                Item overflow = player.GetItem(player.whoAmI, new Item(reward.Type, reward.Stack), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                if (overflow.IsAir) continue;
                player.GetModPlayer<CommissionRewardPlayer>().Queue(overflow);
                queued++;
            }
            else Spawn(player, npc, reward.Type, reward.Stack);
        }
        if (!UsesCharacterQueue(player)) return NetworkText.FromKey(prefix + "Dropped");
        return queued == 0 ? NetworkText.FromKey(prefix + "Delivered") : NetworkText.FromKey(prefix + "Queued", queued);
    }

    internal static bool Spawn(Player player, NPC npc, int type, int stack)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            player.QuickSpawnItem(npc.GetSource_FromThis(), type, stack);
            return true;
        }
        // Set ownership before any broadcast; do not expose an initially unreserved reward.
        int slot = Item.NewItem(npc.GetSource_FromThis(), player.getRect(), type, stack, noBroadcast: true);
        if (slot < 0 || slot >= Main.maxItems || !Main.item[slot].active) return false;
        Item reward = Main.item[slot];
        reward.playerIndexTheItemIsReservedFor = player.whoAmI;
        reward.timeSinceTheItemHasBeenReservedForSomeone = 0;
        CommissionRecovery.Track(player, npc, reward, slot);
        NetMessage.SendData(MessageID.SyncItem, number: slot);
        NetMessage.SendData(MessageID.ItemOwner, number: slot);
        return true;
    }
}
