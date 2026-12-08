using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public class TribulationEpochSystem : ModSystem
{
    internal static readonly long[] ClientLastSeen = new long[Main.maxPlayers];
    public override void ClearWorld() => Array.Clear(ClientLastSeen);
    public override void OnWorldLoad() => Array.Clear(ClientLastSeen);
    public override void OnWorldUnload() => Array.Clear(ClientLastSeen);

    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || playerNumber != Main.maxPlayers + 1
            || messageType != MessageID.PlayerActive) return false;

        Stream stream = reader.BaseStream;
        long position = stream.Position;
        if (stream.Length - position < 2) return false;
        int slot = reader.ReadByte();
        bool active = reader.ReadBoolean();
        stream.Position = position;

        if (!active && slot < Main.maxPlayers && slot != Main.myPlayer && Main.player[slot] is { active: true } actor
            && actor.TryGetModPlayer<XianXiaPlayer>(out var state))
            state.InvalidateTribulationEpochReplica();
        return false;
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
                state.ObserveTribulationReplicaActivity();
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
