using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using XianXia.Common.Systems;
using XianXia.Content.NPCs.Enemies;
int checks=0;
void Check(bool value,string text){checks++;if(!value)throw new Exception(text);}
foreach (var candidate in new Terraria.ModLoader.ModNPC[]
{
    new WanderingSpiritSlime(), new ShatteredJadeWorm(), new TalismanBat(),
    new IronShardSpirit(), new MiasmaFlowerMoth(), new ThunderPatternHawk()
})
{
    candidate.Type = 777;
    int slot = candidate.SpawnNPC(14, 23);
    var spawn = NPC.LastNaturalSpawn;
    Check(slot == 19 && spawn.Source != null && spawn.X == 232 && spawn.Y == 368 && spawn.Type == 777,
        "Natural tide-capable enemies preserve the engine's coordinates, type and spawn result with explicit provenance.");
}
foreach (var candidate in new Terraria.ModLoader.ModNPC[]
{
    new ShatteredJadeWorm(), new TalismanBat(), new MiasmaFlowerMoth(), new StarAbyssLarva(),
    new StarEclipsedCultivator(), new ScriptureArchiveEcho(), new HeavenTabletGuard(), new MoonboneCultivator()
})
{
    candidate.SetDefaults();
    var victim = new Player { active = true };
    int slot = -1;
    foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
    {
        Main.netMode = mode;
        Collision.LineBlocked = true;
        Check(!candidate.CanHitPlayer(victim, ref slot) && slot == -1, "Ordinary enemy contact cannot cross a solid wall.");
        Collision.LineBlocked = false;
        Check(candidate.CanHitPlayer(victim, ref slot) && slot == -1, "Ordinary enemy contact works with a clear path.");
    }
    victim.dead = true;
    Check(!candidate.CanHitPlayer(victim, ref slot), "Dead players cannot receive ordinary contact damage.");
    victim.dead = false;
    victim.Center = new Vector2(float.NaN, 0);
    Check(!candidate.CanHitPlayer(victim, ref slot), "Invalid player position never enters native line collision.");
    if (candidate is StarEclipsedCultivator)
    {
        victim.Center = Vector2.Zero;
        candidate.NPC.GetGlobalNPC<HeartDemonStats>().IsHeartDemon = true;
        Collision.LineBlocked = true;
        Check(candidate.CanHitPlayer(victim, ref slot), "Trial Heart Demons retain the encounter-specific contact policy.");
        Collision.LineBlocked = false;
    }
}
var enemy=new CelestialPuppet();enemy.SetDefaults();Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].Center=new(100,0);
void Tick(int count){for(int i=0;i<count;i++)enemy.PostAI();}
Tick(99);
Check(!enemy.NPC.netUpdate && enemy.ChargeAllowsContact && Projectile.Spawns == 0, "No early attack or warning.");
Tick(1);
Check(enemy.NPC.netUpdate && !enemy.ChargeAllowsContact && enemy.NPC.velocity == Vector2.Zero,
    "The first dash synchronizes a harmless warning before moving.");
Main.player[0].Center = new(-100, 0);
Tick(29);
Check(enemy.NPC.localAI[1] == 0 && !enemy.ChargeAllowsContact, "A sidestep does not shorten the opening warning.");
Tick(1);
Check(enemy.NPC.velocity.X == 7 && enemy.NPC.localAI[1] == 1 && Projectile.Spawns == 0 && enemy.ChargeAllowsContact,
    "The first dash follows its warned horizontal direction and restores contact.");
Main.player[0].Center = new(100, 0);
Tick(100);
Check(!enemy.ChargeAllowsContact && Projectile.Spawns == 0, "The jumping shot warns before releasing.");
Main.player[0].Center = new(-100, 0);
Tick(29);
Check(Projectile.Spawns == 0 && !enemy.ChargeAllowsContact, "Changing sides cannot release the warned shot early.");
Tick(1);
Check(enemy.NPC.velocity.Y == -8 && Projectile.Spawns == 1 && enemy.NPC.localAI[1] == 2
    && Projectile.LastVelocity == new Vector2(7, 0) && enemy.ChargeAllowsContact,
    "The second attack jumps and fires once along the warning despite the player crossing behind.");
Main.player[0].Center = new(100, 0);
Check(Projectile.LastDamage == 29, "Puppet normal contact damage supplies a 29-damage bolt baseline.");
enemy.NPC.netUpdate = false;
Tick(99);
Check(!enemy.NPC.netUpdate && enemy.ChargeAllowsContact, "Puppet charge does not start its warning or contact protection early.");
Tick(1);
Check(enemy.NPC.netUpdate && !enemy.ChargeAllowsContact, "Puppet charge synchronizes its warning before release and disables contact.");
using (var charge = new MemoryStream())
{
    using (var writer = new BinaryWriter(charge, System.Text.Encoding.UTF8, true)) enemy.WriteChargeWarning(writer);
    charge.Position = 0;
    using var reader = new BinaryReader(charge);
    var replica = new CelestialPuppet();
    int beforeDust = Dust.Calls;
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    replica.ReadChargeWarning(reader);
    replica.PostAI();
    Check(charge.GetBuffer()[0] == 30 && Dust.Calls == beforeDust + 1
        && Dust.LastPosition == replica.NPC.Center + new Vector2(48, 0) && replica.NPC.velocity == Vector2.Zero,
        "Puppet replica displays the authoritative direction without charging.");
    for (int frame = 0; frame < 35; frame++) replica.PostAI();
    Check(!replica.ChargeAllowsContact, "A late release packet cannot restore replica contact damage just because the warning countdown expired.");
    using var release = new BinaryReader(new MemoryStream(new byte[] { 0 }));
    replica.ReadChargeWarning(release);
    Check(replica.ChargeAllowsContact, "An explicit charge release or cancellation restores replica contact.");
}
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Main.player[0].Center = new(-100, 0);
Tick(29);
Check(enemy.NPC.localAI[1] == 2 && enemy.NPC.velocity.Y == -8 && !enemy.ChargeAllowsContact,
    "The target changing sides does not advance the charge or end warning protection.");
Tick(1);
Check(enemy.NPC.velocity == new Vector2(10, 0) && enemy.NPC.localAI[1] == 0 && enemy.ChargeAllowsContact,
    "Third attack charges in the warned direction after the target crosses behind the puppet.");
Main.player[0].Center = new(100, 0);
Tick(130);Check(enemy.NPC.velocity.X==7&&Projectile.Spawns==1,"Next cycle begins with dash");
Main.netMode=NetmodeID.MultiplayerClient;float timer=enemy.NPC.localAI[0];Tick(390);Check(enemy.NPC.localAI[0]==timer&&Projectile.Spawns==1,"Client cannot execute attacks or advance authoritative cycle");
Main.netMode=NetmodeID.Server;Main.player[0].dead=true;Main.player[1].active=false;enemy.NPC.target=255;Tick(130);Check(Projectile.Spawns==1&&enemy.NPC.localAI[0]==0,"No live target safely resets timer");
Main.player[1].active=true;Main.player[1].Center=new(-100,0);Tick(130);Check(enemy.NPC.target==1&&Projectile.Spawns==2,"Invalid target reacquires live player before attack");
for (int phase = 0; phase < 3; phase++)
{
    enemy.NPC.localAI[0] = 129;
    enemy.NPC.localAI[1] = phase;
    enemy.NPC.netUpdate = false;
    var beforeVelocity = enemy.NPC.velocity;
    Collision.LineBlocked = true;
    Tick(1);
    Check(enemy.NPC.localAI[0] == 0 && enemy.NPC.localAI[1] == phase
        && enemy.NPC.velocity.X == beforeVelocity.X && enemy.NPC.velocity.Y == beforeVelocity.Y
        && Projectile.Spawns == 2 && !enemy.NPC.netUpdate, "A wall interrupts windup without skipping the prepared phase.");
}
Collision.LineBlocked = false;
Tick(129);
Check(enemy.NPC.localAI[0] == 129 && enemy.NPC.localAI[1] == 2 && Projectile.Spawns == 2,
    "Restored sight requires a new full windup for the same move.");
Tick(1);
Check(enemy.NPC.localAI[1] == 0 && enemy.NPC.velocity.X == -10 && Projectile.Spawns == 2,
    "The preserved aimed charge executes on frame 130 and wraps the rotation.");
Tick(130);
Tick(129);
Main.player[0].dead = false;
Main.player[1].dead = true;
var previousPuppetVelocity = enemy.NPC.velocity;
Tick(1);
Check(enemy.NPC.target == 0 && enemy.NPC.localAI[0] == 1 && enemy.NPC.localAI[1] == 1
    && enemy.NPC.velocity.X == previousPuppetVelocity.X && enemy.NPC.velocity.Y == previousPuppetVelocity.Y
    && Projectile.Spawns == 2, "A living replacement target does not inherit a ready puppet attack.");
Tick(128);
Check(Projectile.Spawns == 2 && enemy.NPC.localAI[0] == 129, "Puppet waits the full windup for its replacement target.");
enemy.NPC.damage = 264;
enemy.NPC.defDamage = 264;
Tick(1);
Check(Projectile.Spawns == 3 && enemy.NPC.localAI[1] == 2, "The replacement windup preserves the jumping shot phase.");
Check(Projectile.LastDamage == 29 && enemy.NPC.damage == 264,
    "Scaled contact damage does not also scale the hostile bolt at launch.");
Main.player[1].dead = false;
Console.WriteLine($"Actual CelestialPuppet PostAI regression passed: {checks} assertions; mocked native movement/network boundary.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;var npc=new NPC{target=-1};
Check(XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc,out var target)&&target==Main.player[0],"Negative target safely reacquires");
npc.target=Main.maxPlayers;Main.player[0].dead=true;Check(XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc,out target)&&target==Main.player[1],"Upper bound reacquires different living player");
Main.player[1].active=false;Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc,out target)&&target==null,"All unavailable players return no target");
Main.netMode=NetmodeID.MultiplayerClient;Main.player[0].dead=false;npc.target=255;Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc,out target)&&npc.target==255,"Client waits for authoritative target instead of retargeting");
npc.target=0;Check(XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc,out target)&&target==Main.player[0],"Client can read valid synchronized target");
Main.player[0].ghost = true;
Main.player[1].active = true;
Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc, out target) && npc.target == 0,
    "A client rejects a synchronized spectator target without retargeting locally.");
Main.netMode = NetmodeID.Server;
npc.netUpdate = false;
Check(XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc, out target) && target == Main.player[1]
    && npc.target == 1 && npc.netUpdate, "Authority skips the spectator and synchronizes the living replacement.");
Main.player[1].active = false;
Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(npc, out target) && target == null,
    "An active spectator alone cannot be selected by the authority.");
Main.player[0].ghost = false;
Console.WriteLine($"Enemy cycle/target regression passed: {checks} assertions.");

Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].active=true;Main.player[0].dead=false;Main.player[0].Center=new(0,0);
int vineDustBeforeHeal = Dust.Calls;
var vine=new HerbGardenVineSpirit();vine.SetDefaults();vine.NPC.life=vine.NPC.lifeMax-2;vine.NPC.localAI[0]=89;vine.PostAI();
Check(vine.NPC.life==vine.NPC.lifeMax&&vine.NPC.netUpdate&&Dust.Calls==vineDustBeforeHeal,"Server heals capped amount, marks synchronization, skips particles");
Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;vine.NPC.life=1;vine.NPC.netUpdate=false;vine.NPC.localAI[0]=89;vine.PostAI();Check(vine.NPC.life==1&&!vine.NPC.netUpdate&&Dust.Calls==vineDustBeforeHeal+6,"Client renders heal effect without changing life");
Main.netMode=NetmodeID.Server;Main.dedServ=true;vine.NPC.life=0;vine.NPC.localAI[0]=89;vine.PostAI();Check(vine.NPC.life==0,"Healing does not resurrect zero-life enemy");
Main.player[0].Center = new(200, 0);
vine.NPC.life = vine.NPC.lifeMax - 2;
vine.NPC.localAI[0] = 89;
vine.NPC.localAI[1] = 129;
vine.NPC.damage = 72;
int vineBolts = Projectile.Spawns;
Collision.LineBlocked = true;
vine.PostAI();
Check(vine.NPC.localAI[1] == 0 && Projectile.Spawns == vineBolts && vine.NPC.life == vine.NPC.lifeMax,
    "A solid wall cancels the vine's prepared shot while the heal still resolves.");
