using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private Item[] tabletCapacityInventory;
    private int tabletCapacityStable;
    private bool tabletCapacityReady, tabletCapacityPicked;

    private bool CheckTabletLootCapacity(bool server, Player owner, Player peer, int decree, int jade)
    {
        if (tabletCapacityReady) return true;
        if (!TabletLootMarker("space"))
        {
            if (!server && Main.LocalPlayer == owner && tabletCapacityInventory == null)
            {
                tabletCapacityInventory = (Item[])owner.inventory.Clone();
                for (int slot = 0; slot < 50; slot++)
                {
                    owner.inventory[slot] = new Item(ItemID.DirtBlock, 9999);
                    NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI, number2: slot);
                }
            }
            bool full = true;
            for (int slot = 0; slot < 50; slot++)
                full &= owner.inventory[slot].type == ItemID.DirtBlock && owner.inventory[slot].stack == 9999;
            bool reachedDrop = false;
            foreach (Item item in Main.ActiveItems)
            {
                if (item.type != decree && item.type != jade) continue;
                if (Vector2.DistanceSquared(owner.Center, item.Center) <= 24 * 24 && item.noGrabDelay <= 0)
                    reachedDrop = true;
            }
            bool blocked = full && reachedDrop && CountTabletLoot(decree) == tabletLootDecree
                && CountTabletLoot(jade) == tabletLootJade
                && CountTabletInventory(peer, decree) == tabletPickupBaseline.Value.PeerDecree
                && CountTabletInventory(peer, jade) == tabletPickupBaseline.Value.PeerJade;
            tabletCapacityStable = blocked ? tabletCapacityStable + 1 : 0;
            if (tabletCapacityStable == 30)
                Report($"Loopback tablet loot full {role} cycle={tabletLootCycle} decree={tabletLootDecree} jade={tabletLootJade}");
            return false;
        }
        if (!server && Main.LocalPlayer == owner && owner.inventory[0].type == ItemID.DirtBlock
            && owner.inventory[1].type == ItemID.DirtBlock)
        {
            ReserveTabletStack(owner, 0, decree, tabletLootDecree);
            ReserveTabletStack(owner, 1, jade, tabletLootJade);
        }
        if (!TabletStackReady(owner.inventory[0], decree, tabletLootDecree)
            || !TabletStackReady(owner.inventory[1], jade, tabletLootJade)) return false;
        tabletPickupBaseline = (CountTabletInventory(owner, decree), CountTabletInventory(owner, jade),
            tabletPickupBaseline.Value.PeerDecree, tabletPickupBaseline.Value.PeerJade);
        tabletCapacityReady = true;
        Report($"Loopback tablet loot space {role} cycle={tabletLootCycle}");
        return true;
    }

    private static bool TabletStackReady(Item item, int type, int quantity) =>
        quantity == 0 ? item.type == ItemID.DirtBlock : item.type == type && item.maxStack - item.stack == quantity;

    private static void ReserveTabletStack(Player owner, int slot, int type, int quantity)
    {
        if (quantity == 0) return;
        var item = new Item(type);
        item.stack = item.maxStack - quantity;
        owner.inventory[slot] = item;
        NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI, number2: slot);
    }

    private bool RestoreTabletLootInventory(bool server, Player owner)
    {
        if (!TabletLootMarker("restore")) return false;
        if (!server && Main.LocalPlayer == owner)
        {
            Array.Copy(tabletCapacityInventory, owner.inventory, 50);
            tabletCapacityInventory = null;
            for (int slot = 0; slot < 50; slot++)
                NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI, number2: slot);
        }
        Report($"Loopback tablet loot restored {role} cycle={tabletLootCycle}");
        return true;
    }
}
