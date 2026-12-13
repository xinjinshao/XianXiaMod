using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionRareVanityStep = 140;
    private const int CompanionGardenMaskStep = 142;
    private const int CompanionInspectorMaskStep = 144;
    private const int CompanionVanityRemoveRobeStep = 146;
    private const int CompanionVanityRestoreStep = 148;
    private const int VanityHeadSlot = 10;
    private const int VanityBodySlot = 11;
    private (int Head, int Body, int Legs) rareVanityOriginal;
    private Item rareVanityOriginalHead, rareVanityOriginalBody;

    private void CheckCompanionRareVanity(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        if (companionStep % 2 != 0)
        {
            if (companionStep > CompanionVanityRestoreStep && local != null && companionReturnPosition is { } position)
            {
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback rare vanity cleanup {role} step={companionStep}");
            if (companionStep > CompanionVanityRestoreStep) role = null;
            else
            {
                companionPositionFrames = 0;
                companionStep++;
            }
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

        var appearance = (owner.head, owner.body, owner.legs);
        if (companionStep == CompanionRareVanityStep)
        {
            if (++companionPositionFrames < 120) return;
            rareVanityOriginal = appearance;
            if (local == owner)
            {
                if (!owner.armor[12].IsAir)
                {
                    FailWipe("The rare vanity audit requires the social leg slot to be empty");
                    return;
                }
                rareVanityOriginalHead = owner.armor[VanityHeadSlot];
                rareVanityOriginalBody = owner.armor[VanityBodySlot];
            }
            Report($"Loopback rare vanity baseline {role}");
            companionStep++;
            return;
        }

        int garden = EquipLoader.GetEquipSlot(Mod, nameof(GardenWardenMask), EquipType.Head);
        int inspector = EquipLoader.GetEquipSlot(Mod, nameof(InspectorMask), EquipType.Head);
        int robe = EquipLoader.GetEquipSlot(Mod, nameof(FormlessSwordSoulCostume), EquipType.Body);
        int hem = EquipLoader.GetEquipSlot(Mod, nameof(FormlessSwordSoulCostume), EquipType.Legs);
        if (garden < ArmorIDs.Head.Count || inspector < ArmorIDs.Head.Count || garden == inspector
            || robe < ArmorIDs.Body.Count || hem < ArmorIDs.Legs.Count)
        {
            FailWipe("Rare vanity items do not have their registered appearance slots");
            return;
        }

        var expected = companionStep switch
        {
            CompanionGardenMaskStep => (garden, robe, hem),
            CompanionInspectorMaskStep => (inspector, robe, hem),
            CompanionVanityRemoveRobeStep => (inspector, rareVanityOriginal.Body, rareVanityOriginal.Legs),
            _ => rareVanityOriginal
        };
        if (local == owner && companionPositionFrames == 0)
        {
            owner.armor[VanityHeadSlot] = companionStep switch
            {
                CompanionGardenMaskStep => new Item(ModContent.ItemType<GardenWardenMask>()),
                CompanionInspectorMaskStep or CompanionVanityRemoveRobeStep => new Item(ModContent.ItemType<InspectorMask>()),
                _ => rareVanityOriginalHead
            };
            owner.armor[VanityBodySlot] = companionStep <= CompanionInspectorMaskStep
                ? new Item(ModContent.ItemType<FormlessSwordSoulCostume>()) : rareVanityOriginalBody;
            NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI, number2: PlayerItemSlotID.Armor0 + VanityHeadSlot);
            NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI, number2: PlayerItemSlotID.Armor0 + VanityBodySlot);
        }
        if (++companionPositionFrames < 5 || appearance != expected) return;
        if (local != null && companionStep is CompanionGardenMaskStep or CompanionInspectorMaskStep)
        {
            var mask = companionStep == CompanionGardenMaskStep
                ? ModContent.GetInstance<GardenWardenMask>().Texture : ModContent.GetInstance<InspectorMask>().Texture;
            Main.instance.LoadArmorHead(appearance.head);
            if (!CheckVanityFrameSheet(TextureAssets.ArmorHead[appearance.head].Value, mask + "_Head", 40, 56, 20))
            {
                FailWipe($"The equipped mask did not load its complete custom frame sheet on {role}: {mask}");
                return;
            }
        }
        Report($"Loopback rare vanity appearance {role} step={companionStep} head={appearance.head} body={appearance.body} legs={appearance.legs}");
        companionStep++;
    }

    private static bool CheckVanityFrameSheet(Texture2D texture, string path, int width, int height, int frames,
        bool animated = false)
    {
        if (!ReferenceEquals(texture, ModContent.Request<Texture2D>(path).Value)
            || texture.Width != width || texture.Height != height * frames) return false;
        var pixels = new Color[width * height * frames];
        texture.GetData(pixels);
        for (int frame = 0; frame < frames; frame++)
        {
            int opaque = 0;
            int start = frame * width * height;
            for (int i = start; i < start + width * height; i++)
                if (pixels[i].A > 0) opaque++;
            if (opaque == 0 || opaque == width * height) return false;
            if (animated)
                for (int previous = 0; previous < frame; previous++)
                    if (pixels.AsSpan(start, width * height).SequenceEqual(pixels.AsSpan(previous * width * height, width * height)))
                        return false;
        }
        return true;
    }
}
