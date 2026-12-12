using System.Text.Json;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Localization;
using XianXia.Common.Systems;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Town;
int count=0;void Check(bool ok,string msg){count++;if(!ok)throw new Exception(msg);}
var world=new DownedBossSystem();
var entries=new (CultivationTownNPC Town,string Prior,string PrimaryBoss,string Id,string Boss,CultivationStage Stage,int Reputation,string R1,int S1,string R2,int S2)[]{
 (new HerbSectApprentice(),"herb_sect_apprentice_garden","garden_warden","herb_sect_apprentice_king","greenwood_medicine_king_echo",CultivationStage.NascentSoul,12,"QiRecoveryPill",5,"WindStepPill",3),
 (new WanderingArtificer(),"wandering_artificer_furnace","black_furnace_iron_golem","wandering_artificer_sword","formless_sword_soul",CultivationStage.NascentSoul,16,"ArtifactQuenchingCrystal",2,"ArtifactBlankShard",6),
 (new TribulationObserver(),"tribulation_observer_thunder","thunder_marsh_jiao","tribulation_observer_inspector","broken_heaven_inspector",CultivationStage.SpiritSevering,18,"ThunderBurstPill",3,"TribulationResistingPill",4),
 (new ArchiveScrollSpirit(),"archive_scroll_spirit_trial","formless_sword_soul","archive_scroll_spirit_moon","moonbone_immortal",CultivationStage.Tribulation,24,"ArchiveRemnantLight",4,"ColdMoonDust",6),
 (new FallenHeavenMessenger(),"fallen_heaven_messenger_tablet","heaven_tablet_guardian","fallen_heaven_messenger_core","old_heaven_dao_core",CultivationStage.Tribulation,30,"HeavenDaoFragment",8,"QiRecoveryPill",6)};
void Prepare(int index,bool prior=true){foreach(var item in Main.item)item.active=false;Array.Clear(Main.timeItemSlotCannotBeReusedFor);world.ClearWorld();Main.netMode=2;Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;Main.LocalPlayer=new();Main.LocalPlayer.State.cultivationStage=entries[index].Stage;var entry=entries[index];entry.Town.NPC.active=true;entry.Town.NPC.Center=new(0,0);entry.Town.NPC.whoAmI=index;Main.LocalPlayer.Center=new(0,0);Main.LocalPlayer.talkNPC=index;DownedBossSystem.MarkDowned(entry.PrimaryBoss);DownedBossSystem.MarkDowned(entry.Boss);if(prior)DownedBossSystem.ClaimedCommissions.Add(entry.Prior);}
Prepare(0);
var apprentice = entries[0].Town;
Check(apprentice.CanTownNPCSpawn(0), "A living qualified character unlocks the apprentice.");
Main.LocalPlayer.ghost = true;
Check(!apprentice.CanTownNPCSpawn(0), "A spectator's cultivation stage cannot unlock the apprentice.");
Main.LocalPlayer.ghost = false;
int foundationPill = ModContent.ItemType<XianXia.Content.Items.Materials.FoundationPill>();
int spiritStone = ModContent.ItemType<XianXia.Content.Items.Materials.LowGradeSpiritStone>();
Player shopViewer = Main.LocalPlayer;
foreach (Player unavailable in new[] { null, new Player { State = null }, new Player { ghost = true },
    new Player { dead = true }, new Player { active = false } }) {
    Main.LocalPlayer = unavailable;
    if (unavailable?.State is { } state) state.cultivationStage = CultivationStage.DaoSevering;
    Item[] stock = [new Item(foundationPill, 1), new Item(spiritStone, 1)];
    apprentice.ModifyActiveShop("Shop", stock);
    Check(stock[0].IsAir && stock[1].type == spiritStone, "Only the realm-gated offer is hidden without a living ready viewer.");
    Check(entries.All(entry => !string.IsNullOrEmpty(entry.Town.GetChat())),
        "All five residents provide fallback chat without a living ready viewer.");
}
Main.LocalPlayer = shopViewer;
Item[] restoredStock = [new Item(foundationPill, 1), new Item(spiritStone, 1)];
apprentice.ModifyActiveShop("Shop", restoredStock);
Check(restoredStock[0].type == foundationPill, "A ready viewer at the required realm retains the offer.");
shopViewer.State = null;
Check(!FollowupCommissions.TryClaim(shopViewer, apprentice.NPC, apprentice.Name, out _)
    && shopViewer.Rewards.Count == 0 && !DownedBossSystem.ClaimedCommissions.Contains(entries[0].Id),
    "Follow-up claims on an uninitialized character leave the claim and rewards untouched.");
