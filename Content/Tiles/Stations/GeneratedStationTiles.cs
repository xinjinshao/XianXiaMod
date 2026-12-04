using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace XianXia.Content.Tiles.Stations;

internal static class GeneratedStationPlacement
{
    public static void Register(int type, int width, int height)
    {
        TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
        TileObjectData.newTile.Width = width;
        TileObjectData.newTile.Height = height;
        TileObjectData.newTile.Origin = new Point16(0, height - 1);
        TileObjectData.newTile.CoordinateHeights = Enumerable.Repeat(16, height).ToArray();
        TileObjectData.newTile.CoordinatePadding = 0;
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.Table, width, 0);
        TileObjectData.addTile(type);
    }
}

public class EarthClayFurnaceTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(160, 110, 80), CreateMapEntryName());
        DustType = DustID.Stone; MineResist = 1f; MinPick = 0;
        GeneratedStationPlacement.Register(Type, 3, 3);
    }
}

public class SimpleTalismanTableTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(200, 180, 120), CreateMapEntryName());
        DustType = DustID.WoodFurniture; MineResist = 1f; MinPick = 0;
        GeneratedStationPlacement.Register(Type, 3, 2);
    }
}

public class StarPatternCauldronTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(40, 50, 110), CreateMapEntryName());
        DustType = DustID.GemSapphire; MineResist = 2f; MinPick = 110;
        AdjTiles = [TileID.AlchemyTable];
        GeneratedStationPlacement.Register(Type, 4, 4);
    }
}

public class ThunderPatternForgeTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(130, 120, 210), CreateMapEntryName());
        DustType = DustID.Electric; MineResist = 2f; MinPick = 110;
        AdjTiles = [TileID.MythrilAnvil];
        GeneratedStationPlacement.Register(Type, 4, 3);
    }
}

public class SectTrialAltarTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(180, 175, 140), CreateMapEntryName());
        DustType = DustID.Stone; MineResist = 3f; MinPick = 150;
        AdjTiles = [TileID.MythrilAnvil, TileID.AlchemyTable];
        GeneratedStationPlacement.Register(Type, 4, 3);
    }
}

public class HeavenFireFurnaceTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(220, 210, 160), CreateMapEntryName());
        DustType = DustID.GoldCoin; MineResist = 4f; MinPick = 200;
        AdjTiles = [TileID.AdamantiteForge, TileID.AlchemyTable];
        GeneratedStationPlacement.Register(Type, 4, 4);
    }
}

public class DaoSeveringAltarTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolidTop[Type] = true; Main.tileFrameImportant[Type] = true; Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(40, 40, 40), CreateMapEntryName());
        DustType = DustID.Obsidian; MineResist = 5f; MinPick = 250;
        AdjTiles = [TileID.LunarCraftingStation];
        GeneratedStationPlacement.Register(Type, 5, 3);
    }
}
