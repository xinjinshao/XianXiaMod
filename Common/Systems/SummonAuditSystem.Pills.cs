using System;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.Buffs;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditPillBuffs(Action<bool, string> check)
    {
        Player oldPlayer = Main.player[0]; var oldClients = (RemoteClient[])Netplay.Clients.Clone();
        int oldMode = Main.netMode, oldLocal = Main.myPlayer; var oldConnection = Netplay.Connection;
        var cases = new[] {
            (ModContent.ItemType<QiRecoveryPill>(), ModContent.BuffType<QiRecoveryCooldownBuff>(), 1800, false, false),
            (ModContent.ItemType<FurnaceGuardPill>(), ModContent.BuffType<FurnaceGuardBuff>(), 3600, true, true),
            (ModContent.ItemType<WindStepPill>(), ModContent.BuffType<WindStepBuff>(), 2700, true, true),
            (ModContent.ItemType<ThunderBurstPill>(), ModContent.BuffType<ThunderBurstBuff>(), 1200, true, true),
            (ModContent.ItemType<SpringReturnPill>(), ModContent.BuffType<SpringReturnBuff>(), 3600, true, false),
            (ModContent.ItemType<TribulationResistingPill>(), ModContent.BuffType<TribulationResistanceBuff>(), 5400, true, false)
        };
        try {
            foreach (var entry in cases) foreach (PillQuality quality in Enum.GetValues<PillQuality>()) {
                Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
                var output = new AuditOutputSocket(true);
                for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i == 0 ? output : new AuditOutputSocket(), State = i == 0 ? 10 : 0, IsActive = i == 0 };
                var actor = new Player { whoAmI = 0, active = true, dead = false, selectedItem = 0 }; Main.player[0] = actor;
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.cultivationStage = CultivationStage.DaoSevering; state.discoveredSpiritualEnergy = true;
                state.ResetEffects(); state.spiritualEnergy = 0; state.spiritPressure = 50;
                check(state.TryInitializeNetwork(state.CaptureSnapshot()), "native pill fixture accepts valid authority character");
                var pill = new Item(); pill.SetDefaults(entry.Item1); pill.stack = 2; actor.inventory[0] = pill;
                pill.GetGlobalItem<PillQualitySystem>().LoadData(pill, new TagCompound { ["quality"] = (int)quality, ["crafted"] = true });
                CultivationItemTransactions.HandleRequest(actor, 0, pill.type);
                check(pill.stack == 1, "native authority pill transaction consumes exactly one");
                int index = actor.FindBuffIndex(entry.Item2), expected = entry.Item4 ? PillQualityRules.Scale(entry.Item3, quality) : entry.Item3;
                check(index >= 0 && actor.buffTime[index] == expected, "native authority pill applies expected quality-scaled primary buff");
                if (pill.ModItem.Name is "SpringReturnPill" or "TribulationResistingPill" or "FurnaceGuardPill" or "WindStepPill" or "ThunderBurstPill") {
                    var tips = new System.Collections.Generic.List<TooltipLine>(); pill.ModItem.ModifyTooltips(tips);
                    string key = "Mods.XianXia.PillQuality.EffectDuration", text = tips.Single(tip => tip.Name == "PillEffectDuration").Text;
                    check(Terraria.Localization.Language.GetTextValue(key) != key && text == Terraria.Localization.Language.GetTextValue(key, actor.buffTime[index] / 60f),
                        "native quality duration tooltip matches actual applied buff: " + pill.ModItem.Name + "/" + quality + " ticks=" + actor.buffTime[index] + " text=" + text);
                }
                if (pill.ModItem is QiRecoveryPill) {
                    var tips = new System.Collections.Generic.List<TooltipLine>(); pill.ModItem.ModifyTooltips(tips);
                    string key = "Mods.XianXia.PillQuality.RecoveryAmounts";
                    int recovery = PillQualityRules.Scale(QiRecoveryRules.BaseRecovery, quality), bonus = PillQualityRules.BonusEnergy(quality);
                    string text = tips.Single(tip => tip.Name == "QiRecoveryAmounts").Text;
                    check(Terraria.Localization.Language.GetTextValue(key) != key
                        && text == Terraria.Localization.Language.GetTextValue(key, recovery, bonus, QiRecoveryRules.PressureCost, QiRecoveryRules.CooldownTicks / 60)
                        && state.spiritualEnergy == recovery + bonus && state.spiritPressure == 60 && actor.buffTime[index] == 1800,
                        "native recovery pill tooltip matches actual energy pressure and fixed fatigue: " + quality + " energy=" + state.spiritualEnergy + " text=" + text);
                }
                if (entry.Item5) check(actor.HasBuff(ModContent.BuffType<QiRecoveryCooldownBuff>()) && actor.buffTime[actor.FindBuffIndex(ModContent.BuffType<QiRecoveryCooldownBuff>())] == 1800,
                    "native combat pill also applies fixed shared fatigue");
                int regeneration = PillQualityRules.RegenerationTicks(quality);
                check(actor.HasBuff(BuffID.Regeneration) == (regeneration > 0), "native pill quality bonus regeneration eligibility matches stored grade");
                var authorityBuffs = AuthoritativeBuffSync.Capture(actor);
                byte[][] packets = output.Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.AddPlayerBuff).ToArray();
                check(packets.Length == authorityBuffs.Count, "native pill sends exactly one owner packet per changed buff including quality bonus");
                try {
                    Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = 0; Netplay.Connection = new RemoteServer();
                    var receiver = new Player { whoAmI = 0, active = true }; Main.player[0] = receiver;
                    foreach (byte[] packet in packets) {
                        byte[] payload = packet.Skip(2).ToArray();
                        var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = new BinaryReader(new MemoryStream(payload)) };
                        try { buffer.GetData(0, payload.Length, out int kind); check(kind == MessageID.AddPlayerBuff, "official owner decoder accepts native pill buff packet"); }
                        finally { buffer.reader.Dispose(); }
                    }
                    var receivedBuffs = AuthoritativeBuffSync.Capture(receiver);
                    check(receivedBuffs.Count == authorityBuffs.Count && authorityBuffs.All(pair => receivedBuffs.TryGetValue(pair.Key, out int time) && time == pair.Value),
                        "official owner receiver matches every pill effect fatigue and quality duration");
                } finally { Main.player[0] = actor; Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers; Netplay.Connection = oldConnection; }
                Main.netMode = NetmodeID.SinglePlayer; Main.myPlayer = Main.maxPlayers;
                var single = new Player { whoAmI = 0, active = true, selectedItem = 0 }; Main.player[0] = single;
                var singleState = single.GetModPlayer<XianXiaPlayer>(); singleState.cultivationStage = CultivationStage.DaoSevering; singleState.discoveredSpiritualEnergy = true; singleState.ResetEffects(); singleState.spiritualEnergy = 0; singleState.spiritPressure = 50;
                var singlePill = new Item(entry.Item1,2); single.inventory[0] = singlePill; singlePill.GetGlobalItem<PillQualitySystem>().LoadData(singlePill,new TagCompound { ["quality"] = (int)quality, ["crafted"] = true });
                bool? singleUsed = ItemLoader.UseItem(singlePill,single); var singleBuffs = AuthoritativeBuffSync.Capture(single);
                check(singleUsed == true && (singleState.CaptureSnapshot() with { Revision = 0 }).Equals(state.CaptureSnapshot() with { Revision = 0 }) && singleBuffs.Count == authorityBuffs.Count && authorityBuffs.All(kv => singleBuffs.TryGetValue(kv.Key,out int time) && time == kv.Value),
                    "native six-pills single-player item loader matches authority recovery pressure fatigue and quality effects");
                Main.player[0] = actor; Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
                int sentBeforeReplay = output.Sent.Count;
                CultivationItemTransactions.HandleRequest(actor, 0, pill.type);
                check(pill.stack == 1 && output.Sent.Count == sentBeforeReplay, "native duplicate pill request neither consumes nor resends buffs");
                state.ProgressionItemCooldown = 0; actor.dead = true;
                CultivationItemTransactions.HandleRequest(actor, 0, pill.type);
                check(pill.stack == 1 && output.Sent.Count == sentBeforeReplay, "native rejected dead-player pill request sends no new effects");
            }
            bool previousDedicated = Main.dedServ;
            try
            {
                Main.dedServ = false;
                Main.myPlayer = 0;
                Main.netMode = NetmodeID.MultiplayerClient;
                var recoveryUser = new Player { whoAmI = 0, active = true };
                Main.player[0] = recoveryUser;
                var recoveryState = recoveryUser.GetModPlayer<XianXiaPlayer>();
                recoveryState.maxSpiritualEnergy = 100;
                var recoveryPill = new Item(ModContent.ItemType<QiRecoveryPill>());
                void CheckRecoveryStatus(string suffix, params object[] args)
                {
                    var tips = new System.Collections.Generic.List<TooltipLine>();
                    recoveryPill.ModItem.ModifyTooltips(tips);
                    const string prefix = "Mods.XianXia.PillQuality.";
                    string expected = suffix == null ? null : Terraria.Localization.Language.GetTextValue(prefix + suffix, args);
                    check(tips.SingleOrDefault(tip => tip.Name == "QiRecoveryBlocker")?.Text == expected
                        && (expected == null || expected != prefix + suffix)
                        && recoveryPill.ModItem.CanUseItem(recoveryUser) == (suffix == null),
                        "native recovery pill tooltip agrees with actual use eligibility: " + suffix);
                }
                CheckRecoveryStatus("RecoveryBlockedUndiscovered");
                recoveryState.discoveredSpiritualEnergy = true;
                recoveryState.spiritualEnergy = 100;
                CheckRecoveryStatus("RecoveryBlockedFull");
                recoveryState.maxSpiritualEnergy = 0;
                CheckRecoveryStatus("RecoveryBlockedInvalidPool");
                recoveryState.maxSpiritualEnergy = 100;
                recoveryState.spiritualEnergy = 99;
                int recoveryFatigue = ModContent.BuffType<QiRecoveryCooldownBuff>();
                foreach (var sample in new[] { (Ticks: 1, Seconds: 1), (Ticks: 60, Seconds: 1), (Ticks: 61, Seconds: 2), (Ticks: 1800, Seconds: 30) })
                {
                    recoveryUser.AddBuff(recoveryFatigue, sample.Ticks);
                    CheckRecoveryStatus("CombatBlockedFatigue", sample.Seconds);
                    recoveryUser.ClearBuff(recoveryFatigue);
                }
                CheckRecoveryStatus(null);
                foreach (var entry in cases.Where(entry => entry.Item4 && !entry.Item5))
                {
                    var player = new Player { whoAmI = 0, active = true };
                    Main.player[0] = player;
                    var state = player.GetModPlayer<XianXiaPlayer>();
                    var pill = new Item(entry.Item1);
                    void CheckSupportStatus(bool blocked, string scenario)
                    {
                        var tips = new System.Collections.Generic.List<TooltipLine>();
                        pill.ModItem.ModifyTooltips(tips);
                        string notice = Terraria.Localization.Language.GetTextValue("Mods.XianXia.PillQuality.CombatBlockedNoBenefit");
                        var status = tips.SingleOrDefault(tip => tip.Name == "PillBenefitStatus");
                        check((blocked ? status?.Text == notice : status == null)
                            && pill.ModItem.CanUseItem(player) == !blocked,
                            $"native support pill tooltip matches actual eligibility: {pill.ModItem.Name}/{scenario}");
                    }
                    player.buffImmune[entry.Item2] = true;
                    CheckSupportStatus(true, "immune without benefit");
                    state.spiritPressure = 1;
                    CheckSupportStatus(false, "immune with pressure relief");
                    state.spiritPressure = 0;
                    pill.GetGlobalItem<PillQualitySystem>().LoadData(pill, new TagCompound { ["quality"] = (int)PillQuality.Fine, ["crafted"] = true });
                    CheckSupportStatus(false, "immune with quality benefit");
                    player.ghost = true;
                    check(!pill.ModItem.CanUseItem(player), "native support pills refuse ghost use even with quality benefit");
                    player.ghost = false;
                    int insight = ModContent.BuffType<AlchemyInsightBuff>();
                    foreach (var sample in new[] { (Pressure: 50, Insight: false), (Pressure: 50, Insight: true), (Pressure: 2, Insight: true) })
                    {
                        state.spiritPressure = sample.Pressure;
                        if (sample.Insight) player.AddBuff(insight, 60);
                        int baseAmount = pill.ModItem is SpringReturnPill ? (sample.Insight ? 8 : 4) : (sample.Insight ? 18 : 12);
                        int expected = Math.Max(0, sample.Pressure - PillQualityRules.Scale(baseAmount, PillQuality.Fine));
                        var tips = new System.Collections.Generic.List<TooltipLine>();
                        pill.ModItem.ModifyTooltips(tips);
                        const string pressureKey = "Mods.XianXia.PillQuality.PressurePreview";
                        string preview = Terraria.Localization.Language.GetTextValue(pressureKey, sample.Pressure, expected);
                        Main.netMode = NetmodeID.SinglePlayer;
                        Main.dedServ = previousDedicated;
                        try
                        {
                            check(preview != pressureKey && tips.Single(tip => tip.Name == "PillPressurePreview").Text == preview
                                && ItemLoader.UseItem(pill, player) == true && state.spiritPressure == expected,
                                $"native support pill pressure preview matches actual use: {pill.ModItem.Name}/{sample}");
                        }
                        finally { Main.netMode = NetmodeID.MultiplayerClient; Main.dedServ = false; }
                    }
                }
                foreach (var entry in cases.Where(entry => entry.Item5))
                {
                    var player = new Player { whoAmI = 0, active = true };
                    Main.player[0] = player;
                    var state = player.GetModPlayer<XianXiaPlayer>();
                    var pill = new Item(entry.Item1);
                    const string key = "Mods.XianXia.PillQuality.CombatBlocked";
                    void CheckStatus(string blocker, params object[] args)
                    {
                        var tips = new System.Collections.Generic.List<TooltipLine>();
                        pill.ModItem.ModifyTooltips(tips);
                        var status = tips.SingleOrDefault(tip => tip.Name == "CombatPillBlocker");
                        string expected = blocker == null ? null : Terraria.Localization.Language.GetTextValue(key + blocker, args);
                        check(status?.Text == expected && (expected == null || expected != key + blocker)
                            && pill.ModItem.CanUseItem(player) == (blocker == null),
                            $"native combat pill tooltip agrees with actual use eligibility: {pill.ModItem.Name}/{blocker}");
                    }
                    var stage = pill.ModItem is ThunderBurstPill ? CultivationStage.Foundation : CultivationStage.QiCondensation;
                    CheckStatus("Realm", CultivationStatusText.StageName(stage));
                    state.cultivationStage = stage;
                    int fatigue = ModContent.BuffType<QiRecoveryCooldownBuff>();
                    int conflicting = ModContent.BuffType<FurnaceGuardBuff>();
                    player.AddBuff(conflicting, 120);
                    player.AddBuff(fatigue, 61);
                    CheckStatus("Fatigue", 2);
                    player.ClearBuff(fatigue);
                    CheckStatus("ActiveEffect", Lang.GetItemNameValue(ModContent.ItemType<FurnaceGuardPill>()), 2);
                    int wind = ModContent.BuffType<WindStepBuff>(), thunder = ModContent.BuffType<ThunderBurstBuff>();
                    player.AddBuff(wind, 121);
                    CheckStatus("ActiveEffect", Lang.GetItemNameValue(ModContent.ItemType<WindStepPill>()), 3);
                    player.AddBuff(thunder, 181);
                    CheckStatus("ActiveEffect", Lang.GetItemNameValue(ModContent.ItemType<ThunderBurstPill>()), 4);
                    player.ClearBuff(conflicting);
                    player.ClearBuff(wind);
                    player.ClearBuff(thunder);
                    player.buffImmune[entry.Item2] = true;
                    CheckStatus("NoBenefit");
                    player.buffImmune[entry.Item2] = false;
                    CheckStatus(null);
                }
            }
            finally { Main.dedServ = previousDedicated; }
        } finally {
            Main.player[0] = oldPlayer; oldClients.CopyTo(Netplay.Clients, 0);
            Main.netMode = oldMode; Main.myPlayer = oldLocal; Netplay.Connection = oldConnection;
        }
        check(ReferenceEquals(Main.player[0], oldPlayer) && Netplay.Clients.SequenceEqual(oldClients)
            && Main.netMode == oldMode && Main.myPlayer == oldLocal && ReferenceEquals(Netplay.Connection, oldConnection),
            "native pill audit restores player client and engine contexts");
    }
}
