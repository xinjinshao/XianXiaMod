using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using XianXia.Common.Players;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;
public class SpiritTideSystem : ModSystem
{
    private static readonly Color AnnouncementColor = new(120, 245, 220);
    public static bool Active { get; private set; }
    public static int Wave { get; private set; }
    public static int Kills { get; private set; }
    public static uint RunId { get; private set; }
    private bool wasDay, dirty;
    private string announcedPause;
    private int syncTimer;
    private Rectangle? pendingReward;
    private int rewardRetryTimer;
    internal const int RewardRetryTicks = 15;
    private bool syncedRewardPending;
    private const byte PendingRewardWave = 4;
    public const int StartChance = 8;
    public static int KillTarget(int wave) => wave switch { 1 => 12, 2 => 18, 3 => 24, _ => 0 };
    public static int RequiredKills => KillTarget(Wave);
    private static bool ConflictingEvent => Main.bloodMoon || Main.pumpkinMoon || Main.snowMoon
        || Main.slimeRain || Main.invasionType != 0 || DD2Event.Ongoing;
    private static string PauseReason => ConflictingEvent ? "PausedByEvent" : HasActiveBoss() ? "PausedByBoss" : null;
    internal static bool CanProgress => Active && !Main.dayTime && PauseReason == null;
    internal static string ProgressText() => ProgressText(Main.dayTime ? null : PauseReason);

    private static string ProgressText(string pause)
    {
        string progress = Language.GetTextValue("Mods.XianXia.SpiritTide.Progress", Wave, Kills, RequiredKills);
        return pause == null ? progress : Language.GetTextValue("Mods.XianXia.SpiritTide." + pause, progress);
    }

    internal string HudText(Player player = null)
    {
        if (!Active || Main.dayTime)
            return HasPendingReward ? Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPendingHud") : null;

        string pause = PauseReason;
        return ProgressText(pause) + DawnCountdown() + LocationHint(player, pause == null);
    }