string ExpectedReady(int index)
{
 var entry = entries[index];
 return Language.GetTextValue($"Mods.XianXia.FollowupCommissions.{entry.Town.Name}.Ready",
  $"{entry.R1} ×{entry.S1}, {entry.R2} ×{entry.S2}", entry.Reputation);
}
string ExpectedLedger(int index, string body) =>
 Language.GetTextValue("Mods.XianXia.FollowupCommissions.Feedback.LedgerEntry",
  Language.GetTextValue($"Mods.XianXia.NPCs.{entries[index].Town.Name}.DisplayName"), body);
foreach(string lang in new[]{"en-US","zh-Hans"}){
 using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"Localization/followup-commissions",lang+".hjson")));
 foreach(var npc in json.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("FollowupCommissions").EnumerateObject())foreach(var key in npc.Value.EnumerateObject())Language.Texts["Mods.XianXia.FollowupCommissions."+npc.Name+"."+key.Name]=key.Value.GetString();
 using var status = JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0], "Localization/cultivation-status", lang + ".hjson")));
 foreach (var realm in status.RootElement.GetProperty("Mods").GetProperty("XianXia").GetProperty("CultivationStatus").GetProperty("Realms").EnumerateObject())
  Language.Texts["Mods.XianXia.CultivationStatus.Realms." + realm.Name] = realm.Value.GetString();
 string progression = File.ReadAllText(Path.Combine(args[0], "Localization/cultivation-rules", lang + ".hjson"));
 foreach (string gate in new[] { "Hardmode", "Plantera", "Golem", "MoonLord" })
  LoadProgression("", "BreakthroughRequires" + gate);
 string[] bossNames = ["GreenwoodMedicineKingEcho", "FormlessSwordSoul", "BrokenHeavenInspector", "MoonboneImmortal", "OldHeavenDaoCore"];
 for (int i = 0; i < bossNames.Length; i++)
  Language.Texts[$"Mods.XianXia.NPCs.{bossNames[i]}.DisplayName"] = $"{lang} {bossNames[i]}";
 string[] initialBossNames = ["GardenWarden", "BlackFurnaceIronGolem", "ThunderMarshJiao", "FormlessSwordSoul", "HeavenTabletGuardian"];
 string townText = File.ReadAllText(Path.Combine(args[0], "Localization", lang + ".hjson"));
 const string commissionPrefix = "Mods.XianXia.NPCs.Commission.";
 foreach (string key in new[] { "InitialBlocked", "InitialRewards" })
 {
  var match = Regex.Match(townText, @"(?m)^\s*" + key + @":\s*(""[^""]+"")");
  Language.Texts[commissionPrefix + key] = JsonSerializer.Deserialize<string>(match.Groups[1].Value);
 }
 for (int index = 0; index < entries.Length; index++)
 {
  var initial = entries[index];
  Language.Texts[$"Mods.XianXia.NPCs.{initial.Town.Name}.DisplayName"] = $"{lang} {initial.Town.Name}";
  string initialBossKey = $"Mods.XianXia.NPCs.{initialBossNames[index]}.DisplayName";
  Language.Texts[initialBossKey] = $"{lang} {initialBossNames[index]}";
  var match = Regex.Match(townText, @"(?m)^\s*" + initial.Town.Name + @": \{\s*Locked: ([^\r\n]+)");
  Language.Texts[commissionPrefix + initial.Town.Name + ".Locked"] = match.Groups[1].Value.Trim('"');
  Prepare(index, false);
  DownedBossSystem.DownedBosses.Remove(initial.PrimaryBoss);
  string lockedText = initial.Town.ClaimCommissionOnServer(Main.LocalPlayer).ToString();
  Check(lockedText.Contains(Language.Texts[initialBossKey]) && lockedText.Split('\n').Length == 2
   && initial.Town.GetChat().Contains(lockedText) && Main.LocalPlayer.Rewards.Count == 0,
   "Initial NPC dialogue and denied claim share the registered boss name and preview.");
 }
 void LoadProgression(string group, string key)
 {
  var match = Regex.Match(progression, @"(?m)^\s*" + Regex.Escape(key) + @":\s*""([^""]+)""");
  if (!match.Success) throw new Exception("Missing progression localization for " + key);
  Language.Texts["Mods.XianXia.Progression." + group + key] = match.Groups[1].Value;
 }
 for(int i=0;i<entries.Length;i++){
  var entry=entries[i];Prepare(i,false);Check(!entry.Town.GetChat().Contains("FollowupCommissions"),"No followup hint before first quest");var primary=entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);Check(DownedBossSystem.ClaimedCommissions.Contains(entry.Prior)&&!DownedBossSystem.ClaimedCommissions.Contains(entry.Id)&&Main.LocalPlayer.Rewards.Count==2,"Actual NPC first click preserves legacy reward only");
  Main.LocalPlayer.Rewards.Clear();int before=DownedBossSystem.SectReputation;Check(entry.Town.GetChat().Contains(ExpectedReady(i))
   && FollowupCommissions.LedgerGuidance(Main.LocalPlayer) == ExpectedLedger(i, ExpectedReady(i)),
   "Actual GetChat and ledger preview the actual configured stacks and reputation in both languages");
  string rewardText = $"{entry.R1} ×{entry.S1}, {entry.R2} ×{entry.S2}";
  var result=entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);
  Check(result.Key.EndsWith(".Claimed") && result.ToString().Contains((before+entry.Reputation).ToString())
   && result.ToString().Contains(rewardText), "Actual server NPC completion includes the configured items and totals");
  Check(DownedBossSystem.SectReputation==before+entry.Reputation&&DownedBossSystem.ClaimedCommissions.Contains(entry.Id),"Authoritative world reward tracked once");
  Check(Main.LocalPlayer.Rewards.Count==2&&Main.LocalPlayer.Rewards[0].Stack==entry.S1&&ModContent.ItemName(Main.LocalPlayer.Rewards[0].Type)==entry.R1&&Main.LocalPlayer.Rewards[1].Stack==entry.S2&&ModContent.ItemName(Main.LocalPlayer.Rewards[1].Type)==entry.R2,"Exact personal rewards from actual NPC hooks");
  var another=new Player{talkNPC=i};another.State.cultivationStage=entry.Stage;Check(entry.Town.ClaimCommissionOnServer(another).Key.EndsWith(".Completed")&&another.Rewards.Count==0,"Another eligible player cannot duplicate world reward");
  Check(entry.Town.GetChat().Contains(Language.GetTextValue("Mods.XianXia.FollowupCommissions."+entry.Town.Name+".Completed")),"Actual GetChat changes to completion state");
  var tag=new TagCompound();world.SaveWorldData(tag);world.ClearWorld();world.LoadWorldData(tag);Check(DownedBossSystem.ClaimedCommissions.Contains(entry.Id)&&DownedBossSystem.SectReputation==before+entry.Reputation,"Save/reload preserves once-only progress and recomputed reputation");
  Check(entry.Town.ClaimCommissionOnServer(Main.LocalPlayer).Key.EndsWith(".Completed")&&Main.LocalPlayer.Rewards.Count==2,"Reload cannot reissue supplies");
  const string feedback = "Mods.XianXia.FollowupCommissions.Feedback.";
  const string worldGate = "Mods.XianXia.Progression.BreakthroughRequires";
  void VerifyBlocker(Action apply, string key)
  {
   Prepare(i); apply();
   int reputation = DownedBossSystem.SectReputation;
   var blocked = entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);
   string preview = blocked.Args[0].ToString()!;
   var reason = (NetworkText)blocked.Args[1];
   Check(preview.Contains(rewardText) && preview.Contains(entry.Reputation.ToString())
    && !preview.Contains(lang == "en-US" ? "Requires " : "还需"),
    "Locked preview contains the rewards without a second prerequisite list");
   Check(blocked.Key == feedback + "Blocked" && reason.Key == key && !blocked.ToString().Contains("Mods.XianXia.")
    && blocked.ToString().Contains(rewardText)
    && (key != feedback + "NeedBoss" || reason.ToString().Contains($"{lang} {bossNames[i]}"))
    && entry.Town.GetChat().Contains(reason.ToString())
    && FollowupCommissions.LedgerGuidance(Main.LocalPlayer, out string readyContact, out string blockedContact)
        == ExpectedLedger(i, blocked.ToString()) && readyContact == null && blockedContact == entry.Town.Name,
    "Ledger, chat and claim agree on the localized first unmet requirement");
   Check(Main.LocalPlayer.Rewards.Count == 0 && DownedBossSystem.SectReputation == reputation && !DownedBossSystem.ClaimedCommissions.Contains(entry.Id),
    "Specific blocker feedback cannot mutate commission rewards or progress");
  }
  VerifyBlocker(() => { Main.LocalPlayer.State.cultivationStage = CultivationStage.None; Main.hardMode = false; }, feedback + "NeedRealm");
  VerifyBlocker(() => { Main.hardMode = false; NPC.downedPlantBoss = false; }, worldGate + "Hardmode");
  VerifyBlocker(() => { NPC.downedPlantBoss = false; DownedBossSystem.DownedBosses.Remove(entry.Boss); }, worldGate + "Plantera");
  VerifyBlocker(() => DownedBossSystem.DownedBosses.Remove(entry.Boss), feedback + "NeedBoss");
  if (entry.Stage >= CultivationStage.SpiritSevering) VerifyBlocker(() => NPC.downedGolemBoss = false, worldGate + "Golem");
  if (entry.Stage >= CultivationStage.Tribulation) VerifyBlocker(() => NPC.downedMoonlord = false, worldGate + "MoonLord");
 }
}
for(int i=0;i<entries.Length;i++){
 var entry=entries[i];
 foreach(Action blocker in new Action[]{()=>Main.netMode=1,()=>Main.LocalPlayer.active=false,()=>Main.LocalPlayer.dead=true,()=>Main.LocalPlayer.ghost=true,()=>Main.LocalPlayer.noItems=true,()=>Main.LocalPlayer.CCed=true,()=>entry.Town.NPC.active=false,()=>Main.LocalPlayer.talkNPC=-1,()=>Main.LocalPlayer.Center=new(601,0)}){Prepare(i);blocker();int before=DownedBossSystem.SectReputation;var result=entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);Check(result.Key.EndsWith(".Unavailable")&&Main.LocalPlayer.Rewards.Count==0&&DownedBossSystem.SectReputation==before,"Invalid requester/context cannot claim");}
 Prepare(i);Main.netMode=1;Main.npc[i]=entry.Town.NPC;ModPacket.Sent.Clear();string shop="";entry.Town.OnChatButtonClicked(false,ref shop);
 byte[] request = ModPacket.Sent.Single();
 Check(request.Length == 40 && request[0] == CommissionRequests.BoundClaim && request[39] == (i + 1 | CommissionRequests.FollowupFlag) && BitConverter.ToInt16(request, 1) == i
  && CommissionRequests.TryConsume(Main.LocalPlayer, (short)i, BitConverter.ToUInt32(request, 3))
  && Main.LocalPlayer.Rewards.Count == 0 && !DownedBossSystem.ClaimedCommissions.Contains(entry.Id),
  "Actual client button sends a correlated request without awarding anything locally");
 Prepare(i,false);Main.netMode=1;Main.npc[i]=entry.Town.NPC;ModPacket.Sent.Clear();
 entry.Town.OnChatButtonClicked(false,ref shop);
 byte[] initialRequest=ModPacket.Sent.Single();
 Check(initialRequest.Length==40 && initialRequest[0]==CommissionRequests.BoundClaim && initialRequest[39]==i+1
  && CommissionRequests.TryConsume(Main.LocalPlayer,(short)i,BitConverter.ToUInt32(initialRequest,3)),
  "An initial claim binds the request to the first commission without changing the credential layout.");
 Prepare(i);Check(!FollowupCommissions.TryClaim(Main.LocalPlayer,entry.Town.NPC,"WrongNPC",out _),"Unknown or mismatched NPC rejected");DownedBossSystem.ClaimedCommissions.Clear();Check(!FollowupCommissions.TryClaim(Main.LocalPlayer,entry.Town.NPC,entry.Town.Name,out _),"Prior completion is mandatory");
 Prepare(i);Main.netMode=0;entry.Town.OnChatButtonClicked(false,ref shop);Check(DownedBossSystem.ClaimedCommissions.Contains(entry.Id)&&Main.LocalPlayer.Rewards.Count==2&&!string.IsNullOrWhiteSpace(Main.npcChatText),"Actual single-player button claims and displays feedback");
}
for(int i=0;i<entries.Length;i++) {
 var entry=entries[i]; Prepare(i);
 int reputation=DownedBossSystem.SectReputation,rewards=Main.LocalPlayer.Rewards.Count,claimed=DownedBossSystem.ClaimedCommissions.Count;
 Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer, out string contact)==ExpectedLedger(i, ExpectedReady(i)) && contact == entry.Town.Name,
  "Ledger-ready guidance identifies the NPC and uses its actual localized hint");
 Check(DownedBossSystem.SectReputation==reputation&&Main.LocalPlayer.Rewards.Count==rewards&&DownedBossSystem.ClaimedCommissions.Count==claimed,"Reading ready guidance grants no reputation items or claim flags");
 DownedBossSystem.ClaimedCommissions.Add(entry.Id); Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer)=="","Claimed followup disappears from ledger guidance");
 Prepare(i,false); Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer)=="","Guidance requires the primary commission first");
 Prepare(i); Main.LocalPlayer.ghost=true; Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer)=="","Ghost readers cannot produce ledger guidance");
 Check(FollowupCommissions.Hint(entry.Town.Name,Main.LocalPlayer)=="","Ghost cannot see a claimable followup in dialogue");
 Prepare(i,false); Main.LocalPlayer.ghost=true;
 Check(CultivationTownNPC.InitialCommissionLedgerGuidance(Main.LocalPlayer)=="","Ghost cannot see a claimable primary commission");
 Prepare(i); Main.LocalPlayer.dead=true; Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer)=="","Dead readers cannot produce ledger guidance");
}
Check(FollowupCommissions.LedgerGuidance(null)=="","Absent reader has no ledger guidance");
Prepare(1);
DownedBossSystem.ClaimedCommissions.Add(entries[0].Prior);
DownedBossSystem.DownedBosses.Remove(entries[0].Boss);
Check(FollowupCommissions.LedgerGuidance(Main.LocalPlayer) == ExpectedLedger(1, ExpectedReady(1)),
    "A ready later commission takes priority over an earlier blocked commission.");
