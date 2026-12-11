using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSupplyGuide(Action<bool, string> check, int x, int y, string kind)
    {
        const string prefix = "Mods.XianXia.Items.SectLedger.Guidance.Supply";
        string Text(string key, params object[] args) => Terraria.Localization.Language.GetTextValue(prefix + key, args);
        string here = Text(kind, Text("Here"));
        string[] quantities = kind switch
        {
            "Hall" => ["6–10", "2–4", "1–2", "10"],
            "Garden" => ["2"],
            "Workshop" => ["9", "3", "1", "15"],
            _ => []
        };
        check(quantities.All(quantity => here.Contains(quantity)) && !here.Contains("{0}"),
            $"native {kind} supply text resolves the location and any documented yields");
        check(!here.Contains(prefix) && NearbySupplyGuide.Find(new Point(x, y)) == here,
            $"native {kind} chest guide identifies the nearby landmark");
        check(NearbySupplyGuide.Find(new Point(x + 3, y - 4)) == Text(kind, Text("Offset", Text("Left", 3), Text("Down", 4))),
            $"native {kind} chest guide reports both offsets");
        check(NearbySupplyGuide.Find(new Point(x - NearbySupplyGuide.Radius, y)) == Text(kind, Text("Right", NearbySupplyGuide.Radius))
            && NearbySupplyGuide.Find(new Point(x - NearbySupplyGuide.Radius, y - 1)) == "",
            $"native {kind} chest guide uses a circular inclusive boundary");
        int mode = Main.netMode;
        var sections = Main.sectionManager;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.sectionManager = new WorldSections(Main.maxSectionsX, Main.maxSectionsY);
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} ignores stale tiles before section load");
            if (kind == "Workshop")
            {
                // The chest and its floor straddle four sections.
                int west = Netplay.GetSectionX(x), north = Netplay.GetSectionY(y);
                Main.sectionManager.SetSectionLoaded(west, north);
                Main.sectionManager.SetSectionLoaded(west + 1, north + 1);
                check(NearbySupplyGuide.Find(new Point(x, y)) == "", "native workshop ignores diagonal-only sections");
                Main.sectionManager.SetSectionLoaded(west + 1, north);
                check(NearbySupplyGuide.Find(new Point(x, y)) == "", "native workshop waits for the entire chest floor");
            }
            for (int sx = Netplay.GetSectionX(x - 48); sx <= Netplay.GetSectionX(x + 48); sx++)
            for (int sy = Netplay.GetSectionY(Math.Max(0, y - 48)); sy <= Netplay.GetSectionY(y + 48); sy++)
                Main.sectionManager.SetSectionLoaded(sx, sy);
            check(NearbySupplyGuide.Find(new Point(x, y)) == here, $"native {kind} returns after client section delivery");
        }
        finally { Main.sectionManager = sections; Main.netMode = mode; }
        Tile corner = Main.tile[x + 1, y + 1];
        short frame = corner.TileFrameX;
        try
        {
            corner.TileFrameX = 0;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide rejects a broken chest frame");
        }
        finally { corner.TileFrameX = frame; }
        Tile ground = Main.tile[x, y + 2];
        ushort support = ground.TileType;
        try
        {
            ground.TileType = TileID.Stone;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide ignores mismatched chest supports");
        }
        finally { ground.TileType = support; }
        bool actuated = ground.IsActuated, halfBlock = ground.IsHalfBlock;
        SlopeType slope = ground.Slope;
        try
        {
            ground.IsActuated = true;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide rejects an actuated chest support");
            ground.IsActuated = false;
            ground.IsHalfBlock = true;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide rejects a half-block chest support");
            ground.IsHalfBlock = false;
            ground.Slope = SlopeType.SlopeDownRight;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide rejects a sloped chest support");
        }
        finally { ground.IsActuated = actuated; ground.IsHalfBlock = halfBlock; ground.Slope = slope; }
        bool cornerActuated = corner.IsActuated;
        try
        {
            corner.IsActuated = true;
            check(NearbySupplyGuide.Find(new Point(x, y)) == "", $"native {kind} guide rejects an actuated chest cell");
        }
        finally { corner.IsActuated = cornerActuated; }
        check(NearbySupplyGuide.Find(new Point(x, y)) == here, $"native {kind} guide returns after restoring the chest and its supports");
    }

    private static void AuditWorkshopCrafting(Action<bool, string> check)
    {
        var rooms = ModContent.GetInstance<FurnaceWorkshopSystem>().Workshops;
        check(rooms.Count > 0, "workshop crafting requires a saved workshop");
        foreach (Rectangle room in rooms)
        {
            int index = Chest.FindChest(room.X + FurnaceWorkshopSystem.SupplyChestOffset, room.Bottom - 6);
            check(index >= 0 && FurnaceWorkshopSystem.StationsIntact(room), "saved workshop has a chest and both stations");
            Chest source = Main.chest[index];
            check(NearbySupplyGuide.Find(new Point(source.x, source.y)).Contains(
                Terraria.Localization.Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.SupplyHere")),
                "saved workshop chest appears in the ledger");
            bool Stocked() => source.item[0].type == ItemID.IronOre && source.item[0].stack == 9
                && source.item[1].type == ItemID.Wood && source.item[1].stack == 10
                && source.item[2].type == ItemID.RecallPotion && source.item[2].stack == 1;
            check(Stocked(), "saved workshop has the original crafting supplies");
            WithSupplyChest(index, (actor, chest, click) =>
            {
                click(chest.item, ItemSlot.Context.ChestItem, 0);
                click(actor.inventory, ItemSlot.Context.InventoryItem, 0);
                actor.chest = -1;
                Item[] bag = actor.inventory;
                check(Main.mouseItem.IsAir && chest.item[0].IsAir && bag[0].type == ItemID.IronOre && bag[0].stack == 9,
                    "workshop transfers exactly nine ore from chest to backpack");
                Recipe Available(int type)
                {
                    actor.AdjTiles();
                    Recipe.FindRecipes();
                    return Main.availableRecipe.Take(Main.numAvailableRecipes).Select(i => Main.recipe[i])
                        .FirstOrDefault(recipe => recipe.createItem.type == type);
                }
                check(Available(ItemID.IronBar) == null, "workshop chest is outside furnace range");
                actor.Center = new Vector2((room.X + 9) * 16, (room.Bottom - 4) * 16 - 21);
                for (int batch = 1; batch <= 3; batch++)
                {
                    Recipe bar = Available(ItemID.IronBar);
                    check(bar != null && actor.adjTile[TileID.Furnaces], $"workshop furnace enables bar {batch}");
                    Main.CraftItem(bar);
                    click(bag, ItemSlot.Context.InventoryItem, 1);
                    check(Main.mouseItem.IsAir && bag[1].type == ItemID.IronBar && bag[1].stack == batch
                        && (batch == 3 ? bag[0].IsAir : bag[0].stack == 9 - batch * 3),
                        $"workshop bar {batch} spends exactly three ore");
                }
                check(Available(ItemID.IronBar) == null && Available(ItemID.Chain) == null,
                    "workshop rejects a fourth bar and requires the anvil for chain");
                actor.Center = new Vector2((room.X + 25) * 16, (room.Bottom - 4) * 16 - 21);
                Recipe chain = Available(ItemID.Chain);
                check(chain != null && actor.adjTile[TileID.Anvils], "workshop anvil enables chain");
                Main.CraftItem(chain);
                click(bag, ItemSlot.Context.InventoryItem, 2);
                check(Main.mouseItem.IsAir && bag[1].type == ItemID.IronBar && bag[1].stack == 2
                    && bag[2].type == ItemID.Chain && chain.createItem.stack == 15 && bag[2].stack == chain.createItem.stack
                    && chest.item[1].type == ItemID.Wood && chest.item[1].stack == 10
                    && chest.item[2].type == ItemID.RecallPotion && chest.item[2].stack == 1,
                    $"workshop at {room.X},{room.Y} makes fifteen chains and retains two bars, wood and recall potion");
            });
            check(Main.chest[index] == source && Stocked(), "workshop restores the unlooted source chest");
        }
    }

    private static Chest WithSupplyChest(int index, Action<Player, Chest, Action<Item[], int, int>> exercise)
    {
        Chest source = Main.chest[index];
        Player previous = Main.player[0];
        int mode = Main.netMode, local = Main.myPlayer, split = Main.stackSplit;
        int count = Main.numAvailableRecipes, focus = Main.focusRecipe;
        int[] recipes = (int[])Main.availableRecipe.Clone();
        Item cursor = Main.mouseItem;
        bool left = Main.mouseLeft, release = Main.mouseLeftRelease, text = Main.showItemText;
        try
        {
            var chest = new Chest { x = source.x, y = source.y };
            for (int i = 0; i < chest.item.Length; i++) chest.item[i] = source.item[i].Clone();
            Main.chest[index] = chest;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.mouseItem = new Item();
            Main.showItemText = false;
            var actor = new Player { active = true, whoAmI = 0, chest = index };
            Main.player[0] = actor;
            actor.Center = new Vector2((chest.x + 1) * 16, (chest.y + 2) * 16 - 21);
            void Click(Item[] slots, int context, int slot)
            {
                Main.mouseLeft = Main.mouseLeftRelease = true;
                ItemSlot.LeftClick(slots, context, slot);
            }
            exercise(actor, chest, Click);
            return chest;
        }
        finally
        {
            Main.chest[index] = source;
            Main.player[0] = previous;
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.mouseItem = cursor;
            Main.mouseLeft = left;
            Main.mouseLeftRelease = release;
            Main.showItemText = text;
            Main.stackSplit = split;
            recipes.CopyTo(Main.availableRecipe, 0);
            Main.numAvailableRecipes = count;
            Main.focusRecipe = focus;
        }
    }
}
