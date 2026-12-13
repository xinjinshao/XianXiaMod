using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using XianXia.Common.Projectiles;
using XianXia.Content.Buffs;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionRarePetStep = 150;
    private const int RarePetSummon = 152;
    private const int RarePetRepeat = 154;
    private const int RarePetSwitch = 156;
    private const int RareTabletRepeat = 158;
    private const int RarePetRejoined = 159;
    private const int RarePetDismiss = 168;
    private const int SavedRarePetStep = 170;
    private const int SavedRarePetDismiss = 171;
    private int rarePetHotbar = -1;
    private int rarePetOriginalSelection;
    private Item rarePetOriginalItem;
    private Item rarePetItem;
    private int rarePetFrames;
    private int rarePetIdentity;
    private bool rarePetReconnectComplete;
    private string savedRarePet;
    private int savedRarePetStableFrames;

    internal void SetRarePetInput(Player player)
    {
        if (phase != Phase.Companions || player.whoAmI != 0 || player != Main.LocalPlayer
            || Main.netMode != NetmodeID.MultiplayerClient || rarePetItem == null
            || companionStep is not (RarePetSummon or RarePetRepeat or RarePetSwitch or RareTabletRepeat)) return;

        player.selectedItem = rarePetHotbar;
        player.controlUseItem = companionPositionFrames == 3;
    }

    private void CheckRarePets(Player owner, Player peer, Player local)
    {
        if (!rarePetReconnectComplete && companionStep >= RarePetRepeat
            && File.Exists(Path.Combine(Main.SavePath, "rare-pet-reconnect.enabled")))
        {
            CheckRarePetReconnect(owner, peer);
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        if (companionStep % 2 != 0)
        {
            companionPositionFrames = 0;
            rarePetFrames = 0;
            Report($"Loopback rare pets ready {role} step={companionStep}{RarePetPassSuffix}");
            if (companionStep > RarePetDismiss)
            {
                if (local == owner)
                {
                    owner.inventory[rarePetHotbar] = rarePetOriginalItem;
                    owner.selectedItem = rarePetOriginalSelection;
                }
                if (local != null && companionReturnPosition is { } position)
                {
                    PinCompanionPlayer(local, position);
                    NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                }
                role = null;
            }
            else if (rarePetReconnectComplete && companionStep == RarePetSummon + 1
                && File.Exists(Path.Combine(Main.SavePath, "rare-pet-golem-reconnect.enabled")))
                companionStep = RarePetDismiss;
            else if (companionStep == RareTabletRepeat + 1) companionStep = RarePetDismiss;
            else companionStep++;
            return;
        }

        Vector2 origin = new(Main.spawnTileX * 16f, CompanionWallY * 16f);
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, local == owner ? origin : origin + Vector2.UnitX * 96f);
            if (companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        int frame = ++companionPositionFrames;
        if (local == owner && frame == 1)
        {
            switch (companionStep)
            {
                case CompanionRarePetStep:
                    rarePetHotbar = Array.FindIndex(owner.inventory, 0, 10, item => item.IsAir);
                    if (rarePetHotbar < 0)
                    {
                        FailWipe("Rare pets require an empty hotbar slot");
                        return;
                    }
                    rarePetOriginalSelection = owner.selectedItem;
                    rarePetOriginalItem = owner.inventory[rarePetHotbar];
                    break;
                case RarePetSummon:
                    rarePetItem = new Item(ModContent.ItemType<BlackFurnaceIronGolemPet>());
                    owner.inventory[rarePetHotbar] = rarePetItem;
                    break;
                case RarePetSwitch:
                    rarePetItem = new Item(ModContent.ItemType<SmallTabletPet>());
                    owner.inventory[rarePetHotbar] = rarePetItem;
                    break;
                case RarePetDismiss:
                    owner.ClearBuff(rarePetItem.buffType);
                    break;
            }
        }

        bool repeat = companionStep is RarePetRepeat or RareTabletRepeat;
        bool usingPet = repeat || companionStep is RarePetSummon or RarePetSwitch;
        if (local == owner && frame == 4 && usingPet
            && ((owner.itemAnimation > 0) == repeat
                || owner.HeldItem != rarePetItem || rarePetItem.stack != 1))
        {
            FailWipe($"Unexpected rare pet use animation or held item at step {companionStep}");
            return;
        }
        int golem = ModContent.ProjectileType<BlackFurnaceIronGolemPetProjectile>();
        int tablet = ModContent.ProjectileType<SmallTabletPetProjectile>();
        int expected = companionStep is RarePetSummon or RarePetRepeat ? golem
            : companionStep is RarePetSwitch or RareTabletRepeat ? tablet : 0;
        Projectile found = null;
        bool switchingOnRemote = companionStep == RarePetSwitch && local != owner;
        bool previousPetVisible = false;
        foreach (Projectile pet in Main.ActiveProjectiles)
        {
            if (pet.type != golem && pet.type != tablet) continue;
            if (pet.owner != owner.whoAmI || pet.damage != 0 || pet.hostile || pet.minion
                || pet.minionSlots != 0 || !float.IsFinite(pet.Center.X + pet.Center.Y))
            {
                FailWipe($"Invalid rare pet on {role} at step {companionStep}");
                return;
            }
            if (pet.hide && usingPet) continue;
            if (switchingOnRemote && pet.type == golem)
            {
                if (previousPetVisible)
                {
                    FailWipe($"Duplicate golems during the rare pet switch on {role}");
                    return;
                }
                previousPetVisible = true;
                continue;
            }
            if (found != null)
            {
                FailWipe($"Duplicate visible rare pets on {role} at step {companionStep}");
                return;
            }
            found = pet;
        }
        if (repeat && found?.identity != rarePetIdentity)
        {
            FailWipe($"The active rare pet was replaced or removed during repeat use on {role} at step {companionStep}");
            return;
        }
        if (local != null && usingPet && found?.type == expected)
        {
            const int frames = OwnerBoundVanityPet.AnimationFrames;
            if (found.frame < 0 || found.frame >= frames)
            {
                FailWipe($"Invalid rare pet animation frame on {role}: {found.frame}");
                return;
            }
            if (rarePetFrames == 0)
            {
                Main.instance.LoadProjectile(expected);
                Texture2D texture = TextureAssets.Projectile[expected].Value;
                string path = "XianXia/Content/Projectiles/" + found.ModProjectile.Name;
                if (Main.projFrames[expected] != frames || !CheckVanityFrameSheet(texture, path, 32, 32, frames, animated: true))
                {
                    FailWipe($"Invalid rare pet animation texture on {role}: {path}");
                    return;
                }
            }
            rarePetFrames |= 1 << found.frame;
        }
        if (frame < 40 || previousPetVisible || (found?.type ?? 0) != expected
            || local != null && usingPet && rarePetFrames != (1 << OwnerBoundVanityPet.AnimationFrames) - 1)
        {
            if (frame == 300)
            {
                string buff = local == owner && rarePetItem != null
                    ? owner.HasBuff(rarePetItem.buffType).ToString() : "unobserved";
                FailWipe($"Rare pet did not settle on {role} at step {companionStep}: "
                    + $"expected={expected}, visible={found?.type}, old={previousPetVisible}, frames={rarePetFrames}, "
                    + $"localOwnerBuff={buff}");
            }
            return;
        }
        if (local == owner && rarePetItem != null
            && (owner.HasBuff(rarePetItem.buffType) != usingPet || rarePetItem.stack != 1))
        {
            FailWipe($"Incorrect pet buff or item stack after step {companionStep}");
            return;
        }
        if (companionStep is RarePetSummon or RarePetSwitch) rarePetIdentity = found.identity;
        Report($"Loopback rare pets verified {role} step={companionStep}{RarePetPassSuffix}");
        companionStep++;
    }

    private string RarePetPassSuffix => rarePetReconnectComplete ? " after reconnect" : "";

    private void CheckSavedRarePetJoin(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        savedRarePet ??= File.ReadAllText(Path.Combine(Main.SavePath, "saved-rare-pet.enabled"));
        bool golem = savedRarePet == "golem";
        int type = golem ? ModContent.ProjectileType<BlackFurnaceIronGolemPetProjectile>()
            : ModContent.ProjectileType<SmallTabletPetProjectile>();
        int buff = golem ? ModContent.BuffType<BlackFurnaceIronGolemPetBuff>() : ModContent.BuffType<SmallTabletPetBuff>();
        bool expectPet = companionStep == SavedRarePetStep;
        if (!expectPet && local == owner && companionPositionFrames == 0) owner.ClearBuff(buff);
        companionPositionFrames++;

        Projectile restored = null;
        foreach (Projectile pet in Main.ActiveProjectiles)
        {
            if (pet.ModProjectile is not OwnerBoundVanityPet) continue;
            if (restored != null || pet.type != type || pet.owner != owner.whoAmI || pet.damage != 0 || pet.hostile || pet.minion)
            {
                FailWipe($"Unexpected saved rare pet on {role}: type={pet.type}, owner={pet.owner}");
                return;
            }
            restored = pet;
        }

        bool ready = expectPet ? restored != null && !restored.hide : restored == null;
        if (local == owner) ready &= owner.HasBuff(buff) == expectPet;
        savedRarePetStableFrames = ready ? savedRarePetStableFrames + 1 : 0;
        if (savedRarePetStableFrames < 30)
        {
            if (companionPositionFrames == 600)
                FailWipe($"Saved rare pet did not settle on {role}: restored={restored != null}, hidden={restored?.hide}");
            return;
        }
        Report($"Loopback saved rare pet {role} {savedRarePet} active={expectPet}");
        companionPositionFrames = savedRarePetStableFrames = 0;
        if (expectPet) companionStep++;
        else role = null;
    }

    private void CheckRarePetReconnect(Player owner, Player peer)
    {
        bool vacant = companionStep != RarePetRejoined;
        if (!peer.active || owner.active == vacant || !vacant && owner.name != "Reader0") return;

        foreach (Projectile pet in Main.ActiveProjectiles)
            if (pet.ModProjectile is OwnerBoundVanityPet)
            {
                companionPositionFrames = 0;
                return;
            }

        if (++companionPositionFrames < 60) return;
        companionPositionFrames = 0;
        Report($"Loopback rare pet reconnect {role} vacant={vacant} slot={owner.whoAmI}");
        if (vacant) companionStep = RarePetRejoined;
        else
        {
            rarePetReconnectComplete = true;
            companionStep = CompanionRarePetStep;
        }
    }
}
