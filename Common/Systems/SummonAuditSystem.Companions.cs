using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private void AuditCompanionContact(Action<bool, string> check)
    {
        Player previous = Main.player[0];
        int local = Main.myPlayer;
        try {
            Main.myPlayer = Main.maxPlayers;
            foreach (string name in new[] { "SmallArtifactSpirit", "FurnaceAshSpirit", "StarAbyssSpirit",
                "NascentSoulSpirit", "CelestialPuppetSpirit", "ArchivedSoulSpirit" }) {
                var owner = new Player { whoAmI = 0, active = true, position = new Vector2(Main.maxTilesX * 8, 160) };
                Main.player[0] = owner;
                string buffName = name switch { "StarAbyssSpirit" => "StarAbyssSpiritBuff", "NascentSoulSpirit" => "NascentSoulSpiritBuff",
                    "CelestialPuppetSpirit" => "CelestialPuppetSpiritBuff", "ArchivedSoulSpirit" => "ArchivedSoulSpiritBuff",
                    "FurnaceAshSpirit" => "FurnaceAshSpiritBuff", _ => "SmallArtifactSpiritBuff" };
                int buff = Mod.Find<ModBuff>(buffName).Type;
                owner.AddBuff(buff, 18000);
                var projectile = new Projectile(); projectile.SetDefaults(Mod.Find<ModProjectile>(name).Type);
                projectile.owner = 0; projectile.Center = owner.Center; projectile.ai[1] = 18;
                var spirit = (SmallArtifactSpirit)projectile.ModProjectile; spirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc("CompanionContactAudit"));
                var target = new NPC(); target.SetDefaults(NPCID.Zombie); target.active = true; target.Center = owner.Center + new Vector2(80, 0);
                bool contact = name is "SmallArtifactSpirit" or "FurnaceAshSpirit" or "CelestialPuppetSpirit";
                check(spirit.CanHitNPC(target) == (contact ? (bool?)null : false), "native registered spirit preserves contact versus ranged role");
                int wallX = (int)(owner.Center.X + 40) / 16, wallY = (int)owner.Center.Y / 16 - 2;
                var oldWall = new (bool HasTile, ushort Type)[5];
                try {
                    for (int i = 0; i < oldWall.Length; i++) {
                        Tile tile = Main.tile[wallX, wallY + i]; oldWall[i] = (tile.HasTile, tile.TileType);
                        tile.HasTile = true; tile.TileType = TileID.Stone;
                    }
                    check(spirit.CanHitNPC(target) is false, "native terrain obstruction immediately blocks companion contact");
                } finally {
                    for (int i = 0; i < oldWall.Length; i++) {
                        Tile tile = Main.tile[wallX, wallY + i]; tile.HasTile = oldWall[i].HasTile; tile.TileType = oldWall[i].Type;
                    }
                }
                check(spirit.CanHitNPC(target) == (contact ? (bool?)null : false), "native terrain restoration preserves original companion eligibility");
                if (name == "SmallArtifactSpirit")
                    AuditCompanionTargetBoundary(check, projectile, spirit, owner, target);
                if (spirit is CelestialPuppetSpirit)
                {
                    Main.myPlayer = owner.whoAmI;
                    projectile.ai[0] = 89;
                    projectile.ai[1] = 0;
                    spirit.AI();
                    check(projectile.ai[1] == 18 && projectile.friendly && spirit.CanHitNPC(target) == null,
                        "native celestial puppet enables contact on the first dash frame");
                    AuditPuppetDashDamage(check, projectile, spirit, target, owner, buff);
                    Main.myPlayer = Main.maxPlayers;
                }
                owner.ClearBuff(buff);
                check(spirit.CanHitNPC(target) is false, "native canceled buff blocks hit before next companion AI");
                owner.AddBuff(buff, 18000); owner.dead = true;
                check(spirit.CanHitNPC(target) is false, "native owner death blocks stale companion contact");
                owner.dead = false; target.Center = owner.Center + new Vector2(1200, 0);
                check(spirit.CanHitNPC(target) is false, "native companion contact respects owner attack range");
                target.Center = new Vector2(float.NaN, 0);
                check(spirit.CanHitNPC(target) is false, "native companion refuses nonfinite target geometry");
                Main.player[0] = null;
                check(spirit.CanHitNPC(target) is false, "native companion safely refuses missing owner slot");
            }
        } finally { Main.player[0] = previous; Main.myPlayer = local; }
        check(ReferenceEquals(Main.player[0], previous) && Main.myPlayer == local, "native companion audit restores owner and local-player context");
    }

    private static void AuditCompanionTargetBoundary(Action<bool, string> check, Projectile projectile, SmallArtifactSpirit spirit, Player owner, NPC target)
    {
        NPC[] previousNpcs = Main.npc;
        Vector2 previousTargetCenter = target.Center;
        Vector2 previousCenter = projectile.Center;
        int previousDesignatedTarget = owner.MinionAttackTargetNPC;
        try
        {
            var other = new NPC();
            other.SetDefaults(NPCID.Zombie);
            other.whoAmI = 1;
            other.active = true;
            other.Center = owner.Center - new Vector2(700, 0);
            target.Center = owner.Center + new Vector2(700, 0);
            Main.npc = new NPC[previousNpcs.Length];
            Main.npc[0] = target;
            Main.npc[1] = other;
            owner.MinionAttackTargetNPC = -1;
            spirit.AI();
            check(projectile.friendly && projectile.velocity.X > 0,
                "native automatic search accepts the exact boundary and keeps the first equidistant target");

            other.active = false;
            projectile.Center = owner.Center - Vector2.UnitX;
            spirit.AI();
            check(!projectile.friendly, "native automatic search skips a target beyond the projectile scan range");
            owner.MinionAttackTargetNPC = 0;
            spirit.AI();
            check(projectile.friendly, "native designated target at the owner range boundary overrides the automatic scan");
        }
        finally
        {
            owner.MinionAttackTargetNPC = previousDesignatedTarget;
            projectile.Center = previousCenter;
            target.Center = previousTargetCenter;
            Main.npc = previousNpcs;
        }
    }

    private static void AuditPuppetDashDamage(Action<bool, string> check, Projectile projectile, SmallArtifactSpirit spirit, NPC target, Player owner, int buff)
    {
        int slot = Enumerable.Range(0, Main.maxNPCs).First(index => !Main.npc[index].active);
        int secondSlot = Enumerable.Range(0, Main.maxNPCs).First(index => index != slot && !Main.npc[index].active);
        NPC previousNpc = Main.npc[slot];
        NPC previousSecondNpc = Main.npc[secondSlot];
        var previousText = Main.combatText;
        var previousRandom = Main.rand;
        var previousCenter = target.Center;
        int oldMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            Main.rand = new Terraria.Utilities.UnifiedRandom(813);
            target.whoAmI = slot;
            target.Center = projectile.Center;
            target.life = target.lifeMax = 1000;
            target.defense = 0;
            Main.npc[slot] = target;
            projectile.damage = projectile.originalDamage = 50;
            projectile.Damage();
            check(target.life < 1000 && target.active, "native dash first frame applies actual contact damage to the overlapping NPC");

            int lifeAfterDashHit = target.life;
            check(projectile.localNPCImmunity[slot] == projectile.localNPCHitCooldown,
                "native puppet contact installs the configured per-target cooldown");
            var secondTarget = new NPC();
            secondTarget.SetDefaults(NPCID.Zombie);
            secondTarget.whoAmI = secondSlot;
            secondTarget.active = true;
            secondTarget.Center = projectile.Center;
            secondTarget.life = secondTarget.lifeMax = 1000;
            secondTarget.defense = 0;
            Main.npc[secondSlot] = secondTarget;
            Array.Clear(target.immune);
            projectile.Damage();
            check(target.life == lifeAfterDashHit && secondTarget.life < 1000 && secondTarget.active,
                "native puppet contact cooldown blocks a repeat hit but allows damage to a different overlapping NPC");

            int secondLifeAfterDashHit = secondTarget.life;
            Array.Clear(target.immune);
            Array.Clear(secondTarget.immune);
            Array.Clear(projectile.localNPCImmunity);
            owner.ClearBuff(buff);
            projectile.Damage();
            check(projectile.friendly && projectile.ai[1] > 0 && target.life == lifeAfterDashHit && secondTarget.life == secondLifeAfterDashHit,
                "native buff removal blocks both dash hits before the companion updates");
            owner.AddBuff(buff, 18000);
            owner.dead = true;
            projectile.Damage();
            check(projectile.friendly && projectile.ai[1] > 0 && target.life == lifeAfterDashHit && secondTarget.life == secondLifeAfterDashHit,
                "native owner death blocks both dash hits before the companion updates");
            owner.dead = false;

            projectile.ai[1] = 1;
            spirit.AI();
            check(projectile.ai[1] == 0 && !projectile.friendly && spirit.CanHitNPC(target) is false,
                "native celestial puppet clears contact on the frame its dash expires");
            projectile.Damage();
            check(target.life == lifeAfterDashHit && secondTarget.life == secondLifeAfterDashHit,
                "native overlapping NPCs take no contact damage on the dash expiration frame");

            Vector2 recallCenter = owner.Center + new Vector2(-40 * owner.direction, -48);
            target.Center = secondTarget.Center = recallCenter;
            projectile.Center = owner.Center + new Vector2(1601, 0);
            projectile.ai[1] = 10;
            projectile.netUpdate = false;
            spirit.AI();
            check(projectile.Center == recallCenter && projectile.netUpdate && projectile.ai[1] == 0
                && projectile.ai[0] == 1 && !projectile.friendly,
                "native owner recall synchronizes the new position and restarts windup with a target in range");
            projectile.Damage();
            check(target.life == lifeAfterDashHit && secondTarget.life == secondLifeAfterDashHit,
                "native recall delivers no stale dash damage to either overlapping target");
        }
        finally
        {
            target.Center = previousCenter;
            Main.npc[slot] = previousNpc;
            Main.npc[secondSlot] = previousSecondNpc;
            Main.combatText = previousText;
            Main.rand = previousRandom;
            Main.netMode = oldMode;
        }
    }
}
