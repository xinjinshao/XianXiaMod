using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private void CheckMoonboneWalk(bool server)
    {
        string marker = Path.Combine(Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName, "moonbone-target.txt");
        if (server)
        {
            var entry = ModContent.GetInstance<MoonboneTerraceSystem>().Connectors.FirstOrDefault();
            if (entry.Value.Width == 0) { FailWipe("moonbone connector registry missing on server"); return; }
            var (area, path) = (entry.Key, entry.Value);
            bool left = path.Right == area.Left;
            int sign = left ? 1 : -1;
            int entryX = (left ? path.Left : path.Right) * 16 - sign * 10;
            int landingX = (left ? area.Left + 3 : area.Right - 3) * 16;
            File.WriteAllText(marker, $"{entryX},{landingX},{(path.Bottom - 1) * 16}");
            Report($"Loopback moonbone route distance={System.Math.Abs(landingX - entryX)}");
            role = null;
            return;
        }

        var player = Main.LocalPlayer;
        if (!player.active || player.dead || !File.Exists(marker)) return;
        var fields = File.ReadAllText(marker).Split(',');
        if (fields.Length != 3 || !int.TryParse(fields[0], out int start)
            || !int.TryParse(fields[1], out int target) || !int.TryParse(fields[2], out int floor)) return;
        if (!bossReady)
        {
            player.position = new Vector2(start - player.width / 2f, floor - player.height);
            player.velocity = Vector2.Zero;
            if (Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y != 0f)
                bossReady = true;
            else if (++wormTicks > 240) FailWipe("moonbone entrance tiles did not finish loading");
            if (!bossReady) return;
            wormTicks = 0;
        }
        ++wormTicks;
        player.immune = true;
        player.immuneTime = 2;
        player.fallStart = (int)(player.position.Y / 16);
        if (System.Math.Abs(player.Bottom.Y - floor) > 6 || wormTicks > 240)
        { FailWipe($"moonbone walk left the floor or stopped: {player.Center} returning={matched}"); return; }

        int inward = target > start ? 1 : -1;
        int origin = matched ? target : start;
        int direction = matched ? -inward : inward;
        int distance = (int)((player.Center.X - origin) * direction);
        if (distance >= System.Math.Abs(target - start))
        {
            Report($"Loopback moonbone walk {role} leg={(matched ? "out" : "in")} distance={distance} ticks={wormTicks}");
            if (matched)
            {
                player.velocity.X = 0;
                role = null;
                return;
            }
            matched = true;
            wormTicks = 0;
            direction = -inward;
        }
        // The regular Terraria update moves the player and resolves collisions.
        player.velocity.X = direction * 2.5f;
    }
}
