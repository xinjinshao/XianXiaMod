using System.Runtime.CompilerServices;
using Terraria;

namespace XianXia.Common.Systems;

internal static class CommissionRequests
{
    private sealed class Pending
    {
        public uint Id;
        public short Npc;
    }

    private static readonly ConditionalWeakTable<Player, Pending> Requests = new();
    private static uint sequence;

    internal static uint Begin(Player player, short npc)
    {
        lock (Requests)
        {
            if (++sequence == 0)
                sequence++;
            var pending = Requests.GetValue(player, static _ => new Pending());
            pending.Id = sequence;
            pending.Npc = npc;
            return sequence;
        }
    }

    internal static bool TryConsume(Player player, short npc, uint id)
    {
        lock (Requests)
        {
            return Requests.TryGetValue(player, out var pending) && pending.Id == id && pending.Npc == npc
                && Requests.Remove(player);
        }
    }

    internal static void Cancel(Player player)
    {
        lock (Requests)
            Requests.Remove(player);
    }
}
