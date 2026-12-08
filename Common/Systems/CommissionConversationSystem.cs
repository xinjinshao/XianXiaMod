using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed class CommissionConversationSystem : ModSystem
{
    public override void Load() => On_Player.SetTalkNPC += OnConversationChanged;

    public override void Unload() => On_Player.SetTalkNPC -= OnConversationChanged;

    private static void OnConversationChanged(On_Player.orig_SetTalkNPC original, Player player, int npc, bool sync)
    {
        int previous = player.talkNPC;
        original(player, npc, sync);
        if (Main.netMode == NetmodeID.MultiplayerClient && player.talkNPC != previous)
            CommissionRequests.Cancel(player);
    }
}
