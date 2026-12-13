using Terraria;using Terraria.ID;using XianXia.Content.Projectiles;
int assertions=0;void Check(bool ok,string text){assertions++;if(!ok)throw new Exception(text);}
var screenMarker = new TribulationWarningLineProjectile();
screenMarker.SetStaticDefaults();
Check(ProjectileID.Sets.DrawScreenCheckFluff[screenMarker.Type] == 580 &&
    ProjectileID.Sets.DrawScreenCheckFluff[0] == 480, "Only the warning expands its screen check");
foreach (var (x, y, fits) in new[] { (47f, 24f, false), (48f, 23f, false), (48f, 24f, true),
    (Main.maxTilesX * 16f - 48f, Main.maxTilesY * 16f - 24f, true),
    (Main.maxTilesX * 16f - 47f, Main.maxTilesY * 16f - 24f, false), (float.NaN, 24f, false) })
    Check(TribulationWarningLineProjectile.FitsMarker(new(x, y)) == fits,
        "Lightning marker placement preserves its full body and the edge margin");
var mapSize = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
foreach (var (desired, expected) in new (Microsoft.Xna.Framework.Vector2, Microsoft.Xna.Framework.Vector2)[] {
    (new(8f, 8f), new(48f, 24f)), (mapSize - new Microsoft.Xna.Framework.Vector2(8f, 8f), mapSize - new Microsoft.Xna.Framework.Vector2(48f, 24f)),
    (new(100.5f, 250.25f), new(100.5f, 250.25f)) })
    Check(TribulationWarningLineProjectile.TryFitMarker(desired, out var fitted) && fitted == expected
        && TribulationWarningLineProjectile.FitsMarker(fitted), "Targeted lightning marker fits without moving an already valid center");
Check(!TribulationWarningLineProjectile.TryFitMarker(new(float.PositiveInfinity, 0f), out _),
    "Targeted lightning marker rejects nonfinite desired centers");
int oldMarkerTileWidth = Main.maxTilesX;
try
{
    Main.maxTilesX = 5;
    Check(!TribulationWarningLineProjectile.TryFitMarker(new(40f, 40f), out _),
        "Targeted lightning marker rejects a world too narrow for its full body");
}
finally { Main.maxTilesX = oldMarkerTileWidth; }
var field=new BossArrayFieldProjectile();field.SetDefaults();Check(field.Projectile.timeLeft==120&&field.Projectile.hostile,"Native hostile field defaults");
for(int left=0;left<=120;left++){field.Projectile.timeLeft=left;Check(field.CanDamage()==(left>15&&left<=75),$"Warning/active boundary {left}");}
Main.dedServ=true;field.Projectile.timeLeft=120;field.AI();Check(field.Projectile.alpha==200&&Lighting.Calls==0&&Dust.Calls==0&&Main.rand.Calls==0,"Dedicated warning state without graphics/RNG");field.Projectile.timeLeft=75;field.AI();Check(field.Projectile.alpha==40,"Fully visible at activation");
var warning=new TribulationWarningLineProjectile();warning.SetDefaults();Check(!warning.Projectile.hostile&&!warning.Projectile.friendly&&warning.Projectile.timeLeft==36,"Warning is harmless");warning.AI();Check(Lighting.Calls==0&&Dust.Calls==0&&Main.rand.Calls==0,"Dedicated marker avoids visuals");Main.netMode=NetmodeID.Server;warning.OnKill(5);Check(Projectile.Spawned==0,"Canceled warning does not fire");warning.OnKill(0);Check(Projectile.Spawned==1,"Natural warning expiry releases strike on server");Main.netMode=NetmodeID.MultiplayerClient;warning.OnKill(0);Check(Projectile.Spawned==1,"Client does not duplicate strike");Main.dedServ=false;warning.AI();Check(Lighting.Calls==0&&Dust.Calls==0,"Invalid client warning emits no light or dust");

Check(field.Projectile.netImportant, "Field participates in native late join");
foreach (var (warningY, spawnY) in new[] { (200f, 48f), (588f, 48f), (640f, 100f) })
{
    Main.netMode = NetmodeID.Server;
    var marker = new TribulationWarningLineProjectile();
    marker.SetDefaults();
    marker.Projectile.Center = new(200, warningY);
    int count = Projectile.Spawned;
    marker.OnKill(0);
    Check(Projectile.Spawned == count + 1 && Projectile.LastSpawnPosition.X == 200
        && Projectile.LastSpawnPosition.Y == spawnY, "Warning release stays inside the world and preserves its column");

    var preview = new TribulationWarningLineProjectile();
    preview.SetDefaults();
    preview.Projectile.Center = new(200, warningY);
    var personal = new TribulationWarningLineProjectile();
    personal.OnSpawn(Main.player[0].GetSource_FromThis());
    Check(personal.PreviewExtension == 96, "Personal warning reaches the threatened player");
    var enemy = new TribulationWarningLineProjectile();
    enemy.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new NPC()));
    Check(enemy.PreviewExtension == 0, "NPC warning keeps its own marker endpoint");
    using var warningWire = new MemoryStream();
    preview.SendExtraAI(new BinaryWriter(warningWire));
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.screenPosition = new(20, 30);
    Main.spriteBatch.Boxes.Clear();
    var warningTint = default(Microsoft.Xna.Framework.Color);
    Check(!preview.PreDraw(ref warningTint) && Main.spriteBatch.Boxes.Count == 0,
        "A client missing warning source metadata draws neither the marker sprite nor its approach column");
    warningWire.Position = 0;
    preview.ReceiveExtraAI(new BinaryReader(warningWire));
    int top = (int)spawnY - 32 - 30;
    int height = (int)(warningY - spawnY) + 64 + 300;
    Check(preview.PreDraw(ref warningTint) && Main.spriteBatch.Boxes.Single() == new Microsoft.Xna.Framework.Rectangle(171, top, 18, height),
        "Warning shows the strike width and the approach from the actual spawn altitude");
    if (warningY == 640f)
    {
        // The marker is 540 px below the viewport, but the column overlaps the last 32 px.
        Main.screenPosition = new(20, 0);
        Main.spriteBatch.Boxes.Clear();
        int distance = (int)warningY - 100;
        Check(distance > 480 && distance < ProjectileID.Sets.DrawScreenCheckFluff[preview.Type]
            && preview.PreDraw(ref warningTint) && Main.spriteBatch.Boxes.Single().Y == 68,
            "Off-screen marker retains visible upper edge of the warning");
    }
    Main.dedServ = true;
    preview.PreDraw(ref warningTint);
    Main.dedServ = false;
    preview.Projectile.timeLeft = 0;
    preview.PreDraw(ref warningTint);
    preview.Projectile.timeLeft = TribulationWarningLineProjectile.Lifetime;
    preview.Projectile.Center = new(float.NaN, warningY);
    preview.PreDraw(ref warningTint);
    Check(Main.spriteBatch.Boxes.Count == 1, "Dedicated, expired, and malformed lightning warnings add no column");
}
Main.netMode = NetmodeID.Server;
Main.screenPosition = default;
using(var initialWire=new MemoryStream()){field.SendExtraAI(new BinaryWriter(initialWire));initialWire.Position=0;field.ReceiveExtraAI(new BinaryReader(initialWire));}
var victim=new Player();
for(int left=0;left<=120;left++) {
 field.Projectile.timeLeft=left;Collision.Blocked=false;
 Check(field.CanHitPlayer(victim)==(left>15&&left<=75),$"Direct player-hit active window {left}");
 int before=victim.BuffCalls;field.OnHitPlayer(victim,default);
 Check(victim.BuffCalls-before==(left>15&&left<=75?1:0),$"Buff respects active window {left}");
}
Check(victim.Duration==120,"Native field debuff duration preserved");
field.Projectile.timeLeft=50;Collision.Blocked=true;int buffBefore=victim.BuffCalls;
Check(!field.CanHitPlayer(victim),"Solid wall blocks field damage");field.OnHitPlayer(victim,default);Check(victim.BuffCalls==buffBefore,"Solid wall blocks debuff");Collision.Blocked=false;
victim.dead=true;Check(!field.CanHitPlayer(victim),"Dead players cannot receive field hits");victim.dead=false;victim.active=false;Check(!field.CanHitPlayer(victim),"Inactive players cannot receive field hits");victim.active=true;
void CheckSpectatorHit(Terraria.ModLoader.ModProjectile attack, string name)
{
    var spectator = new Player();
    Check(attack.CanHitPlayer(spectator), $"{name} can hit an eligible combatant.");
    spectator.ghost = true;
    attack.OnHitPlayer(spectator, default);
    Check(!attack.CanHitPlayer(spectator) && spectator.BuffCalls == 0,
        $"{name} cannot hit or debuff an active ghost.");
}
CheckSpectatorHit(field, "Boss array field");
foreach(int mode in new[]{0,NetmodeID.Server,NetmodeID.MultiplayerClient}) {
 Main.netMode=mode;Main.dedServ=true;
 foreach(int left in new[]{120,76,75,16,15,1}) {
  field.Projectile.timeLeft=left;field.Projectile.netUpdate=false;field.AI();
  Check(field.Projectile.netUpdate==(mode!=NetmodeID.MultiplayerClient&&(left==75||left==15)),"Only authority broadcasts phase boundaries");
 }
}
for(short remaining=0;remaining<=120;remaining++) {
 using var bytes=new MemoryStream();field.Projectile.timeLeft=remaining;
 using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))field.SendExtraAI(writer);
 Check(bytes.Length==27,"Field age and source use twenty-seven-byte payload");bytes.Position=0;field.Projectile.timeLeft=120;
 field.ReceiveExtraAI(new BinaryReader(bytes));Check(field.Projectile.timeLeft==remaining,"Late join restores actual remaining age");
}
foreach(short remaining in new short[]{-1,121,short.MinValue,short.MaxValue}) {
 using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true)){writer.Write(remaining);writer.Write(false);writer.Write((short)-1);writer.Write(0);writer.Write((short)-1);writer.Write(0L);writer.Write(0L);}
 bytes.Position=0;field.ReceiveExtraAI(new BinaryReader(bytes));Check(field.Projectile.timeLeft==0&&field.CanDamage()==false,"Invalid age becomes harmless expiry");
 field.Projectile.timeLeft=remaining;using var sent=new MemoryStream();using(var writer=new BinaryWriter(sent,System.Text.Encoding.UTF8,true))field.SendExtraAI(writer);
 Check(sent.ToArray().SequenceEqual(new byte[]{0,0,1,255,255,0,0,0,0,255,255,0,0,0,0,0,0,0,0}.Concat(new byte[8])),"Sender cannot wrap invalid field age");
}
foreach(byte[] partial in new[]{Array.Empty<byte>(),new byte[]{75}}) {
 field.Projectile.timeLeft=40;using var bytes=new MemoryStream(partial);bool rejected=false;
 try{field.ReceiveExtraAI(new BinaryReader(bytes));}catch(EndOfStreamException){rejected=true;}
 Check(rejected&&field.Projectile.timeLeft==40,"Truncated age does not partially overwrite state");
}
field=new BossArrayFieldProjectile();field.SetDefaults();using(var visualWire=new MemoryStream(SourceWire(field))){field.ReceiveExtraAI(new BinaryReader(visualWire));}field.Projectile.position=new(100,200);Main.screenPosition=new(20,30);var tint=new Microsoft.Xna.Framework.Color();Main.dedServ=false;
foreach(int remaining in new[]{120,76,75,16,15,1,0,121}) {
 field.Projectile.timeLeft=remaining;Main.spriteBatch.Boxes.Clear();Check(!field.PreDraw(ref tint),"Field draws collision outline instead of unrelated texture");
 int expected=remaining<=0||remaining>120?0:remaining>15&&remaining<=75?5:4;
 Check(Main.spriteBatch.Boxes.Count==expected,"Warning/fade outline and active fill");
 if(expected>0)Check(Main.spriteBatch.Boxes[^4]==new Microsoft.Xna.Framework.Rectangle(80,170,96,2)
  &&Main.spriteBatch.Boxes[^1]==new Microsoft.Xna.Framework.Rectangle(174,170,2,96),"Outline matches screen-space native hitbox");
}
Main.dedServ=true;Main.spriteBatch.Boxes.Clear();field.Projectile.timeLeft=50;field.PreDraw(ref tint);Check(Main.spriteBatch.Boxes.Count==0,"Dedicated server does not draw field");

