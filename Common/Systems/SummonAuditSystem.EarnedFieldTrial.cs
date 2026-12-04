using System;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedFieldTrial(Action<bool, string> check, XianXiaPlayer state, CultivationStage stage)
    {
        var update = typeof(XianXiaPlayer).GetMethod("UpdateTribulation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int[] slots = Enumerable.Range(0, Main.maxProjectiles).Where(i => !Main.projectile[i].active).ToArray();
        Projectile[] original = slots.Select(i => Main.projectile[i]).ToArray();
        var before = state.CaptureSnapshot();
        int duration = state.tribulationTimer, intensity = state.tribulationIntensity, cap = state.maxSpiritualEnergy;
        bool tablet = stage == CultivationStage.SpiritSevering;
        bool finalStage = stage == CultivationStage.DaoSevering;
        var nextStage = tablet ? CultivationStage.Tribulation : CultivationStage.DaoSevering;
        var kind = tablet ? XianXiaPlayer.TribulationKind.HeavenTablet : XianXiaPlayer.TribulationKind.DaoSevering;
        int interval = tablet ? Math.Max(60, 200 - intensity * 15) : Math.Max(70, 280 - intensity * 20);
        int expectedDuration = 60 * (tablet ? 40 + intensity * 3 : 50 + intensity * 4);
        int fieldsPerWave = tablet ? 4 : 3;
        int warningsPerWave = tablet ? 1 : 0;
        long session = state.TribulationSession;
        Projectile[] ActiveShots() => slots.Select(i => Main.projectile[i]).Where(shot => shot.active).ToArray();
        try
        {
            check(duration == expectedDuration && intensity >= 5 && session > 0 && state.tribulationKind == kind
                && !state.CanRetryTribulation()
                && (finalStage || state.GetBreakthroughFailure(nextStage) == "TribulationUnfinished"),
                $"native earned {stage} item starts a full {kind} trial");
            for (int tick = duration - 1; tick > 0; tick--)
            {
                update.Invoke(state, null);
                if (tick % interval == 0 || tick % interval == 1)
                {
                    int waves = (duration - 1) / interval - (tick - 1) / interval;
                    Projectile[] shots = ActiveShots();
                    check(state.tribulationTimer == tick && shots.Count(shot => shot.ModProjectile is BossArrayFieldProjectile) == waves * fieldsPerWave
                        && shots.Count(shot => shot.ModProjectile is TribulationWarningLineProjectile) == waves * warningsPerWave,
                        $"native earned {kind} trial schedules its registered fields and warnings at each interval");
                }
            }

            Projectile[] pending = ActiveShots();
            Projectile[] fields = pending.Where(shot => shot.ModProjectile is BossArrayFieldProjectile).ToArray();
            if (!tablet)
                check(state.Player.HasBuff(ModContent.BuffType<ArchiveLockBuff>()),
                    "native earned Tribulation realm trial applies the archive lock while active");
            check(state.TribulationSession == session && state.tribulationComprehension == before.Comprehension
                && pending.Length == (fieldsPerWave + warningsPerWave) * ((duration - 1) / interval)
                && pending.All(shot => shot.ModProjectile.CanDamage() == false),
                $"native earned {kind} trial defers rewards and each scheduled hazard begins harmless");
            foreach (Projectile field in fields) field.timeLeft = BossArrayFieldProjectile.Lifetime - BossArrayFieldProjectile.WarningTicks;
            check(fields.All(field => field.ModProjectile.CanDamage() == true),
                $"native {kind} fields retained for the terminal check can damage at their active phase");

            update.Invoke(state, null);
            var completed = state.CaptureSnapshot();
            check(state.tribulationTimer == 0 && state.TribulationSession == 0 && !state.CanRetryTribulation()
                && completed.ClearedStages == (before.ClearedStages | (1 << (int)stage))
                && (finalStage || state.GetBreakthroughFailure(nextStage) != "TribulationUnfinished"),
                $"native earned {kind} survival records {stage} completion and clears its trial gate");
            check(completed.Comprehension == before.Comprehension + 1 && state.maxSpiritualEnergy == cap + 5
                && completed.Energy == Math.Min(cap, before.Energy + 20 + intensity * 8)
                && completed.Pressure == Math.Max(0, before.Pressure - 20 - intensity * 2),
                $"native earned {kind} survival grants one comprehension and the expected recovery");
            check(ActiveShots().SequenceEqual(pending) && pending.All(shot => shot.ModProjectile.CanDamage() == false),
                $"native terminal {kind} tick spawns nothing and immediately disables prior fields");
            foreach (Projectile field in fields) field.ModProjectile.AI();
            update.Invoke(state, null);
            state.HandleTribulationFailure();
            check(fields.All(field => field.timeLeft <= BossArrayFieldProjectile.FadeTicks && field.ModProjectile.CanDamage() == false)
                && state.CaptureSnapshot() == completed,
                $"native retired {kind} fields fade harmlessly and later callbacks cannot replay rewards");
        }
        finally
        {
            for (int i = 0; i < slots.Length; i++) Main.projectile[slots[i]] = original[i];
        }
    }
}
