using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.DataStructures;
using Terraria.Chat;
using Terraria.GameContent.Events;
using XianXia.Common.Systems;
int count=0;void Check(bool ok,string message){count++;if(!ok)throw new Exception(message);}
var system=ModContent.GetInstance<SpiritTideSystem>();
Check(new[] { 4, 5, 6, 7, 8 }.Select(SpiritTideSystem.CompletionRewardStack).SequenceEqual(new[] { 1, 20, 5, 2, 0 }),
    "Item source lookup reports exact completion quantities and excludes unrelated items.");
void Start(){Main.netMode=2;Main.dayTime=true;system.OnWorldLoad();Main.dayTime=false;system.PostUpdateWorld();}
var originalPlayers = Main.player;
var loadingPlayer = new Player { State = null };
Main.player = new[] { loadingPlayer, new Player { dead = true }, new Player { active = false }, new Player { statLife = 0 } };
int duskRolls = Main.rand.Calls;
Start();
Check(!SpiritTideSystem.Active && Main.rand.Calls == duskRolls
    && SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.NeedEligiblePlayer"),
    "Dusk and idle guidance skip uninitialized, dead and inactive player slots without rolling the event.");
Main.player = new[] { loadingPlayer, originalPlayers[0] };
Main.slimeRain = true;
Start();
Check(!SpiritTideSystem.Active && Main.rand.Calls == duskRolls,
    "Slime Rain prevents the eligible dusk roll.");
Main.slimeRain = false;
DD2Event.Ongoing = true;
Start();
Check(!SpiritTideSystem.Active && Main.rand.Calls == duskRolls
    && SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.ConflictingEvent"),
    "The Old One's Army prevents the dusk roll and appears as a conflict in the ledger.");
DD2Event.Ongoing = false;
Start();Check(SpiritTideSystem.Active&&SpiritTideSystem.Wave==1,"Eligible dusk starts three-wave event");
Check(Main.rand.Calls == duskRolls + 1, "An eligible player after an uninitialized slot still allows exactly one dusk roll.");
Main.player = originalPlayers;
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.Started" && ChatHelper.LastArgs.SequenceEqual(new object[] {12}),
 "Dusk announcement sends the first wave target.");
var pool=new Dictionary<int,float>{{0,1}};var hook=new SpiritTideEnemies();hook.EditSpawnPool(pool,new());Check(pool.Count==3&&!pool.ContainsKey(0),"Surface event selects three spirits");
(int Interval, int Cap) SpawnPressure(Player player, int interval = 600, int cap = 5)
{
    hook.EditSpawnRate(player, ref interval, ref cap);
    return (interval, cap);
}
Check(SpawnPressure(Main.player[0]) == (450, 6), "The first tide wave applies modest surface spawn pressure.");
foreach (var excludedPlayer in new[] { new Player { townNPCs = 1 }, new Player { ZoneOverworldHeight = false },
    new Player { dead = true }, new Player { ghost = true }, new Player { active = false }, new Player { statLife = 0 } })
    Check(SpawnPressure(excludedPlayer) == (600, 5), "Tide pressure leaves town, underground, dead, spectating and inactive players alone.");
Check(SpawnPressure(Main.player[0], 1, int.MaxValue) == (1, int.MaxValue)
    && SpawnPressure(Main.player[0], 600, 0) == (600, 0)
    && SpawnPressure(Main.player[0], 0) == (0, 5), "Tide pressure preserves disabled spawning and caps integer boundaries.");
Main.netMode = NetmodeID.MultiplayerClient;
Check(SpawnPressure(Main.player[0]) == (600, 5), "Clients never change spawn pressure.");
Main.netMode = NetmodeID.Server;
const string SurfaceHint = "Mods.XianXia.SpiritTide.MoveToSurface";
const string TownHint = "Mods.XianXia.SpiritTide.LeaveTown";
Check(SpiritTideSystem.GetGuidance(new Player { ZoneOverworldHeight = false }).Contains(SurfaceHint)
    && SpiritTideSystem.GetGuidance(new Player { townNPCs = 1 }).Contains(TownHint)
    && !SpiritTideSystem.GetGuidance(new Player()).Contains(SurfaceHint)
    && !SpiritTideSystem.GetGuidance(new Player { statLife = 0, townNPCs = 1 }).Contains(TownHint)
    && !SpiritTideSystem.GetGuidance(new Player()).Contains(TownHint),
    "The ledger directs a living player to the valid fight location.");
var belowGroundViewer = new Player { ZoneOverworldHeight = false, townNPCs = 1 };
var townViewer = new Player { townNPCs = 1 };
Check(system.HudText(belowGroundViewer).EndsWith("\n" + SurfaceHint)
    && system.HudText(townViewer).EndsWith("\n" + TownHint)
    && system.HudText(new Player()) == system.HudText()
    && system.HudText(new Player { dead = true, townNPCs = 1 }) == system.HudText(),
    "The HUD gives living viewers their own location instruction without changing shared progress.");
bool slimeRainBeforeHudCheck = Main.slimeRain;
Main.slimeRain = true;
Check(system.HudText(townViewer) == system.HudText() && !system.HudText(townViewer).Contains(TownHint),
    "A global pause takes precedence over the viewer's location instruction.");
Main.slimeRain = slimeRainBeforeHudCheck;
var townAdjacentPool = new Dictionary<int, float> { [0] = 1 };
hook.EditSpawnPool(townAdjacentPool, new NPCSpawnInfo { Player = new Player { townNPCs = 1 } });
Check(townAdjacentPool.Count == 1 && townAdjacentPool.ContainsKey(0),
    "Town-adjacent players get neither accelerated spawns nor a replacement tide pool.");
foreach (var site in new[] { new NPCSpawnInfo { PlayerSafe = true }, new NPCSpawnInfo { Water = true },
    new NPCSpawnInfo { Sky = true }, new NPCSpawnInfo { Player = new Player { dead = true } },
    new NPCSpawnInfo { Player = new Player { active = false } }, new NPCSpawnInfo { Player = new Player { statLife = 0 } },
    new NPCSpawnInfo { Player = new Player { ghost = true } },
    new NPCSpawnInfo { Player = null } })
{
    var ordinary = new Dictionary<int, float> { [0] = 1, [900] = 0.25f };
    hook.EditSpawnPool(ordinary, site);
    Check(ordinary.Count == 2 && ordinary[0] == 1 && ordinary[900] == 0.25f,
        "The tide preserves ordinary weights at protected sites and for unavailable players");
}
Main.netMode = NetmodeID.MultiplayerClient;
var clientPool = new Dictionary<int, float> { [0] = 1 };
hook.EditSpawnPool(clientPool, new NPCSpawnInfo());
Check(clientPool.Count == 1 && clientPool[0] == 1, "Only the authority replaces the tide spawn pool");
Main.netMode = NetmodeID.Server;
var belowSurface = new Dictionary<int, float> { [0] = 1, [900] = 0.25f };
hook.EditSpawnPool(belowSurface, new NPCSpawnInfo { SpawnTileY = (int)Main.worldSurface + 1 });
Check(belowSurface.Count == 2 && belowSurface[0] == 1 && belowSurface[900] == 0.25f,
    "A surface player does not replace the ordinary pool for an underground spawn tile");