byte[] SourceWire(BossArrayFieldProjectile entity){using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);entity.SendExtraAI(writer);return stream.ToArray();}
foreach(int mode in new[]{0,1,2})foreach(int reason in Enumerable.Range(0,7)){
 Main.netMode=0;Main.player=[new(),new(){active=false}];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);
 var linked=new BossArrayFieldProjectile();linked.SetDefaults();linked.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(parent));linked.Projectile.timeLeft=50;Check(linked.CanDamage()==true,"valid NPC source preserves active phase");Main.netMode=mode;
 switch(reason){case 0:parent.active=false;break;case 1:parent.life=0;break;case 2:Main.player[0].dead=true;break;case 3:parent.target=255;break;case 4:parent.Center=new(float.NaN,0);break;case 5:parent.type++;break;case 6:parent.ModNPC=new();break;}
 bool clientSameTypeReplacement=false;
 Check(linked.CanDamage()==clientSameTypeReplacement,"invalid source blocks damage including captured client ModNPC replacement");linked.AI();
 Check(linked.Projectile.timeLeft==(mode==1?50:15),"authority source failure enters fade");Check(linked.Projectile.netUpdate==(mode!=1),"authority broadcasts cancellation");
 if(mode!=1){var canceled=SourceWire(linked);parent.active=true;parent.life=100;parent.target=0;Main.player[0].dead=false;Main.netMode=1;var remoteField=new BossArrayFieldProjectile();remoteField.SetDefaults();using var stream=new MemoryStream(canceled);remoteField.ReceiveExtraAI(new BinaryReader(stream));remoteField.Projectile.timeLeft=50;Check(remoteField.CanDamage()==false,"cancel packet cannot revive old field");using var oldPacket=new MemoryStream();using(var writer=new BinaryWriter(oldPacket,System.Text.Encoding.UTF8,true)){writer.Write((short)50);writer.Write(false);writer.Write((short)3);writer.Write(parent.type);writer.Write((short)-1);writer.Write(0L);writer.Write(parent.Identity.GetIdentity(parent));}oldPacket.Position=0;remoteField.ReceiveExtraAI(new BinaryReader(oldPacket));Check(remoteField.CanDamage()==false,"later uncancelled source data cannot revive cancellation");}
}
Main.netMode=0;Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;Main.player=[new(),new()];var atomic=new BossArrayFieldProjectile();atomic.SetDefaults();atomic.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));var fullPacket=SourceWire(atomic);
for(int length=0;length<27;length++){var before=SourceWire(atomic);try{using var stream=new MemoryStream(fullPacket[..length]);atomic.ReceiveExtraAI(new BinaryReader(stream));throw new Exception("truncated source accepted");}catch(EndOfStreamException){}Check(SourceWire(atomic).SequenceEqual(before),"source+age packet read atomic");}
var playerSource=new Player();playerSource.Cultivation.tribulationTimer=120;Main.player[0]=playerSource;var playerField=new BossArrayFieldProjectile();playerField.SetDefaults();playerField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(playerSource));playerField.Projectile.timeLeft=50;Check(playerField.CanDamage()==true,"active player tribulation source remains harmful");

foreach(int mode in new[]{0,1,2})foreach(int reason in Enumerable.Range(0,8)){
 Main.netMode=0;Main.player=[new(),new(){active=false}];var owner=Main.player[0];owner.Cultivation.tribulationTimer=120;owner.Cultivation.TribulationSession=42;
 var hazard=new BossArrayFieldProjectile();hazard.SetDefaults();hazard.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));hazard.Projectile.timeLeft=50;Check(hazard.CanDamage()==true,"active captured tribulation can damage");Main.netMode=mode;
 switch(reason){case 0:owner.active=false;break;case 1:owner.dead=true;break;case 2:owner.Cultivation.tribulationTimer=0;break;case 3:owner.Cultivation.TribulationSession++;break;case 4:owner.Center=new(float.NaN,0);break;case 5:owner.velocity=new(float.PositiveInfinity,0);break;case 6:Main.player[0]=new(){Cultivation=new(){tribulationTimer=120,TribulationSession=43}};break;case 7:owner.Cultivation.TribulationSession=0;break;}
 bool awaitsSessionCancel=false;Check(hazard.CanDamage()==awaitsSessionCancel,"invalid tribulation rejects damage; client session change awaits authority");hazard.AI();Check(hazard.Projectile.timeLeft==(mode==1?50:15),"tribulation authority cancellation enters fade");
 if(mode!=1){var payload=SourceWire(hazard);Main.netMode=1;Main.player[0]=new(){Cultivation=new(){tribulationTimer=120,TribulationSession=44}};var remote=new BossArrayFieldProjectile();remote.SetDefaults();using var stream=new MemoryStream(payload);remote.ReceiveExtraAI(new BinaryReader(stream));remote.Projectile.timeLeft=50;Check(remote.CanDamage()==false,"new tribulation cannot revive old canceled player field");}
}

