using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.NPCs.Enemies;

int checks=0;
void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
BlackFurnaceIronGolem Parent(){var boss=new BlackFurnaceIronGolem();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
IronShardSpirit Child(BlackFurnaceIronGolem boss,bool ready=true){var child=new IronShardSpirit();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));if(ready)child.NPC.ai[3]=0;return child;}
byte[] Save(Terraria.ModLoader.ModNPC npc){using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);npc.SendExtraAI(writer);return stream.ToArray();}
void Read(Terraria.ModLoader.ModNPC npc,byte[] data){using var stream=new MemoryStream(data);using var reader=new BinaryReader(stream);npc.ReceiveExtraAI(reader);}
bool Hit(IronShardSpirit child){int cooldown=0;return child.CanHitPlayer(Main.player[0],ref cooldown)&&child.CanHitNPC(new());}
void Reset(int mode=0){Main.netMode=mode;Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i}).ToArray();Main.player=[new(),new(){active=false}];NetMessage.Calls=0;}
Reset();var natural=new IronShardSpirit();natural.OnSpawn(new NaturalSource());Check(natural.PreAI()&&Hit(natural),"natural source unaffected");
var ordinary=new IronShardSpirit();ordinary.OnSpawn(new EntitySource_Parent(new NPC()));Check(ordinary.PreAI(),"ordinary parent unaffected");
for(int mode=0;mode<=2;mode++){
 for(int failure=0;failure<9;failure++){
  Reset();var boss=Parent();var child=Child(boss);Check(Hit(child),"live source hit");Main.netMode=mode;
  switch(failure){case 0:boss.NPC.active=false;break;case 1:boss.NPC.life=0;break;case 2:Main.player[0].dead=true;break;case 3:boss.NPC.target=255;break;case 4:child.NPC.Center=new(4001,0);break;case 5:child.NPC.velocity=new(float.NaN,0);break;case 6:Main.npc[3]=new(){active=true,life=100};break;case 7:Main.netMode=0;Parent();Main.netMode=mode;break;case 8:boss.NPC.Center=new(float.PositiveInfinity,0);break;}
  Check(!Hit(child)&&!child.PreAI(),"invalid source blocks AI and damage");
  Check(child.NPC.active==(mode==1),"only authority removes child");Check(NetMessage.Calls==(mode==2?1:0),"server sync once");
  child.PreAI();Check(NetMessage.Calls==(mode==2?1:0),"idempotent cleanup");
 }
}
Reset(2);var expiryBoss=Parent();var expiring=Child(expiryBoss);for(int tick=1;tick<900;tick++)Check(expiring.PreAI(),"alive before lifetime boundary");Check(!expiring.PreAI()&&!Hit(expiring)&&!expiring.NPC.active&&NetMessage.Calls==1,"expires at tick900");
Reset();var first=Parent();var firstSession=first.SummonSession;var second=Parent();Check(firstSession>0&&second.SummonSession!=firstSession,"slot replacement session unique");
var valid=Child(second);var wire=Save(valid);Check(wire.Length==14,"fixed child wire size");Check(Save(second).Length==8,"fixed boss wire size");
for(int length=0;length<wire.Length;length++){var copy=Child(second);var before=Save(copy);try{Read(copy,wire[..length]);throw new Exception("accepted truncated child");}catch(EndOfStreamException){}Check(Save(copy).SequenceEqual(before),"truncated packet atomic");}
for(int length=0;length<8;length++){var before=Save(second);try{Read(second,before[..length]);throw new Exception("accepted truncated boss");}catch(EndOfStreamException){}Check(Save(second).SequenceEqual(before),"truncated session atomic");}
Reset();var authority=Parent();var serverChild=Child(authority);var bossWire=Save(authority);var childWire=Save(serverChild);Main.netMode=1;var remote=new BlackFurnaceIronGolem();remote.NPC=authority.NPC;remote.NPC.ModNPC=remote;var remoteChild=new IronShardSpirit();remoteChild.NPC=new(){active=true,life=70};Read(remoteChild,childWire);
Check(!remoteChild.PreAI()&&!Hit(remoteChild)&&remoteChild.NPC.active,"child before parent packet waits harmlessly");Read(remote,bossWire);Check(remoteChild.PreAI()&&Hit(remoteChild),"parent packet restores client prediction");var age=Save(remoteChild);for(int i=0;i<1000;i++)remoteChild.PreAI();Check(Save(remoteChild).SequenceEqual(age),"client cannot expire authority child");
for(int slotIndex=0;slotIndex<3;slotIndex++)for(int sessionIndex=0;sessionIndex<3;sessionIndex++)for(int lifetimeIndex=0;lifetimeIndex<4;lifetimeIndex++){
 using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true)){writer.Write(true);writer.Write(new short[]{-1,3,short.MaxValue}[slotIndex]);writer.Write(new long[]{-1,0,authority.SummonSession}[sessionIndex]);writer.Write(new short[]{-1,0,900,short.MaxValue}[lifetimeIndex]);writer.Write((byte)0);}
 remoteChild=new IronShardSpirit{NPC=new(){active=true,life=70}};Read(remoteChild,stream.ToArray());bool expected=slotIndex==1&&sessionIndex==2&&lifetimeIndex>=2;Check(Hit(remoteChild)==expected,"malformed binding remains harmless or clamped");
}
MoonboneImmortal MoonParent(){var boss=new MoonboneImmortal();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
ArchivedImmortalSoul MoonChild(MoonboneImmortal boss){var child=new ArchivedImmortalSoul();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));return child;}
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4,5}){Reset();var boss=MoonParent();var child=MoonChild(boss);Main.netMode=mode;if(reason==0)boss.NPC.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)boss.NPC.target=255;else if(reason==3)child.NPC.Center=new(4001,0);else if(reason==4)child.NPC.velocity=new(float.NaN,0);else{Main.netMode=0;MoonParent();Main.netMode=mode;}int cooldown=0;Check(!child.CanHitPlayer(Main.player[0],ref cooldown),"invalid moon source contact blocked");Check(!child.PreAI()&&child.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid moon source freezes");Check(child.NPC.active==(mode==1),"only authority clears moon summons");Check(NetMessage.Calls==(mode==2?1:0),"moon cleanup dedicated broadcast");}
Reset();var moonOwner=MoonParent();var moonChild=MoonChild(moonOwner);for(int tick=0;tick<899;tick++)Check(moonChild.PreAI(),"moon summon lives before nine hundred ticks");Check(!moonChild.PreAI()&&!moonChild.NPC.active&&moonChild.NPC.damage==0,"moon expires without death rewards");Reset();moonOwner=MoonParent();moonChild=MoonChild(moonOwner);var moonWire=Save(moonChild);Check(moonWire.Length==14&&Save(moonOwner).Length==8,"moon source fixed wire layouts");for(int length=0;length<moonWire.Length;length++){try{Read(moonChild,moonWire[..length]);throw new Exception("truncated moon source accepted");}catch(EndOfStreamException){}Check(Save(moonChild).SequenceEqual(moonWire),"moon truncated source read atomic");}Main.netMode=1;for(int tick=0;tick<1000;tick++)moonChild.PreAI();Check(Save(moonChild).SequenceEqual(moonWire),"moon client never ages summon");Reset();var naturalMoon=new ArchivedImmortalSoul();naturalMoon.OnSpawn(new NaturalSource());Check(naturalMoon.PreAI(),"natural archived soul lifecycle unchanged");
foreach(bool moonKind in new[]{false,true})foreach(int mode in new[]{0,1,2}){
 Reset();Main.player[1].active=true;Terraria.ModLoader.ModNPC owner=moonKind?MoonParent():Parent();Terraria.ModLoader.ModNPC follower=moonKind?MoonChild((MoonboneImmortal)owner):Child((BlackFurnaceIronGolem)owner);owner.NPC.target=1;Main.netMode=mode;int cooldown=0;Check(!follower.CanHitPlayer(Main.player[0],ref cooldown)&&!follower.CanHitNPC(new()),"mismatched summon targets refuse contact immediately");var beforeTargetAge=Save(follower);bool runs=follower.PreAI();Check(runs==(mode!=1)&&follower.NPC.active,"target mismatch waits on client without deleting summon");if(mode==1){Check(Save(follower).SequenceEqual(beforeTargetAge)&&follower.NPC.target==0,"client waits without aging or choosing target");follower.NPC.target=1;Check(follower.PreAI()&&follower.CanHitPlayer(Main.player[1],ref cooldown),"matching authority target packet restores client summon");}else{Check(follower.NPC.target==1&&follower.NPC.netUpdate&&follower.CanHitPlayer(Main.player[1],ref cooldown),"authority aligns and synchronizes summon target");}
}
TribulationCloudAvatar CloudParent(){var boss=new TribulationCloudAvatar();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
TribulationCloudling CloudChild(TribulationCloudAvatar boss){var child=new TribulationCloudling();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));return child;}
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4,5}){Reset();var boss=CloudParent();var child=CloudChild(boss);Main.netMode=mode;if(reason==0)boss.NPC.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)boss.NPC.target=255;else if(reason==3)child.NPC.Center=new(4001,0);else if(reason==4)child.NPC.velocity=new(float.NaN,0);else{Main.netMode=0;CloudParent();Main.netMode=mode;}int cooldown=0;Check(!child.CanHitPlayer(Main.player[0],ref cooldown),"invalid cloud source contact blocked");Check(!child.PreAI()&&child.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid cloud source freezes");Check(child.NPC.active==(mode==1),"only authority clears cloud summons");Check(NetMessage.Calls==(mode==2?1:0),"cloud cleanup dedicated broadcast");}
Reset();var cloudOwner=CloudParent();var cloudChild=CloudChild(cloudOwner);for(int tick=0;tick<899;tick++)Check(cloudChild.PreAI(),"cloud summon lives before nine hundred ticks");Check(!cloudChild.PreAI()&&!cloudChild.NPC.active&&cloudChild.NPC.damage==0,"cloud expires without death rewards");Reset();cloudOwner=CloudParent();cloudChild=CloudChild(cloudOwner);var cloudWire=Save(cloudChild);Check(cloudWire.Length==13&&Save(cloudOwner).Length==8,"cloud source fixed wire layouts");for(int length=0;length<13;length++){try{Read(cloudChild,cloudWire[..length]);throw new Exception("truncated cloud source accepted");}catch(EndOfStreamException){}Check(Save(cloudChild).SequenceEqual(cloudWire),"cloud truncated source read atomic");}Main.netMode=1;for(int tick=0;tick<1000;tick++)cloudChild.PreAI();Check(Save(cloudChild).SequenceEqual(cloudWire),"cloud client never ages summon");Reset();var naturalCloud=new TribulationCloudling();naturalCloud.OnSpawn(new NaturalSource());Check(naturalCloud.PreAI(),"natural archived soul lifecycle unchanged");

foreach(int mode in new[]{0,1,2}) {
 Reset();Main.player[1].active=true;var boss=CloudParent();var child=CloudChild(boss);boss.NPC.target=1;Main.netMode=mode;int cooldown=0;
 Check(!child.CanHitPlayer(Main.player[0],ref cooldown)&&!child.CanHitNPC(new()),"Cloud target mismatch blocks contact before AI");var before=Save(child);
 Check(child.PreAI()==(mode!=1)&&child.NPC.active,"Cloud target mismatch waits on client and aligns on authority");
 if(mode==1){Check(Save(child).SequenceEqual(before),"Waiting cloud client never ages summon");child.NPC.target=1;}else Check(child.NPC.target==1&&child.NPC.netUpdate,"Authority synchronizes cloud follower target");
 Check(child.PreAI()&&child.CanHitPlayer(Main.player[1],ref cooldown),"Cloud matching target resumes normal AI and contact");
}
Reset();var orderedCloud=CloudParent();var orderedChild=CloudChild(orderedCloud);var parentPacket=Save(orderedCloud);var childPacket=Save(orderedChild);Main.netMode=1;
var remoteCloud=new TribulationCloudAvatar{NPC=orderedCloud.NPC};remoteCloud.NPC.ModNPC=remoteCloud;var remoteCloudChild=new TribulationCloudling{NPC=new(){active=true,life=70}};Read(remoteCloudChild,childPacket);int cloudCooldown=0;
Check(!remoteCloudChild.PreAI()&&!remoteCloudChild.CanHitPlayer(Main.player[0],ref cloudCooldown)&&remoteCloudChild.NPC.active,"Cloud child packet before parent waits harmlessly");Read(remoteCloud,parentPacket);Check(remoteCloudChild.PreAI()&&remoteCloudChild.CanHitPlayer(Main.player[0],ref cloudCooldown),"Late cloud parent session restores client prediction");
for(int length=0;length<8;length++){var before=Save(remoteCloud);try{Read(remoteCloud,parentPacket[..length]);throw new Exception("truncated cloud parent accepted");}catch(EndOfStreamException){}Check(Save(remoteCloud).SequenceEqual(before),"Cloud parent truncated packet atomic");}
{
FormlessSwordSoul SwordParent(){var boss=new FormlessSwordSoul();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
ObsessedSwordCultivator SwordChild(FormlessSwordSoul boss){var child=new ObsessedSwordCultivator();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));return child;}
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4,5}){Reset();var boss=SwordParent();var child=SwordChild(boss);Main.netMode=mode;if(reason==0)boss.NPC.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)boss.NPC.target=255;else if(reason==3)child.NPC.Center=new(4001,0);else if(reason==4)child.NPC.velocity=new(float.NaN,0);else{Main.netMode=0;SwordParent();Main.netMode=mode;}int cooldown=0;Check(!child.CanHitPlayer(Main.player[0],ref cooldown),"invalid sword source contact blocked");Check(!child.PreAI()&&child.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid sword source freezes");Check(child.NPC.active==(mode==1),"only authority clears sword summons");Check(NetMessage.Calls==(mode==2?1:0),"sword cleanup dedicated broadcast");}
Reset();var swordOwner=SwordParent();var swordChild=SwordChild(swordOwner);for(int tick=0;tick<899;tick++)Check(swordChild.PreAI(),"sword summon lives before nine hundred ticks");Check(!swordChild.PreAI()&&!swordChild.NPC.active&&swordChild.NPC.damage==0,"sword expires without death rewards");Reset();swordOwner=SwordParent();swordChild=SwordChild(swordOwner);var swordWire=Save(swordChild);Check(swordWire.Length==13&&Save(swordOwner).Length==8,"sword source fixed wire layouts");for(int length=0;length<13;length++){try{Read(swordChild,swordWire[..length]);throw new Exception("truncated sword source accepted");}catch(EndOfStreamException){}Check(Save(swordChild).SequenceEqual(swordWire),"sword truncated source read atomic");}Main.netMode=1;for(int tick=0;tick<1000;tick++)swordChild.PreAI();Check(Save(swordChild).SequenceEqual(swordWire),"sword client never ages summon");Reset();var naturalSword=new ObsessedSwordCultivator();naturalSword.OnSpawn(new NaturalSource());Check(naturalSword.PreAI(),"natural sword cultivator lifecycle unchanged");

foreach(int mode in new[]{0,1,2}) {
 Reset();Main.player[1].active=true;var boss=SwordParent();var child=SwordChild(boss);boss.NPC.target=1;Main.netMode=mode;int cooldown=0;
 Check(!child.CanHitPlayer(Main.player[0],ref cooldown)&&!child.CanHitNPC(new()),"Sword target mismatch blocks contact before AI");var before=Save(child);
 Check(child.PreAI()==(mode!=1)&&child.NPC.active,"Sword target mismatch waits on client and aligns on authority");
 if(mode==1){Check(Save(child).SequenceEqual(before),"Waiting sword client never ages summon");child.NPC.target=1;}else Check(child.NPC.target==1&&child.NPC.netUpdate,"Authority synchronizes sword follower target");
 Check(child.PreAI()&&child.CanHitPlayer(Main.player[1],ref cooldown),"Sword matching target resumes normal AI and contact");
}
Reset();var orderedSword=SwordParent();var orderedSwordChild=SwordChild(orderedSword);var swordParentPacket=Save(orderedSword);var swordChildPacket=Save(orderedSwordChild);Main.netMode=1;
var remoteSword=new FormlessSwordSoul{NPC=orderedSword.NPC};remoteSword.NPC.ModNPC=remoteSword;var remoteSwordChild=new ObsessedSwordCultivator{NPC=new(){active=true,life=70}};Read(remoteSwordChild,swordChildPacket);int swordCooldown=0;
Check(!remoteSwordChild.PreAI()&&!remoteSwordChild.CanHitPlayer(Main.player[0],ref swordCooldown)&&remoteSwordChild.NPC.active,"Sword child packet before parent waits harmlessly");Read(remoteSword,swordParentPacket);Check(remoteSwordChild.PreAI()&&remoteSwordChild.CanHitPlayer(Main.player[0],ref swordCooldown),"Late sword parent session restores client prediction");
for(int length=0;length<8;length++){var before=Save(remoteSword);try{Read(remoteSword,swordParentPacket[..length]);throw new Exception("truncated sword parent accepted");}catch(EndOfStreamException){}Check(Save(remoteSword).SequenceEqual(before),"Sword parent truncated packet atomic");}
}
{
GreenwoodMedicineKingEcho VineParent(){var boss=new GreenwoodMedicineKingEcho();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
HerbGardenVineSpirit VineChild(GreenwoodMedicineKingEcho boss){var child=new HerbGardenVineSpirit();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));return child;}
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4,5}){Reset();var boss=VineParent();var child=VineChild(boss);Main.netMode=mode;if(reason==0)boss.NPC.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)boss.NPC.target=255;else if(reason==3)child.NPC.Center=new(4001,0);else if(reason==4)child.NPC.velocity=new(float.NaN,0);else{Main.netMode=0;VineParent();Main.netMode=mode;}int cooldown=0;Check(!child.CanHitPlayer(Main.player[0],ref cooldown),"invalid vine source contact blocked");Check(!child.PreAI()&&child.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid vine source freezes");Check(child.NPC.active==(mode==1),"only authority clears vine summons");Check(NetMessage.Calls==(mode==2?1:0),"vine cleanup dedicated broadcast");}
Reset();var vineOwner=VineParent();var vineChild=VineChild(vineOwner);for(int tick=0;tick<899;tick++)Check(vineChild.PreAI(),"vine summon lives before nine hundred ticks");Check(!vineChild.PreAI()&&!vineChild.NPC.active&&vineChild.NPC.damage==0,"vine expires without death rewards");Reset();vineOwner=VineParent();vineChild=VineChild(vineOwner);var vineWire=Save(vineChild);Check(vineWire.Length==14&&Save(vineOwner).Length==8,"vine source fixed wire layouts");for(int length=0;length<vineWire.Length;length++){try{Read(vineChild,vineWire[..length]);throw new Exception("truncated vine source accepted");}catch(EndOfStreamException){}Check(Save(vineChild).SequenceEqual(vineWire),"vine truncated source read atomic");}Main.netMode=1;for(int tick=0;tick<1000;tick++)vineChild.PreAI();Check(Save(vineChild).SequenceEqual(vineWire),"vine client never ages summon");Reset();var naturalVine=new HerbGardenVineSpirit();naturalVine.OnSpawn(new NaturalSource());Check(naturalVine.PreAI(),"natural vine spirit lifecycle unchanged");

using (var packet = new MemoryStream())
{
 using var writer = new BinaryWriter(packet);
 byte[] idle = Save(naturalVine);
 writer.Write(idle, 0, idle.Length - 1);
 writer.Write((byte)25);
 writer.Write(1f);
 writer.Write(0f);
 byte[] warning = packet.ToArray();
 for (int length = idle.Length; length < warning.Length; length++)
 {
  try { Read(naturalVine, warning[..length]); throw new Exception("truncated vine warning accepted"); }
  catch (EndOfStreamException) { }
  Check(Save(naturalVine).SequenceEqual(idle), "Truncated warning leaves the vine snapshot intact");
 }
 Read(naturalVine, warning);
 Check(Save(naturalVine).SequenceEqual(warning), "Valid vine warning round-trips with the binding");
 BitConverter.GetBytes(float.NaN).CopyTo(warning, idle.Length);
 Read(naturalVine, warning);
 Check(Save(naturalVine).SequenceEqual(idle), "Non-finite warning clears without changing source binding");
}

foreach(int mode in new[]{0,1,2}) {
 Reset();Main.player[1].active=true;var boss=VineParent();var child=VineChild(boss);boss.NPC.target=1;Main.netMode=mode;int cooldown=0;
 Check(!child.CanHitPlayer(Main.player[0],ref cooldown)&&!child.CanHitNPC(new()),"Vine target mismatch blocks contact before AI");var before=Save(child);
 Check(child.PreAI()==(mode!=1)&&child.NPC.active,"Vine target mismatch waits on client and aligns on authority");
 if(mode==1){Check(Save(child).SequenceEqual(before),"Waiting vine client never ages summon");child.NPC.target=1;}else Check(child.NPC.target==1&&child.NPC.netUpdate,"Authority synchronizes vine follower target");
 Check(child.PreAI()&&child.CanHitPlayer(Main.player[1],ref cooldown),"Vine matching target resumes normal AI and contact");
}
Reset();var orderedVine=VineParent();var orderedVineChild=VineChild(orderedVine);var vineParentPacket=Save(orderedVine);var vineChildPacket=Save(orderedVineChild);Main.netMode=1;
var remoteVine=new GreenwoodMedicineKingEcho{NPC=orderedVine.NPC};remoteVine.NPC.ModNPC=remoteVine;var remoteVineChild=new HerbGardenVineSpirit{NPC=new(){active=true,life=70}};Read(remoteVineChild,vineChildPacket);int vineCooldown=0;
Check(!remoteVineChild.PreAI()&&!remoteVineChild.CanHitPlayer(Main.player[0],ref vineCooldown)&&remoteVineChild.NPC.active,"Vine child packet before parent waits harmlessly");Read(remoteVine,vineParentPacket);Check(remoteVineChild.PreAI()&&remoteVineChild.CanHitPlayer(Main.player[0],ref vineCooldown),"Late vine parent session restores client prediction");
for(int length=0;length<8;length++){var before=Save(remoteVine);try{Read(remoteVine,vineParentPacket[..length]);throw new Exception("truncated vine parent accepted");}catch(EndOfStreamException){}Check(Save(remoteVine).SequenceEqual(before),"Vine parent truncated packet atomic");}
}
{
BrokenHeavenInspector PuppetParent(){var boss=new BrokenHeavenInspector();boss.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=boss};Main.npc[3]=boss.NPC;return boss;}
CelestialPuppet PuppetChild(BrokenHeavenInspector boss){var child=new CelestialPuppet();child.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=child};child.OnSpawn(new EntitySource_Parent(boss.NPC));return child;}
foreach(int mode in new[]{0,1,2})foreach(int reason in new[]{0,1,2,3,4,5}){Reset();var boss=PuppetParent();var child=PuppetChild(boss);Main.netMode=mode;if(reason==0)boss.NPC.active=false;else if(reason==1)Main.player[0].dead=true;else if(reason==2)boss.NPC.target=255;else if(reason==3)child.NPC.Center=new(4001,0);else if(reason==4)child.NPC.velocity=new(float.NaN,0);else{Main.netMode=0;PuppetParent();Main.netMode=mode;}int cooldown=0;Check(!child.CanHitPlayer(Main.player[0],ref cooldown),"invalid puppet source contact blocked");Check(!child.PreAI()&&child.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"invalid puppet source freezes");Check(child.NPC.active==(mode==1),"only authority clears puppet summons");Check(NetMessage.Calls==(mode==2?1:0),"puppet cleanup dedicated broadcast");}
Reset();var puppetOwner=PuppetParent();var puppetChild=PuppetChild(puppetOwner);for(int tick=0;tick<899;tick++)Check(puppetChild.PreAI(),"puppet summon lives before nine hundred ticks");Check(!puppetChild.PreAI()&&!puppetChild.NPC.active&&puppetChild.NPC.damage==0,"puppet expires without death rewards");Reset();puppetOwner=PuppetParent();puppetChild=PuppetChild(puppetOwner);var puppetWire=Save(puppetChild);Check(puppetWire.Length==14&&Save(puppetOwner).Length==8,"puppet source fixed wire layouts");for(int length=0;length<puppetWire.Length;length++){try{Read(puppetChild,puppetWire[..length]);throw new Exception("truncated puppet source accepted");}catch(EndOfStreamException){}Check(Save(puppetChild).SequenceEqual(puppetWire),"puppet truncated source read atomic");}Main.netMode=1;for(int tick=0;tick<1000;tick++)puppetChild.PreAI();Check(Save(puppetChild).SequenceEqual(puppetWire),"puppet client never ages summon");Reset();var naturalPuppet=new CelestialPuppet();naturalPuppet.OnSpawn(new NaturalSource());Check(naturalPuppet.PreAI(),"natural puppet spirit lifecycle unchanged");