var aboveWorld = new Dictionary<int, float> { [0] = 1, [900] = 0.25f };
hook.EditSpawnPool(aboveWorld, new NPCSpawnInfo { SpawnTileY = -1 });
Check(aboveWorld.Count == 2 && aboveWorld[0] == 1 && aboveWorld[900] == 0.25f,
    "Invalid negative spawn tiles preserve the ordinary pool.");
var surfaceEdge = new Dictionary<int, float> { [0] = 1 };
hook.EditSpawnPool(surfaceEdge, new NPCSpawnInfo { SpawnTileY = (int)Main.worldSurface });
Check(surfaceEdge.Count == 3 && !surfaceEdge.ContainsKey(0),
    "A candidate that spawns immediately above the surface boundary still uses the tide pool");
int shardType = ModContent.NPCType<XianXia.Content.NPCs.Enemies.IronShardSpirit>();
var earlyShard = new NPC { type = shardType };
var shardHook = new SpiritTideEnemies();
shardHook.OnSpawn(earlyShard, new EntitySource_SpawnNPC());
shardHook.OnKill(earlyShard);
Check(!pool.ContainsKey(shardType) && earlyShard.lifeMax == 40 && SpiritTideSystem.Kills == 0,
    "Iron Shard Spirits do not spawn as tide enemies in the first wave.");
var protectedPool=new Dictionary<int,float>{{0,1}};hook.EditSpawnPool(protectedPool,new NPCSpawnInfo{PlayerInTown=true});Check(protectedPool.ContainsKey(0),"Town spawn pool preserved");
void Kill(){var n=new NPC();var h=new SpiritTideEnemies();h.OnSpawn(n,new EntitySource_SpawnNPC());h.OnKill(n);h.OnKill(n);}
var existingEnemy = new NPC();
var existingHook = new SpiritTideEnemies();
existingHook.OnSpawn(existingEnemy, new EntitySource_SpawnNPC());
Main.bloodMoon = true;
int beforePauseMessages = ChatHelper.Messages;
system.PostUpdateWorld();
system.PostUpdateWorld();
Check(ChatHelper.Messages == beforePauseMessages + 1 && ChatHelper.LastKey == "Mods.XianXia.SpiritTide.PausedByEvent"
    && ChatHelper.LastArgs.Single() is Terraria.Localization.NetworkText pauseProgress
    && pauseProgress.Key == "Mods.XianXia.SpiritTide.Progress" && pauseProgress.Args.SequenceEqual(new object[] { 1, 0, 12 }),
    "The server announces the pause once with a localized progress argument.");
Check(SpawnPressure(Main.player[0]) == (600, 5), "A paused tide restores the ordinary spawn rate and cap.");
Check(!SpiritTideSystem.GetGuidance(new Player { ZoneOverworldHeight = false }).Contains(SurfaceHint),
    "A paused tide explains the pause before asking players to travel.");
var pausedPool = new Dictionary<int, float> { [0] = 1 };
hook.EditSpawnPool(pausedPool, new());
existingHook.OnKill(existingEnemy);
Kill();
Check(SpiritTideSystem.Active && SpiritTideSystem.Wave == 1 && SpiritTideSystem.Kills == 0
    && pausedPool.Count == 1 && pausedPool.ContainsKey(0), "A mid-tide conflict preserves progress and yields the spawn pool.");
Check(SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.PausedByEvent"),
    "The active guide reports that a conflicting event paused the tide.");
Main.slimeRain = true;
Main.bloodMoon = false;
system.PostUpdateWorld();
Kill();
Check(ChatHelper.Messages == beforePauseMessages + 1 && SpiritTideSystem.Kills == 0
    && SpawnPressure(Main.player[0]) == (600, 5), "A continuing Slime Rain keeps the tide paused after a blood moon clears.");
DD2Event.Ongoing = true;
Main.slimeRain = false;
system.PostUpdateWorld();
var armyPool = new Dictionary<int, float> { [0] = 1f, [900] = 0.25f };
hook.EditSpawnPool(armyPool, new NPCSpawnInfo());
Kill();
Check(SpiritTideSystem.Active && SpiritTideSystem.Kills == 0 && SpawnPressure(Main.player[0]) == (600, 5)
    && armyPool.Count == 2 && armyPool[900] == 0.25f && ChatHelper.Messages == beforePauseMessages + 1,
    "The Old One's Army keeps progress paused without replacing spawns or reannouncing the pause.");
DD2Event.Ongoing = false;
system.PostUpdateWorld();
system.PostUpdateWorld();
Check(ChatHelper.Messages == beforePauseMessages + 2 && ChatHelper.LastKey == "Mods.XianXia.SpiritTide.Resumed",
    "The server announces the resumption once after the conflict clears.");
hook.EditSpawnPool(pausedPool, new());
Check(pausedPool.Count == 3 && !SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.PausedByEvent"),
    "Tide spawning and normal guidance resume when the conflict ends.");
var contactEnemy = new NPC();
var contactHook = new SpiritTideEnemies();
contactHook.OnSpawn(contactEnemy, new EntitySource_SpawnNPC());
int hitSlot = 3;
Main.npc = Enumerable.Range(0, 200).Select(_ => new NPC()).ToArray();
system.PreUpdateNPCs();
Main.Scans = 0;
bool allAllowed = true;
for (int i = 0; i < 800; i++) allAllowed &= contactHook.CanHitPlayer(contactEnemy, Main.player[0], ref hitSlot);
Check(allAllowed, "Repeated contact checks remain enabled.");
Check(Main.Scans == 1, "200 NPCs and four contact queries per NPC share one boss scan.");
Main.bloodMoon = true;
Check(!contactHook.CanAttack && Main.Scans == 1, "Conflicts immediately override a cached clear field.");
Main.bloodMoon = false;
Main.npc[0].boss = true;
Check(!SpiritTideSystem.CanProgress, "Kill credit never relies on the attack scan.");
new SpiritTideEnemies().OnSpawn(Main.npc[0], new OtherSource());
Check(!contactHook.CanAttack && Main.Scans == 3, "Boss spawn invalidates a clear scan in the same update.");
Main.npc[1].boss = true;
Main.npc[0].active = false;
Check(!contactHook.CanAttack && Main.Scans == 4, "A second boss still blocks attacks when the first leaves.");
Main.npc[1].boss = false;
Check(contactHook.CanAttack && Main.Scans == 5, "The last boss losing its boss flag releases attacks immediately.");
system.PostUpdateNPCs();
Main.npc[2].boss = true;
Check(!contactHook.CanAttack && Main.Scans == 6, "Outside NPC updates attack checks read the current field.");
system.PreUpdateNPCs();
Check(!contactHook.CanAttack && Main.Scans == 7, "The next NPC update starts with a fresh scan.");
system.PostUpdateNPCs();
var boss = new NPC { boss = true };
Main.npc = new[] { boss };
system.PostUpdateWorld();
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.PausedByBoss", "An active boss uses the boss-specific pause announcement.");
var bossPool = new Dictionary<int, float> { [0] = 1 };
hook.EditSpawnPool(bossPool, new());
Kill();
Check(SpiritTideSystem.Active && SpiritTideSystem.Kills == 0 && bossPool.Count == 1 && bossPool.ContainsKey(0)
    && SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.PausedByBoss"),
    "A boss summoned mid-tide pauses progress and leaves normal spawns alone.");
