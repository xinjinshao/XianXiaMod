using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using XianXia.Content.Projectiles;
using XianXia.Content.Buffs;
using XianXia.Content.Items.HandGenerated;
using Game=Terraria.Main;
int assertions=0;
void Check(bool condition,string message){assertions++;if(!condition)throw new Exception(message);}
SmallArtifactSpirit Setup(){
 Game.myPlayer=0;Game.netMode=0;Game.dedServ=false;Game.player[0]=new Player {Buff=true};Game.player[1]=new Player {whoAmI=1,Buff=true};
 foreach(var npc in Game.npc)npc.active=false;foreach(var p in Game.projectile)p.active=false;
 Collision.Visible=true;Projectile.AllowSpawn=true;Projectile.SpawnBudget=-1;Projectile.SpawnCalls=0;var spirit=new SmallArtifactSpirit();spirit.SetDefaults();spirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());return spirit;
}
var spirit=Setup();spirit.SetStaticDefaults();
Check(spirit.Projectile.minionSlots==1&&ReferenceEquals(spirit.Projectile.DamageType,DamageClass.Summon)&&Game.projPet[1],"A real minion occupies one slot and uses summon damage.");
Check(spirit.MinionContactDamage()&&spirit.CanCutTiles()==false&&!spirit.Projectile.tileCollide,"Contact damage is enabled without cutting or collision trapping.");
spirit.AI();Check(!spirit.Projectile.friendly&&spirit.Projectile.velocity.X<0&&spirit.Projectile.velocity.Y<0,"Idle spirits return behind the owner without damaging.");
spirit=Setup();Game.npc[0].active=true;Game.npc[0].Center=new(100,0);spirit.AI();Check(spirit.Projectile.friendly&&spirit.Projectile.velocity.X>0,"A visible valid enemy is chased.");
spirit=Setup();Game.npc[0].active=true;Game.npc[0].Center=new(100,0);Collision.Visible=false;spirit.AI();Check(!spirit.Projectile.friendly,"Blocked targets do not cause attacks through walls.");
spirit=Setup();Game.npc[0].active=true;Game.npc[0].Center=new(701,0);spirit.AI();Check(!spirit.Projectile.friendly,"Enemies outside the owner's target range are ignored.");
spirit = Setup();
Game.npc[0].active = Game.npc[1].active = true;
Game.npc[0].Center = new Vector2(700, 0);
Game.npc[1].Center = new Vector2(-700, 0);
spirit.AI();
Check(spirit.Projectile.friendly && spirit.Projectile.velocity.X > 0,
    "Automatic targeting includes the range boundary and keeps the first equally distant target.");
Game.npc[1].active = false;
spirit.Projectile.Center = new Vector2(-1, 0);
spirit.AI();
Check(!spirit.Projectile.friendly, "The automatic search still rejects targets beyond the projectile's range.");
Game.player[0].HasMinionAttackTargetNPC = true;
Game.player[0].MinionAttackTargetNPC = 0;
spirit.AI();
Check(spirit.Projectile.friendly, "A designated target at the owner's range boundary still takes priority.");
spirit=Setup();Game.npc[0].active=true;Game.npc[0].chaseable=false;Game.npc[0].Center=new(50,0);spirit.AI();Check(!spirit.Projectile.friendly,"Friendly and unchaseable NPCs are ignored.");Game.npc[0].chaseable=true;
spirit=Setup();Game.npc[0].active=Game.npc[1].active=true;Game.npc[0].Center=new(50,0);Game.npc[1].Center=new(-100,0);
Game.player[0].HasMinionAttackTargetNPC=true;Game.player[0].MinionAttackTargetNPC=1;spirit.AI();Check(spirit.Projectile.velocity.X<0,"A valid selected target takes priority over nearer enemies.");
spirit=Setup();spirit.Projectile.Center=new(1700,0);spirit.AI();Check(spirit.Projectile.Center==new Vector2(-40,-48)&&spirit.Projectile.netUpdate,"The owner teleports a distant spirit back and requests synchronization.");
spirit=Setup();Game.myPlayer=1;spirit.Projectile.Center=new(1700,0);spirit.AI();Check(spirit.Projectile.Center==new Vector2(1700,0)&&!spirit.Projectile.netUpdate,"Other clients do not issue competing teleports.");
spirit=Setup();Game.player[0].Buff=false;spirit.AI();Check(!spirit.Projectile.active,"Canceling the owner's buff ends the minion.");
spirit=Setup();Game.myPlayer=1;Game.player[0].Buff=false;spirit.AI();Check(spirit.Projectile.active&&!spirit.Projectile.friendly&&spirit.Projectile.timeLeft==180,"First-time observers wait for buff synchronization without attacking.");
spirit=Setup();Game.player[0].dead=true;spirit.AI();Check(!spirit.Projectile.active,"Death ends the minion.");
spirit=Setup();Game.player[0].active=false;spirit.AI();Check(!spirit.Projectile.active,"Disconnecting ends the minion.");
spirit=Setup();Game.dedServ=true;int lights=Lighting.Calls;spirit.AI();Check(Lighting.Calls==lights,"Dedicated servers do not execute the visual lighting effect.");
var buff=new SmallArtifactSpiritBuff();buff.SetStaticDefaults();Check(Game.buffNoSave[2]&&Game.buffNoTimeDisplay[2],"The minion buff is not persisted or timed visually.");
Setup();int slot=0;Game.player[0].ownedProjectileCounts[1]=1;buff.Update(Game.player[0],ref slot);Check(Game.player[0].buffTime[0]==18000,"Owned minions maintain the buff.");
Game.player[0].ownedProjectileCounts[1]=0;buff.Update(Game.player[0],ref slot);Check(!Game.player[0].Buff&&slot==-1,"Missing minions clear their buff correctly.");

