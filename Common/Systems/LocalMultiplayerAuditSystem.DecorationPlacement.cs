using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int DecorationPlacementStart = 172;
    private const int DecorationPlacementEnd = DecorationPlacementStart + 4;
    private const int DecorationPlacementSlot = 0;
    private Item decorationPlacementOriginal;
    private int decorationPlacementSelection;

    private static Point GetDecorationPlacementTarget(int index) =>
        new(Main.spawnTileX + 8 + 4 * index, Main.spawnTileY - 33);

    internal void SetRareDecorationPlacementInput(Player player)
    {
        if (phase != Phase.Companions || player != Main.LocalPlayer || player.whoAmI != 0
            || decorationPlacementOriginal == null || companionPositionFrames < 3
            || companionStep is < DecorationPlacementStart or >= DecorationPlacementEnd) return;

        Point target = GetDecorationPlacementTarget(companionStep - DecorationPlacementStart);
        player.selectedItem = DecorationPlacementSlot;
        Player.tileTargetX = target.X;
        Player.tileTargetY = target.Y;
        Main.mouseX = (int)(target.X * 16 + 8 - Main.screenPosition.X);
        Main.mouseY = (int)(target.Y * 16 + 8 - Main.screenPosition.Y);
        player.controlUseItem = companionPositionFrames == 5;
        if (player.controlUseItem) player.releaseUseItem = true;
    }

    private void CheckRareDecorationPlacement(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        if (companionStep == DecorationPlacementEnd)
        {
            if (local == owner)
            {
                owner.inventory[DecorationPlacementSlot] = decorationPlacementOriginal;
                owner.selectedItem = decorationPlacementSelection;
                PinCompanionPlayer(owner, companionReturnPosition.Value);
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
            }
            Report($"Loopback decoration placement {role} restored");
            role = null;
            return;
        }

        int index = companionStep - DecorationPlacementStart;
        Point target = GetDecorationPlacementTarget(index);
        string name = DecorationNames[index];
        int type = Mod.Find<ModTile>(name + "Tile").Type;
        int item = Mod.Find<ModItem>(name).Type;
        if (server && companionPositionFrames == 0)
        {
            for (int x = 0; x < 2; x++)
            for (int y = -2; y <= 1; y++)
            {
                Tile cell = Main.tile[target.X + x, target.Y + y];
                if (cell.HasTile || cell.LiquidAmount != 0)
                {
                    FailWipe($"The placement fixture is occupied for {name}");
                    return;
                }
            }
            for (int x = 0; x < 2; x++)
                WorldGen.PlaceTile(target.X + x, target.Y + 1, TileID.Stone, mute: true, forced: true);
            NetMessage.SendTileSquare(-1, target.X, target.Y + 1, 2, 1);
        }
        if (!Main.tile[target.X, target.Y + 1].HasTile || !Main.tile[target.X + 1, target.Y + 1].HasTile) return;
        int frame = ++companionPositionFrames;
        if (local == owner)
        {
            companionReturnPosition ??= owner.Center;
            PinCompanionPlayer(owner, new Vector2(target.X * 16 - 30, target.Y * 16 - 8));
            if (frame % 5 == 0) NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
            if (frame == 1)
            {
                if (index == 0)
                {
                    decorationPlacementOriginal = owner.inventory[DecorationPlacementSlot];
                    decorationPlacementSelection = owner.selectedItem;
                }
                owner.inventory[DecorationPlacementSlot] = new Item(item, 2);
            }
        }
        bool complete = true;
        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 3; y++)
        {
            Tile cell = Main.tile[target.X + x, target.Y - 2 + y];
            complete &= cell.HasTile && cell.TileType == type && cell.TileFrameX == x * 16 && cell.TileFrameY == y * 16;
        }
        Item held = owner.inventory[DecorationPlacementSlot];
        if (frame >= 30 && complete && held.type == item && held.stack == 1)
        {
            Report($"Loopback decoration placement {role} {name} stack=1");
            companionPositionFrames = 0;
            companionStep++;
        }
        else if (frame == (local == owner ? 300 : 3000))
            FailWipe($"Placement failed for {name} on {role}: complete={complete}, item={held.type}, stack={held.stack}, "
                + $"position={owner.Center}, target={Player.tileTargetX}/{Player.tileTargetY}, animation={owner.itemAnimation}");
    }
}
