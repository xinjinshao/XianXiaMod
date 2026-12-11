using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public class TribulationEpochSystem : ModSystem
{
    internal static readonly long[] ClientLastSeen = new long[Main.maxPlayers];
    private static readonly long[] pending = new long[Main.maxPlayers];
    public override void ClearWorld()
    {
        Array.Clear(ClientLastSeen);
        Array.Clear(pending);
    }
    public override void OnWorldLoad() => ClearWorld();
    public override void OnWorldUnload() => ClearWorld();

    internal static void Receive(int slot, long epoch)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || (uint)slot >= pending.Length
            || epoch is 0 or long.MinValue) return;
        // A retirement has a negative sign but a newer absolute sequence.
        long order = Math.Abs(epoch);
        if (order <= ClientLastSeen[slot] || order <= Math.Abs(pending[slot])) return;
        pending[slot] = epoch;
        if (Main.player != null && slot < Main.player.Length && Main.player[slot] is Player actor
            && actor.TryGetModPlayer<XianXiaPlayer>(out var state))
            ApplyPending(slot, state);
    }

    private static void ApplyPending(int slot, XianXiaPlayer state)
    {
        if (pending[slot] == 0) return;
        state.TryReceiveTribulationEpoch(slot, pending[slot]);
        pending[slot] = 0;
    }

    internal static void DeactivateReplica(int slot)
    {
        ClientLastSeen[slot] = Math.Max(ClientLastSeen[slot], Math.Abs(pending[slot]));
        pending[slot] = 0;
        if (Main.player != null && slot < Main.player.Length && Main.player[slot] is { active: true } actor
            && actor.TryGetModPlayer<XianXiaPlayer>(out var state))
            state.InvalidateTribulationEpochReplica();
    }

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.SinglePlayer || Main.player == null) return;
        for (int i = 0; i < Math.Min(Main.maxPlayers,Main.player.Length); i++)
        {
            if (Main.player[i] is not Player actor || !actor.TryGetModPlayer<XianXiaPlayer>(out var state)) continue;
            if (Main.netMode == NetmodeID.Server && actor.active)
                state.BroadcastTribulationEpochIfChanged();
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ApplyPending(i, state);
                state.ObserveTribulationReplicaActivity();
            }
        }
    }
}

// Vanilla player synchronization calls every ModPlayer, including for late joiners.
public class TribulationEpochSyncPlayer : ModPlayer
{
    public override void SyncPlayer(int toWho,int fromWho,bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server && Player.TryGetModPlayer<XianXiaPlayer>(out var state))
            state.SendTribulationEpoch(toWho,fromWho);
    }
}
