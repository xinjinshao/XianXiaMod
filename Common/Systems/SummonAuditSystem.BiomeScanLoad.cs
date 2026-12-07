using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditBiomeScanLoad(Action<bool, string> check)
    {
        const int samples = 120;
        var scans = new ServerBiomePlayer[4];
        var cells = new Tile[scans.Length];
        var saved = new AuditTileSnapshot[scans.Length];
        int tileType = ModContent.TileType<SpiritVeinConstructedTile>();
        int y = (int)Main.worldSurface + 10;
        int oldMode = Main.netMode;
        Main.netMode = NetmodeID.Server;
        try
        {
            for (int i = 0; i < scans.Length; i++)
            {
                int x = (i + 1) * Main.maxTilesX / (scans.Length + 1);
                cells[i] = Main.tile[x, y];
                saved[i] = AuditTileSnapshot.Capture(cells[i]);
            }
            var baseline = new int[scans.Length];
            for (int i = 0; i < scans.Length; i++)
            {
                int x = (i + 1) * Main.maxTilesX / (scans.Length + 1);
                var actor = new Player { whoAmI = i, active = true, Center = new Vector2(x * 16 + 8, y * 16 + 8) };
                scans[i] = actor.GetModPlayer<ServerBiomePlayer>();
                cells[i].ClearEverything();
                baseline[i] = scans[i].Count(tileType);
                cells[i].TileType = (ushort)tileType;
            }

            foreach (int players in new[] { 2, 4 })
            {
                var timings = new long[samples];
                bool readingsMatch = true;
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                for (int sample = 0; sample < samples; sample++)
                {
                    for (int i = 0; i < players; i++) cells[i].HasTile = (sample + i) % 2 == 0;
                    long started = Stopwatch.GetTimestamp();
                    for (int i = 0; i < players; i++)
                    {
                        scans[i].InvalidateScan();
                        readingsMatch &= scans[i].Count(tileType) == baseline[i] + ((sample + i) % 2 == 0 ? 1 : 0);
                    }
                    timings[sample] = Stopwatch.GetTimestamp() - started;
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
                Array.Sort(timings);
                double medianUs = timings[samples / 2] * 1_000_000d / Stopwatch.Frequency;
                double p95Us = timings[samples * 95 / 100 - 1] * 1_000_000d / Stopwatch.Frequency;
                check(readingsMatch && allocated == 0, FormattableString.Invariant(
                    $"native biome scan load: actors={players}; batches={samples}; median_us={medianUs:F2}; p95_us={p95Us:F2}; allocated_bytes={allocated}"));
            }
        }
        finally
        {
            for (int i = 0; i < cells.Length; i++) saved[i].Restore(cells[i]);
            Main.netMode = oldMode;
        }
    }
}
