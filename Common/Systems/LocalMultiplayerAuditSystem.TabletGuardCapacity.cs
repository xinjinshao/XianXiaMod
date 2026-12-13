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
    private bool tabletPartialConfirmed;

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
        bool partial = TabletLootMarker("partial");
        int decreeCapacity = partial ? tabletLootDecree / 2 : tabletLootDecree;
        int jadeCapacity = partial ? tabletLootJade / 2 : tabletLootJade;
        if (!server && Main.LocalPlayer == owner && owner.inventory[0].type == ItemID.DirtBlock
            && owner.inventory[1].type == ItemID.DirtBlock)
        {
            ReserveTabletStack(owner, 0, decree, decreeCapacity);
            ReserveTabletStack(owner, 1, jade, jadeCapacity);
        }
        if (!TabletStackReady(owner.inventory[0], decree, decreeCapacity)
            || !TabletStackReady(owner.inventory[1], jade, jadeCapacity)) return false;
        tabletPickupBaseline = (CountTabletInventory(owner, decree), CountTabletInventory(owner, jade),
            tabletPickupBaseline.Value.PeerDecree, tabletPickupBaseline.Value.PeerJade);
        tabletCapacityReady = true;
        Report($"Loopback tablet loot space {role} cycle={tabletLootCycle}");
        return true;
    }

    private Item FirstPartialTabletLoot(Player owner)
    {
        if (tabletPartialConfirmed) return null;
        Item decreeSlot = owner.inventory[0], jadeSlot = owner.inventory[1];
        foreach (Item item in Main.ActiveItems)
        {
            if (tabletLootDecree == 2 && item.type == decreeSlot.type && decreeSlot.stack < decreeSlot.maxStack
                || tabletLootJade == 2 && item.type == jadeSlot.type && jadeSlot.stack < jadeSlot.maxStack)
                return item;
        }
        return null;
    }

    private void CheckTabletPartialPickup(Player owner, Player peer, int decree, int jade)
    {
        if (!TabletLootMarker("pickup")) return;
        int ownerDecree = tabletLootDecree / 2, ownerJade = tabletLootJade / 2;
        int remainingDecree = tabletLootDecree - ownerDecree, remainingJade = tabletLootJade - ownerJade;
        var baseline = tabletPickupBaseline.Value;
        bool peerPicking = tabletPartialConfirmed && TabletLootMarker("peer-pickup");
        int worldDecree = CountTabletLoot(decree), worldJade = CountTabletLoot(jade);
        int actualOwnerDecree = CountTabletInventory(owner, decree) - baseline.OwnerDecree;
        int actualOwnerJade = CountTabletInventory(owner, jade) - baseline.OwnerJade;
        int actualPeerDecree = CountTabletInventory(peer, decree) - baseline.PeerDecree;
        int actualPeerJade = CountTabletInventory(peer, jade) - baseline.PeerJade;
        bool settled = worldDecree == (peerPicking ? 0 : remainingDecree)
            && worldJade == (peerPicking ? 0 : remainingJade)
            && actualOwnerDecree == ownerDecree && actualOwnerJade == ownerJade
            && actualPeerDecree == (peerPicking ? remainingDecree : 0)
            && actualPeerJade == (peerPicking ? remainingJade : 0);
        if (!settled && Main.GameUpdateCount % 300 == 0)
            Report($"Loopback tablet partial waiting {role} cycle={tabletLootCycle} world={worldDecree}/{worldJade} "
                + $"owner={actualOwnerDecree}/{actualOwnerJade} peer={actualPeerDecree}/{actualPeerJade}");
        tabletPickupStable = settled ? tabletPickupStable + 1 : 0;
        if (tabletPickupStable < 30) return;
        if (!tabletPartialConfirmed)
        {
            tabletPartialConfirmed = true;
            tabletPickupStable = 0;
            Report($"Loopback tablet loot partial {role} cycle={tabletLootCycle} owner={ownerDecree}/{ownerJade} world={remainingDecree}/{remainingJade}");
        }
        else if (peerPicking)
        {
            tabletCapacityPicked = true;
            Report($"Loopback tablet loot remainder {role} cycle={tabletLootCycle} owner={ownerDecree}/{ownerJade} peer={remainingDecree}/{remainingJade}");
        }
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