    private static string LocationHint(Player player, bool canProgress) =>
        canProgress && IsLiving(player) && LocationBlocker(player) is string location
            ? "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide." + location)
            : "";

    public static string GetGuidance(Player player = null)
    {
        bool pending = ModContent.GetInstance<SpiritTideSystem>().HasPendingReward;
        bool showProgress = Active && !Main.dayTime;
        string status = showProgress ? ProgressText()
            : Language.GetTextValue(pending
                ? "Mods.XianXia.SpiritTide.RewardPending" : "Mods.XianXia.SpiritTide.Optional");
        status += DawnCountdown();
        bool canProgress = CanProgress;
        status += LocationHint(player, canProgress);
        if (canProgress && Wave >= SpiritTideEnemies.FirstShardWave)
        {
            string reinforcements = string.Join(Language.GetTextValue("Mods.XianXia.SpiritTide.RewardSeparator"),
                SpiritTideEnemies.ReinforcementsForWave(Wave).Select(entry => Lang.GetNPCNameValue(entry.Type)));
            status += "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.Reinforcements", reinforcements);
        }
        string foundation = Language.GetTextValue("Mods.XianXia.CultivationStatus.Realms.Foundation");
        if (!showProgress && !pending && StartBlocker(checkActors: Main.netMode != NetmodeID.MultiplayerClient) is string blocker)
            status += "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide." + blocker, foundation);
        if (showProgress)
        {
            int remaining = RequiredKills - Kills;
            int total = remaining;
            for (int next = Wave + 1; next <= 3; next++) total += KillTarget(next);
            status += "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.Remaining", remaining, total);
            if (canProgress)
                status += "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.Tactic" + Wave);
        }
        else
            status += "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.Guide",
                foundation, StartChance, KillTarget(1), KillTarget(2), KillTarget(3));
        return status + "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.RewardGuide",
                string.Join(Language.GetTextValue("Mods.XianXia.SpiritTide.RewardSeparator"),
                    CompletionRewards().Select(reward => $"{Lang.GetItemNameValue(reward.Type)} ×{reward.Stack}")));
    }

    private static string DawnCountdown()
    {
        if (!Active || Main.dayTime || !double.IsFinite(Main.time))
            return "";

        const double clockUnitsPerMinute = 60;
        double units = Main.nightLength - Math.Clamp(Main.time, 0, Main.nightLength);
        int minutes = (int)Math.Ceiling(units / clockUnitsPerMinute);
        return "\n" + Language.GetTextValue("Mods.XianXia.SpiritTide.TimeUntilDawn", minutes / 60, minutes % 60);
    }
    internal static string LocationBlocker(Player player)
    {
        if (!player.ZoneOverworldHeight) return "MoveToSurface";
        return player.townNPCs > 0f ? "LeaveTown" : null;
    }

    private static string StartBlocker(bool checkActors)
    {
        if (!Main.hardMode) return "NeedHardmode";
        if (ConflictingEvent) return "ConflictingEvent";
        if (!checkActors) return null;
        if (HasActiveBoss()) return "BossPresent";
        foreach (var player in Main.ActivePlayers)
            if (IsLiving(player) && player.TryGetModPlayer<XianXiaPlayer>(out var state)
                && state.cultivationStage >= CultivationStage.Foundation)
                return null;
        return "NeedEligiblePlayer";
    }
    private static NPC FindActiveBoss()
    {
        foreach (var npc in Main.ActiveNPCs)
            if (npc.boss) return npc;
        return null;
    }

    private static bool HasActiveBoss() => FindActiveBoss() != null;

    // Only attack checks share a scan during NPC updates. Kill credit always checks live state.
    private static bool updatingNpcs, scannedForBoss;
    private static NPC attackBlocker;

    public override void PreUpdateNPCs()
    {
        updatingNpcs = true;
        scannedForBoss = false;
        attackBlocker = null;
    }

    public override void PostUpdateNPCs() => ResetAttackScan();

    private static void ResetAttackScan()
    {
        updatingNpcs = scannedForBoss = false;
        attackBlocker = null;
    }

    internal static void InvalidateAttackScan() => scannedForBoss = false;

    internal static bool AttacksAllowed()
    {
        if (!Active || Main.dayTime || ConflictingEvent) return false;
        if (!updatingNpcs) return !HasActiveBoss();
        if (!scannedForBoss || (attackBlocker != null && (!attackBlocker.active || !attackBlocker.boss)))
        {
            attackBlocker = FindActiveBoss();
            scannedForBoss = true;
        }
        return attackBlocker == null;
    }
    internal static bool IsLiving(Player player) => player is { active: true, dead: false, ghost: false, statLife: > 0 };

    private static bool HasLivingPlayer()
    {
        foreach (var player in Main.ActivePlayers)
            if (IsLiving(player)) return true;
        return false;
    }
    private bool HasPendingReward => Main.netMode == NetmodeID.MultiplayerClient ? syncedRewardPending : pendingReward.HasValue;
    public override void OnWorldLoad() { ResetAttackScan(); RunId=0; Active=false; Wave=Kills=0; wasDay=Main.dayTime; dirty=false; syncTimer=0; pendingReward=null; syncedRewardPending=false; rewardRetryTimer=0; announcedPause=null; }
    public override void OnWorldUnload() { ResetAttackScan(); Active=false; Wave=Kills=0; dirty=false; pendingReward=null; syncedRewardPending=false; rewardRetryTimer=0; announcedPause=null; }
    public override void SaveWorldData(TagCompound tag)
    {
        tag["spiritTideActive"]=Active; tag["spiritTideWave"]=Wave; tag["spiritTideKills"]=Kills;
        tag["spiritTideRewardPending"] = pendingReward.HasValue;
        if (pendingReward is Rectangle reward)
        {
            tag["spiritTideRewardX"] = reward.X;
            tag["spiritTideRewardY"] = reward.Y;
        }
    }
    public override void LoadWorldData(TagCompound tag)
    {
        syncedRewardPending = false;
        announcedPause = null;
        rewardRetryTimer = 0;
        ResetAttackScan();
        dirty = false;
        syncTimer = 0;
        wasDay = Main.dayTime;
        Apply(tag.ReadFlag("spiritTideActive"), tag.ReadInteger("spiritTideWave"), tag.ReadInteger("spiritTideKills"));
        // Reloading into a live system must not reattach survivors from an older wave.
        if (Active) RunId++;
        pendingReward = !Active && tag.ReadFlag("spiritTideRewardPending") ? LoadRewardPosition(tag) : null;
    }

    private static Rectangle LoadRewardPosition(TagCompound tag)
    {
        if (tag.ReadOptionalInteger("spiritTideRewardX") is int x
            && tag.ReadOptionalInteger("spiritTideRewardY") is int y
            && x >= 0 && x < Main.maxTilesX * 16 && y >= 0 && y < Main.maxTilesY * 16)
            return new Rectangle(x, y, 16, 16);

        return SpawnRewardPosition();
    }

    private static Rectangle SpawnRewardPosition()
    {
        int spawnX = Math.Clamp(Main.spawnTileX, 0, Main.maxTilesX - 1);
        int spawnY = Math.Clamp(Main.spawnTileY - 2, 0, Main.maxTilesY - 1);
        return new Rectangle(spawnX * 16, spawnY * 16, 16, 16);
    }
    private static void Apply(bool active,int wave,int kills)
    {
        Active=active&&wave>=1&&wave<=3; Wave=Active?wave:0;
        Kills=Active?Math.Clamp(kills,0,RequiredKills-1):0;
    }
    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Active);
        // Idle world updates previously used zero; older clients ignore the wave when inactive.
        writer.Write(!Active && HasPendingReward ? PendingRewardWave : (byte)Wave);
        writer.Write((byte)Kills);
    }
    public override void NetReceive(BinaryReader reader)
    {
        bool active = reader.ReadBoolean();
        byte wave = reader.ReadByte();
        byte kills = reader.ReadByte();
        Apply(active,wave,kills);
        syncedRewardPending = !active && wave == PendingRewardWave && kills == 0;
    }
    private static void Announce(string key, params object[] args)
    {
        if(Main.netMode==NetmodeID.Server) ChatHelper.BroadcastChatMessage(NetworkText.FromKey("Mods.XianXia.SpiritTide."+key,args),AnnouncementColor);
        else Main.NewText(Language.GetTextValue("Mods.XianXia.SpiritTide."+key,args),120,245,220);
    }
    private void Sync()
    {
        if(Main.netMode==NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
        dirty=false;syncTimer=0;
    }
    public override void PostUpdateWorld()
    {
        if(Main.netMode==NetmodeID.MultiplayerClient)return;
        if (pendingReward is Rectangle reward && (rewardRetryTimer == 0 || --rewardRetryTimer == 0) && HasLivingPlayer())
        {
            if (DeliverRewards(new EntitySource_Misc("SpiritTideCompletion")))
            {
                Announce(reward == SpawnRewardPosition() ? "RewardDeliveredAtSpawn" : "RewardDelivered",
                    reward.X / 16, reward.Y / 16);
                Sync();
            }
            else rewardRetryTimer = RewardRetryTicks;
        }
        if(wasDay&&!Main.dayTime&&!Active&&!pendingReward.HasValue&&StartBlocker(checkActors: true)==null)
        {
            if(Main.rand.NextBool(StartChance)) { RunId++;Active=true;Wave=1;Kills=0;Announce("Started",RequiredKills);Sync(); }
        }
        wasDay=Main.dayTime;
        if (Active && Main.dayTime)
        {
            int endedWave = Wave, endedKills = Kills, target = RequiredKills;
            Active = false;
            Wave = Kills = 0;
            Announce("DawnEnded", endedWave, endedKills, target);
            Sync();
        }
        UpdatePauseAnnouncement();
        if(dirty&&++syncTimer>=30)Sync();
    }

    private void UpdatePauseAnnouncement()
    {
        if (!Active)
        {
            announcedPause = null;
            return;
        }

        string pause = PauseReason;
        if (pause == announcedPause) return;
        announcedPause = pause;
        Broadcast(CreatePauseAnnouncement(pause));
    }

    private static void Broadcast(NetworkText announcement)
    {
        if (Main.netMode == NetmodeID.Server) ChatHelper.BroadcastChatMessage(announcement, AnnouncementColor);
        else Main.NewText(announcement.ToString(), 120, 245, 220);
    }

    internal static NetworkText CreatePauseAnnouncement(string pause) =>
        NetworkText.FromKey("Mods.XianXia.SpiritTide." + (pause ?? "Resumed"),
            NetworkText.FromKey("Mods.XianXia.SpiritTide.Progress", Wave, Kills, RequiredKills));
    internal static NetworkText CreateWaveAnnouncement(int wave)
    {
        var arrivals = SpiritTideEnemies.ReinforcementsForWave(wave)
            .Where(entry => entry.Wave == wave)
            .Select(entry => NetworkText.FromKey(Lang.GetNPCName(entry.Type).Key))
            .Aggregate((left, right) => NetworkText.FromKey("Mods.XianXia.SpiritTide.NamePair", left, right));
        return NetworkText.FromKey("Mods.XianXia.SpiritTide.WaveAdvanced", wave, KillTarget(wave), arrivals);
    }

    public static void RegisterKill(NPC npc)
    {
        if (!CanProgress || Main.netMode == NetmodeID.MultiplayerClient) return;
        var system=ModContent.GetInstance<SpiritTideSystem>();
        if(++Kills>=RequiredKills)
        {
            Kills=0;
            if(Wave<3) { Wave++; Broadcast(CreateWaveAnnouncement(Wave)); }
            else
            {
                Active=false;Wave=0;
                system.pendingReward = new Rectangle(Math.Clamp(npc.Hitbox.X, 0, Main.maxTilesX * 16 - 1),
                    Math.Clamp(npc.Hitbox.Y, 0, Main.maxTilesY * 16 - 1), 16, 16);
                bool hasLivingPlayer = HasLivingPlayer();
                bool delivered = hasLivingPlayer && system.DeliverRewards(npc.GetSource_Loot());
                system.rewardRetryTimer = hasLivingPlayer && !delivered ? RewardRetryTicks : 0;
                Announce(delivered ? "Completed" : "RewardPending");
            }
            system.Sync();
        }
        else system.dirty=true;
    }

    private static (int Type, int Stack)[] CompletionRewards() =>
    [
        (ModContent.ItemType<SpiritTidePearl>(), 1),
        (ModContent.ItemType<LowGradeSpiritStone>(), 20),
        (ModContent.ItemType<SpiritHerbSeeds>(), 5),
        (ModContent.ItemType<QiRecoveryPill>(), 2)
    ];

    internal static int CompletionRewardStack(int itemType)
    {
        foreach (var reward in CompletionRewards())
            if (reward.Type == itemType) return reward.Stack;
        return 0;
    }

    private bool DeliverRewards(IEntitySource source)
    {
        if (pendingReward is not Rectangle position) return false;
        var rewards = CompletionRewards();
        if (!CommissionRewards.HasCapacity(rewards.Length)) return false;
        foreach (var reward in rewards)
            Item.NewItem(source, position, reward.Type, reward.Stack);
        pendingReward = null;
        return true;
    }
}
