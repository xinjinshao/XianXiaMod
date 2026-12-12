using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

public static class FollowupCommissions
{
    private sealed record Entry(string Prior, string Id, CultivationStage Stage, string Boss, string BossName, int Reputation, (int Type, int Stack)[] Rewards);
    private static Entry Find(string npc) => npc switch {
        "HerbSectApprentice" => new("herb_sect_apprentice_garden", "herb_sect_apprentice_king", CultivationStage.NascentSoul, "greenwood_medicine_king_echo", "GreenwoodMedicineKingEcho", 12, new[] { (ModContent.ItemType<QiRecoveryPill>(), 5), (ModContent.ItemType<WindStepPill>(), 3) }),
        "WanderingArtificer" => new("wandering_artificer_furnace", "wandering_artificer_sword", CultivationStage.NascentSoul, "formless_sword_soul", "FormlessSwordSoul", 16, new[] { (ModContent.ItemType<ArtifactQuenchingCrystal>(), 2), (ModContent.ItemType<ArtifactBlankShard>(), 6) }),
        "TribulationObserver" => new("tribulation_observer_thunder", "tribulation_observer_inspector", CultivationStage.SpiritSevering, "broken_heaven_inspector", "BrokenHeavenInspector", 18, new[] { (ModContent.ItemType<ThunderBurstPill>(), 3), (ModContent.ItemType<TribulationResistingPill>(), 4) }),
        "ArchiveScrollSpirit" => new("archive_scroll_spirit_trial", "archive_scroll_spirit_moon", CultivationStage.Tribulation, "moonbone_immortal", "MoonboneImmortal", 24, new[] { (ModContent.ItemType<ArchiveRemnantLight>(), 4), (ModContent.ItemType<ColdMoonDust>(), 6) }),
        "FallenHeavenMessenger" => new("fallen_heaven_messenger_tablet", "fallen_heaven_messenger_core", CultivationStage.Tribulation, "old_heaven_dao_core", "OldHeavenDaoCore", 30, new[] { (ModContent.ItemType<HeavenDaoFragment>(), 8), (ModContent.ItemType<QiRecoveryPill>(), 6) }),
        _ => null,
    };
    private static NetworkText Blocker(Player player, Entry entry)
    {
        if (!player.TryGetModPlayer<XianXiaPlayer>(out var cultivation))
            return NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Unavailable");
        var stage = cultivation.cultivationStage;
        if (stage > CultivationStage.DaoSevering) return NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Unavailable");
        if (stage < entry.Stage) return NetworkText.FromKey("Mods.XianXia.FollowupCommissions.Feedback.NeedRealm",
            NetworkText.FromKey("Mods.XianXia.CultivationStatus.Realms." + entry.Stage));

        string worldFailure = CultivationRules.GetWorldFailure(entry.Stage, Main.hardMode, NPC.downedPlantBoss,
            NPC.downedGolemBoss, NPC.downedMoonlord);
        if (worldFailure.Length != 0) return NetworkText.FromKey("Mods.XianXia.Progression." + worldFailure);
        return DownedBossSystem.DownedBosses.Contains(entry.Boss) ? null
            : NetworkText.FromKey("Mods.XianXia.FollowupCommissions.Feedback.NeedBoss",
                NetworkText.FromKey($"Mods.XianXia.NPCs.{entry.BossName}.DisplayName"));
    }

    private const string Feedback = "Mods.XianXia.FollowupCommissions.Feedback.";

    private static NetworkText Locked(string key, Entry entry, NetworkText reason) => NetworkText.FromKey(
        Feedback + "Blocked", NetworkText.FromKey(key + "Locked", CommissionRewards.Describe(entry.Rewards), entry.Reputation), reason);

    private static string Ready(string key, Entry entry) =>
        NetworkText.FromKey(key + "Ready", CommissionRewards.Describe(entry.Rewards), entry.Reputation).ToString();