foreach(int mode in new[]{0,1,2}) {
 Reset();Main.player[1].active=true;var boss=PuppetParent();var child=PuppetChild(boss);boss.NPC.target=1;Main.netMode=mode;int cooldown=0;
 Check(!child.CanHitPlayer(Main.player[0],ref cooldown)&&!child.CanHitNPC(new()),"Puppet target mismatch blocks contact before AI");var before=Save(child);
 Check(child.PreAI()==(mode!=1)&&child.NPC.active,"Puppet target mismatch waits on client and aligns on authority");
 if(mode==1){Check(Save(child).SequenceEqual(before),"Waiting puppet client never ages summon");child.NPC.target=1;}else Check(child.NPC.target==1&&child.NPC.netUpdate,"Authority synchronizes puppet follower target");
 Check(child.PreAI()&&child.CanHitPlayer(Main.player[1],ref cooldown),"Puppet matching target resumes normal AI and contact");
}
Reset();var orderedPuppet=PuppetParent();var orderedPuppetChild=PuppetChild(orderedPuppet);var puppetParentPacket=Save(orderedPuppet);var puppetChildPacket=Save(orderedPuppetChild);Main.netMode=1;
var remotePuppet=new BrokenHeavenInspector{NPC=orderedPuppet.NPC};remotePuppet.NPC.ModNPC=remotePuppet;var remotePuppetChild=new CelestialPuppet{NPC=new(){active=true,life=70}};Read(remotePuppetChild,puppetChildPacket);int puppetCooldown=0;
Check(!remotePuppetChild.PreAI()&&!remotePuppetChild.CanHitPlayer(Main.player[0],ref puppetCooldown)&&remotePuppetChild.NPC.active,"Puppet child packet before parent waits harmlessly");Read(remotePuppet,puppetParentPacket);Check(remotePuppetChild.PreAI()&&remotePuppetChild.CanHitPlayer(Main.player[0],ref puppetCooldown),"Late puppet parent session restores client prediction");
for(int length=0;length<8;length++){var before=Save(remotePuppet);try{Read(remotePuppet,puppetParentPacket[..length]);throw new Exception("truncated puppet parent accepted");}catch(EndOfStreamException){}Check(Save(remotePuppet).SequenceEqual(before),"Puppet parent truncated packet atomic");}
}
foreach(int warningMode in new[]{0,1,2}) {
 Reset();var warningBoss=Parent();var warningChild=Child(warningBoss,false);Main.netMode=warningMode;
 Check(!Hit(warningChild),"fresh furnace shard harmless before first AI");var warningWire=Save(warningChild);
 for(int frame=1;frame<=45;frame++){Check(!warningChild.PreAI()&&!Hit(warningChild)&&warningChild.NPC.active,"furnace shard exact harmless birth warning");Check(warningChild.NPC.velocity==Microsoft.Xna.Framework.Vector2.Zero,"furnace shard warning stays stationary");}
 if(warningMode==1){Check(Save(warningChild).SequenceEqual(warningWire)&&warningChild.NPC.ai[3]==-45,"client cannot age life or warning");warningChild.NPC.ai[3]=0;}
 Check(warningChild.PreAI()&&Hit(warningChild),"furnace shard activates only after complete warning");
}
foreach(int staleMode in new[]{0,1,2}) {
 Reset();var staleBoss=Parent();var staleChild=Child(staleBoss,false);var birthPacket=Save(staleChild);
 staleChild.NPC.ai[3]=-20;staleChild.PreAI();staleChild.NPC.ai[3]=-45;Main.netMode=staleMode;staleChild.PreAI();Check(staleChild.NPC.ai[3]>=-20,"stale warning cannot roll back observed progress");
 staleChild.NPC.ai[3]=0;staleChild.PreAI();staleChild.NPC.ai[3]=-45;Check(Hit(staleChild),"stale warning cannot refreeze activated shard before AI");staleChild.PreAI();Check(staleChild.NPC.ai[3]==0&&Hit(staleChild),"active shard restores observed warning completion");
 var agedPacket=Save(staleChild);Read(staleChild,birthPacket);Check(Save(staleChild).SequenceEqual(agedPacket),"old same-instance source packet cannot extend remaining lifetime");
}
foreach(int bindMode in new[]{0,1,2})foreach(int mutation in new[]{0,1,2}) {
 Reset();var boundBoss=Parent();var boundChild=Child(boundBoss);var originalBinding=Save(boundChild);var replacedBinding=(byte[])originalBinding.Clone();
 if(mutation==0)replacedBinding[0]=0;else if(mutation==1)BitConverter.GetBytes((short)2).CopyTo(replacedBinding,1);else BitConverter.GetBytes(boundBoss.SummonSession+1).CopyTo(replacedBinding,3);
 Main.netMode=bindMode;Read(boundChild,replacedBinding);Check(!Hit(boundChild)&&Save(boundChild)[0]==1&&BitConverter.ToInt16(Save(boundChild),11)==0,"bound shard rejects declassification/parent replacement and retains bound identity");
 Read(boundChild,originalBinding);Check(!Hit(boundChild)&&!boundChild.PreAI()&&boundChild.NPC.active==(bindMode==1),"rejected source cannot reactivate with later valid packet; only authority removes");
}
Reset();var pendingBoss=Parent();var pendingChild=Child(pendingBoss);var pendingWire=Save(pendingChild);var emptySession=(byte[])pendingWire.Clone();BitConverter.GetBytes(0L).CopyTo(emptySession,3);Main.netMode=1;var pendingRemote=new IronShardSpirit{NPC=new(){active=true,life=70}};Read(pendingRemote,emptySession);Read(pendingRemote,pendingWire);Check(Hit(pendingRemote),"unknown initial client parent session accepts first positive encounter identity");
Terraria.ModLoader.ModNPC OtherBoundChild(int kind){Terraria.ModLoader.ModNPC parent=kind switch{0=>new MoonboneImmortal(),1=>new TribulationCloudAvatar(),2=>new FormlessSwordSoul(),3=>new GreenwoodMedicineKingEcho(),_=>new BrokenHeavenInspector()};parent.NPC=new(){active=true,life=100,whoAmI=3,target=0,ModNPC=parent};Main.npc[3]=parent.NPC;Terraria.ModLoader.ModNPC companion=kind switch{0=>new ArchivedImmortalSoul(),1=>new TribulationCloudling(),2=>new ObsessedSwordCultivator(),3=>new HerbGardenVineSpirit(),_=>new CelestialPuppet()};companion.NPC=new(){active=true,life=70,whoAmI=4,ModNPC=companion};companion.OnSpawn(new EntitySource_Parent(parent.NPC));return companion;}

