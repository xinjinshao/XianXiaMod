using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace XianXia.Common.Players;

public sealed class CommissionRewardPlayer : ModPlayer
{
    private byte[] secret = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

    internal byte[] WorldToken() => System.Security.Cryptography.HMACSHA256.HashData(
        secret, Main.ActiveWorldFileData.UniqueId.ToByteArray());

    private const string SaveKey = "pendingCommissionRewards";
    private readonly List<Item> pending = new();

    internal IReadOnlyList<Item> PendingRewards => pending;

    internal void Queue(Item overflow) => pending.Add(overflow);

    public override void SaveData(TagCompound tag)
    {
        tag["commissionSecret"] = secret;
        if (pending.Count > 0)
            tag[SaveKey] = pending.Select(item => ItemIO.Save(item)).ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.GetByteArray("commissionSecret") is { Length: 32 } savedSecret) secret = savedSecret;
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
        if (Main.netMode != NetmodeID.SinglePlayer || Player.whoAmI != Main.myPlayer || !Player.active || Player.dead || Player.ghost) return;

        for (int index = 0; index < pending.Count;)
        {
            Item remaining = Player.GetItem(Player.whoAmI, pending[index], GetItemSettings.InventoryEntityToPlayerInventorySettings);
            if (remaining.IsAir) pending.RemoveAt(index);
            else pending[index++] = remaining;
        }
    }
}
