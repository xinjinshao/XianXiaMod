using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace XianXia.Common.Players;

// SceneMetrics/TileCountsAvailable describe the local client's scene. Dedicated
// servers instead cache an independent, vanilla-sized scan for each player.
public class ServerBiomePlayer : ModPlayer
{
    private int[] counts;
    private Point lastCenter;
    private uint? lastScan;

    internal void ResetScan() { counts = null; lastCenter = default; lastScan = null; }
    internal void InvalidateScan() => lastScan = null;
    public override void Initialize() => ResetScan();
    public override void OnEnterWorld() => ResetScan();
    public override void UpdateDead() => ResetScan();

    // Validate in world space before Terraria converts coordinates to tile-sized integers.
    // Non-finite/huge inputs can otherwise wrap, overflow distance checks or scan unrelated tiles.
    internal static bool CanReceiveBiomeEffects(Player player) =>
        player is { active: true, dead: false, ghost: false };

    internal static bool TryScanCenter(Player player, out Point center)
    {
        center = default;
        if (!CanReceiveBiomeEffects(player) || Main.maxTilesX <= 0 || Main.maxTilesY <= 0) return false;
        Vector2 position = player.Center;
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y)
            || position.X < 0 || position.Y < 0
            || position.X >= Main.maxTilesX * 16d || position.Y >= Main.maxTilesY * 16d) return false;
        center = position.ToTileCoordinates();
        return true;
    }

    public int Count(int tileType)
    {
        if (Main.netMode != NetmodeID.Server || !TryScanCenter(Player, out Point center))
        {
            ResetScan();
            return 0;
        }
        uint tick = Main.GameUpdateCount;
        if (lastScan is not uint scannedAt || unchecked(tick - scannedAt) >= 60
            || Math.Abs(center.X - lastCenter.X) > 8 || Math.Abs(center.Y - lastCenter.Y) > 8)
        {
            counts ??= new int[TileLoader.TileCount];
            Array.Clear(counts);
            lastCenter = center;
            lastScan = tick;
            int left = Math.Max(0, center.X - Main.buffScanAreaWidth / 2);
            int top = Math.Max(0, center.Y - Main.buffScanAreaHeight / 2);
            int right = Math.Min(Main.maxTilesX, center.X - Main.buffScanAreaWidth / 2 + Main.buffScanAreaWidth);
            int bottom = Math.Min(Main.maxTilesY, center.Y - Main.buffScanAreaHeight / 2 + Main.buffScanAreaHeight);
            var tiles = Main.tile;
            for (int x = left; x < right; x++)
                for (int y = top; y < bottom; y++)
                {
                    Tile tile = tiles[x, y];
                    if (!tile.HasTile) continue;
                    int type = tile.TileType;
                    if (type < counts.Length) counts[type]++;
                }
        }
        return tileType >= 0 && tileType < counts.Length ? counts[tileType] : 0;
    }
}
