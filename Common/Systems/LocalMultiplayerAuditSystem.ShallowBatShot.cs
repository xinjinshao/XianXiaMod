using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed class ShallowBatShotAudit : GlobalProjectile
{
    public override bool IsLoadingEnabled(Mod mod) =>
        Main.netMode != NetmodeID.MultiplayerClient && File.Exists(Path.Combine(Main.SavePath, "shallow-contact.enabled"));

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } && projectile.ModProjectile is EnemySpiritBoltProjectile)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordShallowBatShot(parent, projectile);
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool shallowBatWarningSeen, shallowBatBoltSeen;
    private int shallowBatBolt = -1;
    private string shallowBatBoltFile;
    private bool shallowBatWall, shallowBatWallPlaced, shallowBatWallCancelled, shallowBatWallOpened;
    private int shallowBatWallFrames;

    private bool CheckShallowBatWall(TalismanBat bat, Player owner, bool server, Point floor)
    {
        if (shallowBatWallOpened) return true;
        const int height = 5;
        int x = floor.X + 2, top = floor.Y - 6;
        if (server && !shallowBatWallPlaced && bat.ShotWarningTicks is > 0 and <= 15)
        {
            for (int y = top; y < top + height; y++)
                if (Main.tile[x, y].HasTile || Main.tile[x, y].LiquidAmount != 0)
                {
                    FailWipe("The shallow bat wall path requires a dry empty column");
                    return false;
                }
            for (int y = top; y < top + height; y++)
                WorldGen.PlaceTile(x, y, TileID.Stone, mute: true, forced: true);
            NetMessage.SendTileSquare(-1, x, top, 1, height);
            Report($"Loopback shallow bat wall built server remaining={bat.ShotWarningTicks}");
        }
        bool solid = true, empty = true;
        for (int y = top; y < top + height; y++)
        {
            Tile tile = Main.tile[x, y];
            solid &= tile.HasTile && tile.TileType == TileID.Stone;
            empty &= !tile.HasTile;
        }
        if (solid)
        {
            shallowBatWallPlaced = true;
            bool visible = Collision.CanHitLine(bat.NPC.position, bat.NPC.width, bat.NPC.height, owner.position, owner.width, owner.height);
            if (!shallowBatWallCancelled && !visible && bat.ShotWarningTicks == 0)
            {
                shallowBatWallCancelled = true;
                Report($"Loopback shallow bat wall cancelled {role}");
            }
            if (server && ++shallowBatWallFrames >= 35 && shallowBatWallCancelled)
            {
                for (int y = top; y < top + height; y++)
                    WorldGen.KillTile(x, y, noItem: true);
                NetMessage.SendTileSquare(-1, x, top, 1, height);
                Report($"Loopback shallow bat wall removed server ticks={shallowBatWallFrames}");
            }
        }
        if (empty && shallowBatWallCancelled)
        {
            shallowBatWallOpened = true;
            Report($"Loopback shallow bat wall opened {role}");
        }
        return shallowBatWallOpened;
    }

    private void CheckShallowBatShot(TalismanBat bat, bool server, string shared)
    {
        shallowBatBoltFile ??= Path.Combine(shared, "shallow-contact-bolt.txt");
        if (!shallowBatWarningSeen && bat.ShotWarningTicks > 0)
        {
            shallowBatWarningSeen = true;
            Report($"Loopback shallow bat warning {role} remaining={bat.ShotWarningTicks}");
        }
        if (!server && shallowBatBolt < 0 && File.Exists(shallowBatBoltFile)
            && int.TryParse(File.ReadAllText(shallowBatBoltFile), out int identity))
            shallowBatBolt = identity;
        if (shallowBatBolt < 0 || shallowBatBoltSeen) return;
        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (bolt.identity != shallowBatBolt || bolt.owner != Main.maxPlayers
                || bolt.ModProjectile is not EnemySpiritBoltProjectile shot || shot.CanDamage() != true) continue;
            if (!shallowBatWarningSeen || !bolt.hostile || bolt.friendly)
            {
                FailWipe("Invalid or unwarned shallow bat bolt");
                return;
            }
            shallowBatBoltSeen = true;
            Report($"Loopback shallow bat bolt {role} id={bolt.identity} damage={bolt.damage}");
            return;
        }
    }

    internal void RecordShallowBatShot(NPC parent, Projectile projectile)
    {
        if (role != "server" || !shallowBatShot || parent.whoAmI != shallowContactSlot) return;
        if (shallowBatWallPlaced && !shallowBatWallOpened)
        {
            FailWipe("Shallow bat fired while the audit wall was closed");
            return;
        }
        if (shallowBatBoltFile == null || shallowBatBolt >= 0) return;
        shallowBatBolt = projectile.identity;
        File.WriteAllText(shallowBatBoltFile + ".tmp", $"{shallowBatBolt}");
        File.Move(shallowBatBoltFile + ".tmp", shallowBatBoltFile, true);
    }

    internal void RecordShallowBatHit(Player player, Projectile projectile, Player.HurtInfo hit)
    {
        if (role != "Reader0" || !shallowBatShot || !shallowContactArmed || player != Main.LocalPlayer
            || projectile.identity != shallowBatBolt || projectile.ModProjectile is not EnemySpiritBoltProjectile) return;
        if (!shallowBatBoltSeen || shallowContactDamage != 0 || hit.Damage <= 0)
        {
            FailWipe("Shallow bat bolt hit without observation or more than once");
            return;
        }
        shallowContactDamage = hit.Damage;
        Report($"Loopback shallow contact native hit {role} damage={hit.Damage} defense={(int)player.statDefense} type=TalismanBatBolt");
    }
}
