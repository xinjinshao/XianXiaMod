using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;

namespace XianXia.Content.Tiles.BossDecorations;

public class AbyssalStarWombLampTile : MasterBossMonumentTile
{
    private const int Width = 2, Height = 3, CellSize = 16, OffFrame = Width * CellSize;
    public override string Texture => "XianXia/Content/Tiles/SwordTabletTile";
    protected override int MonumentItem => ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.AbyssalStarWombLamp>();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileLighted[Type] = true;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.tile[i, j].TileFrameX >= OffFrame)
        {
            r = g = b = 0f;
            return;
        }
        r = 0.18f;
        g = 0.10f;
        b = 0.35f;
    }

    public override void AnimateIndividualTile(int type, int i, int j, ref int frameXOffset, ref int frameYOffset)
    {
        if (Main.tile[i, j].TileFrameX >= OffFrame)
            frameXOffset -= OffFrame;
    }

    public override void HitWire(int i, int j)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !WorldGen.InWorld(i, j, 1))
            return;

        Tile hit = Main.tile[i, j];
        int frameX = hit.TileFrameX, frameY = hit.TileFrameY;
        if (!hit.HasTile || hit.TileType != Type || frameX < 0 || frameX >= OffFrame * 2
            || frameY < 0 || frameY >= Height * CellSize || frameX % CellSize != 0 || frameY % CellSize != 0)
            return;

        int left = i - frameX % OffFrame / CellSize;
        int top = j - frameY / CellSize;
        if (!WorldGen.InWorld(left, top, 1) || !WorldGen.InWorld(left + Width - 1, top + Height - 1, 1))
            return;

        int state = frameX >= OffFrame ? OffFrame : 0;
        for (int x = 0; x < Width; x++)
        for (int y = 0; y < Height; y++)
        {
            Tile tile = Main.tile[left + x, top + y];
            if (!tile.HasTile || tile.TileType != Type || tile.TileFrameX != state + x * CellSize || tile.TileFrameY != y * CellSize)
                return;
        }

        int shift = state == 0 ? OffFrame : -OffFrame;
        for (int x = left; x < left + Width; x++)
        for (int y = top; y < top + Height; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.TileFrameX += (short)shift;
            if (Wiring.running)
                Wiring.SkipWire(x, y);
        }

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, left, top, Width, Height);
    }
}
