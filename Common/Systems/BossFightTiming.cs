using System;
using System.Text.Json;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

public sealed class BossFightTiming : GlobalNPC
{
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("XIANXIA_RECORD_BOSS_FIGHTS") == "1";
    private static readonly bool Audit = IsAuditRun(
        Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SUMMONS"), Environment.GetCommandLineArgs());

    internal static bool IsAuditRun(string summonsAudit, string[] args) =>
        summonsAudit == "1" || Array.IndexOf(args, "-xianxia-loopback") >= 0;
    private uint? spawnTick;
    private int activePlayersAtSpawn;
    private int livingPlayersAtSpawn;
    private int lifeAtSpawn;
    private int contactDamageAtSpawn;

    public override bool InstancePerEntity => true;

    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        lateInstantiation && npc.boss && npc.ModNPC?.Mod == Mod;

    public override void SetDefaults(NPC npc) => spawnTick = null;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Enabled)
            Begin(npc, Main.GameUpdateCount);
    }

    public override void OnKill(NPC npc)
    {
        if (Complete(npc, Main.GameUpdateCount) is { } sample)
            Mod.Logger.Info("BossFightTiming " + JsonSerializer.Serialize(sample));
    }

    internal void Begin(NPC npc, uint tick)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        spawnTick = tick;
        activePlayersAtSpawn = 0;
        livingPlayersAtSpawn = 0;
        foreach (Player player in Main.ActivePlayers)
        {
            activePlayersAtSpawn++;
            if (!player.dead && !player.ghost && player.statLife > 0)
                livingPlayersAtSpawn++;
        }
        lifeAtSpawn = npc.lifeMax;
        contactDamageAtSpawn = npc.damage;
    }

    internal Sample? Complete(NPC npc, uint tick)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || spawnTick is not uint start)
            return null;

        spawnTick = null;
        int creditedParticipants = 0;
        for (int slot = 0; slot < Main.maxPlayers; slot++)
        {
            if (npc.playerInteraction[slot])
                creditedParticipants++;
        }
        return new Sample(npc.ModNPC.Name, Main.GameMode, Main.getGoodWorld, Main.zenithWorld, activePlayersAtSpawn,
            livingPlayersAtSpawn, creditedParticipants, lifeAtSpawn, contactDamageAtSpawn, unchecked(tick - start), Audit,
            ModLoader.TryGetMod("CalamityMod", out Mod calamity) ? calamity.Version.ToString() : null);
    }

    internal readonly record struct Sample(string Boss, int Difficulty, bool ForTheWorthy, bool Zenith,
        int ActivePlayersAtSpawn, int LivingPlayersAtSpawn, int CreditedParticipants, int SpawnLife,
        int SpawnContactDamage, uint ElapsedTicks, bool Audit, string CalamityVersion);
}
