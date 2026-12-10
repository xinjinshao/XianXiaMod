using Microsoft.Xna.Framework;using Terraria;using Terraria.ID;using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Projectiles;
byte[] CorePayload(byte[] prefix){using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);writer.Write(prefix);writer.Write(1L);writer.Write((byte)3);writer.Write((short)0);writer.Write((byte)15);for(int index=0;index<4;index++)writer.Write((short)-1);return stream.ToArray();}
int checks=0;void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
BlackFurnaceIronGolem Setup(int count=0){XianXia.Common.Systems.DownedBossSystem.ChosenRoute=0;Main.netMode=NetmodeID.Server;Main.player=[new(){Center=new(100,0)},new(){Center=new(200,0)}];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i}).ToArray();Main.rand=new();NPC.Calls=0;NPC.FailureResult=int.MinValue;Projectile.FailureResult=int.MinValue;var boss=new BlackFurnaceIronGolem();boss.NPC=Main.npc[0];boss.NPC.active=true;boss.NPC.type=9;for(int index=1;index<=count;index++){Main.npc[index].active=true;Main.npc[index].type=7;}return boss;}
BlackFurnaceIronGolem ShardSetup(int count=0){var shardBoss=Setup(count);shardBoss.NPC.Center=new(1000,1000);Main.player[0].Center=new(1100,1000);Main.player[1].Center=new(1200,1000);foreach(var shard in Main.npc.Skip(1).Take(count))shard.Center=new(1000,1000);Collision.SpawnBlocked=Collision.SpawnLava=false;Collision.BlockedSamples=0;return shardBoss;}
foreach(int initial in new[]{0,1,2,3,4,5,6,7,10}){var boss=ShardSetup(initial);boss.SpawnShardAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==initial+Math.Max(0,Math.Min(2,6-initial)),"Per-pattern batch respects nearby cap");Check(NPC.Calls==Math.Max(0,Math.Min(2,6-initial)),"Cap prevents even attempted spawn");foreach(var created in Main.ActiveNPCs.Where(n=>n.type==7&&n.netUpdate))Check(created.target==boss.NPC.target&&created.ai[0]==0,"New shard retains parent slot and target and is synchronized");}
var repeated=ShardSetup();for(int wave=0;wave<100;wave++){repeated.SpawnShardAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)<=6,"Long fight never exceeds six nearby shards");}Check(NPC.Calls==6,"Repeated full waves do not call spawner");Main.npc[1].active=false;Main.npc[2].active=false;repeated.SpawnShardAdds();Check(NPC.Calls==8&&Main.ActiveNPCs.Count(n=>n.type==7)==6,"Dead shard slots permit bounded replenishment");
foreach (int kind in new[] { 0, 1, 2 })
{
    var furnace = Setup();
    Main.netMode = NetmodeID.MultiplayerClient;
    var cloud = new TribulationCloudAvatar { NPC = furnace.NPC };
    var jiao = new ThunderMarshJiao { NPC = furnace.NPC };
    int warning = kind == 0 ? BlackFurnaceIronGolem.ChargeWarningTicks
        : kind == 1 ? TribulationCloudAvatar.ChargeWarningTicks : ThunderMarshJiao.ChargeWarningTicks;
    int dash = kind == 0 ? BlackFurnaceIronGolem.ChargeDashTicks
        : kind == 1 ? TribulationCloudAvatar.ChargeDashTicks : ThunderMarshJiao.ChargeDashTicks;
    var boss = kind == 0 ? (Terraria.ModLoader.ModNPC)furnace : kind == 1 ? cloud : jiao;
    int cooldown = 0;
    foreach (int snapshot in new[] { -1, -(warning + dash + 1), 0 })
    {
        boss.NPC.ai[1] = -(warning + dash);
        if (kind == 0) furnace.UpdateFurnaceCharge(Main.player[0], true);
        else if (kind == 1) cloud.UpdateCloudCharge(Main.player[0], true);
        else jiao.UpdateJiaoCharge(Main.player[0], 240);
        Check(boss.CanHitPlayer(Main.player[0], ref cooldown), "Client keeps contact on the last active dash frame");
        boss.NPC.ai[1] = snapshot;
        Check(!boss.CanHitPlayer(Main.player[0], ref cooldown), "Client snapshot disables stale dash contact before AI");
        if (kind == 2)
            Check(!jiao.DiveContactEnabled, "Jiao snapshot also disables contact on linked segments");
    }
}
var stationaryCharge = Setup();
stationaryCharge.NPC.ai[1] = 179;
stationaryCharge.NPC.velocity = new Vector2(0f, 8f);
Vector2 chargeOrigin = stationaryCharge.NPC.Center;
for (int frame = 0; frame < BlackFurnaceIronGolem.ChargeWarningTicks; frame++) {
    stationaryCharge.UpdateFurnaceCharge(Main.player[0], true);
    stationaryCharge.NPC.Center += stationaryCharge.NPC.velocity;
    Check(stationaryCharge.NPC.Center == chargeOrigin, "Furnace warning holds the original corridor position");
}
for (int frame = 0; frame < BlackFurnaceIronGolem.ChargeDashTicks; frame++) {
    stationaryCharge.UpdateFurnaceCharge(Main.player[0], true);
    stationaryCharge.NPC.Center += stationaryCharge.NPC.velocity;
}
Check(stationaryCharge.NPC.Center == chargeOrigin + new Vector2(14f * BlackFurnaceIronGolem.ChargeDashTicks, 0f),
    "Furnace dash travels the warned distance");
stationaryCharge.UpdateFurnaceCharge(Main.player[0], true);
Check(stationaryCharge.NPC.velocity == Vector2.Zero && stationaryCharge.ArmorExposed,
    "Furnace recovery stops movement on the first armor exposure frame");
foreach(float distance in new[]{1599f,1600f,1601f}){var boss=ShardSetup(6);Main.npc[6].Center=boss.NPC.Center+new Vector2(distance,0);boss.SpawnShardAdds();Check(NPC.Calls==(distance<=1600?0:1),"Exact arena boundary counts natural shards");}
var unrelated=ShardSetup(6);foreach(var npc in Main.npc.Skip(1).Take(6))npc.type=8;unrelated.SpawnShardAdds();Check(NPC.Calls==2,"Other enemy types do not fill shard cap");
var expired=ShardSetup(6);Main.npc[1].life=0;expired.SpawnShardAdds();Check(NPC.Calls==1,"Active zero-life shard does not consume combat quota");
foreach(int failure in new[]{-1,Main.maxNPCs,int.MaxValue}){var boss=ShardSetup();NPC.FailureResult=failure;boss.SpawnShardAdds();Check(NPC.Calls==1&&Main.ActiveNPCs.Count()==1,"Failed creation stops batch without indexing sentinel");}
var full=ShardSetup();foreach(var npc in Main.npc.Skip(1)){npc.active=true;npc.type=8;}full.SpawnShardAdds();Check(NPC.Calls==1,"Full NPC table stops safely");
var wrong=ShardSetup();Main.npc[1].active=true;Main.npc[1].type=8;NPC.FailureResult=1;wrong.SpawnShardAdds();Check(NPC.Calls==1&&!Main.npc[1].netUpdate,"Returned unrelated NPC cannot receive shard synchronization");
foreach(Action<BlackFurnaceIronGolem> invalidate in new Action<BlackFurnaceIronGolem>[] {b=>Main.netMode=NetmodeID.MultiplayerClient,b=>b.NPC.active=false,b=>b.NPC.life=0,b=>b.NPC.target=-1,b=>Main.player[0].dead=true,b=>Main.player[0].active=false,b=>Main.player[0].Center=new(5000,0),b=>b.NPC.Center=new(float.NaN,0)}){var boss=ShardSetup();invalidate(boss);boss.SpawnShardAdds();Check(NPC.Calls==0&&Main.rand.Calls==0,"Invalid battle/client produces no summons or spawn RNG");}
var charging=Setup();charging.NPC.ai[1]=179;Check(charging.UpdateFurnaceCharge(Main.player[0],true)&&charging.NPC.netUpdate,"furnace begins synchronized charge warning");float locked=charging.NPC.ai[3];Main.player[0].Center=new(0,100);for(int tick=1;tick<40;tick++)charging.UpdateFurnaceCharge(Main.player[0],true);Check(charging.NPC.ai[3]==locked&&charging.NPC.velocity.X==0,"warning locks aim and avoids rushing");charging.UpdateFurnaceCharge(Main.player[0],true);Check(charging.NPC.velocity.X==14&&charging.NPC.velocity.Y==0,"dash follows locked direction despite player movement");for(int tick=1;tick<24;tick++)charging.UpdateFurnaceCharge(Main.player[0],true);charging.UpdateFurnaceCharge(Main.player[0],true);Check(charging.NPC.velocity.X<14,"dash enters recovery after twenty-four ticks");for(int tick=1;tick<40;tick++)charging.UpdateFurnaceCharge(Main.player[0],true);Check(charging.NPC.ai[1]==0&&charging.NPC.ai[0]==0&&charging.NPC.ai[2]==0,"recovery resets attack cooldowns");var clientCharge=Setup();Main.netMode=1;clientCharge.NPC.ai[1]=179;Check(!clientCharge.UpdateFurnaceCharge(Main.player[0],true)&&clientCharge.NPC.ai[1]==179,"client cannot begin charge");clientCharge.NPC.ai[1]=-41;Check(clientCharge.UpdateFurnaceCharge(Main.player[0],true)&&clientCharge.NPC.ai[1]==-41,"client follows synchronized phase without advancing it");
foreach(int mode in new[]{0,1,2})foreach(float bad in new[]{float.NaN,float.PositiveInfinity,-105f,181f}){var malformed=Setup();Main.netMode=mode;malformed.NPC.ai[1]=bad;Check(malformed.UpdateFurnaceCharge(Main.player[0],true),"bad charge state blocks normal attack frame");Check(malformed.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"bad charge state stops movement");Check(mode==1||malformed.NPC.ai[1]==0,"authority repairs bad charge state");}
var drawn=Setup();drawn.NPC.ai[1]=-10;var batch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;drawn.PreDraw(batch,new(0,0),default);Check(batch.Calls==0,"dedicated charge skips corridor graphics");Main.dedServ=false;drawn.PreDraw(batch,new(0,0),default);Check(batch.Calls==3&&batch.LastScale.X==432,"charge warning corridor covers dash distance plus hitbox");drawn.NPC.ai[1]=-41;drawn.PreDraw(batch,new(0,0),default);Check(batch.Calls==3,"charge corridor only during warning");
foreach(int phase in new[]{-10,-41,-70})foreach(bool replace in new[]{false,true}){var switching=Setup();switching.NPC.ai[1]=179;switching.UpdateFurnaceCharge(Main.player[0],true);switching.NPC.ai[1]=phase;switching.NPC.netUpdate=false;if(replace)Main.player[0]=new(){Center=new(100,0)};else switching.NPC.target=1;Check(switching.UpdateFurnaceCharge(Main.player[switching.NPC.target],true),"furnace consumes retarget cancellation frame");Check(switching.NPC.ai[1]==0&&switching.NPC.ai[0]==0&&switching.NPC.ai[2]==0,"retarget clears charge and attack timers");Check(switching.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero&&switching.NPC.netUpdate,"retarget stops and synchronizes charge");switching.UpdateFurnaceCharge(Main.player[switching.NPC.target],true);Check(switching.NPC.ai[1]==1,"retarget restarts full warning cooldown");}
foreach (int elapsed in new[] { 2, BlackFurnaceIronGolem.ChargeWarningTicks + 1 })
{
    var displaced = Setup();
    int displacedCooldown = 0;
    displaced.NPC.ai[1] = 179f;
    displaced.UpdateFurnaceCharge(Main.player[0], true);
    displaced.NPC.ai[1] = -elapsed;
    displaced.NPC.Center += new Vector2(0f, 48f);
    displaced.NPC.netUpdate = false;
    Check(displaced.UpdateFurnaceCharge(Main.player[0], true) && displaced.NPC.ai[1] == 0f
        && displaced.NPC.velocity == Vector2.Zero && displaced.NPC.netUpdate && !displaced.ArmorExposed
        && !displaced.CanHitPlayer(Main.player[0], ref displacedCooldown),
        "Displaced furnace cancels warning or release without contact or armor exposure");
    Check(!displaced.UpdateFurnaceCharge(Main.player[0], true) && displaced.NPC.ai[1] == 1f,
        "Displaced furnace restarts full cooldown");
}
var contactBoss=Setup();int slot=0;contactBoss.NPC.ai[1]=179;for(int frame=1;frame<=104;frame++){contactBoss.UpdateFurnaceCharge(Main.player[0],true);Check(contactBoss.CanHitPlayer(Main.player[0],ref slot)==(frame>40&&frame<=64),"furnace contact matches exact charge frame "+frame);}contactBoss.UpdateFurnaceCharge(Main.player[0],true);Check(contactBoss.CanHitPlayer(Main.player[0],ref slot),"normal contact returns after full recovery");Collision.Blocked=true;Check(!contactBoss.CanHitPlayer(Main.player[0],ref slot),"furnace wall blocks contact");Collision.Blocked=false;Main.player[1].Center=new(float.NaN,0);Check(!contactBoss.CanHitPlayer(Main.player[1],ref slot),"furnace cannot hit nonfinite secondary player");
foreach (bool moonRing in new[] { true, false })
foreach (int sign in new[] { -1, 1 })
{
    Setup();
    Projectile.Shots.Clear();
    Projectile.Positions.Clear();
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Player actor = Main.player[0];
    actor.Center = sign < 0 ? new Vector2(48f, 48f) : world - new Vector2(48f, 48f);
    actor.velocity = new Vector2(40f, 40f) * sign;
    Main.npc[0].Center = actor.Center - new Vector2(30f, 0f);
    if (moonRing)
    {
        var moon = new MoonboneImmortal { NPC = Main.npc[0] };
        moon.NPC.ai[2] = 165f;
        for (int tick = 0; tick < MoonboneImmortal.RingWarningTicks; tick++)
            moon.UpdateMoonRing(actor, true, false);
    }
    else
    {
        var star = new AbyssalStarWomb { NPC = Main.npc[0] };
        star.ReleaseCompressionField(actor, 18);
    }
    Vector2 expected = sign < 0 ? new Vector2(64f, 64f) : world - new Vector2(64f, 64f);
    var fieldPositions = Projectile.Shots.Zip(Projectile.Positions).Where(shot => shot.First.Type == 2).Select(shot => shot.Second);
    Check(fieldPositions.SequenceEqual(new[] { expected }), "Predicted array stays within the inset world corner");
}
Check(!BossArrayFieldProjectile.TryFitCenter(new Vector2(float.NaN, 80f), out _), "Array placement rejects a nonfinite center");
int savedWorldWidth = Main.maxTilesX;
try
{
    Main.maxTilesX = 7;
    Check(!BossArrayFieldProjectile.TryFitCenter(new Vector2(80f, 80f), out _), "Array placement rejects a world too small for its inset");
}
finally { Main.maxTilesX = savedWorldWidth; }
foreach (bool useMoon in new[] { true, false })
foreach (var (velocity, expectedOffset) in new[] {
    (new Vector2(2f, 3f), new Vector2(36f, 54f)),
    (new Vector2(50f, 0f), new Vector2(320f, 0f)),
    (new Vector2(float.MaxValue, 0f), Vector2.Zero) })
{
    Setup();
    Projectile.Shots.Clear();
    Projectile.Positions.Clear();
    var target = Main.player[0];
    target.Center = new(100f, 100f);
    target.velocity = velocity;
    if (useMoon)
    {
        var moon = new MoonboneImmortal { NPC = Main.npc[0] };
        moon.NPC.ai[2] = 165f;
        for (int frame = 0; frame < MoonboneImmortal.RingWarningTicks; frame++)
            moon.UpdateMoonRing(target, true, false);
    }
    else
    {
        var star = new AbyssalStarWomb { NPC = Main.npc[0] };
        star.NPC.ai[2] = 180f;
        for (int frame = 0; frame < AbyssalStarWomb.RingWarningTicks; frame++)
            star.UpdateStarRing(target, true, false);
    }
    var positions = Projectile.Shots.Zip(Projectile.Positions).Where(shot => shot.First.Type == 2).Select(shot => shot.Second);
    Check(positions.SequenceEqual(new[] { target.Center + expectedOffset }),
        "Ring companion field places ordinary, capped and overflowing predictions at the expected point");
}
foreach (bool useMoon in new[] { true, false })
foreach (int remaining in new[] { 18, 1 })
foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server })
{
    Setup();
    Main.netMode = mode;
    Projectile.Shots.Clear();
    var moon = new MoonboneImmortal { NPC = Main.npc[0] };
    var star = new AbyssalStarWomb { NPC = Main.npc[0] };
    Terraria.ModLoader.ModNPC boss = useMoon ? moon : star;
    bool UpdateRing() => useMoon ? moon.UpdateMoonRing(Main.player[0], true, true) : star.UpdateStarRing(Main.player[0], true, true);
    boss.NPC.ai[2] = useMoon ? 105f : 120f;
    UpdateRing();
    boss.NPC.ai[1] = remaining;
    boss.NPC.Center += new Vector2(0f, 48f);
    boss.NPC.netUpdate = false;
    int cooldown = 0;
    Check(UpdateRing() && boss.NPC.ai.All(value => value == 0f) && boss.NPC.netUpdate
        && boss.NPC.velocity == Vector2.Zero && Projectile.Shots.Count == 0 && NPC.Calls == 0
        && !boss.CanHitPlayer(Main.player[0], ref cooldown),
        "Moved ring origin cancels the telegraphed volley, field and summons without contact");
    Check(!UpdateRing() && boss.NPC.ai[2] == 1f, "Moved ring origin restarts full cooldown");
}
foreach(int spokes in new[]{6,8,12}){Setup();Projectile.Shots.Clear();var moon=new MoonboneImmortal();moon.NPC=Main.npc[0];moon.NPC.ai[2]=(spokes==12?150:spokes==8?210:270)-45;moon.UpdateMoonRing(Main.player[0],spokes>=8,spokes==12);float aim=moon.NPC.ai[3];Main.player[0].Center=new(0,100);for(int tick=1;tick<44;tick++)moon.UpdateMoonRing(Main.player[0],spokes>=8,spokes==12);Check(Projectile.Shots.Count==0,"moon ring waits full warning");moon.UpdateMoonRing(Main.player[0],spokes>=8,spokes==12);Check(Projectile.Shots.Count(s=>s.Type==1)==spokes-1,"moon ring leaves one empty spoke");Check(moon.NPC.ai[3]==aim&&moon.NPC.ai[2]==-30,"moon locks safe direction then recovers");for(int tick=0;tick<30;tick++)moon.UpdateMoonRing(Main.player[0],spokes>=8,spokes==12);Check(moon.NPC.ai[2]==0,"moon recovery lasts thirty ticks");}
Setup();Projectile.Shots.Clear();var moonClient=new MoonboneImmortal();moonClient.NPC=Main.npc[0];moonClient.NPC.ai[1]=20;moonClient.NPC.ai[2]=225;Main.netMode=1;moonClient.UpdateMoonRing(Main.player[0],false,false);Check(moonClient.NPC.ai[1]==20&&Projectile.Shots.Count==0,"moon client cannot advance warning or fire");var moonBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;moonClient.PreDraw(moonBatch,new(0,0),default);Check(moonBatch.Calls==0,"moon dedicated warning avoids graphics");Main.dedServ=false;moonClient.PreDraw(moonBatch,new(0,0),default);Check(moonBatch.Calls==2,"moon opening has two visible boundaries");
Setup();
Projectile.Shots.Clear();
Projectile.Positions.Clear();
var crossingMoon = new MoonboneImmortal { NPC = Main.npc[0] };
crossingMoon.NPC.ai[2] = 225;
crossingMoon.NPC.velocity = new Vector2(0f, 8f);
Vector2 ringOrigin = crossingMoon.NPC.Center;
crossingMoon.UpdateMoonRing(Main.player[0], false, false);
crossingMoon.NPC.Center += crossingMoon.NPC.velocity;
for (int tick = 1; tick < 44; tick++) {
    crossingMoon.UpdateMoonRing(Main.player[0], true, true);
    crossingMoon.NPC.Center += crossingMoon.NPC.velocity;
}
Check(Projectile.Shots.Count == 0 && crossingMoon.NPC.Center == ringOrigin && crossingMoon.NPC.ai[2] == 225,
    "Moon warning keeps its origin and original phase through a health threshold");
