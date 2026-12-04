using System;
using System.Linq;
using System.Reflection;
using Terraria;
using XianXia.Common.Players;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedHeavenTabletTrial(Action<bool, string> check, XianXiaPlayer state)
    {
        var update = typeof(XianXiaPlayer).GetMethod("UpdateTribulation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int[] slots = Enumerable.Range(0, Main.maxProjectiles).Where(i => !Main.projectile[i].active).ToArray();
        Projectile[] original = slots.Select(i => Main.projectile[i]).ToArray();
        var before = state.CaptureSnapshot();
        int duration = state.tribulationTimer, intensity = state.tribulationIntensity, cap = state.maxSpiritualEnergy;
        int interval = Math.Max(60, 200 - intensity * 15);
        long session = state.TribulationSession;
        Projectile[] ActiveShots() => slots.Select(i => Main.projectile[i]).Where(shot => shot.active).ToArray();
        try
        {
            check(duration == 60 * (40 + intensity * 3) && intensity >= 5 && session > 0
                && state.GetBreakthroughFailure(CultivationStage.Tribulation) == "TribulationUnfinished",
                "native earned fragment starts a full Heaven Tablet trial and blocks the next realm");
            for (int tick = duration - 1; tick > 0; tick--)
            {
                update.Invoke(state, null);
                if (tick % interval == 0 || tick % interval == 1)
                {
                    int waves = (duration - 1) / interval - (tick - 1) / interval;
                    Projectile[] shots = ActiveShots();
                    check(state.tribulationTimer == tick && shots.Count(shot => shot.ModProjectile is BossArrayFieldProjectile) == waves * 4
                        && shots.Count(shot => shot.ModProjectile is TribulationWarningLineProjectile) == waves,
                        "native earned Heaven Tablet trial schedules four fields and one lightning warning per interval");
                }
            }

            Projectile[] pending = ActiveShots();
            Projectile[] fields = pending.Where(shot => shot.ModProjectile is BossArrayFieldProjectile).ToArray();
            check(state.TribulationSession == session && state.tribulationComprehension == before.Comprehension
                && pending.Length == 5 * ((duration - 1) / interval)
                && pending.All(shot => shot.ModProjectile.CanDamage() == false),
                "native earned Heaven Tablet trial defers rewards and each scheduled hazard begins harmless");
            foreach (Projectile field in fields) field.timeLeft = BossArrayFieldProjectile.Lifetime - BossArrayFieldProjectile.WarningTicks;
            check(fields.All(field => field.ModProjectile.CanDamage() == true),
                "native Heaven Tablet fields retained for the terminal check can damage at their active phase");

            update.Invoke(state, null);
            var completed = state.CaptureSnapshot();
            check(state.tribulationTimer == 0 && state.TribulationSession == 0 && !state.CanRetryTribulation()
                && completed.ClearedStages == (before.ClearedStages | (1 << (int)CultivationStage.SpiritSevering))
                && state.GetBreakthroughFailure(CultivationStage.Tribulation) != "TribulationUnfinished",
                "native earned Heaven Tablet survival credits Spirit Severing and clears its trial gate");
            check(completed.Comprehension == before.Comprehension + 1 && state.maxSpiritualEnergy == cap + 5
                && completed.Energy == Math.Min(cap, before.Energy + 20 + intensity * 8)
                && completed.Pressure == Math.Max(0, before.Pressure - 20 - intensity * 2),
                "native earned Heaven Tablet survival grants one comprehension and the expected recovery");
            check(ActiveShots().SequenceEqual(pending) && pending.All(shot => shot.ModProjectile.CanDamage() == false),
                "native terminal Heaven Tablet tick spawns nothing and immediately disables prior fields");
            foreach (Projectile field in fields) field.ModProjectile.AI();
            update.Invoke(state, null);
            state.HandleTribulationFailure();
            check(fields.All(field => field.timeLeft <= BossArrayFieldProjectile.FadeTicks && field.ModProjectile.CanDamage() == false)
                && state.CaptureSnapshot() == completed,
                "native retired Heaven Tablet fields fade harmlessly and later callbacks cannot replay rewards");
        }
        finally
        {
            for (int i = 0; i < slots.Length; i++) Main.projectile[slots[i]] = original[i];
        }
    }
}