foreach (var entry in new (ModBuff Buff, int Type)[] {
    (buff, ModContent.ProjectileType<SmallArtifactSpirit>()),
    (new FurnaceAshSpiritBuff(), ModContent.ProjectileType<FurnaceAshSpirit>()),
    (new ArchivedSoulSpiritBuff(), ModContent.ProjectileType<ArchivedSoulSpirit>()) })
{
    Setup();
    var actor = Game.player[0];
    Game.projectile[0] = new Projectile { active = true, owner = 0, type = entry.Type };
    int index = 0;
    entry.Buff.Update(actor, ref index);
    Check(index == 0 && actor.buffTime[0] == 18000, "A newly registered spirit maintains its buff before the cached projectile count updates.");
    Game.projectile[0].owner = 1;
    entry.Buff.Update(actor, ref index);
    Check(index == -1 && !actor.Buff, "A different player's spirit cannot preserve a buff with no owned projectile.");
    actor.Buff = true;
    actor.ghost = true;
    Game.projectile[0].owner = 0;
    index = 0;
    entry.Buff.Update(actor, ref index);
    Check(index == -1 && !actor.Buff, "A newly registered spirit cannot maintain a ghost's buff.");
}
Setup();var pendant=new SmallArtifactPendant();pendant.SetDefaults();Check(pendant.CanUseItem(Game.player[0]),"A free slot allows summoning.");
Game.player[0].slotsMinions=1;Check(!pendant.CanUseItem(Game.player[0]),"Full minion capacity prevents summoning.");
Setup();Game.projectile[0]=new Projectile {active=true,owner=0,type=1};Check(!pendant.CanUseItem(Game.player[0]),"Existing owned spirits prevent duplicates.");
Game.projectile[0].owner=1;Check(pendant.CanUseItem(Game.player[0]),"Another player's spirit does not occupy the owner's type cap.");
foreach(var p in Game.projectile)p.active=true;Check(!pendant.CanUseItem(Game.player[0]),"A full projectile pool prevents summoning.");
Setup();pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);Check(Game.projectile[0].active&&Game.projectile[0].originalDamage==12&&Game.projectile[0].damage==18&&Game.player[0].Buff,"The owner's actual summon retains base and computed damage plus the buff.");
Setup();Game.player[0].Buff=false;Projectile.AllowSpawn=false;pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);Check(!Game.player[0].Buff&&!Game.ActiveProjectiles.Any(),"Spawn failure does not create a phantom buff.");
Setup();Game.myPlayer=1;pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);Check(!Game.ActiveProjectiles.Any(),"Observers and dedicated servers cannot duplicate the owner's summon.");
Setup();pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);
Check(Game.ActiveProjectiles.Count()==1,"Reentrant shoot calls cannot bypass the one-spirit cap.");
Setup();Check(pendant.CanUseItem(Game.player[0]),"Preflight initially succeeds.");Game.player[0].slotsMinions=1;pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);
Check(!Game.ActiveProjectiles.Any(),"A slot consumed after preflight blocks the final summon.");
Setup();Game.player[0].dead=true;pendant.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,1,18,0);
Check(!Game.ActiveProjectiles.Any(),"Death between preflight and shooting cannot create a minion.");
Setup();Game.player[0].Buff=false;spirit= new SmallArtifactSpirit();spirit.SetDefaults();spirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.myPlayer=255;Game.dedServ=true;spirit.AI();
Check(spirit.Projectile.active&&!spirit.Projectile.friendly&&spirit.Projectile.timeLeft==180,"The dedicated server waits for the initial owner buff sync without killing or attacking.");
foreach (var contact in new SmallArtifactSpirit[] { new SmallArtifactSpirit(), new XianXia.Content.Projectiles.FurnaceAshSpirit(), new XianXia.Content.Projectiles.CelestialPuppetSpirit() }) {
 Setup(); contact.SetDefaults();contact.OnSpawn(new Terraria.DataStructures.EntitySource_Misc()); contact.Projectile.owner=0; contact.Projectile.ai[1]=18;
 var victim=Game.npc[0]; victim.active=true; victim.Center=new(100,0);
 contact.AI(); Check(contact.CanHitNPC(victim) is null,"Valid maintained contact spirit retains native hit eligibility");
 Game.player[0].Buff=false; Check(contact.CanHitNPC(victim) is false,"Buff cancellation blocks contact before another AI update");
 Game.player[0].Buff=true; Game.player[0].dead=true; Check(contact.CanHitNPC(victim) is false,"Owner death blocks stale friendly contact immediately");
 Game.player[0].dead=false; Collision.Visible=false; Check(contact.CanHitNPC(victim) is false,"New wall obstruction blocks contact at hit time");
 Collision.Visible=true; victim.Center=new(1001,0); Check(contact.CanHitNPC(victim) is false,"Contact cannot exceed its owner's attack range");
 victim.Center=new(float.NaN,0); Check(contact.CanHitNPC(victim) is false,"Invalid target geometry cannot receive contact damage");
 Check(contact.CanHitNPC(null) is false,"Absent target is refused");
 Game.player[0]=null; Check(contact.CanHitNPC(victim) is false,"Absent owner is refused before AI");
 contact.AI(); Check(!contact.Projectile.active&&!contact.Projectile.friendly,"Absent owner ends the spirit without stale damage");
}
foreach(var bad in new[]{new Vector2(float.NaN,0),new Vector2(float.PositiveInfinity,0),new Vector2(float.MaxValue,0)}) {
 spirit=Setup(); Game.player[0].Center=bad; spirit.AI(); Check(!spirit.Projectile.active&&!spirit.Projectile.friendly,"Invalid or overflowing owner coordinates end the minion");
 spirit=Setup(); spirit.Projectile.velocity=bad; spirit.AI(); Check(!spirit.Projectile.active&&!spirit.Projectile.friendly,"Invalid velocity ends the minion without spreading bad coordinates");
}
spirit=Setup(); Game.npc[0]=null; Game.npc[1].active=true; Game.npc[1].Center=new(100,0); spirit.AI();
Check(spirit.Projectile.friendly,"A missing NPC slot does not hide another valid target");
Game.npc[0]=new NPC();
Console.WriteLine($"Companion lifecycle regression passed: {assertions} assertions against actual item/buff/projectile hooks; engine boundaries mocked.");