Check(!contactHook.CanHitPlayer(contactEnemy, Main.player[0], ref hitSlot)
    && contactHook.PreAI(contactEnemy) && contactEnemy.active && hitSlot == 3,
    "Boss pauses suppress boosted contact without retiring enemies or changing cooldown slots.");
Check(new SpiritTideEnemies().CanHitPlayer(new NPC(), Main.player[0], ref hitSlot),
    "Ordinary NPC contact remains enabled during a boss pause.");
boss.active = false;
Check(contactHook.CanHitPlayer(contactEnemy, Main.player[0], ref hitSlot), "Boss exit restores contact for surviving tide enemies.");
system.PostUpdateWorld();
hook.EditSpawnPool(bossPool, new());
Check(SpiritTideSystem.CanProgress && bossPool.Count == 3, "An inactive boss does not block the tide from resuming.");
Main.npc = Array.Empty<NPC>();
var boosted=new NPC();var boostedHook=new SpiritTideEnemies();boostedHook.OnSpawn(boosted,new EntitySource_SpawnNPC());Check(boosted.lifeMax==80&&boosted.damage==13&&boosted.defDamage==13&&boosted.defense==3&&boosted.defDefense==3&&boosted.netUpdate,"Wave one updates current and default damage and defense");
boosted.defense = -5;
boosted.damage = 0; // Temporary AI state must not lower the next replica's default damage.
using(var memory=new MemoryStream()) {
 using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))boostedHook.SendExtraAI(boosted,new BitWriter(),writer);
 memory.Position=0;var remoteNpc=new NPC();var remoteHook=new SpiritTideEnemies();remoteHook.ReceiveExtraAI(remoteNpc,new BitReader(),new BinaryReader(memory));
 Check(remoteNpc.lifeMax==80&&remoteNpc.damage==13&&remoteNpc.defDamage==13&&remoteNpc.defense==3&&remoteNpc.defDefense==3,"Temporary damage and negative defense do not replace synced wave defaults");
 Main.netMode=1;remoteHook.OnKill(remoteNpc);Check(SpiritTideSystem.Kills==0,"Synced enemy cannot credit client-side death");Main.netMode=2;
}
boosted.defense = boosted.defDefense;
boosted.life = 31;
boostedHook.OnSpawn(boosted, new EntitySource_SpawnNPC());
Check(boosted.life == 31 && boosted.lifeMax == 80 && boosted.defDamage == 13 && boosted.defense == 3,
    "A repeated spawn notification neither heals the wounded enemy nor applies the wave multiplier again");
boostedHook.SetDefaults(boosted);
boostedHook.OnSpawn(boosted,new OtherSource());
boostedHook.OnKill(boosted);
Check(SpiritTideSystem.Kills==0,"Reset engine entity cannot carry a previous tide tag into an artificial spawn");
byte[] Packet(bool active,uint run,int life,int damage,int defense,int? current=null) {using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);writer.Write(active);if(active){writer.Write(run);writer.Write(life);writer.Write(damage);writer.Write(defense);writer.Write(current??life);}return stream.ToArray();}
byte[] Export(SpiritTideEnemies state,NPC npc) {using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);state.SendExtraAI(npc,new BitWriter(),writer);return stream.ToArray();}
void Import(SpiritTideEnemies state,NPC npc,byte[] bytes){using var reader=new BinaryReader(new MemoryStream(bytes));state.ReceiveExtraAI(npc,new BitReader(),reader);}
var receiver=new SpiritTideEnemies();var received=new NPC();var validPacket=Packet(true,9,300,50,12);Import(receiver,received,validPacket);
Check(received.life==300&&validPacket.Length==21&&Export(receiver,received).SequenceEqual(validPacket),"Complete event metadata round trips with current life in twenty-one-byte active payload");
var replacement=Packet(true,10,600,75,18);
for(int cut=0;cut<replacement.Length;cut++) {
 bool threw=false;try{Import(receiver,received,replacement.Take(cut).ToArray());}catch(EndOfStreamException){threw=true;}
 Check(threw&&Export(receiver,received).SequenceEqual(validPacket),"Every truncated active event packet preserves tag run and all combat values atomically");
}
foreach(var invalid in new[]{Packet(true,10,0,75,18),Packet(true,10,-1,75,18),Packet(true,10,600,-1,18),Packet(true,10,600,75,-1),Packet(true,10,600,75,18,-1),Packet(true,10,600,75,18,601)}) {
 Import(receiver,received,invalid);Check(Export(receiver,received).SequenceEqual(validPacket),"Invalid complete combat metadata cannot replace an accepted event state");
}
Import(receiver,received,Packet(true,10,600,75,18,45));Check(received.life==45&&received.lifeMax==600,"Wounded life equal to an old base maximum is not incorrectly healed by boosted metadata");
Import(receiver,received,replacement);Check(received.life==600&&Export(receiver,received).SequenceEqual(replacement),"Valid complete newer event metadata still applies");
Import(receiver,received,Packet(false,0,0,0,0));Check(Export(receiver,received).SequenceEqual(new byte[]{0})&&received.lifeMax==600&&received.damage==75&&received.defense==18,"Untagged metadata clears event identity without rewriting combat stats");
var lastSurfaceSpawn = new NPC { Center = new(0, (float)Main.worldSurface * 16 - 1) };
var lastSurfaceHook = new SpiritTideEnemies();
lastSurfaceHook.OnSpawn(lastSurfaceSpawn, new EntitySource_SpawnNPC());
Check(lastSurfaceSpawn.netUpdate && lastSurfaceSpawn.lifeMax > 40,
    "A natural spawn just above the surface boundary still receives tide stats.");
foreach(float y in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, (float)Main.worldSurface * 16 })
{
    var invalidSpawn = new NPC { Center = new(0, y) };
    var invalidHook = new SpiritTideEnemies();
    int killsBeforeSpawn = SpiritTideSystem.Kills;
    invalidHook.OnSpawn(invalidSpawn, new EntitySource_SpawnNPC());
    invalidHook.OnKill(invalidSpawn);
    Check(!invalidSpawn.netUpdate && invalidSpawn.lifeMax == 40 && SpiritTideSystem.Kills == killsBeforeSpawn,
        "Invalid or below-surface positions cannot receive tide stats or credit.");
}
var descendedEnemy = new NPC();
var descendedHook = new SpiritTideEnemies();
descendedHook.OnSpawn(descendedEnemy, new EntitySource_SpawnNPC());
int killsBeforeDescent = SpiritTideSystem.Kills;
descendedEnemy.Center = new(0, (float)Main.worldSurface * 16);
descendedHook.OnKill(descendedEnemy);
descendedEnemy.Center = new(0, 100);
descendedHook.OnKill(descendedEnemy);
Check(descendedEnemy.lifeMax > 40 && SpiritTideSystem.Kills == killsBeforeDescent,
    "A tide enemy that dies underground cannot advance the event, even if its kill hook repeats at the surface.");
