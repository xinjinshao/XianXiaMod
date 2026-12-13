using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionCloudBottleJumpStep = 132;
    private const int CompanionCloudBottleStackedJumpStep = 134;
    private const int CompanionJiaoWingStep = 136;
    private const int CompanionMoonboneWingStep = 138;
    private const int SecondCloudBottleSlot = 4;
    private const int CloudJumpPress = 13;
    private const int ExtraPress = 25;
    private int cloudJumpFrame, cloudJumpStarts;
    private float cloudJumpPreviousY;
    private bool cloudJumpFloorPlaced, cloudJumpRising, cloudJumpSlowed;
    private Item cloudJumpOriginalSecondItem;
    private bool? cloudJumpFocus;

    private bool IsCloudBottleJumpPlayer(Player player) =>
        cloudJumpFrame > 0 && Main.netMode == NetmodeID.MultiplayerClient && player == Main.LocalPlayer
        && player.whoAmI == 0 && companionStep is CompanionCloudBottleJumpStep or CompanionCloudBottleStackedJumpStep
            or CompanionJiaoWingStep or CompanionMoonboneWingStep;

    internal void BeginCloudBottleJumpInput(Player player)
    {
        if (!IsCloudBottleJumpPlayer(player)) return;
        // Keep the normal input path active while the other test client owns desktop focus.
        cloudJumpFocus = Main.hasFocus;
        Main.hasFocus = true;
    }

    internal void EndCloudBottleJumpInput(Player player)
    {
        if (player != Main.LocalPlayer || cloudJumpFocus is not { } previous) return;
        Main.hasFocus = previous;
        cloudJumpFocus = null;
    }

    internal void SetCloudBottleJumpControls(Player player)
    {
        if (IsCloudBottleJumpPlayer(player))
            player.controlJump = companionStep >= CompanionJiaoWingStep || cloudJumpFrame is 1 or CloudJumpPress or ExtraPress;
    }

    internal void CountCloudBottleJump(Player player)
    {
        if (IsCloudBottleJumpPlayer(player))
            cloudJumpStarts++;
    }

    private void CheckCompanionAccessoryFlight(Player owner, Player peer, Player local)
    {
        bool wings = companionStep >= CompanionJiaoWingStep;
        bool jiao = companionStep == CompanionJiaoWingStep;
        string probe = wings ? "rare wing" : "cloud jump";
        int finalStep = wings ? CompanionMoonboneWingStep : CompanionCloudBottleStackedJumpStep;
        int wingType = jiao ? ModContent.ItemType<ThunderMarshJiaoWing>() : ModContent.ItemType<MoonboneImmortalWingAccessory>();
        int flightLimit = jiao ? 120 : 180;
        int floorY = CompanionWallY;
        int floorX = Main.spawnTileX - 3;
        const int floorWidth = 7;
        Vector2 launch = new(Main.spawnTileX * 16f, floorY * 16f - owner.height / 2f);
        Vector2 observer = launch + new Vector2(128, 0);
        if (companionStep % 2 != 0)
        {
            if (local != null && companionReturnPosition is { } position)
            {
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                if (companionStep > finalStep && local == owner)
                {
                    owner.armor[CloudBottleSlot] = cloudBottleOriginalItem;
                    owner.armor[SecondCloudBottleSlot] = cloudJumpOriginalSecondItem;
                    SendCloudBottleEquipment(owner);
                    NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI,
                        number2: PlayerItemSlotID.Armor0 + SecondCloudBottleSlot);
                }
            }
            Report($"Loopback {probe} cleanup {role} step={companionStep}");
            if (companionStep > finalStep)
            {
                if (local == null)
                {
                    for (int x = floorX; x < floorX + floorWidth; x++) Main.tile[x, floorY].ClearEverything();
                    NetMessage.SendTileSquare(-1, floorX, floorY, floorWidth, 1);
                }
                role = null;
                return;
            }
            companionPositionFrames = cloudJumpFrame = cloudJumpStarts = 0;
            cloudJumpPreviousY = 0;
            cloudJumpRising = cloudJumpSlowed = false;
            companionStep++;
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        if (local == null && !cloudJumpFloorPlaced)
        {
            for (int x = floorX; x < floorX + floorWidth; x++)
            {
                if (!Main.tile[x, floorY].HasTile) continue;
                FailWipe("The cloud jump audit needs an empty launch area");
                return;
            }
            for (int x = floorX; x < floorX + floorWidth; x++) Main.tile[x, floorY].ResetToType(TileID.Stone);
            NetMessage.SendTileSquare(-1, floorX, floorY, floorWidth, 1);
            cloudJumpFloorPlaced = true;
        }
        if (!WorldGen.SolidTile(Main.spawnTileX, floorY)) return;
        if (local == peer) PinCompanionPlayer(peer, observer);
        if (local == owner)
        {
            if (companionPositionFrames == 0)
            {
                cloudBottleOriginalItem ??= owner.armor[CloudBottleSlot];
                cloudJumpOriginalSecondItem ??= owner.armor[SecondCloudBottleSlot];
                owner.armor[CloudBottleSlot] = new Item(wings ? wingType : ModContent.ItemType<TribulationCloudBottle>());
                owner.armor[SecondCloudBottleSlot] = companionStep == CompanionCloudBottleStackedJumpStep
                    ? new Item(ItemID.CloudinaBottle) : new Item();
                SendCloudBottleEquipment(owner);
                NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI,
                    number2: PlayerItemSlotID.Armor0 + SecondCloudBottleSlot);
            }
            if (cloudJumpFrame == 0)
            {
                PinCompanionPlayer(owner, launch);
                bool restoredFlight = wings ? owner.wingTime == flightLimit && owner.wingTimeMax == flightLimit
                    : owner.GetJumpState(ExtraJump.CloudInABottle).Available;
                if (companionPositionFrames >= 120 && restoredFlight
                    && File.Exists(Path.Combine(Main.SavePath, $"cloud-jump-go-{companionStep}.enabled")))
                    cloudJumpFrame = 1;
            }
            else if (wings)
            {
                int elapsed = cloudJumpFrame - 1;
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
                if (elapsed == 0 && owner.wingTime == flightLimit) return;
                if (owner.wingsLogic != owner.armor[CloudBottleSlot].wingSlot || owner.wingTime != flightLimit - elapsed - 1)
                {
                    FailWipe($"Rare wing flight mismatch: step={companionStep}, frames={elapsed + 1}, remaining={owner.wingTime}");
                    return;
                }
                cloudJumpFrame++;
                if (owner.wingTime != 0) return;
                if (launch.Y - owner.Center.Y < (jiao ? 600f : 1100f))
                {
                    FailWipe($"Rare wing ascent too short: step={companionStep}, ascent={launch.Y - owner.Center.Y}");
                    return;
                }
                Report($"Loopback rare wing input {role} step={companionStep} flight={flightLimit}");
                companionStep++;
                return;
            }
            else
            {
                float velocityY = owner.velocity.Y;
                bool valid = cloudJumpStarts == (cloudJumpFrame < CloudJumpPress ? 0 : 1) && float.IsFinite(velocityY);
                if (cloudJumpFrame is 1 or CloudJumpPress) valid &= velocityY < 0f && velocityY < cloudJumpPreviousY;
                if (cloudJumpFrame == ExtraPress) valid &= velocityY > cloudJumpPreviousY;
                if (!valid)
                {
                    FailWipe($"Cloud jump failed at frame {cloudJumpFrame}: starts={cloudJumpStarts}, velocity={velocityY}, control={owner.controlJump}, release={owner.releaseJump}, position={owner.Center}, focus={Main.hasFocus}");
                    return;
                }
                cloudJumpPreviousY = velocityY;
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
                if (cloudJumpFrame++ >= ExtraPress)
                {
                    Report($"Loopback cloud jump input {role} step={companionStep} extra jumps=1");
                    companionStep++;
                    return;
                }
            }
        }
        if (local != null && ++companionPositionFrames == 120)
            Report($"Loopback {probe} ready {role} step={companionStep}");
        if (local == owner) return;

        float remoteY = owner.velocity.Y;
        if (wings)
        {
            int expectedSlot = EquipLoader.GetEquipSlot(Mod, jiao ? nameof(ThunderMarshJiaoWing)
                : nameof(MoonboneImmortalWingAccessory), EquipType.Wings);
            if (launch.Y - owner.Center.Y >= (jiao ? 600f : 1100f) && remoteY < 0f && owner.wings == expectedSlot)
            {
                if (local != null)
                {
                    var wing = jiao ? ModContent.GetInstance<ThunderMarshJiaoWing>().Texture
                        : ModContent.GetInstance<MoonboneImmortalWingAccessory>().Texture;
                    Main.instance.LoadWings(expectedSlot);
                    if (!CheckVanityFrameSheet(TextureAssets.Wings[expectedSlot].Value, wing + "_Wings", 72, 64, 4, animated: true))
                    {
                        FailWipe($"The observer did not load distinct flight frames for {wing}");
                        return;
                    }
                }
                Report($"Loopback rare wing synchronized {role} step={companionStep} slot={expectedSlot}");
                companionStep++;
            }
            return;
        }
        if (owner.Center.Y < launch.Y - 8f && remoteY < -2f) cloudJumpRising = true;
        if (cloudJumpRising && remoteY > cloudJumpPreviousY + 0.1f && remoteY < 0f) cloudJumpSlowed = true;
        if (cloudJumpSlowed && remoteY < cloudJumpPreviousY - 2f && owner.Center.Y < launch.Y - 32f)
        {
            Report($"Loopback cloud jump synchronized {role} step={companionStep}");
            companionStep++;
        }
        cloudJumpPreviousY = remoteY;
    }
}
