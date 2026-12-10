using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace XianXia.Common.Players;

public sealed class CommissionRewardPlayer : ModPlayer
{
    private const string SaveKey = "pendingCommissionRewards";
    private readonly List<Item> pending = new();

    internal IReadOnlyList<Item> PendingRewards => pending;

    internal void Queue(Item overflow) => pending.Add(overflow);

    public override void SaveData(TagCompound tag)
    {
        if (pending.Count > 0)
            tag[SaveKey] = pending.Select(item => ItemIO.Save(item)).ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        pending.Clear();
        foreach (TagCompound saved in tag.GetList<TagCompound>(SaveKey))
        {
            Item item = ItemIO.Load(saved);
            if (!item.IsAir) pending.Add(item);
        }
    }

    public override void PostUpdate()
    {
        if (Main.GameUpdateCount % 60 == 0) TryDeliver();
    }

    internal void TryDeliver()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Player.whoAmI != Main.myPlayer || !Player.active || Player.dead) return;

        for (int index = 0; index < pending.Count;)
        {
            Item remaining = Player.GetItem(Player.whoAmI, pending[index], GetItemSettings.InventoryEntityToPlayerInventorySettings);
            if (remaining.IsAir) pending.RemoveAt(index);
            else pending[index++] = remaining;
        }
    }
}
