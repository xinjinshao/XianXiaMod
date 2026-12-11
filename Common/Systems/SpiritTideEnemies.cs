using System;
using System.IO;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.NPCs.Enemies;
namespace XianXia.Common.Systems;
public class SpiritTideEnemies : GlobalNPC
{
    internal const int FirstShardWave = 2;
    internal const int FirstMothWave = 3;
    internal const int FirstHawkWave = 3;
    public override bool InstancePerEntity=>true;
    private bool tideEnemy;
    private bool tideSpawnApplied;
    private uint tideRun;
    private static int Slime=>ModContent.NPCType<WanderingSpiritSlime>();
    private static int Worm=>ModContent.NPCType<ShatteredJadeWorm>();
    private static int Bat=>ModContent.NPCType<TalismanBat>();
    private static int Shard=>ModContent.NPCType<IronShardSpirit>();
    private static int Moth=>ModContent.NPCType<MiasmaFlowerMoth>();
    private static int Hawk=>ModContent.NPCType<ThunderPatternHawk>();
    private static IEnumerable<(int Type, int Wave, float Weight)> Reinforcements(int wave)
    {
        yield return (Shard, FirstShardWave, wave == FirstShardWave ? 0.3f : 0.65f);
        yield return (Moth, FirstMothWave, 0.25f);
        yield return (Hawk, FirstHawkWave, 0.15f);
    }

    internal static IEnumerable<(int Type, int Wave, float Weight)> ReinforcementsForWave(int wave)
    {
        foreach (var entry in Reinforcements(wave))
            if (entry.Wave <= wave)
                yield return entry;
    }