crossingMoon.UpdateMoonRing(Main.player[0], true, true);
Check(Projectile.Shots.Count == 5 && Projectile.Shots.All(shot => shot.Type == 1)
    && Projectile.Positions.All(position => position == ringOrigin),
    "Moon phase transition releases only the warned five bolts from the warned origin");
foreach(int mode in new[]{0,1,2})foreach(int channel in new[]{1,2})foreach(float bad in new[]{float.NaN,float.PositiveInfinity,-31f,271f,0.5f}){Setup();Projectile.Shots.Clear();var badMoon=new MoonboneImmortal();badMoon.NPC=Main.npc[0];badMoon.NPC.ai[channel]=bad;Main.netMode=mode;Check(badMoon.UpdateMoonRing(Main.player[0],false,false),"bad moon state consumes frame");int hitSlot=0;Check(!badMoon.CanHitPlayer(Main.player[0],ref hitSlot)&&Projectile.Shots.Count==0,"bad moon state harmless and cannot fire");Check(mode==1||badMoon.NPC.ai[1]==0&&badMoon.NPC.ai[2]==0,"authority repairs moon timers");}
Setup();var contactMoon=new MoonboneImmortal();contactMoon.NPC=Main.npc[0];contactMoon.NPC.ai[2]=225;int moonSlot=0;for(int frame=1;frame<=75;frame++){contactMoon.UpdateMoonRing(Main.player[0],false,false);Check(!contactMoon.CanHitPlayer(Main.player[0],ref moonSlot),"moon warning and complete recovery harmless "+frame);}contactMoon.UpdateMoonRing(Main.player[0],false,false);Check(contactMoon.CanHitPlayer(Main.player[0],ref moonSlot),"moon normal contact resumes after recovery");Collision.Blocked=true;Check(!contactMoon.CanHitPlayer(Main.player[0],ref moonSlot),"moon wall prevents contact");Collision.Blocked=false;
foreach(int failure in new[]{-1,Main.maxNPCs,int.MaxValue,0}){Setup();var quotaMoon=new MoonboneImmortal();quotaMoon.NPC=Main.npc[0];NPC.FailureResult=failure;quotaMoon.SpawnMoonAdds();Check(NPC.Calls==1,"moon failed creation stops batch");NPC.FailureResult=int.MinValue;quotaMoon.SpawnMoonAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==2,"moon retries complete quota after failure");int createdCalls=NPC.Calls;foreach(var add in Main.ActiveNPCs.Where(n=>n.type==7)){Check(add.target==quotaMoon.NPC.target&&add.netUpdate,"moon add inherits synchronized target");add.active=false;}quotaMoon.SpawnMoonAdds();Check(NPC.Calls==createdCalls,"moon killed adds never replenish quota");}
Setup();var partialMoon=new MoonboneImmortal();partialMoon.NPC=Main.npc[0];foreach(var occupied in Main.npc.Skip(2)){occupied.active=true;occupied.type=8;}partialMoon.SpawnMoonAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==1,"moon partial creation counts one successful add");Main.npc[2].active=false;partialMoon.SpawnMoonAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==2,"moon retry fills only missing add");foreach(Action<MoonboneImmortal> invalidate in new Action<MoonboneImmortal>[] {m=>Main.netMode=1,m=>m.NPC.active=false,m=>Main.player[0].dead=true,m=>m.NPC.target=255}){Setup();var deniedMoon=new MoonboneImmortal();deniedMoon.NPC=Main.npc[0];invalidate(deniedMoon);deniedMoon.SpawnMoonAdds();Check(NPC.Calls==0&&Main.rand.Calls==0,"invalid moon battle or client cannot summon");}
foreach(int mode in new[]{0,2})foreach(bool recovery in new[]{false,true})foreach(bool replaceObject in new[]{false,true}) {
 Setup();Projectile.Shots.Clear();var switchingMoon=new MoonboneImmortal{NPC=Main.npc[0]};Main.netMode=mode;switchingMoon.NPC.ai[2]=225;
 switchingMoon.UpdateMoonRing(Main.player[0],false,false);
 if(recovery)for(int frame=1;frame<45;frame++)switchingMoon.UpdateMoonRing(Main.player[0],false,false);
 int shots=Projectile.Shots.Count;if(replaceObject)Main.player[0]=new(){Center=new(0,200)};else {switchingMoon.NPC.target=1;Main.player[1].Center=new(0,200);}
 switchingMoon.NPC.netUpdate=false;switchingMoon.NPC.velocity=new(5,5);
 Check(switchingMoon.UpdateMoonRing(Main.player[switchingMoon.NPC.target],false,false),"Moon target change consumes cancellation frame");
 Check(switchingMoon.NPC.ai.All(v=>v==0)&&switchingMoon.NPC.netUpdate&&switchingMoon.NPC.velocity.X==0&&switchingMoon.NPC.velocity.Y==0,"Moon changed target resets locks stops movement and synchronizes");
 int cancelSlot=0;Check(!switchingMoon.CanHitPlayer(Main.player[switchingMoon.NPC.target],ref cancelSlot)&&Projectile.Shots.Count==shots,"Moon cancellation frame has no contact or additional ring");
 for(int frame=0;frame<225;frame++)switchingMoon.UpdateMoonRing(Main.player[switchingMoon.NPC.target],false,false);
 Check(switchingMoon.NPC.ai[1]==0&&Projectile.Shots.Count==shots,"Moon replacement target gets full normal interval before new warning");
 for(int frame=0;frame<44;frame++)switchingMoon.UpdateMoonRing(Main.player[switchingMoon.NPC.target],false,false);
 Check(switchingMoon.NPC.ai[1]==1&&Projectile.Shots.Count==shots,"Moon replacement target gets complete forty-five tick warning");
 Check(Math.Abs(switchingMoon.NPC.ai[3]-MathF.PI/2)<.0001f,"Moon restarted warning locks replacement position instead of stale direction");
 switchingMoon.UpdateMoonRing(Main.player[switchingMoon.NPC.target],false,false);Check(Projectile.Shots.Count==shots+5,"Moon new target ring only releases after full restart and warning");
}
foreach(bool recovery in new[]{false,true}) {
 Setup();Projectile.Shots.Clear();var waitingMoon=new MoonboneImmortal{NPC=Main.npc[0]};waitingMoon.NPC.ai[2]=225;waitingMoon.UpdateMoonRing(Main.player[0],false,false);
 if(recovery)for(int frame=1;frame<45;frame++)waitingMoon.UpdateMoonRing(Main.player[0],false,false);
 float[] before=waitingMoon.NPC.ai.ToArray();int shots=Projectile.Shots.Count;Main.netMode=1;waitingMoon.NPC.target=1;waitingMoon.NPC.netUpdate=false;
 waitingMoon.UpdateMoonRing(Main.player[1],false,false);
 Check(waitingMoon.NPC.ai.SequenceEqual(before)&&!waitingMoon.NPC.netUpdate&&Projectile.Shots.Count==shots,"Moon client waits for authority cancellation instead of restarting timers");
}
foreach((int life,int spokes) in new[]{(100,6),(70,6),(69,8),(60,8),(35,8),(34,12),(30,12),(1,12)}) {
 Setup();Main.dedServ=false;var visualMoon=new MoonboneImmortal{NPC=Main.npc[0]};visualMoon.NPC.life=life;visualMoon.NPC.lifeMax=100;
 visualMoon.NPC.ai[2]=(spokes==12?150:spokes==8?210:270)-MoonboneImmortal.RingWarningTicks;
 visualMoon.UpdateMoonRing(Main.player[0], life < 70, life < 35);
 visualMoon.NPC.life = 1;
 var visualBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();visualMoon.PreDraw(visualBatch,new(0,0),default);
 Check(visualBatch.Calls==2&&Math.Abs(visualBatch.LastAngle-MathF.PI/spokes)<.0001f,"Moon safe-gap drawing keeps the phase announced before the health change");
}
foreach(int cloudMode in new[]{0,2}) {
 Setup();Main.netMode=cloudMode;var cloud=new TribulationCloudAvatar{NPC=Main.npc[0]};cloud.NPC.target=1;
 cloud.SpawnCloudAdd();var add=Main.npc[1];
 Check(NPC.Calls==1&&add.active&&add.type==7&&add.ai[0]==0&&add.target==1&&add.netUpdate,"Cloud add inherits parent and synchronized battle target");
 for(int wave=0;wave<20;wave++)cloud.SpawnCloudAdd();
 Check(NPC.Calls==1,"Cloud repeated patterns cannot exceed one successful creation");add.active=false;cloud.SpawnCloudAdd();Check(NPC.Calls==1,"Killed cloud add does not replenish quota");
 foreach(int failure in new[]{-1,Main.maxNPCs,int.MaxValue,0}) {
  Setup();Main.netMode=cloudMode;var retryCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};NPC.FailureResult=failure;retryCloud.SpawnCloudAdd();
  Check(NPC.Calls==1&&Main.ActiveNPCs.Count()==1,"Cloud invalid creation result consumes no successful quota");NPC.FailureResult=int.MinValue;retryCloud.SpawnCloudAdd();
  Check(NPC.Calls==2&&Main.ActiveNPCs.Count(n=>n.type==7)==1,"Cloud next pattern retries missing add once");retryCloud.SpawnCloudAdd();Check(NPC.Calls==2,"Cloud successful retry closes quota");
 }
 foreach(int badReturned in new[]{0,1,2,3}) {
  Setup();Main.netMode=cloudMode;var wrongCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};Main.npc[1]=badReturned==0?null:new NPC{active=badReturned!=1,life=badReturned==2?0:100,type=badReturned==3?8:7};NPC.FailureResult=1;wrongCloud.SpawnCloudAdd();
  Check(Main.npc[1]==null||!Main.npc[1].netUpdate,"Cloud rejects null/inactive/dead/wrong-type returned NPC without marking it");Main.npc[1]=new NPC{whoAmI=1};NPC.FailureResult=int.MinValue;wrongCloud.SpawnCloudAdd();Check(NPC.Calls==2&&Main.npc[1].netUpdate,"Malformed returned NPC does not consume cloud quota");
 }
 Setup();Main.netMode=cloudMode;var fullCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};foreach(var occupied in Main.npc.Skip(1)){occupied.active=true;occupied.type=8;}fullCloud.SpawnCloudAdd();Check(NPC.Calls==1,"Full NPC table safely discards cloud attempt");Main.npc[1].active=false;fullCloud.SpawnCloudAdd();Check(NPC.Calls==2&&Main.npc[1].type==7,"Freed NPC capacity allows next cloud pattern to complete quota");
}
foreach(Action<TribulationCloudAvatar> invalidate in new Action<TribulationCloudAvatar>[] {c=>Main.netMode=1,c=>c.NPC.active=false,c=>c.NPC.life=0,c=>c.NPC.target=-1,c=>c.NPC.target=Main.maxPlayers,c=>Main.player[0].dead=true,c=>Main.player[0].active=false,c=>Main.player[0].Center=new(5000,0),c=>c.NPC.Center=new(float.NaN,0)}) {
 Setup();var deniedCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};invalidate(deniedCloud);deniedCloud.SpawnCloudAdd();Check(NPC.Calls==0,"Invalid cloud battle/client does not attempt a summon");
}
foreach(int mode in new[]{0,2}) {
 Setup();Main.netMode=mode;var cloudCharge=new TribulationCloudAvatar{NPC=Main.npc[0]};int cooldown=0;
 for(int tick=1;tick<210;tick++)Check(!cloudCharge.UpdateCloudCharge(Main.player[0],true),"Cloud waits full 210 tick cooldown");
 Vector2 cloudOrigin = cloudCharge.NPC.Center;
 cloudCharge.NPC.velocity = new Vector2(0f, 8f);
 Check(cloudCharge.UpdateCloudCharge(Main.player[0],true)&&cloudCharge.NPC.netUpdate,"Cloud starts synchronized warning at cooldown boundary");float cloudLocked=cloudCharge.NPC.ai[3];Main.player[0].Center=new(0,100);
 for(int frame=1;frame<=108;frame++) {
  if(frame>1)cloudCharge.UpdateCloudCharge(Main.player[0],true);
  Check(cloudCharge.CanHitPlayer(Main.player[0],ref cooldown)==(frame>45&&frame<=63),"Cloud contact only during eighteen dash frames");
  Check(cloudCharge.NPC.ai[3]==cloudLocked,"Cloud keeps warning aim through recovery");
  if(frame>45&&frame<=63)Check(cloudCharge.NPC.velocity==new Vector2(15,0),"Cloud dash follows locked direction despite movement");
  else Check(cloudCharge.NPC.velocity == Vector2.Zero, "Cloud warning and recovery remain stationary");
  cloudCharge.NPC.Center += cloudCharge.NPC.velocity;
  int dashFrames = Math.Clamp(frame - TribulationCloudAvatar.ChargeWarningTicks, 0, TribulationCloudAvatar.ChargeDashTicks);
  Check(cloudCharge.NPC.Center == cloudOrigin + new Vector2(dashFrames * 15f, 0f),
      "Cloud stays on the warned corridor and stops at the predicted endpoint");
 }
 Check(cloudCharge.NPC.ai[0]==0&&cloudCharge.NPC.ai[1]==0&&cloudCharge.NPC.ai[2]==0,"Cloud finishes full recovery and clears other attack timers");cloudCharge.UpdateCloudCharge(Main.player[0],true);Check(cloudCharge.CanHitPlayer(Main.player[0],ref cooldown),"Cloud normal contact resumes after recovery");
 Check(!cloudCharge.CanHitPlayer(null, ref cooldown)
     && !cloudCharge.CanHitPlayer(new Player { Center = new(float.MaxValue, 0) }, ref cooldown),
     "Cloud rejects missing and overflowing contact victims while a valid target remains");
 foreach (int elapsed in new[] { 2, TribulationCloudAvatar.ChargeWarningTicks + 1 })
 {
     Setup();
     Main.netMode = mode;
     var displacedCloud = new TribulationCloudAvatar { NPC = Main.npc[0] };
     displacedCloud.NPC.ai[1] = 209;
     displacedCloud.UpdateCloudCharge(Main.player[0], true);
     displacedCloud.NPC.ai[1] = -elapsed;
     displacedCloud.NPC.Center += new Vector2(0f, 24f);
     displacedCloud.NPC.netUpdate = false;
     Check(displacedCloud.UpdateCloudCharge(Main.player[0], true)
         && displacedCloud.NPC.ai.All(value => value == 0f)
         && displacedCloud.NPC.velocity == Vector2.Zero && displacedCloud.NPC.netUpdate
         && !displacedCloud.CanHitPlayer(Main.player[0], ref cooldown),
         "Displacement cancels the warned charge including at the release boundary");
     Check(!displacedCloud.UpdateCloudCharge(Main.player[0], true) && displacedCloud.NPC.ai[1] == 1f,
         "Displacement requires a fresh cooldown");
 }
 foreach(int phase in new[]{-10,-50,-80})foreach(bool replace in new[]{false,true}) {
  Setup();Main.netMode=mode;var changedCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};changedCloud.NPC.ai[1]=209;changedCloud.UpdateCloudCharge(Main.player[0],true);changedCloud.NPC.ai[1]=phase;
  if(replace)Main.player[0]=new(){Center=new(0,100)};else changedCloud.NPC.target=1;
  Check(changedCloud.UpdateCloudCharge(Main.player[changedCloud.NPC.target],true)&&changedCloud.NPC.ai.All(v=>v==0)&&changedCloud.NPC.velocity==Vector2.Zero&&changedCloud.NPC.netUpdate,"Cloud target replacement cancels warning dash or recovery");Check(!changedCloud.CanHitPlayer(Main.player[changedCloud.NPC.target],ref cooldown),"Cloud cancellation frame remains harmless");changedCloud.UpdateCloudCharge(Main.player[changedCloud.NPC.target],true);Check(changedCloud.NPC.ai[1]==1,"Cloud retarget starts full cooldown");
 }
}
foreach(int mode in new[]{0,1,2})foreach(float bad in new[]{float.NaN,float.PositiveInfinity,-109f,211f,0.5f,-1.5f}) {
 Setup();Main.netMode=mode;var badCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};badCloud.NPC.ai[1]=bad;int cooldown=0;Check(badCloud.UpdateCloudCharge(Main.player[0],true)&&!badCloud.CanHitPlayer(Main.player[0],ref cooldown),"Cloud malformed timer cannot dash or contact");Check(mode==1||badCloud.NPC.ai.All(v=>v==0)&&badCloud.NPC.netUpdate,"Authority repairs cloud malformed timer");
}
Setup();var visualCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};visualCloud.NPC.ai[1]=209;visualCloud.UpdateCloudCharge(Main.player[0],true);var cloudBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;visualCloud.PreDraw(cloudBatch,default,default);Check(cloudBatch.Calls==0,"Cloud dedicated server avoids warning graphics");Main.dedServ=false;visualCloud.PreDraw(cloudBatch,default,default);Check(cloudBatch.Calls==3,"Cloud warning paints corridor and both edges");int cloudSlot=0;Collision.Blocked=true;for(int frame=1;frame<=45;frame++)visualCloud.UpdateCloudCharge(Main.player[0],true);Check(!visualCloud.CanHitPlayer(Main.player[0],ref cloudSlot),"Cloud dash cannot contact through wall");Collision.Blocked=false;
Setup();var waitingCloud=new TribulationCloudAvatar{NPC=Main.npc[0]};waitingCloud.NPC.ai[1]=-10;Main.netMode=1;waitingCloud.UpdateCloudCharge(Main.player[0],true);Check(waitingCloud.NPC.ai[1]==-10,"Cloud client does not advance authoritative charge clock");
waitingCloud.NPC.ai[1] = -10.5f;
Main.dedServ = false;
var fractionalWarningBatch = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
waitingCloud.PreDraw(fractionalWarningBatch, default, default);
Check(fractionalWarningBatch.Calls == 0, "Cloud client does not draw malformed fractional warnings");
foreach(int mode in new[]{0,2}) {
 Setup();Main.netMode=mode;Projectile.Shots.Clear();Projectile.Positions.Clear();var womb=new AbyssalStarWomb{NPC=Main.npc[0]};Main.player[0].Center=new(100,100);Main.player[0].velocity=new(2,3);
 for(int pattern=1;pattern<=20;pattern++){womb.ReleaseCompressionField(Main.player[0],18);Check(Projectile.Shots.Count==(pattern+1)/2,"Compression alternates eligible encounter patterns without world clock");Check(womb.NPC.ai[3]==0&&womb.NPC.netUpdate,"Compression leaves ring direction untouched");}
 Check(Projectile.Positions.All(p=>p==new Vector2(136,154)),"Compression predicts target eighteen ticks ahead");
 foreach(float angle in new[]{0f,1f,-1f,0.5f}){var directedWomb=new AbyssalStarWomb{NPC=Main.npc[0]};directedWomb.NPC.ai[3]=angle;int before=Projectile.Shots.Count;directedWomb.ReleaseCompressionField(Main.player[0],18);Check(directedWomb.NPC.ai[3]==angle&&Projectile.Shots.Count==before+1,"Compression does not overwrite ring warning angle");}
 foreach(float badVelocity in new[]{float.NaN,float.PositiveInfinity,float.MaxValue}){womb=new AbyssalStarWomb{NPC=Main.npc[0]};womb.NPC.ai[3]=0;Main.player[0].velocity=new(badVelocity,0);int before=Projectile.Shots.Count;womb.ReleaseCompressionField(Main.player[0],18);Check(float.IsFinite(badVelocity)?Projectile.Shots.Count==before+1&&Projectile.Positions.Last()==Main.player[0].Center:Projectile.Shots.Count==before&&womb.NPC.ai[3]==0,"Compression rejects invalid target velocity and bounds finite prediction overflow");}
}
foreach(int reason in Enumerable.Range(0,5)){Setup();Projectile.Shots.Clear();var deniedWomb=new AbyssalStarWomb{NPC=Main.npc[0]};var aim=Main.player[0];if(reason==0)Main.netMode=1;else if(reason==1)deniedWomb.NPC.active=false;else if(reason==2)Main.player[0].dead=true;else if(reason==3)aim=new();else deniedWomb.NPC.target=255;deniedWomb.ReleaseCompressionField(aim,18);Check(Projectile.Shots.Count==0&&deniedWomb.NPC.ai[3]==0,"Compression invalid battle/client cannot release or advance cadence");}
foreach(int mode in new[]{0,2})foreach(int spokes in new[]{6,8,12}) {
 Setup();Main.netMode=mode;Projectile.Shots.Clear();var star=new AbyssalStarWomb{NPC=Main.npc[0]};int interval=spokes==12?180:spokes==8?240:300;star.NPC.ai[2]=interval-60;int hitSlot=0;float starAim=0;
 for(int warning=1;warning<=60;warning++){star.UpdateStarRing(Main.player[0],spokes>=8,spokes==12);if(warning==1){starAim=star.NPC.ai[3];Main.player[0].Center=new(0,100);}Check(Projectile.Shots.Count(s=>s.Type==1)==(warning==60?spokes-2:0),"Star ring waits full warning then leaves two openings");Check(!star.CanHitPlayer(Main.player[0],ref hitSlot)&&star.NPC.ai[3]==starAim,"Star warning and release lock safe direction without contact");}
 Check(Projectile.Shots.Where(s=>s.Type==1).All(s=>Math.Abs(s.Velocity.Y)>0.001f),"Star ring omits locked and opposite spokes");Check(Projectile.Shots.Count(s=>s.Type==2)==(spokes>=8?1:0),"First eligible star ring releases one compression field");
 for(int recovery=1;recovery<=45;recovery++){star.UpdateStarRing(Main.player[0],spokes>=8,spokes==12);Check(!star.CanHitPlayer(Main.player[0],ref hitSlot),"Star entire recovery denies contact including last frame");}
 star.UpdateStarRing(Main.player[0],spokes>=8,spokes==12);Check(star.CanHitPlayer(Main.player[0],ref hitSlot),"Star normal contact returns after recovery");
}
foreach(int mode in new[]{0,2})foreach(bool recovery in new[]{false,true})foreach(bool replace in new[]{false,true}) {
 Setup();Main.netMode=mode;Projectile.Shots.Clear();var changedStar=new AbyssalStarWomb{NPC=Main.npc[0]};changedStar.NPC.ai[2]=240;changedStar.UpdateStarRing(Main.player[0],false,false);if(recovery)for(int warning=1;warning<60;warning++)changedStar.UpdateStarRing(Main.player[0],false,false);int count=Projectile.Shots.Count;if(replace)Main.player[0]=new(){Center=new(0,100)};else changedStar.NPC.target=1;
 Check(changedStar.UpdateStarRing(Main.player[changedStar.NPC.target],false,false)&&changedStar.NPC.ai.All(v=>v==0)&&changedStar.NPC.velocity==Vector2.Zero,"Star target replacement cancels warning or recovery");Check(Projectile.Shots.Count==count&&changedStar.NPC.netUpdate,"Star cancellation adds no attack and synchronizes");for(int idle=0;idle<240;idle++)Check(!changedStar.UpdateStarRing(Main.player[changedStar.NPC.target],false,false),"Star cancellation restores complete normal interval");changedStar.UpdateStarRing(Main.player[changedStar.NPC.target],false,false);Check(changedStar.NPC.ai[1]==59,"Star new target receives complete warning");
}
Setup();
Projectile.Shots.Clear();
Projectile.Positions.Clear();
var crossingStar = new AbyssalStarWomb { NPC = Main.npc[0] };
crossingStar.NPC.ai[2] = 240;
crossingStar.NPC.velocity = new Vector2(0f, 8f);
Vector2 starOrigin = crossingStar.NPC.Center;
crossingStar.UpdateStarRing(Main.player[0], false, false);
crossingStar.NPC.Center += crossingStar.NPC.velocity;
crossingStar.NPC.life = 1;
Main.dedServ = false;
var crossingStarBatch = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
crossingStar.PreDraw(crossingStarBatch, default, default);
Check(crossingStarBatch.Calls == 4 && Math.Abs(crossingStarBatch.LastAngle - (MathF.PI + MathF.PI / 6f)) < .0001f,
    "Star double-gap warning retains the originally announced width after a health phase change");
