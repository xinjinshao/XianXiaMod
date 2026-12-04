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
    private ulong nextScan;
    private bool scanned, sword, thunder, rift, alchemy, forge;

    internal void ResetScan()
    {
        scanned = sword = thunder = rift = alchemy = forge = false;
        lastCenter = default; nextScan = 0;
    }
    public override void Initialize() => ResetScan();
    public override void OnEnterWorld() => ResetScan();
    public override void UpdateDead() => ResetScan();

    private void ApplyStationBuff(int buff) => global::XianXia.Common.Systems.AuthoritativeBuffSync.Apply(Player, buff,
        Main.netMode == NetmodeID.Server ? SwordBuffDuration : 2, Main.netMode == NetmodeID.Server ? SwordBuffRefreshThreshold : -1);

    public override void PostUpdateEquips()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ServerBiomePlayer.TryScanCenter(Player, out Point center) || Player.dead)
        {
            ResetScan();
            return;
        }
        if (!scanned || center != lastCenter || Main.GameUpdateCount >= nextScan)
        {
            scanned = true;
            lastCenter = center;
            nextScan = Main.GameUpdateCount + 15;
            sword = thunder = rift = alchemy = forge = false;
            int swordType = ModContent.TileType<SwordTabletTile>();
            int thunderType = ModContent.TileType<SingingThunderStoneTile>();
            int riftType = ModContent.TileType<RiftMembraneTile>();
            int alchemyType = ModContent.TileType<Content.Tiles.Stations.AlchemyCauldronTile>();
            int forgeType = ModContent.TileType<Content.Tiles.Stations.ArtifactForgeTile>();
            for (int x = Math.Max(0, center.X - RadiusX); x <= Math.Min(Main.maxTilesX - 1, center.X + RadiusX); x++)
                for (int y = Math.Max(0, center.Y - RadiusY); y <= Math.Min(Main.maxTilesY - 1, center.Y + RadiusY); y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (!tile.HasTile || tile.IsActuated) continue;
                    sword |= tile.TileType == swordType;
                    thunder |= tile.TileType == thunderType;
                    rift |= tile.TileType == riftType;
                    alchemy |= tile.TileType == alchemyType;
                    forge |= tile.TileType == forgeType;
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