// Execute new contract item, minion and buff sources using independent type IDs.
foreach(var contract in new XianXia.Content.Items.HandGenerated.SpiritContractItem[]{new XianXia.Content.Items.HandGenerated.FurnaceAshSpiritContract(),new XianXia.Content.Items.HandGenerated.StarAbyssLarvaContract()}) {
 Setup();Game.hardMode=true;Game.player[0].Buff=false;contract.SetStaticDefaults();contract.SetDefaults();
 Check(contract.Item.accessory&&contract.Item.DamageType==Terraria.ModLoader.DamageClass.Summon&&contract.Item.noMelee,"Contract remains accessory and gains native summon weapon defaults");
 Check(contract.CanUseItem(Game.player[0]),"Contract accepts a free minion slot");
 contract.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,999,70,0);
 Check(Game.projectile[0].type==contract.Item.shoot&&Game.projectile[0].originalDamage==contract.Item.damage&&Game.player[0].Buff,"Contract uses canonical summon type, damage and buff");
 contract.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,999,70,0);
 Check(Game.ActiveProjectiles.Count()==1,"Each contract prevents duplicate same-type spirits");
 Setup();Game.myPlayer=255;Game.player[0].Buff=false;contract.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,contract.Item.shoot,70,0);
 Check(!Game.ActiveProjectiles.Any()&&!Game.player[0].Buff,"Dedicated server does not duplicate owner summon");
 Setup();Game.player[0].slotsMinions=1;Check(!contract.CanUseItem(Game.player[0]),"Contract respects exhausted minion slots");
 Setup();Game.player[0].Buff=false;Projectile.AllowSpawn=false;contract.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,contract.Item.shoot,70,0);
 Check(!Game.player[0].Buff&&!Game.ActiveProjectiles.Any(),"Failed contract spawning never grants phantom buff");
}
Setup();Game.hardMode=false;var starContract=new XianXia.Content.Items.HandGenerated.StarAbyssLarvaContract();starContract.SetDefaults();Check(!starContract.CanUseItem(Game.player[0]),"Star contract cannot summon in a pre-Hardmode world");
var furnace=new XianXia.Content.Projectiles.FurnaceAshSpirit();furnace.SetDefaults();furnace.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());var burnt=new NPC{active=true};furnace.OnHitNPC(burnt,default,28);Check(burnt.LastBuff==Terraria.ID.BuffID.OnFire3&&burnt.BuffDuration==120,"Furnace contact inflicts exactly two seconds of fire");
Setup();var larva=new XianXia.Content.Projectiles.StarAbyssSpirit();larva.SetDefaults();larva.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.npc[0].active=true;Game.npc[0].Center=new(300,0);
for(int i=0;i<59;i++)larva.AI();Check(!Game.ActiveProjectiles.Any()&&!larva.Projectile.friendly,"Star spirit waits one second and never deals contact damage");
larva.Projectile.damage=72;larva.AI();Check(Game.ActiveProjectiles.Count()==1&&Game.projectile[0].type==5&&Game.projectile[0].damage==72,"Star spirit fires one owner-authoritative summon bolt using scaled damage");
Check(larva.Projectile.velocity.X>0,"Ranged spirit approaches a position offset from its target");
foreach (var (verticalSpeed, expectedLead) in new[] { (1f, 300f / 9f), (20f, 48f), (float.NaN, 0f) })
{
    Setup();
    larva = new StarAbyssSpirit();
    larva.SetDefaults();
    larva.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());
    larva.Projectile.ai[0] = 59;
    Game.npc[0].active = true;
    Game.npc[0].Center = new(300, 0);
    Game.npc[0].velocity = new(0, verticalSpeed);
    larva.AI();
    var velocity = Game.ActiveProjectiles.Single().velocity;
    Check(MathF.Abs(velocity.Length() - 9f) < 0.001f
        && MathF.Abs(velocity.Y / velocity.X * 300f - expectedLead) < 0.001f,
        $"Star spirit keeps its bolt speed and applies the expected lead for target speed {verticalSpeed}");
}
Setup();Game.myPlayer=255;larva=new();larva.SetDefaults();larva.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.npc[0].active=true;Game.npc[0].Center=new(300,0);for(int i=0;i<120;i++)larva.AI();Check(!Game.ActiveProjectiles.Any(),"Server never repeats star spirit shots");
Setup();larva=new();larva.SetDefaults();larva.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.npc[0].active=true;Collision.Visible=false;for(int i=0;i<120;i++)larva.AI();Check(!Game.ActiveProjectiles.Any(),"Star spirit cannot fire through walls");
Setup();larva=new();larva.SetDefaults();larva.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.player[0].Buff=false;larva.AI();Check(!larva.Projectile.active,"Canceling star buff ends its minion");
Setup();spirit=Setup();spirit.Projectile.owner=999;spirit.AI();Check(!spirit.Projectile.active,"Invalid projectile owners cannot index player array");
var shot=new XianXia.Content.Projectiles.ContractSpiritBolt();shot.SetStaticDefaults();shot.SetDefaults();Check(shot.Projectile.DamageType==Terraria.ModLoader.DamageClass.Summon&&shot.Projectile.friendly&&shot.Projectile.tileCollide,"Contract bolt is a terrain-colliding native summon shot");
Console.WriteLine($"Companion regression including contracts: {assertions} assertions.");

