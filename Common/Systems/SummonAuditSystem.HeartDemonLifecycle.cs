using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditHeartDemonLifecycle(Action<bool,string> check)
    {
        int slot=Enumerable.Range(0,Main.maxNPCs).First(i=>!Main.npc[i].active);NPC original=Main.npc[slot];Player[] players=Main.player.Take(2).ToArray();
        var combatText=Main.combatText;
        int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;var shots=Main.projectile.Where(p=>p.active).ToHashSet();var items=Main.item.Where(i=>i.active).ToHashSet();int[] kills=(int[])NPC.killCount.Clone();
        try {
            Main.combatText=Enumerable.Range(0,100).Select(_=>new CombatText {active=true}).ToArray();
            foreach(int netMode in new[] {NetmodeID.SinglePlayer,NetmodeID.Server})
            foreach(int stage in new[] {3,5})
            foreach(int invalid in Enumerable.Range(0,7)) {
            Main.netMode=netMode;Main.myPlayer=0;Main.rand=new Terraria.Utilities.UnifiedRandom(321);
            var caster=new Player {whoAmI=0,active=true,statLife=100};caster.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX*8,400);Main.player[0]=caster;
            var observer=new Player {whoAmI=1,active=true,statLife=100};observer.Center=caster.Center;Main.player[1]=observer;
            var state=caster.GetModPlayer<XianXiaPlayer>();state.tribulationKind=XianXiaPlayer.TribulationKind.HeartDemon;state.tribulationTimer=120;state.tribulationStage=stage;
            Main.npc[slot]=new NPC {whoAmI=slot};typeof(XianXiaPlayer).GetMethod("SpawnHeartDemonEnemy",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(state,null);NPC npc=Main.npc[slot];npc.target=1;
            int shot=Projectile.NewProjectile(npc.GetSource_FromAI(),npc.Center,new Microsoft.Xna.Framework.Vector2(4,0),ModContent.ProjectileType<EnemySpiritBoltProjectile>(),10,0,Main.maxPlayers);
            int cooldown=0;
            var oldCasterCenter = caster.Center;
            try
            {
                caster.Center = npc.Center;
                var bolt = Main.projectile[shot].ModProjectile;
                check(NPCLoader.CanHitPlayer(npc, caster, ref cooldown) && !NPCLoader.CanHitPlayer(npc, observer, ref cooldown)
                    && bolt.CanHitPlayer(caster) && !bolt.CanHitPlayer(observer),
                    "native live heart demon and its released bolt harm the caster while protecting the observer");
                var townNpc = new NPC { active = true, friendly = true, townNPC = true, Center = npc.Center };
                check(!npc.GetGlobalNPC<HeartDemonStats>().CanHitNPC(npc, townNpc) && bolt.CanHitNPC(townNpc) == false,
                    "native live heart demon contact and released projectile exclude town NPCs");
            }
            finally { caster.Center = oldCasterCenter; }
            if (invalid == 0)
            {
                AuditHeartDemonContactHealthLoss(check, npc, caster, observer);
                AuditHeartDemonRangedHealthLoss(check, npc, caster, observer);
            }
            Projectile pendingWarning = null;
            if (stage == 3 && invalid != 0)
            {
                int warningSlot = Projectile.NewProjectile(npc.GetSource_FromAI(), caster.Center, Vector2.Zero,
                    ModContent.ProjectileType<TribulationWarningLineProjectile>(), 20, 0f, Main.maxPlayers);
                pendingWarning = Main.projectile[warningSlot];
                for (int frame = 1; frame < TribulationWarningLineProjectile.Lifetime; frame++)
                    pendingWarning.Update(pendingWarning.whoAmI);
                check(pendingWarning.active && pendingWarning.timeLeft == 1,
                    $"native cloudling warning reaches the final frame while trial is still valid (scenario {invalid})");
            }
            switch(invalid) {
                case 0: state.tribulationTimer=0; break;
                case 1: caster.dead=true; break;
                case 2: caster.active=false; break;
                case 3: state.ResetNetworkSession(); break;
                case 4:
                    var replacement=new Player {whoAmI=0,active=true,statLife=100};replacement.Center=caster.Center;Main.player[0]=replacement;
                    var next=replacement.GetModPlayer<XianXiaPlayer>();next.tribulationKind=XianXiaPlayer.TribulationKind.HeartDemon;next.tribulationTimer=120;break;
                case 5: caster.Center=npc.Center+new Microsoft.Xna.Framework.Vector2(4001,0);break;
                case 6: state.tribulationKind=XianXiaPlayer.TribulationKind.None;break;
            }
            if (pendingWarning != null)
            {
                var otherProjectiles = Main.projectile.Where(p => p.active && p != pendingWarning).ToHashSet();
                pendingWarning.Update(pendingWarning.whoAmI);
                check(!pendingWarning.active && Main.projectile.Where(p => p.active).ToHashSet().SetEquals(otherProjectiles),
                    $"native cloudling warning expires without a strike after the trial becomes invalid (scenario {invalid})");
            }
            check(!NPCLoader.CanHitPlayer(npc,caster,ref cooldown),"native ended heart trial blocks remnant contact before next NPC AI");
            check(Main.projectile[shot].ModProjectile.CanDamage()==false,"native ended heart trial blocks already released NPC bolt before cleanup");
            npc.StrikeNPC(new NPC.HitInfo {Damage=npc.life+100,HitDirection=1},noPlayerInteraction:true);
            check(!npc.active&&NPC.killCount.SequenceEqual(kills)&&Main.item.Where(i=>i.active).ToHashSet().SetEquals(items),"native forced fatal strike on invalid heart remnant produces no loot or kill progress");
            npc.active=true;npc.life=1;
            check(!NPCLoader.PreAI(npc)&&!npc.active&&npc.damage==0,"native cancelled heart remnant cannot revive on forced reactivation");
            Main.projectile[shot].ModProjectile.AI();
            check(Main.projectile[shot].timeLeft<=EnemySpiritBoltProjectile.CancellationFade&&Main.projectile[shot].velocity==Microsoft.Xna.Framework.Vector2.Zero&&Main.projectile[shot].ModProjectile.CanDamage()==false,"native orphaned heart bolt enters harmless six-tick fade through actual projectile AI");
            Main.projectile[shot].active=false;
            }
        } finally {
            foreach(var shot in Main.projectile.Where(p=>p.active&&!shots.Contains(p))){shot.damage=0;shot.active=false;}
            foreach(var item in Main.item.Where(i=>i.active&&!items.Contains(i)))item.active=false;
            Main.combatText=combatText;Main.npc[slot]=original;for(int i=0;i<2;i++)Main.player[i]=players[i];Main.netMode=mode;Main.myPlayer=local;Main.rand=random;kills.CopyTo(NPC.killCount,0);
        }
    }

    private static void AuditHeartDemonContactHealthLoss(Action<bool, string> check, NPC heart, Player caster, Player observer,
        int collisionMode = NetmodeID.SinglePlayer, bool expectCasterDamage = true)
    {
        var contact = typeof(Player).GetMethod("Update_NPCCollision", BindingFlags.Instance | BindingFlags.NonPublic
            | BindingFlags.Public, null, Type.EmptyTypes, null);
        check(contact != null, "native player NPC collision entry point is available");
        var before = (Main.netMode, Main.myPlayer, Main.rand, Main.combatText, Main.npc, Netplay.Connection);
        var players = new[] { caster, observer };
        var previousPlayers = players.Select(player => (player.Center, player.velocity, player.statLife, player.statLifeMax2,
            player.statDefense, player.endurance, player.immune, player.immuneTime,
            (int[])player.hurtCooldowns.Clone(), (int[])player.buffType.Clone(), (int[])player.buffTime.Clone())).ToArray();
        try
        {
            Main.netMode = collisionMode;
            if (collisionMode == NetmodeID.MultiplayerClient)
                Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
            Main.rand = new Terraria.Utilities.UnifiedRandom(1769);
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            Main.npc = Main.npc.Select(_ => new NPC()).ToArray();
            Main.npc[heart.whoAmI] = heart;
            foreach (Player player in players)
            {
                player.Center = heart.Center;
                player.statLife = player.statLifeMax2 = 10000;
                player.statDefense = Player.DefenseStat.Default;
                player.endurance = 0f;
                player.immune = false;
                player.immuneTime = 0;
                Array.Clear(player.hurtCooldowns);
            }
            Main.myPlayer = observer.whoAmI;
            contact.Invoke(observer, null);
            check(observer.statLife == 10000, "native heart contact leaves the overlapping local observer unharmed");

            var natural = new NPC { whoAmI = heart.whoAmI };
            natural.SetDefaults(heart.type);
            natural.active = true;
            natural.damage = heart.damage;
            natural.Center = heart.Center;
            Main.npc[heart.whoAmI] = natural;
            contact.Invoke(observer, null);
            check(observer.statLife < 10000, "native ordinary enemy of the same type can damage the same observer on contact");

            Main.npc[heart.whoAmI] = heart;
            Main.myPlayer = caster.whoAmI;
            contact.Invoke(caster, null);
            if (expectCasterDamage)
                check(caster.statLife < 10000, "native heart contact still damages its overlapping trial owner");
            else
                check(caster.statLife == 10000, "native decoded heart contact leaves its overlapping caster unharmed without a matching trial epoch");
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.rand, Main.combatText, Main.npc, Netplay.Connection) = before;
            for (int i = 0; i < players.Length; i++)
            {
                Player player = players[i];
                (player.Center, player.velocity, player.statLife, player.statLifeMax2, player.statDefense,
                    player.endurance, player.immune, player.immuneTime, var cooldowns, var buffs, var buffTimes) = previousPlayers[i];
                cooldowns.CopyTo(player.hurtCooldowns, 0);
                buffs.CopyTo(player.buffType, 0);
                buffTimes.CopyTo(player.buffTime, 0);
            }
        }
    }

    private static void AuditHeartDemonRangedHealthLoss(Action<bool, string> check, NPC heart, Player caster, Player observer)
    {
        var before = (heart.Center, heart.velocity, heart.target, caster.Center, observer.Center, Main.rand);
        var existing = Main.projectile.Where(projectile => projectile.active).ToHashSet();
        Projectile[] Created() => Main.projectile.Where(projectile => projectile.active && !existing.Contains(projectile)).ToArray();
        try
        {
            Vector2 start = new(Main.maxTilesX * 8, 200f);
            heart.Center = start;
            caster.Center = start + new Vector2(160f, 0f);
            observer.Center = start - new Vector2(48f, 0f);
            heart.target = observer.whoAmI;
            heart.velocity = Vector2.Zero;
            Main.rand = new Terraria.Utilities.UnifiedRandom(1769);
            int windup = heart.ModNPC is Content.NPCs.Enemies.TribulationCloudling ? 150 : 135;
            for (int frame = 1; frame < windup; frame++) heart.ModNPC.PostAI();
            check(Created().Length == 0, "native heart ranged attack retains its full windup with a nearer observer");
            heart.ModNPC.PostAI();
            var opening = Created();
            check(opening.Length == 1, "native heart ranged attack creates exactly one initial entity");
            Projectile attack = opening.Single();
            if (attack.ModProjectile is TribulationWarningLineProjectile)
            {
                check(attack.Center == caster.Center && attack.ModProjectile.CanDamage() == false,
                    "native cloudling heart marks the caster and starts with a harmless warning");
                for (int frame = 1; frame < TribulationWarningLineProjectile.Lifetime; frame++)
                    attack.Update(attack.whoAmI);
                check(attack.active && attack.timeLeft == 1 && Created().Length == 1,
                    "native cloudling heart warning lasts before releasing a strike");
                attack.Update(attack.whoAmI);
                var strikes = Created();
                check(strikes.Length == 1 && strikes[0].ModProjectile is TribulationLightningProjectile
                    && strikes[0].Center.X == caster.Center.X, "native cloudling heart releases lightning in the caster's column");
                attack = strikes.Single();
            }
            else
            {
                check(attack.ModProjectile is BossSpiritBoltProjectile && attack.velocity.X > 0f && attack.velocity.Y == 0f,
                    "native eclipse heart fires toward the caster rather than the nearer observer");
            }
            AuditPersonalHazardHealthLoss(check, attack, caster);
            var state = caster.GetModPlayer<XianXiaPlayer>();
            int timer = state.tribulationTimer;
            try
            {
                state.tribulationTimer = 0;
                check(attack.active && attack.ModProjectile.CanDamage() == false,
                    "native heart ranged attack is harmless immediately when the trial ends, before its next update");
                AuditPersonalHazardHealthLoss(check, attack, caster, expectCasterDamage: false);
            }
            finally { state.tribulationTimer = timer; }

            if (attack.ModProjectile is TribulationLightningProjectile)
            {
                for (int frame = 0; frame < windup; frame++) heart.ModNPC.PostAI();
                Projectile pending = Created().Single(projectile => projectile.ModProjectile is TribulationWarningLineProjectile);
                for (int frame = 1; frame < TribulationWarningLineProjectile.Lifetime; frame++)
                    pending.Update(pending.whoAmI);
                check(pending.active && pending.timeLeft == 1 && Created().ToHashSet().SetEquals(new[] { attack, pending }),
                    "native second cloudling warning reaches its final frame with no premature strike");
                try
                {
                    state.tribulationTimer = 0;
                    pending.Update(pending.whoAmI);
                    check(!pending.active, "native cloudling warning expires when its trial ends on the final frame");
                    check(Created().SequenceEqual(new[] { attack }), "native expired cloudling warning does not release a strike after its trial ends");
                }
                finally { state.tribulationTimer = timer; }
            }
        }
        finally
        {
            foreach (Projectile projectile in Created()) projectile.active = false;
            (heart.Center, heart.velocity, heart.target, caster.Center, observer.Center, Main.rand) = before;
        }
    }
}
