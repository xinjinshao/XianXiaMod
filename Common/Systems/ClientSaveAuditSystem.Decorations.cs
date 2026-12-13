using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Items;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public sealed partial class ClientSaveAuditSystem
{
    private readonly Dictionary<int, Item> decorationDrops = new();
    private Item[] savedInventory;

    // Use a clear sky row on the disposable world copy. The same coordinates
    // must survive an independent process, including the lamp's off frames.
    private bool CheckDecorations(bool write)
    {
        decorationDrops.Clear();
        var rewards = Mod.GetContent<MasterBossMonument>().Select(item => item.Name)
            .Concat(new[] { "SpiritVeinWyrmTrophy", "AbyssalStarWombLamp",
                "MedicineKingCauldronDecoration", "SilentTabletDecoration", "EndgameRouteFrame" })
            .OrderBy(name => name, System.StringComparer.Ordinal).ToArray();
        const int y = 30;
        if (rewards.Length < 17) return DecorationFailure("missing registered monuments");
        var monumentTextures = new HashSet<Texture2D>();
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

            if (Mod.Find<ModItem>(name) is MasterBossMonument && !CheckMonumentTexture(name, type, monumentTextures))
                return DecorationFailure(name + " missing an independent monument texture");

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
            decorationDrops.Add(item, drops[0]);
        }
        if (!write) Mod.Logger.Info($"XianXia decorations restored and recovered once: {rewards.Length}");
        return true;
    }

    internal static bool CheckMonumentTexture(string name, int type, HashSet<Texture2D> distinctTextures)
    {
        Main.instance.LoadTiles(type);
        Texture2D texture = TextureAssets.Tile[type].Value;
        string path = $"XianXia/Content/Tiles/MasterRewards/{name}Tile";
        if (texture.Width != 32 || texture.Height != 48 || !distinctTextures.Add(texture)
            || !ReferenceEquals(texture, ModContent.Request<Texture2D>(path).Value)) return false;

        var row = new Color[32 * 16];
        for (int y = 0; y < 48; y += 16)
        {
            texture.GetData(0, new Rectangle(0, y, 32, 16), row, 0, row.Length);
            if (!row.Any(pixel => pixel.A > 0)) return false;
        }
        return true;
    }

    // Move the actual drops into reach. Only normal player updates can collect them.
    private bool CheckDecorationPickup(Player player)
    {
        if (ticks == 60)
        {
            savedInventory = player.inventory.Take(50).ToArray();
            for (int i = 0; i < 50; i++)
                player.inventory[i] = new Item(ItemID.DirtBlock, 9999);
            foreach (Item drop in decorationDrops.Values)
            {
                drop.Center = player.Center;
                drop.velocity = Microsoft.Xna.Framework.Vector2.Zero;
                drop.noGrabDelay = 0;
            }
            return true;
        }

        int collected = 0;
        foreach (var (type, drop) in decorationDrops)
        {
            int held = player.inventory.Take(58).Where(item => item.type == type).Sum(item => item.stack);
            int remaining = 0;
            foreach (Item item in Main.ActiveItems)
                if (item.type == type) remaining += item.stack;
            if (held + remaining != 1 || (remaining == 1 && (!drop.active || drop.type != type)))
                return DecorationFailure($"pickup type={type}, held={held}, remaining={remaining}, tick={ticks}");
            collected += held;
        }

        int capacity = ticks <= 63 ? 0 : ticks <= 66 ? 1 : decorationDrops.Count;
        if (collected > capacity || ((ticks is 63 or 66 or 72 or 75) && collected != capacity))
            return DecorationFailure($"pickup tick={ticks}, collected={collected}, capacity={capacity}");
        if (ticks == 63) player.inventory[10] = new Item();
        if (ticks == 66)
            for (int i = 11; i < 10 + decorationDrops.Count; i++) player.inventory[i] = new Item();
        if (ticks == 75)
        {
            savedInventory.CopyTo(player.inventory, 0);
            savedInventory = null;
            decorationDrops.Clear();
            Mod.Logger.Info($"XianXia decoration pickup passed full, single slot and all: {collected}");
        }
        return true;
    }

    private bool DecorationFailure(string reason)
    {
        Mod.Logger.Error("Decoration probe failed: " + reason);
        return false;
    }
}