for(int i=0;i<entries.Length;i++) {
 var entry=entries[i];
 foreach(bool primaryBossDown in new[]{false,true})
 foreach(string invalid in new[]{"client","inactive","dead","ghost","blocked","controlled","wrong talk","far","nan"}) {
  Prepare(i,false); var actor=Main.LocalPlayer;
  if(!primaryBossDown) DownedBossSystem.DownedBosses.Remove(entry.PrimaryBoss);
  switch(invalid) {
   case "client": Main.netMode=1; break;
   case "inactive": actor.active=false; break;
   case "dead": actor.dead=true; break;
   case "ghost": actor.ghost=true; break;
   case "blocked": actor.noItems=true; break;
   case "controlled": actor.CCed=true; break;
   case "wrong talk": actor.talkNPC=-1; break;
   case "far": actor.Center=new(601,0); break;
   case "nan": actor.Center=new(float.NaN,0); break;
  }
  int reputation=DownedBossSystem.SectReputation;
  var denied=entry.Town.ClaimCommissionOnServer(actor);
  Check(denied.Key=="Mods.XianXia.NPCs.Commission.Unavailable","Invalid initial interaction reports unavailable regardless of boss progress");
  Check(!DownedBossSystem.ClaimedCommissions.Contains(entry.Prior)&&DownedBossSystem.SectReputation==reputation&&actor.Rewards.Count==0,"Actual initial commission refuses invalid authority/lifecycle/interaction state without rewards: "+invalid);
 }
 Prepare(i,false); DownedBossSystem.DownedBosses.Remove(entry.PrimaryBoss);
 int blockedReputation=DownedBossSystem.SectReputation;
 var locked=entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);
 Check(locked.Key=="Mods.XianXia.NPCs.Commission.InitialBlocked"
  && !DownedBossSystem.ClaimedCommissions.Contains(entry.Prior) && DownedBossSystem.SectReputation==blockedReputation
  && Main.LocalPlayer.Rewards.Count==0,"A valid initial interaction still sees the NPC-specific boss requirement without any reward.");
 Main.netMode=NetmodeID.SinglePlayer;
 string lockedShop="";
 entry.Town.OnChatButtonClicked(false,ref lockedShop);
 Check(Main.npcChatText==locked.ToString(),"The standalone dialogue button reports the same progress blocker as the server.");
 Prepare(i,false); Main.LocalPlayer.Center=new(600,0); entry.Town.ClaimCommissionOnServer(Main.LocalPlayer);
 Check(DownedBossSystem.ClaimedCommissions.Contains(entry.Prior)&&Main.LocalPlayer.Rewards.Count==2,"Initial commission accepts the exact six-hundred-pixel interaction boundary");
}
for(int i=0;i<entries.Length;i++) {
 var entry=entries[i];
 foreach(bool badNpc in new[]{false,true}) foreach(float coordinate in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,float.MaxValue}) {
  Prepare(i); if(badNpc)entry.Town.NPC.Center=new(coordinate,0);else Main.LocalPlayer.Center=new(coordinate,0);
  int reputation=DownedBossSystem.SectReputation;
  bool accepted=FollowupCommissions.TryClaim(Main.LocalPlayer,entry.Town.NPC,entry.Town.Name,out var response);
  Check(!accepted&&response.Key=="Mods.XianXia.NPCs.Commission.Unavailable"&&!DownedBossSystem.ClaimedCommissions.Contains(entry.Id)
   &&Main.LocalPlayer.Rewards.Count==0&&DownedBossSystem.SectReputation==reputation,"Nonfinite or overflowing geometry on either side cannot claim a followup");
 }
 Prepare(i); Main.LocalPlayer.Center=new(600,0);
 Check(FollowupCommissions.TryClaim(Main.LocalPlayer,entry.Town.NPC,entry.Town.Name,out _),"Followup exact six-hundred-pixel boundary still succeeds");
 Prepare(i); Main.LocalPlayer.Center=new(601,0);
 Check(!FollowupCommissions.TryClaim(Main.LocalPlayer,entry.Town.NPC,entry.Town.Name,out _),"Followup one pixel past range is refused");
}
for(int i=0;i<entries.Length;i++)foreach(int free in new[]{0,1,2})foreach(bool delayed in new[]{false,true}) {
 Prepare(i);Main.netMode=NetmodeID.Server;
 foreach(var item in Main.item)item.active=true;Array.Clear(Main.timeItemSlotCannotBeReusedFor);
 for(int slot=0;slot<free;slot++)Main.item[slot].active=false;
 if(delayed&&free>0)Main.timeItemSlotCannotBeReusedFor[0]=1;
 int before=DownedBossSystem.SectReputation;var result=entries[i].Town.ClaimCommissionOnServer(Main.LocalPlayer);
 bool ready=free==2&&!delayed;
 Check(DownedBossSystem.ClaimedCommissions.Contains(entries[i].Id)==ready&&Main.LocalPlayer.Rewards.Count==(ready?2:0),"Reward capacity protects followup progress and complete delivery");
 Check(DownedBossSystem.SectReputation==before+(ready?entries[i].Reputation:0),"Busy reward pool does not add reputation");
 if(!ready) {
  int missingSlots=2-free+(delayed&&free>0?1:0);
  Check(result.Key=="Mods.XianXia.NPCs.Commission.RewardsBusy" && result.Args.SequenceEqual(new object[]{missingSlots}),
   "Capacity rejection carries the exact number of missing reusable slots.");
  Main.item[0].active=Main.item[1].active=false;Array.Clear(Main.timeItemSlotCannotBeReusedFor);
  Check(entries[i].Town.ClaimCommissionOnServer(Main.LocalPlayer).Key.EndsWith(".Claimed")&&Main.LocalPlayer.Rewards.Count==2,"Freeing capacity allows the unchanged commission to be claimed");
 }
 foreach(var item in Main.item)item.active=false;Array.Clear(Main.timeItemSlotCannotBeReusedFor);
}
Console.WriteLine($"Actual five-NPC followup hooks passed: {count} assertions; world save and claims linked, engine inventory/packet/UI boundaries mocked.");