foreach(bool playerOrigin in new[]{false,true})foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var owner=Main.player[0];owner.Cultivation.tribulationTimer=120;owner.Cultivation.TribulationSession=50;var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);
 var marker=new TribulationWarningLineProjectile();marker.SetDefaults();marker.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(playerOrigin?(object)owner:parent));Main.netMode=mode;
 using (var wire = new MemoryStream())
 {
     marker.Projectile.Center = new(200, 640);
     marker.SendExtraAI(new BinaryWriter(wire));
     wire.Position = 0;
     var remoteWarning = new TribulationWarningLineProjectile();
     remoteWarning.SetDefaults();
     remoteWarning.Projectile.Center = marker.Projectile.Center;
     Main.netMode = 1;
     Main.dedServ = false;
     remoteWarning.ReceiveExtraAI(new BinaryReader(wire));
     Main.screenPosition = new(20, 30);
     Main.spriteBatch.Boxes.Clear();
     var remoteTint = default(Microsoft.Xna.Framework.Color);
     Check(remoteWarning.PreDraw(ref remoteTint) && Main.spriteBatch.Boxes.Single() ==
         new Microsoft.Xna.Framework.Rectangle(171, 38, 18, playerOrigin ? 700 : 604),
         "Synced personal warning covers owner altitude while NPC marker stays fixed");
     Main.dedServ = true;
     Main.netMode = mode;
 }
 if(playerOrigin){if(reason==0)owner.dead=true;else if(reason==1)owner.Cultivation.tribulationTimer=0;else owner.Cultivation.TribulationSession++;}else{if(reason==0)parent.active=false;else if(reason==1)parent.target=255;else parent.ModNPC=new();}
 marker.AI();Check(marker.Projectile.timeLeft==(mode==1?36:6),"warning authority cancellation has six-tick fade");int before=Projectile.Spawned;marker.OnKill(0);Check(Projectile.Spawned==before,"canceled warning expiry never releases strike");
 Check(marker.CanDamage()==false&&!marker.CanHitPlayer(owner),"warning always harmless");
}
foreach(bool playerOrigin in new[]{false,true}){
 Main.netMode=0;Main.player=[new(),new()];Main.player[0].Cultivation.tribulationTimer=120;Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;object origin=playerOrigin?Main.player[0]:Main.npc[3];var marker=new TribulationWarningLineProjectile();marker.SetDefaults();marker.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(origin));int before=Projectile.Spawned;marker.OnKill(0);marker.OnKill(0);Check(Projectile.Spawned==before+1,"natural expiry releases at most once");Check(Projectile.LastSource is Terraria.DataStructures.EntitySource_Parent root&&ReferenceEquals(root.Entity,origin),"strike source forwards original NPC or player");
 using var payload=new MemoryStream();using(var writer=new BinaryWriter(payload,System.Text.Encoding.UTF8,true))marker.SendExtraAI(writer);Check(payload.Length==27,"warning late join uses shared twenty-seven-byte layout");var bytes=payload.ToArray();
 for(int length=0;length<27;length++){var other=new TribulationWarningLineProjectile();other.SetDefaults();try{using var partial=new MemoryStream(bytes[..length]);other.ReceiveExtraAI(new BinaryReader(partial));throw new Exception("truncated warning accepted");}catch(EndOfStreamException){}Check(other.Projectile.timeLeft==36,"warning truncated payload age atomic");}
}
foreach(short invalid in new short[]{-1,37,short.MaxValue}){var marker=new TribulationWarningLineProjectile();marker.SetDefaults();using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true)){writer.Write(invalid);writer.Write(false);writer.Write((short)-1);writer.Write(0);writer.Write((short)-1);writer.Write(0L);writer.Write(0L);}bytes.Position=0;marker.ReceiveExtraAI(new BinaryReader(bytes));int before=Projectile.Spawned;marker.OnKill(0);Check(Projectile.Spawned==before,"invalid warning age cannot clamp into a natural release");}

Main.netMode=0;Main.dedServ=true;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;var fadingWarning=new TribulationWarningLineProjectile();fadingWarning.SetDefaults();fadingWarning.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));Main.npc[3].active=false;fadingWarning.AI();int fadeStart=fadingWarning.Projectile.alpha;fadingWarning.Projectile.timeLeft=1;fadingWarning.AI();Check(fadingWarning.Projectile.alpha>fadeStart,"canceled warning becomes more transparent toward expiry");
fadingWarning.Projectile.timeLeft=36;Main.netMode=1;fadingWarning.AI();Check(fadingWarning.Projectile.timeLeft==6&&fadingWarning.Projectile.alpha>=180,"received cancellation bounds client fade even after stale age data");

