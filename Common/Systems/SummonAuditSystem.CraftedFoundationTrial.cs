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
        AuditFullMinorTrial(check, state, CultivationStage.Foundation);
        AuditCompletedFoundationSave(check, state);
    }

    private static void AuditFullMinorTrial(Action<bool, string> check, XianXiaPlayer state, CultivationStage stage,
        int? resumedTicks = null)
    {
        var update = typeof(XianXiaPlayer).GetMethod("UpdateTribulation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int[] freeSlots = Enumerable.Range(0, Main.maxProjectiles).Where(i => !Main.projectile[i].active).ToArray();
        Projectile[] originalShots = freeSlots.Select(i => Main.projectile[i]).ToArray();
        var before = state.CaptureSnapshot();
        int previousCap = state.maxSpiritualEnergy;
        int duration = state.tribulationTimer, intensity = state.tribulationIntensity;
        int baseDuration = 60 * (18 + intensity * 4);
        int expectedDuration = resumedTicks ?? (int)(baseDuration * Math.Max(0.7f, 1f - before.Attempts * 0.1f));
        int interval = Math.Max(38, 110 - intensity * 8);
        long session = state.TribulationSession;
        int Warnings() => freeSlots.Count(i => Main.projectile[i].active
            && Main.projectile[i].ModProjectile is TribulationWarningLineProjectile);
        Projectile[] Strikes() => freeSlots.Select(i => Main.projectile[i]).Where(shot => shot.active
            && shot.ModProjectile is TribulationLightningProjectile).ToArray();
        try
        {
            check(session > 0 && duration == expectedDuration
                && state.tribulationStage == (int)stage && state.tribulationKind == XianXiaPlayer.TribulationKind.Minor,
                $"native {stage} authority minor trial starts with the expected remaining duration: {duration}");
            Projectile finalWarning = null;
            for (int tick = 1; tick < duration; tick++)
            {
                var existing = state.tribulationTimer == interval + 1
                    ? freeSlots.Where(i => Main.projectile[i].active).ToHashSet() : null;
                update.Invoke(state, null);
                if (existing != null)
                {
                    int slot = freeSlots.Single(i => !existing.Contains(i) && Main.projectile[i].active
                        && Main.projectile[i].ModProjectile is TribulationWarningLineProjectile);
                    finalWarning = Main.projectile[slot];
                    check(finalWarning.ModProjectile.CanDamage() == false
                        && finalWarning.timeLeft == TribulationWarningLineProjectile.Lifetime,
                        "native final personal warning is harmless when scheduled");
                }
                if (finalWarning?.active == true)
                {
                    finalWarning.ModProjectile.AI();
                    if (finalWarning.timeLeft == 1)
                        check(Strikes().Length == 0, "native final personal warning waits its full lifetime before striking");
                    if (--finalWarning.timeLeft == 0) finalWarning.Kill();
                }
            }
            int warnings = Warnings();
            Projectile[] strikes = Strikes();
            check(strikes.Length == 1 && strikes[0].ModProjectile.CanDamage() == true,
                "native expired personal warning releases exactly one damaging strike while the trial remains active");
            check(state.tribulationTimer == 1 && state.TribulationSession == session
                && state.tribulationComprehension == before.Comprehension && warnings + strikes.Length == (duration - 1) / interval,
                $"native full {stage} countdown schedules warnings at the registered cadence and defers success");

            update.Invoke(state, null);
            var completed = state.CaptureSnapshot();
            check(state.tribulationTimer == 0 && state.TribulationSession == 0 && Warnings() == warnings
                && state.tribulationKind == XianXiaPlayer.TribulationKind.None && !state.CanRetryTribulation()
                && completed.ClearedStages == (before.ClearedStages | (1 << (int)stage)),
                $"native final {stage} tick records completion without scheduling another warning");
            check(completed.Comprehension == before.Comprehension + 1 && state.maxSpiritualEnergy == previousCap + 5
                && completed.Energy == Math.Min(previousCap, before.Energy + 20 + intensity * 8)
                && completed.Pressure == Math.Max(0, before.Pressure - 20 - intensity * 2)
                && completed.Revision == before.Revision + 1u,
                $"native {stage} survival grants exactly one comprehension and the correct resource recovery");
            Projectile finalStrike = strikes.Single();
            check(finalStrike.ModProjectile.CanDamage() == false,
                $"native completed {stage} trial immediately removes damage from its remaining strike");
            finalStrike.ModProjectile.AI();
            check(finalStrike.timeLeft <= TribulationLightningProjectile.CancellationFade
                && finalStrike.ModProjectile.CanDamage() == false,
                $"native completed {stage} strike enters the bounded harmless fade");
            update.Invoke(state, null);
            state.HandleTribulationFailure();
            check(state.CaptureSnapshot() == completed && Warnings() == warnings,
                $"native post-completion ticks and failure callbacks never replay {stage} rewards");
        }
        finally
        {
            for (int i = 0; i < freeSlots.Length; i++) Main.projectile[freeSlots[i]] = originalShots[i];
        }
    }
}
