using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.Localization;
using XianXia.Content.Items.Guides;
using XianXia.Content.NPCs.Town;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private static readonly (string Contact, string Boss, int Rep, string A, int Left, string B, int Right)[] Contracts =
    {
        ("HerbSectApprentice", "garden_warden", 8, "GreenwoodRoot", 10, "SpringReturnPill", 3),
        ("WanderingArtificer", "black_furnace_iron_golem", 8, "FurnaceSlagIron", 10, "ArtifactBlankShard", 3),
        ("TribulationObserver", "thunder_marsh_jiao", 12, "TribulationCloudDew", 8, "TribulationResistingPill", 3),
        ("ArchiveScrollSpirit", "formless_sword_soul", 16, "SectTrialToken", 2, "OldHeavenDaoScroll", 1),
        ("FallenHeavenMessenger", "heaven_tablet_guardian", 24, "HeavenDaoFragment", 6, "BrokenHeavenDecree", 1),
        ("HerbSectApprentice", "greenwood_medicine_king_echo", 12, "QiRecoveryPill", 5, "WindStepPill", 3),
        ("WanderingArtificer", "formless_sword_soul", 16, "ArtifactQuenchingCrystal", 2, "ArtifactBlankShard", 6),
        ("TribulationObserver", "broken_heaven_inspector", 18, "ThunderBurstPill", 3, "TribulationResistingPill", 4),
        ("ArchiveScrollSpirit", "moonbone_immortal", 24, "ArchiveRemnantLight", 4, "ColdMoonDust", 6),
        ("FallenHeavenMessenger", "old_heaven_dao_core", 30, "HeavenDaoFragment", 8, "QiRecoveryPill", 6)
    };
    private static readonly int[] CommissionStages = { 5, 5, 6, 7, 7 };
    private static void SetCommissionStage(int stage)
    {
        foreach (var player in Main.player.Take(2))
        {
            var state = player.GetModPlayer<XianXiaPlayer>();
            state.ApplySnapshot(state.CaptureSnapshot() with { Stage = (byte)stage, Discovered = true,
                Energy = 0, ClearedStages = (ushort)((1 << (stage + 1)) - 8) });
            state.SyncPlayer(-1, -1, false);
        }
    }
    private int commissionStep, commissionRep, rewardA, rewardB;
    private int unavailableCommissionTicks;
    private bool commissionHousingChecked;
    private bool bossChecked, bossReady;
    private readonly int[,] originalRewards = new int[2, 2];
    private static int RewardCount(int owner, int type) =>
        Main.player[owner].inventory.Take(58).Where(i => i.type == type).Sum(i => i.stack);

    private void CheckCommissions(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead)) return;
        var c = Contracts[commissionStep];
        bool followup = commissionStep >= 5;
        int stage = followup ? CommissionStages[commissionStep - 5] : 0;
        Vector2 center = new(Main.spawnTileX * 16, (Main.spawnTileY - 12) * 16);
        if (!server)
        {
            var local = Main.LocalPlayer;
            local.Center = center + new Vector2(Main.myPlayer == 0 ? -36 : 36, 0);
            local.velocity = Vector2.Zero;
            local.fallStart = Main.spawnTileY - 12;
            local.immune = true;
            local.immuneTime = 2;
            if (wormTicks % 10 == 0) NetMessage.SendData(MessageID.PlayerControls, number: Main.myPlayer);
        }
        if (!server && !recoveryProbe && commissionStep == 0 && !commissionHousingChecked)
        {
            var apprentice = ModContent.GetInstance<HerbSectApprentice>();
            string housing = SectLedger.CommissionHousing(apprentice, Main.LocalPlayer);
            if (NPC.AnyNPCs(apprentice.Type) || !SectLedger.GetNextGuidance(Main.LocalPlayer).Contains(housing, System.StringComparison.Ordinal))
            {
                FailWipe("missing apprentice housing on the locked commission in the ledger");
                return;
            }
            commissionHousingChecked = true;
            Report($"Loopback locked commission housing {role} culture={Language.ActiveCulture.Name}");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, recoveryProbe ? "recovery-visit.enabled" : $"visit-{commissionStep}.enabled"))) return;
        int type = Mod.Find<ModNPC>(c.Contact).Type;
        if (++wormTicks == 1)
        {
            bossChecked = bossReady = false;
            rewardA = Mod.Find<ModItem>(c.A).Type;
            rewardB = Mod.Find<ModItem>(c.B).Type;
            if (server)
            {
                if (DownedBossSystem.ClaimedCommissions.Count != (recoveryReload ? 1 : commissionStep))
                { FailWipe("unexpected commission ledger"); return; }
                if (recoveryReload && !DownedBossSystem.DownedBosses.Contains(c.Boss))
                { FailWipe("missing commission boss after reload"); return; }
                if (followup)
                {
                    Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                    SetCommissionStage(stage - 1);
                }
                if (recoveryProbe) DownedBossSystem.MarkDowned(c.Boss);
                else NetMessage.SendData(MessageID.WorldData);
                if (!NPC.AnyNPCs(type))
                {
                    int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("LoopbackCommission"), (int)center.X, (int)center.Y, type);
                    if (slot >= Main.maxNPCs) { FailWipe("commission resident spawn"); return; }
                    NetMessage.SendData(MessageID.SyncNPC, number: slot);
                }
            }
        }
        var npc = Main.npc.FirstOrDefault(n => n.active && n.type == type);
        if (wormTicks > 1800) { FailWipe($"commission timeout {c.Contact} npc={npc?.whoAmI} chats={Main.player[0].talkNPC},{Main.player[1].talkNPC} rep={DownedBossSystem.SectReputation}"); return; }
        if (npc?.ModNPC is not CultivationTownNPC town || recoveryProbe && !DownedBossSystem.DownedBosses.Contains(c.Boss)) return;
        npc.Center = center;
        npc.velocity = Vector2.Zero;
        if (!server && Main.LocalPlayer.talkNPC != npc.whoAmI)
        {
            Main.LocalPlayer.SetTalkNPC(npc.whoAmI);
            Main.npcChatText = town.GetChat();
        }
        if (recoveryProbe) { CheckRecovery(server, town); return; }
        if (!matched)
        {
            if (wormTicks < 180 || server && Main.player.Take(2).Any(p => !town.CanInteractForCommission(p))) return;
            if (town.InitialClaimed != followup) { FailWipe("unexpected initial commission state"); return; }
            if (!server && commissionStep == 0)
            {
                Player local = Main.LocalPlayer;
                string location = ModContent.GetInstance<SectLedger>().GetLocalization("Guidance.CommissionLocation")
                    .Format(Lang.GetNPCNameValue(npc.type), NearbySupplyGuide.RelativeLocation(local.Center.ToTileCoordinates(), npc.Center.ToTileCoordinates()));
                string guidance = SectLedger.GetNextGuidance(local);
                if (!guidance.Contains(location, System.StringComparison.Ordinal)
                    || guidance.Contains(SectLedger.CommissionHousing(town, local), System.StringComparison.Ordinal))
                {
                    FailWipe("locked commission in the ledger did not switch from housing to resident location");
                    return;
                }
                Report($"Loopback locked commission resident {role} culture={Language.ActiveCulture.Name}");
            }
            for (int i = 0; i < 2; ++i)
            {
                originalRewards[i, 0] = RewardCount(i, rewardA);
                originalRewards[i, 1] = RewardCount(i, rewardB);
            }
            commissionRep = DownedBossSystem.SectReputation;
            matched = true;
            Report($"Loopback visit {role} step={commissionStep} npc={npc.whoAmI}");
        }
        if (followup && seeded < 2)
        {
            if (!File.Exists(Path.Combine(Main.SavePath, $"blocked-{commissionStep}.enabled"))) return;
            if (seeded == 0)
            {
                if (++stable == 1 && !server)
                {
                    Main.npcChatText = "Loopback pending";
                    string pendingShop = null;
                    town.OnChatButtonClicked(false, ref pendingShop);
                }
                if (stable < 60) return;
                if (DownedBossSystem.SectReputation != commissionRep || DownedBossSystem.ClaimedCommissions.Count != commissionStep ||
                    Main.player.Take(2).Any(p => (int)p.GetModPlayer<XianXiaPlayer>().cultivationStage != stage - 1 ||
                        RewardCount(p.whoAmI, rewardA) != originalRewards[p.whoAmI, 0] ||
                        RewardCount(p.whoAmI, rewardB) != originalRewards[p.whoAmI, 1]))
                { FailWipe($"premature commission {c.Contact}"); return; }
                if (!server && Main.npcChatText != FollowupCommissions.Hint(c.Contact, Main.LocalPlayer).Trim())
                {
                    if (stable > 240) FailWipe($"commission denial {c.Contact} text={Main.npcChatText}");
                    return;
                }
                Report($"Loopback blocked {role} step={commissionStep} stage={stage-1}");
                seeded = 1;
            }
            if (!File.Exists(Path.Combine(Main.SavePath, $"unlock-{commissionStep}.enabled"))) return;
            if (server) SetCommissionStage(stage);
            if (Main.player.Take(2).Any(p => (int)p.GetModPlayer<XianXiaPlayer>().cultivationStage != stage)) return;
            seeded = 2;
            stable = 0;
            Report($"Loopback unlocked {role} step={commissionStep} stage={stage}");
        }
        if (!bossReady)
        {
            if (!File.Exists(Path.Combine(Main.SavePath, $"gate-{commissionStep}.enabled"))) return;
            // The artificer's follow-up shares the archive's first boss in this world.
            bool shared = commissionStep == 6;
            if (!bossChecked)
            {
                if (DownedBossSystem.DownedBosses.Contains(c.Boss) != shared)
                { FailWipe($"unexpected boss state {c.Boss}"); return; }
                if (++stable == 1 && !server && !shared)
                {
                    Main.npcChatText = "Loopback pending";
                    string pendingShop = null;
                    town.OnChatButtonClicked(false, ref pendingShop);
                }
                if (stable < 60) return;
                if (DownedBossSystem.SectReputation != commissionRep || DownedBossSystem.ClaimedCommissions.Count != commissionStep ||
                    Main.player.Take(2).Any(p => RewardCount(p.whoAmI, rewardA) != originalRewards[p.whoAmI, 0] ||
                        RewardCount(p.whoAmI, rewardB) != originalRewards[p.whoAmI, 1]))
                { FailWipe($"premature boss reward {c.Contact}"); return; }
                if (!server && !shared)
                {
                    string boss = Language.GetTextValue(CultivationBossNames.DisplayKey(c.Boss));
                    string reason = followup ? Language.GetTextValue("Mods.XianXia.FollowupCommissions.Feedback.NeedBoss", boss)
                        : Language.GetTextValue($"Mods.XianXia.NPCs.Commission.{c.Contact}.Locked", boss);
                    if (!Main.npcChatText.Contains(reason))
                    {
                        if (stable > 240) FailWipe($"boss denial {c.Contact} text={Main.npcChatText}");
                        return;
                    }
                }
                Report($"Loopback gate {role} step={commissionStep} boss={c.Boss} shared={shared} rep={commissionRep}");
                bossChecked = true;
            }
            if (!File.Exists(Path.Combine(Main.SavePath, $"defeat-{commissionStep}.enabled"))) return;
            if (server) DownedBossSystem.MarkDowned(c.Boss);
            if (!DownedBossSystem.DownedBosses.Contains(c.Boss)) return;
            commissionRep = DownedBossSystem.SectReputation;
            stable = 0;
            bossReady = true;
            Report($"Loopback defeated {role} step={commissionStep} rep={commissionRep}");
        }
        if (!server && commissionStep == 0 && unavailableCommissionTicks < 30
            && File.Exists(Path.Combine(Main.SavePath, "unavailable-commission.enabled")))
        {
            const string unavailableKey = "Mods.XianXia.NPCs.Commission.Unavailable";
            if (unavailableCommissionTicks == 0)
            {
                Main.npcChatText = "Loopback pending";
                string shop = null;
                Player local = Main.LocalPlayer;
                bool previousNoItems = local.noItems;
                try
                {
                    local.noItems = true;
                    town.OnChatButtonClicked(false, ref shop);
                }
                finally { local.noItems = previousNoItems; }
                if (shop != null) { FailWipe("unavailable commission click opened the shop"); return; }
            }
            if (Main.npcChatText != Language.GetTextValue(unavailableKey)
                || DownedBossSystem.ClaimedCommissions.Count != 0 || DownedBossSystem.SectReputation != commissionRep)
            {
                FailWipe("unavailable commission click changed feedback or shared progress");
                return;
            }
            if (++unavailableCommissionTicks == 30)
                Report($"Loopback unavailable commission {role} step=0");
            return;
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"claim-{commissionStep}.enabled"))) return;
        if (++stable == 1 && !server)
        {
            if (town.InitialClaimed != followup) { FailWipe("late initial request"); return; }
            Main.npcChatText = "Loopback pending";
            string shop = null;
            town.OnChatButtonClicked(false, ref shop);
            town.OnChatButtonClicked(false, ref shop);
        }
        if (stable < 150 || !town.InitialClaimed) return;
        // The second request supersedes the first locally. Both clients must see a settled claim.
        if (!server)
        {
            string reply = followup ? $"Mods.XianXia.FollowupCommissions.{c.Contact}.Completed" : "Mods.XianXia.NPCs.Commission.AlreadyClaimed";
            if (Main.npcChatText != Terraria.Localization.Language.GetTextValue(reply))
            {
                if (stable > 300) FailWipe($"commission reply {c.Contact} text={Main.npcChatText}");
                return;
            }
            Report($"Loopback settled {role} step={commissionStep}");
        }
        if (DownedBossSystem.SectReputation != commissionRep + c.Rep ||
            DownedBossSystem.ClaimedCommissions.Count != commissionStep + 1)
        { FailWipe($"commission progress {c.Contact}"); return; }
        string Counts(int i) => $"{RewardCount(i, rewardA) - originalRewards[i, 0]},{RewardCount(i, rewardB) - originalRewards[i, 1]}";
        Report($"Loopback commission {role} step={commissionStep} contact={c.Contact} rep={commissionRep},{DownedBossSystem.SectReputation} rewards={Counts(0)}/{Counts(1)}");
        if (!server) Main.LocalPlayer.SetTalkNPC(-1);
        stable = wormTicks = seeded = 0;
        matched = false;
        if (++commissionStep == Contracts.Length) role = null;
    }
}