int before=SpiritTideSystem.Kills;foreach(var n in new[]{new NPC{SpawnedFromStatue=true},new NPC{Center=new(0,2000)},new NPC{type=99}}){var h=new SpiritTideEnemies();h.OnSpawn(n,new EntitySource_SpawnNPC());h.OnKill(n);}hook.OnSpawn(new NPC(),new OtherSource());hook.OnKill(new NPC());Check(SpiritTideSystem.Kills==before,"Statues underground unrelated and artificial enemies excluded");
var reused = new NPC();
var reusedHook = new SpiritTideEnemies();
reusedHook.OnSpawn(reused, new EntitySource_SpawnNPC());
reusedHook.OnKill(reused);
reusedHook.OnSpawn(reused, new EntitySource_SpawnNPC());
reusedHook.OnKill(reused);
Check(SpiritTideSystem.Kills == 1 && reused.lifeMax == 80, "A late spawn replay cannot rearm a credited death");
var freshNpc = new NPC();
reusedHook.SetDefaults(freshNpc);
reusedHook.OnSpawn(freshNpc, new EntitySource_SpawnNPC());
Check(freshNpc.lifeMax == 80 && freshNpc.life == 80, "An engine reset allows the next entity to receive a fresh wave boost");
for(int i=1;i<12;i++)Kill();Check(SpiritTideSystem.Wave==2&&SpiritTideSystem.Kills==0&&SpiritTideSystem.RequiredKills==18,"Wave two transition");
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.WaveAdvanced" && ChatHelper.LastArgs is [2, 18, Terraria.Localization.NetworkText second]
    && second.Key == $"NPC.{shardType}",
 "Wave two announcement sends the new wave and its target.");
hook.EditSpawnPool(pool, new());
Check(SpawnPressure(Main.player[0]) == (390, 7), "The second tide wave increases spawn pressure.");
Check(pool.Count == 4 && pool[shardType] == 0.3f, "Iron Shard Spirits join the second wave at low weight.");
int mothType = ModContent.NPCType<XianXia.Content.NPCs.Enemies.MiasmaFlowerMoth>();
int hawkType = ModContent.NPCType<XianXia.Content.NPCs.Enemies.ThunderPatternHawk>();
var hawkHook = new SpiritTideEnemies();
var earlyHawk = new NPC { type = hawkType };
hawkHook.OnSpawn(earlyHawk, new EntitySource_SpawnNPC());
hawkHook.OnKill(earlyHawk);
Check(!pool.ContainsKey(hawkType) && earlyHawk.lifeMax == 40 && SpiritTideSystem.Kills == 0,
    "Wave two neither spawns, boosts, nor credits Thunder Pattern Hawks as tide enemies.");
var earlyMoth = new NPC { type = mothType };
var mothHook = new SpiritTideEnemies();
mothHook.OnSpawn(earlyMoth, new EntitySource_SpawnNPC());
mothHook.OnKill(earlyMoth);
Check(!pool.ContainsKey(mothType) && earlyMoth.lifeMax == 40 && SpiritTideSystem.Kills == 0,
    "Miasma Flower Moths do not participate in wave two.");
var waveTwoShard = new NPC { type = shardType };
shardHook.OnSpawn(waveTwoShard, new EntitySource_SpawnNPC());
shardHook.OnKill(waveTwoShard);
Check(waveTwoShard.lifeMax == 120 && SpiritTideSystem.Kills == 1, "The second-wave shard is strengthened and counts once.");
for(int i=1;i<18;i++)Kill();Check(SpiritTideSystem.Wave==3&&SpiritTideSystem.RequiredKills==24,"Wave three transition");
hook.EditSpawnPool(pool, new());
Check(SpawnPressure(Main.player[0]) == (330, 8), "The last tide wave uses the shortest interval and highest cap.");
Check(pool.Count == 6 && pool[shardType] == 0.65f && pool[mothType] == 0.25f && pool[hawkType] == 0.15f,
    "The final wave adds rare Thunder Pattern Hawks alongside Miasma Flower Moths and Iron Shard Spirits.");
var finalMoth = new NPC { type = mothType };
mothHook.OnSpawn(finalMoth, new EntitySource_SpawnNPC());
Check(finalMoth.lifeMax == 160 && finalMoth.netUpdate, "The final-wave moth receives synchronized combat enhancement.");
var finalHawk = new NPC { type = hawkType };
hawkHook.OnSpawn(finalHawk, new EntitySource_SpawnNPC());
hawkHook.OnKill(finalHawk);
hawkHook.OnKill(finalHawk);
Check(finalHawk.lifeMax == 160 && finalHawk.netUpdate && SpiritTideSystem.Kills == 1,
    "The final-wave hawk receives the tide enhancement and counts exactly once.");
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.WaveAdvanced" && ChatHelper.LastArgs is [3, 24, Terraria.Localization.NetworkText third]
    && third.Key == "Mods.XianXia.SpiritTide.NamePair"
    && third.Args.Cast<Terraria.Localization.NetworkText>().Select(n => n.Key).SequenceEqual(new[] { $"NPC.{mothType}", $"NPC.{hawkType}" }),
 "Wave three announcement sends the new wave and its target.");
var tag=new TagCompound();system.SaveWorldData(tag);Kill();system.LoadWorldData(tag);Check(SpiritTideSystem.Wave==3&&SpiritTideSystem.Kills==1,"Saved wave progress restored");
var staleTideNpc = new NPC();
var staleTideHook = new SpiritTideEnemies();
staleTideHook.OnSpawn(staleTideNpc, new EntitySource_SpawnNPC());
uint priorRun = SpiritTideSystem.RunId;
system.LoadWorldData(tag);
staleTideHook.OnKill(staleTideNpc);
Check(SpiritTideSystem.RunId != priorRun && SpiritTideSystem.Kills == 1,
    "Reloaded tide ignores kills from enemies belonging to the previous run.");
