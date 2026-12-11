using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public sealed partial class ClientSaveAuditSystem
{
    // Use a clear sky row on the disposable world copy. The same coordinates
    // must survive an independent process, including the lamp's off frames.
    private bool CheckDecorations(bool write)
    {
        var rewards = Mod.GetContent<MasterBossMonument>().Select(item => item.Name)
            .Concat(new[] { "SpiritVeinWyrmTrophy", "AbyssalStarWombLamp",
                "MedicineKingCauldronDecoration", "SilentTabletDecoration", "EndgameRouteFrame" })
            .OrderBy(name => name, System.StringComparer.Ordinal).ToArray();
        const int y = 30;
        if (rewards.Length < 17) return DecorationFailure("missing registered monuments");
        for (int index = 0; index < rewards.Length; index++)
        {
            string name = rewards[index];
            int x = Main.maxTilesX / 2 + 4 * index;
            int item = Mod.Find<ModItem>(name).Type;
            int type = new Item(item).createTile;
            bool lamp = name == "AbyssalStarWombLamp";
            if (write)
            {
                for (int dx = 0; dx < 2; dx++)
                for (int dy = -2; dy <= 1; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    if (tile.HasTile || tile.LiquidAmount != 0) return DecorationFailure(name + " occupied");
                }
                for (int dx = 0; dx < 2; dx++)
                    WorldGen.PlaceTile(x + dx, y + 1, TileID.Stone, mute: true, forced: true);
                WorldGen.PlaceObject(x, y, type);
                if (lamp) ModContent.GetInstance<AbyssalStarWombLampTile>().HitWire(x, y);
            }
            for (int cell = 0; cell < 6; cell++)
            {
                Tile tile = Main.tile[x + cell % 2, y - 2 + cell / 2];
                if (!tile.HasTile || tile.TileType != type || tile.TileFrameY != cell / 2 * 16
                    || tile.TileFrameX != cell % 2 * 16 + (lamp ? 32 : 0))
                    return DecorationFailure($"{name} cell={cell}, write={write}, type={tile.TileType}, frame={tile.TileFrameX}/{tile.TileFrameY}");
            }
            if (write) continue;

            var existing = Main.item.Where(drop => drop.active).ToHashSet();
            int hitX = x + index % 2, hitY = y - 2 + index % 6 / 2;
            WorldGen.KillTile(hitX, hitY);
            WorldGen.KillTile(hitX, hitY);
            for (int cell = 0; cell < 6; cell++)
                if (Main.tile[x + cell % 2, y - 2 + cell / 2].HasTile)
                    return DecorationFailure(name + " incomplete removal");
            var drops = Main.item.Where(drop => drop.active && !existing.Contains(drop)).ToArray();
            if (drops.Length != 1 || drops[0].type != item || drops[0].stack != 1)
                return DecorationFailure($"{name} drops={drops.Length}");
        }
        if (!write) Mod.Logger.Info($"XianXia decorations restored and recovered once: {rewards.Length}");
        return true;
    }

    private bool DecorationFailure(string reason)
    {
        Mod.Logger.Error("Decoration probe failed: " + reason);
        return false;
    }
}
