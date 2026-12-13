using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionCloudBottleJumpStep = 132;
    private const int CompanionCloudBottleStackedJumpStep = 134;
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
        && player.whoAmI == 0 && companionStep is CompanionCloudBottleJumpStep or CompanionCloudBottleStackedJumpStep;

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
            player.controlJump = cloudJumpFrame is 1 or CloudJumpPress or ExtraPress;
    }

    internal void CountCloudBottleJump(Player player)
    {
        if (IsCloudBottleJumpPlayer(player))
            cloudJumpStarts++;
    }

    private void CheckCompanionCloudBottleJump(Player owner, Player peer, Player local)
    {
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
                if (companionStep > CompanionCloudBottleStackedJumpStep && local == owner)
                {
                    owner.armor[CloudBottleSlot] = cloudBottleOriginalItem;
                    owner.armor[SecondCloudBottleSlot] = cloudJumpOriginalSecondItem;
                    SendCloudBottleEquipment(owner);
                    NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI,
                        number2: PlayerItemSlotID.Armor0 + SecondCloudBottleSlot);
                }
            }
            Report($"Loopback cloud jump cleanup {role} step={companionStep}");
            if (companionStep > CompanionCloudBottleStackedJumpStep)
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
                owner.armor[CloudBottleSlot] = new Item(ModContent.ItemType<TribulationCloudBottle>());
                owner.armor[SecondCloudBottleSlot] = companionStep == CompanionCloudBottleStackedJumpStep
                    ? new Item(ItemID.CloudinaBottle) : new Item();
                SendCloudBottleEquipment(owner);
                NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI,
                    number2: PlayerItemSlotID.Armor0 + SecondCloudBottleSlot);
            }
            if (cloudJumpFrame == 0)
            {
                PinCompanionPlayer(owner, launch);
                if (companionPositionFrames >= 120
                    && owner.GetJumpState(ExtraJump.CloudInABottle).Available
                    && File.Exists(Path.Combine(Main.SavePath, $"cloud-jump-go-{companionStep}.enabled")))
                    cloudJumpFrame = 1;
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
            Report($"Loopback cloud jump ready {role} step={companionStep}");
        if (local == owner) return;

        float remoteY = owner.velocity.Y;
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
