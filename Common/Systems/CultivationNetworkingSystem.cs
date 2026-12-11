using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public class CultivationNetworkingSystem : ModSystem
{
    // ResourceRevision can stay constant across regeneration and timer updates.
    // Keep delivery order per slot even when vanilla replaces the Player object.
    private static long nextSnapshot;
    internal static readonly long[] ClientSnapshots = new long[Main.maxPlayers];
    internal static void SendSnapshot(int slot, CultivationSnapshot state, int toWho, int fromWho)
    {
        ModPacket packet = ModContent.GetInstance<global::XianXia.XianXia>().GetPacket();
        packet.Write((byte)4);
        packet.Write((byte)slot);
        state.Write(packet);
        packet.Write(System.Threading.Interlocked.Increment(ref nextSnapshot));
        packet.Send(toWho, fromWho);
    }
    private static readonly System.Collections.Generic.Dictionary<int, CultivationSnapshot> pending = new();

    internal static void ReceiveSnapshot(int slot, long order, CultivationSnapshot snapshot)
    {
        if ((uint)slot >= ClientSnapshots.Length || order <= ClientSnapshots[slot]) return;
        ClientSnapshots[slot] = order;
        pending.Remove(slot);
        // A release advances the slot order but must never clear a future occupant.
        if (!TryApply(slot, snapshot) && snapshot != default)
            pending[slot] = snapshot;
    }

    private static bool TryApply(int slot, CultivationSnapshot snapshot)
    {
        if (Main.player == null || slot >= Main.player.Length || Main.player[slot] is not Player player
            || !player.TryGetModPlayer<XianXiaPlayer>(out var target)) return false;
        target.NotifySnapshot(snapshot);
        target.ApplySnapshot(snapshot);
        return true;
    }

    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        // Vanilla owner expiry can arrive before the server's last field update.
        // Only the server decides when a deployed field expires or loses its owner.
        if (Main.netMode == NetmodeID.Server && messageType == MessageID.KillProjectile &&
            (uint)playerNumber < Main.maxPlayers)
        {
            var input = reader.BaseStream;
            if (!input.CanSeek || input.Length - input.Position < 3) return false;
            long start = input.Position;
            int identity = reader.ReadInt16();
            input.Position = start;
            // The server uses the sending connection as owner, not the payload byte.
            foreach (var shot in Main.projectile)
            {
                if (shot is not { active: true } || shot.owner != playerNumber || shot.identity != identity) continue;
                return shot.ModProjectile is GreenwoodArrayField or MedicineCauldronField or ThunderTalismanArray;
            }
            return false;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient || playerNumber != Main.maxPlayers + 1
            || messageType != MessageID.PlayerActive) return false;

        Stream stream = reader.BaseStream;
        long position = stream.Position;
        if (stream.Length - position < 2) return false;
        int slot = reader.ReadByte();
        bool active = reader.ReadBoolean();
        stream.Position = position;

        if (!active && slot < ClientSnapshots.Length && slot != Main.myPlayer)
        {
            // Preserve the order watermark when vanilla reuses this slot before
            // the server's empty snapshot arrives.
            pending.Remove(slot);
            TribulationEpochSystem.DeactivateReplica(slot);
            // Vanilla can retain the inactive Player object. Clear its installed
            // replica as well as pending data, without resetting packet ordering.
            TryApply(slot, default);
        }
        return false;
    }

    public override void ClearWorld()
    {
        System.Array.Clear(ClientSnapshots);
        pending.Clear();
    }
    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && pending.Count > 0)
        {
            for (int i = 0; i < ClientSnapshots.Length && pending.Count > 0; i++)
                if (pending.TryGetValue(i, out var snapshot) && TryApply(i, snapshot))
                    pending.Remove(i);
            return;
        }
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
                // Supersede even the final snapshot that an observer has not received yet.
                if (state.NetworkInitialized) SendSnapshot(i, default, -1, i);
                state.ResetNetworkSession();
                // Vanilla may reactivate this same object before the next save arrives.
                // Mirror the empty replica only after retiring the outgoing trial.
                state.ApplySnapshot(default);
            }
        }
    }
}