for (int frame = 1; frame < AbyssalStarWomb.RingWarningTicks; frame++) {
    Check(Projectile.Shots.Count == 0, "Star health phase change does not shorten the warning");
    crossingStar.UpdateStarRing(Main.player[0], true, true);
    crossingStar.NPC.Center += crossingStar.NPC.velocity;
}
Check(crossingStar.NPC.Center == starOrigin && Projectile.Shots.Count == 4
    && Projectile.Shots.All(shot => shot.Type == 1 && Math.Abs(shot.Velocity.Y) > .001f)
    && Projectile.Positions.All(position => position == starOrigin),
    "Star phase change releases the originally warned four bolts from the fixed origin with two gaps");
Projectile.Shots.Clear();
for (int frame = 0; frame < AbyssalStarWomb.RingRecoveryTicks + 180 - 1; frame++)
    crossingStar.UpdateStarRing(Main.player[0], true, true);
Check(Projectile.Shots.Count == 0, "Star final-phase follow-up respects recovery and the full attack interval");
crossingStar.UpdateStarRing(Main.player[0], true, true);
Check(Projectile.Shots.Count(shot => shot.Type == 1) == 10,
    "Star next ring adopts the final-phase pattern after its own warning");
Setup();Projectile.Shots.Clear();var clientStar=new AbyssalStarWomb{NPC=Main.npc[0]};clientStar.NPC.ai[1]=30;Main.netMode=1;clientStar.UpdateStarRing(Main.player[0],false,false);Check(clientStar.NPC.ai[1]==30&&Projectile.Shots.Count==0,"Star client waits without advancing or firing");var starBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;clientStar.PreDraw(starBatch,default,default);Check(starBatch.Calls==0,"Star dedicated warning avoids graphics");Main.dedServ=false;clientStar.PreDraw(starBatch,default,default);Check(starBatch.Calls==4,"Star warning draws both edges for two openings");
foreach(int mode in new[]{0,2}) {
 Setup();Main.netMode=mode;var sword=new FormlessSwordSoul{NPC=Main.npc[0]};sword.NPC.target=1;sword.SpawnSwordAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==3&&NPC.Calls==3,"Sword creates exactly three successful followers");Check(Main.ActiveNPCs.Where(n=>n.type==7).All(n=>n.target==1&&n.ai[0]==0&&n.netUpdate),"Sword followers inherit parent and synchronized target");for(int pattern=0;pattern<20;pattern++)sword.SpawnSwordAdds();Check(NPC.Calls==3,"Sword long battle does not exceed fixed creation quota");foreach(var add in Main.ActiveNPCs.Where(n=>n.type==7))add.active=false;sword.SpawnSwordAdds();Check(NPC.Calls==3,"Defeated sword followers never replenish quota");
 foreach(int capacity in new[]{0,1,2}){Setup();Main.netMode=mode;var partialSword=new FormlessSwordSoul{NPC=Main.npc[0]};foreach(var occupied in Main.npc.Skip(capacity+1)){occupied.active=true;occupied.type=8;}partialSword.SpawnSwordAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==capacity,"Sword partial capacity counts only created followers");foreach(var occupied in Main.npc.Where(n=>n.type==8))occupied.active=false;partialSword.SpawnSwordAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==3,"Sword next pattern fills only missing successful quota");int calls=NPC.Calls;partialSword.SpawnSwordAdds();Check(NPC.Calls==calls,"Sword completed partial quota prevents further attempts");}
 foreach(int bad in new[]{-1,0,Main.maxNPCs,int.MaxValue}){Setup();Main.netMode=mode;var failedSword=new FormlessSwordSoul{NPC=Main.npc[0]};NPC.FailureResult=bad;failedSword.SpawnSwordAdds();Check(NPC.Calls==1,"Sword failed creation stops current batch without indexing sentinel");NPC.FailureResult=int.MinValue;failedSword.SpawnSwordAdds();Check(NPC.Calls==4&&Main.ActiveNPCs.Count(n=>n.type==7)==3,"Sword failed attempt does not consume successful quota");}
 foreach(int badEntity in new[]{0,1,2,3}){Setup();Main.netMode=mode;var invalidSword=new FormlessSwordSoul{NPC=Main.npc[0]};Main.npc[1]=badEntity==0?null:new NPC{active=badEntity!=1,life=badEntity==2?0:100,type=badEntity==3?8:7};NPC.FailureResult=1;invalidSword.SpawnSwordAdds();Check(Main.npc[1]==null||!Main.npc[1].netUpdate,"Sword invalid returned entity receives no target or dirty state");Main.npc[1]=new NPC{whoAmI=1};NPC.FailureResult=int.MinValue;invalidSword.SpawnSwordAdds();Check(NPC.Calls==4&&Main.ActiveNPCs.Count(n=>n.type==7)==3,"Sword invalid returned entity leaves full quota missing");}
}
foreach(int invalid in Enumerable.Range(0,6)){Setup();var deniedSword=new FormlessSwordSoul{NPC=Main.npc[0]};if(invalid==0)Main.netMode=1;else if(invalid==1)deniedSword.NPC.active=false;else if(invalid==2)Main.player[0].dead=true;else if(invalid==3)deniedSword.NPC.target=255;else if(invalid==4)deniedSword.NPC.life=0;else Main.player[0].Center=new(5000,0);deniedSword.SpawnSwordAdds();Check(NPC.Calls==0,"Sword invalid battle/client cannot attempt followers");}
foreach(int mode in new[]{0,2})foreach(int rows in new[]{1,2,3}) {
 Setup();Main.netMode=mode;var lanes=new FormlessSwordSoul{NPC=Main.npc[0]};int interval=rows==3?180:rows==2?240:300;int contactSlot=0;
 for(int orientation=0;orientation<2;orientation++) {
  Projectile.Shots.Clear();Projectile.Positions.Clear();lanes.NPC.ai[2]=interval-45;Main.player[0].Center=new(700,700);
  for(int warning=1;warning<=45;warning++){lanes.UpdateSwordLanes(Main.player[0],rows>=2,rows==3);if(warning==1)Main.player[0].Center=new(200,200);Check(Projectile.Shots.Count==(warning==45?rows*4:0),"Sword lanes wait full warning before symmetric rows release");Check(!lanes.CanHitPlayer(Main.player[0],ref contactSlot),"Sword warning and release refuse contact");Check(lanes.NPC.ai[0]==700&&lanes.NPC.ai[3]==700,"Sword warning locks center despite target movement");}
  Check(Projectile.Shots.All(s=>orientation==0?s.Velocity.Y==0:s.Velocity.X==0),"Sword alternates horizontal and vertical rows");
  Check(Projectile.Positions.All(p=>orientation==0?Math.Abs(p.Y-700)>=112&&Math.Abs(p.X-700)==320:Math.Abs(p.X-700)>=112&&Math.Abs(p.Y-700)==320),"Sword central safe corridor remains clear of spawn rows");
  for(int recovery=1;recovery<=45;recovery++){lanes.UpdateSwordLanes(Main.player[0],rows>=2,rows==3);Check(!lanes.CanHitPlayer(Main.player[0],ref contactSlot),"Sword full recovery includes harmless final frame");}
  lanes.UpdateSwordLanes(Main.player[0],rows>=2,rows==3);Check(lanes.CanHitPlayer(Main.player[0],ref contactSlot),"Sword normal contact resumes after full recovery");
 }
 Check(NPC.Calls==(rows>=2?3:0),"Sword successive arrays retain fixed follower success quota");
}
foreach(int mode in new[]{0,2})foreach(bool recovery in new[]{false,true})foreach(bool replace in new[]{false,true}) {
 Setup();Main.netMode=mode;Projectile.Shots.Clear();var switchedLanes=new FormlessSwordSoul{NPC=Main.npc[0]};switchedLanes.NPC.ai[2]=255;switchedLanes.UpdateSwordLanes(Main.player[0],false,false);if(recovery)for(int warning=1;warning<45;warning++)switchedLanes.UpdateSwordLanes(Main.player[0],false,false);int shots=Projectile.Shots.Count;if(replace)Main.player[0]=new();else switchedLanes.NPC.target=1;
 Check(switchedLanes.UpdateSwordLanes(Main.player[switchedLanes.NPC.target],false,false)&&switchedLanes.NPC.ai.All(v=>v==0)&&switchedLanes.NPC.velocity==Vector2.Zero,"Sword retarget cancels locked array and recovery");Check(Projectile.Shots.Count==shots&&switchedLanes.NPC.netUpdate,"Sword cancellation does not append attacks");
 for(int idle=0;idle<255;idle++)Check(!switchedLanes.UpdateSwordLanes(Main.player[switchedLanes.NPC.target],false,false),"Sword new target gets complete interval");
}
Setup();
Projectile.Shots.Clear();
Projectile.Positions.Clear();
var crossingSword = new FormlessSwordSoul { NPC = Main.npc[0] };
crossingSword.NPC.ai[2] = 195;
Main.player[0].Center = new Vector2(700f, 700f);
crossingSword.UpdateSwordLanes(Main.player[0], true, false);
crossingSword.NPC.life = 1;
Main.player[0].Center = new Vector2(200f, 200f);
Main.dedServ = false;
var crossingSwordBatch = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
crossingSword.PreDraw(crossingSwordBatch, default, default);
Check(crossingSwordBatch.Calls == 6, "Sword warning keeps two danger rows per side across a health phase change");
for (int frame = 1; frame < FormlessSwordSoul.LaneWarningTicks; frame++) {
    Check(Projectile.Shots.Count == 0, "Sword phase change cannot release a lane before the warning finishes");
    crossingSword.UpdateSwordLanes(Main.player[0], true, true);
}
Check(Projectile.Shots.Count == 8 && Projectile.Shots.All(shot => Math.Abs(shot.Velocity.X) == 8f)
    && Projectile.Positions.All(position => Math.Abs(position.Y - 700f) is 112f or 160f),
    "Sword phase change keeps the warned rows, speed, and center until release");
