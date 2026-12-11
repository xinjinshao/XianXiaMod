using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public sealed class CommissionRecovery : ModSystem
{
    private sealed record Drop(string Owner, string Resident, Item Reward, Item Ground, int Slot);
    private static readonly List<Drop> Drops = new();
    private readonly Dictionary<int, (Drop Drop, Player Player, int Peer, int Age)> pendingOwners = new();
    [ThreadStatic] private static Player claimant;
    [ThreadStatic] private static string owner;

    public override void ClearWorld()
    {
        lock (Drops)
        {
            Drops.Clear();
            pendingOwners.Clear();
        }
    }

    internal static bool IsTracked(Item item)
    {
        lock (Drops)
        {
            foreach (var drop in Drops)
                if (ReferenceEquals(drop.Ground, item) && drop.Reward.type == item.type
                    && ReferenceEquals(Main.item[drop.Slot], item)) return true;
            return false;
        }
    }

    internal static void Track(Player player, NPC npc, Item item, int slot)
    {
        if (claimant != player || owner == null) return;
        lock (Drops) Drops.Add(new(owner, npc.ModNPC.Name, item.Clone(), item, slot));
    }

    // Vanilla SyncItem can clear a reservation even when a full inventory leaves the stack in place.
    // Remember only updates from the current owner, then let the engine decode the entire packet.
    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        if (Main.netMode != NetmodeID.Server || messageType != MessageID.SyncItem || (uint)playerNumber >= Main.maxPlayers)
            return false;
        var stream = reader.BaseStream;
        if (!stream.CanSeek || stream.Length - stream.Position < sizeof(short)) return false;
        long position = stream.Position;
        int slot = reader.ReadInt16();
        stream.Position = position;
        if ((uint)slot >= Main.maxItems || Main.item[slot] is not { active: true } item
            || item.playerIndexTheItemIsReservedFor != playerNumber || Main.player[playerNumber] is not { active: true } player)
            return false;
        lock (Drops)
        {
            var drop = Drops.Find(d => d.Slot == slot && ReferenceEquals(d.Ground, item) && d.Reward.type == item.type);
            if (drop != null) pendingOwners[slot] = (drop, player, playerNumber, item.timeSinceTheItemHasBeenReservedForSomeone);
        }
        return false;
    }

    // A later merge must never replenish the part already picked up by the claimant.
    // Called under the Drops lock before vanilla merges and before persisting a snapshot.
    private static void ReconcileGroundDrops()
    {
        for (int i = Drops.Count - 1; i >= 0; i--)
        {
            Drop drop = Drops[i];
            if (drop.Ground is not Item ground) continue;
            if (!ground.active || ground.IsAir || ground.type != drop.Reward.type
                || !ReferenceEquals(Main.item[drop.Slot], ground))
            {
                Drops.RemoveAt(i);
                continue;
            }
            drop.Reward.stack = Math.Min(drop.Reward.stack, ground.stack);
        }
    }

    public override void PreUpdateItems()
    {
        if (Main.netMode != NetmodeID.Server) return;
        KeyValuePair<int, (Drop, Player, int, int)>[] updates;
        lock (Drops)
        {
            ReconcileGroundDrops();
            if (pendingOwners.Count == 0) return;
            updates = pendingOwners.ToArray();
            pendingOwners.Clear();
        }
        foreach (var (slot, pending) in updates)
        {
            var (drop, player, peer, age) = pending;
            Item item = Main.item[slot];
            if (!player.active || player.whoAmI != peer || !ReferenceEquals(Main.player[peer], player)
                || !ReferenceEquals(item, drop.Ground) || !item.active || item.IsAir || item.type != drop.Reward.type
                || item.playerIndexTheItemIsReservedFor != Main.maxPlayers) continue;
            item.playerIndexTheItemIsReservedFor = player.whoAmI;
            item.timeSinceTheItemHasBeenReservedForSomeone = age;
            NetMessage.SendData(MessageID.ItemOwner, number: slot);
        }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        var saved = new List<TagCompound>();
        lock (Drops)
        {
            ReconcileGroundDrops();
            foreach (var drop in Drops)
            {
                Item reward = drop.Reward.Clone();
                saved.Add(new TagCompound { ["owner"] = drop.Owner, ["resident"] = drop.Resident, ["reward"] = ItemIO.Save(reward) });
            }
        }
        if (saved.Count > 0) tag["drops"] = saved;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        lock (Drops)
        {
            Drops.Clear();
            pendingOwners.Clear();
            foreach (var entry in tag.GetList<TagCompound>("drops"))
            {
                Item item = ItemIO.Load(entry.GetCompound("reward"));
                if (!item.IsAir && item.stack <= item.maxStack)
                    Drops.Add(new(entry.GetString("owner"), entry.GetString("resident"), item, null, -1));
            }
        }
    }

    private static Drop[] Outstanding(string digest, string resident) =>
        Drops.Where(d => d.Ground == null && d.Owner == digest && d.Resident == resident).ToArray();

    internal static NetworkText Preview(Player player, CultivationTownNPC town, byte[] token)
    {
        if (Main.netMode != NetmodeID.Server || !town.CanInteractForCommission(player)) return null;
        lock (Drops)
        {
            var pending = Outstanding(Convert.ToHexString(SHA256.HashData(token)), town.Name);
            return pending.Length == 0 ? null : NetworkText.FromKey("Mods.XianXia.NPCs.Commission.RecoveryHint",
                CommissionRewards.Describe(pending.Select(d => (d.Reward.type, d.Reward.stack)).ToArray()),
                NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Button"));
        }
    }

    internal static NetworkText Handle(Player player, CultivationTownNPC town, byte[] token, bool initialOnly = false)
    {
        const string prefix = "Mods.XianXia.NPCs.Commission.";
        if (Main.netMode != NetmodeID.Server || !town.CanInteractForCommission(player))
            return NetworkText.FromKey(prefix + "Unavailable");
        lock (Drops)
        {
            claimant = player;
            owner = Convert.ToHexString(SHA256.HashData(token));
            try
            {
                var pending = Outstanding(owner, town.Name);
                if (pending.Length == 0)
                {
                    if (initialOnly && town.InitialClaimed) return NetworkText.FromKey(prefix + "AlreadyClaimed");
                    return town.ClaimCommissionOnServer(player);
                }
                int missing = CommissionRewards.MissingDeliverySlots(player, pending.Length);
                if (missing > 0) return NetworkText.FromKey(prefix + "RecoveryBusy", missing);
                foreach (var drop in pending)
                {
                    if (!CommissionRewards.Spawn(player, town.NPC, drop.Reward.type, drop.Reward.stack))
                        return NetworkText.FromKey(prefix + "RecoveryBusy", 1);
                    Drops.Remove(drop);
                }
                return NetworkText.FromKey(prefix + "Recovered",
                    CommissionRewards.Describe(pending.Select(d => (d.Reward.type, d.Reward.stack)).ToArray()));
            }
            finally
            {
                claimant = null;
                owner = null;
            }
        }
    }
}