foreach(var pair in new (XianXia.Content.Buffs.ContractSpiritBuff Buff,int Id)[]{(new XianXia.Content.Buffs.FurnaceAshSpiritBuff(),3),(new XianXia.Content.Buffs.StarAbyssSpiritBuff(),4)}){
 Setup();pair.Buff.Type=pair.Id;pair.Buff.SetStaticDefaults();
 Check(Game.buffNoSave[pair.Id]&&Game.buffNoTimeDisplay[pair.Id],"Contract buff is not saved or timed visually");
 Game.player[0].ownedProjectileCounts[pair.Id]=1;int index=0;pair.Buff.Update(Game.player[0],ref index);
 Check(Game.player[0].buffTime[0]==18000,"Contract buff recognizes its own spirit type");
 Game.player[0].ownedProjectileCounts[pair.Id]=0;Game.player[0].ownedProjectileCounts[1]=1;pair.Buff.Update(Game.player[0],ref index);
 Check(index==-1&&!Game.player[0].Buff,"Another minion type cannot maintain a canceled contract spirit buff");
}
Console.WriteLine($"Including separate contract buff lifecycles: {assertions} assertions.");

foreach(var contract in new XianXia.Content.Items.HandGenerated.SpiritContractItem[]{new XianXia.Content.Items.HandGenerated.NascentSoulCloneTalisman(),new XianXia.Content.Items.HandGenerated.CelestialPuppetToken(),new XianXia.Content.Items.HandGenerated.ArchivedImmortalSoulContract()}) {
 Setup();Game.hardMode=true;NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;Game.player[0].maxMinions=2;Game.player[0].Buff=false;
 contract.SetStaticDefaults();contract.SetDefaults();bool soul=contract is XianXia.Content.Items.HandGenerated.ArchivedImmortalSoulContract;
 Check(contract.Item.DamageType==Terraria.ModLoader.DamageClass.Summon&&contract.Item.accessory,"High contract keeps summon class and original accessory role");
 Check(contract.CanUseItem(Game.player[0]),"High contract can use adequate minion capacity");
 contract.Shoot(Game.player[0],null,Vector2.Zero,Vector2.Zero,999,200,0);
 Check(Game.projectile[0].type==contract.Item.shoot&&Game.projectile[0].originalDamage==contract.Item.damage,"High contract spawns canonical minion with original base damage");
 Check(!contract.CanUseItem(Game.player[0]),"High contract enforces one same-type minion");
 Setup();Game.player[0].slotsMinions=1;Game.player[0].maxMinions=1;Check(!contract.CanUseItem(Game.player[0]),"High contract cannot bypass occupied slots");
 Setup();Game.player[0].maxMinions=1;Check(contract.CanUseItem(Game.player[0])==!soul,"Archived soul requires two slots even with no existing minions");
 for(int flags=0;flags<16;flags++){
  Setup();Game.player[0].maxMinions=2;
  Game.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
  bool stage=contract is XianXia.Content.Items.HandGenerated.NascentSoulCloneTalisman?NPC.downedPlantBoss:contract is XianXia.Content.Items.HandGenerated.CelestialPuppetToken?NPC.downedGolemBoss:NPC.downedMoonlord;
  Check(contract.CanUseItem(Game.player[0])==(Game.hardMode&&stage),"High contract checks native world stage on use");
 }
}
foreach(var fan in new XianXia.Content.Projectiles.FanContractSpirit[]{new XianXia.Content.Projectiles.NascentSoulSpirit(),new XianXia.Content.Projectiles.ArchivedSoulSpirit()}){
 Setup();fan.SetDefaults();fan.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());fan.Projectile.damage=120;Game.npc[0].active=true;Game.npc[0].Center=new(300,0);
 bool soul=fan is XianXia.Content.Projectiles.ArchivedSoulSpirit;int period=soul?90:75;
 for(int i=0;i<period-1;i++)fan.AI();Check(!Game.ActiveProjectiles.Any(),"High spirit waits through windup before volley");
 fan.AI();Check(Game.ActiveProjectiles.Count()==(soul?3:2)&&Game.ActiveProjectiles.All(p=>p.damage==90&&p.type==5),"High spirit fires correct fan count and bounded per-bolt damage");
 Check(!fan.Projectile.friendly&&fan.Projectile.minionSlots==(soul?2:1),"Ranged high spirit has no contact damage and proper native slot cost");
 Check(Game.projectile[0].velocity.Y<0&&Game.ActiveProjectiles.Last().velocity.Y>0,"High spirit fan spreads to both sides of aim");
 Setup();Game.myPlayer=255;fan.Projectile.ai[0]=0;for(int i=0;i<period+1;i++)fan.AI();Check(!Game.ActiveProjectiles.Any(),"Server cannot repeat owner high-spirit volleys");
}
Setup();var puppet=new XianXia.Content.Projectiles.CelestialPuppetSpirit();puppet.SetDefaults();puppet.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.npc[0].active=true;Game.npc[0].Center=new(300,0);
for(int i=0;i<89;i++)puppet.AI();Check(!puppet.Projectile.friendly&&puppet.Projectile.ai[1]==0,"Puppet has no contact damage during windup");
puppet.AI();Check(puppet.Projectile.ai[1]==18&&puppet.Projectile.netUpdate&&puppet.Projectile.velocity.X>20
 &&puppet.Projectile.friendly&&puppet.CanHitNPC(Game.npc[0])==null,"Owner starts a synchronized dash with contact enabled on its first frame");