    public static string LedgerGuidance(Player player) => LedgerGuidance(player, out _);

    public static string LedgerGuidance(Player player, out string contact) => LedgerGuidance(player, out contact, out _);

    internal static string LedgerGuidance(Player player, out string contact, out string blockedContact)
    {
        contact = null;
        blockedContact = null;
        if (player == null || !player.active || player.dead || player.ghost) return "";
        string blocked = "";
        foreach (string npc in new[] { "HerbSectApprentice", "WanderingArtificer", "TribulationObserver", "ArchiveScrollSpirit", "FallenHeavenMessenger" }) {
            Entry entry = Find(npc);
            if (!DownedBossSystem.ClaimedCommissions.Contains(entry.Prior) || DownedBossSystem.ClaimedCommissions.Contains(entry.Id)) continue;
            string key = $"Mods.XianXia.FollowupCommissions.{npc}.";
            NetworkText reason = Blocker(player, entry);
            if (reason == null)
            {
                contact = npc;
                return LedgerEntry(npc, Ready(key, entry));
            }
            if (blocked.Length == 0)
            {
                blockedContact = npc;
                blocked = LedgerEntry(npc, Locked(key, entry, reason).ToString());
            }
        }
        return blocked;
    }

    private static string LedgerEntry(string npc, string guidance) => Language.GetTextValue(
        Feedback + "LedgerEntry", Language.GetTextValue($"Mods.XianXia.NPCs.{npc}.DisplayName"), guidance);

    public static string Hint(string npc, Player player)
    {
        Entry entry = Find(npc);
        if (entry == null || player == null || player.ghost || !DownedBossSystem.ClaimedCommissions.Contains(entry.Prior)) return "";
        string key = $"Mods.XianXia.FollowupCommissions.{npc}.";
        if (DownedBossSystem.ClaimedCommissions.Contains(entry.Id)) return "\n\n" + Language.GetTextValue(key + "Completed");
        NetworkText reason = Blocker(player, entry);
        return "\n\n" + (reason == null ? Ready(key, entry) : Locked(key, entry, reason).ToString());
    }
    public static bool TryClaim(Player player, NPC npc, string npcName, out NetworkText response)
    {
        response = NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Unavailable");
        Entry entry = Find(npcName);
        if (Main.netMode == NetmodeID.MultiplayerClient || player == null || !player.active || player.dead || player.ghost
            || player.CCed || player.noItems || npc == null || !npc.active || npc.ModNPC?.Name != npcName
            || player.talkNPC != npc.whoAmI
            || entry == null || !DownedBossSystem.ClaimedCommissions.Contains(entry.Prior)) return false;
        float distance = Microsoft.Xna.Framework.Vector2.DistanceSquared(player.Center, npc.Center);
        if (!float.IsFinite(distance) || distance > 600f * 600f) return false;
        string key = $"Mods.XianXia.FollowupCommissions.{npcName}.";
        if (DownedBossSystem.ClaimedCommissions.Contains(entry.Id))
        {
            response = NetworkText.FromKey(key + "Completed"); return false;
        }
        NetworkText reason = Blocker(player, entry);
        if (reason != null)
        {
            response = Locked(key, entry, reason); return false;
        }
        int missingSlots = CommissionRewards.MissingDeliverySlots(player, entry.Rewards.Length);
        if (missingSlots > 0) {
            response = NetworkText.FromKey("Mods.XianXia.NPCs.Commission.RewardsBusy", missingSlots); return false;
        }
        if (!DownedBossSystem.TryClaimCommission(entry.Id, entry.Reputation)) return false;
        NetworkText delivery = CommissionRewards.Deliver(player, npc, entry.Rewards);
        response = NetworkText.FromKey(key + "Claimed", entry.Reputation, DownedBossSystem.SectReputation, CommissionRewards.Describe(entry.Rewards), delivery);
        return true;
    }
}
