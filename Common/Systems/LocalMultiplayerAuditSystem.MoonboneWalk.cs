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
        int direction = target > start ? 1 : -1;
        {
            if (++wormTicks == 1)
            {
                player.position = new Vector2(start - player.width / 2f, floor - player.height);
                player.velocity = Vector2.Zero;
            }
            player.immune = true;
            player.immuneTime = 2;
            player.fallStart = (int)(player.position.Y / 16);
            if (System.Math.Abs(player.Bottom.Y - floor) > 2 || wormTicks > 240)
            { FailWipe($"moonbone walking stopped before the landing: {player.Center}"); return; }
            int distance = (int)((player.Center.X - start) * direction);
            if (distance >= (target - start) * direction)
            {
                player.velocity.X = 0;
                Report($"Loopback moonbone walk {role} distance={distance} ticks={wormTicks}");
                role = null;
                return;
            }
            // The regular Terraria update moves the player and resolves collisions.
            player.velocity.X = direction * 2.5f;
            return;
        }
    }
}