using(var memory=new MemoryStream()){using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))system.NetSend(writer);system.OnWorldUnload();memory.Position=0;system.NetReceive(new BinaryReader(memory));Check(SpiritTideSystem.Active&&SpiritTideSystem.Wave==3,"World network round trip");}
Main.netMode=1;Kill();system.PostUpdateWorld();Check(SpiritTideSystem.Kills==1,"Clients cannot progress event");Main.netMode=2;
Item.Drops.Clear();for(int i=0;i<24;i++)Kill();Check(!SpiritTideSystem.Active&&Item.Drops.Count==4&&Item.Drops.Any(d=>d.Type==4&&d.Amount==1),"Final wave drops unique pearl and supplies once");
Check(SpawnPressure(Main.player[0]) == (600, 5), "Completion restores ordinary spawn pressure.");
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.Completed", "Immediate rewards use the original completion announcement");
Kill();Check(Item.Drops.Count==4,"Post-completion deaths cannot reward twice");
Start();
for (int kill = 0; kill < 17; kill++) Kill();
var oldNpc = new NPC();
var oldHook = new SpiritTideEnemies();
oldHook.OnSpawn(oldNpc, new EntitySource_SpawnNPC());
int contactSlot = 0;
Main.slimeRain = true;
Check(!oldHook.CanHitPlayer(oldNpc, Main.player[0], ref contactSlot), "Slime Rain suppresses tide contact.");
Check(oldHook.PreAI(oldNpc) && oldNpc.active, "Temporary event pauses do not retire living tide enemies.");
Main.slimeRain = false;
Check(oldHook.CanHitPlayer(oldNpc, Main.player[0], ref contactSlot), "Contact resumes before the next world tick.");
int messagesBeforeDawn = ChatHelper.Messages;
int dropsBeforeDawn = Item.Drops.Count;
Main.dayTime = true;
system.PostUpdateWorld();
system.PostUpdateWorld();
Check(!SpiritTideSystem.Active && SpiritTideSystem.Wave == 0 && SpiritTideSystem.Kills == 0
 && Item.Drops.Count == dropsBeforeDawn, "Dawn resets unfinished progress without awarding loot.");
Check(ChatHelper.Messages == messagesBeforeDawn + 1 && ChatHelper.LastKey == "Mods.XianXia.SpiritTide.DawnEnded"
 && ChatHelper.LastArgs.SequenceEqual(new object[] {2,5,18}), "Dawn announces the exact interrupted wave and progress once.");
Main.netMode = NetmodeID.MultiplayerClient;
Check(!oldHook.PreAI(oldNpc) && oldNpc.active && !oldHook.CanHitPlayer(oldNpc, Main.player[0], ref contactSlot),
    "Observers stop retired enemies without taking over their removal.");
Main.netMode = NetmodeID.Server;
int syncsBeforeRetirement = NetMessage.Sent;
Check(!oldHook.PreAI(oldNpc) && !oldNpc.active && oldNpc.damage == 0
    && NetMessage.Sent == syncsBeforeRetirement + 1 && NetMessage.LastType == MessageID.SyncNPC,
    "The authority retires a leftover tide enemy and synchronizes it once.");
Check(!oldHook.PreAI(oldNpc) && NetMessage.Sent == syncsBeforeRetirement + 1 && Item.Drops.Count == dropsBeforeDawn,
    "Revisiting a retired tide enemy does not send a duplicate or award loot.");
Main.dayTime = false;
system.PostUpdateWorld();
oldHook.OnKill(oldNpc);
Check(SpiritTideSystem.Kills == 0, "Old-run enemy cannot credit next night.");
foreach(var invalid in new[]{new TagCompound{{"spiritTideActive",true},{"spiritTideWave",99},{"spiritTideKills",5}},new TagCompound{{"spiritTideActive",false},{"spiritTideWave",3},{"spiritTideKills",24}}}){system.LoadWorldData(invalid);Check(!SpiritTideSystem.Active&&SpiritTideSystem.Kills==0,"Invalid save resets safely");}
foreach(Action blocker in new Action[]{()=>Main.bloodMoon=true,()=>Main.pumpkinMoon=true,()=>Main.snowMoon=true,()=>Main.invasionType=1,()=>Main.hardMode=false,()=>Main.player[0].dead=true,()=>Main.npc=new[]{new NPC{boss=true}}}){
 Main.bloodMoon=Main.pumpkinMoon=Main.snowMoon=false;Main.invasionType=0;Main.hardMode=true;Main.player[0].dead=false;Main.npc=Array.Empty<NPC>();Main.dayTime=true;system.OnWorldLoad();blocker();Main.dayTime=false;system.PostUpdateWorld();Check(!SpiritTideSystem.Active,"Conflicting event/progression/player/boss blocks start");
}
Main.npc = Array.Empty<NPC>();
Main.player[0].ghost = true;
Main.dayTime = true;
system.OnWorldLoad();
Main.dayTime = false;
system.PostUpdateWorld();
Check(!SpiritTideSystem.Active && SpiritTideSystem.GetGuidance().Contains("Mods.XianXia.SpiritTide.NeedEligiblePlayer"),
    "A qualified ghost alone cannot start a tide or satisfy the guidance prerequisite.");