foreach(int mode in new[]{0,1,2})foreach(float bad in new[]{float.NaN,float.PositiveInfinity,-46f,46f,0.5f}){Setup();Main.netMode=mode;var badLanes=new FormlessSwordSoul{NPC=Main.npc[0]};badLanes.NPC.ai[1]=bad;int invalidLaneSlot=0;Check(badLanes.UpdateSwordLanes(Main.player[0],false,false)&&!badLanes.CanHitPlayer(Main.player[0],ref invalidLaneSlot),"Sword malformed countdown harmless");Check(mode==1||badLanes.NPC.ai.All(v=>v==0),"Sword authority repairs invalid countdown");}
Setup();Projectile.Shots.Clear();var laneClient=new FormlessSwordSoul{NPC=Main.npc[0]};laneClient.NPC.ai[0]=700;laneClient.NPC.ai[3]=700;laneClient.NPC.ai[1]=-20;Main.netMode=1;laneClient.UpdateSwordLanes(Main.player[0],false,false);Check(laneClient.NPC.ai[1]==-20&&Projectile.Shots.Count==0,"Sword client keeps signed vertical countdown and never fires");var laneBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;laneClient.PreDraw(laneBatch,default,default);Check(laneBatch.Calls==0,"Sword dedicated preview skips rendering");Main.dedServ=false;laneClient.PreDraw(laneBatch,default,default);Check(laneBatch.Calls==4,"Sword preview draws safe edges and dangerous row paths");
foreach (int sign in new[] { -1, 1 })
{
    Setup();
    Main.dedServ = false;
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    var edgeSword = new FormlessSwordSoul { NPC = Main.npc[0] };
    Player actor = Main.player[0];
    actor.Center = sign < 0 ? new Vector2(40f, 40f) : world - new Vector2(40f, 40f);
    Vector2 inner = new(-sign, -sign);
    edgeSword.NPC.Center = actor.Center + inner * 64f;
    foreach (bool vertical in new[] { false, true })
    {
        Projectile.Positions.Clear();
        Projectile.Shots.Clear();
        edgeSword.NPC.ai[2] = 255f;
        edgeSword.UpdateSwordLanes(actor, false, false);
        var preview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
        edgeSword.PreDraw(preview, default, default);
        Vector2 expected = actor.Center + new Vector2(inner.X * (vertical ? 112f : 320f), inner.Y * (vertical ? 320f : 112f));
        Check(preview.Calls == 2 && preview.Draws.All(draw => draw.Scale.X == 335f)
            && preview.Draws.Any(draw => vertical ? draw.Position.X == expected.X : draw.Position.Y == expected.Y),
            "Sword draws one inward warning path and its refuge edge, clipped along the attack axis");
        for (int tick = 1; tick < FormlessSwordSoul.LaneWarningTicks; tick++)
            edgeSword.UpdateSwordLanes(actor, false, false);
        Check(Projectile.Positions.SequenceEqual(new[] { expected })
            && Projectile.Shots.Single().Velocity == (vertical ? new Vector2(0f, sign * 8f) : new Vector2(sign * 8f, 0f)),
            "Sword emits only the playable endpoint and keeps its direction toward the lock");
        for (int tick = 0; tick < FormlessSwordSoul.LaneRecoveryTicks; tick++)
            edgeSword.UpdateSwordLanes(actor, false, false);
    }
}
foreach(int mode in new[]{0,2}) {
 Setup();Main.netMode=mode;var medicine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};medicine.NPC.lifeMax=10000;medicine.NPC.life=5000;int hitSlot=0;
 for(int healing=0;healing<3;healing++) {
  medicine.NPC.ai[1]=239;int before=medicine.NPC.life;
  for(int frame=1;frame<=90;frame++){medicine.UpdateMedicineRitual(Main.player[0],true);Check(medicine.NPC.life==before+(frame==90?100:0),"Medicine heals only at complete ninety frame boundary");Check(!medicine.CanHitPlayer(Main.player[0],ref hitSlot),"Medicine reading and release refuse contact");}
  for(int recovery=1;recovery<=60;recovery++){medicine.UpdateMedicineRitual(Main.player[0],true);Check(!medicine.CanHitPlayer(Main.player[0],ref hitSlot),"Medicine full sixty frame recovery remains harmless");}
  Check(medicine.NPC.ai[1]==0,"Medicine completes recovery and resets cooldown");
 }
 for(int idle=0;idle<300;idle++)Check(!medicine.UpdateMedicineRitual(Main.player[0],true),"Medicine three successful heals exhaust encounter quota");Check(medicine.NPC.life==5300,"Medicine total healing bounded to three percent");
 foreach(int damage in new[]{99,100,101}) {
  Setup();Main.netMode=mode;var interruptedMedicine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};interruptedMedicine.NPC.lifeMax=10000;interruptedMedicine.NPC.life=5000;interruptedMedicine.NPC.ai[1]=239;interruptedMedicine.UpdateMedicineRitual(Main.player[0],true);interruptedMedicine.NPC.life-=damage;interruptedMedicine.UpdateMedicineRitual(Main.player[0],true);Check((interruptedMedicine.NPC.ai[1]==-91)==(damage>=100),"Medicine interrupt threshold includes exact one percent damage");if(damage>=100){int life=interruptedMedicine.NPC.life;for(int recover=0;recover<60;recover++)interruptedMedicine.UpdateMedicineRitual(Main.player[0],true);Check(interruptedMedicine.NPC.life==life,"Interrupted medicine ritual never heals");}
 }
 Setup();Main.netMode=mode;var cappedMedicine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};cappedMedicine.NPC.lifeMax=10000;cappedMedicine.NPC.life=9999;cappedMedicine.NPC.ai[1]=239;for(int frame=0;frame<90;frame++)cappedMedicine.UpdateMedicineRitual(Main.player[0],true);Check(cappedMedicine.NPC.life==10000,"Medicine never heals above maximum life");
}
Setup();var medicineClient=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};medicineClient.NPC.ai[1]=-20;Main.netMode=1;int clientLife=medicineClient.NPC.life;medicineClient.UpdateMedicineRitual(Main.player[0],true);Check(medicineClient.NPC.ai[1]==-20&&medicineClient.NPC.life==clientLife,"Medicine client cannot advance reading or heal");var medicineBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;medicineClient.PreDraw(medicineBatch,default,default);Check(medicineBatch.Calls==0,"Medicine dedicated server skips progress drawing");Main.dedServ=false;medicineClient.PreDraw(medicineBatch,default,default);Check(medicineBatch.Calls==2,"Medicine reading has visible progress track and fill");
foreach(int mode in new[]{0,2})foreach(bool replaceOwner in new[]{false,true}){Setup();Main.netMode=mode;var changedMedicine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};changedMedicine.NPC.lifeMax=10000;changedMedicine.NPC.life=5000;changedMedicine.NPC.ai[1]=239;changedMedicine.UpdateMedicineRitual(Main.player[0],true);if(replaceOwner)Main.player[0]=new();else changedMedicine.NPC.target=1;changedMedicine.UpdateMedicineRitual(Main.player[changedMedicine.NPC.target],true);Check(changedMedicine.NPC.ai[1]==-91&&changedMedicine.NPC.life==5000&&changedMedicine.NPC.netUpdate,"Medicine target replacement interrupts without healing");}
foreach(int mode in new[]{0,1,2})foreach(float badRitual in new[]{float.NaN,float.PositiveInfinity,-151f,241f,0.5f}){Setup();Main.netMode=mode;var brokenMedicine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};brokenMedicine.NPC.ai[1]=badRitual;int ritualHitSlot=0;Check(brokenMedicine.UpdateMedicineRitual(Main.player[0],true)&&!brokenMedicine.CanHitPlayer(Main.player[0],ref ritualHitSlot),"Medicine malformed ritual state cannot heal or contact");Check(mode==1||brokenMedicine.NPC.ai[1]==0&&brokenMedicine.NPC.netUpdate,"Medicine authority repairs malformed ritual state");}
void VineArena(){Setup();Main.npc[0].Center=new(1000,1000);foreach(var player in Main.player)player.Center=new(1100,1000);}
foreach(int mode in new[]{0,2}) {
 VineArena();Main.netMode=mode;var vine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};vine.NPC.target=1;vine.SpawnVineAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==3&&NPC.Calls==3,"Vine creates exactly three successful followers");Check(Main.ActiveNPCs.Where(n=>n.type==7).All(n=>n.target==1&&n.ai[0]==0&&n.netUpdate),"Vine followers inherit parent and synchronized target");for(int pattern=0;pattern<20;pattern++)vine.SpawnVineAdds();Check(NPC.Calls==3,"Vine long battle does not exceed fixed creation quota");foreach(var add in Main.ActiveNPCs.Where(n=>n.type==7))add.active=false;vine.SpawnVineAdds();Check(NPC.Calls==3,"Defeated vine followers never replenish quota");
 foreach(int capacity in new[]{0,1,2}){VineArena();Main.netMode=mode;var partialVine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};foreach(var occupied in Main.npc.Skip(capacity+1)){occupied.active=true;occupied.type=8;}partialVine.SpawnVineAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==capacity,"Vine partial capacity counts only created followers");foreach(var occupied in Main.npc.Where(n=>n.type==8))occupied.active=false;partialVine.SpawnVineAdds();Check(Main.ActiveNPCs.Count(n=>n.type==7)==3,"Vine next pattern fills only missing successful quota");int calls=NPC.Calls;partialVine.SpawnVineAdds();Check(NPC.Calls==calls,"Vine completed partial quota prevents further attempts");}
 foreach(int bad in new[]{-1,0,Main.maxNPCs,int.MaxValue}){VineArena();Main.netMode=mode;var failedVine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};NPC.FailureResult=bad;failedVine.SpawnVineAdds();Check(NPC.Calls==1,"Vine failed creation stops current batch without indexing sentinel");NPC.FailureResult=int.MinValue;failedVine.SpawnVineAdds();Check(NPC.Calls==4&&Main.ActiveNPCs.Count(n=>n.type==7)==3,"Vine failed attempt does not consume successful quota");}
 foreach(int badEntity in new[]{0,1,2,3}){VineArena();Main.netMode=mode;var invalidVine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};Main.npc[1]=badEntity==0?null:new NPC{active=badEntity!=1,life=badEntity==2?0:100,type=badEntity==3?8:7};NPC.FailureResult=1;invalidVine.SpawnVineAdds();Check(Main.npc[1]==null||!Main.npc[1].netUpdate,"Vine invalid returned entity receives no target or dirty state");Main.npc[1]=new NPC{whoAmI=1};NPC.FailureResult=int.MinValue;invalidVine.SpawnVineAdds();Check(NPC.Calls==4&&Main.ActiveNPCs.Count(n=>n.type==7)==3,"Vine invalid returned entity leaves full quota missing");}
}
foreach(int invalid in Enumerable.Range(0,6)){VineArena();var deniedVine=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};if(invalid==0)Main.netMode=1;else if(invalid==1)deniedVine.NPC.active=false;else if(invalid==2)Main.player[0].dead=true;else if(invalid==3)deniedVine.NPC.target=255;else if(invalid==4)deniedVine.NPC.life=0;else Main.player[0].Center=new(5000,0);deniedVine.SpawnVineAdds();Check(NPC.Calls==0,"Vine invalid battle/client cannot attempt followers");}
foreach(int mode in new[]{0,2}) {
 Setup();Main.netMode=mode;var preparedVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};preparedVines.NPC.Center=new(1000,1000);Main.player[0].Center=new(1500,1100);preparedVines.NPC.velocity=new(4,5);int vineSlot=0;
 for(int warning=1;warning<=45;warning++){if(warning==1)Check(preparedVines.BeginVineSummon(Main.player[0]),"Medicine summon begins synchronized warning");else preparedVines.UpdateVineSummon(Main.player[0]);Check(NPC.Calls==(warning==45?3:0),"Vines create only at full forty-five frame boundary");Check(preparedVines.NPC.velocity==Vector2.Zero&&!preparedVines.CanHitPlayer(Main.player[0],ref vineSlot),"Medicine summon warning freezes caster and contact");}
 Check(Main.ActiveNPCs.Where(n=>n.type==7).All(n=>Math.Abs(n.Center.X-1000)<=120&&n.Center.Y==940),"Vines spawn in advertised boss-side area instead of target location");
 for(int recovery=1;recovery<=30;recovery++){preparedVines.UpdateVineSummon(Main.player[0]);Check(!preparedVines.CanHitPlayer(Main.player[0],ref vineSlot),"Medicine complete summon recovery remains harmless");}
 Check(!preparedVines.UpdateVineSummon(Main.player[0])&&preparedVines.CanHitPlayer(Main.player[0],ref vineSlot),"Medicine normal contact returns after summon recovery");Check(!preparedVines.BeginVineSummon(Main.player[0])&&NPC.Calls==3,"Completed vine quota prevents further summon rituals");
 foreach(bool replaceVineTarget in new[]{false,true}){Setup();Main.netMode=mode;var cancelledVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};cancelledVines.BeginVineSummon(Main.player[0]);if(replaceVineTarget)Main.player[0]=new();else cancelledVines.NPC.target=1;cancelledVines.UpdateVineSummon(Main.player[cancelledVines.NPC.target]);Check(NPC.Calls==0&&cancelledVines.NPC.ai[3]==-30&&cancelledVines.NPC.netUpdate,"Target replacement cancels summon without consuming quota");for(int recovery=0;recovery<30;recovery++)cancelledVines.UpdateVineSummon(Main.player[cancelledVines.NPC.target]);Check(cancelledVines.BeginVineSummon(Main.player[cancelledVines.NPC.target]),"Cancelled summon permits full new warning after recovery");}
}
foreach(int mode in new[]{0,1,2})foreach(float badSummon in new[]{float.NaN,float.PositiveInfinity,-31f,46f,0.5f}){Setup();Main.netMode=mode;var badVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};badVines.NPC.ai[3]=badSummon;int badVineSlot=0;Check(badVines.UpdateVineSummon(Main.player[0])&&NPC.Calls==0&&!badVines.CanHitPlayer(Main.player[0],ref badVineSlot),"Bad vine summon clock harmless and creates nothing");Check(mode==1||badVines.NPC.ai[3]==-30,"Authority recovers bad summon clock");}
Setup();var remoteVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};remoteVines.NPC.ai[3]=20;Main.netMode=1;remoteVines.UpdateVineSummon(Main.player[0]);Check(remoteVines.NPC.ai[3]==20&&NPC.Calls==0,"Vine summon client never advances clock or creates NPC");var vineBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;remoteVines.PreDraw(vineBatch,default,default);Check(vineBatch.Calls==0,"Vine summon dedicated server skips preview");Main.dedServ=false;remoteVines.PreDraw(vineBatch,default,default);Check(vineBatch.Calls==4,"Vine summon preview outlines four spawn-area edges");
VineArena();
var displacedVines = new GreenwoodMedicineKingEcho { NPC = Main.npc[0] };
displacedVines.NPC.Center = new Vector2(1000.75f, 1000.75f);
Check(displacedVines.BeginVineSummon(Main.player[0]), "Vine warning starts at a fractional boss position");
displacedVines.NPC.Center = new Vector2(1000.25f, 1000.25f);
displacedVines.UpdateVineSummon(Main.player[0]);
Check(displacedVines.NPC.ai[3] == 43 && NPC.Calls == 0, "Subpixel motion inside the warned anchor keeps the warning");
displacedVines.NPC.Center = new Vector2(1001.25f, 1000.25f);
displacedVines.UpdateVineSummon(Main.player[0]);
Check(displacedVines.NPC.ai[3] == -GreenwoodMedicineKingEcho.SummonRecoveryTicks && NPC.Calls == 0,
    "Moving the warned spawn region cancels the summon without using quota");
for (int frame = 0; frame < GreenwoodMedicineKingEcho.SummonRecoveryTicks; frame++)
    displacedVines.UpdateVineSummon(Main.player[0]);
Check(displacedVines.BeginVineSummon(Main.player[0]), "Displaced summoner can warn again after recovery");
for (int frame = 1; frame < GreenwoodMedicineKingEcho.SummonWarningTicks; frame++)
    displacedVines.UpdateVineSummon(Main.player[0]);
Check(NPC.Calls == 3 && Main.ActiveNPCs.Where(n => n.type == 7).All(n => n.Center.Y == 940),
    "New warning releases the full surviving vine quota at the new anchor");
foreach(bool lavaSite in new[]{false,true}) {
 VineArena();var terrainVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};Collision.SpawnBlocked=!lavaSite;Collision.SpawnLava=lavaSite;Collision.SolidCalls=Collision.LavaCalls=0;
 terrainVines.SpawnVineAdds();Check(NPC.Calls==0&&Main.rand.Calls==12&&Collision.SolidCalls==12,"Blocked vine body searches at most twelve candidates without creating NPC");Check(Collision.LavaCalls==(lavaSite?12:0),"Vine lava test follows solid-body rejection");Collision.SpawnBlocked=Collision.SpawnLava=false;terrainVines.SpawnVineAdds();Check(NPC.Calls==3,"Terrain failure preserves all successful quota for later retry");Check(Collision.LastBody==new Vector2(976,892)&&Collision.LastWidth==48&&Collision.LastHeight==48,"Vine validates native center/bottom spawn body rather than only a point");
}
VineArena();var searchingVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};Collision.BlockedSamples=2;Collision.SolidCalls=0;Check(searchingVines.TryVineSpawnPosition(out int searchedX,out int searchedY)&&Main.rand.Calls==3&&searchedX==1000&&searchedY==940,"Vine skips obstructed samples and accepts next safe candidate");Collision.BlockedSamples=0;
foreach((float x,float y,bool accepted) in new[]{(40f,124f,true),(39f,124f,false),(40f,123f,false),(134360f,38444f,true),(134361f,38444f,false),(40f,38445f,false)}) {
 VineArena();var edgeVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};edgeVines.NPC.Center=new(x,y);Collision.SolidCalls=0;bool found=edgeVines.TryVineSpawnPosition(out int edgeX,out int edgeY);Check(found==accepted,"Vine full body world margin includes exact safe boundary");Check(accepted||Collision.SolidCalls==0&&edgeX==0&&edgeY==0,"Outside vine body never accesses terrain or returns a spawn point");
}
VineArena();var sampledEdge=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};sampledEdge.NPC.Center=new(30,1000);Main.rand.Values.Enqueue(-120);Main.rand.Values.Enqueue(20);Check(sampledEdge.TryVineSpawnPosition(out int sampledX,out int sampledY)&&sampledX==50&&Main.rand.Calls==2,"Vine edge search finds safe sample inside advertised range");
VineArena();var platformVines=new GreenwoodMedicineKingEcho{NPC=Main.npc[0]};platformVines.TryVineSpawnPosition(out _,out _);Check(Collision.LastAcceptTop,"Vine body rejects overlapping top surfaces as well as solid blocks");

