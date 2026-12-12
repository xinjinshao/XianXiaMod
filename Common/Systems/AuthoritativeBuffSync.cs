using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace XianXia.Common.Systems;

// Buff slots can move after removals: compare durations by buff type, not slot index.
public static class AuthoritativeBuffSync
{
    private static bool IsLiving(Player player) => player is { active: true, dead: false, ghost: false };

    private static bool IsCurrentPlayer(Player player) => Main.player is { } players
        && player.whoAmI >= 0 && player.whoAmI < Main.maxPlayers && player.whoAmI < players.Length
        && ReferenceEquals(players[player.whoAmI], player);

    public static void Apply(Player player, int buff, int duration, int refreshThreshold = -1)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsLiving(player) || buff <= 0 || duration <= 0
            || (Main.netMode == NetmodeID.Server && !IsCurrentPlayer(player))) return;
        int index = player.FindBuffIndex(buff), before = index < 0 ? 0 : player.buffTime[index];
        if (refreshThreshold >= 0 && before > refreshThreshold) return;
        player.AddBuff(buff, duration);
        index = player.FindBuffIndex(buff);
        if (index >= 0 && player.buffTime[index] != before) Send(player, buff, player.buffTime[index]);
    }

    public static Dictionary<int, int> Capture(Player player)
    {
        var result = new Dictionary<int, int>();
        for (int i = 0; i < Math.Min(player.buffType.Length, player.buffTime.Length); i++)
            if (player.buffType[i] > 0 && player.buffTime[i] > 0) result[player.buffType[i]] = player.buffTime[i];
        return result;
    }
    public static void SendChanges(Player player, IReadOnlyDictionary<int, int> before)
    {
        if (Main.netMode != NetmodeID.Server || !IsLiving(player) || !IsCurrentPlayer(player)) return;
        foreach (var buff in Capture(player))
            if (!before.TryGetValue(buff.Key, out int duration) || duration != buff.Value) Send(player, buff.Key, buff.Value);
    }
    public static void Send(Player player, int buff, int duration)
    {
        if (Main.netMode != NetmodeID.Server || !IsLiving(player) || !IsCurrentPlayer(player) || buff <= 0 || duration <= 0)
            return;
        NetMessage.SendData(MessageID.AddPlayerBuff, player.whoAmI, -1, null, player.whoAmI, buff, duration);
    }
}
