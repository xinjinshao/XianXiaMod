using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Common.UI;
using Terraria.GameContent;
using Terraria.Localization;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int previousTrialTimer, lateIndex;
    private static readonly int[] LateStages = { 3, 5, 6, 8 };

    private void CheckLateTrial(bool server)
    {
        if (!server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = System.Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        Player owner = Main.player[0], observer = Main.player[1];
        if (!owner.active || owner.name != "Reader0") return;
        int stage = LateStages[lateIndex];
        int prior = (1 << stage) - 8;
        int complete = prior | (1 << stage);
        var trial = Trials[stage - 3];
        var state = owner.GetModPlayer<XianXiaPlayer>();
        if (server && seeded == 0)
        {
            if (!state.NetworkInitialized || !File.Exists(Path.Combine(Main.SavePath, $"start-{stage}.enabled"))) return;
            bool firstTrial = lateIndex == 0 || File.Exists(Path.Combine(Main.SavePath, "focused-trial-tooltip.enabled"));
            if (observer.active || (firstTrial && state.CaptureSnapshot().Stage != 0)) { FailWipe("late trial fixture"); return; }
            state.ApplySnapshot(state.CaptureSnapshot() with { Stage = (byte)stage, Discovered = true, ClearedStages = (ushort)prior });
            if (!state.TryRetryTribulation()) { FailWipe("late trial start"); return; }
            state.SyncPlayer(-1, -1, false);
            seeded = 1;
            Report($"Loopback late trial started stage={stage}");
        }
        if (!observer.active || observer.name != "Reader1")
        {
            if (previousTrialTimer != 0) FailWipe("late observer disconnected");
            return;
        }
        var guest = observer.GetModPlayer<XianXiaPlayer>();
        if (server && !guest.NetworkInitialized) return;
        var other = guest.CaptureSnapshot();
        if (other.Stage != 0 || other.Timer != 0 || other.ClearedStages != 0 || other.Kind != 0
            || observer.HasBuff<TribulationPressureBuff>() || observer.HasBuff<ArchiveLockBuff>())
        {
            FailWipe($"trial leaked to observer {other}");
            return;
        }
        var snapshot = state.CaptureSnapshot();
        if (previousTrialTimer == 0 && snapshot.Stage != stage) return;
        if (snapshot.Timer > 0)
        {
            if (snapshot.Stage != stage || snapshot.Kind != trial.Kind || snapshot.TrialStage != stage
                || snapshot.Intensity != stage - 1 || snapshot.ClearedStages != prior
                || snapshot.Timer >= trial.Duration || previousTrialTimer != 0 && snapshot.Timer > previousTrialTimer)
            {
                FailWipe($"late trial invalid snapshot {snapshot}");
                return;
            }
            if (snapshot.Timer != previousTrialTimer && ++matching == 3)
                Report($"Loopback late trial observed {role} stage={stage} remaining={snapshot.Timer}");
            previousTrialTimer = snapshot.Timer;
            if (!matched && File.Exists(Path.Combine(Main.SavePath, $"sample-{stage}.enabled")))
            {
                if (role == "Reader0" && (!owner.HasBuff<TribulationPressureBuff>() || owner.HasBuff<ArchiveLockBuff>() != (trial.Kind == 4)))
                {
                    FailWipe("missing local trial effects");
                    return;
                }
                if (!server && !CheckEnergyTrialTooltip(Main.LocalPlayer.GetModPlayer<XianXiaPlayer>(), stage, cleared: false)) return;
                matched = true;
                Report($"Loopback late trial sampled {role} stage={stage} remaining={snapshot.Timer}");
            }
            return;
        }
        if (!matched || snapshot.Stage != stage || snapshot.ClearedStages != complete
            || snapshot is not { TrialStage: 0, Kind: 0, Intensity: 0 })
        {
            FailWipe($"invalid late completion {snapshot}");
            return;
        }
        if (++stable < 45) return;
        if (owner.HasBuff<TribulationPressureBuff>() || owner.HasBuff<ArchiveLockBuff>())
        {
            FailWipe("trial effects remained");
            return;
        }
        if (!server && !CheckEnergyTrialTooltip(Main.LocalPlayer.GetModPlayer<XianXiaPlayer>(), stage, cleared: true)) return;
        Report($"Loopback late trial cleared {role} stage={stage} masks={complete},0");
        if (role == "Reader1" || ++lateIndex == LateStages.Length) role = null;
        previousTrialTimer = stable = matching = seeded = 0;
        matched = false;
    }

    private bool CheckEnergyTrialTooltip(XianXiaPlayer state, int stage, bool cleared)
    {
        string text = SpiritualEnergyUIState.TooltipText(state);
        bool localTrialActive = !cleared && role == "Reader0";
        var trials = new[] { (3, "Minor"), (5, "HeartDemon"), (6, "HeavenTablet"), (8, "DaoSevering") };
        if (localTrialActive != (state.tribulationTimer > 0)
            || text.Contains(Language.GetTextValue("Mods.XianXia.CultivationStatus.NoActiveTrial"), System.StringComparison.Ordinal) == localTrialActive
            || trials.Any(trial =>
            {
                string advice = Language.GetTextValue($"Mods.XianXia.CultivationStatus.{trial.Item2}TrialAdvice");
                return advice.Contains("Mods.XianXia.")
                    || text.Contains("\n" + advice, System.StringComparison.Ordinal) != (localTrialActive && trial.Item1 == stage);
            })
            || !text.EndsWith(Language.GetTextValue("Mods.XianXia.CultivationStatus.DragHint"), System.StringComparison.Ordinal))
        {
            FailWipe($"energy tooltip shows wrong local trial advice: {role}");
            return false;
        }
        static string WithoutWhitespace(string value) => new(value.Where(character => !char.IsWhiteSpace(character)).ToArray());
        foreach (float scale in new[] { CultivationPanelLayoutRules.SafeScale(Main.UIScale), 1.25f, 1.5f }.Distinct())
        {
            string wrapped = SpiritualEnergyUIState.FitTooltip(state, Main.screenWidth, Main.screenHeight, scale);
            var size = FontAssets.MouseText.Value.MeasureString(wrapped);
            string actual = WithoutWhitespace(wrapped);
            bool compact = role == "Reader1" && actual == WithoutWhitespace(SpiritualEnergyUIState.TooltipText(state, includeDiscoveryDetails: false));
            if (size.X <= 0 || size.Y <= 0 || size.X * scale > Main.screenWidth || size.Y * scale > Main.screenHeight
                || !compact && actual != WithoutWhitespace(text))
            {
                FailWipe($"energy tooltip exceeds viewport or loses text {role}: {size} at {scale}");
                return false;
            }
            Report($"Loopback late trial energy tooltip {role} stage={stage} culture={Language.ActiveCulture.Name} phase={(cleared ? "cleared" : "sample")} width={size.X:0} height={size.Y:0} scale={scale:0.00} compact={compact}");
        }
        return true;
    }
}
