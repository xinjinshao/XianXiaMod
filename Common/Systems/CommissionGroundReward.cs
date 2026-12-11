using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

// Only ground stacks are isolated. Inventory stacking and pill quality keep their own rules.
public sealed class CommissionGroundReward : GlobalItem
{
    public override bool InstancePerEntity => true;
    private bool reservedReward;

    public override bool AppliesToEntity(Item item, bool lateInstantiation) =>
        item.ModItem?.Mod is global::XianXia.XianXia && item.maxStack > 1;

    private static bool Protected(Item item) => Main.netMode == NetmodeID.Server
        ? CommissionRecovery.IsTracked(item)
        : Main.netMode == NetmodeID.MultiplayerClient && item.GetGlobalItem<CommissionGroundReward>().reservedReward;

    public override bool CanStackInWorld(Item destination, Item source) =>
        !Protected(destination) && !Protected(source);

    public override void NetSend(Item item, BinaryWriter writer) =>
        writer.Write(Main.netMode == NetmodeID.Server && CommissionRecovery.IsTracked(item));

    public override void NetReceive(Item item, BinaryReader reader)
    {
        bool tracked = reader.ReadBoolean();
        // Clients cannot mark an ordinary item or clear the server's recovery record.
        reservedReward = Main.netMode == NetmodeID.MultiplayerClient && tracked;
    }
}