byte[] TabletWire(byte rows,byte state=0,short timer=0,byte next=0,short[] slots=null){using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);writer.Write(rows);writer.Write(1L);writer.Write(state);writer.Write(timer);writer.Write(next);foreach(short value in slots??new short[]{-1,-1,-1,-1})writer.Write(value);return stream.ToArray();}
foreach(int mode in new[]{0,2}) foreach(int phase in new[]{0,1,2}) {
 Setup();Main.netMode=mode;Projectile.Positions.Clear();Projectile.Shots.Clear();Collision.Blocked=false;
 var tablet=new HeavenTabletGuardian{NPC=Main.npc[0]};var target=Main.player[0];target.Center=new(1000.75f,1200.5f);
 var judgmentPreview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
 Main.dedServ = false;
 int interval=phase==2?180:phase==1?240:300;tablet.NPC.ai[2]=interval-60;tablet.NPC.velocity=new(4,5);int tabletCooldown=0;
 for(int frame=1;frame<=60;frame++) {
  Check(tablet.UpdateTabletJudgment(target,phase>=1,phase==2),"Tablet warning pauses ordinary AI");
  if (frame == 1) tablet.PreDraw(judgmentPreview, Vector2.Zero, default);
  Check(tablet.NPC.ai[1]==(frame==60?0:60-frame),"Tablet exact 60-frame countdown");
  Check(!tablet.CanHitPlayer(target,ref tabletCooldown)&&tablet.NPC.velocity==Vector2.Zero,"Tablet warning stationary and harmless");
  Check(tablet.NPC.ai[0]==1000&&tablet.NPC.ai[3]==1200,"Tablet locks original target coordinates");
  Check(Projectile.Shots.Count==(frame<60?0:2*(phase+1)),"Tablet columns appear only after full warning");
  target.Center+=new Vector2(1,1);
 }
 Check(Projectile.Positions.All(p=>p.Y==1200&&MathF.Abs(p.X-1000)>=112),"Tablet beam layout leaves center safe despite moving target");
 Check(judgmentPreview.Draws.Where(draw => draw.Scale == new Vector2(32f, 480f))
     .Select(draw => draw.Position + new Vector2(16f, 240f)).OrderBy(center => center.X)
     .SequenceEqual(Projectile.Positions.OrderBy(center => center.X)),
     "Tablet warning column centers match every released beam after a fractional target lock");
 Check(Projectile.Shots.All(p=>p.Velocity==Vector2.Zero),"Tablet beams remain stationary");
 using(var packet=new MemoryStream()){using(var writer=new BinaryWriter(packet,System.Text.Encoding.UTF8,true))tablet.SendExtraAI(writer);Check(packet.Length==21&&packet.ToArray()[0]==phase+1,"Tablet packet retains one-byte row prefix and adds seal state");}
 for(int frame=1;frame<=45;frame++){Check(tablet.UpdateTabletJudgment(target,phase>=1,phase==2),"Tablet recovery pauses attacks");Check(tablet.NPC.ai[2]==-45+frame,"Tablet exact recovery count");Check(!tablet.CanHitPlayer(target,ref tabletCooldown),"Tablet includes final recovery frame in safe window");Check(Projectile.Shots.Count==2*(phase+1),"Tablet recovery does not duplicate beams");}
 Check(!tablet.UpdateTabletJudgment(target,phase>=1,phase==2)&&tablet.CanHitPlayer(target,ref tabletCooldown),"Tablet ordinary behavior resumes next frame");
}
foreach(bool changedSlot in new[]{false,true}) {
 Setup();Projectile.Shots.Clear();var tablet=new HeavenTabletGuardian{NPC=Main.npc[0]};tablet.NPC.ai[2]=240;tablet.UpdateTabletJudgment(Main.player[0],false,false);
 if(changedSlot)tablet.NPC.target=1;else Main.player[0]=new();tablet.UpdateTabletJudgment(Main.player[tablet.NPC.target],false,false);
 Check(tablet.NPC.ai.All(v=>v==0)&&tablet.NPC.netUpdate&&Projectile.Shots.Count==0,"Tablet target replacement cancels warning and restarts full interval");
}
Setup();Projectile.Shots.Clear();var phaseLockedTablet=new HeavenTabletGuardian{NPC=Main.npc[0]};Main.player[0].Center=new(500,500);phaseLockedTablet.NPC.ai[2]=240;phaseLockedTablet.UpdateTabletJudgment(Main.player[0],false,false);
for(int frame=1;frame<60;frame++)phaseLockedTablet.UpdateTabletJudgment(Main.player[0],true,true);
Check(Projectile.Shots.Count==2,"Tablet phase transition never adds unpreviewed columns");
foreach(float badClock in new[]{float.NaN,float.PositiveInfinity,-1f,61f,0.5f})foreach(int mode in new[]{0,1,2}) {
 Setup();Main.netMode=mode;Projectile.Shots.Clear();var tablet=new HeavenTabletGuardian{NPC=Main.npc[0]};tablet.NPC.ai[1]=badClock;tablet.NPC.velocity=new(3,4);int tabletCooldown=0;
 Check(tablet.UpdateTabletJudgment(Main.player[0],false,false)&&tablet.NPC.velocity==Vector2.Zero&&!tablet.CanHitPlayer(Main.player[0],ref tabletCooldown),"Tablet malformed warning is harmless");
 Check(Projectile.Shots.Count==0&&tablet.NPC.netUpdate==(mode!=1),"Tablet malformed state resets only on authority");
}
foreach(byte badRows in new byte[]{0,4,255}) {
 Setup();var tablet=new HeavenTabletGuardian{NPC=Main.npc[0]};tablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(badRows))));int tabletCooldown=0;
 Check(!tablet.CanHitPlayer(Main.player[0],ref tabletCooldown),"Tablet malformed density packet cannot allow contact");
}
Setup();Main.netMode=1;Projectile.Shots.Clear();var waitingTablet=new HeavenTabletGuardian{NPC=Main.npc[0]};waitingTablet.NPC.ai[0]=1000;waitingTablet.NPC.ai[3]=1000;waitingTablet.NPC.ai[1]=30;waitingTablet.NPC.ai[2]=240;
for(int frame=0;frame<120;frame++)waitingTablet.UpdateTabletJudgment(Main.player[0],false,false);
Check(waitingTablet.NPC.ai[1]==30&&Projectile.Shots.Count==0,"Tablet client never advances countdown or creates beams");
Main.dedServ=false;var tabletBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();waitingTablet.PreDraw(tabletBatch,Vector2.Zero,default);Check(tabletBatch.Calls==5,"Tablet draws two safe edges, two columns and read bar");Main.dedServ=true;waitingTablet.PreDraw(tabletBatch,Vector2.Zero,default);Check(tabletBatch.Calls==5,"Tablet dedicated server skips rendering");
foreach (int side in new[] { -1, 1 })
foreach (int distance in new[] { 143, 144 })
{
    Setup();
    Main.dedServ = false;
    Projectile.Positions.Clear();
    var edgeTablet = new HeavenTabletGuardian { NPC = Main.npc[0] };
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Player actor = Main.player[0];
    actor.Center = side < 0 ? new Vector2(distance, 8f) : world - new Vector2(distance, 8f);
    edgeTablet.NPC.ai[2] = 120;
    edgeTablet.UpdateTabletJudgment(actor, true, true);
    var edgePreview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
    edgeTablet.PreDraw(edgePreview, default, default);
    var previewedColumns = edgePreview.Draws.Where(draw => draw.Scale == new Vector2(32f, 480f))
        .Select(draw => draw.Position + new Vector2(16f, 240f)).OrderBy(center => center.X).ToArray();
    actor.Center += new Vector2(0f, side * 80f);
    for (int tick = 1; tick < HeavenTabletGuardian.JudgmentWarningTicks; tick++)
        edgeTablet.UpdateTabletJudgment(actor, true, true);
    float expectedY = side < 0 ? 32f : world.Y - 32f;
    Check(previewedColumns.Length == (distance == 144 ? 4 : 3) && previewedColumns.All(center => center.Y == expectedY
        && center.X >= 32f && center.X <= world.X - 32f),
        "Tablet preview skips only unavailable horizontal anchors and clamps vertical centers");
    Check(Projectile.Positions.OrderBy(center => center.X).SequenceEqual(previewedColumns),
        "Tablet edge release matches each previewed column despite target movement");
}

foreach(byte density in new byte[]{1,2,3}) {
 Setup();Main.netMode=1;Main.dedServ=false;var replicaTablet=new HeavenTabletGuardian{NPC=Main.npc[0]};replicaTablet.NPC.ai[1]=30;replicaTablet.NPC.ai[0]=1000;replicaTablet.NPC.ai[3]=1200;replicaTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(density))));
 var preview=new Microsoft.Xna.Framework.Graphics.SpriteBatch();replicaTablet.PreDraw(preview,Vector2.Zero,default);Check(preview.Calls==3+2*density,"Tablet client preview uses replicated locked density");
 using var saved=new MemoryStream();replicaTablet.SendExtraAI(new BinaryWriter(saved));bool rejected=false;try{replicaTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream()));}catch(EndOfStreamException){rejected=true;}using var after=new MemoryStream();replicaTablet.SendExtraAI(new BinaryWriter(after));Check(rejected&&saved.ToArray().SequenceEqual(after.ToArray()),"Tablet truncated density packet preserves prior state");
}

HeavenTabletGuardian SealArena(){Setup();Collision.SpawnBlocked=Collision.SpawnLava=false;Collision.BlockedSamples=0;var boss=new HeavenTabletGuardian{NPC=Main.npc[0]};boss.NPC.Center=new(1000,1000);Main.player[0].Center=new(1200,1000);return boss;}
byte[] SealPacket(HeavenTabletGuardian boss){using var stream=new MemoryStream();boss.SendExtraAI(new BinaryWriter(stream));return stream.ToArray();}
foreach(int mode in new[]{0,2}) {
 var tablet=SealArena();Main.netMode=mode;int sealCooldown=0;
 for(int frame=1;frame<=45;frame++){Check(tablet.UpdateTabletSeals(Main.player[0],true,false),"Seal ritual pauses ordinary AI");Check(!tablet.CanHitPlayer(Main.player[0],ref sealCooldown),"Seal ritual is harmless");Check(tablet.NPC.dontTakeDamage==(frame==45)&&tablet.NPC.immortal==(frame==45),"Seal shield only enabled after full creation");Check(NPC.Calls==(frame<45?0:4),"Seals create only after 45 warning frames");}
 var marks=Main.npc.Where(n=>n.ModNPC is XianXia.Content.NPCs.Enemies.HeavenTabletSealNPC).OrderBy(n=>n.ai[1]).Select(n=>(XianXia.Content.NPCs.Enemies.HeavenTabletSealNPC)n.ModNPC).ToArray();
 Check(marks.Length==4&&marks.All(m=>m.NPC.netUpdate),"Seals all synchronize successful creation");
 tablet.BreakSeal(marks[3]);Check(SealPacket(tablet)[12]==0&&tablet.NPC.dontTakeDamage,"Wrong seal order cannot break shield");
 for(int order=0;order<4;order++){Check(tablet.IsCurrentSeal(marks[order]),"Only current seal is selected");tablet.BreakSeal(marks[order]);marks[order].NPC.active=false;Check(SealPacket(tablet)[12]==order+1,"Ordered seal advances once");tablet.BreakSeal(marks[order]);Check(SealPacket(tablet)[12]==order+1,"Duplicate seal event does not advance twice");Check(tablet.NPC.dontTakeDamage==(order<3)&&tablet.NPC.immortal==(order<3),"Last seal removes boss immunity");}
 for(int frame=0;frame<45;frame++){Check(tablet.UpdateTabletSeals(Main.player[0],true,false),"Seal break recovery lasts 45 frames");Check(!tablet.CanHitPlayer(Main.player[0],ref sealCooldown),"Seal break final recovery frame harmless");}
 Check(!tablet.UpdateTabletSeals(Main.player[0],true,false)&&NPC.Calls==4,"Seal phase occurs only once per encounter");
}
foreach(int capacity in new[]{0,1,2,3}) {
 var tablet=SealArena();foreach(var occupied in Main.npc.Skip(capacity+1)){occupied.active=true;occupied.type=8;}
 for(int frame=0;frame<45;frame++)tablet.UpdateTabletSeals(Main.player[0],true,false);
 Check(!tablet.NPC.dontTakeDamage&&!tablet.NPC.immortal&&Main.npc.All(n=>n.type!=7||!n.active),"Partial capacity failure removes all partial seals and releases boss");
 int attempts=NPC.Calls;for(int frame=0;frame<100;frame++)tablet.UpdateTabletSeals(Main.player[0],true,false);Check(NPC.Calls==attempts,"Failed shield never repeatedly fills NPC capacity");
}
foreach(bool lava in new[]{false,true}) {
 var tablet=SealArena();Collision.SpawnBlocked=!lava;Collision.SpawnLava=lava;for(int frame=0;frame<45;frame++)tablet.UpdateTabletSeals(Main.player[0],true,false);Check(!tablet.NPC.dontTakeDamage&&!tablet.NPC.immortal&&NPC.Calls==0,"Unsafe seal body cancels shield before creation");
}
foreach(int failure in new[]{-1,0,Main.maxNPCs,int.MaxValue}) {
 var tablet=SealArena();NPC.FailureResult=failure;for(int frame=0;frame<45;frame++)tablet.UpdateTabletSeals(Main.player[0],true,false);Check(!tablet.NPC.dontTakeDamage&&!tablet.NPC.immortal&&NPC.Calls==1,"Seal invalid slot return fails open without array access");
}
foreach(int loss in new[]{0,1,2}) {
 var tablet=SealArena();for(int frame=0;frame<45;frame++)tablet.UpdateTabletSeals(Main.player[0],true,false);var missing=Main.npc[2];if(loss==0)missing.active=false;else if(loss==1)missing.life=0;else missing.ModNPC=new Terraria.ModLoader.ModNPC();tablet.UpdateTabletSeals(Main.player[0],true,false);
 Check(!tablet.NPC.dontTakeDamage&&!tablet.NPC.immortal,"Lost or replaced seal cannot leave permanent shield");Check(loss!=2||missing.active,"Cleanup never deactivates reused foreign NPC slot");
}
var timedTablet=SealArena();for(int frame=0;frame<45;frame++)timedTablet.UpdateTabletSeals(Main.player[0],true,false);for(int elapsed=1;elapsed<=1800;elapsed++){timedTablet.UpdateTabletSeals(Main.player[0],true,false);Check(timedTablet.NPC.dontTakeDamage==(elapsed<1800)&&timedTablet.NPC.immortal==(elapsed<1800),"Seal shield hard timeout at 1800 authority frames");}
var cancelledTablet=SealArena();cancelledTablet.UpdateTabletSeals(Main.player[0],true,false);Main.player[0]=new(){Center=new(1200,1000)};cancelledTablet.UpdateTabletSeals(Main.player[0],true,false);Check(NPC.Calls==0&&!cancelledTablet.NPC.dontTakeDamage,"Seal warning target replacement cancels before immunity");
var deferredTablet=SealArena();deferredTablet.NPC.ai[1]=30;Check(!deferredTablet.UpdateTabletSeals(Main.player[0],true,false)&&NPC.Calls==0,"Seal ritual never interrupts existing judgment");var skippedTablet=SealArena();Check(!skippedTablet.UpdateTabletSeals(Main.player[0],true,true),"Direct jump to final phase does not force second-phase shield");
foreach (var (state, timer, expectedContact) in new[] { (0, 0, true), (1, 44, false), (2, 1800, true), (3, 45, false), (3, 0, true) })
{
    var receiver = SealArena();
    Main.netMode = NetmodeID.MultiplayerClient;
    int contactSlot = 0;
    Check(receiver.CanHitPlayer(Main.player[0], ref contactSlot), "Fresh tablet receiver has ordinary contact before sync");
    short[] indexedSeals = [1, 2, 3, 4];
    receiver.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(1, (byte)state, (short)timer, 0, indexedSeals))));
    Check(receiver.CanHitPlayer(Main.player[0], ref contactSlot) == expectedContact,
        "Tablet accepts the synchronized seal contact policy before running AI");
}
var packetTablet=SealArena();var completePacket=SealPacket(packetTablet);for(int length=0;length<21;length++){bool rejected=false;try{packetTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(completePacket[..length])));}catch(EndOfStreamException){rejected=true;}Check(rejected&&SealPacket(packetTablet).SequenceEqual(completePacket),"Every truncated parent packet preserves judgment and seal state atomically");}
foreach(short[] slots in new[]{new short[]{1,1,3,4},new short[]{0,2,3,4},new short[]{1,2,3,20},new short[]{-1,2,3,4}}){packetTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(1,2,1800,0,slots))));Check(!packetTablet.NPC.dontTakeDamage&&!packetTablet.NPC.immortal,"Malformed shield slots cannot enable invulnerability");}
Main.netMode=1;packetTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(1,1,44))));var waitingPacket=SealPacket(packetTablet);for(int frame=0;frame<120;frame++)packetTablet.UpdateTabletSeals(Main.player[0],true,false);Check(SealPacket(packetTablet).SequenceEqual(waitingPacket)&&!packetTablet.NPC.dontTakeDamage,"Client seal warning never advances or creates immunity");Main.dedServ=false;var sealPreview=new Microsoft.Xna.Framework.Graphics.SpriteBatch();packetTablet.PreDraw(sealPreview,Vector2.Zero,default);Check(sealPreview.Calls==5,"Seal ritual previews four bodies and progress bar");Main.dedServ=true;

Main.netMode=1;packetTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(1,2,1800,0,new short[]{1,2,3,4}))));Check(packetTablet.NPC.dontTakeDamage&&packetTablet.NPC.immortal,"Client shield packet enables both damage protections");packetTablet.ReceiveExtraAI(new BinaryReader(new MemoryStream(TabletWire(1,3,45,4,new short[]{1,2,3,4}))));Check(!packetTablet.NPC.dontTakeDamage&&!packetTablet.NPC.immortal,"Client shield completion packet releases both protections");

