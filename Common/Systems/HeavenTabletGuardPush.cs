using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

internal static class HeavenTabletGuardPush
{
    internal const byte Message = 17;

    internal static void Send(Player target, Vector2 impulse)
    {
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().ObserveTabletGuardPush(target);
        var packet = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket();
        packet.Write(Message);
        packet.Write((byte)target.whoAmI);
        packet.Write(impulse.X);
        packet.Write(impulse.Y);
        packet.Send(target.whoAmI);
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || sender != 256) return;
        int target = reader.ReadByte();
        var impulse = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        if (target != Main.myPlayer || target >= Main.maxPlayers
            || Main.player[target] is not { active: true, dead: false } player
            || !(impulse.LengthSquared() <= 4.001f)) return;
        player.velocity += impulse;
    }
}