Collision.LineBlocked = false;
for (int frame = 0; frame < 129; frame++) vine.PostAI();
Check(vine.NPC.localAI[1] == 129 && Projectile.Spawns == vineBolts, "The vine must rebuild the full windup after sight returns.");
Main.netMode = NetmodeID.MultiplayerClient;
var vineReplica = new HerbGardenVineSpirit();
vineReplica.SetDefaults();
vineReplica.NPC.localAI[1] = 129;
vineReplica.PostAI();
Check(vineReplica.NPC.localAI[1] == 129 && Projectile.Spawns == vineBolts, "Replica does not advance the vine attack timer.");
Main.netMode = NetmodeID.Server;
Main.player[0].Center = new(-200, 0);
vine.PostAI();
Check(vine.NPC.localAI[1] == 0 && Projectile.Spawns == vineBolts + 1
    && Projectile.LastVelocity == Vector2.UnitX * 6, "The vine fires in the warned direction after its target crosses.");
Check(Projectile.LastDamage == 8 && vine.NPC.damage == 72, "HerbGardenVineSpirit keeps baseline launch damage when contact damage is scaled.");
Player previousVineTarget = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, Center = new(-200, 0) };
for (int frame = 0; frame < 129; frame++) vine.PostAI();
Main.player[0].dead = true;
vine.NPC.localAI[0] = 89;
vine.NPC.life = vine.NPC.lifeMax - 2;
vine.PostAI();
Check(vine.NPC.target == 1 && vine.NPC.localAI[1] == 1 && Projectile.Spawns == vineBolts + 1
    && vine.NPC.life == vine.NPC.lifeMax, "Vine retargeting cancels the prepared shot while the heal resolves on schedule.");
for (int frame = 0; frame < 128; frame++) vine.PostAI();
Check(vine.NPC.localAI[1] == 129 && Projectile.Spawns == vineBolts + 1, "Vine waits the full windup against the replacement.");
vine.PostAI();
Check(Projectile.Spawns == vineBolts + 2, "Vine fires after preparing a fresh shot against the replacement.");
for (int frame = 0; frame < 129; frame++) vine.PostAI();
Main.player[1].Center = new(-160, 0);
vine.PostAI();
Check(Projectile.Spawns == vineBolts + 2 && vine.NPC.localAI[1] == 104,
    "The exact inner boundary cancels a prepared shot.");
Main.player[1].Center = new(-480, 0);
vine.PostAI();
Check(Projectile.Spawns == vineBolts + 2 && vine.NPC.localAI[1] == 104,
    "The exact outer boundary does not start a warning.");
Main.player[1].Center = new(-200, 0);
for (int frame = 0; frame < 25; frame++) vine.PostAI();
Check(Projectile.Spawns == vineBolts + 2 && vine.NPC.localAI[1] == 129,
    "Re-entering range requires the full warning before a shot.");
Main.player[1] = previousVineTarget;
vine.NPC.localAI[1] = 129;
Main.player[0].dead = Main.player[1].dead = true;
vine.PostAI();
Check(vine.NPC.localAI[1] == 0 && Projectile.Spawns == vineBolts + 2, "Losing all targets clears the vine's attack timer.");
Main.player[0].dead = false;
Main.player[0].Center = new(0, 0);
var moth=new MiasmaFlowerMoth();moth.SetDefaults();Main.player[1].active=true;Main.player[1].dead=true;Main.player[1].Center=new(0,0);moth.NPC.localAI[0]=44;int dust=Dust.Calls;moth.PostAI();Check(Main.player[0].Buffs==1&&Main.player[1].Buffs==0&&Dust.Calls==dust,"Server poison affects nearby living players and no particles");
var mothTide = moth.NPC.GetGlobalNPC<SpiritTideEnemies>();
mothTide.CanAttack = false;
moth.NPC.localAI[0] = 44;
moth.NPC.netUpdate = false;
moth.PostAI();
Check(moth.NPC.netUpdate && moth.NPC.localAI[0] == 0 && Main.player[0].Buffs == 1, "Pause cancels imminent poison and syncs reset.");
moth.NPC.netUpdate = false;
for (int tick = 0; tick < 45; tick++) moth.PostAI();
Check(!moth.NPC.netUpdate && Main.player[0].Buffs == 1, "No repeated pause sync or hidden poison cycle.");
mothTide.CanAttack = true;
for (int tick = 0; tick < 44; tick++) moth.PostAI();
Check(moth.NPC.localAI[0] == 44 && Main.player[0].Buffs == 1, "Resumed moth waits for a fresh pulse.");
Main.player[0].Center=new(129,0);moth.NPC.localAI[0]=44;moth.PostAI();Check(Main.player[0].Buffs==1,"Outside radius no poison");
Main.player[0].Center = new(128, 0);
Main.player[0].ghost = true;
int spectatorPackets = NetMessage.Sent.Count;
moth.NPC.localAI[0] = 44;
moth.PostAI();
Check(Main.player[0].Buffs == 1 && NetMessage.Sent.Count == spectatorPackets,
    "The moth does not poison or send a buff to a spectator at the exact pulse boundary.");
Main.player[0].ghost = false;
Collision.LineBlocked = true;
moth.NPC.localAI[0] = 44;
moth.PostAI();
Check(Main.player[0].Buffs == 1, "Obstructed player within range does not receive poison.");
Collision.LineBlocked = false;
moth.NPC.localAI[0] = 44;
moth.PostAI();
Check(Main.player[0].Buffs == 2, "Restored line of sight lets poison reach the exact range boundary.");
Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;Main.player[0].Center=new(0,0);
moth.NPC.localAI[0] = 29;
moth.PostAI();
Check(Main.player[0].Buffs == 2 && Dust.Calls == dust + 16
    && Math.Abs(Microsoft.Xna.Framework.Vector2.Distance(Dust.LastPosition, moth.NPC.Center) - 128f) < 0.01f,
    "The moth warns at the full poison radius fifteen frames before applying poison.");
moth.NPC.localAI[0]=44;moth.PostAI();Check(Main.player[0].Buffs==2&&Dust.Calls==dust+32,"Client poison pulse draws ring without applying buffs");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
moth.NPC.localAI[0] = 29;
moth.NPC.netUpdate = false;
moth.PostAI();
Check(moth.NPC.netUpdate && Dust.Calls == dust + 32, "The server requests a warning phase sync without rendering it.");
using (var phase = new MemoryStream())
{
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) moth.SendExtraAI(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    var observer = new MiasmaFlowerMoth();
    observer.SetDefaults();
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    observer.ReceiveExtraAI(reader);
    observer.PostAI();
    observer.PostAI();
    Check(phase.Length == 1 && observer.NPC.localAI[0] == 32 && Dust.Calls == dust + 48 && Main.player[0].Buffs == 2,
        "A replica receiving the warning phase draws one ring without applying poison.");
}
Console.WriteLine($"Enemy authority regression total: {checks} assertions.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(50,0);
var sword=new ObsessedSwordCultivator();sword.SetDefaults();sword.NPC.defDamage=72;
sword.OnHitByProjectile(new Projectile{owner=255},default,1);Check(sword.NPC.localAI[1]==0,"Unowned projectile does not arm counter or access player sentinel");
sword.OnHitByProjectile(new Projectile { owner = 0 }, default, 1);
sword.NPC.localAI[0] = 119;
Collision.LineBlocked = true;
sword.NPC.justHit = true;
sword.PostAI();
Check(sword.NPC.localAI[0] == 0 && sword.NPC.localAI[1] == 0 && sword.NPC.localAI[2] == 0
    && sword.NPC.damage == 72 && sword.NPC.defense == 34 && sword.NPC.velocity.X == 0,
    "Blocked sight cancels a prepared counter without defaulting to a normal dash or arming from justHit.");
sword.NPC.justHit = false;
sword.OnHitByProjectile(new Projectile { owner = 0 }, default, 1);
Check(sword.NPC.localAI[1] == 0, "An obstructed attack owner cannot arm a counter from a projectile hit.");
Collision.LineBlocked = false;
for (int frame = 0; frame < 119; frame++) sword.PostAI();
Check(sword.NPC.localAI[0] == 119 && sword.NPC.localAI[1] == 0 && sword.NPC.velocity.X == 0,
    "Restored sight starts a fresh windup without retaining the cancelled counter.");
sword.OnHitByProjectile(new Projectile{owner=0},default,1);sword.NPC.localAI[0]=119;sword.PostAI();Check(sword.NPC.damage==93&&sword.NPC.localAI[2]==30,"Counter uses baseline damage for bounded window");
for(int i=0;i<30;i++)sword.PostAI();Check(sword.NPC.damage==72,"Counter restores base damage after 30 ticks");
sword.OnHitByProjectile(new Projectile{owner=0},default,1);sword.NPC.localAI[0]=119;sword.PostAI();Check(sword.NPC.damage==93,"Repeated counter never compounds damage");
Main.player[0].dead=true;Main.player[1].active=false;sword.PostAI();Check(sword.NPC.damage==72&&sword.NPC.defense==34&&sword.NPC.localAI[2]==0,"Losing target clears combat bonuses");
Main.netMode=NetmodeID.MultiplayerClient;sword.NPC.localAI[1]=0;sword.OnHitByProjectile(new Projectile{owner=0},default,1);Check(sword.NPC.localAI[1]==0,"Client cannot arm server counter");
Console.WriteLine($"Enemy regression total: {checks} assertions.");

using(var memory=new MemoryStream()){sword.NPC.damage=93;sword.NPC.localAI[2]=30;sword.SendExtraAI(new BinaryWriter(memory));memory.Position=0;var replica=new ObsessedSwordCultivator();replica.NPC.defDamage=72;replica.ReceiveExtraAI(new BinaryReader(memory));Check(replica.NPC.damage==93&&replica.NPC.localAI[2]==30,"ExtraAI transmits counter damage and remaining duration");for(int i=0;i<30;i++)replica.PostAI();Check(replica.NPC.damage==72,"Client expires synchronized counter without executing attacks");}
Console.WriteLine($"Enemy regression final total: {checks} assertions.");

var counterGuard = new ObsessedSwordCultivator();
counterGuard.SetDefaults();
counterGuard.NPC.defDamage = 72;
Main.netMode = NetmodeID.Server;
Main.player[0].dead = false;
Player previousCounterBystander = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, Center = new(-50, 0) };
counterGuard.OnHitByProjectile(new Projectile { owner = 1 }, default, 1);
counterGuard.NPC.justHit = true;
counterGuard.PostAI();
Check(counterGuard.NPC.localAI[1] == 0, "A known bystander projectile cannot arm a counter against the current target.");
counterGuard.OnHitByProjectile(new Projectile { owner = 0 }, default, 1);
Check(counterGuard.NPC.localAI[1] == 1, "A visible projectile from the guarded target can arm a counter.");
counterGuard.NPC.target = 1;
counterGuard.NPC.localAI[0] = 119;
counterGuard.PostAI();
Check(counterGuard.NPC.localAI[0] == 1 && counterGuard.NPC.localAI[1] == 0 && counterGuard.NPC.localAI[2] == 0,
    "A change to another living player cannot carry a ready counter or arm from an old hit.");
Main.player[1] = previousCounterBystander;

Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].dead=false;var echo=new ScriptureArchiveEcho();echo.SetDefaults();echo.NPC.life=echo.NPC.lifeMax;int beforeSpawns=Projectile.Spawns;dust=Dust.Calls;
echo.NPC.damage = 198;
for (int frame = 0; frame < 314; frame++) echo.PostAI();
Collision.LineBlocked = true;
echo.PostAI();
Check(echo.NPC.localAI[0] == 0 && echo.NPC.localAI[1] == 2 && echo.NPC.localAI[2] == 0
    && Projectile.Spawns == beforeSpawns + 6 && echo.NPC.defense == 28,
    "A wall cancels the prepared third volley without granting a shield or resetting the completed volleys.");
Collision.LineBlocked = false;
Check(Projectile.LastDamage == 16 && echo.NPC.damage == 198, "ScriptureArchiveEcho keeps baseline launch damage when contact damage is scaled.");
for (int frame = 0; frame < 104; frame++) echo.PostAI();
Check(echo.NPC.localAI[0] == 104 && echo.NPC.localAI[2] == 0 && Projectile.Spawns == beforeSpawns + 6,
    "Restoring sight requires a full new windup before the third volley.");
echo.PostAI();
Check(echo.NPC.defense == 72 && echo.NPC.localAI[2] == 30 && Projectile.Spawns == beforeSpawns + 9,
    "Third visible volley grants the timed shield and fires three server bolts.");