foreach(bool playerOrigin in new[]{false,true})foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2}){
 Main.netMode=0;Main.dedServ=true;Main.player=[new(),new()];Main.player[0].Cultivation.tribulationTimer=120;Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;
 var bolt=new TribulationLightningProjectile();bolt.SetDefaults();bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(playerOrigin?(object)Main.player[0]:Main.npc[3]));bolt.Projectile.velocity=new(0,11);Check(bolt.CanDamage()==true&&bolt.Projectile.netImportant,"valid released lightning remains damaging and late-join important");Main.netMode=mode;
 if(playerOrigin){if(reason==0)Main.player[0].dead=true;else if(reason==1)Main.player[0].Cultivation.tribulationTimer=0;else Main.player[0].Cultivation.TribulationSession++;}else{if(reason==0)Main.npc[3].active=false;else if(reason==1)Main.npc[3].target=255;else Main.npc[3].ModNPC=new();}
 bool awaitsCancel=false;Check(bolt.CanDamage()==awaitsCancel,"lightning source invalidity blocks damage, client replacement awaits authority");bolt.AI();Check(bolt.Projectile.timeLeft==(mode==1?120:6),"lightning authority cancellation bounded fade");
 if(!awaitsCancel){Check(bolt.Projectile.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid lightning stops movement");var target=new Player();int before=target.BuffCalls;bolt.OnHitPlayer(target,default);Check(target.BuffCalls==before,"invalid lightning cannot apply disorder");}
}
Main.netMode=0;var activeBolt=new TribulationLightningProjectile();activeBolt.SetDefaults();activeBolt.Projectile.velocity=new(0,11);var boltVictim=new Player();Collision.Blocked=false;activeBolt.OnHitPlayer(boltVictim,default);Check(boltVictim.BuffCalls==1&&boltVictim.Duration==180,"valid lightning preserves three-second buff");Collision.Blocked=true;activeBolt.OnHitPlayer(boltVictim,default);Check(!activeBolt.CanHitPlayer(boltVictim)&&boltVictim.BuffCalls==1,"wall blocks released lightning hit and buff");Collision.Blocked=false;
CheckSpectatorHit(activeBolt, "Tribulation lightning");
using(var payload=new MemoryStream()){using(var writer=new BinaryWriter(payload,System.Text.Encoding.UTF8,true))activeBolt.SendExtraAI(writer);Check(payload.Length==27,"released lightning uses shared twenty-seven-byte layout");var bytes=payload.ToArray();for(int length=0;length<27;length++){var partialBolt=new TribulationLightningProjectile();partialBolt.SetDefaults();try{using var partial=new MemoryStream(bytes[..length]);partialBolt.ReceiveExtraAI(new BinaryReader(partial));throw new Exception("truncated lightning accepted");}catch(EndOfStreamException){}Check(partialBolt.Projectile.timeLeft==120,"lightning truncated payload age remains atomic");}}
activeBolt.Projectile.Center=new(float.NaN,0);Check(activeBolt.CanDamage()==false,"non-finite lightning geometry cannot damage");

foreach(int mode in new[]{0,1,2}){Main.netMode=mode;var corruptBolt=new TribulationLightningProjectile();corruptBolt.SetDefaults();corruptBolt.Projectile.velocity=new(float.NaN,0);corruptBolt.AI();Check(corruptBolt.CanDamage()==false&&corruptBolt.Projectile.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid velocity repair cannot reenable lightning damage");Check(corruptBolt.Projectile.timeLeft==(mode==1?120:6),"invalid geometry authority fade only");}

foreach(int mode in new[]{0,1,2})foreach(int badAge in new[]{-1,121,int.MaxValue}){
 Main.netMode=mode;var overshot=new TribulationLightningProjectile();overshot.SetDefaults();overshot.Projectile.timeLeft=badAge;overshot.AI();overshot.Projectile.timeLeft=120;Check(overshot.CanDamage()==false,"bad lifetime cannot recover damage after returning to valid range");
 using var payload=new MemoryStream();using(var writer=new BinaryWriter(payload,System.Text.Encoding.UTF8,true))overshot.SendExtraAI(writer);var remote=new TribulationLightningProjectile();remote.SetDefaults();payload.Position=0;remote.ReceiveExtraAI(new BinaryReader(payload));remote.Projectile.timeLeft=120;Check(remote.CanDamage()==false,"bad lifetime cancellation reaches receiver and stays locked");
}
foreach(short badAge in new short[]{-1,121,short.MaxValue}){var overshot=new TribulationLightningProjectile();overshot.SetDefaults();using var payload=new MemoryStream();using(var writer=new BinaryWriter(payload,System.Text.Encoding.UTF8,true)){writer.Write(badAge);writer.Write(false);writer.Write((short)-1);writer.Write(0);writer.Write((short)-1);writer.Write(0L);writer.Write(0L);}payload.Position=0;overshot.ReceiveExtraAI(new BinaryReader(payload));overshot.Projectile.timeLeft=120;Check(overshot.CanDamage()==false,"raw invalid lifetime never reactivates received lightning");}
var senderOvershot=new TribulationLightningProjectile();senderOvershot.SetDefaults();senderOvershot.Projectile.timeLeft=121;using(var payload=new MemoryStream()){using var writer=new BinaryWriter(payload);senderOvershot.SendExtraAI(writer);}senderOvershot.Projectile.timeLeft=120;Check(senderOvershot.CanDamage()==false,"serialization itself latches an observed invalid lifetime before AI");

foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4}){
 Main.netMode=0;Main.dedServ=true;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);
 var bolt=new BossSpiritBoltProjectile();bolt.SetDefaults();bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(parent));bolt.Projectile.velocity=new(2,3);Check(bolt.CanDamage()==true,"spirit bolt valid source");Main.netMode=mode;
 if(reason==0)parent.active=false;else if(reason==1)parent.target=255;else if(reason==2)parent.ModNPC=new();else if(reason==3)bolt.Projectile.timeLeft=241;else bolt.Projectile.velocity=new(float.NaN,0);
 bolt.AI();bool clientIdentityWait=false;Check(bolt.CanDamage()==clientIdentityWait,"spirit bolt invalid source or state refuses damage");
 if(!clientIdentityWait){Check(bolt.Projectile.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid spirit bolt stops");int before=Main.player[0].BuffCalls;bolt.OnHitPlayer(Main.player[0],default);Check(Main.player[0].BuffCalls==before,"invalid spirit bolt no buff");}
 using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))bolt.SendExtraAI(writer);Check(stream.Length==27,"spirit bolt wire layout");
 if(mode!=1){var remote=new BossSpiritBoltProjectile();remote.SetDefaults();stream.Position=0;remote.ReceiveExtraAI(new BinaryReader(stream));remote.Projectile.timeLeft=240;Check(remote.CanDamage()==false,"spirit bolt cancelled packet cannot revive");}
}
Main.netMode=0;var normalBolt=new BossSpiritBoltProjectile();normalBolt.SetDefaults();Collision.Blocked=false;var spiritBoltVictim=new Player();normalBolt.OnHitPlayer(spiritBoltVictim,default);Check(spiritBoltVictim.Duration==60,"spirit bolt preserves buff duration");Collision.Blocked=true;int boltBuffCount=spiritBoltVictim.BuffCalls;normalBolt.OnHitPlayer(spiritBoltVictim,default);Check(spiritBoltVictim.BuffCalls==boltBuffCount,"spirit bolt wall blocks buff");Collision.Blocked=false;
CheckSpectatorHit(normalBolt, "Boss spirit bolt");
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4}){
 Main.netMode=0;Main.dedServ=true;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);var enemyBolt=new EnemySpiritBoltProjectile();enemyBolt.SetDefaults();enemyBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(parent));Check(enemyBolt.Projectile.hostile&&!enemyBolt.Projectile.friendly&&enemyBolt.Projectile.timeLeft==180,"enemy bolt preserves hostile metadata");Check(enemyBolt.CanDamage()==true,"enemy bolt living source permits harm");Main.netMode=mode;
 if(reason==0)parent.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)enemyBolt.Projectile.timeLeft=181;else if(reason==3)enemyBolt.Projectile.velocity=new(float.NaN,0);
 else {
     parent.Tide.CanAttack = false;
     Check(enemyBolt.CanDamage() == false, "Tide pause blocks in-flight damage before projectile AI.");
 }
 enemyBolt.AI();Check(enemyBolt.CanDamage()==false,"enemy bolt invalid state cannot damage");Check(enemyBolt.Projectile.velocity==Microsoft.Xna.Framework.Vector2.Zero,"enemy bolt invalid state stops movement");int before=Main.player[1].BuffCalls;enemyBolt.OnHitPlayer(Main.player[1],default);Check(Main.player[1].BuffCalls==before,"early enemy bolt never adds pressure buff");
 if (reason == 4) {
     Check(enemyBolt.Projectile.timeLeft == (mode == 1 ? 180 : 6), "Only authority retires the paused bolt.");
     parent.Tide.CanAttack = true;
     Check(enemyBolt.CanDamage() == false, "Resuming cannot reactivate a cancelled bolt even before client cancellation sync.");
     if (mode == 1) Check(!enemyBolt.Projectile.netUpdate, "Local suppression does not publish a cancellation.");
 }
 using var packet=new MemoryStream();using(var writer=new BinaryWriter(packet,System.Text.Encoding.UTF8,true))enemyBolt.SendExtraAI(writer);Check(packet.Length==27,"enemy bolt source packet twenty-seven bytes");
}
foreach (int mode in new[] { 0, 1, 2 })
{
 Main.netMode = 0;
 var vine = new XianXia.Content.NPCs.Enemies.HerbGardenVineSpirit();
 var emitter = Main.npc[3];
 emitter.ModNPC = vine;
 var bolt = new EnemySpiritBoltProjectile();
 bolt.SetDefaults();
 bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(emitter));
 Main.netMode = mode;
 Check(bolt.CanDamage() == true, "Vine bolt with a valid source remains dangerous.");
 vine.HasValidSummonTargetForShot = false;
 Check(bolt.CanDamage() == false && !bolt.CanHitPlayer(Main.player[0]),
     "Loss of the Medicine King source blocks a live bolt before the vine despawns.");
 bolt.AI();
 Check(mode == 1 || bolt.Projectile.timeLeft == EnemySpiritBoltProjectile.CancellationFade,
     "The authority retires a vine bolt after its summon source is lost.");
}
Main.netMode=0;var cleanEnemyBolt=new EnemySpiritBoltProjectile();cleanEnemyBolt.SetDefaults();Collision.Blocked=true;Check(!cleanEnemyBolt.CanHitPlayer(new Player()),"enemy bolt wall filter");Collision.Blocked=false;Check(cleanEnemyBolt.CanHitPlayer(new Player()),"enemy bolt valid player hit");
CheckSpectatorHit(cleanEnemyBolt, "Enemy spirit bolt");

foreach(int mode in new[]{0,1,2}) {
 Main.netMode=mode;Main.dedServ=true;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);
 var beam=new TabletJudgmentBeamProjectile();beam.SetDefaults();beam.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(parent));
 Check(beam.Projectile.width==32&&beam.Projectile.height==32&&beam.Projectile.netImportant&&beam.Projectile.hostile&&!beam.Projectile.friendly,"Tablet beam actual defaults and late join metadata");
 for(int age=0;age<=31;age++){beam.Projectile.timeLeft=age;Check(beam.CanDamage()==(age>0&&age<=30),"Tablet beam bounded active lifetime");}
 beam.Projectile.timeLeft=30;Collision.Blocked=true;Check(!beam.CanHitPlayer(new Player()),"Tablet beam does not hit through wall");Collision.Blocked=false;
 CheckSpectatorHit(beam, "Tablet judgment beam");
 Check(beam.CanHitPlayer(new Player()),"Tablet beam accepts valid player");parent.active=false;beam.AI();Check(beam.CanDamage()==false,"Tablet beam source loss immediately harmless");Check(beam.Projectile.timeLeft==(mode==1?30:6),"Tablet beam authority fades invalid source; client waits");
 using var packet=new MemoryStream();using(var writer=new BinaryWriter(packet,System.Text.Encoding.UTF8,true))beam.SendExtraAI(writer);Check(packet.Length==27,"Tablet beam retains shared source and age wire format");
}
foreach(int reason in new[]{0,1,2,3,4}) {
 Main.netMode=0;var beam=new TabletJudgmentBeamProjectile();beam.SetDefaults();if(reason==0)beam.Projectile.Center=new(float.NaN,0);else if(reason==1)beam.Projectile.velocity=new(1,0);else if(reason==2)beam.Projectile.width=33;else if(reason==3)beam.Projectile.timeLeft=31;else beam.Projectile.Center=new(float.MaxValue,0);
 Check(!beam.CanHitPlayer(new Player()),"Tablet beam malformed state blocks contact before AI");beam.AI();beam.Projectile.Center=new(100,100);beam.Projectile.velocity=Microsoft.Xna.Framework.Vector2.Zero;beam.Projectile.width=32;beam.Projectile.timeLeft=30;Check(beam.CanDamage()==false,"Tablet beam malformed state cannot revive after correction");
}
Main.netMode=0;Main.dedServ=false;Main.screenPosition=new(20,30);Main.spriteBatch.Boxes.Clear();var visibleBeam=new TabletJudgmentBeamProjectile();visibleBeam.SetDefaults();visibleBeam.Projectile.Center=new(100,300);var beamTint=default(Microsoft.Xna.Framework.Color);Check(!visibleBeam.PreDraw(ref beamTint)&&Main.spriteBatch.Boxes.Single()==new Microsoft.Xna.Framework.Rectangle(64,30,32,480),"Tablet beam draws its actual damage body with camera offset");Main.dedServ=true;visibleBeam.PreDraw(ref beamTint);Check(Main.spriteBatch.Boxes.Count==1,"Tablet beam dedicated server skips graphics");
foreach (var (testedBeam, width, height) in new (XianXia.Common.Projectiles.HostileJudgmentBeamProjectile, int, int)[] {
    (new TabletJudgmentBeamProjectile(), 32, 480), (new InspectorDecreeBeamProjectile(), 64, 480),
    (new InspectorVerdictBladeProjectile(), 160, 48), (new CoreSeveranceBladeProjectile(), 480, 32),
    (new FurnaceSlamWaveProjectile(), 280, 32) })
{
    Main.dedServ = false;
    testedBeam.SetDefaults();
    testedBeam.Projectile.Center = new(200.75f, 300.25f);
    Main.screenPosition = new(201.25f, 290.5f);
    Main.spriteBatch.Boxes.Clear();
    testedBeam.PreDraw(ref beamTint);
    Check(Main.spriteBatch.Boxes.Count == 1
        && Main.spriteBatch.LastPosition == new Microsoft.Xna.Framework.Vector2(-0.5f - width / 2f, 9.75f - height / 2f)
        && Main.spriteBatch.LastScale == new Microsoft.Xna.Framework.Vector2(width, height),
        "Beam drawing preserves its fractional collision center across the screen edge");
    int left = 200 - width / 2;
    Check(testedBeam.Colliding(default, new(left, 300, 1, 1)) == true
        && testedBeam.Colliding(default, new(left - 1, 300, 1, 1)) == false,
        "Beam fractional collision includes only the overlapping boundary pixel");
    Main.screenPosition = new(float.NaN, 0f);
    testedBeam.PreDraw(ref beamTint);
    Check(Main.spriteBatch.Boxes.Count == 1, "Beam skips invalid camera coordinates");
}
Main.dedServ = true;

