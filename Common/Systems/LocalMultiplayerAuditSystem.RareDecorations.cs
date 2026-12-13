using Terraria;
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
    private static readonly string[] DecorationNames =
        [nameof(SpiritVeinWyrmTrophy), nameof(AbyssalStarWombLamp), nameof(MedicineKingCauldronDecoration), nameof(SilentTabletDecoration)];

    private void CheckRareDecorations(bool server, Player owner, Player peer)
    {
        if (!owner.active || !peer.active) return;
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
            int tileType = Mod.Find<ModTile>(name + "Tile").Type;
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
        }
        if (++companionPositionFrames < 12 || !ready) return;
        Report($"Loopback rare decorations verified {role} step={companionStep}");
        companionPositionFrames = 0;
        if (companionStep == DecorationBreakStep) role = null;
        else companionStep++;
    }
}
