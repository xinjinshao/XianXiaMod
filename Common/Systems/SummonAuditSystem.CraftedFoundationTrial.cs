using System;
using System.Linq;
using System.Reflection;
using Terraria;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCraftedFoundationTrial(Action<bool, string> check, XianXiaPlayer state)
    {
        var update = typeof(XianXiaPlayer).GetMethod("UpdateTribulation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int[] freeSlots = Enumerable.Range(0, Main.maxProjectiles).Where(i => !Main.projectile[i].active).ToArray();
        Projectile[] originalShots = freeSlots.Select(i => Main.projectile[i]).ToArray();
        var before = state.CaptureSnapshot();
        int previousCap = state.maxSpiritualEnergy;
        int duration = state.tribulationTimer, intensity = state.tribulationIntensity;
        int interval = Math.Max(38, 110 - intensity * 8);
        long session = state.TribulationSession;
        int Warnings() => freeSlots.Count(i => Main.projectile[i].active
            && Main.projectile[i].ModProjectile is TribulationWarningLineProjectile);
        try
        {
            check(session > 0 && duration == 60 * (18 + intensity * 4),
                "native crafted Foundation pill starts one full-length authority trial");
            for (int tick = 1; tick < duration; tick++)
                update.Invoke(state, null);
            int warnings = Warnings();
            check(state.tribulationTimer == 1 && state.TribulationSession == session
                && state.tribulationComprehension == before.Comprehension && warnings == (duration - 1) / interval,
                "native full Foundation countdown schedules warnings at the registered cadence and defers success");

            update.Invoke(state, null);
            var completed = state.CaptureSnapshot();
            check(state.tribulationTimer == 0 && state.TribulationSession == 0 && Warnings() == warnings
                && state.tribulationKind == XianXiaPlayer.TribulationKind.None && !state.CanRetryTribulation()
                && completed.ClearedStages == (before.ClearedStages | (1 << (int)CultivationStage.Foundation)),
                "native final Foundation tick records completion without scheduling another warning");
            check(completed.Comprehension == before.Comprehension + 1 && state.maxSpiritualEnergy == previousCap + 5
                && completed.Energy == Math.Min(previousCap, before.Energy + 20 + intensity * 8)
                && completed.Pressure == Math.Max(0, before.Pressure - 20 - intensity * 2)
                && completed.Revision == before.Revision + 1u,
                "native Foundation survival grants exactly one comprehension and the correct resource recovery");
            update.Invoke(state, null);
            state.HandleTribulationFailure();
            check(state.CaptureSnapshot() == completed && Warnings() == warnings,
                "native post-completion ticks and failure callbacks never replay Foundation rewards");
        }
        finally
        {
            for (int i = 0; i < freeSlots.Length; i++) Main.projectile[freeSlots[i]] = originalShots[i];
        }
    }
}