foreach(int mode in new[]{0,1,2}){Main.netMode=mode;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var parent=Main.npc[3];parent.active=true;PrimeIdentity(parent);int savedIdentityMode=Main.netMode;Main.netMode=0;parent.Identity.GetIdentity(parent);Main.netMode=savedIdentityMode;var beam=new InspectorDecreeBeamProjectile();beam.SetDefaults();beam.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(parent));Check(beam.Projectile.width==32&&beam.Projectile.height==32&&beam.Projectile.timeLeft==30,"Inspector distinct decree beam size and lifetime");Check(beam.CanDamage()==true,"Inspector living source permits damage");parent.active=false;beam.AI();Check(beam.CanDamage()==false,"Inspector source loss immediately blocks damage");using var packet=new MemoryStream();beam.SendExtraAI(new BinaryWriter(packet));Check(packet.Length==27,"Inspector reuses shared source/age packet");}
Main.netMode=0;Main.dedServ=false;Main.spriteBatch.Boxes.Clear();Main.screenPosition=new(20,30);var decreeBeam=new InspectorDecreeBeamProjectile();decreeBeam.SetDefaults();decreeBeam.Projectile.Center=new(100,300);var decreeTint=default(Microsoft.Xna.Framework.Color);decreeBeam.PreDraw(ref decreeTint);Check(Main.spriteBatch.Boxes.Single()==new Microsoft.Xna.Framework.Rectangle(48,30,64,480),"Inspector beam drawing matches wider damage body");Main.dedServ=true;

foreach(int bladeMode in new[]{0,1,2}) {
 Main.netMode=bladeMode;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var bladeParent=Main.npc[3];bladeParent.active=true;PrimeIdentity(bladeParent);
 var blade=new InspectorVerdictBladeProjectile();blade.SetDefaults();blade.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(bladeParent));
 Check(blade.Projectile.width==32&&blade.Projectile.height==32&&blade.Projectile.timeLeft==30,"Verdict blade physical anchor/lifetime");Check(blade.CanDamage()==true,"Verdict blade valid source");
 Collision.Blocked=true;Check(!blade.CanHitPlayer(new Player()),"Verdict blade walls block harm");Collision.Blocked=false;
 bladeParent.active=false;blade.AI();Check(blade.CanDamage()==false,"Verdict blade source loss harmless");using var bladeWire=new MemoryStream();blade.SendExtraAI(new BinaryWriter(bladeWire));Check(bladeWire.Length==27,"Verdict blade shared source packet");
}
Main.netMode=0;Main.dedServ=false;Main.spriteBatch.Boxes.Clear();Main.screenPosition=new(20,30);var visibleBlade=new InspectorVerdictBladeProjectile();visibleBlade.SetDefaults();visibleBlade.Projectile.Center=new(100,300);var bladeTint=default(Microsoft.Xna.Framework.Color);visibleBlade.PreDraw(ref bladeTint);Check(Main.spriteBatch.Boxes.Single()==new Microsoft.Xna.Framework.Rectangle(0,246,160,48),"Verdict blade drawn body matches actual collision");Main.dedServ=true;

foreach(int coreBladeMode in new[]{0,1,2}) {
 Main.netMode=coreBladeMode;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var coreBladeParent=Main.npc[3];coreBladeParent.active=true;PrimeIdentity(coreBladeParent);
 var coreBlade=new CoreSeveranceBladeProjectile();coreBlade.SetDefaults();coreBlade.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(coreBladeParent));Check(coreBlade.Projectile.width==32&&coreBlade.Projectile.height==32&&coreBlade.Projectile.timeLeft==30,"Core sever blade exact body and age");
 Collision.Blocked=true;Check(!coreBlade.CanHitPlayer(new Player()),"Core sever blade wall prevents hit");Collision.Blocked=false;Check(coreBlade.CanDamage()==true,"Core sever blade valid source damages");coreBladeParent.active=false;coreBlade.AI();Check(coreBlade.CanDamage()==false,"Core sever blade source loss harmless");using var coreBladeWire=new MemoryStream();coreBlade.SendExtraAI(new BinaryWriter(coreBladeWire));Check(coreBladeWire.Length==27,"Core sever blade source protocol fixed");
}
Main.netMode=0;Main.dedServ=false;Main.spriteBatch.Boxes.Clear();Main.screenPosition=new(20,30);var drawnCoreBlade=new CoreSeveranceBladeProjectile();drawnCoreBlade.SetDefaults();drawnCoreBlade.Projectile.Center=new(300,100);var coreBladeTint=default(Microsoft.Xna.Framework.Color);drawnCoreBlade.PreDraw(ref coreBladeTint);Check(Main.spriteBatch.Boxes.Single()==new Microsoft.Xna.Framework.Rectangle(40,54,480,32),"Core sever blade draw equals damage body with camera offset");Main.dedServ=true;

