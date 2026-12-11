using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public sealed class CommissionConversationSystem : ModSystem
{
    public override void Load() => On_Player.SetTalkNPC += OnConversationChanged;

    public override void Unload() => On_Player.SetTalkNPC -= OnConversationChanged;

    private static void OnConversationChanged(On_Player.orig_SetTalkNPC original, Player player, int npc, bool sync)
    {
        int previous = player.talkNPC;
        original(player, npc, sync);
        if (Main.netMode != NetmodeID.MultiplayerClient || player.talkNPC == previous) return;
        CommissionRequests.Cancel(player);
        if (player != Main.LocalPlayer || (uint)player.talkNPC >= Main.maxNPCs
            || Main.npc[player.talkNPC]?.ModNPC is not CultivationTownNPC town) return;

        // A later claim supersedes this read-only query through the same conversation sequence.
        short slot = (short)player.talkNPC;
        ModPacket packet = town.Mod.GetPacket();
        packet.Write(CommissionRequests.BoundPreview);
        packet.Write(slot);
        packet.Write(CommissionRequests.Begin(player, slot, preview: true));
        packet.Write(player.GetModPlayer<CommissionRewardPlayer>().WorldToken());
        packet.Write(town.CommissionContact);
        packet.Send();
    }
}