puppet.AI();Check(puppet.Projectile.friendly&&puppet.Projectile.ai[1]==17,"Puppet enables contact only during dash");
for(int i=0;i<17;i++)puppet.AI();Check(!puppet.Projectile.friendly&&puppet.Projectile.ai[1]==0
 &&puppet.CanHitNPC(Game.npc[0])==false,"Puppet restores harmless state at dash expiration");
puppet.Projectile.ai[1]=10;Game.npc[0].active=false;puppet.AI();Check(!puppet.Projectile.friendly&&puppet.Projectile.ai[1]==0,"Puppet abandons a dash when its target disappears");
Setup();Game.myPlayer=255;puppet=new();puppet.SetDefaults();puppet.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.npc[0].active=true;Game.npc[0].Center=new(300,0);for(int i=0;i<100;i++)puppet.AI();Check(puppet.Projectile.ai[1]==0,"Server never starts a competing puppet dash");
puppet.Projectile.ai[1]=1;puppet.AI();Check(puppet.Projectile.ai[1]==0&&!puppet.Projectile.friendly,"Remote prediction expires synchronized dash safely");

Setup();
puppet = new CelestialPuppetSpirit();
puppet.SetDefaults();
puppet.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());
Game.npc[0].active = true;
Game.npc[0].Center = new Vector2(800, 0);
puppet.Projectile.Center = new Vector2(1600, 0);
puppet.Projectile.ai[1] = 10;
puppet.AI();
Check(puppet.Projectile.Center.X == 1600 && puppet.Projectile.ai[1] == 9,
    "The recall boundary does not interrupt the puppet dash.");
Game.npc[0].Center = new Vector2(-40, -48);
puppet.Projectile.Center = new Vector2(1601, 0);
puppet.Projectile.ai[1] = 10;
puppet.AI();
Check(puppet.Projectile.Center == Game.npc[0].Center && puppet.Projectile.netUpdate
    && puppet.Projectile.ai[1] == 0 && !puppet.Projectile.friendly && puppet.CanHitNPC(Game.npc[0]) is false,
    "Recalling a dashing puppet synchronizes its position and prevents damage on arrival.");
puppet.Projectile.Center = new Vector2(1601, 0);
puppet.Projectile.ai[0] = 89;
puppet.AI();
Check(puppet.Projectile.ai[0] == 1 && puppet.Projectile.ai[1] == 0 && !puppet.Projectile.friendly,
    "A nearly charged dash restarts its windup after recall.");
Console.WriteLine($"Including high contract spirits: {assertions} assertions.");

foreach(var pair in new (XianXia.Content.Buffs.ContractSpiritBuff Buff,int Id)[]{(new XianXia.Content.Buffs.NascentSoulSpiritBuff(),6),(new XianXia.Content.Buffs.CelestialPuppetSpiritBuff(),7),(new XianXia.Content.Buffs.ArchivedSoulSpiritBuff(),8)}){
 Setup();pair.Buff.Type=pair.Id;pair.Buff.SetStaticDefaults();Check(Game.buffNoSave[pair.Id]&&Game.buffNoTimeDisplay[pair.Id],"High spirit buff does not persist to saves");
 Game.player[0].ownedProjectileCounts[pair.Id]=1;int index=0;pair.Buff.Update(Game.player[0],ref index);Check(Game.player[0].buffTime[0]==18000,"High buff recognizes correct spirit type");
 Game.player[0].ownedProjectileCounts[pair.Id]=0;Game.player[0].ownedProjectileCounts[1]=1;pair.Buff.Update(Game.player[0],ref index);Check(index==-1&&!Game.player[0].Buff,"Other minions cannot keep high contract buff alive");
}
foreach(var entry in new (XianXia.Content.Items.HandGenerated.SpiritContractItem Item,int Bonus,float Damage,float Slots)[]{(new XianXia.Content.Items.HandGenerated.NascentSoulCloneTalisman(),1,0.12f,1),(new XianXia.Content.Items.HandGenerated.CelestialPuppetToken(),1,0.14f,1),(new XianXia.Content.Items.HandGenerated.ArchivedImmortalSoulContract(),2,0.18f,2)}){
 Setup();entry.Item.UpdateAccessory(Game.player[0],true);Check(Game.player[0].maxMinions==1+entry.Bonus,"High contract keeps original maximum-minion bonus even when hidden");
 Check(Game.player[0].SummonBonus==entry.Damage,"High contract keeps original summon damage bonus");
 entry.Item.SetStaticDefaults();Check(Terraria.ID.ItemID.Sets.StaffMinionSlotsRequired[entry.Item.Type]==entry.Slots,"Native summon metadata agrees with contract slot requirement");
}
Console.WriteLine($"Including high buff and equipment lifecycle: {assertions} assertions.");

