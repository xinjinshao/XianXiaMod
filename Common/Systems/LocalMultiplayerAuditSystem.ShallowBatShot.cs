using System;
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

    public override bool OnTileCollide(Projectile projectile, Vector2 oldVelocity)
    {
        if (projectile.ModProjectile is EnemySpiritBoltProjectile)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordShallowBatImpact(projectile);
        return true;
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool shallowBatWarningSeen, shallowBatBoltSeen;
    private int shallowBatBolt = -1;
    private string shallowBatBoltFile;
    private bool shallowBatWall, shallowBatWallPlaced, shallowBatWallCancelled, shallowBatWallOpened;
    private int shallowBatWallFrames;
    private bool shallowBatImpact, shallowBatImpactSeen;
    private int shallowBatImpactStable;
    private bool shallowBatDodge, shallowBatDodgeStarted, shallowBatDodgePassed;
    private int shallowBatDodgeStable, shallowBatDodgeMoveTicks;
    private Vector2 shallowBatDodgeOrigin, shallowBatDodgeDirection;

    private const int ShallowBatWallHeight = 5;
    private static int ShallowBatWallX(Point floor) => floor.X + 2;
    private static int ShallowBatWallTop(Point floor) => floor.Y - 6;

    private bool PlaceShallowBatWall(Point floor)
    {
        int x = ShallowBatWallX(floor), top = ShallowBatWallTop(floor);
        for (int y = top; y < top + ShallowBatWallHeight; y++)
            if (Main.tile[x, y].HasTile || Main.tile[x, y].LiquidAmount != 0)
            {
                FailWipe("The shallow bat wall path requires a dry empty column");
                return false;
            }
        for (int y = top; y < top + ShallowBatWallHeight; y++)
            WorldGen.PlaceTile(x, y, TileID.Stone, mute: true, forced: true);
        NetMessage.SendTileSquare(-1, x, top, 1, ShallowBatWallHeight);
        return true;
    }

    private static void RemoveShallowBatWall(Point floor)
    {
        int x = ShallowBatWallX(floor), top = ShallowBatWallTop(floor);
        for (int y = top; y < top + ShallowBatWallHeight; y++)
            WorldGen.KillTile(x, y, noItem: true);
        NetMessage.SendTileSquare(-1, x, top, 1, ShallowBatWallHeight);
    }

    private static bool HasShallowBatWall(Point floor)
    {
        int x = ShallowBatWallX(floor), top = ShallowBatWallTop(floor);
        for (int y = top; y < top + ShallowBatWallHeight; y++)
            if (!Main.tile[x, y].HasTile || Main.tile[x, y].TileType != TileID.Stone)
                return false;
        return true;
    }

    private bool CheckShallowBatWall(TalismanBat bat, Player owner, bool server, Point floor)
    {
        if (shallowBatWallOpened) return true;
        int x = ShallowBatWallX(floor), top = ShallowBatWallTop(floor);
        if (server && !shallowBatWallPlaced && bat.ShotWarningTicks is > 0 and <= 15)
        {
            if (!PlaceShallowBatWall(floor)) return false;
            Report($"Loopback shallow bat wall built server remaining={bat.ShotWarningTicks}");
        }
        bool solid = true, empty = true;
        for (int y = top; y < top + ShallowBatWallHeight; y++)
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
                RemoveShallowBatWall(floor);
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

    private void CheckShallowBatImpact(Player owner, Player peer, bool server, Point floor)
    {
        if (owner.statLife != ShallowContactLife || peer.statLife != ShallowContactLife)
        {
            FailWipe("The obstructed shallow bolt changed player life");
            return;
        }
        if (!shallowBatBoltSeen) return;
        bool active = false;
        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (bolt.identity != shallowBatBolt || bolt.owner != Main.maxPlayers
                || bolt.ModProjectile is not EnemySpiritBoltProjectile) continue;
            active = true;
            if (server && !shallowBatWallPlaced)
            {
                if (bolt.position.X <= (ShallowBatWallX(floor) + 1) * 16)
                {
                    FailWipe("The shallow bolt passed the planned wall before placement");
                    return;
                }
                if (!PlaceShallowBatWall(floor)) return;
                shallowBatWallPlaced = true;
                Report($"Loopback shallow bat impact wall server id={bolt.identity} lifetime={bolt.timeLeft}");
            }
            break;
        }
        bool stopped = !active && HasShallowBatWall(floor) && (!server || shallowBatImpactSeen);
        shallowBatImpactStable = stopped ? shallowBatImpactStable + 1 : 0;
        if (shallowBatImpactStable < 30) return;
        shallowContactDone = true;
        Report($"Loopback shallow bat impact settled {role} id={shallowBatBolt} life={owner.statLife} observer={peer.statLife}");
    }

    internal void RecordShallowBatImpact(Projectile bolt)
    {
        if (role != "server" || !shallowBatImpact || !shallowBatWallPlaced || !courtPopulationFloor.HasValue
            || bolt.identity != shallowBatBolt || bolt.owner != Main.maxPlayers) return;
        Point floor = courtPopulationFloor.Value;
        int edge = (ShallowBatWallX(floor) + 1) * 16;
        if (!HasShallowBatWall(floor) || System.Math.Abs(bolt.position.X - edge) > 6
            || bolt.Center.Y < ShallowBatWallTop(floor) * 16
            || bolt.Center.Y >= (ShallowBatWallTop(floor) + ShallowBatWallHeight) * 16)
        {
            FailWipe("Shallow bat bolt collided outside the audit wall");
            return;
        }
        shallowBatImpactSeen = true;
        Report($"Loopback shallow bat impact collision server id={bolt.identity} lifetime={bolt.timeLeft}");
    }

    private void CheckShallowBatShot(TalismanBat bat, Player owner, bool server, string shared)
    {
        shallowBatBoltFile ??= Path.Combine(shared, "shallow-contact-bolt.txt");
        if (!shallowBatWarningSeen && bat.ShotWarningTicks > 0)
        {
            shallowBatWarningSeen = true;
            if (shallowBatDodge)
            {
                shallowBatDodgeOrigin = owner.Center;
                shallowBatDodgeDirection = (owner.Center - bat.NPC.Center).SafeNormalize(Vector2.UnitY);
                shallowBatDodgeStarted = role == "Reader0";
            }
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
        if (shallowBatDodge && (!shallowBatWarningSeen
            || Vector2.Dot(shallowBatDodgeDirection, projectile.velocity.SafeNormalize(Vector2.Zero)) < 0.99f))
        {
            FailWipe("Shallow bat dodge shot did not preserve the warned direction");
            return;
        }
        shallowBatBolt = projectile.identity;
        File.WriteAllText(shallowBatBoltFile + ".tmp", $"{shallowBatBolt}");
        File.Move(shallowBatBoltFile + ".tmp", shallowBatBoltFile, true);
    }

    private void CheckShallowBatDodge(Player owner, Player peer)
    {
        if (owner.statLife != ShallowContactLife || peer.statLife != ShallowContactLife)
        {
            FailWipe("Shallow bat dodge changed player life");
            return;
        }
        if (!shallowBatBoltSeen) return;
        if (!shallowBatDodgePassed)
        {
            foreach (Projectile bolt in Main.ActiveProjectiles)
            {
                if (bolt.identity != shallowBatBolt || bolt.owner != Main.maxPlayers
                    || bolt.ModProjectile is not EnemySpiritBoltProjectile
                    || Vector2.Dot(bolt.Center - shallowBatDodgeOrigin, shallowBatDodgeDirection) < 8f) continue;
                if (shallowBatDodgeOrigin.Y - owner.Center.Y < 32f)
                {
                    FailWipe(FormattableString.Invariant($"Shallow bat bolt passed the starting position with only {shallowBatDodgeOrigin.Y - owner.Center.Y:0.0} pixels of rise"));
                    return;
                }
                shallowBatDodgePassed = true;
                Report(FormattableString.Invariant($"Loopback shallow bat dodge passed {role} id={bolt.identity} rise={shallowBatDodgeOrigin.Y - owner.Center.Y:0.0}"));
                break;
            }
        }
        if (!shallowBatDodgePassed || ++shallowBatDodgeStable < 15) return;
        shallowContactDone = true;
        Report($"Loopback shallow bat dodge settled {role} id={shallowBatBolt} life={owner.statLife} observer={peer.statLife}");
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