Check(Dust.Calls == dust, "Dedicated shield never emits particles.");
Collision.LineBlocked = true;
for(int i=0;i<30;i++)echo.PostAI();Check(echo.NPC.defense==28&&echo.NPC.netUpdate,"Shield expiration restores base defense and synchronizes");
Collision.LineBlocked = false;
echo.NPC.localAI[2]=20;Main.player[0].dead=true;echo.PostAI();Check(echo.NPC.defense==28&&echo.NPC.localAI[2]==0,"Losing target cannot freeze boosted defense");
Main.player[0].dead=false;echo.NPC.life=echo.NPC.lifeMax/2-1;echo.PostAI();Check(echo.NPC.defense==36,"Unshielded low-life defense updates independently of volley");
using(var stream=new MemoryStream()){echo.NPC.localAI[2]=30;echo.SendExtraAI(new BinaryWriter(stream));stream.Position=0;Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;var client=new ScriptureArchiveEcho();client.SetDefaults();client.NPC.life=client.NPC.lifeMax;client.ReceiveExtraAI(new BinaryReader(stream));Check(client.NPC.defense==72&&Dust.Calls==dust+12,"Client receives shield duration and draws its activation");int count=Projectile.Spawns;for(int i=0;i<30;i++)client.PostAI();Check(client.NPC.defense==28&&Projectile.Spawns==count,"Client shield expires without attack execution");}
Console.WriteLine($"Enemy regression complete total: {checks} assertions.");

Main.netMode = NetmodeID.Server;
Main.dedServ = true;
var warnedEcho = new ScriptureArchiveEcho();
warnedEcho.SetDefaults();
warnedEcho.NPC.life = warnedEcho.NPC.lifeMax;
Main.player[0].Center = warnedEcho.NPC.Center + new Vector2(100, 0);
int echoShots = Projectile.Spawns;
for (int frame = 0; frame < 74; frame++) warnedEcho.PostAI();
warnedEcho.NPC.netUpdate = false;
warnedEcho.PostAI();
Check(warnedEcho.NPC.netUpdate && Projectile.Spawns == echoShots, "Archive echo synchronizes a warning thirty frames before release.");
using (var phase = new MemoryStream())
{
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) warnedEcho.SendExtraAI(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    var replica = new ScriptureArchiveEcho();
    replica.SetDefaults();
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    replica.ReceiveExtraAI(reader);
    int beforeWarningDust = Dust.Calls;
    replica.PostAI();
    Vector2 sideRay = Vector2.UnitX.RotatedBy(MathHelper.ToRadians(12f));
    Check(Dust.Calls == beforeWarningDust + 3 && Dust.LastPosition == replica.NPC.Center + sideRay * 56f
        && Projectile.Spawns == echoShots, "The receiving echo draws three synchronized firing directions without spawning bolts.");
}
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Main.player[0].Center = warnedEcho.NPC.Center - new Vector2(100, 0);
for (int frame = 0; frame < 29; frame++) warnedEcho.PostAI();
Check(Projectile.Spawns == echoShots, "A target changing sides cannot advance the volley.");
warnedEcho.PostAI();
Check(Projectile.Spawns == echoShots + 3
    && Projectile.LastVelocity == Vector2.UnitX.RotatedBy(MathHelper.ToRadians(12f)) * 6.5f,
    "The three-bolt fan uses the original warning direction even after the player changes sides.");

Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].dead=false;Main.player[0].Center=new(100,0);var hawk=new ThunderPatternHawk();hawk.SetDefaults();dust=Dust.Calls;
int hawkContactSlot = -1;
foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
{
    Main.netMode = mode;
    Collision.LineBlocked = true;
    Check(!hawk.CanHitPlayer(Main.player[0], ref hawkContactSlot) && hawkContactSlot == -1,
        "Hawk cannot apply contact damage through a wall in either network role.");
    Collision.LineBlocked = false;
    Check(hawk.CanHitPlayer(Main.player[0], ref hawkContactSlot) && hawkContactSlot == -1,
        "Hawk preserves ordinary unobstructed contact without changing the cooldown slot.");
}
Main.netMode = NetmodeID.Server;
hawk.NPC.localAI[0] = 139;
Collision.LineBlocked = true;
hawk.PostAI();
Check(hawk.NPC.localAI[0] == 0 && hawk.NPC.localAI[1] == 0 && hawk.NPC.velocity.X == 0 && !hawk.NPC.netUpdate,
    "A wall prevents a prepared hawk dive and resets its windup.");