foreach(int mode in new[]{0,2})foreach(int phase in new[]{0,1,2}) {
 Setup();Main.netMode=mode;Main.dedServ=true;Collision.SpawnBlocked=Collision.SpawnLava=false;Collision.BlockedSamples=0;Collision.Blocked=false;Projectile.Shots.Clear();Projectile.Positions.Clear();var inspector=new BrokenHeavenInspector{NPC=Main.npc[0]};inspector.NPC.Center=new(1000,1000);var target=Main.player[0];target.Center=new(1200,1300);int lawCooldown=0;int interval=phase==2?180:phase==1?240:300;
 for(int law=0;law<2;law++) {
  target.Center += new Vector2(.25f, .5f);
  inspector.NPC.ai[2]=interval-60;int previousShots=Projectile.Shots.Count;float lockedX=MathF.Floor(target.Center.X),lockedY=MathF.Floor(target.Center.Y);
  var decreePreview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
  for(int frame=1;frame<=60;frame++){Check(inspector.UpdateInspectorDecree(target,phase>=1,phase==2),"Inspector decree pauses ordinary attacks");if(frame==1){Main.dedServ=false;inspector.PreDraw(decreePreview,Vector2.Zero,default);Main.dedServ=true;}Check(inspector.NPC.ai[1]==(law==0?60-frame:frame-60),"Inspector signed 60-frame law countdown");Check(!inspector.CanHitPlayer(target,ref lawCooldown)&&inspector.NPC.velocity==Vector2.Zero,"Inspector decree stationary and harmless");Check(inspector.NPC.ai[0]==lockedX&&inspector.NPC.ai[3]==lockedY,"Inspector locks decree area despite target movement");Check(Projectile.Shots.Count==previousShots+(frame<60?0:law+1+(phase==2?1:0)),"Inspector exact leave/return beam count only after warning");target.Center+=new Vector2(1,1);}
  var areas=Projectile.Positions.Skip(previousShots).Take(law+1).ToArray();Check(areas.All(p=>p.Y==lockedY)&&(law==0?areas.Single().X==lockedX:areas.Select(p=>p.X).Order().SequenceEqual(new[]{lockedX-112,lockedX+112})),"Inspector distinct center-danger and center-safe layouts");
  Check(decreePreview.Draws.Where(draw => draw.Scale == new Vector2(64f, 480f))
      .Select(draw => draw.Position + new Vector2(32f, 240f)).SequenceEqual(areas),
      "Inspector warning matches all beam centers in both decrees after a fractional target lock");
  for(int frame=1;frame<=45;frame++){Check(inspector.UpdateInspectorDecree(target,phase>=1,phase==2),"Inspector recovery lasts 45 frames");Check(!inspector.CanHitPlayer(target,ref lawCooldown),"Inspector final recovery frame stays harmless");Check(inspector.NPC.ai[2]==-45+frame,"Inspector recovery clock reaches exact boundary");}
  Check(!inspector.UpdateInspectorDecree(target,phase>=1,phase==2),"Inspector resumes ordinary behavior next frame");
 }
 Check(NPC.Calls==(phase==0?0:2),"Inspector puppet quota remains two across both laws");
}
foreach(int capacity in new[]{0,1}){Setup();var inspector=new BrokenHeavenInspector{NPC=Main.npc[0]};inspector.NPC.Center=new(1000,1000);foreach(var npc in Main.npc.Skip(capacity+1)){npc.active=true;npc.type=8;}inspector.SpawnInspectorPuppets();Check(Main.npc.Count(n=>n.type==7)==capacity,"Inspector keeps partial successful puppet quota");foreach(var npc in Main.npc.Where(n=>n.type==8))npc.active=false;inspector.SpawnInspectorPuppets();Check(Main.npc.Count(n=>n.type==7)==2,"Inspector fills only missing quota after capacity clears");foreach(var npc in Main.npc.Where(n=>n.type==7))npc.active=false;int calls=NPC.Calls;inspector.SpawnInspectorPuppets();Check(NPC.Calls==calls,"Inspector killed puppets never replenish quota");}
foreach(bool objectChange in new[]{false,true}){Setup();Projectile.Shots.Clear();var inspector=new BrokenHeavenInspector{NPC=Main.npc[0]};inspector.NPC.ai[2]=240;inspector.UpdateInspectorDecree(Main.player[0],false,false);if(objectChange)Main.player[0]=new();else inspector.NPC.target=1;inspector.UpdateInspectorDecree(Main.player[inspector.NPC.target],false,false);Check(inspector.NPC.ai.All(v=>v==0)&&inspector.NPC.netUpdate&&Projectile.Shots.Count==0,"Inspector target replacement cancels old law and full interval restarts");}
Setup();Projectile.Shots.Clear();var transitionedInspector=new BrokenHeavenInspector{NPC=Main.npc[0]};transitionedInspector.NPC.Center=new(1000,1000);transitionedInspector.NPC.ai[2]=240;transitionedInspector.UpdateInspectorDecree(Main.player[0],false,false);for(int frame=1;frame<60;frame++)transitionedInspector.UpdateInspectorDecree(Main.player[0],true,true);Check(NPC.Calls==0,"Inspector phase transition cannot spawn puppets without birth preview");
foreach(float invalidClock in new[]{float.NaN,float.PositiveInfinity,-61f,61f,0.5f})foreach(int mode in new[]{0,1,2}){Setup();Main.netMode=mode;var inspector=new BrokenHeavenInspector{NPC=Main.npc[0]};inspector.NPC.ai[1]=invalidClock;int lawCooldown=0;Check(inspector.UpdateInspectorDecree(Main.player[0],false,false)&&!inspector.CanHitPlayer(Main.player[0],ref lawCooldown),"Inspector malformed law is harmless");Check(inspector.NPC.netUpdate==(mode!=1),"Inspector malformed clock resets only on authority");}
Setup();Main.netMode=1;Main.dedServ=false;CombatText.Calls=0;var remoteInspector=new BrokenHeavenInspector{NPC=Main.npc[0]};remoteInspector.NPC.ai[0]=1000;remoteInspector.NPC.ai[3]=1000;remoteInspector.NPC.ai[1]=30;remoteInspector.NPC.ai[2]=240;for(int frame=0;frame<60;frame++)remoteInspector.UpdateInspectorDecree(Main.player[0],false,false);Check(remoteInspector.NPC.ai[1]==30&&CombatText.Calls==1&&CombatText.LastText.EndsWith("LeaveCenter"),"Inspector client does not advance warning and announces once");var lawPreview=new Microsoft.Xna.Framework.Graphics.SpriteBatch();remoteInspector.PreDraw(lawPreview,Vector2.Zero,default);Check(lawPreview.Calls==4,"Inspector leave decree renders center hazard, safe edges and progress");remoteInspector.NPC.ai[1]=-30;remoteInspector.UpdateInspectorDecree(Main.player[0],false,false);Check(CombatText.Calls==2&&CombatText.LastText.EndsWith("ReturnToCenter"),"Inspector alternate law announces different instruction");lawPreview=new();remoteInspector.PreDraw(lawPreview,Vector2.Zero,default);Check(lawPreview.Calls==5,"Inspector return decree renders twin hazards");Main.dedServ=true;
using(var packet=new MemoryStream()){remoteInspector.SendExtraAI(new BinaryWriter(packet));bool rejected=false;try{remoteInspector.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));}catch(EndOfStreamException){rejected=true;}using var after=new MemoryStream();remoteInspector.SendExtraAI(new BinaryWriter(after));Check(rejected&&packet.ToArray().SequenceEqual(after.ToArray()),"Inspector truncated quota/preview packet preserves both fields");}

foreach (int sign in new[] { -1, 1 })
{
    Setup();
    Main.dedServ = false;
    var edgeInspector = new BrokenHeavenInspector { NPC = Main.npc[0] };
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Player actor = Main.player[0];
    actor.Center = sign < 0 ? new Vector2(8f, 8f) : world - new Vector2(8f, 8f);
    edgeInspector.NPC.Center = actor.Center + new Vector2(-sign * 64f, -sign * 64f);
    foreach (bool returning in new[] { false, true })
    {
        Projectile.Positions.Clear();
        edgeInspector.NPC.ai[2] = 120f;
        edgeInspector.UpdateInspectorDecree(actor, false, true);
        var preview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
        edgeInspector.PreDraw(preview, Vector2.Zero, default);
        Vector2 expected = returning ? actor.Center + new Vector2(-sign * 112f, -sign * 24f)
            : sign < 0 ? new Vector2(32f, 32f) : world - new Vector2(32f, 32f);
        Check(preview.Draws.Where(draw => draw.Scale == new Vector2(64f, 480f))
            .Select(draw => draw.Position + new Vector2(32f, 240f)).SequenceEqual(new[] { expected }),
            "Inspector previews the playable center or inward flank at the world edge");
        edgeInspector.NPC.Center += new Vector2(-sign * 16f, 0f);
        for (int frame = 1; frame < BrokenHeavenInspector.DecreeWarningTicks; frame++)
            edgeInspector.UpdateInspectorDecree(actor, false, true);
        Check(Projectile.Positions.SequenceEqual(new[] { expected }),
            "Inspector releases the previewed edge beam and cancels the displaced blade");
        for (int frame = 0; frame < BrokenHeavenInspector.DecreeRecoveryTicks; frame++)
            edgeInspector.UpdateInspectorDecree(actor, false, true);
    }
}
foreach(bool finalAtStart in new[]{false,true}) {
 Setup();var bladeInspector=new BrokenHeavenInspector{NPC=Main.npc[0]};bladeInspector.NPC.Center=new(1000,1000);bladeInspector.NPC.ai[2]=240;
 Projectile.Shots.Clear();Projectile.Positions.Clear();bladeInspector.UpdateInspectorDecree(Main.player[0],true,finalAtStart);
 using var bladePacket=new MemoryStream();bladeInspector.SendExtraAI(new BinaryWriter(bladePacket));Check(bladePacket.Length==11&&bladePacket.ToArray()[10]==(finalAtStart?1:0),"Inspector captures final blade eligibility in complete packet");
 Main.dedServ=false;var bladePreview=new Microsoft.Xna.Framework.Graphics.SpriteBatch();bladeInspector.PreDraw(bladePreview,Vector2.Zero,default);Check(bladePreview.Calls==(finalAtStart?6:5),"Inspector blade adds warned close range body");Main.dedServ=true;
 for(int bladeFrame=1;bladeFrame<60;bladeFrame++)bladeInspector.UpdateInspectorDecree(Main.player[0],true,!finalAtStart);
 Check(Projectile.Shots.Count==(finalAtStart?2:1),"Inspector health transition cannot add or remove captured blade");
 if(finalAtStart)Check(Projectile.Positions.Last()==bladeInspector.NPC.Center,"Inspector blade releases at frozen boss position");
 var bladeState=bladePacket.ToArray();for(int bladeLength=0;bladeLength<11;bladeLength++) {using var beforeBlade=new MemoryStream();bladeInspector.SendExtraAI(new BinaryWriter(beforeBlade));try{bladeInspector.ReceiveExtraAI(new BinaryReader(new MemoryStream(bladeState[..bladeLength])));throw new Exception("truncated blade packet accepted");}catch(EndOfStreamException){}using var afterBlade=new MemoryStream();bladeInspector.SendExtraAI(new BinaryWriter(afterBlade));Check(beforeBlade.ToArray().SequenceEqual(afterBlade.ToArray()),"Inspector full blade read atomic");}
}

foreach(int corePhase in new[]{0,1,2})foreach(int coreMode in new[]{0,2}) {
 Setup();Main.netMode=coreMode;var core=new OldHeavenDaoCore{NPC=Main.npc[0]};core.NPC.Center=new(1000,1000);Main.player[0].Center=new(1200,1000);int coreCooldown=0;
 for(int coreModule=0;coreModule<3;coreModule++) {
  core.NPC.ai[2]=(corePhase==0?270:corePhase==1?210:150)-60;Projectile.Shots.Clear();Projectile.Positions.Clear();
  Vector2 coreLocked=Main.player[0].Center;
  var columnPreview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
  if (coreModule == 0) Main.player[0].Center += new Vector2(.75f, .5f);
  for(int coreFrame=1;coreFrame<=60;coreFrame++) {
   Check(core.UpdateCoreModule(Main.player[0],corePhase>=1,corePhase==2),"Core module consumes warning/release frame");
   if (coreModule == 0 && coreFrame == 1) {
    bool wasDedicated = Main.dedServ;
    Main.dedServ = false;
    core.PreDraw(columnPreview, Vector2.Zero, default);
    Main.dedServ = wasDedicated;
   }
   Check(core.NPC.ai[1]==60-coreFrame&&!core.CanHitPlayer(Main.player[0],ref coreCooldown)&&core.NPC.velocity==Vector2.Zero,"Core exact warning clock stationary/no contact");
   Check(core.NPC.ai[0]==coreLocked.X&&core.NPC.ai[3]==coreLocked.Y,"Core module target position remains locked");
   Check(coreFrame==60||Projectile.Shots.Count==0,"Core no release before full sixty-frame warning");Main.player[0].Center+=new Vector2(1,1);
  }
  int expectedCoreCount=coreModule==0?2*(corePhase+1):coreModule==1?(corePhase==0?9:corePhase==1?11:15):1;
  Check(Projectile.Shots.Count==expectedCoreCount,"Core phase/module exact release counts");
  if(coreModule==0)Check(Projectile.Positions.All(pos=>pos.Y==coreLocked.Y&&MathF.Abs(pos.X-coreLocked.X)>=112),"Core columns leave central safe corridor");
  if (coreModule == 0) Check(columnPreview.Draws.Where(draw => draw.Scale == new Vector2(32f, 480f))
      .Select(draw => draw.Position + new Vector2(16f, 240f)).SequenceEqual(Projectile.Positions),
      "Core column previews match released centers on a fractional target");
  if(coreModule==1){float gapAngle=(coreLocked-core.NPC.Center).ToRotation();Check(Projectile.Shots.All(shot=>MathF.Cos(shot.Velocity.ToRotation()-gapAngle)<MathF.Cos(MathHelper.TwoPi/12)),"Core ring leaves locked sixty-degree direction gap");}
  if(coreModule==2)Check(Projectile.Positions.Single()==coreLocked,"Core field uses warned point without velocity prediction");
  using var corePacket=new MemoryStream();core.SendExtraAI(new BinaryWriter(corePacket));Check(corePacket.ToArray().Take(5).SequenceEqual(new byte[]{(byte)coreModule,(byte)((coreModule+1)%3),(byte)(corePhase+1),(byte)(coreModule==1&&corePhase>0?1:0),(byte)(coreModule>0&&corePhase>0?1:0)}),"Core synchronizes module next module and captured density");
  int coreShots=Projectile.Shots.Count;
  for(int coreFrame=1;coreFrame<=45;coreFrame++){Check(core.UpdateCoreModule(Main.player[0],corePhase>=1,corePhase==2)&&core.NPC.ai[2]==-45+coreFrame,"Core exact recovery duration");Check(!core.CanHitPlayer(Main.player[0],ref coreCooldown)&&Projectile.Shots.Count==coreShots,"Core recovery last frame harmless and no stacked casts");}
  Check(!core.UpdateCoreModule(Main.player[0],corePhase>=1,corePhase==2),"Core resumes ordinary AI after recovery");
 }
}
foreach(bool replaceCorePlayer in new[]{false,true}) {
 Setup();var core=new OldHeavenDaoCore{NPC=Main.npc[0]};core.NPC.ai[2]=210;core.UpdateCoreModule(Main.player[0],false,false);Projectile.Shots.Clear();
 if(replaceCorePlayer)Main.player[0]=new();else core.NPC.target=1;
 Check(core.UpdateCoreModule(Main.player[core.NPC.target],false,false)&&core.NPC.ai.All(value=>value==0)&&core.NPC.netUpdate&&Projectile.Shots.Count==0,"Core target slot/object change cancels before release and restarts interval");
}
Setup();
Projectile.Shots.Clear();
var displacedCore = new OldHeavenDaoCore { NPC = Main.npc[0] };
displacedCore.NPC.Center = new Vector2(1000, 1000);
Main.player[0].Center = new Vector2(1200, 1000);
displacedCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[] { 0, 1, 1, 0, 0 }))));
displacedCore.NPC.ai[2] = 210;
Check(displacedCore.UpdateCoreModule(Main.player[0], false, false), "Core starts a ring warning");
for (int frame = 1; frame < OldHeavenDaoCore.ModuleWarningTicks - 1; frame++)
    displacedCore.UpdateCoreModule(Main.player[0], false, false);
displacedCore.NPC.Center += new Vector2(0f, 80f);
displacedCore.NPC.netUpdate = false;
Check(displacedCore.UpdateCoreModule(Main.player[0], false, false) && displacedCore.NPC.ai.All(value => value == 0)
    && displacedCore.NPC.netUpdate && Projectile.Shots.Count == 0,
    "Core displacement on the last warning frame cancels the shifted ring");
for (int frame = 0; frame < 210; frame++)
    Check(!displacedCore.UpdateCoreModule(Main.player[0], false, false), "Core waits its full interval after displacement");
for (int frame = 0; frame < OldHeavenDaoCore.ModuleWarningTicks; frame++)
    displacedCore.UpdateCoreModule(Main.player[0], false, false);
Check(Projectile.Shots.Count == 9, "Core rewarns and releases the same ring module from its new position");
Setup();
Projectile.Shots.Clear();
var restoredRing = new OldHeavenDaoCore { NPC = Main.npc[0] };
restoredRing.NPC.Center = new Vector2(1000, 1000);
restoredRing.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[] { 1, 1, 1, 0, 0 }))));
restoredRing.NPC.ai[0] = 1200;
restoredRing.NPC.ai[3] = 1000;
restoredRing.NPC.ai[1] = 1;
restoredRing.UpdateCoreModule(Main.player[0], false, false);
Check(Projectile.Shots.Count == 9 && restoredRing.NPC.ai[2] == -OldHeavenDaoCore.ModuleRecoveryTicks,
    "Core synchronized warning snapshot without an authority target binding still completes in the audit");
Setup();var coreWire=new OldHeavenDaoCore{NPC=Main.npc[0]};Main.player[0].Center=new(500,500);coreWire.NPC.ai[2]=210;coreWire.UpdateCoreModule(Main.player[0],false,false);
using(var fullCore=new MemoryStream()) {coreWire.SendExtraAI(new BinaryWriter(fullCore));for(int coreLength=0;coreLength<25;coreLength++){try{coreWire.ReceiveExtraAI(new BinaryReader(new MemoryStream(fullCore.ToArray()[..coreLength])));throw new Exception("truncated core packet accepted");}catch(EndOfStreamException){}using var afterCore=new MemoryStream();coreWire.SendExtraAI(new BinaryWriter(afterCore));Check(fullCore.ToArray().SequenceEqual(afterCore.ToArray()),"Core complete metadata read atomic");}}
Main.netMode=1;Projectile.Shots.Clear();float coreClientClock=coreWire.NPC.ai[1];for(int coreFrame=0;coreFrame<100;coreFrame++)coreWire.UpdateCoreModule(Main.player[0],false,false);Check(coreWire.NPC.ai[1]==coreClientClock&&Projectile.Shots.Count==0,"Core client waits without advancing or casting");
Main.dedServ=false;var coreDraw=new Microsoft.Xna.Framework.Graphics.SpriteBatch();coreWire.PreDraw(coreDraw,Vector2.Zero,default);Check(coreDraw.Calls==5,"Core columns preview hazards safe corridor and bar");Main.dedServ=true;
foreach(float badCoreClock in new[]{float.NaN,float.PositiveInfinity,-1f,61f,0.5f})foreach(int badCoreMode in new[]{0,1,2}) {Setup();Main.netMode=badCoreMode;var core=new OldHeavenDaoCore{NPC=Main.npc[0]};core.NPC.ai[1]=badCoreClock;int coreCooldown=0;Check(core.UpdateCoreModule(Main.player[0],false,false)&&!core.CanHitPlayer(Main.player[0],ref coreCooldown),"Core corrupt module clock harmless");Check(core.NPC.netUpdate==(badCoreMode!=1),"Core corrupt clock repairs only authority");}

