using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int companionStep;
    private int companionObservations;
    private int companionStableFrames;
    private bool companionActionTaken;
    private bool companionAccessoryEquipped;
    private Item[] companionItems;
    private const int CompanionAccessorySlot = 3;

    private void CheckLiveCompanions(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, $"companion-{companionStep}.enabled"))) return;
        Player owner = Main.player[0], peer = Main.player[1];
        if (!owner.active || !peer.active || owner.dead || peer.dead) return;
        Player local = server ? null : Main.LocalPlayer;
        Item item = companionItems[companionStep / 4];
        int stage = companionStep % 4;
        int expectedOwnerCount = stage is 1 or 3 ? 0 : 1;
        int expectedPeerCount = stage == 3 ? 0 : 1;
        float slots = item.ModItem is ArchivedImmortalSoulContract ? 2f : 1f;
        if (local != null && slots == 2f && stage == 0 && !companionAccessoryEquipped)
        {
            if (local.maxMinions != 1 || !local.armor[CompanionAccessorySlot].IsAir)
            {
                FailWipe("the archived soul fixture needs one minion slot and a free accessory slot");
                return;
            }
            if (!CheckArchivedSoulCapacity(local, item)) return;
            local.armor[CompanionAccessorySlot] = new Item(ModContent.ItemType<NascentSoulCloneTalisman>());
            companionAccessoryEquipped = true;
            return;
        }
        int ownerCount = 0, peerCount = 0;
        bool allCanAct = true;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.type != item.shoot) continue;
            if (projectile.owner == 0) ownerCount++;
            if (projectile.owner == 1) peerCount++;
            allCanAct &= projectile.ModProjectile is SmallArtifactSpirit { CanAct: true }
                && projectile.minion && projectile.minionSlots == slots;
        }

        if (++companionObservations % 180 == 1)
            Report($"Loopback companion state {role} step={companionStep} owner={ownerCount}/{owner.HasBuff(item.buffType)} peer={peerCount}/{peer.HasBuff(item.buffType)}");

        if (!companionActionTaken && local != null && (stage is 0 or 3 || local.whoAmI == 0))
        {
            int localCount = local.whoAmI == 0 ? ownerCount : peerCount;
            if (stage is 1 or 3)
            {
                local.ClearBuff(item.buffType);
                companionActionTaken = true;
            }
            else if (localCount == 0 && CheckLiveCompanionUse(local, item, spawn: true))
            {
                companionActionTaken = true;
                return;
            }
        }

        if (!allCanAct || ownerCount != expectedOwnerCount || peerCount != expectedPeerCount)
        {
            companionStableFrames = 0;
            return;
        }
        if (local != null)
        {
            bool shouldHaveCompanion = (local.whoAmI == 0 ? expectedOwnerCount : expectedPeerCount) == 1;
            if (local.HasBuff(item.buffType) != shouldHaveCompanion
                || CheckLiveCompanionUse(local, item) == shouldHaveCompanion)
            {
                companionStableFrames = 0;
                return;
            }
        }
        // Observe longer than the projectile's initial lifetime to prove buff upkeep.
        if (++companionStableFrames < 240) return;
        Report($"Loopback companions {role} step={companionStep} owner={ownerCount} peer={peerCount}");
        companionStep++;
        companionStableFrames = 0;
        companionActionTaken = false;
        if (companionStep != companionItems.Length * 4) return;
        if (local != null && companionAccessoryEquipped) local.armor[CompanionAccessorySlot].TurnToAir();
        role = null;
    }

    private bool CheckArchivedSoulCapacity(Player player, Item item)
    {
        if (SpiritSummonRequirements.GetFailure(player, item.shoot, 2f) == "SlotsFull"
            && !CheckLiveCompanionUse(player, item)) return true;
        FailWipe("the archived soul must reject a one-slot player");
        return false;
    }

    private bool CheckLiveCompanionUse(Player player, Item item, bool spawn = false)
    {
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        try
        {
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            if (!item.ModItem.CanUseItem(player)) return false;
            if (spawn)
            {
                var source = new EntitySource_ItemUse_WithAmmo(player, item, 0);
                item.ModItem.Shoot(player, source, player.Center, Vector2.Zero, item.shoot, item.damage, item.knockBack);
            }
            return true;
        }
        finally
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
        }
    }
}
