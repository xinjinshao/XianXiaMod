using Terraria;using Terraria.ID;using XianXia.Content.NPCs.Bosses;
int assertions=0;void Check(bool ok,string msg){assertions++;if(!ok)throw new Exception(msg);}NPC Setup(){Main.player=[new Player(),new Player()];Main.npc=Enumerable.Range(0,Main.maxNPCs).Select(i=>new NPC{whoAmI=i}).ToArray();Main.netMode=NetmodeID.Server;Main.dedServ=true;NPC.Calls=0;NPC.FailAt=0;NetMessage.Calls=0;Lighting.Calls=0;var h=Main.npc[0];h.ModNPC=new TestHead();h.ModNPC.NPC=h;h.active=true;h.type=10;h.life=60;h.lifeMax=100;h.damage=20;h.defense=8;return h;}
var head=Setup();Check(SegmentedWormAI.TrySpawnChain(head,11,12,3),"Complete chain spawns");Check(Main.npc.Count(n=>n.active)==5&&Main.npc[4].type==12,"Body count and tail");var body=Main.npc[2];SegmentedWormAI.FollowPreviousSegment(body,16,.1f,.1f,.1f,10);Check(body.life==60&&body.lifeMax==100&&body.damage==20&&body.defense==8&&body.realLife==0,"Segments inherit actual head state");Check(Lighting.Calls==0,"No dedicated lighting");head.active=false;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(!body.active&&NetMessage.Calls==1,"Server cleans missing head and synchronizes");
head=Setup();NPC.FailAt=3;Check(!SegmentedWormAI.TrySpawnChain(head,11,12,3),"Mid-chain failure returns false");Check(Main.npc.Count(n=>n.active)==1&&head.active&&NetMessage.Calls==2,"Rollback only created segments");
head=Setup();foreach(var n in Main.npc.Skip(1))n.active=true;Check(!SegmentedWormAI.TrySpawnChain(head,11,12,3)&&NPC.Calls==0,"Capacity preflight avoids partial chains");Check(SegmentedWormAI.SpawnSegment(head,0,11,1)==-1,"Sentinel does not index array");
head=Setup();Main.netMode=NetmodeID.MultiplayerClient;Check(!SegmentedWormAI.TrySpawnChain(head,11,12,3)&&NPC.Calls==0,"Client cannot generate segments");body=Main.npc[1];body.active=true;body.ai[0]=0;body.ai[1]=0;body.damage=20;head.active=false;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(body.active&&body.damage==0&&NetMessage.Calls==0,"Out-of-order client data waits without damage or authoritative deletion");
head=Setup();Check(SegmentedWormAI.TrySpawnChain(head,11,12,1),"Small chain");head.type=99;body=Main.npc[1];SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(!body.active,"Reused head slot cannot attach to unrelated NPC");
head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);Main.npc[1].realLife=7;body=Main.npc[2];SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(!body.active,"Previous segment must belong to same head");

foreach(Action<NPC> invalidate in new Action<NPC>[] {n=>n.target=-1,n=>n.target=255,n=>n.life=0,n=>Main.player[0].dead=true,n=>Main.player[0].active=false,n=>Main.player[0].Center=new(5000,0),n=>Main.player[0].Center=new(float.NaN,0)}) {
 head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,1);body=Main.npc[1];invalidate(head);
 SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(body.damage==0,"Live head with invalid target cannot lend contact damage to body");
}
head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,1);body=Main.npc[1];Main.player[0].dead=true;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Main.player[0].dead=false;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(body.damage==head.damage,"Valid returning head restores its current contact damage");