foreach(int kind in new[]{0,1,2})foreach(int mode in new[]{0,1,2}) {
 Setup();Game.netMode=mode;Game.dedServ=true;
 ModProjectile boltUnderTest=kind==0?new SpiritBolt():kind==1?new SpiritBoltProjectile():new ContractSpiritBolt();boltUnderTest.SetDefaults();boltUnderTest.Projectile.owner=0;boltUnderTest.Projectile.Center=new Vector2(100,100);boltUnderTest.Projectile.velocity=new Vector2(4,0);boltUnderTest.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());
 object damageClass=kind==2?DamageClass.Summon:DamageClass.Ranged;int light=Terraria.Lighting.Calls,random=Game.rand.Calls;
 boltUnderTest.AI();Check(boltUnderTest.CanDamage()==null&&boltUnderTest.Projectile.DamageType==damageClass,"Healthy spirit boltUnderTest retains ranged or summon class on every mode");Check(Terraria.Lighting.Calls==light&&Game.rand.Calls==random,"Dedicated spirit boltUnderTests skip graphical light, dust and visual RNG");
 Game.player[0].ghost=true;
 Check(boltUnderTest.CanDamage()==false,"Ghost ownership suppresses in-flight bolt damage before AI");
 Game.player[0].ghost=false;
 if(mode!=1){Game.player[0].State.ArtifactOwnerSession++;Check(boltUnderTest.CanDamage()==false,"Spirit boltUnderTest owner session change is immediately harmless");boltUnderTest.AI();Check(!boltUnderTest.Projectile.friendly&&boltUnderTest.Projectile.hide&&boltUnderTest.Projectile.timeLeft<=6,"Contract boltUnderTest runs authority cleanup on dedicated server");}
 else {Game.player[0].active=false;boltUnderTest.AI();Check(boltUnderTest.CanDamage()==false&&boltUnderTest.Projectile.friendly&&boltUnderTest.Projectile.timeLeft==180,"Client waits harmlessly for owner state");Game.player[0].active=true;Check(boltUnderTest.CanDamage()==null,"Uncancelled client boltUnderTest resumes when owner arrives");}
 boltUnderTest.ReceiveExtraAI(new System.IO.BinaryReader(new System.IO.MemoryStream(new byte[]{1})));boltUnderTest.ReceiveExtraAI(new System.IO.BinaryReader(new System.IO.MemoryStream(new byte[]{0})));boltUnderTest.AI();Check(boltUnderTest.CanDamage()==false&&!boltUnderTest.Projectile.friendly&&boltUnderTest.Projectile.DamageType==damageClass,"Spirit boltUnderTest stale active packet cannot revive or change class");
}
Console.WriteLine($"Including spirit bolt lifecycle: {assertions} assertions; engine and visual boundaries mocked.");

foreach (ModProjectile networkBolt in new ModProjectile[] { new SpiritBolt(), new SpiritBoltProjectile(), new ContractSpiritBolt() })
{
    Setup();
    Game.netMode = Terraria.ID.NetmodeID.Server;
    networkBolt.SetDefaults();
    void ReceiveBoltSync() => networkBolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 })));
    Check(networkBolt.CanDamage() == false, "A network bolt is harmless before its owner is bound.");
    ReceiveBoltSync();
    networkBolt.AI();
    Check(networkBolt.CanDamage() is null && networkBolt.Projectile.timeLeft == 180,
        "The server retains a healthy bolt created on a client.");
    Game.player[0].State.ArtifactOwnerSession++;
    ReceiveBoltSync();
    networkBolt.AI();
    Check(networkBolt.CanDamage() == false && networkBolt.Projectile.timeLeft <= 6,
        "A later synchronization cannot move a bolt to a new owner session.");
}

Setup();
Game.netMode = Terraria.ID.NetmodeID.Server;
var orphanedBolt = new ContractSpiritBolt();
orphanedBolt.SetDefaults();
Game.player[0].active = false;
orphanedBolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 })));
Game.player[0].active = true;
orphanedBolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 })));
Check(orphanedBolt.CanDamage() == false, "An invalid creation cannot bind when the player slot later becomes active.");

foreach(int kind in Enumerable.Range(0,6))foreach(int mode in new[]{0,1,2}) {
 Setup();Game.netMode=mode;Game.dedServ=true;
 SmallArtifactSpirit boundSpirit=kind switch{0=>new SmallArtifactSpirit(),1=>new FurnaceAshSpirit(),2=>new StarAbyssSpirit(),3=>new NascentSoulSpirit(),4=>new CelestialPuppetSpirit(),_=>new ArchivedSoulSpirit()};
 boundSpirit.SetDefaults();boundSpirit.Projectile.owner=0;boundSpirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Check(boundSpirit.CanAct,"Every fresh spirit has current owner and buff");
 if(mode!=1){Game.player[0].State.ArtifactOwnerSession++;Check(!boundSpirit.CanAct&&boundSpirit.CanDamage()==false,"Spirit session reset immediately blocks action before AI");}
 else {boundSpirit.ReceiveExtraAI(new System.IO.BinaryReader(new System.IO.MemoryStream(new byte[]{1})));Check(!boundSpirit.CanAct,"Received spirit cancellation immediately blocks action");}
 boundSpirit.Projectile.ai[0]=89;boundSpirit.Projectile.ai[1]=18;int count=Game.ActiveProjectiles.Count();boundSpirit.AI();
 Check(!boundSpirit.Projectile.friendly&&boundSpirit.Projectile.hide&&boundSpirit.Projectile.ai[0]==0&&boundSpirit.Projectile.ai[1]==0&&Game.ActiveProjectiles.Count()==count,"Cancelled spirits reset pending shots and dash without spawning");
 boundSpirit.ReceiveExtraAI(new System.IO.BinaryReader(new System.IO.MemoryStream(new byte[]{0})));boundSpirit.Projectile.active=true;boundSpirit.AI();Check(!boundSpirit.CanAct&&!boundSpirit.Projectile.friendly&&boundSpirit.Projectile.timeLeft<=6,"Old active metadata and forced reactivation cannot revive spirit");
 if(boundSpirit is FurnaceAshSpirit ash){var oldVictim=new NPC{active=true};ash.OnHitNPC(oldVictim,default,1);Check(oldVictim.BuffDuration==0,"Old furnace spirit cannot apply burn on delayed callback");}
}
Console.WriteLine($"Including spirit owner sessions: {assertions} assertions; native transport mocked.");

