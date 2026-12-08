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
    private static readonly ConditionalWeakTable<Player, Accepted> ServerRequests = new();
    private static uint sequence;

    private sealed class Accepted
    {
        public uint Id;
    }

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

    internal static bool TryAcceptOnServer(Player player, uint id)
    {
        if (id == 0)
            return false;
        lock (ServerRequests)
        {
            var accepted = ServerRequests.GetValue(player, static _ => new Accepted());
            // Compare in sequence space so wrapping past uint.MaxValue preserves ordering.
            if (accepted.Id != 0 && unchecked((int)(id - accepted.Id)) <= 0)
                return false;
            accepted.Id = id;
            return true;
        }
    }

    internal static void ResetServerSession(Player player)
    {
        lock (ServerRequests)
            ServerRequests.Remove(player);
    }
}
