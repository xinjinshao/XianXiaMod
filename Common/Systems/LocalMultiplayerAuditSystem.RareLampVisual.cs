using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private const int RareLampVisualStart = 180;
    private const int RareLampVisualOff = 181;
    private const int RareLampVisualOn = 182;
    private static Point RareLampVisualOrigin => new(Main.spawnTileX, Main.spawnTileY - 55);
    private int rareLampDrawStep;
    private Color rareLampFirstLight;
    private Color rareLampDark;

    private void CheckRareLampVisual(bool server, Player owner, Player peer, Player local)
    {
        if (!owner.active || !peer.active) return;
        Point origin = RareLampVisualOrigin;
        var lamp = ModContent.GetInstance<AbyssalStarWombLampTile>();
        int frame = ++companionPositionFrames;
        if (server && frame == 1)
        {
            if (companionStep == RareLampVisualStart)
            {
                for (int x = -10; x <= 10; x++)
                for (int y = -8; y <= 4; y++)
                {
                    Tile tile = Main.tile[origin.X + x, origin.Y + y];
                    if (tile.HasTile || tile.LiquidAmount != 0)
                    {
                        FailWipe("Occupied rare lamp visual fixture");
                        return;
                    }
                    tile.WallType = WallID.Stone;
                    if (x is -10 or 10 || y <= -7 || y >= 3)
                        WorldGen.PlaceTile(origin.X + x, origin.Y + y, TileID.Stone, mute: true, forced: true);
                }
                if (!WorldGen.PlaceObject(origin.X, origin.Y + 2, lamp.Type, mute: true))
                {
                    FailWipe("Could not place the visual fixture lamp");
                    return;
                }
                Tile wire = Main.tile[origin.X - 1, origin.Y + 1];
                Tile wiredLamp = Main.tile[origin.X, origin.Y + 1];
                wire.RedWire = wiredLamp.RedWire = true;
                NetMessage.SendTileSquare(-1, origin.X - 10, origin.Y - 8, 21, 13);
            }
            else Wiring.TripWire(origin.X - 1, origin.Y + 1, 1, 1);
        }
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, origin.ToVector2() * 16 + new Vector2(local == owner ? -100 : 120, 0));
            if (frame % 5 == 0) NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        Tile current = Main.tile[origin.X, origin.Y];
        if (frame < 90 || !current.HasTile || current.TileType != lamp.Type
            || current.TileFrameX != (companionStep == RareLampVisualOff ? 32 : 0)) return;
        if (!server && rareLampDrawStep != companionStep) return;
        Report($"Loopback rare lamp visual {role} step={companionStep}");
        companionPositionFrames = 0;
        if (companionStep == RareLampVisualOn)
        {
            if (local != null)
            {
                PinCompanionPlayer(local, companionReturnPosition.Value);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            role = null;
        }
        else companionStep++;
    }

    private void CaptureRareLampFrame(GraphicsDevice device)
    {
        if (companionPositionFrames < 90 || rareLampDrawStep == companionStep) return;
        Point origin = RareLampVisualOrigin;
        Tile lamp = Main.tile[origin.X, origin.Y];
        if (!lamp.HasTile || lamp.TileType != ModContent.TileType<AbyssalStarWombLampTile>()
            || lamp.TileFrameX != (companionStep == RareLampVisualOff ? 32 : 0)) return;

        int width = device.PresentationParameters.BackBufferWidth;
        int height = device.PresentationParameters.BackBufferHeight;
        // Sample the stone wall just outside the sprite so the measurement tracks emitted light.
        var point = Vector2.Transform(origin.ToVector2() * 16 + new Vector2(-4, 16) - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix).ToPoint();
        if (point.X < 2 || point.X >= width - 2 || point.Y < 2 || point.Y >= height - 2)
        {
            FailWipe($"Rare lamp sample is outside the viewport on {role}");
            return;
        }
        var pixels = new Color[width * height];
        device.GetBackBufferData(pixels);
        int r = 0, g = 0, b = 0;
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        {
            Color pixel = pixels[(point.Y + dy) * width + point.X + dx];
            r += pixel.R;
            g += pixel.G;
            b += pixel.B;
        }
        Color sample = new(r / 25, g / 25, b / 25);
        using var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        using var output = File.Create(Path.Combine(Main.SavePath, $"rare-lamp-{companionStep}.png"));
        texture.SaveAsPng(output, width, height);
        if (companionStep == RareLampVisualStart) rareLampFirstLight = sample;
        if (companionStep == RareLampVisualOff) rareLampDark = sample;
        Report($"Loopback rare lamp pixels {role} step={companionStep} rgb={sample.R},{sample.G},{sample.B}");
        if (companionStep == RareLampVisualOn
            && (rareLampFirstLight.B - rareLampDark.B < 3 || sample.B - rareLampDark.B < 3
                || rareLampFirstLight.B - rareLampFirstLight.G <= rareLampDark.B - rareLampDark.G
                || sample.B - sample.G <= rareLampDark.B - rareLampDark.G))
        {
            FailWipe($"Rare lamp did not relight the wall pixels on {role}");
            return;
        }
        rareLampDrawStep = companionStep;
    }
}