Main.player[0].ghost = false;
byte[] WorldPacket(bool active,byte wave,byte kills)=>new[]{active?(byte)1:(byte)0,wave,kills};
void ImportWorld(byte[] bytes){using var reader=new BinaryReader(new MemoryStream(bytes));system.NetReceive(reader);}
byte[] ExportWorld(){using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);system.NetSend(writer);return stream.ToArray();}
ImportWorld(WorldPacket(true,2,7));
for(int cut=0;cut<3;cut++) {
 bool threw=false;try{ImportWorld(WorldPacket(true,3,18).Take(cut).ToArray());}catch(EndOfStreamException){threw=true;}
 Check(threw&&ExportWorld().SequenceEqual(WorldPacket(true,2,7)),"Truncated world packet preserves all previously accepted event fields");
}
int lootBefore=Item.Drops.Count;
foreach(bool active in new[]{false,true}) foreach(byte wave in new byte[]{0,1,2,3,4,99,255}) foreach(byte kills in new byte[]{0,1,11,12,17,18,23,24,255}) {
 ImportWorld(WorldPacket(active,wave,kills));bool expectedActive=active&&wave>=1&&wave<=3;
 int required=wave switch{1=>12,2=>18,3=>24,_=>0};
 Check(SpiritTideSystem.Active==expectedActive&&SpiritTideSystem.Wave==(expectedActive?wave:0)
  &&SpiritTideSystem.Kills==(expectedActive?Math.Min((int)kills,required-1):0),"World packet normalization keeps legal wave bounds and clamps progress without completing a wave");
}
Check(Item.Drops.Count==lootBefore,"Importing event state never grants completion loot");
foreach(int wave in new[]{1,2,3}) {
 ImportWorld(WorldPacket(true,(byte)wave,5));var savedEvent=new TagCompound();system.SaveWorldData(savedEvent);
 system.OnWorldUnload();system.OnWorldLoad();system.LoadWorldData(savedEvent);
 Check(SpiritTideSystem.Active&&SpiritTideSystem.Wave==wave&&SpiritTideSystem.Kills==5&&SpiritTideSystem.RunId==1,"Each saved active wave resumes its progress with a fresh world encounter identity");
}
var pearl=new XianXia.Content.Items.Accessories.SpiritTidePearl();pearl.SetDefaults();Main.player[0].statManaMax2=100;pearl.UpdateAccessory(Main.player[0],false);Check(pearl.Item.accessory&&Main.player[0].statManaMax2==120&&Main.player[0].State.spiritualEnergyRegenBonus==1,"Actual unique reward accessory effect");
foreach(string culture in new[]{"en-US","zh-Hans"}) {
 using var guide=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine("Localization","spirit-tide",culture+".hjson")));
 var mod=guide.RootElement.GetProperty("Mods").GetProperty("XianXia");
 foreach(var text in mod.GetProperty("SpiritTide").EnumerateObject())Terraria.Localization.Language.Text["Mods.XianXia.SpiritTide."+text.Name]=text.Value.GetString();
 string start = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.Started",12);
 string advance = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.WaveAdvanced",2,18,"Shard");
 Check(start.Contains("12") && advance.Contains("2") && advance.Contains("18") && advance.Contains("Shard")
  && !start.Contains("{") && !advance.Contains("{"),"Both languages render the wave announcement parameters.");
 string dawn = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.DawnEnded",2,5,18);
 Check(dawn.Contains("2") && dawn.Contains("5/18") && !dawn.Contains("{"),"Both languages render interrupted wave progress.");
 foreach (string key in new[] { "RewardDelivered", "RewardDeliveredAtSpawn" })
 {
  string delivery = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide." + key, 212, 97);
  bool namesSpawn = delivery.Contains(culture == "en-US" ? "world spawn" : "世界出生点");
  Check(delivery.Contains("212") && delivery.Contains("97") && !delivery.Contains("{")
   && namesSpawn == (key == "RewardDeliveredAtSpawn"), "Both languages render the actual payout tile and identify spawn recovery specifically");
 }
 Terraria.Localization.Language.Text["Mods.XianXia.Items.SpiritTidePearl.DisplayName"]=mod.GetProperty("Items").GetProperty("SpiritTidePearl").GetProperty("DisplayName").GetString();
 Lang.ItemNames[4]=mod.GetProperty("Items").GetProperty("SpiritTidePearl").GetProperty("DisplayName").GetString();
 Lang.ItemNames[5]=culture=="en-US"?"Test Spirit Stone":"测试灵石";
 Lang.ItemNames[6]=culture=="en-US"?"Test Herb Seed":"测试灵药种子";
 Lang.ItemNames[7]=culture=="en-US"?"Test Recovery Pill":"测试回气丹";
 var namedEnemy = new NPC();
 var nameState = new SpiritTideEnemies();
 const string baseName = "Sample Enemy";
 string shown = baseName;
 nameState.ModifyTypeName(namedEnemy, ref shown);
 Check(shown == baseName, "Ordinary enemies retain their local names.");
 Import(nameState, namedEnemy, Packet(true, 9, 300, 50, 12));
 nameState.ModifyTypeName(namedEnemy, ref shown);
 Check(shown != baseName && shown.Contains(baseName) && !shown.Contains("{"), "A decoded tide enemy receives a translated name prefix.");
 Import(nameState, namedEnemy, Packet(false, 0, 0, 0, 0));
 shown = baseName;
 nameState.ModifyTypeName(namedEnemy, ref shown);
 Check(shown == baseName, "An ordinary snapshot clears the event name on a reused entity.");
 using var realms=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine("Localization","cultivation-status",culture+".hjson")));
 Terraria.Localization.Language.Text["Mods.XianXia.CultivationStatus.Realms.Foundation"]=realms.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("CultivationStatus").GetProperty("Realms").GetProperty("Foundation").GetString();
 Main.npc = Array.Empty<NPC>();
 ImportWorld(WorldPacket(false,0,0));string idle=SpiritTideSystem.GetGuidance();
 bool oldDay = Main.dayTime;
 double oldTime = Main.time;
 const string dawnClock = "Mods.XianXia.SpiritTide.TimeUntilDawn";
 string fullNight = Terraria.Localization.Language.GetTextValue(dawnClock, 9, 0);
 string lastMinute = Terraria.Localization.Language.GetTextValue(dawnClock, 0, 1);
 Check(!idle.Contains(fullNight), "Idle tide guidance does not display an active-night clock.");
 Main.dayTime = false;
 ImportWorld(WorldPacket(true,2,5));
 Main.time = 0;
 Check(SpiritTideSystem.GetGuidance().Contains(fullNight) && system.HudText() == SpiritTideSystem.ProgressText() + "\n" + fullNight
  && fullNight.Contains("9") && fullNight.Contains("00"),
  "Both languages show the full nine-hour night at the start.");
 Main.time = Main.nightLength - 1;
 Main.bloodMoon = true;
 Check(SpiritTideSystem.GetGuidance().Contains(lastMinute) && system.HudText() == SpiritTideSystem.ProgressText() + "\n" + lastMinute
  && lastMinute.Contains("01"),
  "The final partial minute rounds up while a conflicting event pauses kills.");
 Main.bloodMoon = false;
 Main.dayTime = true;
 Check(!SpiritTideSystem.GetGuidance().Contains(lastMinute) && system.HudText() == null
  && !SpiritTideSystem.GetGuidance().Contains(SpiritTideSystem.ProgressText())
  && SpiritTideSystem.Active && SpiritTideSystem.Kills == 5,
  "Daytime guidance and HUD hide stale wave progress without changing authoritative state.");
 Main.dayTime = oldDay;
 Main.time = oldTime;
 ImportWorld(WorldPacket(false,0,0));
 Check(idle.StartsWith(Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.Optional")),"Idle guide clearly marks the event optional");
 Check(idle.Contains("1/8")&&idle.Contains("12/18/24")&&!idle.Contains("{0}")&&!idle.Contains("Mods.XianXia."),"Real bilingual event guide formats current chance and all wave targets without raw keys");
 string expectedRewards=string.Join(culture=="en-US"?", ":"、",
   new[]{(4,1),(5,20),(6,5),(7,2)}.Select(reward=>$"{Lang.GetItemNameValue(reward.Item1)} ×{reward.Item2}"));
 Check(idle.EndsWith(Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.RewardGuide",expectedRewards)),
   "Both languages show the exact ordered reward amounts and item names.");
 string hardmodeHint = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.NeedHardmode");
 string conflictHint = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.ConflictingEvent");
 Main.hardMode = false;
 Main.bloodMoon = true;
 Check(SpiritTideSystem.GetGuidance().Contains(hardmodeHint) && !SpiritTideSystem.GetGuidance().Contains(conflictHint),
  "The idle guide prioritizes Hardmode before conflicting events.");
 Main.hardMode = true;
 Check(SpiritTideSystem.GetGuidance().Contains(conflictHint),"The idle guide explains a conflicting moon event.");
 Main.bloodMoon = false;
 Main.invasionType = 1;
 Check(SpiritTideSystem.GetGuidance().Contains(conflictHint),"The idle guide explains a conflicting invasion.");
 Main.invasionType = 0;
 Check(SpiritTideSystem.GetGuidance() == idle,"Removing the obstacle restores ordinary idle guidance.");
 int authority = Main.netMode;
 Main.netMode = NetmodeID.SinglePlayer;
 string realmName = Terraria.Localization.Language.GetTextValue("Mods.XianXia.CultivationStatus.Realms.Foundation");
 string playerHint = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.NeedEligiblePlayer",realmName);
 string bossHint = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.BossPresent");
 Main.player[0].State.cultivationStage = XianXia.Common.Players.CultivationStage.QiCondensation;
 Check(SpiritTideSystem.GetGuidance().Contains(playerHint) && playerHint.Contains(realmName),"Single-player guidance explains the localized realm requirement.");
 Main.player[0].State.cultivationStage = XianXia.Common.Players.CultivationStage.Foundation;
 Main.player[0].dead = true;
 Check(SpiritTideSystem.GetGuidance().Contains(playerHint),"A dead qualified player does not satisfy the event requirement.");
 Main.npc = new[] { new NPC { boss = true } };
 Check(SpiritTideSystem.GetGuidance().Contains(bossHint),"Single-player guidance explains an active boss.");
 Main.netMode = NetmodeID.MultiplayerClient;
 Check(SpiritTideSystem.GetGuidance() == idle,"A client does not infer world-wide actor eligibility from its local replica.");
 Main.npc = Array.Empty<NPC>();
 Main.player[0].dead = false;
 ImportWorld(WorldPacket(false,4,0));
 Main.bloodMoon = true;
 Check(!SpiritTideSystem.Active && SpiritTideSystem.GetGuidance().StartsWith(Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPending")),
  "Client guide shows localized deferred rewards without treating the sentinel as an active wave");
 Check(system.HudText()==Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPendingHud")
  && !system.HudText().StartsWith("Mods.XianXia."),"Client HUD shows a short localized reward status without a wave");
 Check(!SpiritTideSystem.GetGuidance().Contains(conflictHint),"Existing pending rewards take precedence over start blockers.");
 Main.bloodMoon = false;
 ImportWorld(WorldPacket(false,4,1));
 Check(SpiritTideSystem.GetGuidance() == idle && system.HudText()==null,"Malformed pending state falls back to idle guidance and hides the HUD");
 ImportWorld(WorldPacket(false,4,0));
 ImportWorld(WorldPacket(false,0,0));
 Check(SpiritTideSystem.GetGuidance() == idle && system.HudText()==null,"Authoritative idle snapshot clears the pending guide and HUD");
 Main.netMode = authority;
 Main.dayTime = false;
 Lang.NPCNames[shardType] = culture == "en-US" ? "Test Shard" : "测试铁屑灵";
 Lang.NPCNames[mothType] = culture == "en-US" ? "Test Moth" : "测试花蛾";
 Lang.NPCNames[hawkType] = culture == "en-US" ? "Test Hawk" : "测试雷纹鹰";
 foreach(byte wave in new byte[]{1,2,3}) {
  ImportWorld(WorldPacket(true,wave,5));byte[] beforeGuide=ExportWorld();int loot=Item.Drops.Count;uint run=SpiritTideSystem.RunId;
  string text=SpiritTideSystem.GetGuidance();
  Check(text.StartsWith(Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.Progress",wave,5,SpiritTideSystem.RequiredKills)),"Active guide reports the current synchronized wave and kills");
  Check(system.HudText().StartsWith(SpiritTideSystem.ProgressText()) && text.StartsWith(system.HudText()+"\n"),
   "Active HUD retains the current wave and matches the first lines of the guide");
  string shard = Lang.GetNPCNameValue(shardType);
  string moth = Lang.GetNPCNameValue(mothType);
  string hawk = Lang.GetNPCNameValue(hawkType);
  Check(text.Contains(shard) == (wave >= 2) && text.Contains(moth) == (wave == 3) && text.Contains(hawk) == (wave == 3),
   "The localized guide shows only the current wave's reinforcement names.");
  Check(!system.HudText().Contains(shard), "Reinforcements do not take space in the progress HUD.");
  string remaining = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.Remaining",
      wave == 1 ? 7 : wave == 2 ? 13 : 19, wave == 1 ? 49 : wave == 2 ? 37 : 19);
  string tactic = Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.Tactic" + wave);
  Check(text.Contains(remaining) && text.Contains(tactic) && !idle.Contains(tactic) && !system.HudText().Contains(tactic),
      "Only the active ledger describes remaining kills and this wave's tactic.");
  Main.bloodMoon = true;
  Check(SpiritTideSystem.GetGuidance().Contains(remaining) && !SpiritTideSystem.GetGuidance().Contains(tactic),
      "Pausing keeps the remaining count but hides combat instructions.");
  Check(!SpiritTideSystem.GetGuidance().Contains(shard), "A paused tide hides active reinforcement guidance.");
  Main.bloodMoon = false;
  Check(ExportWorld().SequenceEqual(beforeGuide)&&Item.Drops.Count==loot&&SpiritTideSystem.RunId==run,"Reading event guide cannot start advance or reward an event");
 }
}
Main.netMode = NetmodeID.Server;
Main.dayTime = false;
system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 3, ["spiritTideKills"] = 23 });
for (int i = 3; i < Main.maxItems; i++) Main.item[i].active = true;
Item.Drops.Clear();
Kill();
var pending = new TagCompound();
system.SaveWorldData(pending);
Check(!SpiritTideSystem.Active && Item.Drops.Count == 0 && pending.GetBool("spiritTideRewardPending"),
    "Final kill saves a pending payout rather than spawning a partial reward with three slots");
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.RewardPending", "Deferred completion announces saved rewards instead of a completed drop");
Check(ExportWorld().SequenceEqual(WorldPacket(false,4,0)), "Late join snapshots describe a queued reward without increasing the payload size");
Check(system.HudText()==Terraria.Localization.Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPendingHud"),
    "Authority HUD also displays a saved pending reward");
int pendingMessages = ChatHelper.Messages;
system.OnWorldUnload();
Main.dayTime = true;
system.OnWorldLoad();
system.LoadWorldData(pending);
Main.item[3].active = false;
Main.timeItemSlotCannotBeReusedFor[3] = 1;
system.PostUpdateWorld();
Check(Item.Drops.Count == 0, "Reloaded reward waits through dawn while the fourth slot is still reserved");
Main.timeItemSlotCannotBeReusedFor[3] = 0;
for (int tick = 1; tick < SpiritTideSystem.RewardRetryTicks; tick++) system.PostUpdateWorld();
Check(Item.Drops.Count == 0, "Free capacity does not cause an extra scan before the retry interval.");
Main.player[0].active = false;
system.PostUpdateWorld();
Check(Item.Drops.Count == 0, "An empty world keeps the deferred payout until a player returns");
Check(ChatHelper.Messages == pendingMessages, "Waiting for capacity and a player does not repeat the announcement");
Main.player[0].active = true;
Main.player[0].dead = true;
system.PostUpdateWorld();
Check(Item.Drops.Count == 0 && ExportWorld().SequenceEqual(WorldPacket(false,4,0)),
    "A dead connected player keeps the saved payout queued even with free slots");
Main.player[0].dead = false;
Main.player[0].statLife = 0;
system.PostUpdateWorld();
Check(Item.Drops.Count == 0 && ExportWorld().SequenceEqual(WorldPacket(false,4,0)),
    "A connected player at zero life keeps the payout queued before the death flag arrives.");
Main.player[0].statLife = 100;
Main.player[0].ghost = true;
system.PostUpdateWorld();
Check(Item.Drops.Count == 0 && ExportWorld().SequenceEqual(WorldPacket(false,4,0)),
    "A connected ghost does not release the pending payout.");
Main.player[0].ghost = false;
int syncsBeforeDelivery = NetMessage.Sent;
system.PostUpdateWorld();
system.PostUpdateWorld();
var paid = new TagCompound();
system.SaveWorldData(paid);
Check(Item.Drops.SequenceEqual(new[] { (4, 1), (5, 20), (6, 5), (7, 2) }) && !paid.GetBool("spiritTideRewardPending"),
    "Four reusable slots deliver all four stacks once and clear the persisted payout");
Check(ChatHelper.Messages == pendingMessages + 1 && ChatHelper.LastKey == "Mods.XianXia.SpiritTide.RewardDelivered"
    && ChatHelper.LastArgs.SequenceEqual(new object[] { pending.GetInt("spiritTideRewardX") / 16, pending.GetInt("spiritTideRewardY") / 16 }),
    "Successful deferred delivery announces its saved tile location exactly once after reload");
Check(ExportWorld().SequenceEqual(WorldPacket(false,0,0)), "After delivery world snapshots return to the original idle encoding");
Check(system.HudText()==null, "Successful payout dismisses the pending HUD.");
Check(NetMessage.Sent == syncsBeforeDelivery + 1, "Deferred delivery broadcasts the cleared world state exactly once");
Main.dayTime = false;
system.OnWorldLoad();
Array.ForEach(Main.item, item => item.active = false);
Item.Drops.Clear();
system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 3, ["spiritTideKills"] = 23 });
Main.player[0].dead = true;
Kill();
Check(Item.Drops.Count == 0 && ExportWorld().SequenceEqual(WorldPacket(false,4,0)),
    "The last tide death queues all rewards when nobody is alive even if every item slot is available");