    internal static int FirstReinforcementWave(int type)
    {
        foreach (var entry in Reinforcements(0))
            if (entry.Type == type)
                return entry.Wave;
        return 0;
    }
    public override void SetDefaults(NPC npc)
    {
        tideEnemy = false;
        tideSpawnApplied = false;
        tideRun = 0;
    }
    public override void ModifyTypeName(NPC npc, ref string typeName)
    {
        if (npc.active && tideEnemy)
            typeName = Language.GetTextValue("Mods.XianXia.SpiritTide.EnemyName", typeName);
    }
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !SpiritTideSystem.CanProgress
            || !SpiritTideSystem.IsLiving(player) || SpiritTideSystem.LocationBlocker(player) != null
            || spawnRate <= 0 || maxSpawns <= 0)
            return;

        int wave = SpiritTideSystem.Wave;
        int intervalPercent = 85 - 10 * wave;
        spawnRate = Math.Max(1, (int)((long)spawnRate * intervalPercent / 100));
        maxSpawns = (int)Math.Min(int.MaxValue, (long)maxSpawns + wave);
    }

    internal static Action<NPCSpawnInfo, string> InspectSpawnCandidate;
    internal static Action<NPC, IEntitySource> InspectSpawn;

    public override void EditSpawnPool(IDictionary<int,float> pool,NPCSpawnInfo info)
    {
        if (InspectSpawnCandidate is { } inspect)
        {
            string reason = !SpiritTideSystem.IsLiving(info.Player) ? "inactive"
                : info.PlayerInTown ? "town" : info.PlayerSafe ? "safe"
                : info.Water ? "water" : info.Sky ? "sky"
                : info.SpawnTileY < 0 || info.SpawnTileY > Main.worldSurface ? "height"
                : SpiritTideSystem.LocationBlocker(info.Player) ?? (SpiritTideSystem.CanProgress ? "eligible" : "paused");
            inspect(info, reason);
        }
        if (Main.netMode == NetmodeID.MultiplayerClient || !SpiritTideSystem.IsLiving(info.Player)
            || info.PlayerInTown || info.PlayerSafe || info.Water || info.Sky || info.SpawnTileY < 0 || info.SpawnTileY > Main.worldSurface
            || SpiritTideSystem.LocationBlocker(info.Player) != null || !SpiritTideSystem.CanProgress)
            return;
        pool.Clear();pool[Slime]=1f;pool[Worm]=SpiritTideSystem.Wave>=2?1f:.4f;pool[Bat]=SpiritTideSystem.Wave>=3?1.4f:.5f;
        foreach (var reinforcement in ReinforcementsForWave(SpiritTideSystem.Wave))
            pool[reinforcement.Type] = reinforcement.Weight;
    }
    public override void OnSpawn(NPC npc,IEntitySource source)
    {
        InspectSpawn?.Invoke(npc, source);
        if (npc.boss)
        {
            SpiritTideSystem.InvalidateAttackScan();
            return;
        }
        if(tideSpawnApplied||Main.netMode==NetmodeID.MultiplayerClient||!SpiritTideSystem.Active
            || source is not EntitySource_SpawnNPC || npc.SpawnedFromStatue) return;
        if (!IsSurfaceHeight(npc.Center.Y)) return;
        int reinforcementWave = FirstReinforcementWave(npc.type);
        if (npc.type != Slime && npc.type != Worm && npc.type != Bat
            && (reinforcementWave == 0 || SpiritTideSystem.Wave < reinforcementWave)) return;
        if (!SpiritTideSystem.CanProgress) return;
        tideSpawnApplied = tideEnemy = true; tideRun=SpiritTideSystem.RunId;
        npc.lifeMax*=1+SpiritTideSystem.Wave;npc.life=npc.lifeMax;
        npc.defDamage = npc.damage = (int)Math.Ceiling(npc.damage * (1f + .25f * SpiritTideSystem.Wave));
        npc.defDefense = npc.defense = npc.defense + SpiritTideSystem.Wave * 3;
        npc.netUpdate = true;
    }
    private static bool IsSurfaceHeight(float y) =>
        float.IsFinite(y) && y >= 0 && y < Main.worldSurface * 16;

    public override void OnKill(NPC npc)
    {
        if (!tideEnemy) return;
        tideEnemy = false;
        if (tideRun == SpiritTideSystem.RunId && IsSurfaceHeight(npc.Center.Y))
            SpiritTideSystem.RegisterKill(npc);
    }

    private bool TideEnded => tideEnemy && (!SpiritTideSystem.Active || Main.dayTime
        || (Main.netMode != NetmodeID.MultiplayerClient && tideRun != SpiritTideSystem.RunId));

    internal bool CanAttack => !tideEnemy || (!TideEnded && SpiritTideSystem.AttacksAllowed());

    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) => CanAttack;

    public override bool PreAI(NPC npc)
    {
        if (!TideEnded)
            return true;
        if (Main.netMode != NetmodeID.MultiplayerClient && npc.active)
        {
            npc.damage = 0;
            npc.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
        return false;
    }
    public override void SendExtraAI(NPC npc,BitWriter bitWriter,BinaryWriter writer)
    {
        writer.Write(tideEnemy);
        if(!tideEnemy)return;
        writer.Write(tideRun);writer.Write(npc.lifeMax);writer.Write(npc.defDamage);writer.Write(npc.defDefense);writer.Write(npc.life);
    }
    public override void ReceiveExtraAI(NPC npc,BitReader bitReader,BinaryReader reader)
    {
        bool incoming = reader.ReadBoolean();
        if (!incoming) { tideEnemy = false; tideRun = 0; return; }
        uint run = reader.ReadUInt32();
        int life = reader.ReadInt32(), damage = reader.ReadInt32(), defense = reader.ReadInt32();
        int current = reader.ReadInt32();
        if (life <= 0 || damage < 0 || defense < 0 || current < 0 || current > life) return;
        tideEnemy = true; tideRun = run;
        npc.lifeMax = life; npc.defDamage = npc.damage = damage; npc.defDefense = npc.defense = defense;
        // Native SyncNPC can encode full life relative to the unboosted local maximum.
        npc.life = current;
    }
}