Collision.LineBlocked = false;
var hawkObserver = new ThunderPatternHawk();
byte CopyHawkWarning()
{
    using var stream = new MemoryStream();
    hawk.SendExtraAI(new BinaryWriter(stream));
    stream.Position = 0;
    hawkObserver.ReceiveExtraAI(new BinaryReader(stream));
    return stream.ToArray()[0];
}
for (int frame = 0; frame < 109; frame++) hawk.PostAI();
Check(CopyHawkWarning() == 0 && !hawk.NPC.netUpdate, "Hawk does not warn before the final 30 frames.");
hawk.PostAI();
Check(CopyHawkWarning() == 30 && hawk.NPC.netUpdate, "Hawk starts a synchronized 30-frame warning.");
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
hawkObserver.PostAI();
Check(Dust.Calls == dust + 1 && hawkObserver.NPC.localAI[0] == 0 && hawkObserver.NPC.velocity.X == 0,
    "Observer renders the warning without starting a dive.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
hawk.NPC.netUpdate = false;
Collision.LineBlocked = true;
hawk.PostAI();
Check(CopyHawkWarning() == 0 && hawk.NPC.netUpdate && hawk.NPC.localAI[0] == 0,
    "A wall cancels the warning on the same observer.");
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
for (int frame = 0; frame < 5; frame++) hawkObserver.PostAI();
Check(Dust.Calls == dust + 1, "The cancelled warning stops rendering.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Collision.LineBlocked = false;
dust = Dust.Calls;
for (int frame = 0; frame < 139; frame++) hawk.PostAI();
Check(hawk.NPC.localAI[1] == 0 && CopyHawkWarning() == 1, "Hawk waits until its last warning frame before diving.");
Main.player[0].Center = new(-100, 0);
hawk.PostAI();
Main.player[0].Center = new(100, 0);
Check(hawk.NPC.velocity.X == 15 && hawk.NPC.localAI[1] == 1 && hawk.NPC.netUpdate && CopyHawkWarning() == 0,
    "Server launches along the locked warning even when the same target dodges to the other side.");
Main.netMode = NetmodeID.MultiplayerClient;
hawkObserver.NPC.velocity = new(-3, 2);
hawkObserver.PostAI();
Check(hawkObserver.NPC.velocity == new Vector2(15, 0) && hawkObserver.NPC.localAI[1] == 0,
    "A synchronized observer keeps the flight direction without starting an authoritative dive.");
hawkObserver.NPC.collideX = true;
hawkObserver.NPC.velocity = Vector2.Zero;
hawkObserver.PostAI();
Check(hawkObserver.NPC.velocity == Vector2.Zero, "Observer stops flight prediction after tile contact.");
Main.netMode = NetmodeID.Server;
for (int i = 0; i < 29; i++)
{
    hawk.NPC.velocity = new(-3, 2);
    hawk.PostAI();
    Check(hawk.NPC.velocity == new Vector2(15, 0), "Ordinary flight steering cannot bend the active dive.");
}
hawk.PostAI();
Check(Math.Abs(hawk.NPC.velocity.X-4.5f)<0.001f&&hawk.NPC.localAI[1]==0&&Dust.Calls==dust,"Server exits dive after 30 ticks without particles");
hawk.NPC.localAI[0] = 139;
hawk.PostAI();
Check(hawk.NPC.localAI[1] == 0, "A timer without a locked warning cannot start an untelegraphed dive.");
hawk.NPC.localAI[0] = 109;
for (int frame = 0; frame < 31; frame++) hawk.PostAI();
hawk.NPC.netUpdate = false;
Collision.LineBlocked = true;
hawk.PostAI();
Check(hawk.NPC.localAI[0] == 0 && hawk.NPC.localAI[1] == 0 && Math.Abs(hawk.NPC.velocity.X - 4.5f) < 0.001f
    && hawk.NPC.netUpdate, "A wall during a hawk dive brakes the attack and synchronizes its cancellation.");
hawk.NPC.netUpdate = false;
hawk.PostAI();
Check(Math.Abs(hawk.NPC.velocity.X - 4.5f) < 0.001f && !hawk.NPC.netUpdate, "Continued obstruction does not repeatedly apply dive braking.");
Collision.LineBlocked = false;
hawk.NPC.localAI[0] = 109;
for (int frame = 0; frame < 31; frame++) hawk.PostAI();
hawk.NPC.collideY = true;
hawk.PostAI();
Check(hawk.NPC.localAI[1] == 0 && Math.Abs(hawk.NPC.velocity.X - 4.5f) < 0.001f,
    "Authority terminates the locked dive at tile contact even with a visible target.");
hawk.NPC.collideY = false;
hawk.NPC.localAI[0]=109;for(int frame=0;frame<31;frame++)hawk.PostAI();Main.player[0].dead=true;hawk.NPC.netUpdate=false;hawk.PostAI();Check(hawk.NPC.localAI[0]==0&&hawk.NPC.localAI[1]==0&&hawk.NPC.netUpdate,"Losing target brakes and clears dive");
Main.player[0].dead = false;
Main.player[0].Center = new(100, 0);
Player previousHawkBystander = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, Center = new(-100, 0) };
hawk = new ThunderPatternHawk();
hawk.SetDefaults();
for (int frame = 0; frame < 139; frame++) hawk.PostAI();
Check(CopyHawkWarning() == 1, "Hawk is ready to dive on the original target.");
hawk.NPC.target = 1;
hawk.NPC.netUpdate = false;
hawk.PostAI();
Check(hawk.NPC.localAI[0] == 0 && hawk.NPC.localAI[1] == 0 && CopyHawkWarning() == 0 && hawk.NPC.netUpdate,
    "Switching to another living player cancels and synchronizes the old hawk warning.");
for (int frame = 0; frame < 110; frame++) hawk.PostAI();
Check(CopyHawkWarning() == 30 && hawk.NPC.localAI[1] == 0, "Replacement target gets a new full 30-frame warning.");
for (int frame = 0; frame < 30; frame++) hawk.PostAI();
Check(hawk.NPC.localAI[1] == 1 && hawk.NPC.velocity.X == -15, "New warning ends in a dive toward the replacement.");
Main.player[1] = previousHawkBystander;
Main.player[0].dead = true;
Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;hawk.NPC.velocity=new(15,0);hawk.NPC.localAI[0]=139;hawk.NPC.netUpdate=false;hawk.PostAI();Check(hawk.NPC.localAI[0]==139&&hawk.NPC.velocity.X==15&&!hawk.NPC.netUpdate&&Dust.Calls==dust+1,"Client only renders trail and cannot transition dive");
Console.WriteLine($"Enemy regression final count: {checks} assertions.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(500,0);var eclipse=new StarEclipsedCultivator();eclipse.SetDefaults();eclipse.NPC.life=1;beforeSpawns=Projectile.Spawns;
eclipse.NPC.damage = 150;
for(int i=0;i<181;i++)eclipse.PostAI();Check(eclipse.NPC.velocity.X==0&&Projectile.Spawns==beforeSpawns+1,"No early retreat; server fires at 135 ticks");eclipse.NPC.netUpdate=false;eclipse.PostAI();Check(eclipse.NPC.velocity.X==-6&&eclipse.NPC.localAI[1]==0&&eclipse.NPC.netUpdate,"Low-life retreat after 182 ticks marks movement sync");
Check(Projectile.LastDamage == 16 && eclipse.NPC.damage == 150, "StarEclipsedCultivator keeps baseline launch damage when contact damage is scaled.");
eclipse.NPC.localAI[1]=100;eclipse.NPC.life=eclipse.NPC.lifeMax;eclipse.PostAI();Check(eclipse.NPC.localAI[1]==0,"Leaving low-life state resets retreat buildup");
eclipse.NPC.localAI[0]=100;eclipse.NPC.localAI[1]=100;Main.player[0].dead=true;eclipse.PostAI();Check(eclipse.NPC.localAI[0]==0&&eclipse.NPC.localAI[1]==0,"No living target clears timers");
Main.netMode=NetmodeID.MultiplayerClient;eclipse.NPC.localAI[0]=134;eclipse.NPC.localAI[1]=181;eclipse.NPC.life=1;float vx=eclipse.NPC.velocity.X;int projectiles=Projectile.Spawns;eclipse.PostAI();Check(eclipse.NPC.velocity.X==vx&&eclipse.NPC.localAI[0]==134&&eclipse.NPC.localAI[1]==181&&Projectile.Spawns==projectiles,"Client never executes retreat or shot timers");
Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(100,0);eclipse.NPC.life=eclipse.NPC.lifeMax;eclipse.NPC.localAI[0]=30;eclipse.NPC.netUpdate=false;eclipse.PostAI();Check(eclipse.NPC.velocity.X<vx&&eclipse.NPC.netUpdate,"Server proximity avoidance periodically synchronizes movement");
Main.player[0].Center = new(500, 0);
eclipse.NPC.localAI[0] = 104;
eclipse.NPC.netUpdate = false;
eclipse.PostAI();
Check(eclipse.NPC.netUpdate, "The firing warning requests sync when thirty ticks remain.");
var eclipseObserver = new StarEclipsedCultivator();
void CopyEclipseWarning()
{
    using var phase = new MemoryStream();
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) eclipse.SendExtraAI(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    eclipseObserver.ReceiveExtraAI(reader);
}
CopyEclipseWarning();
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
int eclipseDust = Dust.Calls;
eclipseObserver.PostAI();
Check(Dust.Calls == eclipseDust + 6, "The observer renders six markers for the synchronized firing warning.");
CopyEclipseWarning();
Collision.LineBlocked = true;
eclipseObserver.PostAI();
Check(Dust.Calls == eclipseDust + 6, "A wall before the warning lane suppresses its particles.");
Collision.LineBlocked = false;
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
eclipse.NPC.localAI[0] = 134;
eclipse.NPC.netUpdate = false;
Collision.LineBlocked = true;
beforeSpawns = Projectile.Spawns;
eclipse.PostAI();
Check(eclipse.NPC.localAI[0] == 0 && Projectile.Spawns == beforeSpawns && eclipse.NPC.netUpdate,
    "An obstructed target cancels the nearly completed Star Eclipsed Cultivator shot.");
CopyEclipseWarning();
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
for (int frame = 0; frame < 30; frame++) eclipseObserver.PostAI();
Check(Dust.Calls == eclipseDust + 6 && Projectile.Spawns == beforeSpawns,
    "The receiving client stops rendering a cancelled firing warning and never creates a bolt.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Collision.LineBlocked = false;
for (int frame = 0; frame < 134; frame++) eclipse.PostAI();
Check(Projectile.Spawns == beforeSpawns, "Restoring sight requires a fresh full shot windup.");
eclipse.PostAI();
Check(Projectile.Spawns == beforeSpawns + 1, "The cultivator fires on the normal frame once the target remains visible.");
Main.player[0].Center = eclipse.NPC.Center + new Vector2(720, 0);
eclipse.NPC.life = 1;
for (int frame = 0; frame < 134; frame++) eclipse.PostAI();
eclipse.NPC.localAI[1] = 181;
eclipse.NPC.netUpdate = false;
var eclipseVelocity = eclipse.NPC.velocity;
Main.player[0].Center = eclipse.NPC.Center + new Vector2(721, 0);
eclipse.PostAI();
Check(eclipse.NPC.localAI[0] == 0 && eclipse.NPC.localAI[1] == 0 && eclipse.NPC.velocity == eclipseVelocity
    && eclipse.NPC.netUpdate && Projectile.Spawns == beforeSpawns + 1,
    "Stepping just outside 720 pixels cancels the synchronized shot and the almost-ready retreat.");
Main.player[0].Center = eclipse.NPC.Center + new Vector2(720, 0);
for (int frame = 0; frame < 134; frame++) eclipse.PostAI();
Check(Projectile.Spawns == beforeSpawns + 1 && eclipse.NPC.localAI[1] == 134,
    "Returning to the range boundary starts both actions from the beginning.");
eclipse.PostAI();
Check(Projectile.Spawns == beforeSpawns + 2 && eclipse.NPC.localAI[1] == 135,
    "A target at exactly 720 pixels can be fired at after a complete warning.");
eclipse.NPC.localAI[1] = 181;
Collision.LineBlocked = true;
eclipse.PostAI();
Check(eclipse.NPC.localAI[1] == 0 && eclipse.NPC.velocity == eclipseVelocity,
    "Breaking line of sight cancels a pending low-life retreat.");
Collision.LineBlocked = false;
Main.player[0].Center = new(500, 0);
eclipse.NPC.life = eclipse.NPC.lifeMax;
beforeSpawns = Projectile.Spawns - 1;
for (int frame = 0; frame < 134; frame++) eclipse.PostAI();
Player previousEclipseTarget = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, Center = new(-500, 0) };
eclipse.NPC.target = 1;
eclipse.NPC.life = 1;
eclipse.NPC.localAI[1] = 181;
eclipse.NPC.velocity = new(0, 0);
eclipse.NPC.netUpdate = false;
eclipse.PostAI();
Check(eclipse.NPC.localAI[0] == 1 && eclipse.NPC.localAI[1] == 1 && eclipse.NPC.velocity.X == 0
    && Projectile.Spawns == beforeSpawns + 1 && eclipse.NPC.netUpdate,
    "Switching living players cancels both prepared actions and synchronizes warning cancellation.");
for (int frame = 0; frame < 134; frame++) eclipse.PostAI();
Check(Projectile.Spawns == beforeSpawns + 2 && eclipse.NPC.localAI[1] == 135 && eclipse.NPC.velocity.X == 0,
    "Replacement target has a fresh shot interval independently of the longer retreat timer.");
for (int frame = 0; frame < 47; frame++) eclipse.PostAI();
Check(eclipse.NPC.localAI[1] == 0 && eclipse.NPC.velocity.X == 6, "A fresh low-life retreat moves away from the replacement.");
Main.player[1] = previousEclipseTarget;

var aimedEclipse = new StarEclipsedCultivator();
aimedEclipse.SetDefaults();
aimedEclipse.NPC.life = aimedEclipse.NPC.lifeMax;
Main.player[0].Center = aimedEclipse.NPC.Center + new Vector2(500, 0);
int aimedShots = Projectile.Spawns;
for (int frame = 0; frame < 105; frame++) aimedEclipse.PostAI();
using var aimPacket = new MemoryStream();
using (var aimWriter = new BinaryWriter(aimPacket, System.Text.Encoding.UTF8, true)) aimedEclipse.SendExtraAI(aimWriter);
aimPacket.Position = 0;
using (var aimReader = new BinaryReader(aimPacket, System.Text.Encoding.UTF8, true)) eclipseObserver.ReceiveExtraAI(aimReader);
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
eclipseObserver.PostAI();
Check(Dust.LastPosition == eclipseObserver.NPC.Center + new Vector2(216, 0),
    "The receiving client draws the warning lane in the server's locked direction.");
aimPacket.Position = 0;
using (var aimReader = new BinaryReader(aimPacket, System.Text.Encoding.UTF8, true)) eclipseObserver.ReceiveExtraAI(aimReader);
Collision.ClearLineDistance = 100f;
int dustBeforePartialWall = Dust.Calls;
eclipseObserver.PostAI();
Check(Dust.Calls == dustBeforePartialWall + 2 && Dust.LastPosition == eclipseObserver.NPC.Center + new Vector2(72, 0),
    "The warning keeps visible markers and stops at the first marker blocked by a wall.");
Collision.ClearLineDistance = float.PositiveInfinity;

Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Main.player[0].Center = aimedEclipse.NPC.Center + new Vector2(0, 500);
for (int frame = 0; frame < 29; frame++) aimedEclipse.PostAI();
Check(Projectile.Spawns == aimedShots, "Changing position during the warning does not release an early shot.");
aimedEclipse.PostAI();
Check(Projectile.Spawns == aimedShots + 1 && Projectile.LastVelocity == new Vector2(7.5f, 0),
    "The shot follows the warned direction after the target moves perpendicular to it.");
for (int frame = 0; frame < 135; frame++) aimedEclipse.PostAI();
Check(Projectile.Spawns == aimedShots + 2 && Projectile.LastVelocity == new Vector2(0, 7.5f),
    "The next warning acquires the target's new direction.");

using var malformedAim = new MemoryStream();
using (var badWriter = new BinaryWriter(malformedAim, System.Text.Encoding.UTF8, true))
{
    badWriter.Write((byte)20);
    badWriter.Write(float.NaN);
    badWriter.Write(0f);
}
malformedAim.Position = 0;
using (var badReader = new BinaryReader(malformedAim)) eclipseObserver.ReceiveExtraAI(badReader);
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
int dustBeforeMalformedAim = Dust.Calls;
eclipseObserver.PostAI();
Check(Dust.Calls == dustBeforeMalformedAim, "A non-finite synchronized warning direction does not create particles.");
Console.WriteLine($"Enemy regression count: {checks} assertions.");

Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].dead=false;Main.player[0].Center=new(100,0);var larva=new StarAbyssLarva();larva.SetDefaults();
larva.NPC.localAI[0] = 89;
Collision.LineBlocked = true;
larva.PostAI();
Check(larva.NPC.localAI[0] == 0 && larva.NPC.localAI[1] == 0, "A solid obstruction clears nearly complete larva windup.");
Collision.LineBlocked = false;
Main.player[0].Center = new(260, 0);
larva.PostAI();
Check(larva.NPC.localAI[0] == 0, "The larva does not build windup at the outer range boundary.");
Main.player[0].Center = new(100, 0);
larva.NPC.netUpdate = false;
for (int frame = 0; frame < 65; frame++) larva.PostAI();
Check(larva.NPC.netUpdate && larva.NPC.localAI[1] == 0, "The larva requests sync when the warning interval begins.");
var larvaObserver = new StarAbyssLarva();
larvaObserver.SetDefaults();
void CopyLarvaWarning()
{
    using var phase = new MemoryStream();
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) larva.SendExtraAI(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    larvaObserver.ReceiveExtraAI(reader);
}
CopyLarvaWarning();
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
int larvaDust = Dust.Calls;
larvaObserver.PostAI();
Check(Dust.Calls == larvaDust + 1 && larvaObserver.NPC.localAI[1] == 0
    && Dust.LastPosition == larvaObserver.NPC.Center + new Vector2(36, 0),
    "A receiving client renders the synchronized leap direction without launching the attack.");
CopyLarvaWarning();
using (var invalidLarvaWarning = new MemoryStream())
{
    using (var writer = new BinaryWriter(invalidLarvaWarning, System.Text.Encoding.UTF8, true))
    {
        writer.Write((byte)25);
        writer.Write(float.NaN);
        writer.Write(0f);
    }
    invalidLarvaWarning.Position = 0;
    using var reader = new BinaryReader(invalidLarvaWarning);
    larvaObserver.ReceiveExtraAI(reader);
}
larvaObserver.PostAI();
Check(Dust.Calls == larvaDust + 1, "Malformed synchronized direction clears a stale warning.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Collision.LineBlocked = true;
larva.NPC.netUpdate = false;
larva.PostAI();
Check(larva.NPC.netUpdate && larva.NPC.localAI[0] == 0, "Obstruction cancels and synchronizes the active warning.");
CopyLarvaWarning();
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
for (int frame = 0; frame < 25; frame++) larvaObserver.PostAI();
Check(Dust.Calls == larvaDust + 1, "A cancelled warning stops rendering on the receiver.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Collision.LineBlocked = false;
for (int frame = 0; frame < 89; frame++) larva.PostAI();
Check(larva.NPC.localAI[0] == 89 && larva.NPC.localAI[1] == 0, "The larva restarts its full windup after regain of sight.");
Main.player[0].Center = new(-100, 0);
larva.PostAI();
Check(larva.NPC.velocity == new Vector2(8, -4) && larva.NPC.localAI[1] == 90,
    "The larva launches in the warned direction even when the target crosses behind it.");
var repeatLarva = new StarAbyssLarva();
repeatLarva.SetDefaults();
repeatLarva.NPC.localAI[0] = 89;
repeatLarva.PostAI();
Check(repeatLarva.NPC.velocity == Vector2.Zero && repeatLarva.NPC.localAI[0] == 0,
    "A complete buildup without a warning does not launch.");
for (int frame = 0; frame < 90; frame++) repeatLarva.PostAI();
Check(repeatLarva.NPC.velocity == new Vector2(-8, -4), "A fresh warning acquires the new direction.");
Main.player[0].Center = new(100, 0);
for (int frame = 1; frame <= 90; frame++)
{
    repeatLarva.PostAI();
    using var packet = new MemoryStream();
    using (var writer = new BinaryWriter(packet, System.Text.Encoding.UTF8, true))
        repeatLarva.SendExtraAI(writer);
    int expected = frame < 66 ? 0 : 91 - frame;
    Check(packet.GetBuffer()[0] == expected,
        $"Repeated leap warning matches the time until launch on recovery frame {frame}.");
}
Check(repeatLarva.NPC.localAI[1] == 0 && repeatLarva.NPC.velocity == new Vector2(-8, -4),
    "The last recovery frame does not launch a second leap.");
repeatLarva.PostAI();
Check(repeatLarva.NPC.velocity == new Vector2(8, -4) && repeatLarva.NPC.localAI[1] == 90,
    "The next leap uses the direction acquired during its own warning.");
Main.player[0].Center=new(30,0);Main.player[0].velocity=new(10,0);int buffs=Main.player[0].Buffs;larva.PostAI();Check(Main.player[0].Buffs==buffs+1&&Main.player[0].velocity.X==10,"Larva slow uses native buff rather than player velocity mutation");Main.player[0].Center=new(40,0);larva.PostAI();Check(Main.player[0].Buffs==buffs+1,"Slow excludes 40px boundary");
Main.player[0].Center = new(32, 0);
Collision.LineBlocked = true;
larva.PostAI();
Check(Main.player[0].Buffs == buffs + 1, "Larva slow does not cross an obstruction within range.");
Collision.LineBlocked = false;
Main.player[0].dead=true;larva.PostAI();Check(larva.NPC.localAI[0]==0&&larva.NPC.localAI[1]==0,"Missing target clears larva attack phase");Main.netMode=NetmodeID.MultiplayerClient;larva.NPC.localAI[0]=89;larva.PostAI();Check(larva.NPC.localAI[0]==89&&Main.player[0].Buffs==buffs+1,"Client cannot leap or apply slow");
Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(100,0);var moon=new MoonboneCultivator();moon.SetDefaults();projectiles=Projectile.Spawns;
var moonObserver = new MoonboneCultivator();
byte CopyMoonWarning()
{
    using var stream = new MemoryStream();
    moon.SendExtraAI(new BinaryWriter(stream));
    stream.Position = 0;
    moonObserver.ReceiveExtraAI(new BinaryReader(stream));
    return stream.ToArray()[0];
}
moon.NPC.localAI[0] = 43;
moon.PostAI();
Check(CopyMoonWarning() == 0 && !moon.NPC.netUpdate, "Moonbone warning waits until 25 frames remain.");
moon.PostAI();
Check(CopyMoonWarning() == 25 && moon.NPC.netUpdate, "Moonbone sends a 25-frame combo warning.");
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
int moonWarningDust = Dust.Calls;
moonObserver.PostAI();
Check(Dust.Calls == moonWarningDust + 1 && Dust.LastPosition == moonObserver.NPC.Center + new Vector2(36, 0)
    && Projectile.Spawns == projectiles && moonObserver.NPC.velocity.X == 0,
    "Moonbone replica draws the synchronized direction without executing either attack.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Lighting.Calls = 0;
moon.NPC.netUpdate = false;
moon.NPC.localAI[0] = 69;
Collision.LineBlocked = true;
moon.PostAI();
Check(moon.NPC.localAI[0] == 0 && Projectile.Spawns == projectiles && moon.NPC.velocity.X == 0,
    "Blocked sight prevents both the Moonbone Cultivator shot and its dash.");
Check(CopyMoonWarning() == 0 && moon.NPC.netUpdate, "A wall clears the warning on the same Moonbone replica.");
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
for (int i = 0; i < 5; i++) moonObserver.PostAI();
Check(Dust.Calls == moonWarningDust + 1, "Cancelled Moonbone warning stops emitting particles.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Lighting.Calls = 0;
Collision.LineBlocked = false;
moon.NPC.damage = 480;
for(int i=0;i<69;i++)moon.PostAI();Check(Projectile.Spawns==projectiles,"Moon attack waits full interval after sight returns");moon.PostAI();Check(Projectile.Spawns==projectiles+1&&moon.NPC.velocity.X==12&&moon.NPC.netUpdate&&Lighting.Calls==0,"Server moon attack shoots and dashes without lighting");Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;moon.NPC.localAI[0]=69;moon.NPC.velocity=new(0,0);moon.PostAI();Check(moon.NPC.velocity.X==0&&moon.NPC.localAI[0]==69&&Lighting.Calls==1,"Client draws moon light without attack transition");
Check(Projectile.LastDamage == 80 && moon.NPC.damage == 480, "MoonboneCultivator keeps baseline launch damage when contact damage is scaled.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
moon.NPC.localAI[0] = 69;
moon.PostAI();
Check(Projectile.Spawns == projectiles + 1, "Moonbone cannot release a combo without a warning.");
for (int frame = 0; frame < 45; frame++) moon.PostAI();
Main.player[0].Center = new(0, 100);
Main.player[0].velocity = new(-10, 0);
for (int frame = 0; frame < 24; frame++) moon.PostAI();
Check(Projectile.Spawns == projectiles + 1, "Moonbone waits for the complete warning after the target sidesteps.");
moon.PostAI();
Check(Projectile.Spawns == projectiles + 2 && Projectile.LastVelocity == new Vector2(9, 0)
    && moon.NPC.velocity == new Vector2(12, 0), "Moonbone bolt and dash keep the warned direction after a sidestep.");
Main.player[0].velocity = Vector2.Zero;
Main.player[0].Center = moon.NPC.Center + new Vector2(640f, 0f);
for (int frame = 0; frame < 45; frame++) moon.PostAI();
Check(CopyMoonWarning() == 25, "Moonbone warns at the inclusive attack range boundary.");
Main.player[0].Center += new Vector2(1f, 0f);
moon.NPC.netUpdate = false;
moon.PostAI();
Check(CopyMoonWarning() == 0 && moon.NPC.localAI[0] == 0 && moon.NPC.netUpdate,
    "Leaving attack range cancels and synchronizes the active warning.");
for (int frame = 0; frame < 70; frame++) moon.PostAI();
Check(Projectile.Spawns == projectiles + 2 && moon.NPC.localAI[0] == 0,
    "A distant visible target cannot accumulate Moonbone combo buildup.");
Main.player[0].Center = moon.NPC.Center + new Vector2(-100f, 0f);
for (int frame = 0; frame < 69; frame++) moon.PostAI();
Check(CopyMoonWarning() == 1 && Projectile.Spawns == projectiles + 2,
    "Reentry requires the full buildup and warning before Moonbone can attack.");
moon.PostAI();
Check(Projectile.Spawns == projectiles + 3 && Projectile.LastVelocity == new Vector2(-9, 0)
    && moon.NPC.velocity == new Vector2(-12, 0), "Reentry acquires a fresh attack direction.");
Console.WriteLine($"Enemy behavior assertions: {checks}.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(100,0);var guard=new HeavenTabletGuard();guard.SetDefaults();for(int i=0;i<160;i++)guard.PostAI();Check(guard.NPC.localAI[1]==180&&guard.NPC.defense==82&&guard.NPC.netUpdate,"Guard begins synchronized push after 160 ticks");projectiles=Projectile.Spawns;for(int i=0;i<180;i++)guard.PostAI();Check(Projectile.Spawns==projectiles+4&&guard.NPC.defense==54&&guard.NPC.localAI[1]==0,"Push fires four pulses and restores moving defense immediately");
guard.NPC.localAI[1]=100;guard.NPC.defense=82;Main.player[0].dead=true;guard.PostAI();Check(guard.NPC.localAI[1]==0&&guard.NPC.localAI[0]==0&&guard.NPC.defense==54,"No target clears guarded state");
Main.player[0].dead = false;
Main.player[0].Center = new(30, 0);
Main.player[0].velocity = new(0, 0);
guard.NPC.damage = 276;
guard.NPC.localAI[1] = 136;
projectiles = Projectile.Spawns;
HeavenTabletGuardPush.Sent.Clear();
Collision.LineBlocked = true;
guard.PostAI();
Check(Projectile.Spawns == projectiles && Main.player[0].velocity.X == 0 && guard.NPC.localAI[1] == 135 && guard.NPC.defense == 82
    && HeavenTabletGuardPush.Sent.Count == 0,
    "A wall blocks the guard's scheduled pulse and close push while its guarded advance continues.");
Collision.LineBlocked = false;
Main.player[0].Center = new(100, 0);
guard.PostAI();
Check(Projectile.Spawns == projectiles, "The guard does not replay a skipped pulse when sight returns.");
for (int frame = 0; frame < 44; frame++) guard.PostAI();
Check(Projectile.Spawns == projectiles + 1 && guard.NPC.localAI[1] == 90, "The next scheduled visible guard pulse fires.");
Check(Projectile.LastDamage == 30 && guard.NPC.damage == 276, "HeavenTabletGuard keeps baseline launch damage when contact damage is scaled.");
Main.player[0].dead=false;Main.player[0].Center=new(30,0);guard.NPC.localAI[1]=100;Main.player[0].velocity=new(0,0);guard.PostAI();Check(guard.NPC.localAI[1]==0&&guard.NPC.defense==54&&Main.player[0].velocity.X==2,"Close contact ends push in server simulation");
Check(HeavenTabletGuardPush.Sent.Single().Target == Main.player[0] && HeavenTabletGuardPush.Sent.Single().Impulse.X == 2,
    "Guard sends the same displacement impulse to the targeted player only.");
guard.PostAI();
Check(HeavenTabletGuardPush.Sent.Count == 1, "Finished push does not send another impulse on the next tick.");
Main.netMode = 0;
guard.NPC.localAI[1] = 100;
Main.player[0].Center = new(-30, 0);
guard.PostAI();
Check(Main.player[0].velocity.X == 0 && HeavenTabletGuardPush.Sent.Count == 1,
    "Single player keeps the normal push in either direction without emitting packets.");
Main.netMode = NetmodeID.Server;
Main.player[0].Center = new(100, 0);
var previousGuardBystander = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, active = true, Center = new(30, 0) };
guard = new HeavenTabletGuard();
guard.SetDefaults();
guard.NPC.velocity = new(1, 0);
guard.NPC.target = 0;
for (int tick = 0; tick < 160; tick++) guard.PostAI();
Check(guard.NPC.localAI[1] == 180, "Guard starts a new advance against the original target.");
Main.player[0].dead = true;
guard.NPC.netUpdate = false;
guard.PostAI();
Check(guard.NPC.target == 1 && guard.NPC.localAI[1] == 0 && guard.NPC.localAI[0] == 0
    && guard.NPC.defense == 54 && guard.NPC.netUpdate && Main.player[1].velocity.X == 0 && HeavenTabletGuardPush.Sent.Count == 1,
    "Retargeting after death cancels the previous advance without transferring its push.");
for (int tick = 0; tick < 159; tick++) guard.PostAI();
Check(guard.NPC.localAI[1] == 0 && HeavenTabletGuardPush.Sent.Count == 1, "Replacement target gets a full advance buildup.");
guard.PostAI();
guard.PostAI();
Check(Main.player[1].velocity.X == 2 && HeavenTabletGuardPush.Sent.Last().Target == Main.player[1]
    && HeavenTabletGuardPush.Sent.Count == 2, "A fresh advance may push the replacement target.");
Main.player[0].dead = false;
Main.player[1] = previousGuardBystander;
using(var stream=new MemoryStream()){guard.NPC.localAI[1]=180;guard.NPC.defense=82;guard.SendExtraAI(new BinaryWriter(stream));stream.Position=0;Main.netMode=NetmodeID.MultiplayerClient;var replica=new HeavenTabletGuard();replica.ReceiveExtraAI(new BinaryReader(stream));int before=Projectile.Spawns;replica.PostAI();Check(replica.NPC.localAI[1]==180&&replica.NPC.defense==82&&Projectile.Spawns==before,"Client receives defense and cannot independently execute push");}
Console.WriteLine($"Enemy assertions total: {checks}.");

Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Main.player[0].dead = false;
Main.player[0].Center = new(100, 0);
var pausedHawk = new ThunderPatternHawk();
pausedHawk.SetDefaults();
var tideHawk = pausedHawk.NPC.GetGlobalNPC<SpiritTideEnemies>();
void CheckInterruptedReplica(bool diving)
{
    using var snapshot = new MemoryStream();
    pausedHawk.SendExtraAI(new BinaryWriter(snapshot));
    snapshot.Position = 0;
    var replica = new ThunderPatternHawk();
    replica.SetDefaults();
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    replica.ReceiveExtraAI(new BinaryReader(snapshot));
    replica.NPC.velocity = pausedHawk.NPC.velocity;
    replica.NPC.netUpdate = false;
    var tide = replica.NPC.GetGlobalNPC<SpiritTideEnemies>();
    tide.CanAttack = false;
    int beforeTrail = Dust.Calls;
    replica.PostAI();
    using var idle = new MemoryStream();
    replica.SendExtraAI(new BinaryWriter(idle));
    Check(idle.ToArray().SequenceEqual(new byte[] { 0, 0 }) && Dust.Calls == beforeTrail && !replica.NPC.netUpdate,
        $"Client clears stale tide prediction before cancellation arrives, diving={diving}");
    float speed = replica.NPC.velocity.LengthSquared();
    Check(!diving || (speed > 20 && speed < 21), "Client brakes the interrupted dive once.");
    replica.PostAI();
    tide.CanAttack = true;
    replica.PostAI();
    Check(replica.NPC.velocity.LengthSquared() == speed, "No repeated braking or stale launch on resume.");
    Main.netMode = NetmodeID.Server;
    Main.dedServ = true;
}
for (int tick = 0; tick < 110; tick++) pausedHawk.PostAI();
CheckInterruptedReplica(false);
for (int tick = 110; tick < 139; tick++) pausedHawk.PostAI();
tideHawk.CanAttack = false;
pausedHawk.NPC.netUpdate = false;
pausedHawk.PostAI();
using (var cancel = new MemoryStream())
{
    pausedHawk.SendExtraAI(new BinaryWriter(cancel));
    Check(cancel.ToArray().SequenceEqual(new byte[] { 0, 0 }) && pausedHawk.NPC.netUpdate,
        "Tide pause cancels locked warning and sends an idle flight snapshot.");
}
tideHawk.CanAttack = true;
for (int tick = 0; tick < 139; tick++) pausedHawk.PostAI();
Check(pausedHawk.NPC.localAI[1] == 0, "Resumed hawk waits through the new warning.");
pausedHawk.PostAI();
Check(pausedHawk.NPC.localAI[1] == 1, "Resumed hawk dives after 140 ticks.");
CheckInterruptedReplica(true);
tideHawk.CanAttack = false;
pausedHawk.NPC.netUpdate = false;
pausedHawk.PostAI();
Check(pausedHawk.NPC.localAI[1] == 0 && pausedHawk.NPC.netUpdate && pausedHawk.NPC.velocity.LengthSquared() < 21,
    "A pause brakes an active dive and synchronizes the cancellation.");
var worm = new ShatteredJadeWorm();
worm.SetDefaults();
dust = Dust.Calls;
worm.NPC.ai[0] = 119;
Collision.LineBlocked = true;
worm.AI();
Check(worm.NPC.ai[0] == 0 && worm.NPC.velocity.X > 0 && worm.NPC.velocity.X < 3
    && worm.NPC.velocity.Y == 0 && worm.NPC.netUpdate, "A wall cancels a prepared worm dash while pursuit continues.");
worm.NPC.netUpdate = false;
worm.AI();
Check(worm.NPC.ai[0] == 0 && !worm.NPC.netUpdate, "A persistent wall does not queue repeated cancellation updates.");
using (var packet = new MemoryStream())
{
    worm.SendExtraAI(new BinaryWriter(packet));
    Check(packet.ToArray().SequenceEqual(new byte[] { 0, 0 }), "A cancelled dash emits no dash particle event.");
}
Collision.LineBlocked = false;
for (int frame = 0; frame < 119; frame++) worm.AI();
Check(worm.NPC.ai[0] == 119 && worm.NPC.velocity.X < 3, "Worm chases for a full fresh windup after sight returns.");
Check(worm.DashWarningTicks == 1 && worm.DashSequence == 0,
    "A warned worm still has its first release pending on frame 119.");
int wormCooldown = -1;
Check(!worm.CanHitPlayer(Main.player[0], ref wormCooldown), "Worm contact is disabled on the final warning frame.");
Vector2 originalWormTarget = Main.player[0].Center;
Main.player[0].Center = worm.NPC.Center - new Vector2(100, 0);
worm.AI();
Main.player[0].Center = originalWormTarget;
Check(worm.NPC.ai[0] == 0 && worm.NPC.velocity.X == 9 && worm.NPC.velocity.Y == -2 && Dust.Calls == dust,
    "Server dash triggers without particles on frame 120.");
Check(worm.CanHitPlayer(Main.player[0], ref wormCooldown), "Worm contact resumes when the dash releases.");
Check(worm.DashWarningTicks == 0 && worm.DashSequence == 1,
    "Releasing the worm dash clears the warning and advances the synchronized sequence once.");
var walledWorm = new ShatteredJadeWorm();
walledWorm.SetDefaults();
for (int frame = 0; frame < 105; frame++) walledWorm.AI();
Check(walledWorm.DashWarningTicks == 15, "The worm has a visible warning before a new obstruction.");
Collision.LineBlocked = true;
for (int frame = 0; frame < 35; frame++) walledWorm.AI();
Check(walledWorm.DashWarningTicks == 0 && walledWorm.DashSequence == 0 && walledWorm.NPC.ai[0] == 0,
    "The obstruction cancels the real warning and prevents release through the original deadline.");
Collision.LineBlocked = false;
for (int frame = 0; frame < 94; frame++) walledWorm.AI();
Check(walledWorm.DashWarningTicks == 0 && walledWorm.DashSequence == 0,
    "Restoring sight requires a fresh charge before the warning.");
walledWorm.AI();
Check(walledWorm.DashWarningTicks == 25 && walledWorm.DashSequence == 0,
    "The fresh warning begins on the ninety-fifth visible update.");
for (int frame = 0; frame < 25; frame++) walledWorm.AI();
Check(walledWorm.DashSequence == 1 && walledWorm.DashWarningTicks == 0,
    "Only the fresh warning releases a synchronized dash.");
var retargetedWorm = new ShatteredJadeWorm();
retargetedWorm.SetDefaults();
Player originalSecondWormPlayer = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, active = true, Center = retargetedWorm.NPC.Center - Vector2.UnitX * 100 };
for (int frame = 0; frame < 110; frame++) retargetedWorm.AI();
Check(retargetedWorm.DashWarningTicks == 10 && retargetedWorm.DashSequence == 0,
    "The worm has committed to a warning before its target changes.");
retargetedWorm.NPC.target = 1;
retargetedWorm.AI();
Check(retargetedWorm.DashWarningTicks == 0 && retargetedWorm.DashSequence == 0 && retargetedWorm.NPC.ai[0] == 1,
    "Changing worm targets cancels the previous warning and begins the new charge.");
for (int frame = 1; frame < 94; frame++) retargetedWorm.AI();
Check(retargetedWorm.DashWarningTicks == 0 && retargetedWorm.DashSequence == 0,
    "The second player gets the full interval before the new warning.");
retargetedWorm.AI();
Check(retargetedWorm.DashWarningTicks == 25 && retargetedWorm.DashSequence == 0,
    "The new worm warning begins at the full duration for the second player.");
for (int frame = 0; frame < 25; frame++) retargetedWorm.AI();
Check(retargetedWorm.DashSequence == 1 && retargetedWorm.NPC.velocity.X < -8f,
    "The worm releases a single dash towards the second player.");
Main.player[1] = originalSecondWormPlayer;
using(var stream=new MemoryStream()){worm.SendExtraAI(new BinaryWriter(stream));stream.Position=0;Main.netMode=NetmodeID.MultiplayerClient;Main.dedServ=false;var replica=new ShatteredJadeWorm();replica.NPC.velocity=new(9,-2);replica.ReceiveExtraAI(new BinaryReader(stream));Check(Dust.Calls==dust+4,"Client draws synchronized dash event");stream.Position=0;replica.ReceiveExtraAI(new BinaryReader(stream));Check(Dust.Calls==dust+4,"Duplicate state packet does not replay dash particles");replica.NPC.ai[0]=119;replica.AI();Check(replica.NPC.ai[0]==119&&replica.NPC.velocity.X==9,"Client never advances dash or writes velocity");}
Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0].dead=true;worm.NPC.ai[0]=119;worm.AI();Check(worm.NPC.ai[0]==0&&worm.NPC.velocity.X==0&&worm.NPC.netUpdate,"No target stops horizontal attack and clears timer");
Main.player[0].dead = false;
Main.player[0].Center = worm.NPC.Center + new Vector2(100, 0);
for (int frame = 0; frame < 95; frame++) worm.AI();
using (var phase = new MemoryStream())
{
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) worm.SendExtraAI(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    var replica = new ShatteredJadeWorm();
    replica.ReceiveExtraAI(reader);
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    int priorDust = Dust.Calls;
    replica.AI();
    Vector2 indicated = new Vector2(9, -2).SafeNormalize(Vector2.UnitX);
    Check(phase.GetBuffer()[1] == 25 && Dust.Calls == priorDust + 1
        && Dust.LastPosition == replica.NPC.Center + indicated * 36f && replica.NPC.velocity == Vector2.Zero,
        "The worm replica telegraphs the real upward dash angle without moving.");
    for (int frame = 0; frame < 30; frame++) replica.AI();
    Check(!replica.CanHitPlayer(Main.player[0], ref wormCooldown),
        "An elapsed client countdown does not restore worm contact early.");
    using var cleared = new BinaryReader(new MemoryStream(new byte[] { phase.GetBuffer()[0], 0 }));
    replica.ReceiveExtraAI(cleared);
    Check(replica.CanHitPlayer(Main.player[0], ref wormCooldown),
        "The authority's cleared warning restores contact without replaying a dash effect.");
}
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
Console.WriteLine($"Enemy assertions: {checks}.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(100,0);var iron=new IronShardSpirit();iron.SetDefaults();iron.NPC.type=10;Main.npc=[iron.NPC];for(int i=0;i<74;i++)iron.PostAI();Check(iron.NPC.localAI[0]==74&&iron.NPC.velocity.X==0,"Iron spirit waits 75 ticks");iron.PostAI();Check(iron.NPC.velocity.X==11&&iron.NPC.netUpdate,"Solo iron dash has base speed and sync");
Main.npc=[iron.NPC,new NPC{whoAmI=1,type=10,Center=new(100,0)},new NPC{whoAmI=2,type=99},new NPC{whoAmI=3,type=10,Center=new(200,0)},new NPC{whoAmI=4,type=10,active=false}];
iron.NPC.netUpdate = false;
for (int frame = 0; frame < 50; frame++) iron.PostAI();
Check(iron.NPC.netUpdate && iron.NPC.localAI[0] == 50 && !iron.DashAllowsContact,
    "Iron spirit marks the start of its harmless 25-frame warning.");
using (var phase = new MemoryStream())
{
    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) iron.WriteDashWarning(writer);
    phase.Position = 0;
    using var reader = new BinaryReader(phase);
    var replica = new IronShardSpirit();
    replica.SetDefaults();
    replica.ReadDashWarning(reader);
    Main.netMode = NetmodeID.MultiplayerClient;
    Main.dedServ = false;
    int beforeDust = Dust.Calls;
    replica.PostAI();
    Check(phase.GetBuffer()[0] == 25 && Dust.Calls == beforeDust + 1
        && Dust.LastPosition == replica.NPC.Center + new Vector2(32, 0) && replica.NPC.velocity == Vector2.Zero,
        "The iron spirit replica displays the warned direction without dashing.");
    for (int frame = 0; frame < 30; frame++) replica.PostAI();
    Check(!replica.DashAllowsContact, "Countdown expiry does not restore replica contact before authority releases or cancels the dash.");
    using var release = new BinaryReader(new MemoryStream(new byte[] { 0 }));
    replica.ReadDashWarning(release);
    Check(replica.DashAllowsContact, "Authoritative warning clearance restores contact on the replica.");
    Main.netMode = NetmodeID.Server;
    Main.dedServ = true;
}
Main.player[0].Center = new(-100, 0);
for (int frame = 0; frame < 25; frame++) iron.PostAI();
Check(iron.NPC.velocity.X == 13.75f && iron.DashAllowsContact,
    "The locked dash retains its swarm bonus and restores contact on release.");
Main.player[0].Center = new(100, 0);
Main.npc = Enumerable.Range(1, 20).Select(i => new NPC { whoAmI = i, type = 10 }).ToArray();
for (int frame = 0; frame < 74; frame++) iron.PostAI();
iron.NPC.netUpdate = false;
Collision.LineBlocked = true;
iron.PostAI();
Check(iron.NPC.localAI[0] == 0 && iron.NPC.velocity.X == 13.75f && iron.NPC.netUpdate && iron.DashAllowsContact,
    "Even a dense swarm cannot trigger a prepared iron spirit dash through a wall.");
Collision.LineBlocked = false;
for (int frame = 0; frame < 74; frame++) iron.PostAI();
Check(iron.NPC.localAI[0] == 74 && iron.NPC.velocity.X == 13.75f && iron.NPC.netUpdate,
    "The iron spirit needs a full fresh windup when sight returns.");
iron.PostAI();
Check(iron.NPC.localAI[0] == 0 && iron.NPC.velocity.X == 22 && iron.NPC.netUpdate,
    "The visible dense swarm dashes at the capped speed on frame 75.");
Main.netMode=NetmodeID.MultiplayerClient;iron.NPC.localAI[0]=74;iron.NPC.velocity=new(5,0);iron.NPC.netUpdate=false;iron.PostAI();Check(iron.NPC.localAI[0]==74&&iron.NPC.velocity.X==5&&!iron.NPC.netUpdate&&Math.Abs(iron.NPC.rotation-0.2f)<0.0001f,"Client updates rotation without independently dashing");
Main.netMode=NetmodeID.Server;Main.player[0].dead=true;iron.PostAI();Check(iron.NPC.localAI[0]==0,"No target clears iron attack timer");
Main.player[0].dead = false;
bool otherActive = Main.player[1].active;
Main.player[1].active = false;
iron.NPC.target = 0;
iron.NPC.netUpdate = false;
iron.PostAI();
iron.NPC.localAI[0] = 74;
Main.player[0].ghost = true;
iron.PostAI();
Check(iron.NPC.localAI[0] == 0 && iron.NPC.velocity.X == 5 && !iron.NPC.netUpdate,
    "A spectator transition cancels an Iron Shard Spirit dash at the final windup tick.");
Main.player[0].ghost = false;
Main.player[0].dead = true;
Main.player[1].active = otherActive;
Console.WriteLine($"Enemy regression count now: {checks}.");

Main.netMode = NetmodeID.Server;
Main.player[0].dead = false;
Main.rand.Value = 0.1f;
Main.rand.Calls = 0;
var bat = new TalismanBat();
bat.SetDefaults();
projectiles = Projectile.Spawns;
bat.NPC.localAI[0] = 119;
Collision.LineBlocked = true;
bat.NPC.damage = 39;
for (int frame = 0; frame < 120; frame++) bat.PostAI();
Check(Main.rand.Calls == 0 && Projectile.Spawns == projectiles && bat.NPC.localAI[0] == 0,
    "Walls cancel a prepared bat shot before its chance roll and prevent hidden charging.");
Collision.LineBlocked = false;
Main.player[0].Center = bat.NPC.Center + Vector2.UnitX * 100;
for (int frame = 0; frame < 94; frame++) bat.PostAI();
Check(Main.rand.Calls == 0, "The bat does not roll before the warning tick.");
bat.PostAI();
Check(bat.ShotWarningTicks == 25, "The bat exposes the full authoritative warning at the successful roll.");
using var batWarning = new MemoryStream();
using var batWriter = new BinaryWriter(batWarning);
bat.SendExtraAI(batWriter);
batWarning.Position = 0;
var batReplica = new TalismanBat();
batReplica.ReceiveExtraAI(new BinaryReader(batWarning));
Check(batReplica.ShotWarningTicks == bat.ShotWarningTicks, "The bat warning has the same starting countdown on the replica.");
Main.netMode = NetmodeID.MultiplayerClient;
Main.dedServ = false;
int batDust = Dust.Calls;
batReplica.PostAI();
Check(Dust.Calls == batDust + 1 && Dust.LastPosition == batReplica.NPC.Center + Vector2.UnitX * 32,
    "The client shows the synchronized direction immediately.");
for (int frame = 0; frame < 30; frame++) batReplica.PostAI();
Check(Dust.Calls == batDust + 5 && Main.rand.Calls == 1 && Projectile.Spawns == projectiles,
    "The client expires the warning without rolling or launching.");
Check(batReplica.ShotWarningTicks == 0, "The visible bat countdown clears on expiry.");
Main.netMode = NetmodeID.Server;
Main.dedServ = true;
bat.NPC.GetGlobalNPC<SpiritTideEnemies>().CanAttack = false;
for (int tick = 0; tick < 121; tick++) bat.PostAI();
batWarning.Position = 0;
bat.SendExtraAI(batWriter);
Check(bat.NPC.localAI[0] == 0 && Main.rand.Calls == 1 && Projectile.Spawns == projectiles
    && batWarning.GetBuffer()[0] == 0, "Tide pause cancels and clears an active warning.");
bat.NPC.GetGlobalNPC<SpiritTideEnemies>().CanAttack = true;
Main.rand.Value = 0.15f;
for (int tick = 0; tick < 120; tick++) bat.PostAI();
Check(Main.rand.Calls == 2 && bat.NPC.localAI[0] == 0 && Projectile.Spawns == projectiles,
    "The exact 15 percent boundary fails and resets the complete window.");
Main.rand.Value = 0.1f;
for (int frame = 0; frame < 95; frame++) bat.PostAI();
Main.player[0].Center = bat.NPC.Center - Vector2.UnitX * 100;
for (int frame = 95; frame < 119; frame++) bat.PostAI();
Check(Main.rand.Calls == 3 && Projectile.Spawns == projectiles, "Successful chance rolls once and waits through frame 119.");
bat.PostAI();
Check(Main.rand.Calls == 3 && Projectile.Spawns == projectiles + 1 && Projectile.LastVelocity == Vector2.UnitX * 5,
    "Frame 120 fires once along the warned direction after the target crosses.");
Check(Projectile.LastDamage == 4 && bat.NPC.damage == 39, "TalismanBat keeps baseline launch damage when contact damage is scaled.");
Main.netMode = NetmodeID.MultiplayerClient;
bat.NPC.localAI[0] = 119;
bat.PostAI();
Check(Main.rand.Calls == 3 && bat.NPC.localAI[0] == 119, "Client never advances the authority's attack timer.");
Main.netMode = NetmodeID.Server;
Main.player[0].dead = true;
bat.PostAI();
Check(bat.NPC.localAI[0] == 0, "No target clears bat timer.");
Main.player[0].dead = false;
var walledBat = new TalismanBat();
walledBat.SetDefaults();
Main.player[0].Center = walledBat.NPC.Center + Vector2.UnitX * 100;
int walledRolls = Main.rand.Calls, walledShots = Projectile.Spawns;
for (int tick = 0; tick < 105; tick++) walledBat.PostAI();
Check(walledBat.ShotWarningTicks == 15 && Main.rand.Calls == walledRolls + 1,
    "The bat has already rolled and warned before a new obstruction.");
Collision.LineBlocked = true;
for (int tick = 0; tick < 35; tick++) walledBat.PostAI();
Check(walledBat.ShotWarningTicks == 0 && walledBat.NPC.localAI[0] == 0
    && Main.rand.Calls == walledRolls + 1 && Projectile.Spawns == walledShots,
    "A wall placed during the warning cancels the pending shot through its original deadline.");
Collision.LineBlocked = false;
Main.player[0].Center = walledBat.NPC.Center - Vector2.UnitX * 100;
for (int tick = 0; tick < 94; tick++) walledBat.PostAI();
Check(walledBat.ShotWarningTicks == 0 && Main.rand.Calls == walledRolls + 1 && Projectile.Spawns == walledShots,
    "Reopening the firing line requires a complete new buildup to the warning.");
for (int tick = 94; tick < 120; tick++) walledBat.PostAI();
Check(Main.rand.Calls == walledRolls + 2 && Projectile.Spawns == walledShots + 1
    && Projectile.LastVelocity == Vector2.UnitX * -5,
    "The fresh shot uses the reopened target position instead of the cancelled warning direction.");
Console.WriteLine($"Enemy behavior checks: {checks}.");

Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(0,0);Main.player[1].active=true;Main.player[1].dead=false;var soul=new ArchivedImmortalSoul();soul.SetDefaults();projectiles=Projectile.Spawns;for(int i=0;i<94;i++)soul.PostAI();Check(Projectile.Spawns==projectiles,"Soul waits 95 ticks");soul.PostAI();Check(Projectile.Spawns==projectiles+1,"Valid world-zero position is not mistaken for missing history");
soul.NPC.target=1;soul.PostAI();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var countField=typeof(ArchivedImmortalSoul).GetField("positionCount",flags);var indexField=typeof(ArchivedImmortalSoul).GetField("positionIndex",flags);Check((int)countField.GetValue(soul)==1&&soul.NPC.localAI[0]==1,"Changing target resets all history and attack wait");
projectiles = Projectile.Spawns;
for (int frame = 1; frame < 94; frame++) soul.PostAI();
Check(soul.NPC.localAI[0] == 94 && Projectile.Spawns == projectiles, "Archive soul completes 94 visible tracking frames before firing.");
Collision.LineBlocked = true;
soul.PostAI();
Check(soul.NPC.localAI[0] == 0 && (int)countField.GetValue(soul) == 0 && Projectile.Spawns == projectiles,
    "An obstruction clears both the prepared archive shot and its recorded target path.");
Collision.LineBlocked = false;
soul.NPC.damage = 450;
for (int frame = 0; frame < 94; frame++) soul.PostAI();
Check(soul.NPC.localAI[0] == 94 && Projectile.Spawns == projectiles, "Restoring sight requires a full new archive windup.");
soul.PostAI();
Check(Projectile.Spawns == projectiles + 1 && soul.NPC.localAI[0] == 0, "The archive soul fires on frame 95 after restoring sight.");
Check(Projectile.LastDamage == 50 && soul.NPC.damage == 450, "ArchivedImmortalSoul keeps baseline launch damage when contact damage is scaled.");
for (int frame = 0; frame < 94; frame++) soul.PostAI();
Player previousSoulTarget = Main.player[1];
Main.player[1] = new Player { whoAmI = 1, Center = new(200, 0) };
soul.PostAI();
Check(soul.NPC.localAI[0] == 1 && (int)countField.GetValue(soul) == 1 && Projectile.Spawns == projectiles + 1,
    "Replacing the player in the same slot clears the archive trajectory and its prepared shot.");
for (int frame = 1; frame < 94; frame++) soul.PostAI();
Check(soul.NPC.localAI[0] == 94 && Projectile.Spawns == projectiles + 1, "Replacement player gets a full archive tracking interval.");
soul.PostAI();
Check(soul.NPC.localAI[0] == 0 && Projectile.Spawns == projectiles + 2, "Archive soul fires after tracking the replacement for 95 frames.");
Main.player[1] = previousSoulTarget;
for(int i=0;i<10000;i++)soul.PostAI();Check((int)indexField.GetValue(soul)>=0&&(int)indexField.GetValue(soul)<20&&(int)countField.GetValue(soul)==20,"Ring index remains bounded under prolonged update");
Main.player[0].dead=true;Main.player[1].dead=true;soul.PostAI();Check((int)countField.GetValue(soul)==0&&soul.NPC.localAI[0]==0,"Losing all targets clears samples");
Main.netMode=NetmodeID.MultiplayerClient;Main.player[0].dead=false;projectiles=Projectile.Spawns;for(int i=0;i<100;i++)soul.PostAI();Check((int)countField.GetValue(soul)==0&&Projectile.Spawns==projectiles,"Client never records or fires trajectory attack");
Console.WriteLine($"Enemy source regression assertions: {checks}.");

Main.netMode = NetmodeID.Server;
foreach (var (step, expectedSlope) in new[] { (0, 0f), (1, 17f / 100f), (500, 112f / 100f) })
{
    var aimingSoul = new ArchivedImmortalSoul();
    aimingSoul.SetDefaults();
    int previousShots = Projectile.Spawns;
    for (int frame = 0; frame < 95; frame++)
    {
        Main.player[0].Center = frame > 69 ? new(-100, 0) : new(100, frame == 69 ? 0 : -step);
        if (step == 1)
            Main.player[0].Center = frame > 69 ? new(-100, 0) : new(100, frame - 69);
        aimingSoul.PostAI();
        if (frame == 69)
        {
            using var phase = new MemoryStream();
            using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) aimingSoul.WriteShotWarning(writer);
            phase.Position = 0;
            using var reader = new BinaryReader(phase);
            var replica = new ArchivedImmortalSoul();
            replica.SetDefaults();
            replica.ReadShotWarning(reader);
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.dedServ = false;
            int priorDust = Dust.Calls;
            replica.PostAI();
            Check(phase.GetBuffer()[0] == 25 && Dust.Calls == priorDust + 1
                && Dust.LastPosition.X > replica.NPC.Center.X && Projectile.Spawns == previousShots,
                "The archive soul replica displays the predicted direction without firing.");
            Main.netMode = NetmodeID.Server;
            Main.dedServ = true;
        }
    }
    var velocity = Projectile.LastVelocity;
    Check(Projectile.Spawns == previousShots + 1 && velocity.X > 0
        && Math.Abs(velocity.Y / velocity.X - expectedSlope) < 0.001f
        && Math.Abs(velocity.LengthSquared() - 49f) < 0.001f,
        "Archive bolt preserves its warned aim for still, moving and large-displacement targets even after they cross behind it.");
}
Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(1000,1000);Main.player[0].velocity=new(1,0);var cloud=new TribulationCloudling();cloud.SetDefaults();cloud.NPC.Center=new(100,100);projectiles=Projectile.Spawns;Collision.Blocked=false;
int cloudSearches = Collision.Calls;
int cloudRandomRolls = Main.rand.Calls;
cloud.NPC.localAI[0] = 149;
Collision.LineBlocked = true;
cloud.PostAI();
Check(cloud.NPC.localAI[0] == 0 && cloud.NPC.Center.X == 100 && cloud.NPC.Center.Y == 100
    && Projectile.Spawns == projectiles && Collision.Calls == cloudSearches && Main.rand.Calls == cloudRandomRolls,
    "An obscured cloud target cancels the teleport before any search, random choice or lightning warning.");
Collision.LineBlocked = false;
cloud.NPC.damage = 126;
for (int frame = 0; frame < 149; frame++) cloud.PostAI();
Check(cloud.NPC.localAI[0] == 149 && Projectile.Spawns == projectiles && cloud.NPC.Center.X == 100,
    "The cloud waits a fresh 150 ticks after sight returns.");
cloud.PostAI();
Check(cloud.NPC.Center.X == 1030 && cloud.NPC.Center.Y == 880 && Projectile.Spawns == projectiles + 1 && cloud.NPC.netUpdate,
    "Safe server teleport predicts target and synchronizes.");
Check(Projectile.LastDamage == 21 && cloud.NPC.damage == 126, "TribulationCloudling keeps baseline launch damage when contact damage is scaled.");
Check(Projectile.LastPosition.X == 1030 && Projectile.LastPosition.Y == 1000,
    "Warning is placed at the predicted player location.");
cloud.NPC.localAI[0]=149;Collision.Blocked=true;int attempts=Collision.Calls;projectiles=Projectile.Spawns;var previous=cloud.NPC.Center;cloud.PostAI();Check(Collision.Calls==attempts+12&&Projectile.Spawns==projectiles&&cloud.NPC.Center.X==previous.X&&cloud.NPC.Center.Y==previous.Y,"Blocked area exhausts bounded search and skips teleport attack");
Collision.Blocked=false;
foreach (int side in new[] { -1, 1 })
{
    var map = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 16f, Main.maxTilesY * 16f);
    Main.player[0].Center = side < 0 ? new(0f, 0f) : map;
    Main.player[0].velocity = new(side * 100f, side * 100f);
    cloud.NPC.localAI[0] = 149f;
    int previousMarkers = Projectile.Spawns;
    cloud.PostAI();
    float expectedX = side < 0 ? 48f : map.X - 48f, expectedY = side < 0 ? 32f : map.Y - 32f;
    Check(Projectile.Spawns == previousMarkers + 1 && Projectile.LastPosition.X == expectedX && Projectile.LastPosition.Y == expectedY
        && Collision.LastPosition.X >= 16f && Collision.LastPosition.Y >= 16f,
        "Cloudling corner teleport preserves the safe NPC destination and fits the full warning marker");
}
Main.netMode=NetmodeID.MultiplayerClient;cloud.NPC.localAI[0]=149;attempts=Collision.Calls;cloud.PostAI();Check(cloud.NPC.localAI[0]==149&&Collision.Calls==attempts,"Client does not search or teleport");Main.netMode=NetmodeID.Server;Main.player[0].dead=true;cloud.PostAI();Check(cloud.NPC.localAI[0]==0,"Missing target resets cloud timer");Console.WriteLine($"Enemy assertions final: {checks}.");

Main.dedServ=true;dust=Dust.Calls;var ash=new FurnaceAshGolem();var slime=new WanderingSpiritSlime();ash.HitEffect(default);slime.HitEffect(default);Check(Dust.Calls==dust,"Server skips golem and slime hit particles");Main.dedServ=false;ash.HitEffect(default);slime.HitEffect(default);Check(Dust.Calls==dust+12,"Client preserves original hit particles");Main.netMode=NetmodeID.MultiplayerClient;buffs=Main.player[0].Buffs;ash.OnHitPlayer(Main.player[0],default);Check(Main.player[0].Buffs==buffs+1,"Native local-client contact debuff remains functional");
ash.SetDefaults();
slime.SetDefaults();
int ashCooldownSlot = -1;
int slimeCooldownSlot = -1;
foreach (int mode in new[] { NetmodeID.Server, NetmodeID.MultiplayerClient })
{
    Main.netMode = mode;
    Collision.LineBlocked = true;
    Check(!ash.CanHitPlayer(Main.player[0], ref ashCooldownSlot), "A wall vetoes ash golem contact before damage and burning.");
    Check(!slime.CanHitPlayer(Main.player[0], ref slimeCooldownSlot) && slimeCooldownSlot == -1,
        "A wall vetoes slime contact without changing the cooldown slot.");
    Collision.LineBlocked = false;
    Check(ash.CanHitPlayer(Main.player[0], ref ashCooldownSlot) && ashCooldownSlot == -1,
        "Clear sight permits ordinary ash golem contact using the original cooldown slot.");
    Check(slime.CanHitPlayer(Main.player[0], ref slimeCooldownSlot) && slimeCooldownSlot == -1,
        "Clear sight permits ordinary slime contact using the original cooldown slot.");
}
Main.netMode=NetmodeID.Server;Main.player[0].dead=false;Main.player[0].Center=new(50,0);sword.NPC.target=0;sword.NPC.justHit=true;sword.NPC.localAI[0]=119;sword.NPC.localAI[1]=0;sword.NPC.localAI[2]=0;sword.PostAI();Check(sword.NPC.damage==93&&sword.NPC.localAI[2]==30,"Server-native justHit arms counter without owner-client callback");sword.NPC.localAI[0]=0;sword.NPC.localAI[1]=0;Main.player[0].Center=new(200,0);sword.PostAI();Check(sword.NPC.localAI[1]==0,"Native damage outside guarding range cannot prepare counter");Console.WriteLine($"Enemy assertions updated: {checks}.");

Main.netMode=NetmodeID.Server;Main.dedServ=true;Main.player[0]=new Player{whoAmI=0,active=true};Main.player[1].active=false;
var syncLarva=new StarAbyssLarva();syncLarva.SetDefaults();syncLarva.NPC.target=0;syncLarva.NPC.localAI[1]=90;Main.player[0].Center=new(20,0);
int packetsBefore=NetMessage.Sent.Count;syncLarva.PostAI();
Check(Main.player[0].buffTime[BuffID.Slow]==30&&NetMessage.Sent.Count==packetsBefore+1,"Server larva slow sends a thirty-frame owner buff");
syncLarva.PostAI();Check(NetMessage.Sent.Count==packetsBefore+1,"Healthy larva slow is not sent each frame");
Main.player[0].buffTime[BuffID.Slow]=15;syncLarva.PostAI();Check(Main.player[0].buffTime[BuffID.Slow]==30&&NetMessage.Sent.Count==packetsBefore+2,"Larva slow renews at threshold");
Main.player[0].Center=new(40,0);Main.player[0].buffTime[BuffID.Slow]=15;syncLarva.PostAI();Check(NetMessage.Sent.Count==packetsBefore+2,"Larva forty-pixel boundary stops renewal");
Main.player[0].Center = new(20, 0);
syncLarva.NPC.localAI[1] = 61;
syncLarva.PostAI();
Check(NetMessage.Sent.Count == packetsBefore + 3 && Main.player[0].buffTime[BuffID.Slow] == 30,
    "The last active leap frame can still refresh slow.");
Main.player[0].buffTime[BuffID.Slow] = 15;
syncLarva.PostAI();
Check(NetMessage.Sent.Count == packetsBefore + 3 && Main.player[0].buffTime[BuffID.Slow] == 15
    && syncLarva.NPC.localAI[1] == 59,
    "The first recovery-only frame keeps the cooldown but cannot refresh slow.");
Player[] readyBuffPlayers = Main.player;
var staleBuffTarget = new Player { whoAmI = 1 };
try {
    foreach (var table in new Player[][] { null, [new()], [new(), new()] }) {
        Main.player = table;
        int sent = NetMessage.Sent.Count;
        AuthoritativeBuffSync.Apply(staleBuffTarget, BuffID.Slow, 30);
        AuthoritativeBuffSync.Send(staleBuffTarget, BuffID.Slow, 30);
        staleBuffTarget.buffType[0] = BuffID.Slow;
        staleBuffTarget.buffTime[0] = 30;
        AuthoritativeBuffSync.SendChanges(staleBuffTarget, new Dictionary<int, int>());
        staleBuffTarget.buffType[0] = staleBuffTarget.buffTime[0] = 0;
        Check(staleBuffTarget.Buffs == 0 && NetMessage.Sent.Count == sent,
            "Server buff operations skip missing and replaced player slots without changing local state.");
    }
    Main.player = [new(), staleBuffTarget];
    staleBuffTarget.ghost = true;
    int beforeGhost = NetMessage.Sent.Count;
    AuthoritativeBuffSync.Apply(staleBuffTarget, BuffID.Slow, 30);
    AuthoritativeBuffSync.Send(staleBuffTarget, BuffID.Slow, 30);
    Check(staleBuffTarget.Buffs == 0 && NetMessage.Sent.Count == beforeGhost,
        "An active ghost receives neither a buff nor a packet.");
    staleBuffTarget.ghost = false;
    AuthoritativeBuffSync.Apply(staleBuffTarget, BuffID.Slow, 30);
    Check(staleBuffTarget.Buffs == 1 && NetMessage.Sent.Count == beforeGhost + 1 && NetMessage.Sent.Last().Target == 1,
        "A valid returning player receives one buff and one owner packet.");
} finally { Main.player = readyBuffPlayers; }
Console.WriteLine($"Including authority enemy buff packets: {checks} assertions; transport mocked.");

foreach(int mode in new[]{0,1,2}) foreach(int bad in Enumerable.Range(0,9)) {
 Main.netMode=mode;Main.player=new Player[]{new(){active=true,whoAmI=0,Center=new(10,0)},new(){active=true,whoAmI=1,Center=new(20,0)}};Main.maxPlayers=2;
 var targetingNpc=new NPC {target=0,life=100,active=true};
 switch(bad){case 0:Main.player[0]=null;break;case 1:Main.player[0].dead=true;break;case 2:Main.player[0].active=false;break;
 case 3:Main.player[0].Center=new(float.NaN,0);break;case 4:Main.player[0].velocity=new(float.PositiveInfinity,0);break;
 case 5:Main.player[0].Center=new(float.MaxValue,0);break;case 6:targetingNpc.target=-1;break;case 7:targetingNpc.target=int.MaxValue;break;
 case 8:Main.player=new Player[]{null,Main.player[1]};Main.maxPlayers=3;break;}
 bool selected=XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(targetingNpc,out var selectedPlayer);
 Check(selected==(mode!=1),"Only authority selects a replacement for an invalid target");
 if(mode!=1) Check(selectedPlayer!=null&&selectedPlayer.active&&!selectedPlayer.dead&&targetingNpc.netUpdate,"Authority target replacement is valid and marked for synchronization");
 else Check(selectedPlayer==null&&!targetingNpc.netUpdate&&targetingNpc.TargetCalls==0,"Client waits without selecting or dirtying target state");
}
Main.netMode=NetmodeID.Server;Main.maxPlayers=2;Main.player=new Player[]{null,null};
var noTargetNpc=new NPC {life=100};Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(noTargetNpc,out _),"All missing slots return no target without native null dereference");
Main.player=new Player[]{new(){active=true},new(){active=true}};
foreach(int badNpc in Enumerable.Range(0,6)) {var invalidNpc=new NPC{life=100};switch(badNpc){case 0:invalidNpc=null;break;case 1:invalidNpc.active=false;break;case 2:invalidNpc.life=0;break;case 3:invalidNpc.Center=new(float.NaN,0);break;case 4:invalidNpc.velocity=new(float.PositiveInfinity,0);break;case 5:invalidNpc.Center=new(float.MaxValue,0);break;}
 Check(!XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(invalidNpc,out _),"Invalid enemy cannot acquire a live target");}
foreach (var trialEnemy in new Terraria.ModLoader.ModNPC[] { new StarEclipsedCultivator(), new TribulationCloudling() })
{
    Main.netMode = NetmodeID.Server;
    Main.dedServ = true;
    var caster = new Player { whoAmI = 0, Center = new(900f, 500f) };
    var spectator = new Player { whoAmI = 1, Center = new(300f, 500f) };
    Main.player = [caster, spectator];
    trialEnemy.SetDefaults();
    trialEnemy.NPC.Center = new(400f, 500f);
    trialEnemy.NPC.target = 1;
    var binding = trialEnemy.NPC.GetGlobalNPC<XianXia.Common.Systems.HeartDemonStats>();
    binding.IsHeartDemon = true;
    binding.Owner = caster;
    int shotCount = Projectile.Spawns;
    int windup = trialEnemy is StarEclipsedCultivator ? 135 : 150;
    for (int tick = 0; tick < windup; tick++) trialEnemy.PostAI();
    Check(Projectile.Spawns == shotCount + 1 && (trialEnemy is StarEclipsedCultivator
        ? Projectile.LastVelocity.X > 0f : Projectile.LastPosition.X == caster.Center.X),
        "Heart demon ranged attack follows the caster despite a nearer selected spectator");
    caster.dead = true;
    trialEnemy.NPC.localAI[0] = windup - 1;
    trialEnemy.PostAI();
    Check(Projectile.Spawns == shotCount + 1 && trialEnemy.NPC.localAI[0] == 0f,
        "Invalid heart demon caster cannot redirect an armed attack to a spectator");
}
Console.WriteLine($"Including safe ordinary enemy targeting and heart demon ownership: {checks} assertions; native targeting boundary mocked.");
