using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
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
    private bool starRopeVisitingChest, starRopeChestVisited;
    private int starRopeChestIndex;
    private static readonly (int Type, int Stack)[] StarBridgeSupplies =
        [(ItemID.Rope, 40), (ItemID.Glowstick, 20), (ItemID.RecallPotion, 1)];
    private int starRopeExitDirection;

    internal void SetStarRopeControls(Player player)
    {
        if (role == null || !starRopeClimbing || Main.worldName != "SummonProbe") return;
        if (starRopeVisitingChest)
        {
            player.controlUp = player.controlDown = player.controlJump = player.controlLeft = player.controlRight = false;
            return;
        }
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
        bool visitChest = File.Exists(Path.Combine(Main.SavePath, "star-rope-chest.enabled"));
        bool reload = visitChest && File.Exists(Path.Combine(root, "server", "star-rope-reload.enabled"));
        if (server)
        {
            if (bossReady)
            {
                var owners = Main.player.Where(player => player.active && player.chest == starRopeChestIndex).ToArray();
                if (owners.Length > 1)
                { FailWipe("Star Abyss chest has multiple owners"); return; }
                if (!File.Exists(Path.Combine(root, "star-chest-release.enabled")))
                {
                    if (owners.Length != 1) wormTicks = 0;
                    else if (!matched && File.Exists(Path.Combine(root, "star-chest-observe.enabled")) && ++wormTicks >= 60)
                    {
                        Report($"Loopback Star rope server chest exclusive owner={owners[0].name}");
                        matched = true;
                    }
                    return;
                }
                if (owners.Length == 0 && Main.chest[starRopeChestIndex].item.All(item => item.IsAir))
                {
                    var file = Main.ActiveWorldFileData;
                    if (file.IsCloudSave || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Worlds", "SummonProbe.wld")))
                    { FailWipe("unexpected Star Abyss audit world path"); return; }
                    WorldFile.SaveWorld(false);
                    Report("Loopback Star rope server chest emptied, released and saved");
                    role = null;
                }
                return;
            }
            foreach (var (area, path) in ModContent.GetInstance<StarAbyssBridgeSystem>().Connectors)
            {
                bool left = path.Right == area.Left;
                int exit = left ? path.Left - 1 : path.Right;
                int floor = path.Bottom - 1;
                int drop = WorldGenerationAccess.GetDryExitDrop(exit, floor, left ? -1 : 1,
                    StarAbyssBridgeSystem.MaximumExitDrop, allowRope: true);
                if (drop <= 0 || !StarAbyssBridgeSystem.HasExitRope(exit, floor, drop)) continue;
                int chestX = area.Left + StarAbyssBridgeSystem.SupplyChestOffset;
                if (visitChest)
                {
                    starRopeChestIndex = Chest.FindChest(chestX, floor - 2);
                    if (starRopeChestIndex < 0) continue;
                }
                string coordinates = $"{exit},{floor},{drop},{(left ? 1 : -1)},{chestX}";
                if (reload)
                {
                    if (File.ReadAllText(marker) != coordinates || !Main.chest[starRopeChestIndex].item.All(item => item.IsAir))
                        continue;
                    Report("Loopback Star rope server reloaded empty chest");
                    role = null;
                    return;
                }
                if (visitChest && !ChestHasSupplies(Main.chest[starRopeChestIndex], StarBridgeSupplies)) continue;
                File.WriteAllText(marker + ".tmp", coordinates);
                File.Move(marker + ".tmp", marker, true);
                Report($"Loopback Star rope server drop={drop}");
                if (visitChest) bossReady = true;
                else role = null;
                return;
            }
            FailWipe(reload ? "saved Star Abyss rope or empty chest missing" : "no intact native Star Abyss rope");
            return;
        }

        if (!File.Exists(marker)) return;
        string[] values = File.ReadAllText(marker).Split(',');
        if (values.Length != 5 || !int.TryParse(values[0], out int x)
            || !int.TryParse(values[1], out int floorY) || !int.TryParse(values[2], out int height)
            || !int.TryParse(values[3], out int inward) || !int.TryParse(values[4], out int supplyX))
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
        if (starRopeVisitingChest)
        {
            VisitStarBridgeChest(player, supplyX, floorY, inward, root, reload);
            return;
        }
        if (starRopeReturning)
        {
            ReturnToStarRopeFloor(player, x, baseY, inward);
            return;
        }
        int rise = (int)(baseY - player.Bottom.Y);
        // A full jump can land on the connector roof when the cave floor is only one or two tiles lower.
        if (height <= 2 && starRopeExitDirection != 0 && player.velocity.Y < 0
            && player.Bottom.Y < floorY * 16 - 10)
        {
            player.jump = 0;
            player.velocity.Y = 0;
        }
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
            starRopeVisitingChest = visitChest;
            starRopeReturning = !visitChest;
            wormTicks = 0;
            return;
        }
        if (++wormTicks > 240)
            FailWipe($"Star Abyss climb or landing stopped rise={rise} attached={player.pulley} center={player.Center}");
    }

    private void VisitStarBridgeChest(Player player, int x, int floorY, int inward, string root, bool reload)
    {
        if (Math.Abs(player.Bottom.Y - floorY * 16) > 6)
        { FailWipe($"Star Abyss chest approach stopped at {player.Center}"); return; }
        float target = (x + 1) * 16 - inward * 44;
        player.velocity.X = Math.Clamp((target - player.Center.X) * 0.3f, -2.5f, 2.5f);
        if (Math.Abs(player.Center.X - target) > 3)
        {
            if (++wormTicks > 600) FailWipe($"Star Abyss chest approach timed out at {player.Center}");
            return;
        }
        player.velocity.X = 0;
        if (!reload && !bossReady)
        {
            Report($"Loopback Star rope {role} chest ready");
            bossReady = true;
            wormTicks = 0;
        }
        if (!reload && !File.Exists(Path.Combine(root, "star-chest-contend.enabled"))) return;
        if (player.chest < 0)
        {
            if (++wormTicks % 30 == 0)
            {
                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                NetMessage.SendData(MessageID.RequestChestOpen, number: x, number2: floorY - 2);
                if (!reload && !matched)
                {
                    Report($"Loopback Star rope {role} chest requested");
                    matched = true;
                }
            }
            if (wormTicks > 1800) FailWipe("Star Abyss chest open timed out");
            return;
        }
        if (!reload && !File.Exists(Path.Combine(root, "star-chest-release.enabled"))) return;
        Chest chest = Main.chest[player.chest];
        if (chest == null || chest.x != x || chest.y != floorY - 2)
        { FailWipe("wrong chest opened on Star Abyss bridge"); return; }
        if (!reload && ChestHasSupplies(chest, StarBridgeSupplies))
        {
            string failure = TakeChestSupplies(player, chest, StarBridgeSupplies);
            if (failure != null) { FailWipe(failure); return; }
            Report($"Loopback Star rope {role} collected 40/20/1");
        }
        else
        {
            if (chest.item.Any(item => !item.IsAir))
            { FailWipe("Star Abyss chest was stocked for the second player"); return; }
            if (reload && !CheckSupplyLedgerNotice(player, x, floorY - 2, "Bridge", "Loopback Star rope")) return;
            Report($"Loopback Star rope {role} opened empty");
        }
        player.chest = -1;
        NetMessage.SendData(MessageID.SyncPlayerChest, number: -1);
        starRopeVisitingChest = false;
        starRopeChestVisited = starRopeReturning = true;
        wormTicks = 0;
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
        if (++wormTicks > (starRopeChestVisited ? 600 : 240))
            FailWipe($"Star Abyss return stopped attached={player.pulley} seen={starRopeReturnAttached} center={player.Center}");
    }
}