Setup();
Game.netMode = Terraria.ID.NetmodeID.Server;
var receivedContract = new FurnaceAshSpirit();
receivedContract.SetDefaults();
void ReceiveContractSync() => receivedContract.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[] { 0 })));
Check(!receivedContract.CanAct, "A server projectile starts unbound before its creation message.");
ReceiveContractSync();
Check(receivedContract.CanAct, "Client-created contracts bind to the server owner when their creation message arrives.");
Game.player[0].State.ArtifactOwnerSession++;
ReceiveContractSync();
Check(!receivedContract.CanAct, "A later sync cannot bind an existing contract to the owner's new session.");

foreach(int mode in new[]{1,2}) {
 Setup();Game.netMode=mode;Game.myPlayer=mode==2?255:1;var lateSpirit=new StarAbyssSpirit();lateSpirit.SetDefaults();lateSpirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());Game.player[0].Buff=false;lateSpirit.AI();
 Check(lateSpirit.Projectile.active&&!lateSpirit.CanAct&&lateSpirit.Projectile.timeLeft==180,"Observer/server missing first buff waits harmlessly without latching cancellation");Game.player[0].Buff=true;lateSpirit.AI();Check(lateSpirit.Projectile.active&&lateSpirit.CanAct&&lateSpirit.Projectile.timeLeft==2,"Late buff resumes same-session spirit on server and observer");
}
Console.WriteLine($"Including delayed spirit buffs: {assertions} assertions.");

foreach (int viewer in new[] { 0, 1 })
foreach (string reason in new[] { "dismissal", "death", "ghost" })
{
    var lifecycleSpirit = Setup();
    Game.netMode = 1;
    Game.myPlayer = viewer;
    lifecycleSpirit.AI();
    Game.player[0].Buff = reason != "dismissal";
    Game.player[0].dead = reason == "death";
    Game.player[0].ghost = reason == "ghost";
    lifecycleSpirit.AI();
    Check(!lifecycleSpirit.CanAct && !lifecycleSpirit.Projectile.friendly,
        $"{reason} stops companion combat on client {viewer}.");
    Check(lifecycleSpirit.Projectile.active == (viewer != 0),
        $"{reason} immediately releases the owner's projectile while the observer waits for synchronization.");
}

foreach(int kind in new[]{0,1,2,3})foreach(int mode in new[]{0,1,2})foreach(float bad in new[]{-1f,.5f,100f,float.NaN,float.PositiveInfinity}) {
 Setup();Game.netMode=mode;SmallArtifactSpirit timed=kind switch{0=>new StarAbyssSpirit(),1=>new NascentSoulSpirit(),2=>new ArchivedSoulSpirit(),_=>new CelestialPuppetSpirit()};timed.SetDefaults();timed.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());timed.Projectile.ai[0]=bad;
 Check(!timed.CanAct&&timed.CanDamage()==false,"Invalid attack timer suppresses action before AI");timed.AI();Check(!timed.Projectile.friendly&&timed.Projectile.hide&&timed.Projectile.timeLeft<=6&&Projectile.SpawnCalls==0,"Invalid spirit attack timer cancels without spawning");
}
foreach(int kind in new[]{0,1,2})foreach(int budget in new[]{0,1}) {
 Setup();SmallArtifactSpirit firing=kind switch{0=>new StarAbyssSpirit(),1=>new NascentSoulSpirit(),_=>new ArchivedSoulSpirit()};firing.SetDefaults();firing.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());firing.Projectile.damage=120;firing.Projectile.ai[0]=kind==0?59:kind==1?74:89;Game.npc[0].active=true;Game.npc[0].Center=new(300,0);Projectile.SpawnBudget=budget;firing.AI();
 Check(Projectile.SpawnCalls==(kind==0?1:budget==0?1:2),"Creation failure stops remaining engine calls in a volley");Check(Game.ActiveProjectiles.Count()==budget&&firing.Projectile.ai[0]==0,"Failed or partial spirit volley keeps successful children and consumes this firing opportunity");int calls=Projectile.SpawnCalls;Projectile.SpawnBudget=-1;firing.AI();Check(Projectile.SpawnCalls==calls&&firing.Projectile.ai[0]==1,"Later free capacity never triggers immediate makeup shots");
}
Setup();var fullSpirit=new ArchivedSoulSpirit();fullSpirit.SetDefaults();fullSpirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());fullSpirit.Projectile.ai[0]=89;Game.npc[0].active=true;Game.npc[0].Center=new(300,0);foreach(var p in Game.projectile)p.active=true;fullSpirit.AI();Check(Projectile.SpawnCalls==0&&fullSpirit.Projectile.ai[0]==0,"Full pool performs no engine creation and consumes firing opportunity");
Console.WriteLine($"Including attack timers and partial capacity: {assertions} assertions.");

Setup();var largeDamageSpirit=new ArchivedSoulSpirit();largeDamageSpirit.SetDefaults();largeDamageSpirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());largeDamageSpirit.Projectile.damage=int.MaxValue;largeDamageSpirit.Projectile.ai[0]=89;Game.npc[0].active=true;Game.npc[0].Center=new(300,0);largeDamageSpirit.AI();Check(Game.ActiveProjectiles.Count()==3&&Game.ActiveProjectiles.All(p=>p.damage==(int)((long)int.MaxValue*3/4)),"Fan damage scaling uses wide arithmetic without positive overflow");
Console.WriteLine($"Including exact failed-call count and wide damage: {assertions} assertions.");