Setup();var phaseLockedCore=new OldHeavenDaoCore{NPC=Main.npc[0]};Main.player[0].Center=new(500,500);phaseLockedCore.NPC.ai[2]=210;Projectile.Shots.Clear();phaseLockedCore.UpdateCoreModule(Main.player[0],false,false);for(int coreFrame=1;coreFrame<60;coreFrame++)phaseLockedCore.UpdateCoreModule(Main.player[0],true,true);Check(Projectile.Shots.Count==2,"Core phase transition retains warned column density");
foreach (int sign in new[] { -1, 1 })
foreach (byte module in new byte[] { 0, 1, 2 })
{
    Setup();
    Main.dedServ = false;
    XianXia.Common.Systems.DownedBossSystem.ChosenRoute = (XianXia.Common.Systems.DownedBossSystem.EndgameRoute)2;
    Projectile.Positions.Clear();
    var edgeCore = new OldHeavenDaoCore { NPC = Main.npc[0] };
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Player actor = Main.player[0];
    actor.Center = sign < 0 ? new Vector2(8f, 8f) : world - new Vector2(8f, 8f);
    edgeCore.NPC.Center = actor.Center + new Vector2(-sign * 64f, -sign * 64f);
    edgeCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[] { 0, module, 1, 0, 0 }))));
    edgeCore.NPC.ai[2] = 90f;
    edgeCore.UpdateCoreModule(actor, true, true);
    var preview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
    edgeCore.PreDraw(preview, Vector2.Zero, default);
    Vector2 size = module == 0 ? new(32f, 480f) : module == 1 ? new(480f, 32f) : new(96f, 96f);
    var centers = preview.Draws.Where(draw => draw.Scale == size).Select(draw => draw.Position + size * 0.5f).ToArray();
    Vector2[] expected = module == 0
        ? new[] { 112f, 176f, 240f }.Select(offset => actor.Center - new Vector2(sign * offset, sign * 24f)).ToArray()
        : new[] { actor.Center - (module == 1 ? new Vector2(sign * 24f, sign * 96f) : new Vector2(sign * 56f, sign * 56f)) };
    Check(centers.SequenceEqual(expected), "Core edge preview keeps inward attacks at their advertised positions");
    for (int tick = 1; tick < OldHeavenDaoCore.ModuleWarningTicks; tick++)
        edgeCore.UpdateCoreModule(actor, true, true);
    Check(Projectile.Positions.SequenceEqual(centers), "Core edge release matches the module preview");
}
Setup();Main.netMode=1;var invalidRemoteCore=new OldHeavenDaoCore{NPC=Main.npc[0]};invalidRemoteCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[]{255,255,0,255,255}))));int invalidCoreCooldown=0;Check(invalidRemoteCore.UpdateCoreModule(Main.player[0],false,false)&&!invalidRemoteCore.CanHitPlayer(Main.player[0],ref invalidCoreCooldown),"Core malformed metadata stays harmless on client");
invalidRemoteCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[]{0,0,1,0,0}))));Check(!invalidRemoteCore.UpdateCoreModule(Main.player[0],false,false),"Core valid later packet restores idle client");
Main.netMode=0;Collision.Blocked=true;Check(!invalidRemoteCore.CanHitPlayer(Main.player[0],ref invalidCoreCooldown),"Core idle contact respects walls");Collision.Blocked=false;

foreach(byte battleRoute in new byte[]{1,2,3})foreach(int routeMode in new[]{0,2})foreach(int routePhase in new[]{1,2}) {
 Setup();Main.netMode=routeMode;XianXia.Common.Systems.DownedBossSystem.ChosenRoute=(XianXia.Common.Systems.DownedBossSystem.EndgameRoute)battleRoute;
 var routeCore=new OldHeavenDaoCore{NPC=Main.npc[0]};routeCore.NPC.Center=new(1000,1000);Main.player[0].Center=new(1200,1000);routeCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[]{0,1,1,0,0}))));routeCore.NPC.ai[2]=150;Projectile.Shots.Clear();Projectile.Positions.Clear();
 if (battleRoute == 2) Main.player[0].Center += new Vector2(.75f, .5f);
 routeCore.UpdateCoreModule(Main.player[0],true,routePhase==2);using var routePreview=new MemoryStream();routeCore.SendExtraAI(new BinaryWriter(routePreview));Check(routePreview.Length==25&&routePreview.ToArray()[3]==battleRoute,"Core snapshots selected world route at warning start");
 Main.dedServ=false;var routeDrawing=new Microsoft.Xna.Framework.Graphics.SpriteBatch();routeCore.PreDraw(routeDrawing,Vector2.Zero,default);Check(routeDrawing.Calls==(battleRoute==1?3:5),"Core route-specific warning matches wide gap horizontal corridor or twin gaps");Main.dedServ=true;
 XianXia.Common.Systems.DownedBossSystem.ChosenRoute=(XianXia.Common.Systems.DownedBossSystem.EndgameRoute)(battleRoute%3+1);
 for(int routeFrame=1;routeFrame<60;routeFrame++)routeCore.UpdateCoreModule(Main.player[0],true,routePhase==2);
 int expectedRouteShots=battleRoute==2?2:battleRoute==1?(routePhase==1?11:15):(routePhase==1?10:14);
 Check(Projectile.Shots.Count==expectedRouteShots,"Core captured route release count ignores later world route change");
 if(battleRoute==2)Check(Projectile.Positions.Select(pos=>pos.Y).Order().SequenceEqual(new[]{904f,1096f})&&Projectile.Positions.All(pos=>pos.X==1200),"Core sever route horizontal pair has locked center and central safe lane");
 if (battleRoute == 2) Check(routeDrawing.Draws.Where(draw => draw.Scale == new Vector2(480f, 32f))
     .Select(draw => draw.Position + new Vector2(240f, 16f)).SequenceEqual(Projectile.Positions),
     "Core severance blade previews match released centers on a fractional target");
 if(battleRoute!=2){float safeAngle=0;float halfGap=MathHelper.TwoPi/(battleRoute==1?8:12);Check(Projectile.Shots.All(shot=>MathF.Cos(shot.Velocity.ToRotation()-safeAngle)<MathF.Cos(halfGap)),"Core route ring primary gap safe");if(battleRoute==3)Check(Projectile.Shots.All(shot=>MathF.Cos(shot.Velocity.ToRotation()-MathHelper.TwoPi/2)<MathF.Cos(halfGap)),"Core star route opposing gap safe");}
 for(int routeLength=0;routeLength<25;routeLength++){using var beforeRoute=new MemoryStream();routeCore.SendExtraAI(new BinaryWriter(beforeRoute));try{routeCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(routePreview.ToArray()[..routeLength])));throw new Exception("truncated core route accepted");}catch(EndOfStreamException){}using var afterRoute=new MemoryStream();routeCore.SendExtraAI(new BinaryWriter(afterRoute));Check(beforeRoute.ToArray().SequenceEqual(afterRoute.ToArray()),"Core route packet truncation atomic");}
}
Setup();var unchosenRouteCore=new OldHeavenDaoCore{NPC=Main.npc[0]};
for(byte routeCycle=0;routeCycle<3;routeCycle++) {
 unchosenRouteCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[]{0,1,1,0,routeCycle}))));unchosenRouteCore.NPC.ai[0]=unchosenRouteCore.NPC.ai[1]=unchosenRouteCore.NPC.ai[3]=0;unchosenRouteCore.NPC.ai[2]=150;
 unchosenRouteCore.UpdateCoreModule(Main.player[0],true,false);using var unchosenWire=new MemoryStream();unchosenRouteCore.SendExtraAI(new BinaryWriter(unchosenWire));Check(unchosenWire.ToArray()[3]==routeCycle+1,"Core first victory route unset demonstrates all three routes");
 Projectile.Shots.Clear();for(int routeFrame=1;routeFrame<60;routeFrame++)unchosenRouteCore.UpdateCoreModule(Main.player[0],true,false);using var completedUnchosen=new MemoryStream();unchosenRouteCore.SendExtraAI(new BinaryWriter(completedUnchosen));Check(completedUnchosen.ToArray()[4]==(routeCycle+1)%3,"Core demonstration cycle only advances at release");
}
Setup();Main.netMode=1;Main.dedServ=false;CombatText.Calls=0;var clientRouteCore=new OldHeavenDaoCore{NPC=Main.npc[0]};clientRouteCore.NPC.ai[1]=30;clientRouteCore.ReceiveExtraAI(new BinaryReader(new MemoryStream(CorePayload(new byte[]{1,1,2,3,0}))));for(int clientRouteFrame=0;clientRouteFrame<100;clientRouteFrame++)clientRouteCore.UpdateCoreModule(Main.player[0],true,false);Check(CombatText.Calls==1&&CombatText.LastText.EndsWith("AcceptStarAbyss")&&clientRouteCore.NPC.ai[1]==30,"Core client route instruction once while waiting");Main.dedServ=true;

OldHeavenDaoCore ArchiveBoss() {Setup();var boss=new OldHeavenDaoCore{NPC=Main.npc[0]};boss.NPC.ModNPC=boss;boss.NPC.Center=new(1000,1000);Main.player[0].Center=new(1200,1000);return boss;}
foreach(int archiveMode in new[]{0,2})foreach(int[] archiveOrder in new[]{new[]{0,1,2,3},new[]{3,1,0,2},new[]{2,0,3,1}}) {
 var archiveBoss=ArchiveBoss();Main.netMode=archiveMode;int archiveCooldown=0;
 for(int archiveFrame=1;archiveFrame<=60;archiveFrame++){Check(archiveBoss.UpdateCoreArchives(Main.player[0],true,true),"Core archive warning consumes frame");Check(!archiveBoss.CanHitPlayer(Main.player[0],ref archiveCooldown)&&archiveBoss.NPC.velocity==Vector2.Zero,"Core archive warning no contact stationary");Check(archiveFrame==60||NPC.Calls==0,"Core archive no early locks");Check(archiveBoss.NPC.immortal==(archiveFrame==60)&&archiveBoss.NPC.dontTakeDamage==(archiveFrame==60),"Core archive shield only after complete birth");}
 var archiveLocks=Main.npc.Where(npc=>npc.active&&npc.ModNPC is XianXia.Content.NPCs.Enemies.CoreArchiveLockNPC).Select(npc=>(XianXia.Content.NPCs.Enemies.CoreArchiveLockNPC)npc.ModNPC).ToArray();Check(archiveLocks.Length==4&&archiveLocks.All(child=>archiveBoss.IsActiveArchive(child)),"Core all four archive locks immediately breakable");
 foreach(int archiveIndex in archiveOrder){var child=archiveLocks.Single(child=>child.Index==archiveIndex);child.NPC.life=0;archiveBoss.BreakArchive(child);child.NPC.active=false;Check(!archiveBoss.IsActiveArchive(child),"Core broken archive cannot be broken twice");}
 Check(!archiveBoss.NPC.immortal&&!archiveBoss.NPC.dontTakeDamage&&archiveLocks.All(child=>!child.NPC.active),"Core unordered final break clears shield and all locks");
 for(int archiveFrame=1;archiveFrame<=45;archiveFrame++)Check(archiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&!archiveBoss.CanHitPlayer(Main.player[0],ref archiveCooldown),"Core archive exact harmless recovery including last frame");Check(!archiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&NPC.Calls==4,"Core archives occur only once per battle");
}
foreach(int archiveCapacity in new[]{0,1,2,3}) {var archiveBoss=ArchiveBoss();foreach(var npc in Main.npc.Skip(archiveCapacity+1)){npc.active=true;npc.type=8;}for(int frame=0;frame<60;frame++)archiveBoss.UpdateCoreArchives(Main.player[0],true,true);Check(!archiveBoss.NPC.immortal&&!archiveBoss.NPC.dontTakeDamage&&!Main.npc.Any(npc=>npc.active&&npc.ModNPC is XianXia.Content.NPCs.Enemies.CoreArchiveLockNPC),"Core partial lock creation cleans owned entities without invulnerability");}
foreach(bool badArchiveTerrain in new[]{false,true}) {var archiveBoss=ArchiveBoss();Collision.SpawnBlocked=badArchiveTerrain;Collision.SpawnLava=!badArchiveTerrain;for(int frame=0;frame<60;frame++)archiveBoss.UpdateCoreArchives(Main.player[0],true,true);Check(!archiveBoss.NPC.immortal&&NPC.Calls==0,"Core blocked/lava archive body prevents shield");Collision.SpawnBlocked=Collision.SpawnLava=false;}
foreach(int archiveFailure in new[]{0,1,2}) {var archiveBoss=ArchiveBoss();for(int frame=0;frame<60;frame++)archiveBoss.UpdateCoreArchives(Main.player[0],true,true);if(archiveFailure==0)Main.npc[1].active=false;else if(archiveFailure==1)Main.npc[1].ModNPC=new();if(archiveFailure<2)Check(archiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&!archiveBoss.NPC.immortal,"Core missing/replaced lock fails open");else{for(int frame=1;frame<1800;frame++)Check(!archiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&archiveBoss.NPC.immortal,"Core archive bounded shield active before timeout");Check(archiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&!archiveBoss.NPC.immortal,"Core archive timeout releases shield");}}
var replacedArchiveBoss=ArchiveBoss();replacedArchiveBoss.UpdateCoreArchives(Main.player[0],true,true);Main.player[0]=new();Check(replacedArchiveBoss.UpdateCoreArchives(Main.player[0],true,true)&&NPC.Calls==0&&!replacedArchiveBoss.NPC.immortal,"Core changed target cancels archive creation");
var archiveWireBoss=ArchiveBoss();archiveWireBoss.UpdateCoreArchives(Main.player[0],true,true);using(var archiveWire=new MemoryStream()){archiveWireBoss.SendExtraAI(new BinaryWriter(archiveWire));Check(archiveWire.Length==25,"Core complete module/archive packet twenty five bytes");for(int archiveLength=0;archiveLength<25;archiveLength++){try{archiveWireBoss.ReceiveExtraAI(new BinaryReader(new MemoryStream(archiveWire.ToArray()[..archiveLength])));throw new Exception("truncated archive accepted");}catch(EndOfStreamException){}using var archiveAfter=new MemoryStream();archiveWireBoss.SendExtraAI(new BinaryWriter(archiveAfter));Check(archiveAfter.ToArray().SequenceEqual(archiveWire.ToArray()),"Core archive/module packet atomic");}}
Main.netMode=1;int archiveClientCalls=NPC.Calls;for(int frame=0;frame<100;frame++)Check(archiveWireBoss.UpdateCoreArchives(Main.player[0],true,true),"Core client waits archive warning");Check(NPC.Calls==archiveClientCalls,"Core client never creates archive locks");
Main.dedServ=false;var archivePreview=new Microsoft.Xna.Framework.Graphics.SpriteBatch();archiveWireBoss.PreDraw(archivePreview,Vector2.Zero,default);Check(archivePreview.Calls==5,"Core archive shows four bodies and full warning bar");Main.dedServ=true;

foreach(int compressionFailure in new[]{-1,Main.maxProjectiles,int.MaxValue}) {var compressionBoss=ArchiveBoss();Projectile.FailureResult=compressionFailure;for(int frame=0;frame<60;frame++)compressionBoss.UpdateCoreArchives(Main.player[0],true,true);Check(!compressionBoss.NPC.immortal&&!compressionBoss.NPC.dontTakeDamage&&!Main.npc.Any(npc=>npc.active&&npc.ModNPC is XianXia.Content.NPCs.Enemies.CoreArchiveLockNPC),"Core compression capacity failure clears archive locks and shield");}Projectile.FailureResult=int.MinValue;
foreach(int interval in new[]{150,190,240}) {
 Setup();var jiao=new ThunderMarshJiao{NPC=Main.npc[0]};jiao.NPC.width=78;jiao.NPC.height=66;int jiaoSlot=0;
 for(int tick=1;tick<interval;tick++)Check(!jiao.UpdateJiaoCharge(Main.player[0],interval),"jiao full phase cooldown");
 for(int frame=1;frame<=141;frame++){
  Check(jiao.UpdateJiaoCharge(Main.player[0],interval),"jiao consumes full charge frame");
  Main.player[0].Center=new(0,100);
  Check(jiao.CanHitPlayer(Main.player[0],ref jiaoSlot)==(frame>60&&frame<=96),"jiao exact harmless warning/recovery");
  Check(frame>60&&frame<=96?jiao.NPC.velocity==new Vector2(13,0):jiao.NPC.velocity==Vector2.Zero,"jiao locked straight dash");
 }
 Check(jiao.NPC.ai.All(v=>v==0),"jiao recovery clears ordinary attack clocks");
 jiao.UpdateJiaoCharge(Main.player[0],interval);Check(jiao.CanHitPlayer(Main.player[0],ref jiaoSlot),"jiao normal contact returns");
}
Setup();
var displacedJiao = new ThunderMarshJiao { NPC = Main.npc[0] };
displacedJiao.NPC.ai[1] = 239;
for (int frame = 0; frame < ThunderMarshJiao.ChargeWarningTicks; frame++)
    displacedJiao.UpdateJiaoCharge(Main.player[0], 240);
displacedJiao.NPC.Center += new Vector2(0f, 30f);
displacedJiao.NPC.netUpdate = false;
int displacedJiaoSlot = 0;
Check(displacedJiao.UpdateJiaoCharge(Main.player[0], 240) && displacedJiao.NPC.ai[1] == 0f
    && displacedJiao.NPC.velocity == Vector2.Zero && displacedJiao.NPC.netUpdate
    && !displacedJiao.CanHitPlayer(Main.player[0], ref displacedJiaoSlot),
    "Jiao displacement before launch cancels the shifted corridor without contact damage");
Check(!displacedJiao.UpdateJiaoCharge(Main.player[0], 240) && displacedJiao.NPC.ai[1] == 1f,
    "Jiao starts a fresh cooldown after the displaced warning");
