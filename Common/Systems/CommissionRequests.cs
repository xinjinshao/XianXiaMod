using System.Runtime.CompilerServices;
using Terraria;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

internal static class CommissionRequests
{
    // Same payload as the legacy claim, but never advance to the next commission on arrival.
    internal const byte InitialClaim = 21;
    internal const byte BoundClaim = 22;
    internal const byte BoundPreview = 23;
    internal const byte FollowupFlag = 0x80;

    private sealed class Pending
    {
        public uint Id;
        public short Npc;
        public bool Preview;
        public NPC Resident;
        public CultivationTownNPC Service;
    }

    private static readonly ConditionalWeakTable<Player, Pending> Requests = new();
    private static readonly ConditionalWeakTable<Player, Accepted> ServerRequests = new();
    private static uint sequence;

    private sealed class Accepted
    {
        public uint Id;
    }

    internal static uint Begin(Player player, short npc, bool preview = false)
    {
        lock (Requests)
        {
            if (++sequence == 0)
                sequence++;
            var pending = Requests.GetValue(player, static _ => new Pending());
            pending.Id = sequence;
            pending.Npc = npc;
            pending.Preview = preview;
            pending.Resident = GetResident(npc);
            pending.Service = pending.Resident?.ModNPC as CultivationTownNPC;
            return sequence;
        }
    }

    internal static bool TryConsume(Player player, short npc, uint id, bool preview = false)
    {
        lock (Requests)
        {
            if (!Requests.TryGetValue(player, out var pending) || pending.Id != id || pending.Npc != npc || pending.Preview != preview)
                return false;

            Requests.Remove(player);
            NPC resident = GetResident(npc);
            return pending.Service != null && ReferenceEquals(pending.Resident, resident)
                && ReferenceEquals(pending.Service, resident?.ModNPC);
        }
    }

    private static NPC GetResident(short slot) => Main.npc is { } residents && slot >= 0
        && slot < Main.maxNPCs && slot < residents.Length ? residents[slot] : null;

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
