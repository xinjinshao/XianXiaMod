using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Terraria.Utilities;
using XianXia.Common.Players;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Items.Guides;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;
public partial class SummonAuditSystem
{
    internal static readonly (string Boss, string Progress, string Material, int Min, int Max)[] BagSources = {
            ("SpiritVeinWyrm", "spirit_vein_wyrm", "LowGradeSpiritCore", 1, 1),
            ("GardenWarden", "garden_warden", "GreenwoodRoot", 24, 44),
            ("BlackFurnaceIronGolem", "black_furnace_iron_golem", "FurnaceSlagIron", 16, 28),
            ("TribulationCloudAvatar", "tribulation_cloud_avatar", "TribulationCloudDew", 24, 44),
            ("ThunderMarshJiao", "thunder_marsh_jiao", "TribulationCloudDew", 16, 28),
            ("AbyssalStarWomb", "abyssal_star_womb", "StarEclipseCrystal", 24, 44),
            ("FormlessSwordSoul", "formless_sword_soul", "SectTrialToken", 16, 28),
            ("MoonboneImmortal", "moonbone_immortal", "StarCalamityCore", 1, 1),
            ("GreenwoodMedicineKingEcho", "greenwood_medicine_king_echo", "MedicineKingWoodHeart", 1, 1),
            ("HeavenTabletGuardian", "heaven_tablet_guardian", "HeavenTabletSeal", 1, 1),
            ("BrokenHeavenInspector", "broken_heaven_inspector", "ImperialDecreeItem", 1, 1),
            ("OldHeavenDaoCore", "old_heaven_dao_core", "RouteMaterial", 1, 1),
        };