foreach(int kind in Enumerable.Range(0,5))foreach(int mode in new[]{0,1,2})foreach(int mutation in new[]{0,1,2}){
 Reset();var companion=OtherBoundChild(kind);var originalPacket=Save(companion);var forged=(byte[])originalPacket.Clone();if(mutation==0)forged[0]=0;else if(mutation==1)BitConverter.GetBytes((short)2).CopyTo(forged,1);else BitConverter.GetBytes(BitConverter.ToInt64(forged,3)+1).CopyTo(forged,3);Main.netMode=mode;
 Read(companion,forged);int companionSlot=0;Check(!companion.CanHitPlayer(Main.player[0],ref companionSlot)&&!companion.CanHitNPC(new()),"all five summons reject identity switch before AI");Read(companion,originalPacket);Check(Save(companion)[0]==1&&BitConverter.ToInt16(Save(companion),11)==0,"all five summons retain original identity and cancellation");Check(!companion.PreAI()&&companion.NPC.active==(mode==1),"all five summons clean rejected identity only on authority");
}
foreach(int kind in Enumerable.Range(0,5)){
 Reset();var companion=OtherBoundChild(kind);var originalPacket=Save(companion);var aged=(byte[])originalPacket.Clone();BitConverter.GetBytes((short)200).CopyTo(aged,11);Read(companion,aged);Read(companion,originalPacket);Check(BitConverter.ToInt16(Save(companion),11)==200,"all five summons reject old lifetime extension");BitConverter.GetBytes((short)0).CopyTo(aged,11);Read(companion,aged);Read(companion,originalPacket);Check(BitConverter.ToInt16(Save(companion),11)==0,"all five summons cannot revive expired lifetime");
}
foreach(int kind in Enumerable.Range(0,6))foreach(int mode in new[]{0,1,2}){
 Reset();Terraria.ModLoader.ModNPC dyingCompanion=kind==5?Child(Parent()):OtherBoundChild(kind);Main.netMode=mode;Check(dyingCompanion.CanBeHitByItem(Main.player[0],new Item())==null&&dyingCompanion.CanBeHitByProjectile(new Projectile())==null,"valid source preserves ordinary incoming hit behavior");Main.npc[3].active=false;
 Check(dyingCompanion.CanBeHitByItem(Main.player[0],new Item())==false&&dyingCompanion.CanBeHitByProjectile(new Projectile())==false,"invalid source blocks player damage before AI cleanup");dyingCompanion.NPC.life=0;
 Check(!dyingCompanion.CheckDead()&&dyingCompanion.NPC.active==(mode==1),"invalid source fatal hit bypasses normal reward death path");int deathSync=NetMessage.Calls;dyingCompanion.CheckDead();Check(NetMessage.Calls==deathSync,"invalid-source death cleanup sync idempotent");
}
foreach(int kind in Enumerable.Range(0,6)){
 Reset();Terraria.ModLoader.ModNPC liveDeath=kind==5?Child(Parent()):OtherBoundChild(kind);liveDeath.NPC.life=0;Check(liveDeath.CheckDead(),"valid encounter death still permits normal rewards");
}
Reset();Check(new IronShardSpirit().CheckDead()&&new ArchivedImmortalSoul().CheckDead()&&new TribulationCloudling().CheckDead()&&new ObsessedSwordCultivator().CheckDead()&&new HerbGardenVineSpirit().CheckDead()&&new CelestialPuppet().CheckDead(),"natural companion deaths remain ordinary");
foreach(int rewardMode in new[]{0,1,2}){Reset();var rewardBoss=Parent();var summonedReward=Child(rewardBoss);Main.netMode=rewardMode;Check(!summonedReward.PreKill(),"replenished furnace summons never run ordinary loot/death event path");Check(new IronShardSpirit().PreKill(),"natural furnace shards retain normal rewards");}
Terraria.ModLoader.ModNPC[] naturalForms = [new IronShardSpirit(), new ArchivedImmortalSoul(),
    new TribulationCloudling(), new ObsessedSwordCultivator(), new HerbGardenVineSpirit(), new CelestialPuppet()];
int contactSlot = -1;
foreach (var enemy in naturalForms)
{
    Collision.Blocked = true;
    Check(!enemy.CanHitPlayer(Main.player[0], ref contactSlot), "Natural enemy contact is blocked by solid terrain.");
    Collision.Blocked = false;
    Check(enemy.CanHitPlayer(Main.player[0], ref contactSlot) && contactSlot == -1,
        "Natural enemy contact resumes without changing the cooldown slot.");
}
Collision.Blocked = true;
var trialCloud = new TribulationCloudling();
trialCloud.NPC.GetGlobalNPC<global::XianXia.Common.Systems.HeartDemonStats>().IsHeartDemon = true;
Check(trialCloud.CanHitPlayer(Main.player[0], ref contactSlot), "Heart Demon cloud retains its trial-specific contact rules.");
Collision.Blocked = false;
Console.WriteLine($"Furnace summon lifecycle: {checks} checks passed (mock engine boundary).");
