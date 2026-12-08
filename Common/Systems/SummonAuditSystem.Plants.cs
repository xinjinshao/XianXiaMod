using System;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.Localization;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditHerbPlacement(Action<bool, string> check)
    {
        AuditHerbSeedGuidance(check);
        int x = Main.maxTilesX / 2, y = 12;
        var saved = new System.Collections.Generic.List<(int X, int Y, bool Has, ushort Type, short FX, short FY, byte Liquid, Terraria.ID.SlopeType Slope, bool Half)>();
        for (int dx = -3; dx <= 3; dx++) for (int dy = -3; dy <= 3; dy++) {
            Tile tile = Main.tile[x + dx, y + dy];
            saved.Add((x + dx, y + dy, tile.HasTile, tile.TileType, tile.TileFrameX, tile.TileFrameY, tile.LiquidAmount, tile.Slope, tile.IsHalfBlock));
        }
        int herb = ModContent.TileType<CultivatedSpiritHerbTile>();
        try {
            foreach (int support in new int[] { Terraria.ID.TileID.Dirt, Terraria.ID.TileID.Grass, Terraria.ID.TileID.JungleGrass,
                ModContent.TileType<GreenwoodSoilTile>(), ModContent.TileType<SpiritMossTile>(), Terraria.ID.TileID.ClayPot, Terraria.ID.TileID.PlanterBox, Terraria.ID.TileID.Stone }) {
                foreach (var cell in saved) {
                    Tile tile = Main.tile[cell.X, cell.Y]; tile.HasTile = false; tile.LiquidAmount = 0;
                    tile.TileFrameX = tile.TileFrameY = 0; tile.Slope = Terraria.ID.SlopeType.Solid; tile.IsHalfBlock = false;
                }
                Tile ground = Main.tile[x, y + 1]; ground.HasTile = true; ground.TileType = (ushort)support;
                if (support == Terraria.ID.TileID.ClayPot || support == Terraria.ID.TileID.PlanterBox) {
                    Tile floor = Main.tile[x, y + 2]; floor.HasTile = true; floor.TileType = Terraria.ID.TileID.Dirt;
                }
                WorldGen.PlaceObject(x, y, herb);
                Tile crop = Main.tile[x, y]; bool planted = crop.HasTile && crop.TileType == herb;
                check(planted == (support != Terraria.ID.TileID.Stone), "native object placement matches advertised herb soil/pot/planter anchors; support=" + support + "; support shape=" + Terraria.ObjectData.TileObjectData.GetTileData(support, 0)?.Width + "x" + Terraria.ObjectData.TileObjectData.GetTileData(support, 0)?.Height + "; anchor=" + Terraria.ObjectData.TileObjectData.GetTileData(herb, 0).AnchorBottom.type);
                if (planted)
                {
                    check(crop.TileFrameX == 0, "native object placement starts the herb as an immature seedling");
                    AuditHerbReplantCycle(check, x, y, support);
                }
            }
            int seedType = ModContent.ItemType<Content.Items.HandGenerated.SpiritHerbSeeds>();
            int rootType = ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>();
            for (int stage = 0; stage < 3; stage++) {
                foreach (var cell in saved) {
                    Tile tile = Main.tile[cell.X, cell.Y]; tile.HasTile = false; tile.LiquidAmount = 0;
                    tile.TileFrameX = tile.TileFrameY = 0; tile.Slope = Terraria.ID.SlopeType.Solid; tile.IsHalfBlock = false;
                }
                Tile support = Main.tile[x, y + 1]; support.HasTile = true; support.TileType = Terraria.ID.TileID.Dirt;
                WorldGen.PlaceObject(x, y, herb);
                Tile crop = Main.tile[x, y]; check(crop.HasTile && crop.TileType == herb, "native harvest fixture places a real herb object");
                crop.TileFrameX = (short)(stage * 18);
                var previous = Main.item.Where(item => item?.active == true).ToHashSet();
                WorldGen.KillTile(x, y);
                check(!crop.HasTile, "native tile destruction actually removes the harvested herb");
                Item[] drops = Main.item.Where(item => item?.active == true && !previous.Contains(item)).ToArray();
                int seeds = drops.Where(item => item.type == seedType).Sum(item => item.stack);
                int roots = drops.Where(item => item.type == rootType).Sum(item => item.stack);
                check(stage == 2 ? roots == 1 && seeds >= 1 && seeds <= 3 && drops.Length == 2
                    : roots == 0 && seeds == 1 && drops.Length == 1,
                    "native KillTile creates actual world harvest drops without extra rewards; stage=" + stage + "; roots=" + roots + "; seeds=" + seeds + "; drops=" + drops.Length);
                WorldGen.KillTile(x, y);
                check(Main.item.Count(item => item?.active == true && !previous.Contains(item)) == drops.Length,
                    "native repeated destruction of the empty cell creates no duplicate harvest");
                foreach (Item item in drops) item.active = false;
            }
        } finally {
            foreach (var cell in saved) { Tile tile = Main.tile[cell.X, cell.Y]; tile.HasTile = cell.Has; tile.TileType = cell.Type;
                tile.TileFrameX = cell.FX; tile.TileFrameY = cell.FY; tile.LiquidAmount = cell.Liquid; tile.Slope = cell.Slope; tile.IsHalfBlock = cell.Half; }
        }
        check(System.Linq.Enumerable.All(saved, cell => {
            Tile tile = Main.tile[cell.X, cell.Y];
            return tile.HasTile == cell.Has && tile.TileType == cell.Type && tile.TileFrameX == cell.FX && tile.TileFrameY == cell.FY
                && tile.LiquidAmount == cell.Liquid && tile.Slope == cell.Slope && tile.IsHalfBlock == cell.Half;
        }), "native herb placement audit restores the complete bounded terrain fixture fields");
    }

    private static void AuditHerbSeedGuidance(Action<bool, string> check)
    {
        int seed = ModContent.ItemType<SpiritHerbSeeds>();
        int seller = ModContent.NPCType<HerbSectApprentice>();
        int root = ModContent.ItemType<GreenwoodRoot>();
        check(NPCShopDatabase.AllShops.OfType<NPCShop>().Any(shop => shop.NpcType == seller
            && shop.Entries.Any(entry => !entry.Disabled && entry.Item.type == seed)),
            "native herb seed guidance identifies a seller that stocks the item");
        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                var lines = new System.Collections.Generic.List<TooltipLine>();
                new Item(seed).ModItem.ModifyTooltips(lines);
                string harvest = Language.GetTextValue("Mods.XianXia.GardeningGuide.Harvest", 1, Lang.GetItemNameValue(root), 1, 3);
                string source = Language.GetTextValue("Mods.XianXia.GardeningGuide.SeedSeller", Lang.GetNPCNameValue(seller));
                check(lines.Count == 2 && lines[0].Text == harvest && lines[1].Text == source
                    && harvest.Contains("1–3") && !source.Contains("Mods.XianXia."),
                    $"native {culture} seed tooltip shows tested harvest quantities and the localized seller");
            }
        }
        finally { LanguageManager.Instance.SetLanguage(previousCulture); }
    }

    private static void AuditHerbReplantCycle(Action<bool, string> check, int x, int y, int support)
    {
        var herb = ModContent.GetInstance<CultivatedSpiritHerbTile>();
        int seed = ModContent.ItemType<Content.Items.HandGenerated.SpiritHerbSeeds>();
        int root = ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>();
        var oldItems = (Item[])Main.item.Clone();
        var oldReuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        var existing = oldItems.Where(item => item.active).ToHashSet();
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        Player previousPlayer = Main.player[0];
        try
        {
            Main.netMode = Terraria.ID.NetmodeID.Server;
            Tile crop = Main.tile[x, y];
            for (int attempt = 0; attempt < 4096 && SpiritHerbRules.Stage(crop.TileFrameX) < SpiritHerbRules.MatureStage; attempt++)
                herb.RandomUpdate(x, y);
            check(crop.HasTile && crop.TileType == herb.Type && herb.IsTileSpelunkable(x, y),
                $"native planted herb matures on the registered support {support}");

            for (int slot = 0; slot < Main.maxItems; slot++)
                if (!oldItems[slot].active)
                    Main.item[slot] = new Item { whoAmI = slot };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            WorldGen.KillTile(x, y);
            var harvest = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
            check(!crop.HasTile && harvest.Length == 2 && harvest.Count(item => item.type == root && item.stack == 1) == 1
                && harvest.Count(item => item.type == seed && item.stack is >= 1 and <= 3) == 1,
                $"native herb grown from placement yields one root and reusable seeds on support {support}");

            Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            var actor = new Player { whoAmI = 0, active = true };
            Main.player[0] = actor;
            foreach (Item drop in harvest)
            {
                Item overflow = actor.GetItem(0, drop.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
                check(overflow.IsAir, $"native harvest enters the inventory on support {support}");
            }
            int seedSlot = Array.FindIndex(actor.inventory, item => item.type == seed);
            check(seedSlot >= 0, $"native harvest provides a usable seed on support {support}");
            int before = actor.inventory[seedSlot].stack;
            using (MuteAuditItemInstruments())
                UseCraftedArenaPlaceable(actor, seedSlot, x, y);
            check(crop.HasTile && crop.TileType == herb.Type && crop.TileFrameX == 0
                && Main.tile[x, y + 1].HasTile && Main.tile[x, y + 1].TileType == support
                && actor.inventory.Where(item => item.type == seed).Sum(item => item.stack) == before - 1,
                $"native recovered seed places a fresh seedling and consumes exactly one on intact support {support}");
        }
        finally
        {
            oldItems.CopyTo(Main.item, 0);
            oldReuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.player[0] = previousPlayer;
            Main.myPlayer = previousLocal;
            Main.netMode = previousMode;
        }
    }

    private static void AuditHerbMap(Action<bool, string> check)
    {
        int x = Main.maxTilesX / 2, y = 12;
        Tile tile = Main.tile[x, y]; bool oldHas = tile.HasTile; ushort oldType = tile.TileType; short oldFrame = tile.TileFrameX;
        var herb = ModContent.GetInstance<CultivatedSpiritHerbTile>();
        try {
            tile.HasTile = true; tile.TileType = (ushort)herb.Type;
            string[] keys = { "Seedling", "Growing", "Mature" };
            for (int stage = 0; stage < 3; stage++) {
                tile.TileFrameX = (short)(stage * 18);
                ushort option = herb.GetMapOption(x, y);
                check(option == stage && tile.TileFrameX == stage * 18, "native herb map stage follows real frame without growing the plant");
                string key = "Mods.XianXia.Tiles.CultivatedSpiritHerbTile." + keys[stage];
                string expected = Terraria.Localization.Language.GetTextValue(key);
                check(expected != key && herb.GetLocalization(keys[stage]).Value == expected,
                    "native registered herb resolves the localized label for each real growth stage; client map atlas is not initialized on dedicated servers");
            }
        } finally { tile.HasTile = oldHas; tile.TileType = oldType; tile.TileFrameX = oldFrame; }
        check(tile.HasTile == oldHas && tile.TileType == oldType && tile.TileFrameX == oldFrame, "native herb map audit restores all patched terrain fields");
    }

    private static void AuditHerbGrowth(Action<bool, string> check)
    {
        int x = Main.maxTilesX / 2, y = 12, mode = Main.netMode;
        Tile tile = Main.tile[x, y]; bool has = tile.HasTile; ushort type = tile.TileType;
        short frame = tile.TileFrameX; byte liquid = tile.LiquidAmount;
        var herb = ModContent.GetInstance<CultivatedSpiritHerbTile>();
        int seeds = ModContent.ItemType<Content.Items.HandGenerated.SpiritHerbSeeds>();
        int root = ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>();
        try {
            tile.HasTile = false; tile.LiquidAmount = 0;
            check(herb.CanPlace(x, y), "native dry empty planting cell passes crop placement hook");
            tile.LiquidAmount = 1; check(!herb.CanPlace(x, y), "native wet planting cell is refused");
            tile.HasTile = true; tile.TileType = (ushort)herb.Type; tile.TileFrameX = 0;
            check(!herb.CanPlace(x, y), "native existing crop cannot be overwritten by another seed");
            Main.netMode = Terraria.ID.NetmodeID.Server;
            herb.RandomUpdate(x, y); check(tile.TileFrameX == 0, "native flooded crop cannot grow");
            tile.LiquidAmount = 0; Main.netMode = Terraria.ID.NetmodeID.MultiplayerClient;
            herb.RandomUpdate(x, y); check(tile.TileFrameX == 0, "native client cannot advance the crop frame");
            var young = System.Linq.Enumerable.ToArray(herb.GetItemDrops(x, y));
            check(young.Length == 1 && young[0].type == seeds && young[0].stack == 1, "native immature crop returns exactly its seed and no root");
            Main.netMode = Terraria.ID.NetmodeID.Server;
            int updates = 0; bool ordered = true;
            while (tile.TileFrameX != 36 && updates++ < 4096) {
                short before = tile.TileFrameX; herb.RandomUpdate(x, y);
                ordered &= tile.TileFrameX == before || tile.TileFrameX == before + 18;
            }
            check(ordered, "native random growth never skips a stage or rewinds");
            check(tile.TileFrameX == 36 && herb.IsTileSpelunkable(x, y), "native crop reaches mature registered frame and spelunker eligibility");
            var mature = System.Linq.Enumerable.ToArray(herb.GetItemDrops(x, y));
            check(mature.Length == 2 && mature[0].type == root && mature[0].stack == 1
                && mature[1].type == seeds && mature[1].stack >= 1 && mature[1].stack <= 3,
                "native mature drop hook creates one root and one to three replanting seeds");
            herb.RandomUpdate(x, y); check(tile.TileFrameX == 36, "native mature crop does not overgrow");
        } finally { tile.HasTile = has; tile.TileType = type; tile.TileFrameX = frame; tile.LiquidAmount = liquid; Main.netMode = mode; }
        check(tile.HasTile == has && tile.TileType == type && tile.TileFrameX == frame && tile.LiquidAmount == liquid && Main.netMode == mode,
            "native crop audit restores terrain liquid and authority context");
    }
}
