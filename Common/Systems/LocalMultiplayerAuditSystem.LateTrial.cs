using System.IO;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;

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
            if (observer.active || (lateIndex == 0 && state.CaptureSnapshot().Stage != 0)) { FailWipe("late trial fixture"); return; }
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
        Report($"Loopback late trial cleared {role} stage={stage} masks={complete},0");
        if (role == "Reader1" || ++lateIndex == LateStages.Length) role = null;
        previousTrialTimer = stable = matching = seeded = 0;
        matched = false;
    }
}
