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

    private void CheckLiveCompanions(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, $"companion-{companionStep}.enabled"))) return;
        Player owner = Main.player[0], peer = Main.player[1];
        if (!owner.active || !peer.active || owner.dead || peer.dead) return;
        Player local = server ? null : Main.LocalPlayer;
        var item = new Item(ModContent.ItemType<FurnaceAshSpiritContract>());
        int expectedOwnerCount = companionStep == 1 ? 0 : 1;
        int ownerCount = 0, peerCount = 0;
        bool allCanAct = true;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.type != item.shoot) continue;
            if (projectile.owner == 0) ownerCount++;
            if (projectile.owner == 1) peerCount++;
            allCanAct &= projectile.ModProjectile is SmallArtifactSpirit { CanAct: true };
        }

        if (++companionObservations % 180 == 1)
            Report($"Loopback companion state {role} step={companionStep} owner={ownerCount}/{owner.HasBuff(item.buffType)} peer={peerCount}/{peer.HasBuff(item.buffType)}");

        if (!companionActionTaken && local != null && (companionStep != 2 || local.whoAmI == 0))
        {
            int localCount = local.whoAmI == 0 ? ownerCount : peerCount;
            if (companionStep == 1 && local.whoAmI == 0)
            {
                local.ClearBuff(item.buffType);
                companionActionTaken = true;
            }
            else if (companionStep != 1 && localCount == 0 && item.ModItem.CanUseItem(local))
            {
                var source = new EntitySource_ItemUse_WithAmmo(local, item, 0);
                item.ModItem.Shoot(local, source, local.Center, Vector2.Zero, item.shoot, item.damage, item.knockBack);
                companionActionTaken = true;
                return;
            }
        }

        if (!allCanAct || ownerCount != expectedOwnerCount || peerCount != 1)
        {
            companionStableFrames = 0;
            return;
        }
        if (local != null)
        {
            bool shouldHaveCompanion = local.whoAmI == 1 || companionStep != 1;
            if (local.HasBuff(item.buffType) != shouldHaveCompanion
                || item.ModItem.CanUseItem(local) == shouldHaveCompanion) return;
        }
        // Observe longer than the projectile's initial lifetime to prove buff upkeep.
        if (++companionStableFrames < 240) return;
        Report($"Loopback companions {role} step={companionStep} owner={ownerCount} peer={peerCount}");
        companionStep++;
        companionStableFrames = 0;
        companionActionTaken = false;
        if (companionStep == 3) role = null;
    }
}
