using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool thunderDescending;

    private void CheckThunderLanding(bool server)
    {
        string directory = Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName;
        string marker = Path.Combine(directory, "thunder-landing.txt");
        const int descent = 112;
        if (server)
        {
            foreach (var shrine in ModContent.GetInstance<ThunderCloudShrineSystem>().Shrines)
            {
                int x = shrine.Left + 30;
                int floor = shrine.Bottom - ThunderCloudShrineSystem.FloorDepth;
                if (!ThunderCloudShrineSystem.StoneIntact(shrine)) continue;
                File.WriteAllText(marker + ".tmp", $"{x},{floor}");
                File.Move(marker + ".tmp", marker, true);
                Report($"Loopback Thunder shrine server descent={descent}");
                role = null;
                return;
            }
            FailWipe("no natural thunder shrine with its stone intact");
            return;
        }

        if (!File.Exists(marker)) return;
        string[] values = File.ReadAllText(marker).Split(',');
        if (values.Length != 2 || !int.TryParse(values[0], out int tileX) || !int.TryParse(values[1], out int tileY))
        { FailWipe("invalid thunder shrine landing coordinates"); return; }
        var player = Main.LocalPlayer;
        if (!player.active) return;
        if (player.dead) { FailWipe("player died during thunder shrine landing"); return; }
        player.immune = true;
        player.immuneTime = 2;
        float xCenter = tileX * 16 + 8;
        int floorY = tileY * 16;
        int cloud = ModContent.TileType<ThunderCloudTile>();
        if (!thunderDescending)
        {
            player.position = new Vector2(xCenter - player.width / 2f, floorY - descent - player.height);
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16);
            Tile support = Main.tile[tileX, tileY];
            if (!support.HasTile || support.TileType != cloud)
            {
                if (++wormTicks % 30 == 0) NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                if (wormTicks > 600) FailWipe("thunder shrine tiles did not load");
                return;
            }
            thunderDescending = true;
            wormTicks = 0;
        }
        if (Math.Abs(player.Center.X - xCenter) > 4 || player.Bottom.Y > floorY + 3 || ++wormTicks > 180)
        { FailWipe($"thunder shrine landing missed at {player.Center}"); return; }
        if (Math.Abs(player.Bottom.Y - floorY) <= 3 && player.velocity.Y == 0
            && Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y == 0f)
        {
            int distance = (int)(player.Bottom.Y - (floorY - descent));
            Report($"Loopback Thunder shrine {role} landed distance={distance} ticks={wormTicks}");
            role = null;
        }
    }
}
