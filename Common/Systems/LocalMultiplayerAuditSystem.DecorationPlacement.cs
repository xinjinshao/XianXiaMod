using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int DecorationPlacementStart = 172;
    private const int DecorationPlacementEnd = DecorationPlacementStart + 4;
    private const int MonumentPlacementStart = 190;
    private const int MonumentBreakStep = MonumentPlacementStart + 12;
    private const int MonumentPlacementEnd = MonumentBreakStep + 1;
    private const int MonumentFullInventory = MonumentPlacementEnd + 1;
    private const int DecorationPlacementSlot = 0;
    private static readonly string[] MonumentPlacementNames =
    [
        "SpiritVeinWyrmMonument", "GardenWardenMonument", "BlackFurnaceIronGolemMonument",
        "TribulationCloudAvatarMonument", "ThunderMarshJiaoMonument", "AbyssalStarWombMonument",
        "FormlessSwordSoulMonument", "GreenwoodMedicineKingEchoMonument", "HeavenTabletGuardianMonument",
        "BrokenHeavenInspectorMonument", "MoonboneImmortalMonument", "OldHeavenDaoCoreMonument"
    ];
    private readonly HashSet<Texture2D> placedMonumentTextures = new();
    private Item decorationPlacementOriginal;
    private int decorationPlacementSelection;
    private bool IsMonumentPlacement => companionStep >= MonumentPlacementStart;
    private int PlacementIndex => companionStep - (IsMonumentPlacement ? MonumentPlacementStart : DecorationPlacementStart);

    private static Point GetDecorationPlacementTarget(int index) =>
        new(Main.spawnTileX + 8 + 4 * index, Main.spawnTileY - 33);

    internal void SetRareDecorationPlacementInput(Player player)
    {
        if (phase != Phase.Companions || player != Main.LocalPlayer || player.whoAmI != 0
            || decorationPlacementOriginal == null || companionPositionFrames < 3
            || companionStep is not (>= DecorationPlacementStart and < DecorationPlacementEnd
                or >= MonumentPlacementStart and < MonumentBreakStep)) return;

        Point target = GetDecorationPlacementTarget(PlacementIndex);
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
        if (companionStep >= MonumentFullInventory)
        {
            CheckDecorationPickup(server, owner, peer, MonumentPlacementNames, MonumentFullInventory, "monument pickup");
            return;
        }
        if (companionStep is DecorationPlacementEnd or MonumentPlacementEnd)
        {
            if (local == owner)
            {
                owner.inventory[DecorationPlacementSlot] = decorationPlacementOriginal;
                owner.selectedItem = decorationPlacementSelection;
                PinCompanionPlayer(owner, companionReturnPosition.Value);
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
            }
            Report($"Loopback decoration placement {role} restored");
            if (IsMonumentPlacement) companionStep++;
            else role = null;
            return;
        }

        if (companionStep == MonumentBreakStep)
        {
            CheckPlacedMonumentDrops(server, owner, local);
            return;
        }
        int index = PlacementIndex;
        Point target = GetDecorationPlacementTarget(index);
        string name = (IsMonumentPlacement ? MonumentPlacementNames : DecorationNames)[index];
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
            if (!server && IsMonumentPlacement && !ClientSaveAuditSystem.CheckMonumentTexture(name, type, placedMonumentTextures))
            {
                FailWipe($"Unexpected client texture for {name} on {role}");
                return;
            }
            Report($"Loopback decoration placement {role} {name} stack=1");
            companionPositionFrames = 0;
            companionStep++;
        }
        else if (frame == (local == owner ? 300 : 3000))
            FailWipe($"Placement failed for {name} on {role}: complete={complete}, item={held.type}, stack={held.stack}, "
                + $"position={owner.Center}, target={Player.tileTargetX}/{Player.tileTargetY}, animation={owner.itemAnimation}");
    }

    private void CheckPlacedMonumentDrops(bool server, Player owner, Player local)
    {
        // Move the placer away before dismantling so automatic pickup cannot consume the world evidence.
        Vector2 staging = GetDecorationPlacementTarget(0).ToVector2() * 16 + new Vector2(-160, 96);
        if (local == owner)
        {
            PinCompanionPlayer(owner, staging);
            if (companionPositionFrames % 5 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
        }
        if (server && companionPositionFrames == 0 && Vector2.DistanceSquared(owner.Center, staging) > 64 * 64) return;

        bool ready = true;
        for (int i = 0; i < MonumentPlacementNames.Length; i++)
        {
            Point target = GetDecorationPlacementTarget(i);
            if (server && companionPositionFrames == 0)
            {
                WorldGen.KillTile(target.X + 1, target.Y - 1);
                WorldGen.KillTile(target.X + 1, target.Y - 1);
                NetMessage.SendTileSquare(-1, target.X, target.Y - 2, 2, 3);
            }
            for (int x = 0; x < 2; x++)
            for (int y = -2; y <= 0; y++)
                ready &= !Main.tile[target.X + x, target.Y + y].HasTile;

            int item = Mod.Find<ModItem>(MonumentPlacementNames[i]).Type;
            int units = 0;
            foreach (Item drop in Main.ActiveItems)
                if (drop.type == item) units += drop.stack;
            if (units > 1)
            {
                FailWipe($"Duplicate monument drop on {role}: {MonumentPlacementNames[i]}");
                return;
            }
            ready &= units == 1;
        }
        if (++companionPositionFrames < 15 || !ready) return;
        Report($"Loopback monument removal {role} count={MonumentPlacementNames.Length}");
        companionPositionFrames = 0;
        companionStep++;
    }
}
