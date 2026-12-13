using Terraria.ModLoader;
using XianXia.Common.Items;

namespace XianXia.Content.Tiles.MasterRewards;

public class MoonboneImmortalMonumentTile : MasterBossMonumentTile
{
    protected override int MonumentItem => ModContent.ItemType<global::XianXia.Content.Items.MasterRewards.MoonboneImmortalMonument>();
}