byte[] Save(Terraria.ModLoader.ModNPC mod){using var stream=new System.IO.MemoryStream();using var writer=new System.IO.BinaryWriter(stream);mod.SendExtraAI(writer);return stream.ToArray();}
void Read(Terraria.ModLoader.ModNPC mod,byte[] bytes){using var stream=new System.IO.MemoryStream(bytes);using var reader=new System.IO.BinaryReader(stream);mod.ReceiveExtraAI(reader);}
foreach(int mode in new[]{0,1,2})foreach(bool replaceHead in new[]{false,true}){
 head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];int cooldown=0;
 Check(body.ModNPC.CanHitPlayer(Main.player[0],ref cooldown),"valid generation contact");
 int slot=replaceHead?0:1;var old=Main.npc[slot];var replacement=new NPC{active=true,whoAmI=slot,type=old.type,life=old.life,lifeMax=old.lifeMax,damage=20,realLife=old.realLife,ai=(float[])old.ai.Clone()};Main.npc[slot]=replacement;
 replacement.ModNPC=replaceHead?new TestHead():new TestSegment();replacement.ModNPC.NPC=replacement;
 if(!replaceHead)((XianXia.Common.NPCs.LinkedWormNPC)replacement.ModNPC).Bind((XianXia.Common.NPCs.LinkedWormNPC)head.ModNPC,(XianXia.Common.NPCs.LinkedWormNPC)head.ModNPC);
 Save(replacement.ModNPC);Main.netMode=mode;
 Check(!body.ModNPC.CanHitPlayer(Main.player[0],ref cooldown)&&!body.ModNPC.CanHitNPC(new()),"same-type same-slot replacement denies contact before AI");
 SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(body.damage==0&&body.active==(mode==1),"old generation cleanup or harmless client wait");
 int synced=NetMessage.Calls;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(NetMessage.Calls==synced,"cleanup sync idempotent");
}
foreach(float bad in new[]{-1f,0.5f,float.NaN,float.PositiveInfinity,float.MaxValue,Main.maxNPCs})foreach(int aiSlot in new[]{0,1}){
 head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];body.ai[aiSlot]=bad;SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(!body.active&&body.damage==0,"invalid/fractional link indices reject before array read");
}
head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];var packet=Save(body.ModNPC);Check(packet.Length==24,"fixed twenty-four byte link state");
for(int length=0;length<24;length++){var before=Save(body.ModNPC);try{Read(body.ModNPC,packet[..length]);throw new Exception("accepted truncated link state");}catch(System.IO.EndOfStreamException){}Check(Save(body.ModNPC).SequenceEqual(before),"truncated linkage packet atomic");}
Main.netMode=1;var parentPacket=Save(head.ModNPC);var originalParent=head.ModNPC;head.ModNPC=new TestHead{NPC=head};Check(!SegmentedWormAI.HasValidLinks(body,out _),"missing client head identity waits");Read(head.ModNPC,parentPacket);Check(SegmentedWormAI.HasValidLinks(body,out _),"received parent identity restores existing client link");
foreach(long invalid in new[]{-1L,0L,long.MinValue})foreach(int field in new[]{0,1,2}){var malformed=(byte[])packet.Clone();BitConverter.GetBytes(invalid).CopyTo(malformed,field*8);Read(body.ModNPC,malformed);Check(!SegmentedWormAI.HasValidLinks(body,out _),"invalid identity cannot fall back to slot");}Read(body.ModNPC,packet);
head=Setup();Check(!SegmentedWormAI.TrySpawnChain(head,11,12,int.MaxValue)&&NPC.Calls==0,"oversized count cannot overflow preflight");
foreach(Action<NPC,NPC> invalidate in new Action<NPC,NPC>[] {(h,b)=>Main.npc[1].Center=new(float.NaN,0),(h,b)=>b.Center=new(float.PositiveInfinity,0),(h,b)=>{Main.npc[1].Center=new(float.MaxValue,0);b.Center=new(-float.MaxValue,0);},(h,b)=>Main.npc[1].life=0}){head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];invalidate(head,body);SegmentedWormAI.FollowPreviousSegment(body,16,0,0,0,10);Check(!body.active,"invalid or overflowing geometry/dead previous clears safely");}
head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];int safeSlot=0;((TestHead)head.ModNPC).ContactAllowed=false;
Check(!body.ModNPC.CanHitPlayer(Main.player[0],ref safeSlot)&&!body.ModNPC.CanHitNPC(new()),"all linked segments obey head contact safety before AI");
((TestHead)head.ModNPC).ContactAllowed=true;Check(body.ModNPC.CanHitPlayer(Main.player[0],ref safeSlot),"segments regain contact on enabled head");
foreach(int mode in new[]{0,1,2}){
 head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);Main.netMode=mode;body=Main.npc[2];int contactSlot=0;Collision.Blocked=true;Check(!body.ModNPC.CanHitPlayer(Main.player[0],ref contactSlot)&&!head.ModNPC.CanHitPlayer(Main.player[0],ref contactSlot),"whole worm contact blocked by wall");Collision.Blocked=false;
 foreach(var invalidPlayer in new Player[]{null,new(){Center=new(float.NaN,0)},new(){velocity=new(float.PositiveInfinity,0)},new(){Center=new(4001,0)},new(){dead=true},new(){active=false}})Check(!body.ModNPC.CanHitPlayer(invalidPlayer,ref contactSlot),"worm rejects malformed or nonparticipating contact player");
 var contactNpc=new NPC{active=true,life=100};Check(body.ModNPC.CanHitNPC(contactNpc),"worm preserves valid NPC contact");Collision.Blocked=true;Check(!body.ModNPC.CanHitNPC(contactNpc),"worm NPC contact blocked by wall");Collision.Blocked=false;contactNpc.velocity=new(float.NaN,0);Check(!body.ModNPC.CanHitNPC(contactNpc),"worm NPC contact rejects bad velocity");
 Main.player[1].Center=new(4000,0);Check(body.ModNPC.CanHitPlayer(Main.player[1],ref contactSlot),"worm includes exact head participation radius");
}
foreach(int mode in new[]{0,1,2})foreach(bool replaceSource in new[]{false,true}) {
 head=Setup();SegmentedWormAI.TrySpawnChain(head,11,12,2);body=Main.npc[2];Main.netMode=mode;Check(body.ModNPC.CanBeHitByItem(Main.player[0],new Item())==null&&body.ModNPC.CanBeHitByProjectile(new Projectile())==null,"valid segment retains native shared-health hit behavior");Check(!body.ModNPC.PreKill()&&head.ModNPC.PreKill(),"only worm head owns normal death reward path");((TestHead)head.ModNPC).ContactAllowed=false;Check(body.ModNPC.CanBeHitByItem(Main.player[0],new Item())==null,"harmless warning does not block counterattacks on valid segment");
 if(replaceSource){var reusedHead=new NPC{active=true,life=100,whoAmI=0,type=head.type};reusedHead.ModNPC=new TestHead{NPC=reusedHead};Main.npc[0]=reusedHead;}else head.active=false;
 Check(body.ModNPC.CanBeHitByItem(Main.player[0],new Item())==false&&body.ModNPC.CanBeHitByProjectile(new Projectile())==false,"invalid/reused parent segment rejects incoming hits before AI");
}
foreach (int mode in new[] { 0, NetmodeID.MultiplayerClient, NetmodeID.Server })
{
    head = Setup();
    Check(SegmentedWormAI.TrySpawnChain(head, 11, 12, 3), "Four-segment chain is available for ancestor loss");
    NPC tail = Main.npc[4];
    byte[] tailIdentity = Save(tail.ModNPC);
    Main.netMode = mode;
    Read(tail.ModNPC, tailIdentity);
    int cooldown = 0;
    Check(tail.ModNPC.CanHitPlayer(Main.player[0], ref cooldown), "Complete chain allows tail contact");
    Main.npc[1].active = false;
    Check(!tail.ModNPC.CanHitPlayer(Main.player[0], ref cooldown)
        && tail.ModNPC.CanBeHitByProjectile(new Projectile()) == false,
        "Tail loses contact and shared-health hit eligibility before its immediate parent updates");
    SegmentedWormAI.FollowPreviousSegment(tail, 16, 0, 0, 0, 10);
    Check(tail.active == (mode == NetmodeID.MultiplayerClient) && tail.damage == 0
        && NetMessage.Calls == (mode == NetmodeID.Server ? 1 : 0),
        "Detached tail is harmless on clients and removed immediately by authority");
}
head = Setup();
Check(SegmentedWormAI.TrySpawnChain(head, 11, 12, 3), "Client packet-order chain created");
NPC delayedAncestor = Main.npc[1];
NPC delayedTail = Main.npc[4];
byte[] ancestorIdentity = Save(delayedAncestor.ModNPC);
Save(delayedTail.ModNPC);
Main.netMode = NetmodeID.MultiplayerClient;
Read(delayedAncestor.ModNPC, new byte[24]);
int delayedCooldown = 0;
Check(!delayedTail.ModNPC.CanHitPlayer(Main.player[0], ref delayedCooldown)
    && delayedTail.ModNPC.CanBeHitByItem(Main.player[0], new Item()) == false,
    "Active but unidentified upstream segment blocks both tail contact and shared-health hits");
