using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Items;

namespace XianXia.Content.Tiles.BossDecorations;

public class MedicineKingCauldronDecorationTile : MasterBossMonumentTile
{
    protected override int MonumentItem => ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.MedicineKingCauldronDecoration>();
}
