using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int CompanionDecorationStep = 160;
    private const int DecorationLightsOff = 161;
    private const int DecorationLightsOn = 162;
    private const int DecorationBreakStep = 163;
    private const int DecorationFullInventory = 164;
    private const int DecorationPickup = 165;
    private const int DecorationPickupCleanup = DecorationPickup + 1;
    private const int DecorationPickupTicks = 30;
    private static readonly string[] DecorationNames =
        [nameof(SpiritVeinWyrmTrophy), nameof(AbyssalStarWombLamp), nameof(MedicineKingCauldronDecoration), nameof(SilentTabletDecoration)];
    private int[] decorationPickupTypes;
    private bool[] decorationFullContact;
    private Item[] decorationOriginalInventory;

    private void CheckRareDecorations(bool server, Player owner, Player peer)
    {
        if (!owner.active || !peer.active) return;
        if (companionStep >= DecorationFullInventory)
        {
            CheckDecorationPickup(server, owner, peer, DecorationNames, DecorationFullInventory, "rare decorations");
            return;
        }
        int top = Main.spawnTileY - 35;
        int start = Main.spawnTileX + 8;
        var lamp = ModContent.GetInstance<AbyssalStarWombLampTile>();
        bool placed = companionStep < DecorationBreakStep;
        bool off = companionStep == DecorationLightsOff;
        bool ready = true;
        for (int i = 0; i < DecorationNames.Length; i++)
        {
            string name = DecorationNames[i];
            int item = Mod.Find<ModItem>(name).Type;
            ModTile decoration = Mod.Find<ModTile>(name + "Tile");
            int tileType = decoration.Type;
            int left = start + 4 * i;
            if (server && companionPositionFrames == 0)
            {
                if (companionStep == CompanionDecorationStep)
                {
                    for (int x = 0; x < 2; x++)
                    for (int y = 0; y <= 3; y++)
                    {
                        Tile tile = Main.tile[left + x, top + y];
                        if (tile.HasTile || tile.LiquidAmount != 0)
                        {
                            FailWipe($"Occupied rare decoration fixture: {name} {x}/{y}");
                            return;
                        }
                    }
                    WorldGen.PlaceTile(left, top + 3, TileID.Stone, mute: true, forced: true);
                    WorldGen.PlaceTile(left + 1, top + 3, TileID.Stone, mute: true, forced: true);
                    if (!WorldGen.PlaceObject(left, top + 2, tileType, mute: true))
                    {
                        FailWipe($"Could not place rare decoration: {name}");
                        return;
                    }
                    if (tileType == lamp.Type)
                    {
                        Tile wired = Main.tile[left + 1, top + 1];
                        Tile input = Main.tile[left + 2, top + 1];
                        wired.RedWire = true;
                        input.RedWire = true;
                    }
                    NetMessage.SendTileSquare(-1, left, top, 3, 4);
                }
                else if (!placed)
                {
                    WorldGen.KillTile(left + 1, top + 1);
                    WorldGen.KillTile(left + 1, top + 1);
                    NetMessage.SendTileSquare(-1, left, top, 2, 4);
                }
                else if (tileType == lamp.Type)
                    Wiring.TripWire(left + 2, top + 1, 1, 1);
            }

            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 3; y++)
            {
                Tile tile = Main.tile[left + x, top + y];
                int frameX = x * 16 + (off && tileType == lamp.Type ? 32 : 0);
                ready &= placed
                    ? tile.HasTile && tile.TileType == tileType && tile.TileFrameX == frameX && tile.TileFrameY == y * 16
                    : !tile.HasTile;
            }
            if (tileType == lamp.Type && placed && ready)
            {
                float red = -1f, green = -1f, blue = -1f;
                lamp.ModifyLight(left + 1, top + 1, ref red, ref green, ref blue);
                ready = off ? red == 0f && green == 0f && blue == 0f : blue > red && red > green && green > 0f;
            }

            int units = 0;
            foreach (Item drop in Main.ActiveItems)
                if (drop.type == item) units += drop.stack;
            if (units > (placed ? 0 : 1))
            {
                FailWipe($"Duplicate or premature rare decoration drop on {role}: {name} count={units}");
                return;
            }
            ready &= units == (placed ? 0 : 1);
            if (!server && companionStep == CompanionDecorationStep && companionPositionFrames == 0
                && !CheckRareDecorationTexture(decoration, tileType == lamp.Type))
            {
                FailWipe($"Invalid rare decoration texture on {role}: {name}");
                return;
            }
        }
        if (++companionPositionFrames < 12 || !ready) return;
        Report($"Loopback rare decorations verified {role} step={companionStep}");
        companionPositionFrames = 0;
        companionStep++;
    }

    private void CheckDecorationPickup(bool server, Player owner, Player peer, string[] names, int fullStep, string report)
    {
        decorationPickupTypes ??= names.Select(name => Mod.Find<ModItem>(name).Type).ToArray();
        bool full = companionStep == fullStep;
        bool collecting = !server && Main.LocalPlayer == owner;
        if (companionStep == fullStep + 2)
        {
            if (collecting)
            {
                decorationOriginalInventory.CopyTo(owner.inventory, 0);
                PinCompanionPlayer(owner, companionReturnPosition.Value);
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
            }
            Report($"Loopback {report} verified {role} step={companionStep}");
            role = null;
            return;
        }
        if (collecting && companionPositionFrames == 0)
        {
            if (full)
            {
                companionReturnPosition ??= owner.Center;
                decorationOriginalInventory = owner.inventory.Take(50).ToArray();
                decorationFullContact = new bool[decorationPickupTypes.Length];
                for (int i = 0; i < decorationOriginalInventory.Length; i++)
                    owner.inventory[i] = new Item(ItemID.DirtBlock, 9999);
            }
            else
                for (int i = 0; i < decorationPickupTypes.Length; i++)
                    owner.inventory[10 + i] = new Item();
        }

        int frame = companionPositionFrames++;
        if (collecting)
        {
            int target = Math.Min(frame / DecorationPickupTicks, decorationPickupTypes.Length - 1);
            foreach (Item drop in Main.ActiveItems)
            {
                if (drop.type != decorationPickupTypes[target]) continue;
                if (full && owner.Hitbox.Intersects(drop.Hitbox) && drop.noGrabDelay == 0)
                    decorationFullContact[target] = true;
                PinCompanionPlayer(owner, drop.Center);
                if (frame % 5 == 0) NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
                break;
            }
        }

        bool ready = frame >= DecorationPickupTicks * decorationPickupTypes.Length;
        if (full && collecting && ready && Array.Exists(decorationFullContact, contact => !contact))
        {
            FailWipe($"The full-inventory player did not reach every available drop during {report}");
            return;
        }
        foreach (int type in decorationPickupTypes)
        {
            int world = 0;
            foreach (Item drop in Main.ActiveItems)
                if (drop.type == type) world += drop.stack;
            int held = owner.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
            int spectator = peer.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
            if (world > 1 || held > 1 || spectator > 0 || full && (world != 1 || held != 0))
            {
                FailWipe($"Invalid {report} on {role}: type={type}, world={world}, held={held}, peer={spectator}");
                return;
            }
            ready &= world == (full ? 1 : 0) && held == (full ? 0 : 1);
        }
        if (!ready) return;
        Report($"Loopback {report} verified {role} step={companionStep}");
        companionPositionFrames = 0;
        companionStep++;
    }

    private static bool CheckRareDecorationTexture(ModTile decoration, bool lamp)
    {
        Main.instance.LoadTiles(decoration.Type);
        Texture2D texture = TextureAssets.Tile[decoration.Type].Value;
        int width = lamp ? 64 : 32;
        if (decoration.Texture != "XianXia/Content/Tiles/BossDecorations/" + decoration.Name
            || !ReferenceEquals(texture, ModContent.Request<Texture2D>(decoration.Texture).Value)
            || texture.Width != width || texture.Height != 48) return false;

        var cell = new Color[16 * 16];
        for (int y = 0; y < texture.Height; y += 16)
        for (int x = 0; x < texture.Width; x += 16)
        {
            texture.GetData(0, new Rectangle(x, y, 16, 16), cell, 0, cell.Length);
            if (!Array.Exists(cell, pixel => pixel.A > 0)) return false;
        }

        if (!lamp) return true;
        var dark = new Color[32 * 48];
        var lit = new Color[dark.Length];
        texture.GetData(0, new Rectangle(0, 0, 32, 48), lit, 0, lit.Length);
        texture.GetData(0, new Rectangle(32, 0, 32, 48), dark, 0, dark.Length);
        return !lit.AsSpan().SequenceEqual(dark);
    }
}
