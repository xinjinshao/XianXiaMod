using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Common.Players;
using XianXia.Content.Tiles;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public sealed class BiomeObjectRemoval : GlobalTile
{
    public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || fail || effectOnly || type < TileID.Count)
            return;

        if (type == ModContent.TileType<SwordTabletTile>() || type == ModContent.TileType<SingingThunderStoneTile>()
            || type == ModContent.TileType<RiftMembraneTile>() || type == ModContent.TileType<AlchemyCauldronTile>()
            || type == ModContent.TileType<ArtifactForgeTile>())
        {
            var data = TileObjectData.GetTileData(type, 0);
            for (int slot = 0; slot < Main.maxPlayers; slot++)
                if (Main.player[slot] is { active: true } player && player.TryGetModPlayer<BiomeObjectEffectsPlayer>(out var effects))
                    effects.InvalidateNearRemoval(i, j, data?.Width ?? 1, data?.Height ?? 1);
        }
    }
}