(CoreArchiveCompressionProjectile Field, XianXia.Content.NPCs.Bosses.OldHeavenDaoCore Core) CompressionFixture() {
 Main.netMode=0;Main.dedServ=true;Main.player=[new(){whoAmI=0},new(){whoAmI=1}];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var body=Main.npc[3];body.active=true;var core=new XianXia.Content.NPCs.Bosses.OldHeavenDaoCore{NPC=body};body.ModNPC=core;
 var compressionField=new CoreArchiveCompressionProjectile();compressionField.SetDefaults();compressionField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(body));return(compressionField,core);
}
foreach(int compressionMode in new[]{0,1,2}) {
 var fixture=CompressionFixture();var compressionField=fixture.Field;Main.netMode=compressionMode;
 foreach((int Age,float Half) sample in new[]{(0,480f),(59,480f),(60,480f),(360,400f),(660,320f),(1800,320f)}) {
  compressionField.Projectile.timeLeft=CoreArchiveCompressionProjectile.Lifetime-sample.Age;
  Check(compressionField.CanDamage()==(sample.Age>=60),"Compression has full sixty frame warning before outside hazard");Check(MathF.Abs(compressionField.SafeHalfSize-sample.Half)<0.001f,"Compression fixed start/mid/minimum safe space");
  Check(compressionField.Colliding(default,new Microsoft.Xna.Framework.Rectangle(-10,-20,20,40))==false,"Compression center always safe");Check(compressionField.Colliding(default,new Microsoft.Xna.Framework.Rectangle(500,0,20,40))==(sample.Age>=60),"Compression outside body dangerous only after warning");
  Check(compressionField.Colliding(default,new Microsoft.Xna.Framework.Rectangle((int)sample.Half-20,0,20,20))==false,"Compression fully inside exact edge safe");Check(compressionField.Colliding(default,new Microsoft.Xna.Framework.Rectangle((int)sample.Half-19,0,20,20))==(sample.Age>=60),"Compression one pixel beyond safe edge detected");
 }
 Main.player[0].Center=new(600,0);Check(compressionField.CanHitPlayer(Main.player[0]),"Compression existing participant outside receives hazard");Collision.Blocked=true;Check(!compressionField.CanHitPlayer(Main.player[0]),"Compression outside through wall cannot hit");Collision.Blocked=false;
}
foreach(int compressionMode in new[]{0,1,2})foreach(int compressionReason in new[]{0,1,2,3,4,5,6,7}) {
 var fixture=CompressionFixture();var compressionField=fixture.Field;compressionField.Projectile.timeLeft=1800;Main.netMode=compressionMode;
 if(compressionReason==0)fixture.Core.NPC.active=false;else if(compressionReason==1)fixture.Core.ArchiveSession=2;else if(compressionReason==2)fixture.Core.ArchiveShieldActive=false;else if(compressionReason==3)Main.npc[3].ModNPC=new XianXia.Content.NPCs.Bosses.OldHeavenDaoCore{NPC=Main.npc[3],ArchiveSession=2};else if(compressionReason==4)fixture.Core.NPC.target=255;else if(compressionReason==5)Main.player[0].dead=true;else if(compressionReason==6)compressionField.Projectile.velocity=new(float.NaN,0);else compressionField.Projectile.timeLeft=1861;
 Check(compressionField.CanDamage()==false,"Compression invalid archive source or geometry no damage");compressionField.AI();Check(compressionField.Projectile.velocity==Microsoft.Xna.Framework.Vector2.Zero&&compressionField.CanDamage()==false,"Compression invalid source remains harmless after AI");Check(compressionField.Projectile.timeLeft==(compressionMode==1?(compressionReason==7?1861:1800):6),"Compression authority invalid source short fade, client waits");
}
{
 var fixture=CompressionFixture();var compressionField=fixture.Field;compressionField.Projectile.timeLeft=1500;
 byte[] CompressionWire(){using var stream=new MemoryStream();compressionField.SendExtraAI(new BinaryWriter(stream));return stream.ToArray();}var compressionWire=CompressionWire();Check(compressionWire.Length==17,"Compression full source/extent/age/cancellation wire seventeen bytes");
 for(int compressionLength=0;compressionLength<17;compressionLength++){try{compressionField.ReceiveExtraAI(new BinaryReader(new MemoryStream(compressionWire[..compressionLength])));throw new Exception("truncated compression accepted");}catch(EndOfStreamException){}Check(CompressionWire().SequenceEqual(compressionWire),"Compression all compressionField reads atomic");}
 var remoteField=new CoreArchiveCompressionProjectile();remoteField.SetDefaults();remoteField.ReceiveExtraAI(new BinaryReader(new MemoryStream(compressionWire)));Check(remoteField.Projectile.timeLeft==1500&&remoteField.SafeHalfSize==400,"Compression late snapshot preserves shrinking age");
 var staleCompression=(byte[])compressionWire.Clone();BitConverter.GetBytes((short)1600).CopyTo(staleCompression,14);remoteField.ReceiveExtraAI(new BinaryReader(new MemoryStream(staleCompression)));Check(remoteField.Projectile.timeLeft==1500&&remoteField.SafeHalfSize==400,"Compression old age cannot enlarge safe space");
 foreach (float conflictingHalf in new[] { 480f, 960f })
 {
     var widerSnapshot = (byte[])compressionWire.Clone();
     BitConverter.GetBytes(640f).CopyTo(widerSnapshot, 10);
     var fixedField = new CoreArchiveCompressionProjectile();
     fixedField.SetDefaults();
     fixedField.ReceiveExtraAI(new BinaryReader(new MemoryStream(widerSnapshot)));
     Check(fixedField.CanDamage() == true && fixedField.SafeHalfSize == 480f,
         "First compression snapshot supplies the original arena extent");
     var conflictingSnapshot = (byte[])widerSnapshot.Clone();
     BitConverter.GetBytes(conflictingHalf).CopyTo(conflictingSnapshot, 10);
     fixedField.ReceiveExtraAI(new BinaryReader(new MemoryStream(conflictingSnapshot)));
     Check(fixedField.Projectile.timeLeft == 0 && fixedField.CanDamage() == false,
         "Inconsistent arena extent cannot relocate the safe boundary of a live compression");
     fixedField.ReceiveExtraAI(new BinaryReader(new MemoryStream(widerSnapshot)));
     Check(fixedField.CanDamage() == false, "An older valid snapshot cannot reopen a conflicting compression field");
 }
 staleCompression[16]=1;remoteField.ReceiveExtraAI(new BinaryReader(new MemoryStream(staleCompression)));remoteField.ReceiveExtraAI(new BinaryReader(new MemoryStream(compressionWire)));Check(remoteField.CanDamage()==false,"Compression old live packet cannot revive cancelled compressionField");
}
{
 var fixture=CompressionFixture();var compressionField=fixture.Field;Main.player[1].Center=new(1600,0);compressionField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(fixture.Core.NPC));Check(compressionField.SafeHalfSize==1760,"Compression initial area includes other living participants");compressionField.Projectile.timeLeft=1200;compressionField.AI();Main.player[1]=new(){whoAmI=1,Center=new(700,0)};
 for(int newcomerFrame=1;newcomerFrame<=134;newcomerFrame++){compressionField.AI();Check(compressionField.CanHitPlayer(Main.player[1])==(newcomerFrame==134),"Compression distant newcomer gets approach time plus sixty frame warning");}
 var departing = Main.player[1];
 Main.player[1] = new Player { whoAmI = 1, Center = departing.Center };
 Check(!compressionField.CanHitPlayer(departing) && !compressionField.CanHitPlayer(Main.player[1]),
     "Compression rejects both the stale player object and its replacement before the next hazard update");
 for (int frame = 1; frame <= 134; frame++)
 {
     compressionField.AI();
     Check(compressionField.CanHitPlayer(Main.player[1]) == (frame == 134),
         "Reused player slot starts a full independent entry allowance");
 }
 Main.player[1].dead=true;compressionField.AI();Main.player[1].dead=false;compressionField.AI();Check(!compressionField.CanHitPlayer(Main.player[1]),"Compression revive restarts entry grace even on same Player object");
}
{
 var fixture = CompressionFixture();
 var spectatorField = fixture.Field;
 var spectator = Main.player[1];
 spectator.Center = new(1600, 0);
 spectator.ghost = true;
 spectatorField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(fixture.Core.NPC));
 Check(spectatorField.SafeHalfSize == 480, "A distant spectator cannot widen the initial compression arena.");
 spectator.Center = new(700, 0);
 spectator.ghost = false;
 spectatorField.Projectile.timeLeft = 1200;
 for (int frame = 0; frame < 134; frame++) spectatorField.AI();
 Check(spectatorField.CanHitPlayer(spectator), "A returning combatant can be hit after the full entry grace.");
 spectator.ghost = true;
 Check(!spectatorField.CanHitPlayer(spectator), "Spectators are immune immediately, before the next hazard update.");
 spectatorField.AI();
 spectator.ghost = false;
 spectatorField.AI();
 Check(!spectatorField.CanHitPlayer(spectator), "Returning from spectator mode starts a new entry grace.");
 Main.netMode = NetmodeID.MultiplayerClient;
 Main.dedServ = false;
 Main.player[0].ghost = true;
 fixture.Core.NPC.target = 1;
 CombatText.Calls = 0;
 spectatorField.AI();
 Check(CombatText.Calls == 0, "The local spectator does not receive the compression warning.");
 Main.dedServ = true;
}
{
 var fixture=CompressionFixture();var compressionField=fixture.Field;Main.netMode=1;Main.dedServ=false;CombatText.Calls=0;compressionField.Projectile.timeLeft=1800;compressionField.AI();compressionField.AI();Check(CombatText.Calls==1&&CombatText.LastText.EndsWith("Compression"),"Compression client instruction once at local player");Main.spriteBatch.Boxes.Clear();Main.screenPosition=new(20,30);var compressionTint=default(Microsoft.Xna.Framework.Color);compressionField.PreDraw(ref compressionTint);Check(Main.spriteBatch.Boxes.Count==4&&Main.spriteBatch.Boxes[0]==new Microsoft.Xna.Framework.Rectangle(-500,-510,960,4),"Compression draws four boundaries at actual safe extent and camera offset");Main.dedServ=true;compressionField.PreDraw(ref compressionTint);Check(Main.spriteBatch.Boxes.Count==4,"Compression dedicated server avoids graphics");
}
Check(new CoreArchiveCompressionProjectile().CanHitNPC(new NPC())==false,"Compression never harms town NPCs or puzzle entities");
foreach(int anchorMode in new[]{0,1,2}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;var anchoredWave=new FurnaceSlamWaveProjectile();anchoredWave.SetDefaults();anchoredWave.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));anchoredWave.Projectile.Center=new(200,200);Main.netMode=anchorMode;
 Check(anchoredWave.Projectile.width==32&&anchoredWave.Projectile.height==32,"furnace wave uses small physical anchor");
 foreach(int contactX in new[]{59,60,61,180,200,300,339,340})Check(anchoredWave.Colliding(default,new(contactX,190,1,1))==(contactX>=60&&contactX<340),"furnace full-width collision preserves warning extent");
 Check(anchoredWave.Colliding(default,new(300,184,20,32))==true&&anchoredWave.Colliding(default,new(300,216,20,10))==false,"furnace distant edge collision and exact vertical boundary");Main.npc[3].active=false;Check(anchoredWave.Colliding(default,new(200,190,10,10))==false,"furnace cancelled source cannot collide");
}
foreach(int hitMode in new[]{0,1,2})foreach(var beam in new XianXia.Common.Projectiles.HostileJudgmentBeamProjectile[]{new TabletJudgmentBeamProjectile(),new InspectorDecreeBeamProjectile(),new InspectorVerdictBladeProjectile(),new CoreSeveranceBladeProjectile(),new FurnaceSlamWaveProjectile()}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;beam.SetDefaults();beam.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));Main.netMode=hitMode;Collision.Blocked=false;
 Check(beam.CanHitPlayer(new Player()),"all shared beams retain valid player contact");foreach(var badVictim in new Player[]{null,new(){Center=new(float.NaN,0)},new(){velocity=new(float.NaN,0)},new(){velocity=new(0,float.PositiveInfinity)},new(){dead=true},new(){active=false}})Check(!beam.CanHitPlayer(badVictim),"all shared beams reject malformed actual contact player");Collision.Blocked=true;Check(!beam.CanHitPlayer(new Player()),"all shared beams preserve wall rejection");Collision.Blocked=false;
}
foreach(int columnMode in new[]{0,1,2}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;var column=new TabletJudgmentBeamProjectile();column.SetDefaults();column.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));column.Projectile.Center=new(200,200);Main.netMode=columnMode;
 Check(column.Projectile.width==32&&column.Projectile.height==32,"tablet column small world-safe anchor");foreach(int targetY in new[]{-41,-40,-39,0,220,439,440})Check(column.Colliding(default,new(200,targetY,1,1))==(targetY>=-40&&targetY<440),"tablet full-height custom collision exact boundaries");Main.npc[3].active=false;Check(column.Colliding(default,new(200,400,10,10))==false,"tablet lost source cannot collide outside anchor");
}
foreach(int decreeMode in new[]{0,1,2}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;var decree=new InspectorDecreeBeamProjectile();decree.SetDefaults();decree.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));decree.Projectile.Center=new(200,200);Main.netMode=decreeMode;
 foreach(var box in new[]{new Microsoft.Xna.Framework.Rectangle(231,400,1,1),new(232,400,1,1),new(200,439,1,1),new(200,440,1,1)})Check(decree.Colliding(default,box)==(box.X<232&&box.Y<440),"inspector full-width/full-height collision extends beyond anchor with strict edge");Main.npc[3].active=false;Check(decree.Colliding(default,new(231,400,1,1))==false,"inspector lost source disables far collision");
}
foreach(int bladeMode in new[]{0,1,2})foreach(var blade in new XianXia.Common.Projectiles.HostileJudgmentBeamProjectile[]{new CoreSeveranceBladeProjectile(),new InspectorVerdictBladeProjectile()}){
 Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();Main.npc[3].active=true;blade.SetDefaults();blade.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Main.npc[3]));blade.Projectile.Center=new(200,200);Main.netMode=bladeMode;bool coreWide=blade is CoreSeveranceBladeProjectile;int right=coreWide?440:280;
 Check(blade.Projectile.width==32&&blade.Projectile.height==32,"wide blade physical anchor small");Check(blade.Colliding(default,new(right-1,200,1,1))==true&&blade.Colliding(default,new(right,200,1,1))==false,"wide blade retains full horizontal collision with exact boundary");if(!coreWide)Check(blade.Colliding(default,new(260,223,1,1))==true&&blade.Colliding(default,new(260,224,1,1))==false,"verdict retains full forty-eight pixel height");Main.npc[3].active=false;Check(blade.Colliding(default,new(200,200,10,10))==false,"wide blade lost source cannot collide");
}
Console.WriteLine($"Actual telegraph hook regression passed: {assertions} assertions; mocked graphics/spawn boundary.");

