using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool tabletContestStaged;
    private long? tabletContestReleaseAt;

    private static Item FirstTabletLoot()
    {
        int decree = ModContent.ItemType<BrokenDecreeItem>();
        int jade = ModContent.ItemType<BrokenHeavenJade>();
        foreach (Item item in Main.ActiveItems)
            if (item.type == decree || item.type == jade)
                return item;
        return null;
    }

    private bool TabletContestReleased()
    {
        if (tabletContestReleaseAt == null)
        {
            string path = Path.Combine(Main.SavePath, $"tablet-loot-{tabletLootCycle}-release.txt");
            if (File.Exists(path) && long.TryParse(File.ReadAllText(path), out long releaseAt))
                tabletContestReleaseAt = releaseAt;
        }
        return tabletContestReleaseAt is long release
            && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= release;
    }

    private bool CheckTabletLootContest(bool server, Player owner, Player peer, int decree, int jade)
    {
        if (!tabletContestStaged)
        {
            Item drop = FirstTabletLoot();
            if (drop == null || CountTabletLoot(decree) != tabletLootDecree || CountTabletLoot(jade) != tabletLootJade)
            {
                FailWipe("Tablet Guard materials changed before the pickup contest");
                return false;
            }
            if (Vector2.DistanceSquared(owner.Center, drop.Center - new Vector2(64, 0)) > 32 * 32
                || Vector2.DistanceSquared(peer.Center, drop.Center + new Vector2(64, 0)) > 32 * 32)
                return false;
            tabletContestStaged = true;
            Report($"Loopback tablet loot staged {role} cycle={tabletLootCycle}");
        }
        if (!TabletContestReleased()) return false;

        var baseline = tabletPickupBaseline.Value;
        int ownerDecree = CountTabletInventory(owner, decree) - baseline.OwnerDecree;
        int ownerJade = CountTabletInventory(owner, jade) - baseline.OwnerJade;
        int peerDecree = CountTabletInventory(peer, decree) - baseline.PeerDecree;
        int peerJade = CountTabletInventory(peer, jade) - baseline.PeerJade;
        if (ownerDecree < 0 || ownerJade < 0 || peerDecree < 0 || peerJade < 0
            || ownerDecree + peerDecree > tabletLootDecree || ownerJade + peerJade > tabletLootJade)
        {
            FailWipe($"Tablet Guard contest changed material totals: owner={ownerDecree}/{ownerJade} peer={peerDecree}/{peerJade}");
            return false;
        }
        string split = $"{ownerDecree}-{ownerJade}-{peerDecree}-{peerJade}";
        bool settled = CountTabletLoot(decree) == 0 && CountTabletLoot(jade) == 0
            && ownerDecree + peerDecree == tabletLootDecree && ownerJade + peerJade == tabletLootJade
            && (server || TabletLootMarker($"split-{split}"));
        tabletPickupStable = settled ? tabletPickupStable + 1 : 0;
        if (tabletPickupStable < 30) return false;
        Report($"Loopback tablet loot contested {role} cycle={tabletLootCycle} split={split}");
        return true;
    }
}
