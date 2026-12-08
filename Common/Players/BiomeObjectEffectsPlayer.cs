using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Tiles;

namespace XianXia.Common.Players;

// Each player scans their own nearby area; effects never multiply by tile count.
public class BiomeObjectEffectsPlayer : ModPlayer
{
    public const int RadiusX = 20, RadiusY = 15;
    public const int SwordBuffDuration = 30, SwordBuffRefreshThreshold = 15;
    private Point lastCenter;
    private uint lastScan;
    private bool scanned, sword, thunder, rift, alchemy, forge;

    internal void ResetScan()
    {
        scanned = sword = thunder = rift = alchemy = forge = false;
        lastCenter = default; lastScan = 0;
    }
    public override void Initialize() => ResetScan();
    public override void OnEnterWorld() => ResetScan();
    public override void UpdateDead() => ResetScan();

    internal void InvalidateNearTileChange(int x, int y, int width, int height)
    {
        // The callback coordinates may describe any frame of a multi-tile object.
        if (scanned && Math.Abs(lastCenter.X - x) <= RadiusX + width - 1
            && Math.Abs(lastCenter.Y - y) <= RadiusY + height - 1)
            scanned = false;
    }

    private void ApplyStationBuff(int buff) => global::XianXia.Common.Systems.AuthoritativeBuffSync.Apply(Player, buff,
        Main.netMode == NetmodeID.Server ? SwordBuffDuration : 2, Main.netMode == NetmodeID.Server ? SwordBuffRefreshThreshold : -1);

    public override void PostUpdateEquips()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ServerBiomePlayer.TryScanCenter(Player, out Point center) || Player.dead)
        {
            ResetScan();
            return;
        }
        uint tick = Main.GameUpdateCount;
        if (!scanned || center != lastCenter || unchecked(tick - lastScan) >= 15)
        {
            scanned = true;
            lastCenter = center;
            lastScan = tick;
            sword = thunder = rift = alchemy = forge = false;
            int swordType = ModContent.TileType<SwordTabletTile>();
            int thunderType = ModContent.TileType<SingingThunderStoneTile>();
            int riftType = ModContent.TileType<RiftMembraneTile>();
            int alchemyType = ModContent.TileType<Content.Tiles.Stations.AlchemyCauldronTile>();
            int forgeType = ModContent.TileType<Content.Tiles.Stations.ArtifactForgeTile>();
            int minY = Math.Max(0, center.Y - RadiusY);
            int maxY = Math.Min(Main.maxTilesY - 1, center.Y + RadiusY);
            int maxX = Math.Min(Main.maxTilesX - 1, center.X + RadiusX);
            for (int x = Math.Max(0, center.X - RadiusX); x <= maxX && !(sword && thunder && rift && alchemy && forge); x++)
                for (int y = minY; y <= maxY; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (!tile.HasTile || tile.IsActuated) continue;
                    int type = tile.TileType;
                    sword |= type == swordType;
                    thunder |= type == thunderType;
                    rift |= type == riftType;
                    alchemy |= type == alchemyType;
                    forge |= type == forgeType;
                    if (sword && thunder && rift && alchemy && forge)
                        break;
                }
        }
        XianXiaPlayer state = Player.GetModPlayer<XianXiaPlayer>();
        if (sword) {
            int buff = ModContent.BuffType<Content.Buffs.TribulationResistanceBuff>();
            if (Main.netMode == NetmodeID.Server) {
                // Only the authority scans tiles. Explicitly notify the owner, with a short
                // lease so latency does not consume the entire buff and refreshes are bounded.
                int index = Player.FindBuffIndex(buff);
                if (index < 0 || Player.buffTime[index] <= SwordBuffRefreshThreshold) {
                    Player.AddBuff(buff, SwordBuffDuration);
                    index = Player.FindBuffIndex(buff);
                    if (index >= 0) global::XianXia.Common.Systems.AuthoritativeBuffSync.Send(Player, buff, Player.buffTime[index]);
                }
            } else Player.AddBuff(buff, 2);
        }
        if (alchemy) ApplyStationBuff(ModContent.BuffType<Content.Buffs.AlchemyInsightBuff>());
        if (forge) ApplyStationBuff(ModContent.BuffType<Content.Buffs.ArtifactResonanceBuff>());
        if (thunder) state.spiritualEnergyRegenBonus += 1;
        if (rift && Main.GameUpdateCount % 120 == 0) state.spiritPressure = Math.Min(100, state.spiritPressure + 1);
    }
}
