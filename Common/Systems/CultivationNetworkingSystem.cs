using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public class CultivationNetworkingSystem : ModSystem
{
    // ResourceRevision can stay constant across regeneration and timer updates.
    // Keep delivery order per slot even when vanilla replaces the Player object.
    private static long nextSnapshot;
    internal static readonly long[] ClientSnapshots = new long[Main.maxPlayers];
    internal static long NextSnapshot() => System.Threading.Interlocked.Increment(ref nextSnapshot);
    internal static bool AcceptSnapshot(int slot, long order)
    {
        if ((uint)slot >= ClientSnapshots.Length || order <= ClientSnapshots[slot]) return false;
        ClientSnapshots[slot] = order;
        return true;
    }
    public override void ClearWorld() => System.Array.Clear(ClientSnapshots);
    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdatePlayers()
    {
        if (Main.netMode != NetmodeID.Server || Main.player == null) return;
        for (int i = 0; i < System.Math.Min(Main.maxPlayers, Main.player.Length); i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.TryGetModPlayer<XianXiaPlayer>(out var state)) continue;
            if (player.active) state.NetworkWasActive = true;
            else if (state.NetworkWasActive)
            {
                CommissionRequests.ResetServerSession(player);
                if (player.TryGetModPlayer<InscriptionPlayer>(out var inscription))
                    inscription.ResetSession();
                state.RetireDisconnectedTribulationEpoch();
                state.ResetNetworkSession();
            }
        }
    }
}