var sizedSpiritBolt=new SpiritBolt();sizedSpiritBolt.SetDefaults();Check(sizedSpiritBolt.Projectile.width==20&&sizedSpiritBolt.Projectile.height==12,"Generic ranged spirit bolt preserves original 20 by 12 hitbox");
Console.WriteLine($"Including spirit bolt dimension contract: {assertions} assertions.");

foreach(var summon in new ModItem[]{new SmallArtifactPendant(),new FurnaceAshSpiritContract(),new StarAbyssLarvaContract(),new NascentSoulCloneTalisman(),new CelestialPuppetToken(),new ArchivedImmortalSoulContract()}) {
 foreach(int scenario in Enumerable.Range(0,11)) {
  Setup();Game.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
  summon.SetDefaults();var actor=Game.player[0];actor.maxMinions=2;actor.statMana=100;
  string expected="";
  switch(scenario){case 10:actor.ghost=true;expected="Unavailable";break;case 1:actor.dead=true;expected="Unavailable";break;case 2:actor.active=false;expected="Unavailable";break;case 3:actor.noItems=true;expected="Unavailable";break;case 4:actor.CCed=true;expected="Unavailable";break;case 5:actor.slotsMinions=2;expected="SlotsFull";break;case 6:Game.projectile[0]=new Projectile{active=true,owner=0,type=summon.Item.shoot};expected="AlreadySummoned";break;case 7:foreach(var occupiedShot in Game.projectile){occupiedShot.active=true;occupiedShot.owner=-1;occupiedShot.type=-1;}expected="ProjectilesFull";break;}
  Check(summon.CanUseItem(actor)==(expected.Length==0),"Six summon items share current eligibility gate");
  if (scenario == 8) actor.statMana = actor.GetManaCost(summon.Item) - 1;
  if (scenario == 9) {
   actor.manaCost = 0.5f;
   actor.statMana = actor.GetManaCost(summon.Item);
  }
  int manaBefore = actor.statMana;
  var tips=new System.Collections.Generic.List<TooltipLine>();summon.ModifyTooltips(tips);
  string tooltip = expected.Length != 0 ? expected : scenario == 8 ? "ManaShortage" : "Ready";
  Check(tips.Single(tip=>tip.Name=="SpiritSummonRequirement").Text=="Mods.XianXia.SpiritSummon."+tooltip
      && actor.statMana == manaBefore,"Six summon item tooltips show current requirements without spending mana");
  if (tooltip == "Ready")
  {
   float slots = summon is ArchivedImmortalSoulContract ? 2f : 1f;
   Check(Terraria.Localization.Language.LastArguments.SequenceEqual(new object[] { actor.GetManaCost(summon.Item), slots }),
       "Ready summon tooltip uses the effective mana cost and exact minion slot requirement");
  }
 }
}
Console.WriteLine($"Including shared spirit summon feedback: {assertions} assertions; engine boundaries mocked.");

Setup();
var mixedOwner = Game.player[0];
mixedOwner.maxMinions = 3;
mixedOwner.statMana = 100;
var ashCandidate = new FurnaceAshSpiritContract();
ashCandidate.SetDefaults();
Game.projectile[0] = new Projectile { active = true, minion = true, minionSlots = 2f, owner = 0, type = 9 };
Game.projectile[1] = new Projectile { active = true, minion = true, minionSlots = 1f, owner = 0, type = 10 };
Game.projectile[2] = new Projectile { active = true, minion = true, minionSlots = 2f, owner = 1, type = 9 };
Game.projectile[3] = new Projectile { active = true, minion = false, minionSlots = 1f, owner = 0, type = 11 };
Check(!ashCandidate.CanUseItem(mixedOwner), "A reset slot counter cannot let a third spirit displace a full mixed loadout");
ashCandidate.ModifyTooltips(new List<TooltipLine>());
Check(Terraria.Localization.Language.LastArguments.SequenceEqual(new object[] { 1f, 0f }),
    "The full capacity tooltip uses active slots during the reset counter window");
Game.projectile[1].active = false;
Check(ashCandidate.CanUseItem(mixedOwner), "Dismissing one minion frees exactly one slot, ignoring peer minions and non-minion shots");
Console.WriteLine($"Including mixed live slot accounting: {assertions} assertions.");

foreach (int size in new[] { 12, 160 })
{
    Setup();
    var fanSpirit = new NascentSoulSpirit();
    fanSpirit.SetDefaults();
    fanSpirit.OnSpawn(new Terraria.DataStructures.EntitySource_Misc());
    fanSpirit.Projectile.ai[0] = 74;
    var target = Game.npc[0];
    target.active = true;
    target.Center = new Vector2(340f, 0f);
    target.width = target.height = size;
    fanSpirit.AI();
    var shots = Game.ActiveProjectiles.ToArray();
    Check(shots.Length == 2 && shots[0].velocity.Y < 0f && shots[1].velocity.Y > 0f,
        "The two-bolt fan remains symmetrical with a target of either size");
    Check(shots.All(shot => MathF.Abs(shot.velocity.Y / shot.velocity.X * target.Center.X) < size / 2f),
        "Both fan rays intersect a stationary target rather than passing to either side");
    if (size == 160)
        Check(MathF.Abs(MathF.Atan2(shots[1].velocity.Y, shots[1].velocity.X) - 0.09f) < 0.001f,
            "A wide target preserves the usual two-bolt fan angle");
}
Console.WriteLine($"Including target-sized fan spread: {assertions} assertions.");
