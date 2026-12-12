using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditLedgerCommissionProgress(Action<bool, string> check)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        var cultureBefore = Language.ActiveCulture;
        var fixtures = CommissionQuestFixtures();
        var ledger = ModContent.GetInstance<SectLedger>();
        var reader = new Player { active = true };
        const string legacy = "retired_test_commission";
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                string none = ledger.GetLocalization("Guidance.CommissionNoneReady").Value;
                foreach (int count in new[] { 0, 1, fixtures.Length - 1, fixtures.Length })
                {
                    string[] ids = fixtures.Take(count).Select(quest => quest.Id).Append(legacy).ToArray();
                    world.LoadWorldData(new TagCompound { ["claimedCommissions"] = ids.ToList() });
                    int reputation = DownedBossSystem.SectReputation;
                    string guidance = SectLedger.GetNextGuidance(reader);
                    string expected = count == fixtures.Length
                        ? ledger.GetLocalization("Guidance.CommissionAllClaimed").Format(fixtures.Length)
                        : ledger.GetLocalization("Guidance.CommissionProgress").Format(count, fixtures.Length);
                    check(guidance.Contains(expected, StringComparison.Ordinal) && !guidance.Contains("CommissionAllClaimed")
                        && (count == 0 ? guidance.Contains(none) : !guidance.Contains(none))
                        && DownedBossSystem.ClaimedCommissions.SetEquals(ids) && DownedBossSystem.SectReputation == reputation,
                        $"native {culture} ledger shows {count}/{fixtures.Length} registered claims after loading, ignoring an unknown legacy ID");
                }
                world.LoadWorldData(new TagCompound());
                var first = fixtures[0];
                string locked = Language.GetTextValue("Mods.XianXia.NPCs.Commission.LedgerInitialLocked",
                    Language.GetTextValue($"Mods.XianXia.NPCs.{first.Npc}.DisplayName"),
                    Language.GetTextValue(CultivationBossNames.DisplayKey(first.Boss)));
                check(SectLedger.GetNextGuidance(reader).Contains(locked, StringComparison.Ordinal)
                    && !locked.Contains("Mods.XianXia.") && !locked.Contains("{"),
                    $"native {culture} ledger identifies the first locked commission's resident and boss");
                reader.Center = new Vector2(-100, -100);
                var apprentice = ModContent.GetInstance<HerbSectApprentice>();
                string housing = SectLedger.CommissionHousing(apprentice, reader);
                check(housing.Length > 0 && SectLedger.GetNextGuidance(reader).Contains(locked + "\n" + housing, StringComparison.Ordinal),
                    $"native {culture} ledger pairs a locked commission with the resident's housing guidance when no location can be shown");
                reader.Center = Vector2.Zero;
                reader.ghost = true;
                check(!SectLedger.GetNextGuidance(reader).Contains(locked, StringComparison.Ordinal),
                    $"native {culture} ledger suppresses the locked commission hint for spectators");
                reader.ghost = false;
                DownedBossSystem.DownedBosses.Add(fixtures[1].Boss);
                string ready = CultivationTownNPC.InitialCommissionLedgerGuidance(reader);
                check(ready.Length > 0 && SectLedger.GetNextGuidance(reader).Contains(ready, StringComparison.Ordinal)
                    && !SectLedger.GetNextGuidance(reader).Contains(locked, StringComparison.Ordinal)
                    && DownedBossSystem.ClaimedCommissions.Count == 0,
                    $"native {culture} ledger prioritizes an available initial commission without claiming it");
                world.LoadWorldData(new TagCompound());
                DownedBossSystem.TryClaimCommission(first.Id, first.Reputation);
                var second = fixtures[1];
                string nextInitial = Language.GetTextValue("Mods.XianXia.NPCs.Commission.LedgerInitialLocked",
                    Language.GetTextValue($"Mods.XianXia.NPCs.{second.Npc}.DisplayName"),
                    Language.GetTextValue(CultivationBossNames.DisplayKey(second.Boss)));
                string blocked = FollowupCommissions.LedgerGuidance(reader, out string contact);
                string combined = SectLedger.GetNextGuidance(reader);
                check(contact == null && blocked.Length > 0
                    && combined.Contains(blocked + "\n" + nextInitial, StringComparison.Ordinal)
                    && !combined.Contains(locked, StringComparison.Ordinal),
                    $"native {culture} ledger keeps the followup blocker and identifies the next unclaimed initial commission");
                foreach (var initial in fixtures.Where(quest => quest.Prior.Length == 0))
                    DownedBossSystem.ClaimedCommissions.Add(initial.Id);
                reader.Center = new Vector2(-100, -100);
                string followupHousing = SectLedger.CommissionHousing(apprentice, reader);
                check(SectLedger.GetNextGuidance(reader).Contains(blocked + "\n" + followupHousing, StringComparison.Ordinal),
                    $"native {culture} ledger offers housing for the first blocked followup when all initial commissions are claimed");
                reader.ghost = true;
                check(!SectLedger.GetNextGuidance(reader).Contains(followupHousing, StringComparison.Ordinal),
                    $"native {culture} ledger hides the blocked followup location from spectators");
                reader.ghost = false;
                reader.Center = Vector2.Zero;
                foreach (var initial in fixtures.Where(quest => quest.Prior.Length == 0 && quest.Id != first.Id))
                    DownedBossSystem.ClaimedCommissions.Remove(initial.Id);
                var flags = (Main.hardMode, NPC.downedPlantBoss);
                var state = reader.GetModPlayer<XianXiaPlayer>();
                try
                {
                    Main.hardMode = NPC.downedPlantBoss = true;
                    state.cultivationStage = CultivationStage.NascentSoul;
                    DownedBossSystem.DownedBosses.Add(fixtures[5].Boss);
                    string followup = FollowupCommissions.LedgerGuidance(reader, out contact);
                    string claimable = SectLedger.GetNextGuidance(reader);
                    check(contact == first.Npc && claimable.Contains(followup, StringComparison.Ordinal)
                        && !claimable.Contains(nextInitial, StringComparison.Ordinal)
                        && DownedBossSystem.ClaimedCommissions.SetEquals(new[] { first.Id }),
                        $"native {culture} ledger prioritizes a newly available followup over the next locked initial commission");
                }
                finally
                {
                    (Main.hardMode, NPC.downedPlantBoss) = flags;
                    state.cultivationStage = CultivationStage.None;
                }
            }
        }
        finally
        {
            world.LoadWorldData(saved);
            LanguageManager.Instance.SetLanguage(cultureBefore);
        }
    }

    private static (string Npc,string Id,string Boss,int Reputation,string Reward1,int Stack1,string Reward2,int Stack2,string Prior,int PriorReputation)[] CommissionQuestFixtures() => new[]{
            ("HerbSectApprentice","herb_sect_apprentice_garden","garden_warden",8,"GreenwoodRoot",10,"SpringReturnPill",3,"",0),
            ("WanderingArtificer","wandering_artificer_furnace","black_furnace_iron_golem",8,"FurnaceSlagIron",10,"ArtifactBlankShard",3,"",0),
            ("TribulationObserver","tribulation_observer_thunder","thunder_marsh_jiao",12,"TribulationCloudDew",8,"TribulationResistingPill",3,"",0),
            ("ArchiveScrollSpirit","archive_scroll_spirit_trial","formless_sword_soul",16,"SectTrialToken",2,"OldHeavenDaoScroll",1,"",0),
            ("FallenHeavenMessenger","fallen_heaven_messenger_tablet","heaven_tablet_guardian",24,"HeavenDaoFragment",6,"BrokenHeavenDecree",1,"",0),
            ("HerbSectApprentice","herb_sect_apprentice_king","greenwood_medicine_king_echo",12,"QiRecoveryPill",5,"WindStepPill",3,"herb_sect_apprentice_garden",8),
            ("WanderingArtificer","wandering_artificer_sword","formless_sword_soul",16,"ArtifactQuenchingCrystal",2,"ArtifactBlankShard",6,"wandering_artificer_furnace",8),
            ("TribulationObserver","tribulation_observer_inspector","broken_heaven_inspector",18,"ThunderBurstPill",3,"TribulationResistingPill",4,"tribulation_observer_thunder",12),
            ("ArchiveScrollSpirit","archive_scroll_spirit_moon","moonbone_immortal",24,"ArchiveRemnantLight",4,"ColdMoonDust",6,"archive_scroll_spirit_trial",16),
            ("FallenHeavenMessenger","fallen_heaven_messenger_core","old_heaven_dao_core",30,"HeavenDaoFragment",8,"QiRecoveryPill",6,"fallen_heaven_messenger_tablet",24)};

    private static void AuditCommissionCapacity(Action<bool,string> check)
    {
        Player[] originals=Main.player.Take(2).ToArray();int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;
        int slot=Enumerable.Range(0,Main.maxNPCs).First(i=>!Main.npc[i].active);NPC oldNpc=Main.npc[slot];Item[] items=(Item[])Main.item.Clone();int[] reuse=(int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        bool hard=Main.hardMode,plant=NPC.downedPlantBoss,golem=NPC.downedGolemBoss,moon=NPC.downedMoonlord;
        var clients=(RemoteClient[])Netplay.Clients.Clone();var world=ModContent.GetInstance<DownedBossSystem>();var saved=new TagCompound();world.SaveWorldData(saved);var mod=ModContent.GetInstance<global::XianXia.XianXia>();
        var quests=CommissionQuestFixtures();
        int Type(string name)=>mod.Find<ModItem>(name).Type;
        int Count(Player actor,int type)=>actor.inventory.Take(58).Where(i=>i.type==type).Sum(i=>i.stack)+Main.item.Take(Main.maxItems).Where(i=>i.active&&i.type==type).Sum(i=>i.stack)
            + actor.GetModPlayer<CommissionRewardPlayer>().PendingRewards.Where(i => i.type == type).Sum(i => i.stack);
        try {
            for(int i=0;i<Netplay.Clients.Length;i++)Netplay.Clients[i]=new RemoteClient {Id=i,Socket=new AuditOutputSocket(),State=0};
            Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
            foreach(int netMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(bool fullInventory in new[]{false,true})foreach(var q in quests)for(int capacity=0;capacity<6;capacity++) {
                Main.netMode=netMode;Main.myPlayer=Main.maxPlayers;Main.rand=new Terraria.Utilities.UnifiedRandom(329);world.LoadWorldData(new TagCompound());DownedBossSystem.DownedBosses.Add(q.Item3);
                if(q.Item9.Length>0)DownedBossSystem.TryClaimCommission(q.Item9,q.Item10);int reputation=DownedBossSystem.SectReputation;
                var actor=new Player {whoAmI=0,active=true,statLife=100};actor.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX*8,400);Main.player[0]=actor;actor.GetModPlayer<XianXiaPlayer>().cultivationStage=CultivationStage.DaoSevering;
                if(fullInventory)for(int i=0;i<58;i++)actor.inventory[i]=new Item(ItemID.DirtBlock,9999);
                Main.npc[slot]=new NPC {whoAmI=slot};Main.npc[slot].SetDefaults(mod.Find<ModNPC>(q.Item1).Type);Main.npc[slot].whoAmI=slot;Main.npc[slot].active=true;Main.npc[slot].Center=actor.Center;actor.SetTalkNPC(slot);
                var town=(CultivationTownNPC)Main.npc[slot].ModNPC;
                for(int i=0;i<Main.item.Length;i++){Main.item[i]=new Item(ItemID.DirtBlock);Main.item[i].whoAmI=i;Main.item[i].active=i<Main.maxItems;}Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                int free=capacity==0?0:capacity==1?1:capacity==5?3:2;
                for(int i=0;i<free;i++)Main.item[i].active=false;
                if(capacity>=3)Main.timeItemSlotCannotBeReusedFor[0]=10;if(capacity==4)Main.timeItemSlotCannotBeReusedFor[1]=10;
                bool ready=netMode==NetmodeID.SinglePlayer||capacity==2||capacity==5;
                Main.myPlayer=netMode==NetmodeID.SinglePlayer?0:Main.maxPlayers;
                if (capacity == 0 && netMode == NetmodeID.SinglePlayer && !fullInventory)
                {
                    var priorClaims = DownedBossSystem.ClaimedCommissions.ToArray();
                    var contactNpc = Main.npc[slot];
                    var position = contactNpc.Center;
                    try
                    {
                        if (q.Prior.Length > 0)
                            foreach (var initial in quests.Where(c => c.Prior.Length == 0))
                                DownedBossSystem.ClaimedCommissions.Add(initial.Id);
                        const string prefix = "Mods.XianXia.Items.SectLedger.Guidance.";
                        string Location(string direction) => Language.GetTextValue(prefix + "CommissionLocation",
                            Lang.GetNPCNameValue(town.Type), direction);
                        string here = Location(Language.GetTextValue(prefix + "SupplyHere"));
                        string right = Location(Language.GetTextValue(prefix + "SupplyRight", 12));
                        check(!here.Contains("Mods.") && SectLedger.GetNextGuidance(actor).Contains(here),
                            $"native commission locates ready contact {q.Id}");
                        if (q.Npc == nameof(HerbSectApprentice) && q.Prior.Length == 0)
                        {
                            DownedBossSystem.DownedBosses.Remove(q.Boss);
                            try
                            {
                                string locked = CultivationTownNPC.NextLockedInitialCommission(actor, out string lockedContact);
                                check(lockedContact == q.Npc && SectLedger.GetNextGuidance(actor).Contains(locked + "\n" + here, StringComparison.Ordinal),
                                    "native locked commission still locates an existing resident");
                            }
                            finally { DownedBossSystem.DownedBosses.Add(q.Boss); }
                        }
                        contactNpc.Center = position + new Microsoft.Xna.Framework.Vector2(192, 0);
                        string moved = SectLedger.GetNextGuidance(actor);
                        check(moved.Contains(right) && !moved.Contains(here), $"native commission tracks movement {q.Id}");
                        int alternateSlot = Enumerable.Range(0, Main.maxNPCs).First(index => index != slot && !Main.npc[index].active);
                        NPC previousAlternate = Main.npc[alternateSlot];
                        try {
                            Main.npc[alternateSlot] = new NPC { active = true, townNPC = true, type = town.Type, life = 1,
                                Center = position - new Vector2(64, 0) };
                            string left = Location(Language.GetTextValue(prefix + "SupplyLeft", 4));
                            check(SectLedger.GetNextGuidance(actor).Contains(left),
                                $"native commission locator prefers the nearer living resident: {q.Id}");
                            Main.npc[alternateSlot].Center = new Vector2(float.NaN, 0);
                            check(SectLedger.GetNextGuidance(actor).Contains(right),
                                $"native commission locator skips a resident with invalid coordinates: {q.Id}");
                            Main.npc[alternateSlot] = null;
                            check(SectLedger.GetNextGuidance(actor).Contains(right),
                                $"native commission locator skips an unavailable NPC slot: {q.Id}");
                        } finally { Main.npc[alternateSlot] = previousAlternate; }
                        contactNpc.active = false;
                        string absent = SectLedger.GetNextGuidance(actor);
                        string housing = SectLedger.CommissionHousing(town, actor);
                        check(!absent.Contains(right) && housing.Length > 0 && absent.Contains(housing) && !moved.Contains(housing),
                            $"native commission replaces absent contact with housing guidance {q.Id}");
                    }
                    finally
                    {
                        contactNpc.active = true;
                        contactNpc.Center = position;
                        DownedBossSystem.ClaimedCommissions.Clear();
                        DownedBossSystem.ClaimedCommissions.UnionWith(priorClaims);
                    }
                }
                if (capacity == 0 && netMode == NetmodeID.SinglePlayer && !fullInventory && q.Prior.Length > 0)
                {
                    var originalCulture = Language.ActiveCulture;
                    try
                    {
                        foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                        {
                            LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                            string contact = Lang.GetNPCNameValue(town.Type);
                            string rewards = $"{Lang.GetItemNameValue(Type(q.Reward1))} ×{q.Stack1}, {Lang.GetItemNameValue(Type(q.Reward2))} ×{q.Stack2}";
                            string expected = Language.GetTextValue($"Mods.XianXia.FollowupCommissions.{q.Npc}.Ready", rewards, q.Reputation);
                            string ledger = Language.GetTextValue("Mods.XianXia.FollowupCommissions.Feedback.LedgerEntry", contact, expected);
                            string firstCommission = CultivationTownNPC.InitialCommissionLedgerGuidance(actor);
                            string guidance = SectLedger.GetNextGuidance(actor);
                            check(FollowupCommissions.Hint(q.Npc, actor).TrimStart() == expected
                                && FollowupCommissions.LedgerGuidance(actor) == ledger
                                && guidance.Contains(firstCommission.Length > 0 ? firstCommission : ledger, StringComparison.Ordinal)
                                && ledger.Contains(contact) && ledger.Contains(rewards) && !ledger.Contains("Mods.XianXia.")
                                && DownedBossSystem.SectReputation == reputation && !DownedBossSystem.ClaimedCommissions.Contains(q.Id),
                                $"native {q.Npc} ledger identifies the follow-up contact and previews its rewards in {culture}");
                        }
                    }
                    finally
                    {
                        LanguageManager.Instance.SetLanguage(originalCulture);
                    }
                }
                if (capacity == 2 && netMode == NetmodeID.SinglePlayer && !fullInventory && q.Prior.Length == 0)
                {
                    const string prefix = "Mods.XianXia.NPCs.Commission.";
                    string amounts = $"{Lang.GetItemNameValue(Type(q.Reward1))} ×{q.Stack1}, {Lang.GetItemNameValue(Type(q.Reward2))} ×{q.Stack2}";
                    string preview = Language.GetTextValue(prefix + "InitialRewards", amounts, q.Reputation);
                    string readyText = Language.GetTextValue(prefix + "ReadyForClaim");
                    string readyChat = town.GetChat();
                    string npcName = Lang.GetNPCNameValue(town.Type);
                    string ledgerHint = Language.GetTextValue(prefix + "LedgerInitialReady", npcName, preview);
                    check(SectLedger.GetNextGuidance(actor).Contains(ledgerHint)
                        && ledgerHint.Contains(npcName) && ledgerHint.Contains(preview) && !ledgerHint.Contains("Mods.XianXia."),
                        $"native {q.Npc} ledger names the actual NPC and shows the same initial reward preview as dialogue");
                    if (q.Npc == nameof(WanderingArtificer))
                    {
                        DownedBossSystem.DownedBosses.Add("garden_warden");
                        string earlier = CultivationTownNPC.InitialCommissionLedgerGuidance(actor);
                        check(earlier.Contains(Lang.GetNPCNameValue(ModContent.NPCType<HerbSectApprentice>()))
                            && !earlier.Contains(npcName),
                            "native ledger keeps its original initial-commission priority when more than one is ready");
                        DownedBossSystem.DownedBosses.Remove("garden_warden");
                    }
                    DownedBossSystem.DownedBosses.Remove(q.Boss);
                    string lockedChat = town.GetChat();
                    NetworkText blocked = town.ClaimCommissionOnServer(actor);
                    using var wire = new MemoryStream();
                    using var writer = new BinaryWriter(wire);
                    blocked.Serialize(writer);
                    writer.Flush();
                    var originalCulture = Language.ActiveCulture;
                    try
                    {
                        foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                        {
                            LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                            wire.Position = 0;
                            using var reader = new BinaryReader(wire, System.Text.Encoding.UTF8, leaveOpen: true);
                            string decoded = NetworkText.Deserialize(reader).ToString();
                            string bossName = Language.GetTextValue(CultivationBossNames.DisplayKey(q.Boss));
                            string rewards = $"{Lang.GetItemNameValue(Type(q.Reward1))} ×{q.Stack1}, {Lang.GetItemNameValue(Type(q.Reward2))} ×{q.Stack2}";
                            string rewardText = Language.GetTextValue(prefix + "InitialRewards", rewards, q.Reputation);
                            check(decoded.Contains(bossName, StringComparison.Ordinal) && decoded.Contains(rewardText, StringComparison.Ordinal)
                                && !decoded.Contains("Mods.XianXia.") && town.GetChat().Contains(decoded, StringComparison.Ordinal),
                                $"native {q.Npc} initial refusal and dialogue agree on boss and rewards in {culture}");
                        }
                    }
                    finally
                    {
                        LanguageManager.Instance.SetLanguage(originalCulture);
                    }
                    check(!SectLedger.GetNextGuidance(actor).Contains(ledgerHint),
                        $"native {q.Npc} is absent from ready ledger guidance before its initial boss is defeated");
                    DownedBossSystem.DownedBosses.Add(q.Boss);
                    check(readyChat.Contains(preview) && readyChat.Contains(readyText) && lockedChat.Contains(preview)
                        && lockedChat.Contains(blocked.ToString(), StringComparison.Ordinal) && !lockedChat.Contains(readyText)
                        && DownedBossSystem.SectReputation == reputation && !DownedBossSystem.ClaimedCommissions.Contains(q.Id),
                        $"native {q.Npc} previews the initial rewards in both locked and ready dialogue without claiming");
                }
                if (netMode == NetmodeID.SinglePlayer) Main.myPlayer = actor.whoAmI;
                bool oneSlot = capacity == 1 && netMode == NetmodeID.SinglePlayer && fullInventory;
                if (oneSlot)
                {
                    actor.inventory[0].TurnToAir();
                    actor.GetModPlayer<CommissionRewardPlayer>().Queue(new Item(ItemID.DirtBlock));
                }
                var response=town.ClaimCommissionOnServer(actor);
                int first=Type(q.Item5),second=Type(q.Item7);
                if (oneSlot)
                {
                    var queue = actor.GetModPlayer<CommissionRewardPlayer>().PendingRewards;
                    check(queue.Count == 2 && queue[0].type == ItemID.DirtBlock && queue[1].type == second
                        && actor.inventory[0].type == first
                        && response.ToString().EndsWith(Language.GetTextValue("Mods.XianXia.NPCs.Commission.Queued", 1), StringComparison.Ordinal),
                        $"native receipt counts only newly queued stacks when one reward fits: {q.Id}");
                }
                if (capacity == 0 && netMode == NetmodeID.SinglePlayer)
                {
                    check(DownedBossSystem.ClaimedCommissions.Contains(q.Id)
                        && actor.GetModPlayer<CommissionRewardPlayer>().PendingRewards.Count == (fullInventory ? 2 : 0)
                        && Main.item.Take(Main.maxItems).All(item => item.active && item.type == ItemID.DirtBlock),
                        $"native single-player commission delivers or queues both rewards even when all world item slots are occupied: {q.Id}/{fullInventory}");
                }
                if (capacity == 2 && netMode == NetmodeID.SinglePlayer)
                {
                    string notice = fullInventory
                        ? Language.GetTextValue("Mods.XianXia.NPCs.Commission.Queued", 2)
                        : Language.GetTextValue("Mods.XianXia.NPCs.Commission.Delivered");
                    check(response.ToString().EndsWith(notice, StringComparison.Ordinal) && !notice.Contains("Mods.XianXia.")
                        && !response.ToString().Contains(Language.GetTextValue("Mods.XianXia.NPCs.Commission.Dropped")),
                        $"native local receipt describes inventory or queued stacks for this claim: {q.Id}/{fullInventory}");
                    var delivered = (First: actor.inventory.Take(58).Where(item => item.type == first).Sum(item => item.stack),
                        Second: actor.inventory.Take(58).Where(item => item.type == second).Sum(item => item.stack));
                    check(delivered == (fullInventory ? (0, 0) : (q.Stack1, q.Stack2)),
                        $"native single-player commission stores both rewards when inventory is available: {q.Id}/{fullInventory}");
                    if (fullInventory)
                    {
                        var pending = actor.GetModPlayer<CommissionRewardPlayer>();
                        check(pending.PendingRewards.Count == 2 && Main.item.Take(Main.maxItems).All(item => !item.active || item.type == ItemID.DirtBlock),
                            "native single-player overflow remains with the character instead of becoming a world drop");
                        AuditCommissionRewardPlayerFiles(check, actor, q.Id, first, q.Stack1, second, q.Stack2);
                    }
                }
                if (capacity == 2 && netMode == NetmodeID.Server && !fullInventory)
                {
                    bool chinese = Language.ActiveCulture == GameCulture.FromCultureName(GameCulture.CultureName.Chinese);
                    string reminder = chinese ? "若有掉落，请在离开世界前拾取。" : "Pick up any dropped rewards before leaving the world.";
                    check(response.ToString().EndsWith(reminder, StringComparison.Ordinal),
                        $"native localized commission receipt reminds its claimant to collect drops before leaving: {q.Id}");
                }
                if (capacity == 2 && netMode == NetmodeID.SinglePlayer && !fullInventory && q.Prior.Length == 0)
                {
                    string rewards = $"{Lang.GetItemNameValue(first)} ×{q.Stack1}, {Lang.GetItemNameValue(second)} ×{q.Stack2}";
                    string expected = Language.GetTextValue($"Mods.XianXia.NPCs.Commission.{q.Npc}.Claimed",
                        q.Reputation, reputation + q.Reputation, rewards, Language.GetTextValue("Mods.XianXia.NPCs.Commission.Delivered"));
                    check(response.ToString() == expected && expected.Contains(rewards)
                        && !town.GetChat().Contains(Language.GetTextValue("Mods.XianXia.NPCs.Commission.ReadyForClaim"))
                        && CultivationTownNPC.InitialCommissionLedgerGuidance(actor).Length == 0,
                        $"native {q.Npc} initial commission receipt lists the rewards that were actually delivered");
                }
                check(DownedBossSystem.ClaimedCommissions.Contains(q.Item2)==ready&&DownedBossSystem.SectReputation==reputation+(ready?q.Item4:0),"native commission claim and reputation commit only when every reward has reusable capacity");
                check(Count(actor,first)==(ready?q.Item6:0)&&Count(actor,second)==(ready?q.Item8:0),"native actual commission rewards are exact across inventory and world drops without partial delivery");
                check(Main.item.Take(Main.maxItems).Count(i=>i.active&&i.type==ItemID.DirtBlock)==Main.maxItems-free,"native commission claim never replaces existing world drops under capacity pressure");
                if(!ready) {
                    int missingSlots = 2 - free + (capacity >= 3 ? 1 : 0) + (capacity == 4 ? 1 : 0);
                    check(response.ToString()==NetworkText.FromKey("Mods.XianXia.NPCs.Commission.RewardsBusy", missingSlots).ToString()
                        && !response.ToString().Contains("{0}"),"native insufficient reward capacity reports the exact deficit and unclaimed retry guidance");
                    for(int i=0;i<2;i++){Main.item[i].active=false;Main.timeItemSlotCannotBeReusedFor[i]=0;}
                    town.ClaimCommissionOnServer(actor);
                    check(DownedBossSystem.ClaimedCommissions.Contains(q.Item2)&&DownedBossSystem.SectReputation==reputation+q.Item4&&Count(actor,first)==q.Item6&&Count(actor,second)==q.Item8,"native freeing item capacity lets the same commission deliver fully exactly once");
                }
                town.ClaimCommissionOnServer(actor);
                Main.myPlayer=Main.maxPlayers;var other=new Player {whoAmI=1,active=true,statLife=100};other.Center=actor.Center;Main.player[1]=other;other.GetModPlayer<XianXiaPlayer>().cultivationStage=CultivationStage.DaoSevering;other.SetTalkNPC(slot);town.ClaimCommissionOnServer(other);
                check(DownedBossSystem.SectReputation==reputation+q.Item4&&Count(actor,first)==q.Item6&&Count(actor,second)==q.Item8&&other.inventory.Take(58).All(i=>i.IsAir),"native repeat and second participant commission claims cannot duplicate rewards or reputation");
            }
        } finally {
            for(int i=0;i<items.Length;i++)Main.item[i]=items[i];reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor,0);Main.npc[slot]=oldNpc;for(int i=0;i<2;i++)Main.player[i]=originals[i];Main.netMode=mode;Main.myPlayer=local;Main.rand=random;clients.CopyTo(Netplay.Clients,0);world.LoadWorldData(saved);
            Main.hardMode=hard;NPC.downedPlantBoss=plant;NPC.downedGolemBoss=golem;NPC.downedMoonlord=moon;
        }
        check(Main.player.Take(2).SequenceEqual(originals)&&Main.item.SequenceEqual(items)&&Main.timeItemSlotCannotBeReusedFor.SequenceEqual(reuse),"native commission audit restores all item slots reuse timers and both participants");
    }

    private static void AuditCommissionRewardPlayerFiles(Action<bool, string> check, Player actor, string quest,
        int first, int firstCount, int second, int secondCount)
    {
        string directory = Path.Combine(Main.SavePath, "XianXia", "CommissionRewardCharacters");
        Directory.CreateDirectory(directory);
        Player Reload(Player source, string stage)
        {
            string path = Path.Combine(directory, quest + "-" + stage + ".plr");
            WriteCultivationPlayerFiles(source, path);
            check(new FileInfo(path).Length > 0 && new FileInfo(Path.ChangeExtension(path, ".tplr")).Length > 0,
                $"native commission character writes the paired files: {quest}/{stage}");
            Player player = Player.LoadPlayer(path, false).Player;
            check(player.GetModPlayer<CommissionRewardPlayer>().WorldToken().SequenceEqual(
                source.GetModPlayer<CommissionRewardPlayer>().WorldToken()), "character reload preserves its world recovery credential");
            player.whoAmI = actor.whoAmI;
            player.active = true;
            Main.player[player.whoAmI] = player;
            return player;
        }

        try
        {
            Player reloaded = Reload(actor, "full");
            var pending = reloaded.GetModPlayer<CommissionRewardPlayer>();
            pending.TryDeliver();
            check(pending.PendingRewards.Count == 2 && reloaded.inventory[0].type == ItemID.DirtBlock,
                "native character reload keeps both rewards while inventory is still full");
            var ledger = ModContent.GetInstance<SectLedger>();
            string PendingHint(params (int Type, int Stack)[] rewards) => ledger.GetLocalization("Guidance.CommissionPendingInventory")
                .Format(CommissionRewards.Describe(rewards).ToString());
            string full = PendingHint((first, firstCount), (second, secondCount));
            check(SectLedger.GetNextGuidance(reloaded).Contains(full, StringComparison.Ordinal)
                && !full.Contains("Mods.XianXia.") && pending.PendingRewards.Count == 2,
                "native ledger reads both stored commission rewards without delivering or consuming either one");
            Item nearFull = reloaded.inventory[0] = new Item(first);
            nearFull.stack = nearFull.maxStack - 1;
            reloaded.ghost = true;
            pending.TryDeliver();
            check(pending.PendingRewards.Count == 2 && pending.PendingRewards[0].stack == firstCount
                && nearFull.stack == nearFull.maxStack - 1 && !SectLedger.GetNextGuidance(reloaded).Contains(full, StringComparison.Ordinal),
                "native spectator neither receives stored rewards into a mergeable stack nor sees the queue");
            reloaded.ghost = false;
            pending.TryDeliver();
            string remainder = PendingHint((first, firstCount - 1), (second, secondCount));
            check(nearFull.stack == nearFull.maxStack && pending.PendingRewards.Count == 2
                && pending.PendingRewards[0].stack == firstCount - 1 && pending.PendingRewards[1].stack == secondCount
                && SectLedger.GetNextGuidance(reloaded).Contains(remainder, StringComparison.Ordinal),
                "native ledger reports the exact remaining quantity after a single unit merges into a full backpack");
            reloaded = Reload(reloaded, "partial-stack");
            pending = reloaded.GetModPlayer<CommissionRewardPlayer>();
            pending.TryDeliver();
            check(pending.PendingRewards.Count == 2 && pending.PendingRewards[0].stack == firstCount - 1
                && SectLedger.GetNextGuidance(reloaded).Contains(remainder, StringComparison.Ordinal),
                "native partial stack delivery persists only the remaining reward after character reload");
            reloaded = Reload(actor, "full");
            pending = reloaded.GetModPlayer<CommissionRewardPlayer>();
            reloaded.inventory[0].TurnToAir();
            pending.TryDeliver();
            check(pending.PendingRewards.Count == 1 && reloaded.inventory[0].type == first && reloaded.inventory[0].stack == firstCount,
                "native reloaded overflow delivers the first exact reward when one backpack slot opens");

            reloaded = Reload(reloaded, "partial");
            pending = reloaded.GetModPlayer<CommissionRewardPlayer>();
            check(pending.PendingRewards.Count == 1 && pending.PendingRewards[0].type == second
                && pending.PendingRewards[0].stack == secondCount, "native partial character save retains only the remaining reward");
            string partial = PendingHint((second, secondCount));
            check(SectLedger.GetNextGuidance(reloaded).Contains(partial, StringComparison.Ordinal)
                && !SectLedger.GetNextGuidance(reloaded).Contains(full, StringComparison.Ordinal),
                "native ledger reports only the reward remaining after inventory delivery and reload");
            Main.netMode = NetmodeID.MultiplayerClient;
            try
            {
                check(!SectLedger.GetNextGuidance(reloaded).Contains(partial, StringComparison.Ordinal),
                    "native ledger does not advertise the single-player delivery queue in multiplayer");
            }
            finally { Main.netMode = NetmodeID.SinglePlayer; }
            reloaded.inventory[1].TurnToAir();
            pending.TryDeliver();
            reloaded = Reload(reloaded, "delivered");
            pending = reloaded.GetModPlayer<CommissionRewardPlayer>();
            pending.TryDeliver();
            check(pending.PendingRewards.Count == 0 && reloaded.inventory.Where(item => item.type == first).Sum(item => item.stack) == firstCount
                && reloaded.inventory.Where(item => item.type == second).Sum(item => item.stack) == secondCount,
                "native delivered character save restores both earned rewards without re-queuing either one");
            check(!SectLedger.GetNextGuidance(reloaded).Contains(partial, StringComparison.Ordinal),
                "native ledger clears stored reward guidance after delivery");
        }
        finally { Main.player[actor.whoAmI] = actor; }
    }
}
