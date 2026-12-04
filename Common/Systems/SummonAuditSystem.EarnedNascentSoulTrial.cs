using System;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEarnedNascentSoulTrial(Action<bool, string> check, XianXiaPlayer state)
    {
        var update = typeof(XianXiaPlayer).GetMethod("UpdateTribulation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int[] slots = Enumerable.Range(0, Main.maxNPCs).Where(i => !Main.npc[i].active).ToArray();
        NPC[] originals = slots.Select(i => Main.npc[i]).ToArray();
        var before = state.CaptureSnapshot();
        int cap = state.maxSpiritualEnergy;
        int duration = state.tribulationTimer, intensity = state.tribulationIntensity;
        int interval = Math.Max(90, 350 - intensity * 25);
        long session = state.TribulationSession;
        NPC[] ActiveDemons() => slots.Select(i => Main.npc[i]).Where(npc => npc.active).ToArray();
        try
        {
            check(duration == 60 * (30 + intensity * 3) && session > 0
                && state.GetBreakthroughFailure(CultivationStage.SpiritSevering) == "TribulationUnfinished",
                "native earned scroll starts a full Heart Demon trial and blocks the next realm");
            for (int tick = duration - 1; tick > 0; tick--)
            {
                update.Invoke(state, null);
                if (tick % interval == 0 || tick % interval == 1)
                    check(state.tribulationTimer == tick && ActiveDemons().Length == (duration - 1) / interval - (tick - 1) / interval,
                        "native earned Heart Demon trial spawns only at authority countdown intervals");
            }

            NPC[] demons = ActiveDemons();
            int demonType = ModContent.NPCType<StarEclipsedCultivator>();
            check(state.TribulationSession == session && state.tribulationComprehension == before.Comprehension
                && demons.Length == (duration - 1) / interval && demons.All(npc => npc.type == demonType
                    && npc.GetGlobalNPC<HeartDemonStats>().IsHeartDemon && CanHit(npc)),
                "native earned Heart Demon spawns are owned threats and rewards wait until the final tick");

            update.Invoke(state, null);
            var completed = state.CaptureSnapshot();
            check(state.tribulationTimer == 0 && state.TribulationSession == 0 && !state.CanRetryTribulation()
                && completed.ClearedStages == (before.ClearedStages | (1 << (int)CultivationStage.NascentSoul))
                && state.GetBreakthroughFailure(CultivationStage.SpiritSevering) != "TribulationUnfinished",
                "native earned Heart Demon survival credits Nascent Soul and clears its trial gate");
            check(completed.Comprehension == before.Comprehension + 1 && state.maxSpiritualEnergy == cap + 5
                && completed.Energy == Math.Min(cap, before.Energy + 20 + intensity * 8)
                && completed.Pressure == Math.Max(0, before.Pressure - 20 - intensity * 2),
                "native earned Heart Demon survival grants one comprehension and the expected recovery");
            check(ActiveDemons().SequenceEqual(demons) && demons.All(npc => !CanHit(npc)),
                "native terminal Heart Demon tick spawns nothing and immediately disables prior contact damage");
            foreach (NPC demon in demons) NPCLoader.PreAI(demon);
            update.Invoke(state, null);
            state.HandleTribulationFailure();
            check(ActiveDemons().Length == 0 && state.CaptureSnapshot() == completed,
                "native retired Heart Demons despawn and later callbacks cannot replay Nascent Soul rewards");
        }
        finally
        {
            for (int i = 0; i < slots.Length; i++) Main.npc[slots[i]] = originals[i];
        }

        bool CanHit(NPC npc)
        {
            int cooldown = 0;
            return NPCLoader.CanHitPlayer(npc, state.Player, ref cooldown);
        }
    }
}
