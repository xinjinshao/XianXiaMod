using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditTrialCompletion(Action<bool,string> check)
    {
        Player original=Main.player[0];int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;
        var clients=(RemoteClient[])Netplay.Clients.Clone();
        int[] freeNpcs=Enumerable.Range(0,Main.maxNPCs).Where(i=>!Main.npc[i].active).ToArray(),freeShots=Enumerable.Range(0,Main.maxProjectiles).Where(i=>!Main.projectile[i].active).ToArray();
        NPC[] oldNpcs=freeNpcs.Select(i=>Main.npc[i]).ToArray();Projectile[] oldShots=freeShots.Select(i=>Main.projectile[i]).ToArray();
        var begin=typeof(XianXiaPlayer).GetMethod("BeginTribulation",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var update=typeof(XianXiaPlayer).GetMethod("UpdateTribulation",BindingFlags.Instance|BindingFlags.NonPublic)!;
        void Clear() {foreach(int i in freeNpcs)Main.npc[i]=new NPC {whoAmI=i};foreach(int i in freeShots)Main.projectile[i]=new Projectile {whoAmI=i};}
        try {
            for(int i=0;i<Netplay.Clients.Length;i++)Netplay.Clients[i]=new RemoteClient {Id=i,Socket=new AuditOutputSocket(),State=0};
            foreach(int netMode in new[] {NetmodeID.SinglePlayer,NetmodeID.Server})
            foreach(var stage in new[] {CultivationStage.Foundation,CultivationStage.NascentSoul,CultivationStage.SpiritSevering,CultivationStage.DaoSevering}) {
                Main.netMode=netMode;Main.myPlayer=Main.maxPlayers;Main.rand=new Terraria.Utilities.UnifiedRandom(323);Clear();
                var actor=new Player {whoAmI=0,active=true,statLife=100};actor.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX*8,400);Main.player[0]=actor;
                var state=actor.GetModPlayer<XianXiaPlayer>();state.cultivationStage=stage;state.ResetEffects();state.spiritualEnergy=0;state.spiritPressure=80;state.tribulationAttempts=2;
                begin.Invoke(state,new object[] {stage});long session=state.TribulationSession;
                int intensity=state.tribulationIntensity;
                check(state.tribulationTimer>1&&session>0&&state.tribulationStage==(int)stage,"native actual trial begin selects stage and positive authority session");
                int interval=state.tribulationKind switch {
                    XianXiaPlayer.TribulationKind.HeartDemon=>Math.Max(90,350-intensity*25),
                    XianXiaPlayer.TribulationKind.HeavenTablet=>Math.Max(60,200-intensity*15),
                    XianXiaPlayer.TribulationKind.DaoSevering=>Math.Max(70,280-intensity*20),
                    _=>Math.Max(38,110-intensity*8)};
                var previousCenter = actor.Center;
                bool topWarning = state.tribulationKind is XianXiaPlayer.TribulationKind.Minor or XianXiaPlayer.TribulationKind.HeavenTablet;
                bool daoFields = state.tribulationKind == XianXiaPlayer.TribulationKind.DaoSevering;
                if (topWarning) actor.Center = new Microsoft.Xna.Framework.Vector2(previousCenter.X, 32f);
                Microsoft.Xna.Framework.Vector2[] expectedDao = null;
                if (daoFields)
                {
                    actor.Center = new Microsoft.Xna.Framework.Vector2(netMode == NetmodeID.SinglePlayer ? 8f : Main.maxTilesX * 16f - 8f, 32f);
                    Main.rand = new Terraria.Utilities.UnifiedRandom(323);
                    var expectedRandom = new Terraria.Utilities.UnifiedRandom(323);
                    var trialPoint = actor.Center;
                    expectedDao = Enumerable.Range(0, 3).Select(_ => new Microsoft.Xna.Framework.Vector2(
                        Math.Clamp(trialPoint.X + expectedRandom.NextFloat(-200f, 200f), 64f, Main.maxTilesX * 16f - 64f),
                        Math.Clamp(trialPoint.Y + expectedRandom.NextFloat(-160f, -80f), 64f, Main.maxTilesY * 16f - 64f)))
                        .Distinct().OrderBy(point => point.X).ToArray();
                }
                try
                {
                    if (state.tribulationKind == XianXiaPlayer.TribulationKind.HeartDemon)
                    {
                        bool leftEdge = netMode == NetmodeID.SinglePlayer;
                        actor.Center = new Microsoft.Xna.Framework.Vector2(leftEdge ? 8f : Main.maxTilesX * 16f - 8f, 8f);
                        var tiles = new List<(int X, int Y, AuditTileSnapshot State)>();
                        try
                        {
                            for (int distance = 1; distance <= 16; distance++)
                            for (int row = 1; row <= 3; row++)
                            {
                                int column = leftEdge ? distance : Main.maxTilesX - 1 - distance;
                                Tile tile = Main.tile[column, row];
                                tiles.Add((column, row, AuditTileSnapshot.Capture(tile)));
                                tile.ClearEverything();
                                tile.TileType = TileID.Stone;
                                tile.HasTile = row == 2;
                            }
                            foreach (bool lava in new[] { false, true })
                            {
                                if (lava)
                                    foreach (var entry in tiles.Where(entry => entry.Y == 2))
                                    {
                                        Tile tile = Main.tile[entry.X, entry.Y];
                                        tile.HasTile = false;
                                        tile.LiquidType = LiquidID.Lava;
                                        tile.LiquidAmount = 255;
                                    }
                                const int seed = 923;
                                Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
                                var expectedRandom = new Terraria.Utilities.UnifiedRandom(seed);
                                for (int attempt = 0; attempt < 12; attempt++)
                                {
                                    expectedRandom.NextFloat(-200f, 200f);
                                    expectedRandom.NextFloat(-200f, -120f);
                                }
                                state.tribulationTimer = interval + 1;
                                update.Invoke(state, null);
                                check(!freeNpcs.Any(i => Main.npc[i].active) && Main.rand.Next() == expectedRandom.Next(),
                                    $"native {(lava ? "lava" : "solid")} top-edge row blocks all twelve heart demon spawn attempts");
                            }
                            foreach (var tile in tiles) Main.tile[tile.X, tile.Y].ClearEverything();
                            state.tribulationTimer = interval + 1;
                            update.Invoke(state, null);
                            var demons = freeNpcs.Select(i => Main.npc[i]).Where(npc => npc.active).ToArray();
                            check(demons.Length == 1 && demons[0].GetGlobalNPC<HeartDemonStats>().IsHeartDemon
                                && demons[0].Hitbox.Left >= 16 && demons[0].Hitbox.Right <= Main.maxTilesX * 16 - 16
                                && demons[0].Hitbox.Top == 16 && !Collision.SolidCollision(demons[0].position, demons[0].width, demons[0].height, true),
                                "native heart demon uses a clear full-body spawn at the world edge and binds to its trial");
                        }
                        finally
                        {
                            foreach (var tile in tiles) tile.State.Restore(Main.tile[tile.X, tile.Y]);
                        }
                    }
                    else { state.tribulationTimer = interval + 1; update.Invoke(state, null); }
                }
                finally
                {
                    if (state.tribulationKind != XianXiaPlayer.TribulationKind.HeartDemon)
                        actor.Center = previousCenter;
                }
                check(state.tribulationTimer==interval&&state.TribulationSession==session&&(freeShots.Any(i=>Main.projectile[i].active)||freeNpcs.Any(i=>Main.npc[i].active)),"native positive trial interval still creates real hazards before terminal tick");
                var fields = freeShots.Select(i => Main.projectile[i]).Where(shot => shot.active && shot.ModProjectile is BossArrayFieldProjectile).ToArray();
                if (state.tribulationKind == XianXiaPlayer.TribulationKind.HeavenTablet)
                    check(fields.Length == 1 && fields[0].Center == new Microsoft.Xna.Framework.Vector2(previousCenter.X, 192f),
                        "native top-edge tablet seal retains the inward field without shifting the other three offsets");
                if (daoFields)
                    check(fields.Select(field => field.Center).OrderBy(point => point.X).SequenceEqual(expectedDao),
                        "native edge dao fields fit their original rolls and do not stack identical clamped positions");
                foreach (Projectile field in fields)
                {
                    field.Update(field.whoAmI);
                    check(field.active && field.timeLeft == BossArrayFieldProjectile.Lifetime - 1 && field.ModProjectile.CanDamage() == false
                        && field.Hitbox.Left >= 16 && field.Hitbox.Right <= Main.maxTilesX * 16
                        && field.Hitbox.Top >= 16 && field.Hitbox.Bottom <= Main.maxTilesY * 16,
                        "native personal field survives its first harmless warning update inside the world");
                }
                var warningSlots = freeShots.Where(i => Main.projectile[i].active && Main.projectile[i].ModProjectile is TribulationWarningLineProjectile).ToArray();
                if (topWarning)
                    check(warningSlots.Length == 1 && Main.projectile[warningSlots[0]].Center.Y == 24f,
                        "native personal trial fits its warning above a top-edge player");
                foreach (int i in warningSlots)
                {
                    Projectile warning = Main.projectile[i];
                    for (int tick = 1; tick < TribulationWarningLineProjectile.Lifetime; tick++)
                        warning.Update(i);
                    check(warning.active && warning.timeLeft == 1 && warning.ModProjectile.CanDamage() == false,
                        "native personal edge warning stays alive and harmless until its final update");
                    warning.Update(i);
                }
                if (topWarning)
                    check(freeShots.Count(i => Main.projectile[i].active
                        && Main.projectile[i].ModProjectile is TribulationLightningProjectile && Main.projectile[i].Center.Y == 48f) == 1,
                        "native personal edge warning releases one strike at the safe top altitude");
                foreach(int i in freeShots.Where(i=>Main.projectile[i].active)) {
                    var shot=Main.projectile[i];if(shot.ModProjectile is BossArrayFieldProjectile)shot.timeLeft=50;
                    check(shot.ModProjectile.CanDamage()==true,"native earlier trial hazards have a genuinely damaging positive control before completion");
                    var spectator = new Player { whoAmI = 1, active = true, statLife = 100, Center = shot.Center };
                    var savedPosition = actor.Center;
                    try
                    {
                        actor.Center = shot.Center;
                        check(shot.ModProjectile.CanHitPlayer(actor) && !shot.ModProjectile.CanHitPlayer(spectator),
                            "native active personal field and strike protect a spectator occupying the same space");
                    }
                    finally { actor.Center = savedPosition; }
                }
                Projectile sampleField = fields.FirstOrDefault();
                Projectile sampleStrike = freeShots.Select(i => Main.projectile[i]).FirstOrDefault(shot => shot.active
                    && shot.ModProjectile is TribulationLightningProjectile);
                if (sampleField != null) AuditPersonalHazardHealthLoss(check, sampleField, actor);
                if (sampleStrike != null) AuditPersonalHazardHealthLoss(check, sampleStrike, actor);
                foreach(int i in freeNpcs.Where(i=>Main.npc[i].active)) {
                    Main.npc[i].target=0;int cooldown=0;check(NPCLoader.CanHitPlayer(Main.npc[i],actor,ref cooldown),"native earlier heart NPC remains damaging before trial completion");
                }
                state.tribulationTimer=1;
                var npcBefore=freeNpcs.Select(i=>(Main.npc[i].active,Main.npc[i].type,Main.npc[i].life,Main.npc[i].position)).ToArray();
                var shotBefore=freeShots.Select(i=>(Main.projectile[i].active,Main.projectile[i].type,Main.projectile[i].timeLeft)).ToArray();
                update.Invoke(state,null);
                check(npcBefore.SequenceEqual(freeNpcs.Select(i=>(Main.npc[i].active,Main.npc[i].type,Main.npc[i].life,Main.npc[i].position)))&&shotBefore.SequenceEqual(freeShots.Select(i=>(Main.projectile[i].active,Main.projectile[i].type,Main.projectile[i].timeLeft))),"native terminal trial tick completes without scheduling a zero-session hazard");
                check(state.tribulationTimer==0&&state.TribulationSession==0&&state.tribulationStage==0&&state.tribulationIntensity==0&&state.tribulationKind==XianXiaPlayer.TribulationKind.None&&state.tribulationAttempts==0,"native trial success clears active state and retry attempts");
                check(state.tribulationComprehension==1&&state.maxSpiritualEnergy==XianXiaPlayer.GetMaxSpiritualEnergy(stage)+5&&state.spiritualEnergy==20+intensity*8&&state.spiritPressure==80-(20+intensity*2)&&!state.CanRetryTribulation(),"native trial success grants exactly one comprehension and intended resource recovery");
                var completed=state.CaptureSnapshot();for(int tick=0;tick<3;tick++)update.Invoke(state,null);
                state.HandleTribulationFailure();
                check(state.CaptureSnapshot().Equals(completed)&&state.tribulationComprehension==1,"native completed trial cannot repeat rewards or acquire failure penalty on later callbacks");
                foreach(int i in freeNpcs.Where(i=>Main.npc[i].active))check(!NPCLoader.PreAI(Main.npc[i])&&!Main.npc[i].active,"native successful heart trial invalidates its earlier spawned heart NPC");
                foreach(int i in freeShots.Where(i=>Main.projectile[i].active)) {
                    var shot=Main.projectile[i];check(shot.ModProjectile.CanDamage()==false,"native successful trial immediately disables its previously released hazard");
                    shot.ModProjectile.AI();check(shot.ModProjectile.CanDamage()==false&&shot.timeLeft<=15,"native successful trial hazard enters bounded harmless cancellation");
                }
                Clear();
                var failed=new Player {whoAmI=0,active=true,statLife=100};failed.Center=actor.Center;Main.player[0]=failed;var failure=failed.GetModPlayer<XianXiaPlayer>();failure.cultivationStage=stage;failure.ResetEffects();failure.spiritPressure=80;
                begin.Invoke(failure,new object[] {stage});int cap=failure.maxSpiritualEnergy;bool sound=true,dust=true;var reason=PlayerDeathReason.ByCustomReason("XianXia trial audit");
                check(failure.PreKill(1000,1,false,ref sound,ref dust,ref reason),"native trial failure hook preserves actual player death decision");
                check(failure.tribulationTimer==0&&failure.TribulationSession==0&&failure.tribulationKind==XianXiaPlayer.TribulationKind.None&&failure.tribulationAttempts==1&&failure.tribulationComprehension==0&&failure.spiritualEnergy==cap/4&&failure.spiritPressure==70&&failure.tribulationWeakness==10800&&failed.HasBuff(BuffID.Weak)&&failed.HasBuff(ModContent.BuffType<global::XianXia.Content.Buffs.SpiritualPressureDisorderBuff>()),"native fatal trial hook applies intended failure recovery and penalties without success credit");
                var ended=failure.CaptureSnapshot();failure.PreKill(1000,1,false,ref sound,ref dust,ref reason);failure.HandleTribulationFailure();
                check(failure.CaptureSnapshot().Equals(ended)&&failure.tribulationComprehension==0,"native repeated death and failure callbacks cannot multiply recovery or attempts");
            }
        } finally {
            for(int i=0;i<freeNpcs.Length;i++)Main.npc[freeNpcs[i]]=oldNpcs[i];for(int i=0;i<freeShots.Length;i++)Main.projectile[freeShots[i]]=oldShots[i];
            Main.player[0]=original;Main.netMode=mode;Main.myPlayer=local;Main.rand=random;clients.CopyTo(Netplay.Clients,0);
        }
        check(ReferenceEquals(Main.player[0],original)&&freeNpcs.Select(i=>Main.npc[i]).SequenceEqual(oldNpcs)&&freeShots.Select(i=>Main.projectile[i]).SequenceEqual(oldShots),"native trial terminal audit restores all borrowed entity slots");
    }

    private static void AuditPersonalHazardHealthLoss(Action<bool, string> check, Projectile hazard, Player caster,
        bool expectCasterDamage = true)
    {
        int slot = Enumerable.Range(0, Main.maxProjectiles).First(i => !Main.projectile[i].active);
        Projectile savedProjectile = Main.projectile[slot];
        int townSlot = Enumerable.Range(0, Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC savedNpc = Main.npc[townSlot];
        Player savedSpectator = Main.player[1];
        var spectator = new Player { whoAmI = 1, active = true, Center = hazard.Center };
        var previousPlayer = (caster.statDefense, caster.endurance, caster.statLife, caster.statLifeMax2,
            caster.Center, caster.velocity, caster.immune, caster.immuneTime);
        var engine = (Main.netMode, Main.myPlayer, Main.rand, Main.combatText, hazard.owner, hazard.penetrate);
        int[] previousCooldowns = (int[])caster.hurtCooldowns.Clone();
        int[] previousBuffs = (int[])caster.buffType.Clone(), previousBuffTimes = (int[])caster.buffTime.Clone();
        int debuff = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
        void Prepare(Player player)
        {
            player.Center = hazard.Center;
            player.velocity = Vector2.Zero;
            player.statDefense = Player.DefenseStat.Default;
            player.endurance = 0f;
            player.statLife = player.statLifeMax2 = 10000;
            player.immune = false;
            player.immuneTime = 0;
            Array.Clear(player.hurtCooldowns);
        }
        try
        {
            Main.player[1] = spectator;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.rand = new Terraria.Utilities.UnifiedRandom(1769);
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            Prepare(spectator);
            Prepare(caster);
            Main.myPlayer = hazard.owner = spectator.whoAmI;
            hazard.penetrate = -1;
            var townNpc = new NPC { whoAmI = townSlot };
            townNpc.SetDefaults(NPCID.Guide);
            townNpc.active = true;
            townNpc.Center = hazard.Center;
            Main.npc[townSlot] = townNpc;
            int townHealth = townNpc.life;
            check(hazard.ModProjectile.CanHitNPC(townNpc) == false,
                "native personal projectile explicitly excludes co-located town NPCs from collision damage");
            hazard.Damage();
            check(townNpc.active && townNpc.life == townHealth,
                "native personal projectile leaves the overlapping Guide at full health");
            check(spectator.statLife == 10000 && !spectator.HasBuff(debuff),
                "native personal hazard does not harm or debuff the local spectator at the attack center");
            Main.projectile[slot] = new Projectile { whoAmI = slot };
            int controlIndex = Projectile.NewProjectile(new EntitySource_Misc("XianXiaSpectatorDamageControl"),
                hazard.Center, Vector2.Zero, hazard.type, hazard.damage, 0f, spectator.whoAmI);
            check(controlIndex == slot, "native spectator damage control occupies the tracked free projectile slot");
            Projectile control = Main.projectile[controlIndex];
            control.timeLeft = hazard.timeLeft;
            control.penetrate = -1;
            check(control.ModProjectile.CanHitNPC(townNpc) == null, "native unbound projectile delegates NPC collision to the engine");
            control.Damage();
            check(townNpc.active && townNpc.life < townHealth,
                "native same-type unbound projectile can damage the Guide in the same space");
            townNpc.active = false;
            check(spectator.statLife < 10000 && spectator.HasBuff(debuff),
                "native same-type unbound damage control can hurt the local spectator");
            Main.myPlayer = hazard.owner = caster.whoAmI;
            hazard.Damage();
            if (expectCasterDamage)
                check(caster.statLife < 10000 && caster.HasBuff(debuff),
                    "native bound hazard still damages and debuffs its co-located caster");
            else
                check(caster.statLife == 10000 && !caster.HasBuff(debuff),
                    "native remnant hazard cannot damage or debuff its co-located caster after the trial ends");
        }
        finally
        {
            Main.projectile[slot] = savedProjectile;
            Main.npc[townSlot] = savedNpc;
            Main.player[1] = savedSpectator;
            (caster.statDefense, caster.endurance, caster.statLife, caster.statLifeMax2,
                caster.Center, caster.velocity, caster.immune, caster.immuneTime) = previousPlayer;
            (Main.netMode, Main.myPlayer, Main.rand, Main.combatText, hazard.owner, hazard.penetrate) = engine;
            previousCooldowns.CopyTo(caster.hurtCooldowns, 0);
            previousBuffs.CopyTo(caster.buffType, 0);
            previousBuffTimes.CopyTo(caster.buffTime, 0);
        }
    }
}
