using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private const int PurchasedFrameTop = 40;

    private static void AuditPurchasedRouteFrameLifecycle(Action<bool, string> check, Player actor, int slot)
    {
        Item purchased = actor.inventory[slot];
        int itemType = purchased.type, tileType = purchased.createTile;
        var data = TileObjectData.GetTileData(tileType, 0);
        int x = Main.maxTilesX / 2, top = PurchasedFrameTop;
        var tiles = new List<(int X, int Y, AuditTileSnapshot State)>();
        for (int column = x - 2; column <= x + data.Width + 1; column++)
            for (int row = top - 2; row <= top + data.Height + 2; row++)
                tiles.Add((column, row, AuditTileSnapshot.Capture(Main.tile[column, row])));
        var items = (Item[])Main.item.Clone();
        var existing = items.Where(item => item.active).ToHashSet();
        var reuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int InventoryCount() => actor.inventory.Take(58).Where(item => item.type == itemType).Sum(item => item.stack);
        bool Occupied() => Enumerable.Range(0, data.Width).Any(dx => Enumerable.Range(0, data.Height)
            .Any(dy => Main.tile[x + dx, top + dy].HasTile));
        void Place()
        {
            using (MuteAuditItemInstruments())
                UseCraftedArenaPlaceable(actor, slot, x + data.Origin.X, top + data.Origin.Y);
        }
        try
        {
            foreach (var tile in tiles)
                Main.tile[tile.X, tile.Y].ClearEverything();
            Place();
            check(!Occupied() && ReferenceEquals(actor.inventory[slot], purchased) && InventoryCount() == 1,
                "native purchased route frame is retained when placement lacks support");
            for (int dx = 0; dx < data.Width; dx++)
            {
                Tile support = Main.tile[x + dx, top + data.Height];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            Place();
            check(InventoryCount() == 0 && Enumerable.Range(0, data.Width).All(dx => Enumerable.Range(0, data.Height).All(dy =>
            {
                Tile cell = Main.tile[x + dx, top + dy];
                return cell.HasTile && cell.TileType == tileType && cell.TileFrameX == dx * 16 && cell.TileFrameY == dy * 16;
            })), "native use of the purchased route frame consumes it and places all six cells");
            if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_FRAME_ARCHIVE") == "1")
            {
                var world = ModContent.GetInstance<DownedBossSystem>();
                var previous = new TagCompound();
                world.SaveWorldData(previous);
                try
                {
                    world.LoadWorldData(new TagCompound
                    {
                        ["chosenRoute"] = (int)DownedBossSystem.EndgameRoute.SeverHeaven,
                        ["downedBosses"] = new List<string> { "old_heaven_dao_core", "moonbone_immortal" }
                    });
                    SaveAuditWorldArchive(check, System.IO.Path.Combine(Main.SavePath, "XianXia", "FrameWorld"), "PlacedFrame");
                }
                finally
                {
                    world.LoadWorldData(previous);
                }
            }
            WorldGen.KillTile(x + 1, top + 1);
            var drops = Main.item.Where(item => item.active && item.type == itemType && !existing.Contains(item)).ToArray();
            check(!Occupied() && drops.Length == 1 && drops[0].stack == 1,
                "native removal clears the purchased frame footprint and returns exactly one item");
            Item remainder = actor.GetItem(actor.whoAmI, drops.Single().Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
            check(remainder.IsAir && InventoryCount() == 1,
                "native inventory pickup restores exactly one purchased route frame");
        }
        finally
        {
            foreach (var tile in tiles)
                tile.State.Restore(Main.tile[tile.X, tile.Y]);
            items.CopyTo(Main.item, 0);
            reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
        }
    }

    private static void AuditReloadedRouteFrame(Action<bool, string> check)
    {
        int x = Main.maxTilesX / 2, top = PurchasedFrameTop;
        var frame = ModContent.GetInstance<EndgameRouteFrameTile>();
        check(DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.SeverHeaven
            && DownedBossSystem.DownedBosses.Contains("moonbone_immortal"),
            "native reloaded frame archive retains the world route and shop unlock");
        bool removed = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_FRAME_REMOVED") == "1";
        bool EmptyFootprint() => Enumerable.Range(0, 2).All(dx => Enumerable.Range(0, 3)
            .All(dy => !Main.tile[x + dx, top + dy].HasTile));
        for (int dx = 0; dx < 2; dx++)
        {
            Tile support = Main.tile[x + dx, top + 3];
            check(support.HasTile && support.TileType == TileID.Stone, $"native reloaded frame retains support {dx}");
            if (removed) continue;
            for (int dy = 0; dy < 3; dy++)
            {
                Tile tile = Main.tile[x + dx, top + dy];
                check(tile.HasTile && tile.TileType == frame.Type && tile.TileFrameX == dx * 16 && tile.TileFrameY == dy * 16,
                    $"native reloaded purchased frame retains cell {dx}/{dy}");
            }
        }
        if (removed)
        {
            check(EmptyFootprint(), "native second restart retains the empty footprint after frame removal");
            return;
        }
        float r = 0, g = 0, b = 0;
        frame.ModifyLight(x, top, ref r, ref g, ref b);
        string name = frame.GetLocalization("MapEntry").Value;
        check((r, g, b) == (.32f, .08f, .06f)
            && EndgameRouteFrameTile.GetMapLabel(name) == name + " · " + Language.GetTextValue("Mods.XianXia.Routes.SeverHeaven"),
            "native reloaded frame reads the saved route for its light and map name");
        if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_REMOVE_FRAME_ARCHIVE") != "1") return;
        int itemType = ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.EndgameRouteFrame>();
        var existing = Main.item.Where(item => item.active).ToHashSet();
        bool IsFrameDrop(Item item) => item.active && item.type == itemType && !existing.Contains(item);
        WorldGen.KillTile(x + 1, top + 1);
        check(EmptyFootprint() && Main.item.Where(IsFrameDrop).Sum(item => item.stack) == 1,
            "native dedicated removal of the reloaded frame clears all six cells and returns one frame");
        WorldGen.KillTile(x, top);
        check(Main.item.Where(IsFrameDrop).Sum(item => item.stack) == 1,
            "native repeated removal from the same reloaded footprint creates no extra frame");
        foreach (Item drop in Main.item.Where(IsFrameDrop))
            drop.active = false;
        SaveAuditWorldArchive(check, System.IO.Path.Combine(Main.SavePath, "XianXia", "FrameWorld"), "RemovedFrame");
    }

    private static void AuditBossDecorations(Action<bool,string> check)
    {
        string[] names = { "SpiritVeinWyrm","GardenWarden","BlackFurnaceIronGolem","TribulationCloudAvatar","ThunderMarshJiao","AbyssalStarWomb","FormlessSwordSoul","MoonboneImmortal","GreenwoodMedicineKingEcho","HeavenTabletGuardian","BrokenHeavenInspector","OldHeavenDaoCore" };
        string[] decorations = { "SpiritVeinWyrmTrophy", "AbyssalStarWombLamp", "MedicineKingCauldronDecoration", "SilentTabletDecoration", "EndgameRouteFrame" };
        var placeables = names.Select(name => (Name: name + "Monument", Master: true))
            .Concat(decorations.Select(name => (Name: name, Master: false)));
        int x = Main.maxTilesX / 2, y = 12, mode = Main.netMode;
        var saved = new List<(int X,int Y,bool Has,ushort Type,short FX,short FY,byte Liquid,SlopeType Slope,bool Half,bool Actuated)>();
        var existing = Main.item.Where(i => i.active).ToHashSet();
        for (int dx = -3; dx <= 4; dx++) for (int dy = -5; dy <= 3; dy++) {
            Tile t = Main.tile[x + dx,y + dy]; saved.Add((x + dx,y + dy,t.HasTile,t.TileType,t.TileFrameX,t.TileFrameY,t.LiquidAmount,t.Slope,t.IsHalfBlock,t.IsActuated));
        }
        void Clear() {
            foreach (var cell in saved) { Tile t = Main.tile[cell.X,cell.Y]; t.HasTile = false; t.LiquidAmount = 0; t.TileFrameX = t.TileFrameY = 0; t.Slope = SlopeType.Solid; t.IsHalfBlock = false; t.IsActuated = false; }
        }
        bool Complete(int type) => Enumerable.Range(0,2).All(dx => Enumerable.Range(0,3).All(dy => {
            Tile t = Main.tile[x + dx,y - 2 + dy]; return t.HasTile && t.TileType == type && t.TileFrameX == dx * 16 && t.TileFrameY == dy * 16;
        }));
        bool FootprintEmpty() => Enumerable.Range(0, 2).All(dx =>
            Enumerable.Range(0, 3).All(dy => !Main.tile[x + dx, y - 2 + dy].HasTile));
        void SetSupport(int offset) {
            Tile support = Main.tile[x + offset, y + 1];
            support.HasTile = true;
            support.TileType = TileID.Stone;
        }
        try {
            Main.netMode = NetmodeID.SinglePlayer;
            var mod = ModContent.GetInstance<global::XianXia.XianXia>();
            foreach (var (name, master) in placeables) {
                int item = mod.Find<ModItem>(name).Type, type = mod.Find<ModTile>(name + "Tile").Type;
                var data = TileObjectData.GetTileData(type,0); var prototype = new Item(item);
                check(prototype.createTile == type && prototype.master == master && prototype.consumable && data.Width == 2 && data.Height == 3,
                    "native reward item targets its registered two by three object with the expected master flag: " + name);
                Clear(); WorldGen.PlaceObject(x,y,type);
                check(!Complete(type) && !Main.tile[x,y].HasTile,"native master monument refuses placement without foundation: " + name);
                for (int side = 0; side < 2; side++) {
                    Clear();
                    SetSupport(1 - side);
                    WorldGen.PlaceObject(x, y, type);
                    check(FootprintEmpty(), $"native monument cannot be placed with one missing support: {name}/{side}");

                    SetSupport(side);
                    WorldGen.PlaceObject(x, y, type);
                    check(Complete(type), $"native monument is complete before support removal: {name}/{side}");
                    if (name == "AbyssalStarWombLamp" && side == 0) {
                        var lamp = (AbyssalStarWombLampTile)mod.Find<ModTile>(name + "Tile");
                        float red = 0, green = 0, blue = 0;
                        lamp.ModifyLight(x, y, ref red, ref green, ref blue);
                        check(Main.tileLighted[type] && red > 0 && green > 0 && blue > red,
                            "native star womb lamp registers and emits purple light");
                        lamp.HitWire(x + 1, y);
                        lamp.ModifyLight(x, y, ref red, ref green, ref blue);
                        int frameX = 0, frameY = 0;
                        lamp.AnimateIndividualTile(type, x + 1, y, ref frameX, ref frameY);
                        check(red == 0f && green == 0f && blue == 0f && frameX == 0 && frameY == 0
                            && Enumerable.Range(0, 2).All(dx => Enumerable.Range(0, 3).All(dy =>
                                Main.tile[x + dx, y - 2 + dy].TileFrameX == 32 + dx * 16)),
                            "native lamp wire input selects the dark sprite directly from the six tile frames");
                        lamp.HitWire(x, y - 2);
                        lamp.ModifyLight(x, y, ref red, ref green, ref blue);
                        check(Complete(type) && blue > red && red > 0f,
                            "native lamp wire input through another cell restores default frames and violet light");
                        AuditLampCircuit(check, lamp, x, y);
                        lamp.HitWire(x, y);
                    }
                    if (name == "EndgameRouteFrame" && side == 0)
                        AuditRouteFrameInteraction(check, (EndgameRouteFrameTile)mod.Find<ModTile>(name + "Tile"), item, x, y);
                    WorldGen.KillTile(x + side, y + 1);
                    check(FootprintEmpty() && Main.tile[x + 1 - side, y + 1].HasTile,
                        $"native breaking either support removes all monument cells and preserves the other support: {name}/{side}");
                    WorldGen.KillTile(x + 1 - side, y + 1);
                    var drops = Main.item.Where(drop => drop.active && !existing.Contains(drop)).ToArray();
                    check(drops.Where(drop => drop.type == item).Sum(drop => drop.stack) == 1,
                        $"native removing both supports in succession returns exactly one monument: {name}/{side}");
                    foreach (var drop in drops) drop.active = false;
                }
                for (int cell = 0; cell < 6; cell++) {
                    Clear();
                    SetSupport(0);
                    SetSupport(1);
                    WorldGen.PlaceObject(x,y,type);
                    check(Complete(type),"native master monument places all six cells with correct frames: " + name + "/" + cell);
                    WorldGen.KillTile(x + cell % 2,y - 2 + cell / 2);
                    check(FootprintEmpty(),"native destroying each monument cell removes whole object: " + name + "/" + cell);
                    var drops = Main.item.Where(i => i.active && !existing.Contains(i)).ToArray();
                    check(drops.Length == 1 && drops[0].type == item && drops[0].stack == 1,"native monument destruction returns one matching item: " + name + "/" + cell);
                    WorldGen.KillTile(x + cell % 2,y - 2 + cell / 2);
                    check(Main.item.Count(i => i.active && !existing.Contains(i)) == 1,"native repeated monument destruction does not duplicate reward: " + name + "/" + cell);
                    foreach (var drop in drops) drop.active = false;
                }
            }
        } finally {
            foreach (var cell in saved) { Tile t = Main.tile[cell.X,cell.Y]; t.HasTile = cell.Has; t.TileType = cell.Type; t.TileFrameX = cell.FX; t.TileFrameY = cell.FY; t.LiquidAmount = cell.Liquid; t.Slope = cell.Slope; t.IsHalfBlock = cell.Half; t.IsActuated = cell.Actuated; }
            foreach (var drop in Main.item.Where(i => i.active && !existing.Contains(i))) drop.active = false;
            Main.netMode = mode;
        }
        check(saved.All(c => { Tile t = Main.tile[c.X,c.Y]; return t.HasTile == c.Has && t.TileType == c.Type && t.TileFrameX == c.FX && t.TileFrameY == c.FY && t.LiquidAmount == c.Liquid && t.Slope == c.Slope && t.IsHalfBlock == c.Half && t.IsActuated == c.Actuated; }),"native monument fixture restores all patched tile fields");
    }

    private static void AuditLampCircuit(Action<bool, string> check, AbyssalStarWombLampTile lamp, int left, int bottom, bool saveArchive = false)
    {
        var saved = new List<(int X, int Y, AuditTileSnapshot Snapshot)>();
        try
        {
            for (int x = left - 2; x <= left + 2; x++)
            for (int y = bottom - 3; y <= bottom + 1; y++)
            {
                Tile tile = Main.tile[x, y];
                saved.Add((x, y, AuditTileSnapshot.Capture(tile)));
                tile.RedWire = tile.BlueWire = tile.GreenWire = tile.YellowWire = false;
                tile.HasActuator = false;
            }

            // Feed one red line through both bottom cells and one middle cell of the same lamp.
            foreach (var (x, y) in new[] { (left - 1, bottom), (left, bottom), (left + 1, bottom), (left + 1, bottom - 1) })
            {
                Tile tile = Main.tile[x, y];
                tile.RedWire = true;
            }

            foreach (int state in new[] { 32, 0 })
            {
                Wiring.TripWire(left - 1, bottom, 1, 1);
                bool complete = true;
                for (int x = 0; x < 2; x++)
                for (int y = 0; y < 3; y++)
                {
                    Tile tile = Main.tile[left + x, bottom - 2 + y];
                    complete &= tile.HasTile && tile.TileType == lamp.Type
                        && tile.TileFrameX == state + 16 * x && tile.TileFrameY == 16 * y;
                }
                float r = 0, g = 0, b = 0;
                lamp.ModifyLight(left + 1, bottom - 1, ref r, ref g, ref b);
                check(complete && (state == 0 ? b > r && r > 0 : r == 0 && g == 0 && b == 0),
                    $"native single circuit pulse toggles the lamp once despite crossing three cells: frame offset {state}");
                if (saveArchive && state == 32)
                    SaveAuditWorldArchive(check, System.IO.Path.Combine(Main.SavePath, "XianXia", "LampWorld"), "DarkLamp");
            }
        }
        finally
        {
            foreach (var cell in saved)
                cell.Snapshot.Restore(Main.tile[cell.X, cell.Y]);
        }
    }

    private static void AuditLampWorld(Action<bool, string> check)
    {
        int x = Main.maxTilesX / 2, bottom = 12;
        var lamp = ModContent.GetInstance<AbyssalStarWombLampTile>();
        if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_LAMP_ARCHIVE") != "1")
        {
            bool HasState(int state) => Enumerable.Range(0, 2).All(dx => Enumerable.Range(0, 3).All(dy =>
            {
                Tile tile = Main.tile[x + dx, bottom - 2 + dy];
                return tile.HasTile && tile.TileType == lamp.Type && tile.TileFrameX == state + dx * 16 && tile.TileFrameY == dy * 16;
            }));
            check(HasState(32) && Main.tile[x - 1, bottom].RedWire && Main.tile[x, bottom].RedWire
                && Main.tile[x + 1, bottom].RedWire && Main.tile[x + 1, bottom - 1].RedWire,
                "fresh server restores six dark lamp frames and the four red wire cells");
            float r = 0, g = 0, b = 0;
            lamp.ModifyLight(x, bottom, ref r, ref g, ref b);
            check(r == 0 && g == 0 && b == 0, "fresh server restores the lamp without violet emission");
            AuditLampPackets(check, lamp, x, bottom, HasState);
            return;
        }

        var saved = new List<(int X, int Y, AuditTileSnapshot Snapshot)>();
        try
        {
            for (int dx = -2; dx <= 2; dx++)
            for (int dy = -3; dy <= 1; dy++)
            {
                Tile tile = Main.tile[x + dx, bottom + dy];
                saved.Add((x + dx, bottom + dy, AuditTileSnapshot.Capture(tile)));
                tile.ClearEverything();
                if (dy == 1 && dx is 0 or 1)
                {
                    tile.HasTile = true;
                    tile.TileType = TileID.Stone;
                }
            }
            WorldGen.PlaceObject(x, bottom, lamp.Type);
            check(Main.tile[x, bottom].HasTile && Main.tile[x, bottom].TileType == lamp.Type,
                "native lamp archive starts with a placed registered fixture");
            AuditLampCircuit(check, lamp, x, bottom, saveArchive: true);
        }
        finally
        {
            foreach (var cell in saved)
                cell.Snapshot.Restore(Main.tile[cell.X, cell.Y]);
        }
    }

    private static void AuditLampPackets(Action<bool, string> check, AbyssalStarWombLampTile lamp, int x, int bottom, Func<int, bool> hasState)
    {
        int mode = Main.netMode, local = Main.myPlayer;
        var clients = Netplay.Clients.Take(2).ToArray();
        var connection = Netplay.Connection;
        bool[] broadcast = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        AuditOutputSocket[] outputs = [new(true), new(true)];
        var region = (from dx in Enumerable.Range(-2, 5)
                      from dy in Enumerable.Range(-3, 5)
                      select (X: x + dx, Y: bottom + dy)).ToArray();
        AuditTileSnapshot[] Capture() => region.Select(cell => AuditTileSnapshot.Capture(Main.tile[cell.X, cell.Y])).ToArray();
        void Restore(AuditTileSnapshot[] snapshot)
        {
            for (int index = 0; index < region.Length; index++)
                snapshot[index].Restore(Main.tile[region[index].X, region[index].Y]);
        }
        var original = Capture();
        try
        {
            for (int peer = 0; peer < outputs.Length; peer++)
            {
                Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = outputs[peer], State = 10, IsActive = true };
                Netplay.Clients[peer].TileSections[x / 200, bottom / 150] = true;
                NetMessage.buffer[peer].broadcast = true;
            }
            foreach (int state in new[] { 0, 32 })
            {
                Main.netMode = NetmodeID.Server;
                Main.myPlayer = Main.maxPlayers;
                var before = Capture();
                foreach (var output in outputs) output.Sent.Clear();
                Wiring.TripWire(x - 1, bottom, 1, 1);
                check(hasState(state), $"fresh server toggles the restored wired lamp to frame offset {state}");
                var authoritative = Capture();
                for (int peer = 0; peer < outputs.Length; peer++)
                {
                    var packets = outputs[peer].Sent.Where(packet => packet.Length > 2 && packet[2] == MessageID.TileSquare).ToArray();
                    check(packets.Length == 1, $"native restored lamp sends one tile square per pulse to receiver {peer}");
                    Restore(before);
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = peer;
                    Netplay.Connection = new RemoteServer { State = 10 };
                    byte[] payload = packets[0][2..];
                    using var reader = new BinaryReader(new MemoryStream(payload));
                    var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                    buffer.GetData(0, payload.Length, out int kind);
                    float r = 0, g = 0, b = 0;
                    lamp.ModifyLight(x + 1, bottom - 1, ref r, ref g, ref b);
                    check(kind == MessageID.TileSquare && hasState(state)
                        && (state == 0 ? b > r && r > 0 : r == 0 && g == 0 && b == 0),
                        $"official tile decoder applies all six frames and updates lamp emission for receiver {peer}: offset {state}");
                }
                Restore(authoritative);
            }
        }
        finally
        {
            Restore(original);
            clients.CopyTo(Netplay.Clients, 0);
            Netplay.Connection = connection;
            Main.netMode = mode;
            Main.myPlayer = local;
            for (int peer = 0; peer < broadcast.Length; peer++)
                NetMessage.buffer[peer].broadcast = broadcast[peer];
        }
        check(original.SequenceEqual(Capture()), "native lamp packet audit restores the loaded tile state");
    }

    private static void AuditRouteFrameInteraction(Action<bool, string> check, EndgameRouteFrameTile frame, int item, int x, int y)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        int oldLocal = Main.myPlayer;
        Player oldPlayer = Main.player[0];
        try
        {
            Main.myPlayer = 0;
            var actor = new Player { whoAmI = 0, active = true };
            Main.player[0] = actor;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 3; dy++)
                {
                    actor.cursorItemIconEnabled = false;
                    actor.cursorItemIconID = ItemID.None;
                    actor.noThrow = 0;
                    check(frame.HasSmartInteract(x + dx, y - 2 + dy, default),
                        $"native placed route frame supports smart interaction from each cell: {dx}/{dy}");
                    frame.MouseOver(x + dx, y - 2 + dy);
                    check(actor.cursorItemIconEnabled && actor.cursorItemIconID == item && actor.noThrow == 2,
                        $"native route frame hover uses the item icon and suppresses accidental throws: {dx}/{dy}");
                }
            string name = Language.GetTextValue("Mods.XianXia.Tiles.EndgameRouteFrameTile.MapEntry");
            foreach (var route in Enum.GetValues<DownedBossSystem.EndgameRoute>())
            {
                world.ClearWorld();
                if (route != DownedBossSystem.EndgameRoute.None)
                {
                    DownedBossSystem.MarkDowned("old_heaven_dao_core");
                    check(DownedBossSystem.TryChooseRoute(route), $"native route frame loads the chosen world route: {route}");
                }
                string routeName = Language.GetTextValue(EndgameRouteTransactions.NameKey(route));
                check(EndgameRouteFrameTile.GetMapLabel(name) == name + " · " + routeName
                    && !routeName.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                    $"native placed route frame map label follows the live world route: {route}");
            }
        }
        finally
        {
            Main.player[0] = oldPlayer;
            Main.myPlayer = oldLocal;
            world.LoadWorldData(saved);
        }
    }
}
