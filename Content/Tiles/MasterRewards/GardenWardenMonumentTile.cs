using Terraria.ModLoader;
using XianXia.Common.Items;

namespace XianXia.Content.Tiles.MasterRewards;

public class GardenWardenMonumentTile : MasterBossMonumentTile
{
    protected override int MonumentItem => ModContent.ItemType<global::XianXia.Content.Items.MasterRewards.GardenWardenMonument>();
}
