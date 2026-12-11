using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Items;

namespace XianXia.Common.Players;

public sealed class BossBagRewardPlayer : ModPlayer
{
    private const string SaveKey = "pendingBossBagRewards";
    private readonly List<Item> pending = new();
    private int announcedStacks;

    public override void OnEnterWorld() => announcedStacks = 0;

    public override void Load() => On_CommonCode.DropItem_DropAttemptInfo_int_int_bool += DeliverBagDrop;
    public override void Unload() => On_CommonCode.DropItem_DropAttemptInfo_int_int_bool -= DeliverBagDrop;

    public override void PlayerDisconnect()
    {
        // Terraria stores participation by slot. A later occupant must earn their own bag.
        int slot = Player.whoAmI;
        if (Main.netMode != NetmodeID.Server || (uint)slot >= Main.maxPlayers) return;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC?.Mod != Mod || !npc.boss) continue;
            npc.playerInteraction[slot] = false;
            if (npc.lastInteraction == slot) npc.lastInteraction = Main.maxPlayers;
        }
    }

    private static void DeliverBagDrop(On_CommonCode.orig_DropItem_DropAttemptInfo_int_int_bool original,
        DropAttemptInfo info, int item, int stack, bool scattered)
    {
        // Keep the original drop rules and rolls. Only change delivery for the local opener.
        if (Main.netMode != NetmodeID.MultiplayerClient || info.IsInSimulation || info.npc != null
            || info.player != Main.LocalPlayer || info.item <= 0 || ItemLoader.GetItem(info.item) is not CultivationBossBag)
        {
            original(info, item, stack, scattered);
            return;
        }
        var owner = info.player.GetModPlayer<BossBagRewardPlayer>();
        Item overflow = owner.Receive(new Item(item, stack, -1));
        if (!overflow.IsAir) owner.pending.Add(overflow);
    }

    private Item Receive(Item item) => Player.GetItem(Player.whoAmI, item,
        GetItemSettings.InventoryEntityToPlayerInventorySettings);

    public override void SaveData(TagCompound tag)
    {
        if (pending.Count > 0) tag[SaveKey] = pending.Select(item => ItemIO.Save(item)).ToList();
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
        if (pending.Count == 0 || Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer
            || !Player.active || Player.dead || Main.gameMenu) return;
        if (Main.GameUpdateCount % 60 == 0) TryDeliver();

        // Aggregate one bag's rolls and suppress unchanged retries.
        if (announcedStacks == pending.Count) return;
        announcedStacks = pending.Count;
        if (announcedStacks == 0)
            Main.NewText(Language.GetTextValue("Mods.XianXia.BossBags.Delivered"), 120, 245, 220);
        else
            Main.NewText(Language.GetTextValue("Mods.XianXia.BossBags.Pending", announcedStacks), 255, 210, 120);
    }

    private void TryDeliver()
    {
        for (int i = 0; i < pending.Count;)
        {
            Item remaining = Receive(pending[i]);
            if (remaining.IsAir) pending.RemoveAt(i);
            else pending[i++] = remaining;
        }
    }
}