Main.player[0].dead = false;
system.PostUpdateWorld();
system.PostUpdateWorld();
Check(Item.Drops.Count == 4 && ExportWorld().SequenceEqual(WorldPacket(false,0,0)),
    "The first living tick delivers the queued completion once without an item-capacity delay");
foreach (var location in new[] { (X: (object)null, Y: (object)16), (X: (object)16, Y: (object)null),
    (X: (object)"bad", Y: (object)16), (X: (object)(-1), Y: (object)16),
    (X: (object)16, Y: (object)(Main.maxTilesY * 16)), (X: (object)0, Y: (object)0) })
{
    var saved = new TagCompound { ["spiritTideRewardPending"] = true };
    if (location.X != null) saved["spiritTideRewardX"] = location.X;
    if (location.Y != null) saved["spiritTideRewardY"] = location.Y;
    system.LoadWorldData(saved);
    var normalized = new TagCompound();
    system.SaveWorldData(normalized);
    bool origin = location.X is 0 && location.Y is 0;
    Check(normalized.GetBool("spiritTideRewardPending")
        && normalized.GetInt("spiritTideRewardX") == (origin ? 0 : Main.spawnTileX * 16)
        && normalized.GetInt("spiritTideRewardY") == (origin ? 0 : (Main.spawnTileY - 2) * 16),
        "Pending payout recovers bad coordinates near spawn and preserves a valid origin");
}
foreach (var location in new[] { (X: (object)(short)321, Y: (object)512L),
                                 (X: (object)(byte)24, Y: (object)(short)32),
                                 (X: (object)4294967296L, Y: (object)16) })
{
    system.LoadWorldData(new TagCompound { ["spiritTideRewardPending"] = true,
        ["spiritTideRewardX"] = location.X, ["spiritTideRewardY"] = location.Y });
    var rewritten = new TagCompound();
    system.SaveWorldData(rewritten);
    bool overflow = location.X is long;
    Check(rewritten.GetInt("spiritTideRewardX") == (overflow ? Main.spawnTileX * 16 : Convert.ToInt32(location.X))
        && rewritten.GetInt("spiritTideRewardY") == (overflow ? (Main.spawnTileY - 2) * 16 : Convert.ToInt32(location.Y)),
        "Pending reward recovery preserves exact integral coordinates and rejects overflow.");
}
system.LoadWorldData(new TagCompound { ["spiritTideActive"] = (byte)1, ["spiritTideWave"] = (short)3,
    ["spiritTideKills"] = 23L, ["spiritTideRewardPending"] = true });