// Keep the same NPC object, type and ModNPC. Only its synchronized encounter identity changes.
Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();
var reusedParent=Main.npc[3];reusedParent.active=true;long originalEncounter=reusedParent.Identity.GetIdentity(reusedParent);
var oldEncounterField=new BossArrayFieldProjectile();oldEncounterField.SetDefaults();oldEncounterField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(reusedParent));oldEncounterField.Projectile.timeLeft=50;
Check(oldEncounterField.CanDamage()==true,"Real identity source control is initially harmful");
reusedParent.Identity.SetDefaults(reusedParent);long replacementEncounter=reusedParent.Identity.GetIdentity(reusedParent);Check(replacementEncounter>originalEncounter,"Reused slot control has a newer authority identity");
Main.netMode=1;
Check(oldEncounterField.CanDamage()==false,"Client immediately rejects old hazard after same-object same-type source identity replacement");
Console.WriteLine($"Including client encounter identity regression: {assertions} assertions.");

void PrimeIdentity(NPC npc){int previousMode=Main.netMode;Main.netMode=0;npc.Identity.GetIdentity(npc);Main.netMode=previousMode;}

// A complete projectile source packet may arrive before its parent NPC identity.
Main.netMode=0;Main.player=[new(),new()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i,active=false}).ToArray();var sourceParent=Main.npc[3];sourceParent.active=true;
var sentField=new BossArrayFieldProjectile();sentField.SetDefaults();sentField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(sourceParent));sentField.Projectile.timeLeft=50;byte[] sentFieldWire=SourceWire(sentField);
using var firstNpcWire=new MemoryStream();sourceParent.Identity.SendExtraAI(sourceParent,null,new BinaryWriter(firstNpcWire));
sourceParent.Identity.SetDefaults(sourceParent);long nextEncounter=sourceParent.Identity.GetIdentity(sourceParent);using var nextNpcWire=new MemoryStream();sourceParent.Identity.SendExtraAI(sourceParent,null,new BinaryWriter(nextNpcWire));
var nextShot=new BossArrayFieldProjectile();nextShot.SetDefaults();nextShot.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(sourceParent));nextShot.Projectile.timeLeft=50;byte[] nextShotWire=SourceWire(nextShot);
Main.netMode=1;new XianXia.Common.Systems.NpcEncounterIdentitySystem().ClearWorld();var clientParent=new NPC{whoAmI=3,active=true,type=sourceParent.type};Main.npc[3]=clientParent;
var receivedField=new BossArrayFieldProjectile();receivedField.SetDefaults();receivedField.Projectile.timeLeft=50;Check(receivedField.CanDamage()==false,"Client projectile waits for full source metadata before any damage");
using(var stream=new MemoryStream(sentFieldWire))receivedField.ReceiveExtraAI(new BinaryReader(stream));Check(receivedField.CanDamage()==false,"Client shot waits when its NPC identity packet is late");
using(var stream=new MemoryStream(firstNpcWire.ToArray()))clientParent.Identity.ReceiveExtraAI(clientParent,null,new BinaryReader(stream));Check(receivedField.CanDamage()==true,"Matching source and NPC identity activate the valid client shot");
using(var stream=new MemoryStream(nextNpcWire.ToArray()))clientParent.Identity.ReceiveExtraAI(clientParent,null,new BinaryReader(stream));Check(receivedField.CanDamage()==false,"New identity on the same live NPC immediately blocks the old shot before cancellation AI");
using(var stream=new MemoryStream(firstNpcWire.ToArray()))clientParent.Identity.ReceiveExtraAI(clientParent,null,new BinaryReader(stream));using(var stream=new MemoryStream(sentFieldWire))receivedField.ReceiveExtraAI(new BinaryReader(stream));Check(receivedField.CanDamage()==false,"Replayed old NPC and projectile packets cannot restore an old source");
var currentShot=new BossArrayFieldProjectile();currentShot.SetDefaults();using(var stream=new MemoryStream(nextShotWire))currentShot.ReceiveExtraAI(new BinaryReader(stream));Check(currentShot.CanDamage()==true,"NPC-first ordering also accepts its current shot");
var missingIdentity=(byte[])nextShotWire.Clone();Array.Clear(missingIdentity,19,8);using(var stream=new MemoryStream(missingIdentity))currentShot.ReceiveExtraAI(new BinaryReader(stream));Check(currentShot.CanDamage()==false,"A bound NPC source with zero identity fails closed");
Console.WriteLine($"Including source/NPC packet ordering and replay: {assertions} assertions; transport mocked.");

// Spatial warning audio uses actual projectile AI with a recording audio boundary.
byte[] CueWire(int left) { var sender = new TribulationWarningLineProjectile(); sender.SetDefaults(); sender.Projectile.timeLeft = left; using var bytes = new MemoryStream(); sender.SendExtraAI(new BinaryWriter(bytes)); return bytes.ToArray(); }
void CueRead(TribulationWarningLineProjectile cue,int left) { using var bytes = new MemoryStream(CueWire(left)); cue.ReceiveExtraAI(new BinaryReader(bytes)); }
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
var cancelledPreview = new TribulationWarningLineProjectile();
cancelledPreview.SetDefaults();
cancelledPreview.Projectile.Center = new(200, 200);
byte[] cancelledPreviewWire = CueWire(6);
cancelledPreviewWire[2] = 1; // Shared source wire cancellation flag.
using (var stream = new MemoryStream(cancelledPreviewWire)) cancelledPreview.ReceiveExtraAI(new BinaryReader(stream));
CueRead(cancelledPreview, 36);
int previewLights = Lighting.Calls, previewDust = Dust.Calls, previewSounds = Terraria.Audio.SoundEngine.Calls;
Main.spriteBatch.Boxes.Clear();
var cancelledTint = default(Microsoft.Xna.Framework.Color);
cancelledPreview.AI();
Check(!cancelledPreview.PreDraw(ref cancelledTint) && Main.spriteBatch.Boxes.Count == 0,
    "A cancelled warning cannot draw its sprite or column after a stale packet");
