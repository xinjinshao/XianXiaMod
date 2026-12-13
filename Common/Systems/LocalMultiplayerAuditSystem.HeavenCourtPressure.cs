using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Biomes;

namespace XianXia.Common.Systems;

public sealed class HeavenCourtSpawnPressureAudit : GlobalNPC
{
    public override bool IsLoadingEnabled(Mod mod) => File.Exists(Path.Combine(Main.SavePath, "heaven-population.enabled"));

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (Main.netMode == NetmodeID.Server)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordCourtSpawnPressure(player, spawnRate, maxSpawns);
    }

    public override void EditSpawnRange(Player player, ref int spawnRangeX, ref int spawnRangeY, ref int safeRangeX, ref int safeRangeY)
    {
        if (Main.netMode == NetmodeID.Server)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordCourtSpawnSearch(player);
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private int courtRateChecks, courtAtCapacity, courtSearches, courtSpawnPeriodMin = int.MaxValue, courtSpawnPeriodMax;
    private int courtSpawnCapMin = int.MaxValue, courtSpawnCapMax;
    private float courtNearbyNpcPeak;

    private bool IsCourtSpawnPlayer(Player player) =>
        role == "server" && companionStep == HeavenCourtPopulationStep && courtPopulationStarted && !courtPopulationDone
        && player.whoAmI is 0 or 1 && player.InModBiome<FallenHeavenPalaceBiome>();

    internal void RecordCourtSpawnPressure(Player player, int spawnRate, int maxSpawns)
    {
        if (!IsCourtSpawnPlayer(player)) return;
        courtRateChecks++;
        if (player.nearbyActiveNPCs >= maxSpawns) courtAtCapacity++;
        courtSpawnPeriodMin = Math.Min(courtSpawnPeriodMin, spawnRate);
        courtSpawnPeriodMax = Math.Max(courtSpawnPeriodMax, spawnRate);
        courtSpawnCapMin = Math.Min(courtSpawnCapMin, maxSpawns);
        courtSpawnCapMax = Math.Max(courtSpawnCapMax, maxSpawns);
        courtNearbyNpcPeak = Math.Max(courtNearbyNpcPeak, player.nearbyActiveNPCs);
    }

    internal void RecordCourtSpawnSearch(Player player)
    {
        if (IsCourtSpawnPlayer(player)) courtSearches++;
    }

    private void ReportCourtSpawnPressure(string phase)
    {
        int periodMin = courtRateChecks == 0 ? 0 : courtSpawnPeriodMin;
        int capMin = courtRateChecks == 0 ? 0 : courtSpawnCapMin;
        string peak = courtNearbyNpcPeak.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        Report($"Loopback heaven pressure {phase} checks={courtRateChecks} capped={courtAtCapacity} searches={courtSearches} "
            + $"period={periodMin}/{courtSpawnPeriodMax} cap={capMin}/{courtSpawnCapMax} nearbyPeak={peak}");
        courtRateChecks = courtAtCapacity = courtSearches = courtSpawnPeriodMax = courtSpawnCapMax = 0;
        courtSpawnPeriodMin = courtSpawnCapMin = int.MaxValue;
        courtNearbyNpcPeak = 0;
    }
}