foreach(int phase in new[]{-10,-70,-120})foreach(bool replace in new[]{false,true}) {
 Setup();var jiao=new ThunderMarshJiao{NPC=Main.npc[0]};jiao.NPC.ai[1]=239;jiao.UpdateJiaoCharge(Main.player[0],240);jiao.NPC.ai[1]=phase;
 if(replace)Main.player[0]=new(){Center=new(200,100)};else jiao.NPC.target=1;
 int jiaoSlot=0;Check(jiao.UpdateJiaoCharge(Main.player[jiao.NPC.target],240)&&jiao.NPC.ai.All(v=>v==0)&&!jiao.CanHitPlayer(Main.player[jiao.NPC.target],ref jiaoSlot),"jiao target change cancels harmlessly");
}
foreach(int mode in new[]{0,1,2})foreach(float bad in new[]{float.NaN,float.PositiveInfinity,-142f,241f,.5f}) {
 Setup();Main.netMode=mode;var jiao=new ThunderMarshJiao{NPC=Main.npc[0]};jiao.NPC.ai[1]=bad;int jiaoSlot=0;
 Check(jiao.UpdateJiaoCharge(Main.player[0],240)&&!jiao.CanHitPlayer(Main.player[0],ref jiaoSlot)&&jiao.NPC.velocity==Vector2.Zero,"jiao malformed state harmless");
}
Setup();Main.netMode=1;var clientJiao=new ThunderMarshJiao{NPC=Main.npc[0]};clientJiao.NPC.ai[1]=239;Check(!clientJiao.UpdateJiaoCharge(Main.player[0],240)&&clientJiao.NPC.ai[1]==239,"client cannot start jiao charge");clientJiao.NPC.ai[1]=-61;Check(clientJiao.UpdateJiaoCharge(Main.player[0],240)&&clientJiao.NPC.ai[1]==-61&&clientJiao.NPC.velocity==new Vector2(13,0),"client uses synchronized jiao phase without advancing");
Setup();var drawingJiao=new ThunderMarshJiao{NPC=Main.npc[0]};drawingJiao.NPC.width=78;drawingJiao.NPC.height=66;drawingJiao.NPC.ai[1]=-20;var jiaoBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();Main.dedServ=true;drawingJiao.PreDraw(jiaoBatch,new(10,20),default);Check(jiaoBatch.Calls==0,"jiao dedicated server skips graphics");Main.dedServ=false;drawingJiao.PreDraw(jiaoBatch,new(10,20),default);Check(jiaoBatch.Calls==3&&jiaoBatch.LastScale.X==546,"jiao warning includes 468 pixel dash and head body");
foreach(int mode in new[]{0,1,2})foreach(int stage in new[]{0,1,2}) {
 Setup();Main.netMode=mode;Projectile.Positions.Clear();Projectile.Shots.Clear();var thunderJiao=new ThunderMarshJiao{NPC=Main.npc[0]};thunderJiao.NPC.ai[1]=239;thunderJiao.UpdateJiaoCharge(Main.player[0],240);
 Main.player[0].Center=new(400,100);
 thunderJiao.SpawnDiveThunderZones(Main.player[0],stage>0,stage>1);int births=mode==1||stage==0?0:stage==1?2:4;
 Check(Projectile.Positions.Count==births,"jiao phase and authority bound thunder births");
 foreach(var thunderPosition in Projectile.Positions)Check(MathF.Abs(thunderPosition.X-400)==160||MathF.Abs(thunderPosition.X-400)==256,"jiao fixed flank positions leave central lane");
 var savedThunder=Projectile.Positions.ToArray();Main.player[0].Center=new(500,200);thunderJiao.SpawnDiveThunderZones(Main.player[0],stage>0,stage>1);
 Check(Projectile.Positions.Count==births&&Projectile.Positions.SequenceEqual(savedThunder),"jiao opening consumed once and positions never retarget");
}
foreach (bool rightEdge in new[] { false, true })
foreach (var (distance, outerOffsets) in new[] { (192, new int[0]), (207, new int[0]), (208, new[] { 160 }),
    (304, new[] { 160 }), (319, new[] { 160 }), (320, new[] { 160, 256 }) })
{
 Setup();
 Projectile.Positions.Clear();
 float center = rightEdge ? Main.maxTilesX * 16f - distance : distance;
 Main.npc[0].Center = new(center, 200);
 Main.player[0].Center = new(center, 100);
 var edgeJiao = new ThunderMarshJiao { NPC = Main.npc[0] };
 edgeJiao.NPC.ai[1] = 149;
 edgeJiao.UpdateJiaoCharge(Main.player[0], 150);
 edgeJiao.SpawnDiveThunderZones(Main.player[0], true, true);
 int outward = rightEdge ? 1 : -1;
 var expected = outerOffsets.Select(offset => center + outward * offset)
    .Concat(new[] { center - outward * 160, center - outward * 256 }).OrderBy(x => x);
 Check(Projectile.Positions.Select(position => position.X).OrderBy(x => x).SequenceEqual(expected),
    "jiao skips only the off-map flank zones and preserves exact-fit and inward positions");
}
foreach (bool bottomEdge in new[] { false, true })
foreach (var (distance, expectedCount) in new[] { (8, 0), (23, 0), (24, 2), (48, 2), (63, 2), (64, 4) })
{
 Setup();
 Projectile.Positions.Clear();
 float centerY = bottomEdge ? Main.maxTilesY * 16f - distance : distance;
 Main.npc[0].Center = new(400, centerY);
 Main.player[0].Center = new(400, centerY);
 var edgeJiao = new ThunderMarshJiao { NPC = Main.npc[0] };
 edgeJiao.NPC.ai[1] = 149;
 edgeJiao.UpdateJiaoCharge(Main.player[0], 150);
 edgeJiao.SpawnDiveThunderZones(Main.player[0], true, true);
 Check(Projectile.Positions.Count == expectedCount && Projectile.Positions.All(position => position.Y == centerY)
    && Projectile.Positions.Count(position => MathF.Abs(position.X - 400) == 160) == Math.Min(expectedCount, 2),
    "jiao skips vertically clipped flank hazards without shifting the remaining warning lines");
}
foreach(int failure in new[]{-1,Main.maxProjectiles,int.MaxValue}) {
 Setup();Main.player[0].Center=new(400,100);Projectile.Positions.Clear();Projectile.FailureResult=failure;var failJiao=new ThunderMarshJiao{NPC=Main.npc[0]};failJiao.NPC.ai[1]=149;failJiao.UpdateJiaoCharge(Main.player[0],150);failJiao.SpawnDiveThunderZones(Main.player[0],true,true);failJiao.SpawnDiveThunderZones(Main.player[0],true,true);Check(Projectile.Positions.Count==4,"jiao failed capacity never retries event");
}
foreach(bool replacement in new[]{false,true}) {
 Setup();Projectile.Positions.Clear();var invalidJiao=new ThunderMarshJiao{NPC=Main.npc[0]};invalidJiao.NPC.ai[1]=149;invalidJiao.UpdateJiaoCharge(Main.player[0],150);
 if(replacement)Main.player[0]=new(){Center=new(100,0)};else Main.player[0].dead=true;
 invalidJiao.SpawnDiveThunderZones(Main.player[0],true,true);Check(Projectile.Positions.Count==0,"jiao invalid/replaced target cannot spawn thunder zones");
}
foreach(int exposureMode in new[]{0,1,2}) {
 var exposedBoss=Setup();Main.netMode=exposureMode;exposedBoss.NPC.ai[1]=179;Main.dedServ=true;
 for(int exposureFrame=1;exposureFrame<=104;exposureFrame++){
  if(exposureMode==1)exposedBoss.NPC.ai[1]=-exposureFrame;
  exposedBoss.UpdateFurnaceCharge(Main.player[0],true);var hit=new NPC.HitModifiers();hit.Defense.Flat=-15;exposedBoss.ModifyIncomingHit(ref hit);
  Check(hit.Defense.Flat==(exposureFrame>64?-25:-15),"furnace exact recovery defense delta preserves other reductions");
 }
 if(exposureMode==1)exposedBoss.NPC.ai[1]=0;exposedBoss.UpdateFurnaceCharge(Main.player[0],true);var afterHit=new NPC.HitModifiers();exposedBoss.ModifyIncomingHit(ref afterHit);Check(afterHit.Defense.Flat==0,"furnace exposure ends after complete recovery");
}
foreach(bool replaceExposure in new[]{false,true}) {
 var exposureBoss=Setup();exposureBoss.NPC.ai[1]=179;exposureBoss.UpdateFurnaceCharge(Main.player[0],true);exposureBoss.NPC.ai[1]=-65;exposureBoss.UpdateFurnaceCharge(Main.player[0],true);
 if(replaceExposure)Main.player[0]=new(){Center=new(100,0)};else Main.player[0].dead=true;
 var unsafeExposureHit=new NPC.HitModifiers();exposureBoss.ModifyIncomingHit(ref unsafeExposureHit);Check(unsafeExposureHit.Defense.Flat==0,"furnace dead/replaced target immediately cancels armor benefit before AI");
}
var exposureDraw=Setup();exposureDraw.NPC.ai[1]=179;exposureDraw.UpdateFurnaceCharge(Main.player[0],true);exposureDraw.NPC.ai[1]=-65;Main.dedServ=false;int priorExposureMessages=CombatText.Calls;exposureDraw.UpdateFurnaceCharge(Main.player[0],true);exposureDraw.UpdateFurnaceCharge(Main.player[0],true);Check(CombatText.Calls==priorExposureMessages+1,"furnace exposure message once per recovery");var exposureBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();exposureDraw.PreDraw(exposureBatch,new(10,20),default);Check(exposureBatch.Calls==4,"furnace recovery outlines real rectangular body");Main.dedServ=true;exposureDraw.PreDraw(exposureBatch,new(10,20),default);Check(exposureBatch.Calls==4,"furnace dedicated server skips exposure graphics");exposureDraw.ClearFurnaceExposure();Check(!exposureDraw.ArmorExposed,"furnace departure clears cached exposure immediately");
foreach(bool shardLava in new[]{false,true}) {
 var blockedShard=ShardSetup();Collision.SpawnBlocked=!shardLava;Collision.SpawnLava=shardLava;Collision.SolidCalls=Collision.LavaCalls=0;blockedShard.SpawnShardAdds();
 Check(NPC.Calls==0&&Main.rand.Calls==24&&Collision.SolidCalls==12,"shard obstructed body bounds search to twelve samples");Check(Collision.LavaCalls==(shardLava?12:0),"shard lava checked only after clear solids");
 Collision.SpawnBlocked=Collision.SpawnLava=false;blockedShard.SpawnShardAdds();Check(NPC.Calls==2,"shard terrain failure leaves later batch available");Check(Collision.LastBody==new Vector2(976,952)&&Collision.LastWidth==48&&Collision.LastHeight==48&&Collision.LastAcceptTop,"shard validates full center/bottom body including platform surfaces");
}
var searchShard=ShardSetup();Collision.BlockedSamples=2;Check(searchShard.TryShardSpawnPosition(out int shardX,out int shardY)&&Main.rand.Calls==6&&shardX==1000&&shardY==1000,"shard skips blocked candidates then accepts clear body");
foreach(Vector2 edgeCenter in new[]{new Vector2(-1000,1000),new Vector2(1000,-1000),new Vector2(float.NaN,1000),new Vector2(float.PositiveInfinity,1000)}) {
 var edgeShard=ShardSetup();edgeShard.NPC.Center=edgeCenter;Collision.SolidCalls=0;Check(!edgeShard.TryShardSpawnPosition(out int edgeShardX,out int edgeShardY)&&edgeShardX==0&&edgeShardY==0&&Collision.SolidCalls==0,"shard rejects world edges and malformed geometry before collision");
}
var selfShard=ShardSetup();NPC.FailureResult=0;selfShard.SpawnShardAdds();Check(NPC.Calls==1&&!selfShard.NPC.netUpdate,"shard creation cannot mistake parent slot for child");
foreach(int slamMode in new[]{0,1,2})foreach(bool finalSlam in new[]{false,true}) {
 var slamBoss=ShardSetup();Main.netMode=slamMode;Main.dedServ=true;Projectile.Positions.Clear();Projectile.Shots.Clear();int slamCooldown=0;slamBoss.NPC.ai[2]=(finalSlam?150:210)-1;
 if (slamMode == NetmodeID.MultiplayerClient) {
  slamBoss.NPC.ai[0] = slamBoss.NPC.Center.X;
  slamBoss.NPC.ai[3] = Main.player[0].Center.Y;
 }
 for(int frame=1;frame<=105;frame++){
  if(slamMode==1)slamBoss.NPC.ai[2]=-frame;
  Check(slamBoss.UpdateFurnaceSlam(Main.player[0],true,finalSlam),"slam consumes entire warning/recovery frame");Check(slamBoss.NPC.velocity==Vector2.Zero&&!slamBoss.CanHitPlayer(Main.player[0],ref slamCooldown),"slam boss stays harmless and stationary");Check(Projectile.Positions.Count==(slamMode==1||frame<=60?0:1)&&NPC.Calls==(slamMode==1||frame<=60?0:2),"slam releases one wave and bounded adds only after sixty frames");
 }
 if(slamMode!=1)Check(slamBoss.NPC.ai[0]==0&&slamBoss.NPC.ai[2]==0,"slam resets ordinary spell clocks after full recovery");
}
foreach(int retargetFrame in new[]{-10,-70})foreach(bool replaceSlamPlayer in new[]{false,true}){
 var slamBoss=ShardSetup();slamBoss.NPC.ai[2]=209;slamBoss.UpdateFurnaceSlam(Main.player[0],true,false);slamBoss.NPC.ai[2]=retargetFrame;
 if(replaceSlamPlayer)Main.player[0]=new(){Center=new(1100,1000)};else slamBoss.NPC.target=1;
 Check(slamBoss.UpdateFurnaceSlam(Main.player[slamBoss.NPC.target],true,false)&&slamBoss.NPC.ai[2]==0&&slamBoss.NPC.velocity==Vector2.Zero,"slam target switch cancels pending action");
}
var slamDraw=ShardSetup();slamDraw.NPC.ai[0]=1000;slamDraw.NPC.ai[3]=1000;slamDraw.NPC.ai[2]=-10;Main.dedServ=false;var slamBatch=new Microsoft.Xna.Framework.Graphics.SpriteBatch();slamDraw.PreDraw(slamBatch,new(10,20),default);Check(slamBatch.Calls==4,"slam warning outlines exact wave rectangle");Main.dedServ=true;slamDraw.PreDraw(slamBatch,new(10,20),default);Check(slamBatch.Calls==4,"dedicated skips slam graphics");
foreach (int side in new[] { -1, 1 })
{
    var edgeFurnace = ShardSetup();
    Vector2 world = new(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Vector2 edge = side < 0 ? new Vector2(8f, 8f) : world - new Vector2(8f, 8f);
    Vector2 expected = side < 0 ? new Vector2(32f, 32f) : world - new Vector2(32f, 32f);
    edgeFurnace.NPC.Center = Main.player[0].Center = edge;
    edgeFurnace.NPC.ai[2] = 209f;
    Projectile.Positions.Clear();
    edgeFurnace.UpdateFurnaceSlam(Main.player[0], true, false);
    var edgeWarning = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
    Main.dedServ = false;
    edgeFurnace.PreDraw(edgeWarning, Vector2.Zero, default);
    Check(edgeWarning.Calls == 4 && edgeWarning.Draws[0].Position == expected - new Vector2(140f, 16f),
        "Slam warning uses its clamped wave anchor at both world corners");
    edgeFurnace.NPC.ai[2] = -BlackFurnaceIronGolem.SlamWarningTicks - 1f;
    edgeFurnace.UpdateFurnaceSlam(Main.player[0], true, false);
    Check(Projectile.Positions.SequenceEqual(new[] { expected }), "Slam release uses exactly the clamped warning anchor");
}
foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server })
{
    var furnace = ShardSetup();
    Main.netMode = mode;
    Projectile.Positions.Clear();
    furnace.NPC.ai[2] = 209f;
    Vector2 origin = new(furnace.NPC.Center.X, Main.player[0].Center.Y);
    furnace.UpdateFurnaceSlam(Main.player[0], true, false);
    furnace.NPC.Center += new Vector2(64f, 32f);
    Main.player[0].Center += new Vector2(0f, 96f);
    var preview = new Microsoft.Xna.Framework.Graphics.SpriteBatch();
    Main.dedServ = false;
    Vector2 screen = new(10f, 20f);
    Main.netMode = NetmodeID.MultiplayerClient;
    furnace.PreDraw(preview, screen, default);
    Check(preview.Calls == 4 && preview.Draws[0].Position == origin - new Vector2(140f, 16f) - screen
        && preview.Draws[0].Scale == new Vector2(280f, 2f), "Slam draws the locked rectangle from the synchronized coordinates");
    Main.netMode = mode;
    furnace.NPC.ai[2] = -BlackFurnaceIronGolem.SlamWarningTicks - 1f;
    furnace.UpdateFurnaceSlam(Main.player[0], true, false);
    Check(Projectile.Positions.SequenceEqual(new[] { origin }), "Slam wave releases at its original location despite boss and target movement");
}
var badSlamOrigin = ShardSetup();
int badSlamContact = 0;
Projectile.Positions.Clear();
badSlamOrigin.NPC.ai[0] = float.MaxValue;
badSlamOrigin.NPC.ai[2] = -BlackFurnaceIronGolem.SlamWarningTicks - 1f;
Check(badSlamOrigin.UpdateFurnaceSlam(Main.player[0], true, false) && Projectile.Positions.Count == 0
    && !badSlamOrigin.CanHitPlayer(Main.player[0], ref badSlamContact), "Overflowing locked slam coordinates cannot release or damage");
foreach(int malformedSlamMode in new[]{0,1,2})foreach(float badSlamClock in new[]{float.NaN,float.PositiveInfinity,-106f,271f,.5f}){
 var malformedSlam=ShardSetup();Main.netMode=malformedSlamMode;malformedSlam.NPC.ai[2]=badSlamClock;int malformedCooldown=0;Check(malformedSlam.UpdateFurnaceSlam(Main.player[0],true,false)&&malformedSlam.NPC.velocity==Vector2.Zero&&!malformedSlam.CanHitPlayer(Main.player[0],ref malformedCooldown),"malformed slam state harmless and stationary");
}
var repeatedSlam=ShardSetup();Projectile.Positions.Clear();repeatedSlam.NPC.ai[2]=209;for(int frame=1;frame<=61;frame++)repeatedSlam.UpdateFurnaceSlam(Main.player[0],true,false);repeatedSlam.NPC.ai[2]=-61;repeatedSlam.UpdateFurnaceSlam(Main.player[0],true,false);Check(Projectile.Positions.Count==1&&NPC.Calls==2,"replayed slam release cannot spawn more wave or adds");
Console.WriteLine($"Actual furnace shard spawn hook passed: {checks} checks; native creation/target/network boundaries mocked.");
