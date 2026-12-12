using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private bool recoveryProbe, recoveryReload, partialRecovery, recoveryDrained;

    private bool PackedForRecovery(Item[] inventory, int roots)
    {
        for (int i = 0; i < 50; ++i)
        {
            if (partialRecovery && i == 2)
            {
                if (inventory[i].type != rewardA || inventory[i].stack != roots) return false;
            }
            else if (!Filler(inventory[i])) return false;
        }
        return true;
    }

    private void CheckRecovery(bool server, CultivationTownNPC town)
    {
        int owner = recoveryReload && !recoveryDrained ? 0 : 1;
        int baseline = partialRecovery ? 9995 : 0;
        int picked = partialRecovery ? 4 : 0;
        if (Main.player[owner].name != "Reader1" || Main.player[1-owner].name != "Reader0") return;
        if (!matched)
        {
            if (wormTicks < 180 || server && Main.player.Take(2).Any(p => !town.CanInteractForCommission(p))) return;
            if (town.InitialClaimed != recoveryReload || DownedBossSystem.SectReputation != (recoveryReload ? 18 : 10))
            { FailWipe("unexpected recovery ledger"); return; }
            if (recoveryDrained && (RewardCount(owner, rewardA) != baseline + 10 || RewardCount(owner, rewardB) != 3))
            { FailWipe("recovered inventory did not persist"); return; }
            if (!server && role == "Reader1" && !recoveryDrained)
            {
                var inventory = Main.LocalPlayer.inventory;
                if (recoveryReload && !PackedForRecovery(inventory, baseline + picked))
                { FailWipe("missing saved full inventory"); return; }
                for (int i = 0; i < (recoveryReload ? 2 : 50); ++i)
                {
                    inventory[i] = recoveryReload ? new Item() : new Item(ItemID.DirtBlock, 9999);
                    if (partialRecovery && i == 2) inventory[i] = new Item(rewardA, baseline);
                    NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Main.myPlayer, i);
                }
                if (!recoveryReload && !SaveBagCharacter()) return;
            }
            matched = true;
            Report($"Loopback recovery ready {role} owner={owner}");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "recovery-run.enabled"))) return;
        ++stable;
        int first = RewardCount(owner, rewardA) - baseline, second = RewardCount(owner, rewardB);
        if (RewardCount(1-owner, rewardA) != 0 || RewardCount(1-owner, rewardB) != 0 ||
            first > 10 || second > 3 || DownedBossSystem.ClaimedCommissions.Count > 1)
        { FailWipe("foreign or duplicate recovery"); return; }
        if (server && stable == 1 && !recoveryReload && !PackedForRecovery(Main.player[owner].inventory, baseline))
        { FailWipe("full inventory not synchronized"); return; }
        if (recoveryReload && !server && stable == 1 && Main.myPlayer == owner)
        {
            // Reopen after positioning and talk-target synchronization on all peers.
            Main.LocalPlayer.SetTalkNPC(-1);
            Main.LocalPlayer.SetTalkNPC(town.NPC.whoAmI);
            Main.npcChatText = town.GetChat();
        }
        if (recoveryReload && !server && stable == 75)
        {
            string preview = NetworkText.FromKey("Mods.XianXia.NPCs.Commission.RecoveryHint",
                CommissionRewards.Describe(new[] { (rewardA, 10 - picked), (rewardB, 3) }),
                NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Button")).ToString();
            bool shown = !recoveryDrained && Main.myPlayer == owner;
            if (Main.npcChatText.Contains(preview, System.StringComparison.Ordinal) != shown || preview.Contains("Mods.XianXia."))
            { FailWipe($"unexpected commission recovery preview for {role} drained={recoveryDrained}"); return; }
            Report($"Loopback recovery preview {role} shown={shown}");
        }
        if (!server && (recoveryReload ? role == "Reader0" && stable == 1 ||
            role == "Reader1" && stable is 90 or 240 : role == "Reader1" && stable == 1))
        {
            Main.npcChatText = "Loopback pending";
            string shop = null;
            town.OnChatButtonClicked(false, ref shop);
        }
        if (recoveryReload && stable == 75 && (first != (recoveryDrained ? 10 : picked) || second != (recoveryDrained ? 3 : 0) ||
            !server && role == "Reader0" && Main.npcChatText != FollowupCommissions.Hint(town.Name, Main.LocalPlayer).Trim()))
        { FailWipe("nonowner recovery response"); return; }
        if (recoveryReload && stable == 210 && !server && role == "Reader1")
        {
            string expected = recoveryDrained ? FollowupCommissions.Hint(town.Name, Main.LocalPlayer).Trim() :
                NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Recovered",
                    CommissionRewards.Describe(new[] { (rewardA, 10 - picked), (rewardB, 3) })).ToString();
            if (Main.npcChatText != expected) { FailWipe($"recovery reply {Main.npcChatText}"); return; }
        }
        if (stable < (recoveryReload ? 390 : 150)) return;
        if (!town.InitialClaimed || DownedBossSystem.SectReputation != 18 ||
            first != (recoveryReload ? 10 : picked) || second != (recoveryReload ? 3 : 0))
        { FailWipe($"recovery totals {first},{second} rep={DownedBossSystem.SectReputation}"); return; }
        if (recoveryReload && !server && role == "Reader1" &&
            Main.npcChatText != FollowupCommissions.Hint(town.Name, Main.LocalPlayer).Trim())
        { FailWipe("recovery replay response"); return; }
        if (!server && role == "Reader1" && !recoveryDrained && !SaveBagCharacter()) return;
        if (server)
        {
            var drops = Main.item.Where(i => i.active && (i.type == rewardA || i.type == rewardB)).ToArray();
            if (drops.Length != (recoveryReload ? 0 : 2) || drops.Any(i => !CommissionRecovery.IsTracked(i)
                || i.playerIndexTheItemIsReservedFor != owner || i.stack != (i.type == rewardA ? 10 - picked : 3)))
            { FailWipe("unexpected recovery drops"); return; }
            var file = Main.ActiveWorldFileData;
            if (file.IsCloudSave || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Worlds", "SummonProbe.wld")))
            { FailWipe("unexpected recovery world path"); return; }
            WorldFile.SaveWorld(false);
        }
        Report($"Loopback recovery complete {role} owner={owner} rewards={first},{second} rep={DownedBossSystem.SectReputation}");
        role = null;
    }
}