Check(Lighting.Calls == previewLights && Dust.Calls == previewDust && Terraria.Audio.SoundEngine.Calls == previewSounds,
    "A cancelled warning emits no light, dust, or audio after a stale packet");
for (int left = 1; left <= 36; left++) {
 Main.netMode=NetmodeID.MultiplayerClient; Main.dedServ=false; Terraria.Audio.SoundEngine.Calls=0;
 var cue=new TribulationWarningLineProjectile(); cue.SetDefaults(); cue.Projectile.Center=new(160,80); CueRead(cue,left); cue.AI(); cue.AI();
 Check(Terraria.Audio.SoundEngine.Calls==(left>30?1:0),"Warning cue plays only once within initial six frames: "+left);
 if(left>30) Check(Terraria.Audio.SoundEngine.LastPosition==cue.Projectile.Center&&Terraria.Audio.SoundEngine.LastStyle.Volume==0.4f&&Terraria.Audio.SoundEngine.LastStyle.MaxInstances==3&&Terraria.Audio.SoundEngine.LastStyle.Identifier=="XianXia:TribulationWarning","Warning cue preserves spatial position volume and concurrency limit");
 CueRead(cue,36); cue.AI(); Check(Terraria.Audio.SoundEngine.Calls==(left>30?1:0),"Late or repeated source packet cannot replay warning cue: "+left);
}
foreach(bool late in new[]{false,true}) {
 Terraria.Audio.SoundEngine.Calls=0;var pending=new TribulationWarningLineProjectile();pending.SetDefaults();pending.Projectile.timeLeft=late?30:36;pending.AI();
 Check(Terraria.Audio.SoundEngine.Calls==0,"Unknown source cannot trigger warning cue");CueRead(pending,late?30:31);pending.AI();Check(Terraria.Audio.SoundEngine.Calls==(late?0:1),"Metadata arriving in cue window plays once; late metadata stays silent");
}
foreach(var context in new[]{(0,true),(NetmodeID.Server,true),(NetmodeID.Server,false)}) {
 Main.netMode=context.Item1;Main.dedServ=context.Item2;Terraria.Audio.SoundEngine.Calls=0;var silent=new TribulationWarningLineProjectile();silent.SetDefaults();silent.AI();Check(Terraria.Audio.SoundEngine.Calls==0,"Dedicated and server contexts never call warning audio");
}
Main.netMode=0;Main.dedServ=false;Terraria.Audio.SoundEngine.Calls=0;
var normalCue=new TribulationWarningLineProjectile();normalCue.SetDefaults();normalCue.AI();normalCue.AI();Check(Terraria.Audio.SoundEngine.Calls==1,"Single player environmental warning plays once");
Main.dedServ=true;
Console.WriteLine($"Including warning audio boundaries: {assertions} assertions; audio engine mocked.");

foreach(int mode in new[]{0,NetmodeID.Server,NetmodeID.MultiplayerClient}) foreach(int axis in new[]{0,1,2,3}) foreach(float invalid in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity}) {
 Main.netMode=mode;Main.dedServ=false;var marker=new TribulationWarningLineProjectile();marker.SetDefaults();
 marker.Projectile.Center=axis==0?new(invalid,100):axis==1?new(100,invalid):new(100,100);
 marker.Projectile.velocity=axis==2?new(invalid,0):axis==3?new(0,invalid):Microsoft.Xna.Framework.Vector2.Zero;
 int before=Projectile.Spawned,lights=Lighting.Calls,dust=Dust.Calls,sounds=Terraria.Audio.SoundEngine.Calls;
 marker.OnKill(0);Check(Projectile.Spawned==before,"Bad warning geometry cannot release even before AI");
 marker.AI();Check(Lighting.Calls==lights&&Dust.Calls==dust&&Terraria.Audio.SoundEngine.Calls==sounds,"Bad warning geometry cannot reach visuals or audio");
 marker.Projectile.Center=new(100,100);marker.Projectile.velocity=Microsoft.Xna.Framework.Vector2.Zero;marker.OnKill(0);
 Check(Projectile.Spawned==before,"Repaired coordinates cannot revive rejected warning");
 if(mode!=NetmodeID.MultiplayerClient) Check(marker.Projectile.timeLeft<=6&&marker.Projectile.netUpdate,"Authority retires and synchronizes bad warning");
}
Main.dedServ=true;
Console.WriteLine($"Including warning geometry boundaries: {assertions} assertions; engine boundaries mocked.");

foreach(bool lightning in new[]{false,true}) foreach(int axis in new[]{0,1,2,3}) foreach(float invalid in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity}) {
 Main.netMode=NetmodeID.Server;Terraria.ModLoader.ModProjectile sender=lightning?new TribulationLightningProjectile():new TribulationWarningLineProjectile();sender.SetDefaults();
 byte[] Write(Terraria.ModLoader.ModProjectile shot){using var stream=new MemoryStream();shot.SendExtraAI(new BinaryWriter(stream));return stream.ToArray();}
 byte[] stale=Write(sender);
 sender.Projectile.Center=axis==0?new(invalid,100):axis==1?new(100,invalid):new(100,100);
 sender.Projectile.velocity=axis==2?new(invalid,0):axis==3?new(0,invalid):Microsoft.Xna.Framework.Vector2.Zero;
 byte[] cancelled=Write(sender);Check(cancelled.Length==27&&cancelled[2]==1,"Serialization before AI publishes geometry cancellation without protocol changes");
 sender.Projectile.Center=new(100,100);sender.Projectile.velocity=Microsoft.Xna.Framework.Vector2.Zero;
 Check(Write(sender)[2]==1,"Repair cannot clear cancellation latched during serialization");
 Main.netMode=NetmodeID.MultiplayerClient;Terraria.ModLoader.ModProjectile receiver=lightning?new TribulationLightningProjectile():new TribulationWarningLineProjectile();receiver.SetDefaults();
 foreach(byte[] payload in new[]{cancelled,stale,cancelled}){using var stream=new MemoryStream(payload);receiver.ReceiveExtraAI(new BinaryReader(stream));}
 Main.netMode=NetmodeID.Server;int before=Projectile.Spawned;receiver.OnKill(0);
 Check(lightning?receiver.CanDamage()==false:Projectile.Spawned==before,"Cancelled receiver cannot revive attack after older valid payload replay");
}
foreach (bool npcSource in new[] { false, true })
foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
{
    Main.netMode = NetmodeID.Server;
    Collision.Blocked = false;
    Main.player = [new Player { whoAmI = 0 }, new Player { whoAmI = 1 }];
    Player caster = Main.player[0], spectator = Main.player[1];
    caster.Cultivation.tribulationTimer = 150;
    Main.npc = Enumerable.Range(0, Main.maxNPCs).Select(i => new NPC { whoAmI = i }).ToArray();
    NPC parent = Main.npc[3];
    parent.Heart.IsHeartDemon = true;
    parent.Heart.Caster = caster;
    PrimeIdentity(parent);
    foreach (var make in new Func<Terraria.ModLoader.ModProjectile>[] {
        () => new BossArrayFieldProjectile(), () => new TribulationLightningProjectile(),
        () => new BossSpiritBoltProjectile(), () => new EnemySpiritBoltProjectile() })
    {
        Main.netMode = NetmodeID.Server;
        var attack = make();
        attack.SetDefaults();
        attack.Projectile.timeLeft = 50;
        attack.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(npcSource ? (object)parent : caster));
        if (mode == NetmodeID.MultiplayerClient)
        {
            using var wire = new MemoryStream();
            attack.SendExtraAI(new BinaryWriter(wire));
            Main.netMode = mode;
            attack = make();
            attack.SetDefaults();
            wire.Position = 0;
            attack.ReceiveExtraAI(new BinaryReader(wire));
        }
        var sameSlotImpostor = new Player { whoAmI = 0 };
        Check(attack.CanHitPlayer(caster) && !attack.CanHitPlayer(spectator) && !attack.CanHitPlayer(sameSlotImpostor),
            "Personal attacks hit the current caster and reject spectators including copied slot metadata");
        Check(attack.CanHitNPC(new NPC()) == false, "Personal projectile rejects NPC hits after capture or receive");
        int spectatorBuffs = spectator.BuffCalls;
        attack.OnHitPlayer(spectator, default);
        Check(spectator.BuffCalls == spectatorBuffs, "Personal attack callbacks cannot apply debuffs to a spectator");
    }
}
Main.netMode = NetmodeID.Server;
var naturalNpc = Main.npc[3];
naturalNpc.Heart.IsHeartDemon = false;
var naturalBolt = new BossSpiritBoltProjectile();
naturalBolt.SetDefaults();
naturalBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(naturalNpc));
var ambientStrike = new TribulationLightningProjectile();
ambientStrike.SetDefaults();
Check(naturalBolt.CanHitNPC(new NPC()) == null && ambientStrike.CanHitNPC(new NPC()) == null,
    "Ordinary NPC and environmental projectiles keep the engine NPC hit rules");
Console.WriteLine($"Including personal hazard ownership: {assertions} assertions; engine boundaries mocked.");
