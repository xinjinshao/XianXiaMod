using System.IO;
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
        if (role != "server" || !shallowBatShot || shallowBatBoltFile == null
            || shallowBatBolt >= 0 || parent.whoAmI != shallowContactSlot) return;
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