SegmentedWormAI.FollowPreviousSegment(delayedTail, 16, 0, 0, 0, 10);
Check(delayedTail.active && delayedTail.damage == 0 && NetMessage.Calls == 0,
    "The client keeps an out-of-order tail harmless without requesting deletion");
var wrongAncestorIdentity = (byte[])ancestorIdentity.Clone();
BitConverter.GetBytes(BitConverter.ToInt64(ancestorIdentity) + 1).CopyTo(wrongAncestorIdentity, 0);
Read(delayedAncestor.ModNPC, wrongAncestorIdentity);
Check(!SegmentedWormAI.HasValidLinks(delayedTail, out _), "An upstream packet for a different instance cannot complete the chain");
Read(delayedAncestor.ModNPC, ancestorIdentity);
Check(delayedTail.ModNPC.CanHitPlayer(Main.player[0], ref delayedCooldown)
    && delayedTail.ModNPC.CanBeHitByItem(Main.player[0], new Item()) == null,
    "The original upstream identity restores contact and shared-health eligibility on the same tail");
foreach (int mode in new[] { 0, 1, 2 })
{
    head = Setup();
    SegmentedWormAI.TrySpawnChain(head, 11, 12, 2);
    byte[] syncedTail = Save(Main.npc[3].ModNPC);
    Main.netMode = mode;
    Read(Main.npc[3].ModNPC, syncedTail);
    Main.GameUpdateCount = 0;
    var shot = new Projectile { owner = 0, identity = 71 };
    var middle = Main.npc[2].ModNPC;
    var end = Main.npc[3].ModNPC;
    Check(middle.CanBeHitByProjectile(shot) == null && end.CanBeHitByProjectile(shot) == null, "queries do not reserve a hit");
    middle.OnHitByProjectile(shot, default, 0);
    Check(end.CanBeHitByProjectile(shot) == null, "no damage does not block the next segment");
    middle.OnHitByProjectile(shot, default, 9);
    Check(head.ModNPC.CanBeHitByProjectile(shot) == false && end.CanBeHitByProjectile(shot) == false, "body hit protects entire shared health pool");
    Check(end.CanBeHitByProjectile(new Projectile { identity = 71 }) == null, "distinct projectile instance can hit");
    shot.owner++;
    Check(end.CanBeHitByProjectile(shot) == null, "different owner reusing a projectile slot can hit");
    shot.owner--;
    shot.identity++;
    Check(end.CanBeHitByProjectile(shot) == null, "new identity in same slot can hit");
    shot.identity--;
    Main.GameUpdateCount++;
    Check(end.CanBeHitByProjectile(shot) == null, "next tick can hit again");
    head.ModNPC.OnHitByProjectile(shot, default, 8);
    Check(middle.CanBeHitByProjectile(shot) == false, "head hit protects body");
    Check(new TestHead().CanBeHitByProjectile(shot) == null, "different worm remains eligible");
}
foreach (int mode in new[] { 0, 1, 2 })
{
    head = Setup();
    head.target = 1;
    Check(SegmentedWormAI.TrySpawnChain(head, 11, 12, 2), "spawn with nonzero player slot");
    var chain = Main.npc.Skip(1).Take(3).ToArray();
    foreach (var segment in chain)
    {
        Save(segment.ModNPC);
        segment.netUpdate = false;
        Check(segment.target == 1, "spawn follows head instead of slot zero");
    }
    Main.netMode = mode;
    Main.player[1].dead = true;
    head.target = 0;
    int cooldown = 0;
    foreach (var segment in chain)
    {
        Check(!segment.ModNPC.CanHitPlayer(Main.player[0], ref cooldown)
            && !segment.ModNPC.CanHitNPC(new NPC { active = true, life = 100 }), "stale target blocks contact before AI");
        SegmentedWormAI.FollowPreviousSegment(segment, 16, 0, 0, 0, 10);
        if (mode == NetmodeID.MultiplayerClient)
        {
            Check(segment.target == 1 && !segment.netUpdate && segment.damage == 0, "client waits for segment target");
            segment.target = 0;
        }
        else Check(segment.target == 0 && segment.netUpdate, "authority propagates replacement target");
        segment.netUpdate = false;
        SegmentedWormAI.FollowPreviousSegment(segment, 16, 0, 0, 0, 10);
        Check(segment.damage == head.damage && !segment.netUpdate
            && segment.ModNPC.CanHitPlayer(Main.player[0], ref cooldown), "matching target restores damage without repeat broadcast");
    }
    Main.player[0].dead = true;
    foreach (var segment in chain)
    {
        SegmentedWormAI.FollowPreviousSegment(segment, 16, 0, 0, 0, 10);
        Check(segment.active && segment.damage == 0 && segment.target == (mode == 1 ? 0 : Main.maxPlayers)
            && segment.netUpdate == (mode != 1), "all players dead clears authority target and contact");
        segment.netUpdate = false;
        SegmentedWormAI.FollowPreviousSegment(segment, 16, 0, 0, 0, 10);
        Check(!segment.netUpdate, "withdrawal does not spam updates");
    }
}
head = Setup();
SegmentedWormAI.TrySpawnChain(head, 11, 12, 2);
var remoteChain = Main.npc.Skip(1).Take(3).ToArray();
foreach (var segment in remoteChain) { Save(segment.ModNPC); segment.realLife = -1; }
Check(!SegmentedWormAI.ResolveLinks(remoteChain[0], out _), "authority cannot reconstruct missing shared health");
Main.netMode = NetmodeID.MultiplayerClient;
Check(!SegmentedWormAI.ResolveLinks(remoteChain[2], out _) && remoteChain[2].realLife == -1, "tail waits for ancestor links");
var wrong = Save(remoteChain[0].ModNPC);
var validWire = (byte[])wrong.Clone();
BitConverter.GetBytes(long.MaxValue).CopyTo(wrong, 8);
Read(remoteChain[0].ModNPC, wrong);
Check(!SegmentedWormAI.ResolveLinks(remoteChain[0], out _) && remoteChain[0].realLife == -1, "wrong head instance cannot restore link");
Read(remoteChain[0].ModNPC, validWire);
foreach (var segment in remoteChain)
{
    SegmentedWormAI.FollowPreviousSegment(segment, 16, 0, 0, 0, 10);
    Check(segment.realLife == head.whoAmI && segment.damage == head.damage, "client restores verified segment from native missing value");
}
remoteChain[2].realLife = 7;
Check(!SegmentedWormAI.ResolveLinks(remoteChain[2], out _) && remoteChain[2].realLife == 7, "conflicting client link stays rejected");
foreach (int mode in new[] { 0, 1, 2 })
{
    head = Setup();
    SegmentedWormAI.TrySpawnChain(head, 11, 12, 1);
    Main.netMode = mode;
    var retiring = (TestHead)head.ModNPC;
    for (int tick = 1; tick < 30; tick++)
        Check(!retiring.RetireIfUntargeted(false) && head.active, "short target loss preserves head");
    Check(!retiring.RetireIfUntargeted(true) && head.active, "reacquisition cancels retirement");
    for (int tick = 1; tick < 30; tick++)
    {
        head.timeLeft = 750;
        Check(!retiring.RetireIfUntargeted(false) && head.active, "fresh grace period after return");
    }
    Check(retiring.RetireIfUntargeted(false) == (mode != 1) && head.active == (mode == 1),
        "only authority removes head at thirty consecutive lost ticks");
    Check(NetMessage.Calls == (mode == 2 ? 1 : 0), "server broadcasts one removal");
    if (mode != 1)
    {
        SegmentedWormAI.FollowPreviousSegment(Main.npc[1], 16, 0, 0, 0, 10);
        SegmentedWormAI.FollowPreviousSegment(Main.npc[2], 16, 0, 0, 0, 10);
        Check(!Main.npc[1].active && !Main.npc[2].active, "retirement clears body and tail");
    }
}
Console.WriteLine($"Actual segmented-worm source regression passed: {assertions} assertions; mocked spawn/network boundary.");
