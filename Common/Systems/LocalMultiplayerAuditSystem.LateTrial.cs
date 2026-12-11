using System.IO;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int previousTrialTimer;

    private void CheckLateTrial(bool server)
    {
        if (!server)
        {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = System.Math.Max(2, Main.LocalPlayer.immuneTime);
        }
        Player owner = Main.player[0], observer = Main.player[1];
        if (!owner.active || owner.name != "Reader0") return;
        var state = owner.GetModPlayer<XianXiaPlayer>();
        if (server && seeded == 0)
        {
            if (!state.NetworkInitialized) return;
            if (observer.active || state.CaptureSnapshot().Stage != 0) { FailWipe("late trial fixture"); return; }
            state.ApplySnapshot(state.CaptureSnapshot() with { Stage = 8, Discovered = true, ClearedStages = 248 });
            if (!state.TryRetryTribulation()) { FailWipe("late trial start"); return; }
            state.SyncPlayer(-1, -1, false);
            seeded = 1;
            Report("Loopback late trial started");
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
        if (previousTrialTimer == 0 && snapshot.Stage == 0) return;
        if (snapshot.Timer > 0)
        {
            if (snapshot is not { Stage: 8, Kind: 4, TrialStage: 8, Intensity: 7, ClearedStages: 248 }
                || snapshot.Timer >= 4680 || previousTrialTimer != 0 && snapshot.Timer > previousTrialTimer)
            {
                FailWipe($"late trial invalid snapshot {snapshot}");
                return;
            }
            if (snapshot.Timer != previousTrialTimer && ++matching == 3)
                Report($"Loopback late trial observed {role} remaining={snapshot.Timer}");
            previousTrialTimer = snapshot.Timer;
            if (!matched && File.Exists(Path.Combine(Main.SavePath, "sample.enabled")))
            {
                if (role == "Reader0" && (!owner.HasBuff<TribulationPressureBuff>() || !owner.HasBuff<ArchiveLockBuff>()))
                {
                    FailWipe("missing local trial effects");
                    return;
                }
                matched = true;
                Report($"Loopback late trial sampled {role} remaining={snapshot.Timer}");
            }
            return;
        }
        if (!matched || snapshot is not { Stage: 8, TrialStage: 0, Kind: 0, Intensity: 0, ClearedStages: 504 })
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
        Report($"Loopback late trial cleared {role} masks=504,0");
        role = null;
    }
}
