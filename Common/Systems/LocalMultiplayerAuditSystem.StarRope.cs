using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed class LoopbackStarRopeInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "star-rope.enabled"));

    public override void SetControls()
    {
        if (Player.whoAmI == Main.myPlayer)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().SetStarRopeControls(Player);
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool starRopeClimbing;
    private bool starRopeReturning, starRopeReturnAttached;
    private int starRopeExitDirection;

    internal void SetStarRopeControls(Player player)
    {
        if (role == null || !starRopeClimbing || Main.worldName != "SummonProbe") return;
        if (starRopeReturning)
        {
            player.controlUp = player.controlJump = player.controlLeft = player.controlRight = false;
            player.controlDown = true;
            return;
        }
        player.controlUp = starRopeExitDirection == 0;
        if (starRopeExitDirection == 0) return;
        player.controlJump = player.pulley || wormTicks <= 1 || player.velocity.Y < 0;
        player.controlLeft = starRopeExitDirection < 0;
        player.controlRight = starRopeExitDirection > 0;
    }

    private void CheckStarRope(bool server)
    {
        string root = Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName;
        string marker = Path.Combine(root, "star-rope.txt");
        if (server)
        {
            foreach (var (area, path) in ModContent.GetInstance<StarAbyssBridgeSystem>().Connectors)
            {
                bool left = path.Right == area.Left;
                int exit = left ? path.Left - 1 : path.Right;
                int floor = path.Bottom - 1;
                int drop = WorldGenerationAccess.GetDryExitDrop(exit, floor, left ? -1 : 1,
                    StarAbyssBridgeSystem.MaximumExitDrop, allowRope: true);
                if (drop <= 0 || !StarAbyssBridgeSystem.HasExitRope(exit, floor, drop)) continue;
                File.WriteAllText(marker + ".tmp", $"{exit},{floor},{drop},{(left ? 1 : -1)}");
                File.Move(marker + ".tmp", marker, true);
                Report($"Loopback Star rope server drop={drop}");
                role = null;
                return;
            }
            FailWipe("no intact native Star Abyss rope");
            return;
        }

        if (!File.Exists(marker)) return;
        string[] values = File.ReadAllText(marker).Split(',');
        if (values.Length != 4 || !int.TryParse(values[0], out int x)
            || !int.TryParse(values[1], out int floorY) || !int.TryParse(values[2], out int height)
            || !int.TryParse(values[3], out int inward))
        { FailWipe("invalid Star Abyss rope coordinates"); return; }
        var player = Main.LocalPlayer;
        if (!player.active) return;
        if (player.dead) { FailWipe("player died during Star Abyss rope approach"); return; }
        player.immune = true;
        player.immuneTime = 2;
        int baseY = (floorY + height) * 16;
        if (!starRopeClimbing)
        {
            // At short drops the player's head is already level with the connector floor.
            // Keep the hitbox off the inward lip while the player reaches for the rope.
            float ropeCenter = x * 16 + 8 - (height <= 2 ? inward * 3 : 0);
            player.Center = new Vector2(ropeCenter, baseY - player.height / 2f);
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16);
            if (Main.tile[x, floorY + height - 2].TileType != TileID.Rope
                || !Main.tile[x, floorY + height - 2].HasTile)
            {
                if (++wormTicks % 30 == 0) NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                if (wormTicks > 600) FailWipe("Star Abyss rope tiles did not load");
                return;
            }
            starRopeClimbing = true;
            wormTicks = 0;
            if (height <= 2)
            {
                starRopeExitDirection = inward;
                Report($"Loopback Star rope {role} jumped from short drop");
            }
        }
        player.fallStart = (int)(player.position.Y / 16);
        if (starRopeReturning)
        {
            ReturnToStarRopeFloor(player, x, baseY, inward);
            return;
        }
        int rise = (int)(baseY - player.Bottom.Y);
        int requiredRise = Math.Max(0, height * 16 - player.height);
        if (starRopeExitDirection == 0 && player.pulley && rise >= requiredRise)
        {
            Report($"Loopback Star rope {role} climbed rise={rise} ticks={wormTicks}");
            starRopeExitDirection = inward;
            wormTicks = 0;
        }
        int inside = (inward > 0 ? x + 1 : x) * 16;
        if (starRopeExitDirection != 0 && !player.pulley
            && (player.Center.X - inside) * inward >= 16 && Math.Abs(player.Bottom.Y - floorY * 16) <= 6
            && Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y == 0f)
        {
            Report($"Loopback Star rope {role} landed ticks={wormTicks}");
            starRopeReturning = true;
            wormTicks = 0;
            return;
        }
        if (++wormTicks > 240)
            FailWipe($"Star Abyss climb or landing stopped rise={rise} attached={player.pulley} center={player.Center}");
    }

    private void ReturnToStarRopeFloor(Player player, int x, int baseY, int inward)
    {
        starRopeReturnAttached |= player.pulley;
        float target = x * 16 + 8 - inward * 3;
        if (!player.pulley)
            player.velocity.X = Math.Clamp((target - player.Center.X) * 0.3f, -2f, 2f);
        if (Math.Abs(player.Center.X - target) <= 8 && Math.Abs(player.Bottom.Y - baseY) <= 3
            && Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y == 0f)
        {
            Report($"Loopback Star rope {role} returned ticks={wormTicks} attached={starRopeReturnAttached}");
            starRopeClimbing = false;
            role = null;
            return;
        }
        if (++wormTicks > 240)
            FailWipe($"Star Abyss return stopped attached={player.pulley} seen={starRopeReturnAttached} center={player.Center}");
    }
}