    private static void AuditBossBagReceipt(Action<bool,string> check, bool currentWorldOnly = false)
    {
        var bosses = BagSources;
        const int participantCount = 2;
        const int spectator = participantCount;
        const int peerCount = participantCount + 1;
        var mod = ModLoader.GetMod("XianXia"); var players = Main.player.Take(peerCount).ToArray();
        var drops = (Item[])Main.item.Clone(); var clients = (RemoteClient[])Netplay.Clients.Clone(); var connection = Netplay.Connection;
        var broadcast = NetMessage.buffer.Take(peerCount).Select(b => b.broadcast).ToArray();
        int mode = Main.netMode, local = Main.myPlayer, difficulty = Main.GameMode; bool text = Main.showItemText; var random = Main.rand;
        int stackSplit = Main.stackSplit, recipeCount = Main.numAvailableRecipes, focusRecipe = Main.focusRecipe;
        bool mouseRight = Main.mouseRight, mouseRightRelease = Main.mouseRightRelease;
        Item mouseItem = Main.mouseItem;
        var recipes = (int[])Main.availableRecipe.Clone();
        var killCounts = (int[])NPC.killCount.Clone();
        var world = ModContent.GetInstance<DownedBossSystem>();
        var worldProgress = new TagCompound();
        world.SaveWorldData(worldProgress);
        var npcs = Main.npc.Where(n => n.active).ToHashSet();
        var grab = typeof(Player).GetMethod("GrabItems",BindingFlags.Instance | BindingFlags.NonPublic)!;
        void EmptyWorldItems() { for (int i = 0; i < Main.item.Length; i++) Main.item[i] = new Item { whoAmI = i }; }
        try {
            Main.showItemText = false; Main.rand = new UnifiedRandom(374);
            var outputs = Enumerable.Range(0, peerCount).Select(_ => new AuditOutputSocket(true)).ToArray();
            for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i < peerCount ? outputs[i] : new AuditOutputSocket(), State = i < peerCount ? 10 : 0, IsActive = i < peerCount };
            int[] modes = currentWorldOnly ? [difficulty] : [0, 1, 2];
            var encounters = currentWorldOnly ? bosses.Where(boss => boss.Item1 is "SpiritVeinWyrm" or "OldHeavenDaoCore") : bosses;
            foreach (int gameMode in modes) foreach (var (name, progression, rewardName, minReward, maxReward) in encounters) {
                Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers; Main.GameMode = gameMode; EmptyWorldItems();
                for (int peer = 0; peer < peerCount; peer++) { Main.player[peer] = new Player { active = true,whoAmI = peer,statLife = 100 }; Main.player[peer].Center = new Vector2(Main.maxTilesX * 8,400); NetMessage.buffer[peer].broadcast = true; }
                int bag = mod.Find<ModItem>(name + "Bag").Type;
                int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("BossBagReceiptAudit"),Main.maxTilesX * 8,400,mod.Find<ModNPC>(name).Type);
                if (slot >= Main.maxNPCs) throw new InvalidOperationException("Missing boss bag receipt fixture slot");
                var npc = Main.npc[slot];
                Array.Clear(npc.playerInteraction);
                check(!npc.playerInteraction.Take(peerCount).Any(interacted => interacted),
                    "native bag fixture starts without recorded participants: " + name);
                for (int peer = 0; peer < participantCount; peer++) {
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = peer;
                    var outgoing = new AuditOutputSocket(true);
                    Netplay.Connection = new RemoteServer { Socket = outgoing };
                    NetMessage.SendStrikeNPC(npc, new NPC.HitInfo { Damage = 10, HitDirection = 1 });
                    var hits = outgoing.Sent.Where(packet => packet.Length >= 3 && packet[2] == MessageID.DamageNPC).ToArray();
                    check(hits.Length == 1, "native client sends one nonlethal boss hit: " + name);

                    Main.netMode = NetmodeID.Server;
                    Main.myPlayer = Main.maxPlayers;
                    int beforeHit = npc.life;
                    byte[] payload = hits[0][2..];
                    using var reader = new BinaryReader(new MemoryStream(payload));
                    var buffer = new MessageBuffer { whoAmI = peer, readBuffer = payload, reader = reader };
                    buffer.GetData(0, payload.Length, out int kind);
                    check(kind == MessageID.DamageNPC, "official server decoder reads the participant hit: " + name);
                    check(npc.active && npc.life < beforeHit && npc.playerInteraction[peer],
                        $"native nonlethal player hit records boss participation: {name}/{gameMode}/{peer}");
                    if (peer == 0) check(!npc.playerInteraction[1],
                        "native first hit does not grant participation to the second player: " + name);
                }
                foreach (var output in outputs) output.Sent.Clear();
                world.LoadWorldData(worldProgress);
                DownedBossSystem.DownedBosses.Remove(progression);
                if (name == "SpiritVeinWyrm") DownedBossSystem.DownedSpiritVeinWyrm = false;
                npc.target = 0;
                NPC[] segments = Array.Empty<NPC>();
                if (name is "SpiritVeinWyrm" or "ThunderMarshJiao")
                {
                    int body = mod.Find<ModNPC>(name + "Body").Type;
                    int tail = mod.Find<ModNPC>(name + "Tail").Type;
                    check(SegmentedWormAI.TrySpawnChain(npc, body, tail, 2),
                        $"native bag receipt creates a worm chain: {name}/{gameMode}");
                    segments = Main.npc.Where(segment => segment.active && segment.realLife == slot
                        && (segment.type == body || segment.type == tail)).ToArray();
                    check(segments.Length == 3, $"native bag receipt has all worm segments: {name}/{gameMode}");
                    npc.life = 1;
                    Main.player[0].ApplyDamageToNPC(segments.First(segment => segment.type == body), 100, 0f, 1, false, DamageClass.Generic);
                }
                else
                {
                    int applied = npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                    check(applied > 0, $"native direct lethal strike applies damage: {name}/{gameMode}");
                }
                check(!npc.active && DownedBossSystem.DownedBosses.Contains(progression),
                    $"native lethal boss strike triggers death and progression: {name}/{gameMode}");
                foreach (NPC segment in segments)
                {
                    segment.NPCLoot();
                    segment.ModNPC.AI();
                }
                if (segments.Length > 0)
                    check(segments.All(segment => !segment.active), $"native worm segments clean up after the fatal hit: {name}/{gameMode}");
                int reward = mod.Find<ModItem>(rewardName).Type;
                int monument = mod.Find<ModItem>(name + "Monument").Type;
                var deathDrops = Main.item.Take(Main.maxItems).Where(item => item.active).ToArray();
                int directRewardCount = deathDrops.Where(item => item.type == reward).Sum(item => item.stack);
                int monumentCount = deathDrops.Where(item => item.type == monument).Sum(item => item.stack);
                check(monumentCount == (Main.masterMode ? 1 : 0),
                    $"native boss death drops one monument only in master mode: {name}/{gameMode}/{monumentCount}");
                var packets = outputs.Select(output => output.Sent.Where(packet => packet.Length >= 5 && packet[2] == MessageID.InstancedItem
                    && Main.item[BitConverter.ToInt16(packet,3)].type == bag).ToArray()).ToArray();
                if (!Main.expertMode) {
                    check(directRewardCount >= minReward && directRewardCount <= maxReward,
                        $"native classic boss death drops the progression reward once within its registered range: {name}/{directRewardCount}");
                    check(!deathDrops.Any(item => item.type == bag) && packets.All(peerPackets => peerPackets.Length == 0),
                        "native classic boss death creates no expert bag in the world or for any peer: " + name);
                    continue;
                }
                check(directRewardCount == 0,
                    $"native expert or master boss death excludes the classic direct progression reward: {name}/{gameMode}");
                check(!deathDrops.Any(item => item.type == bag),
                    $"native expert or master boss death leaves no shared duplicate bag: {name}/{gameMode}");
                check(!npc.playerInteraction[spectator] && packets[spectator].Length == 0,
                    $"native lethal boss strike does not give an instanced bag to the nearby spectator: {name}/{gameMode}");
                npc.active = false;
                for (int peer = 0; peer < participantCount; peer++) {
                    check(packets[peer].Length == 1,"native boss bag receipt captures one actual instanced packet for each participant");
                    foreach (bool full in new[] { false,true }) {
                        Main.netMode = NetmodeID.MultiplayerClient; Main.myPlayer = peer; Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) }; EmptyWorldItems();
                        var receiver = new Player { active = true,whoAmI = peer,statLife = 100 }; Main.player[peer] = receiver;
                        if (full) for (int i = 0; i < 58; i++) receiver.inventory[i] = new Item(ItemID.DirtBlock,9999);
                        foreach (int replay in new[] { 0,1 }) foreach (var packet in packets[peer]) {
                            byte[] payload = packet[2..]; using var reader = new BinaryReader(new MemoryStream(payload));
                            var buffer = new MessageBuffer { whoAmI = 256,readBuffer = payload,reader = reader }; buffer.GetData(0,payload.Length,out int kind);
                            check(kind == MessageID.InstancedItem,"official client decoder accepts native participant boss bag message");
                        }
                        var received = Main.item.Take(Main.maxItems).Where(item => item.active).ToArray();
                        check(received.Length == 1 && received[0].type == bag && received[0].stack == 1
                            && ItemID.Sets.BossBag[received[0].type] && received[0].ModItem.CanRightClick(),
                            "official instanced bag decoding and pre-pickup replay preserve one openable registered bag");
                        int receivedSlot = Array.FindIndex(Main.item,item => ReferenceEquals(item,received[0]));
                        receiver.Center = received[0].Center; received[0].noGrabDelay = 0;
                        grab.Invoke(receiver,new object[] { peer });
                        int inventoryCount = receiver.inventory.Take(58).Where(item => item.type == bag).Sum(item => item.stack);
                        check(full ? inventoryCount == 0 && Main.item[receivedSlot].active && Main.item[receivedSlot].stack == 1
                            : inventoryCount == 1 && !Main.item[receivedSlot].active,
                            "native decoded boss bag pickup enters empty inventory once or remains in world when inventory is full: " + name + "/" + gameMode + "/" + peer + "/" + full + "/count=" + inventoryCount + "/active=" + received[0].active + "/reserved=" + received[0].playerIndexTheItemIsReservedFor + "/delay=" + received[0].noGrabDelay + "/owner=" + received[0].ownIgnore);
                        if (full) {
                            receiver.inventory[0].TurnToAir(); grab.Invoke(receiver,new object[] { peer });
                            check(receiver.inventory.Take(58).Where(item => item.type == bag).Sum(item => item.stack) == 1 && !Main.item[receivedSlot].active,
                                "native decoded boss bag remains collectible after freeing inventory space");
                        }
                        int bagSlot = Array.FindIndex(receiver.inventory, item => item.type == bag && item.stack == 1);
                        check(bagSlot >= 0, "native decoded boss bag is available for opening after pickup");
                        if (bagSlot < 0) continue;
                        if (currentWorldOnly)
                            check(ClassPathManual.BossMaterialGuidance(receiver, reward) == Language.GetTextValue(
                                "Mods.XianXia.ClassPaths.BossMaterialCarriedBag", Lang.GetItemNameValue(reward), Lang.GetItemNameValue(bag)),
                                $"native For the Worthy progression guide identifies the bag received from defeating {name}");

                        bool starContract = name == "AbyssalStarWomb";
                        string starBagHint = starContract ? Language.GetTextValue("Mods.XianXia.ClassPaths.BossMaterialCarriedBag",
                            Lang.GetItemNameValue(reward), Lang.GetItemNameValue(bag)) : "";
                        if (starContract)
                            check(ClassPathManual.ChatLines(receiver, 2, 3).Count(line => line == starBagHint) == 1
                                && CountSpiritCraftingMaterial(receiver, reward) == 0,
                                $"native Star Abyss summon guide points to the actual received bag before opening: {gameMode}/{peer}/{full}");

                        // Exercise the inventory hook in isolation after the client decode and pickup.
                        Main.netMode = NetmodeID.SinglePlayer;
                        Main.mouseItem = new Item();
                        Main.mouseRight = Main.mouseRightRelease = true;
                        Main.stackSplit = 0;
                        ItemSlot.RightClick(receiver.inventory, ItemSlot.Context.InventoryItem, bagSlot);
                        check(receiver.inventory[bagSlot].IsAir
                            && Main.item.Take(Main.maxItems).Any(item => item.active && item.type != bag),
                            "native inventory right click consumes the received boss bag and produces loot: " + name);

                        int rewardCount = Main.item.Take(Main.maxItems).Where(item => item.active && item.type == reward).Sum(item => item.stack);
                        check(rewardCount >= minReward && rewardCount <= maxReward,
                            $"native received bag grants the expected progression reward: {name}/{gameMode}/{peer}/{full}/{rewardCount}");
                        if (starContract)
                        {
                            // Other bag rewards may occupy the slot vacated by the bag.
                            if (full) receiver.inventory[1].TurnToAir();
                            foreach (Item drop in Main.item.Take(Main.maxItems).Where(item => item.active && item.type == reward))
                            {
                                Item overflow = receiver.GetItem(receiver.whoAmI, drop.Clone(),
                                    GetItemSettings.InventoryEntityToPlayerInventorySettings);
                                check(overflow.IsAir, $"native Star Womb bag crystals fit after opening: {gameMode}/{peer}/{full}");
                                drop.TurnToAir();
                            }
                            var candidateRecipe = Main.recipe.Take(Recipe.numRecipes).Single(recipe => !recipe.Disabled
                                && recipe.createItem.type == ClassPathManual.Candidate(2, 3));
                            string remaining = ClassPathManual.InventoryGuidance(receiver, candidateRecipe);
                            check(CountSpiritCraftingMaterial(receiver, reward) == rewardCount
                                && !remaining.Contains(Lang.GetItemNameValue(reward))
                                && !ClassPathManual.ChatLines(receiver, 2, 3).Contains(starBagHint),
                                $"native Star Abyss guide clears the opened bag suggestion and the direct crystal deficit after pickup: {gameMode}/{peer}/{full}");
                        }
                        if (currentWorldOnly && name == "OldHeavenDaoCore")
                        {
                            int tablet = mod.Find<ModItem>("SilentTabletDecoration").Type;
                            check(Main.item.Take(Main.maxItems).Where(item => item.active && item.type == tablet).Sum(item => item.stack) == 1,
                                $"native For the Worthy Core bag grants exactly one tablet beside its route material: {gameMode}/{peer}/{full}");
                            var earned = Main.item.Take(Main.maxItems).Single(item => item.active && item.type == reward);
                            var choice = (DownedBossSystem.EndgameRoute)(1 + (peer + (full ? 1 : 0)));
                            AuditSpecialCoreRewardRoute(check, receiver, earned, choice);
                        }
                        check(!Main.item.Take(Main.maxItems).Any(item => item.active && item.type == monument),
                            $"native bag opening does not duplicate the direct master monument: {name}/{gameMode}/{peer}/{full}");
                    }
                }
            }
        } finally {
            for (int i = 0; i < peerCount; i++) { Main.player[i] = players[i]; NetMessage.buffer[i].broadcast = broadcast[i]; }
            drops.CopyTo(Main.item,0); clients.CopyTo(Netplay.Clients,0); Netplay.Connection = connection;
            foreach (var npc in Main.npc.Where(n => n.active && !npcs.Contains(n))) npc.active = false;
            Main.netMode = mode; Main.myPlayer = local; Main.GameMode = difficulty; Main.showItemText = text; Main.rand = random;
            Main.stackSplit = stackSplit; Main.mouseRight = mouseRight; Main.mouseRightRelease = mouseRightRelease; Main.mouseItem = mouseItem;
            recipes.CopyTo(Main.availableRecipe, 0); Main.numAvailableRecipes = recipeCount; Main.focusRecipe = focusRecipe;
            killCounts.CopyTo(NPC.killCount, 0);
            world.LoadWorldData(worldProgress);
        }
        check(Main.player.Take(peerCount).SequenceEqual(players) && Main.item.SequenceEqual(drops) && ReferenceEquals(Netplay.Connection,connection),
            "native bag receipt restores players complete item pool and connection");
    }

    private static void AuditSpecialCoreRewardRoute(Action<bool, string> check, Player actor, Item earned,
        DownedBossSystem.EndgameRoute choice)
    {
        var world = ModContent.GetInstance<DownedBossSystem>();
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        var unchosen = new TagCompound();
        world.SaveWorldData(unchosen);
        unchosen["chosenRoute"] = 0;
        int x = Main.maxTilesX / 2, y = 30;
        Tile tile = Main.tile[x, y];
        var original = AuditTileSnapshot.Capture(tile);
        try
        {
            world.LoadWorldData(unchosen);
            tile.HasTile = true;
            tile.TileType = (ushort)ModContent.TileType<DaoSeveringAltarTile>();
            actor.Center = new Vector2(x * 16 + 8, y * 16 + 8);
            actor.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Tribulation;
            int material = earned.type;
            Item remainder = actor.GetItem(actor.whoAmI, earned.Clone(), GetItemSettings.InventoryEntityToPlayerInventorySettings);
            int slot = Array.FindIndex(actor.inventory, 0, 58, item => item.type == material && !item.IsAir);
            check(remainder.IsAir && slot >= 0 && actor.inventory[slot].stack == 1,
                $"native {choice} confirmation uses the one material earned by opening the Core bag");
            earned.active = false;
            actor.selectedItem = slot;
            EndgameRouteTransactions.Handle(actor, slot, material, (byte)choice);
            check(DownedBossSystem.ChosenRoute == choice && actor.inventory[slot].IsAir,
                $"native special-world {choice} confirmation spends exactly the earned material");
            if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_ROUTE_ARCHIVES") == "1")
                SaveSpecialCoreRouteArchive(check, choice, tile.TileType);
            var committed = new TagCompound();
            world.SaveWorldData(committed);
            world.LoadWorldData(committed);
            actor.inventory[slot] = new Item(material);
            actor.GetModPlayer<InscriptionPlayer>().Initialize();
            EndgameRouteTransactions.Handle(actor, slot, material, (byte)((int)choice % 3 + 1));
            check(DownedBossSystem.ChosenRoute == choice && actor.inventory[slot].stack == 1,
                $"native saved special-world {choice} route rejects another funded selection");
            actor.inventory[slot].TurnToAir();
        }
        finally
        {
            original.Restore(tile);
            world.LoadWorldData(saved);
        }
    }

    private static void SaveSpecialCoreRouteArchive(Action<bool, string> check, DownedBossSystem.EndgameRoute route, int altarType)
    {
        var data = Terraria.ObjectData.TileObjectData.GetTileData(altarType, 0);
        int x = Main.spawnTileX + 6, top = Math.Max(5, Main.spawnTileY - 8);
        var saved = new System.Collections.Generic.List<(int X, int Y, AuditTileSnapshot Tile)>();
        for (int column = x - 1; column <= x + data.Width; column++)
            for (int row = top - 1; row <= top + data.Height + 1; row++)
                saved.Add((column, row, AuditTileSnapshot.Capture(Main.tile[column, row])));
        try
        {
            foreach (var entry in saved)
                Main.tile[entry.X, entry.Y].ClearEverything();
            for (int column = x; column < x + data.Width; column++)
            {
                Tile support = Main.tile[column, top + data.Height];
                support.HasTile = true;
                support.TileType = TileID.Stone;
            }
            WorldGen.PlaceObject(x + data.Origin.X, top + data.Origin.Y, altarType, mute: true);
            check(Enumerable.Range(0, data.Width).All(dx => Enumerable.Range(0, data.Height).All(dy =>
            {
                Tile cell = Main.tile[x + dx, top + dy];
                return cell.HasTile && cell.TileType == altarType && cell.TileFrameX == dx * 16 && cell.TileFrameY == dy * 16;
            })), $"native {route} special-world archive contains a complete altar for post-restart recipe checks");
            SaveRouteWorldArchive(check, route);
        }
        finally
        {
            foreach (var entry in saved)
                entry.Tile.Restore(Main.tile[entry.X, entry.Y]);
        }
    }
}