Check(ExportWorld().SequenceEqual(WorldPacket(true,3,23)), "Valid active progress wins over a conflicting pending flag.");
system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 2,
    ["spiritTideKills"] = "17", ["spiritTideRewardPending"] = "true" });
Check(ExportWorld().SequenceEqual(WorldPacket(true,2,0)), "Bad kill count cannot advance the wave.");
system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 4294967299L,
    ["spiritTideRewardPending"] = "true" });
Check(ExportWorld().SequenceEqual(WorldPacket(false,0,0)), "Invalid wave and pending metadata grant no reward.");
system.LoadWorldData(new TagCompound { ["spiritTideWave"] = "bad", ["spiritTideRewardPending"] = (byte)1 });
Check(ExportWorld().SequenceEqual(WorldPacket(false,4,0)), "A valid pending payout survives an unrelated malformed wave.");
Item.Drops.Clear();
system.PostUpdateWorld();
var recoveredPayout = new TagCompound();
system.SaveWorldData(recoveredPayout);
system.LoadWorldData(recoveredPayout);
system.PostUpdateWorld();
Check(Item.Drops.SequenceEqual(new[] { (4, 1), (5, 20), (6, 5), (7, 2) })
    && ExportWorld().SequenceEqual(WorldPacket(false,0,0)), "Recovered pending rewards pay exactly once across a second load.");
system.LoadWorldData(new TagCompound { ["spiritTideRewardX"] = "bad" });
Check(ExportWorld().SequenceEqual(WorldPacket(false,0,0)), "Coordinates alone do not create a payout");
system.LoadWorldData(new TagCompound { ["spiritTideRewardPending"] = true });
system.PostUpdateWorld();
Check(ChatHelper.LastKey == "Mods.XianXia.SpiritTide.RewardDeliveredAtSpawn"
    && ChatHelper.LastArgs.SequenceEqual(new object[] { Main.spawnTileX, Main.spawnTileY - 2 }),
    "Recovered payout announces world spawn and its actual tile coordinates");
Console.WriteLine($"Spirit Tide actual world/enemy/reward hooks passed: {count} assertions; native spawns, world transport, HUD and loot engine mocked.");
