using System;
using System.Collections.Generic;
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
    [ThreadStatic] private static Player claimant;
    [ThreadStatic] private static string owner;

    public override void ClearWorld()
    {
        lock (Drops) Drops.Clear();
    }

    internal static void Track(Player player, NPC npc, Item item, int slot)
    {
        if (claimant != player || owner == null) return;
        lock (Drops) Drops.Add(new(owner, npc.ModNPC.Name, item.Clone(), item, slot));
    }

    public override void SaveWorldData(TagCompound tag)
    {
        var saved = new List<TagCompound>();
        lock (Drops)
        {
            foreach (var drop in Drops)
            {
                Item reward = drop.Reward.Clone();
                if (drop.Ground is Item ground)
                {
                    // Never restore a collected stack, a replacement in its slot, or extra merged items.
                    if (!ground.active || ground.IsAir || ground.type != reward.type
                        || !ReferenceEquals(Main.item[drop.Slot], ground)) continue;
                    reward.stack = Math.Min(ground.stack, reward.stack);
                }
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
            foreach (var entry in tag.GetList<TagCompound>("drops"))
            {
                Item item = ItemIO.Load(entry.GetCompound("reward"));
                if (!item.IsAir && item.stack <= item.maxStack)
                    Drops.Add(new(entry.GetString("owner"), entry.GetString("resident"), item, null, -1));
            }
        }
    }

    internal static NetworkText Handle(Player player, CultivationTownNPC town, byte[] token)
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
                var pending = Drops.Where(d => d.Ground == null && d.Owner == owner && d.Resident == town.Name).ToArray();
                if (pending.Length == 0) return town.ClaimCommissionOnServer(player);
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
