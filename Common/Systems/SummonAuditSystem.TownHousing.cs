using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private const int TownHousingWidth = 14;
    private const int TownHousingTop = 80;
    private const int TownHousingHeight = 8;

    private static void AuditTownHousing(Action<bool, string> check)
    {
        var residents = new (ModNPC Npc, CultivationStage Stage, int Item, string Boss)[]
        {
            (ModContent.GetInstance<HerbSectApprentice>(), CultivationStage.QiAwakening, ModContent.ItemType<GreenwoodRoot>(), null),
            (ModContent.GetInstance<WanderingArtificer>(), CultivationStage.None, ModContent.ItemType<FurnaceSlagIron>(), "spirit_vein_wyrm"),
            (ModContent.GetInstance<TribulationObserver>(), CultivationStage.Foundation, ModContent.ItemType<TribulationCloudDew>(), null),
            (ModContent.GetInstance<ArchiveScrollSpirit>(), CultivationStage.GoldenCore, ModContent.ItemType<SectTrialToken>(), null),
            (ModContent.GetInstance<FallenHeavenMessenger>(), CultivationStage.NascentSoul, ItemID.None, "heaven_tablet_guardian"),
        };
        const int width = TownHousingWidth;
        const int height = TownHousingHeight;
        int left = Main.maxTilesX / 2 - width / 2;
        const int top = TownHousingTop;
        int floor = top + height - 1;
        int center = left + width / 2;
        var tiles = new AuditTileSnapshot[width + 2, height + 2];
        var players = (Player[])Main.player.Clone();
        bool wyrm = DownedBossSystem.DownedSpiritVeinWyrm;
        const string guardian = "heaven_tablet_guardian";
        bool guardianDowned = DownedBossSystem.DownedBosses.Contains(guardian);
        for (int x = 0; x < width + 2; x++)
            for (int y = 0; y < height + 2; y++)
                tiles[x, y] = AuditTileSnapshot.Capture(Main.tile[left + x - 1, top + y - 1]);

        try
        {
            foreach (Player participant in Main.ActivePlayers)
                Main.player[participant.whoAmI] = new Player { whoAmI = participant.whoAmI };
            var player = new Player { whoAmI = 1, active = true };
            Main.player[1] = player;
            var cultivation = player.GetModPlayer<XianXiaPlayer>();
            DownedBossSystem.DownedSpiritVeinWyrm = false;
            DownedBossSystem.DownedBosses.Remove(guardian);

            for (int x = -1; x <= width; x++)
                for (int y = -1; y <= height; y++)
                {
                    Tile tile = Main.tile[left + x, top + y];
                    tile.ClearEverything();
                    if (x < 0 || x >= width || y < 0 || y >= height)
                        continue;
                    tile.WallType = WallID.Wood;
                    if (x == 0 || x == width - 1 || y == 0 || y == height - 1)
                    {
                        tile.HasTile = true;
                        tile.TileType = TileID.WoodBlock;
                    }
                }

            for (int y = floor - 3; y < floor; y++)
            {
                Tile doorway = Main.tile[left, y];
                doorway.HasTile = false;
            }
            check(WorldGen.PlaceObject(left, floor - 1, TileID.ClosedDoor), "native housing fixture places a door");
            check(WorldGen.PlaceObject(left + 3, floor - 1, TileID.Tables), "native housing fixture places a table");
            check(WorldGen.PlaceObject(left + 5, floor - 1, TileID.Chairs), "native housing fixture places a chair");

            foreach (var (npc, stage, item, boss) in residents)
            {
                var moveIn = ((CultivationTownNPC)npc).MoveInRequirements;
                check(moveIn == (stage == CultivationStage.None ? (CultivationStage?)null : stage, item, boss),
                    $"native shared move-in requirements match the independent resident fixture: {npc.Name}");
                cultivation.cultivationStage = stage > CultivationStage.None ? stage - 1 : CultivationStage.None;
                check(!npc.CanTownNPCSpawn(0), $"native town eligibility starts locked for {npc.Name}");
                string housing = Content.Items.Guides.SectLedger.CommissionHousing(npc);
                string readyHousing = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.CommissionHousingReady",
                    Lang.GetNPCNameValue(npc.Type));
                check(housing.Contains(Lang.GetNPCNameValue(npc.Type)) && !housing.Contains("Mods.") && !housing.Contains("{")
                    && (stage == CultivationStage.None || housing.Contains(CultivationStatusText.StageName(stage)))
                    && (item == ItemID.None || housing.Contains(Lang.GetItemNameValue(item)))
                    && (boss == null || housing.Contains(Lang.GetNPCNameValue(boss == guardian
                        ? ModContent.NPCType<Content.NPCs.Bosses.HeavenTabletGuardian>()
                        : ModContent.NPCType<Content.NPCs.Bosses.SpiritVeinWyrm>()))),
                    $"native housing guide matches both admission paths for {npc.Name}");
                if (stage > CultivationStage.None)
                {
                    cultivation.cultivationStage = stage;
                    player.ghost = true;
                    check(!npc.CanTownNPCSpawn(0), $"native town realm eligibility ignores ghost spectators for {npc.Name}");
                    check(Content.Items.Guides.SectLedger.CommissionHousing(npc, player) == housing,
                        $"native housing guidance does not count a spectator's realm: {npc.Name}");
                    player.ghost = false;
                    player.dead = true;
                    check(!npc.CanTownNPCSpawn(0), $"native town realm eligibility ignores dead players for {npc.Name}");
                    player.dead = false;
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility at exact realm for {npc.Name}");
                    check(Content.Items.Guides.SectLedger.CommissionHousing(npc, player) == readyHousing && !readyHousing.Contains("Mods."),
                        $"native housing guidance recognizes the viewer at the required realm: {npc.Name}");
                    cultivation.cultivationStage = CultivationStage.None;
                }
                if (item != ItemID.None)
                {
                    player.inventory[0].SetDefaults(item);
                    player.ghost = true;
                    check(!npc.CanTownNPCSpawn(0), $"native town item eligibility ignores ghost spectators for {npc.Name}");
                    player.ghost = false;
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility from carried item for {npc.Name}");
                    check(Content.Items.Guides.SectLedger.CommissionHousing(npc, player) == readyHousing,
                        $"native housing guidance recognizes a carried unlock item: {npc.Name}");
                    player.active = false;
                    check(!npc.CanTownNPCSpawn(0), $"native town eligibility ignores offline inventory for {npc.Name}");
                    player.active = true;
                    player.inventory[0].TurnToAir();
                }
                if (boss != null)
                {
                    DownedBossSystem.DownedSpiritVeinWyrm = boss == "spirit_vein_wyrm";
                    if (boss == guardian)
                        DownedBossSystem.DownedBosses.Add(guardian);
                    player.ghost = true;
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility from shared boss progress for {npc.Name}");
                    check(Content.Items.Guides.SectLedger.CommissionHousing(npc, player) == readyHousing,
                        $"native housing guidance recognizes a shared boss unlock: {npc.Name}");
                    player.ghost = false;
                    DownedBossSystem.DownedSpiritVeinWyrm = false;
                    DownedBossSystem.DownedBosses.Remove(guardian);
                }
                check(WorldGen.StartRoomCheck(center, floor - 2) && !WorldGen.RoomNeeds(npc.Type),
                    $"native room without light fails housing for {npc.Name}");
            }

            check(WorldGen.PlaceObject(left + 8, floor - 1, TileID.Torches), "native housing fixture places a torch");
            foreach (var (npc, _, _, _) in residents)
                check(WorldGen.StartRoomCheck(center, floor - 2) && WorldGen.RoomNeeds(npc.Type),
                    $"native furnished room satisfies housing for {npc.Name}");

            AuditTownHousingAssignment(check, residents.Select(resident => resident.Npc).ToArray(), center, floor);

            foreach (var (npc, stage, item, _) in residents)
            {
                cultivation.cultivationStage = stage;
                if (item != ItemID.None && stage == CultivationStage.None)
                    player.inventory[0].SetDefaults(item);
                check(npc.CanTownNPCSpawn(0), $"native town spawn fixture qualifies {npc.Name}");
                AuditTownHousingSpawn(check, npc, center, floor, player);
                player.inventory[0].TurnToAir();
            }
        }
        finally
        {
            players.CopyTo(Main.player, 0);
            DownedBossSystem.DownedSpiritVeinWyrm = wyrm;
            if (guardianDowned)
                DownedBossSystem.DownedBosses.Add(guardian);
            else
                DownedBossSystem.DownedBosses.Remove(guardian);
            for (int x = 0; x < width + 2; x++)
                for (int y = 0; y < height + 2; y++)
                    tiles[x, y].Restore(Main.tile[left + x - 1, top + y - 1]);
        }
    }

    private static void AuditTownHousingSpawn(Action<bool, string> check, ModNPC template, int center, int floor, Player viewer)
    {
        int previousPriority = WorldGen.prioritizedTownNPCType;
        bool previousCanSpawn = WorldGen.canSpawn;
        bool[] savedQueue = (bool[])Main.townNPCCanSpawn.Clone();
        NPC[] saved = (NPC[])Main.npc.Clone();
        var previousPosition = viewer.Center;
        try
        {
            // Isolate existing townsfolk and protect slots that NewNPC might reuse.
            for (int index = 0; index < Main.maxNPCs; index++)
                if (!Main.npc[index].active || Main.npc[index].townNPC)
                    Main.npc[index] = new NPC();

            WorldGen.prioritizedTownNPCType = NPCID.None;
            Array.Clear(Main.townNPCCanSpawn);
            NPCLoader.CanTownNPCSpawn(0);
            check(Main.townNPCCanSpawn[template.Type], $"native tModLoader queues eligible resident {template.Name}");
            string housing = null;
            var ledger = ModContent.GetInstance<SectLedger>();
            if (template is HerbSectApprentice)
            {
                viewer.Center = new Microsoft.Xna.Framework.Vector2((center + 20) * 16, floor * 16);
                housing = ledger.GetLocalization("Guidance.CommissionHousingReady").Format(Lang.GetNPCNameValue(template.Type));
                check(SectLedger.GetPreparation(viewer).Contains(housing, StringComparison.Ordinal),
                    "native queued apprentice still has a vacant housing hint before the engine creates the resident");
            }
            // Restrict the fixture to one candidate so earlier-stage residents cannot take the room.
            Array.Clear(Main.townNPCCanSpawn, 0, template.Type);
            Array.Clear(Main.townNPCCanSpawn, template.Type + 1, Main.townNPCCanSpawn.Length - template.Type - 1);
            WorldGen.prioritizedTownNPCType = template.Type;
            var result = WorldGen.SpawnTownNPC(center, floor - 2);
            NPC resident = Main.npc.FirstOrDefault(npc => npc.active && npc.type == template.Type
                && !ReferenceEquals(npc, saved[npc.whoAmI]));
            check(resident != null && resident.townNPC && resident.friendly && !resident.homeless,
                $"native prioritized town spawn creates and houses {template.Name}: {result}");
            check(resident.ModNPC.SetNPCNameList().Contains(resident.GivenName),
                $"native prioritized town spawn assigns a localized name to {template.Name}");
            check(Math.Abs(resident.homeTileX - center) < 7 && resident.homeTileY <= floor && resident.homeTileY > floor - 7,
                $"native prioritized town spawn anchors {template.Name} inside the fixture");
            if (template is HerbSectApprentice)
            {
                AuditHousedApprenticeShop(check, ledger, resident, viewer, housing);
            }
            NPCLoader.CanTownNPCSpawn(1);
            check(!Main.townNPCCanSpawn[template.Type],
                $"native tModLoader does not queue another copy of the housed {template.Name}");
        }
        finally
        {
            viewer.Center = previousPosition;
            for (int index = 0; index < Main.maxNPCs; index++)
                if (!ReferenceEquals(Main.npc[index], saved[index]) && Main.npc[index].active && !Main.npc[index].homeless)
                    WorldGen.kickOut(index);
            saved.CopyTo(Main.npc, 0);
            savedQueue.CopyTo(Main.townNPCCanSpawn, 0);
            WorldGen.canSpawn = previousCanSpawn;
            WorldGen.prioritizedTownNPCType = previousPriority;
        }
    }

    private static void AuditHousedApprenticeShop(Action<bool, string> check, SectLedger ledger, NPC resident,
        Player viewer, string housing)
    {
        var state = viewer.GetModPlayer<XianXiaPlayer>();
        CultivationStage previousStage = state.cultivationStage;
        int previousLocal = Main.myPlayer;
        int condensation = ModContent.ItemType<QiCondensingPill>(), foundation = ModContent.ItemType<FoundationPill>();
        var shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
            .Single(entry => entry.NpcType == resident.type && entry.Name == "Shop");
        string offset = NearbySupplyGuide.RelativeLocation(viewer.Center.ToTileCoordinates(), resident.Center.ToTileCoordinates());
        try
        {
            Main.myPlayer = viewer.whoAmI;
            foreach (var (realm, target, stocksFoundation) in new[]
            {
                (CultivationStage.None, 0, false),
                (CultivationStage.QiAwakening, condensation, false),
                (CultivationStage.QiCondensation, foundation, true),
                (CultivationStage.Foundation, 0, true)
            })
            {
                state.cultivationStage = realm;
                string vendor = Lang.GetNPCNameValue(resident.type);
                string condensationDirections = ledger.GetLocalization("Guidance.ScrollShop")
                    .Format(vendor, offset, Lang.GetItemNameValue(condensation));
                string foundationDirections = ledger.GetLocalization("Guidance.ScrollShop")
                    .Format(vendor, offset, Lang.GetItemNameValue(foundation));
                string preparation = SectLedger.GetPreparation(viewer);
                check(preparation.Contains(condensationDirections, StringComparison.Ordinal) == (target == condensation)
                    && preparation.Contains(foundationDirections, StringComparison.Ordinal) == (target == foundation)
                    && !preparation.Contains(housing, StringComparison.Ordinal)
                    && !condensationDirections.Contains("Mods.XianXia.") && !foundationDirections.Contains("Mods.XianXia."),
                    $"native housed apprentice directions match the next breakthrough pill at {realm}");
                var rows = new List<Item>();
                shop.FillShop(rows, resident);
                var shelf = new Chest();
                rows.CopyTo(shelf.item, 0);
                NPCLoader.ModifyActiveShop(resident, "Shop", shelf.item);
                check(shelf.item.Count(item => item?.type == condensation) == 1
                    && shelf.item.Count(item => item?.type == foundation) == (stocksFoundation ? 1 : 0),
                    $"native housed apprentice stocks the indicated pill and respects the Foundation unlock at {realm}");
                if (target == 0)
                    continue;

                Item previousItem = viewer.inventory[0];
                try
                {
                    viewer.inventory[0] = new Item(target);
                    string carried = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(Lang.GetItemNameValue(target));
                    preparation = SectLedger.GetPreparation(viewer);
                    check(preparation.Contains(carried, StringComparison.Ordinal) && !carried.Contains("Mods.XianXia.")
                        && !preparation.Contains(condensationDirections, StringComparison.Ordinal)
                        && !preparation.Contains(foundationDirections, StringComparison.Ordinal)
                        && viewer.inventory[0].type == target && viewer.inventory[0].stack == 1,
                        $"native housed apprentice directions yield to a carried breakthrough pill at {realm}");
                }
                finally
                {
                    viewer.inventory[0] = previousItem;
                }
            }
        }
        finally
        {
            Main.myPlayer = previousLocal;
            state.cultivationStage = previousStage;
        }
    }

    private static void AuditTownHousingAssignment(Action<bool, string> check, ModNPC[] residents, int center, int floor)
    {
        int[] slots = Enumerable.Range(0, Main.maxNPCs).Where(index => !Main.npc[index].active).Take(2).ToArray();
        check(slots.Length == 2, "native housing assignment has two isolated NPC slots");
        if (slots.Length != 2)
            return;

        int residentSlot = slots[0];
        int rivalSlot = slots[1];
        NPC savedResident = Main.npc[residentSlot];
        NPC savedRival = Main.npc[rivalSlot];
        TownRoomManager savedRooms = WorldGen.TownManager;

        NPC CreateResident(ModNPC template, int slot)
        {
            var npc = new NPC();
            npc.SetDefaults(template.Type);
            npc.whoAmI = slot;
            npc.active = true;
            npc.homeless = true;
            Main.npc[slot] = npc;
            return npc;
        }

        try
        {
            WorldGen.TownManager = new TownRoomManager();
            for (int index = 0; index < residents.Length; index++)
            {
                NPC resident = CreateResident(residents[index], residentSlot);
                NPC rival = CreateResident(residents[(index + 1) % residents.Length], rivalSlot);
                WorldGen.moveRoom(center, floor - 2, residentSlot);
                check(!resident.homeless
                    && Math.Abs(resident.homeTileX - center) < 7 && resident.homeTileY <= floor
                    && resident.homeTileY > floor - 7,
                    $"native housing assignment establishes a room anchor for {resident.ModNPC.Name}: "
                    + $"homeless={resident.homeless}, home=({resident.homeTileX}, {resident.homeTileY}), floor={floor}");
                int homeX = resident.homeTileX;
                int homeY = resident.homeTileY;
                WorldGen.moveRoom(center, floor - 2, rivalSlot);
                check(rival.homeless
                    && !resident.homeless && resident.homeTileX == homeX && resident.homeTileY == homeY,
                    $"native housing assignment protects {resident.ModNPC.Name} from a second resident");
                AuditTownHousingReload(check, resident, rival.type, center, floor);
                if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_TOWN_ARCHIVES") == "1")
                {
                    string previousName = resident.GivenName;
                    resident.GivenName = resident.ModNPC.SetNPCNameList()[0];
                    rival.active = false;
                    try
                    {
                        SaveAuditWorldArchive(check, Path.Combine(Main.SavePath, "XianXia", "TownWorlds"), resident.ModNPC.Name);
                    }
                    finally
                    {
                        rival.active = true;
                        resident.GivenName = previousName;
                    }
                }
                WorldGen.kickOut(residentSlot);
                check(resident.homeless, $"native housing eviction releases {resident.ModNPC.Name}");
                WorldGen.moveRoom(center, floor - 2, rivalSlot);
                check(!rival.homeless,
                    $"native housing assignment lets {rival.ModNPC.Name} occupy the released room");
                WorldGen.kickOut(rivalSlot);
            }
        }
        finally
        {
            foreach (int slot in slots)
                if (Main.npc[slot].active && !Main.npc[slot].homeless)
                    WorldGen.kickOut(slot);
            Main.npc[residentSlot] = savedResident;
            Main.npc[rivalSlot] = savedRival;
            WorldGen.TownManager = savedRooms;
        }
    }

    private static void AuditTownHousingReload(Action<bool, string> check, NPC resident, int rivalType, int center, int floor)
    {
        const BindingFlags worldSection = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Type worldIO = typeof(Mod).Assembly.GetType("Terraria.ModLoader.IO.WorldIO", throwOnError: true);
        MethodInfo saveNpcs = worldIO.GetMethod("SaveNPCs", worldSection);
        MethodInfo loadNpcs = worldIO.GetMethod("LoadNPCs", worldSection);
        MethodInfo saveRooms = worldIO.GetMethod("SaveTownManager", worldSection);
        MethodInfo loadRooms = worldIO.GetMethod("LoadTownManager", worldSection);
        NPC[] savedNpcs = Main.npc;
        TownRoomManager savedRooms = WorldGen.TownManager;
        bool shimmered = NPC.ShimmeredTownNPCs[resident.type];
        int homeX = resident.homeTileX;
        int homeY = resident.homeTileY;
        string name = resident.ModNPC.Name;
        var savedCulture = Language.ActiveCulture;
        string savedGivenName = resident.GivenName;
        string expectedGivenName = resident.ModNPC.SetNPCNameList()[0];
        var reloadCulture = GameCulture.FromCultureName(savedCulture == GameCulture.FromCultureName(GameCulture.CultureName.Chinese)
            ? GameCulture.CultureName.English : GameCulture.CultureName.Chinese);

        var isolated = Enumerable.Range(0, savedNpcs.Length).Select(index => new NPC { whoAmI = index }).ToArray();
        try
        {
            Main.npc = (NPC[])isolated.Clone();
            Main.npc[resident.whoAmI] = resident;
            resident.GivenName = expectedGivenName;
            using var stream = new MemoryStream();
            TagIO.ToStream(new TagCompound
            {
                ["npcs"] = saveNpcs.Invoke(null, null),
                ["rooms"] = saveRooms.Invoke(null, null)
            }, stream, true);

            Main.npc = isolated;
            WorldGen.TownManager = new TownRoomManager();
            LanguageManager.Instance.SetLanguage(reloadCulture);
            stream.Position = 0;
            TagCompound sections = TagIO.FromStream(stream, true);
            loadNpcs.Invoke(null, new object[] { sections.GetList<TagCompound>("npcs") });
            loadRooms.Invoke(null, new object[] { sections.GetList<TagCompound>("rooms") });
            NPC reloaded = Main.npc.SingleOrDefault(npc => npc.active && npc.type == resident.type);
            check(reloaded != null && !ReferenceEquals(reloaded, resident) && !reloaded.homeless
                && reloaded.homeTileX == homeX && reloaded.homeTileY == homeY,
                $"native mod world NPC section restores {name} and its housing coordinates");
            check(!reloaded.ModNPC.SetNPCNameList().Contains(expectedGivenName)
                && reloaded.GivenOrTypeName == expectedGivenName,
                $"native mod world NPC section restores the stored name of {name} in a different language");
            check(WorldGen.TownManager.HasRoom(resident.type, out var home) && home.X == homeX && home.Y == homeY,
                $"native mod world housing section restores the room registration for {name}");

            NPC rival = Main.npc.First(npc => !npc.active);
            rival.SetDefaults(rivalType);
            rival.active = true;
            rival.homeless = true;
            WorldGen.moveRoom(center, floor - 2, rival.whoAmI);
            check(rival.homeless && !reloaded.homeless && reloaded.homeTileX == homeX && reloaded.homeTileY == homeY,
                $"native housing rejects a second occupant after {name} is restored");
        }
        finally
        {
            resident.GivenName = savedGivenName;
            LanguageManager.Instance.SetLanguage(savedCulture);
            Main.npc = savedNpcs;
            WorldGen.TownManager = savedRooms;
            NPC.ShimmeredTownNPCs[resident.type] = shimmered;
        }
    }

    private static void AuditReloadedTownWorld(Action<bool, string> check)
    {
        string name = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_RESIDENT");
        int center = Main.maxTilesX / 2;
        int floor = TownHousingTop + TownHousingHeight - 1;
        NPC resident = Main.npc.SingleOrDefault(npc => npc.active && npc.ModNPC is CultivationTownNPC && npc.ModNPC.Name == name);
        check(resident != null && !resident.homeless, $"fresh server restores housed {name} from the world files");
        string expectedName = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_RESIDENT_NAME");
        if (!string.IsNullOrEmpty(expectedName))
            check(resident.GivenOrTypeName == expectedName,
                $"fresh server restores the saved given name {expectedName} for {name}");
        check(Math.Abs(resident.homeTileX - center) < TownHousingWidth / 2
            && resident.homeTileY > TownHousingTop && resident.homeTileY <= floor,
            $"fresh server restores the housing anchor inside the room for {name}");
        check(WorldGen.TownManager.HasRoom(resident.type, out var home)
            && home.X == resident.homeTileX && home.Y == resident.homeTileY,
            $"fresh server restores room ownership for {name} at the NPC's anchor");
        check(WorldGen.StartRoomCheck(center, floor - 2) && WorldGen.RoomNeeds(resident.type),
            $"fresh server loads a furnished room for {name}");
        AuditReloadedTownServices(check, resident);
    }

    private static void AuditReloadedTownServices(Action<bool, string> check, NPC resident)
    {
        var before = (Main.netMode, Main.myPlayer, Main.player[0], WorldGen.prioritizedTownNPCType);
        var queue = (bool[])Main.townNPCCanSpawn.Clone();
        try
        {
            Array.Clear(Main.townNPCCanSpawn);
            NPCLoader.CanTownNPCSpawn(1);
            check(!Main.townNPCCanSpawn[resident.type], "fresh server does not queue a second copy of the reloaded resident");

            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            var visitor = new Player { whoAmI = 0, active = true, statLife = 100, Center = resident.Center };
            Main.player[0] = visitor;
            visitor.SetTalkNPC(resident.whoAmI, false);
            var provider = (CultivationTownNPC)resident.ModNPC;
            AuditTownServiceChat(provider, check);

            string shopName = null;
            provider.OnChatButtonClicked(true, ref shopName);
            var shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                .Single(candidate => candidate.FullName == $"XianXia/{provider.Name}/{shopName}");
            var rows = new List<Item>();
            shop.FillShop(rows, resident);
            check(rows.Any(item => item != null && !item.IsAir), "fresh resident opens a populated registered shop for a visiting player");
            AuditReloadedTownPurchase(check, resident, visitor, shopName, rows);

            visitor.Center = resident.Center + new Microsoft.Xna.Framework.Vector2(601, 0);
            int claims = DownedBossSystem.ClaimedCommissions.Count;
            int reputation = DownedBossSystem.SectReputation;
            string response = provider.ClaimCommissionOnServer(visitor).ToString();
            check(response == Language.GetTextValue("Mods.XianXia.NPCs.Commission.Unavailable")
                && claims == DownedBossSystem.ClaimedCommissions.Count && reputation == DownedBossSystem.SectReputation,
                "fresh resident refuses an out-of-range commission without changing world progress");
            visitor.Center = resident.Center;
            AuditReloadedTownCommission(check, provider, visitor);
        }
        finally
        {
            queue.CopyTo(Main.townNPCCanSpawn, 0);
            (Main.netMode, Main.myPlayer, Main.player[0], WorldGen.prioritizedTownNPCType) = before;
        }
    }

    private static void AuditReloadedTownCommission(Action<bool, string> check, CultivationTownNPC resident, Player visitor)
    {
        var quest = CommissionQuestFixtures().Single(entry => entry.Npc == resident.Name && entry.Prior.Length == 0);
        int TypeOf(string name) => resident.Mod.Find<ModItem>(name).Type;
        int first = TypeOf(quest.Reward1), second = TypeOf(quest.Reward2);
        bool chain = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_TOWN_FOLLOWUP") == "1";
        var next = CommissionQuestFixtures().Single(entry => entry.Prior == quest.Id);
        var claims = chain ? new[] { quest.Id, next.Id } : new[] { quest.Id };
        var bosses = chain ? new[] { quest.Boss, next.Boss } : new[] { quest.Boss };
        var expected = new List<(int Type, int Stack)> { (first, quest.Stack1), (second, quest.Stack2) };
        if (chain)
        {
            expected.Clear();
            expected.Add((first, quest.Stack1 - 1));
            expected.Add((TypeOf(next.Reward1), next.Stack1));
            expected.Add((TypeOf(next.Reward2), next.Stack2));
        }
        bool Matches(Item[] drops) => drops.Select(item => (item.type, item.stack)).Order().SequenceEqual(expected.Order());
        var world = ModContent.GetInstance<DownedBossSystem>();
        var savedWorld = new TagCompound();
        world.SaveWorldData(savedWorld);
        var items = (Item[])Main.item.Clone();
        var reuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < items.Length; i++) Main.item[i] = new Item { whoAmI = i };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);

            string restoredTotal = Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_TOWN_CLAIM_REPUTATION");
            if (!string.IsNullOrEmpty(restoredTotal))
            {
                check(int.TryParse(restoredTotal, out int restoredReputation) && DownedBossSystem.SectReputation == restoredReputation
                    && DownedBossSystem.ClaimedCommissions.SetEquals(claims)
                    && DownedBossSystem.DownedBosses.SetEquals(bosses),
                    "cold server restores the exact boss, commission receipt and reputation from the world file");
                // Inspect the original post-load item table, before the isolated replay fixture replaces its entries.
                check(!items.Any(item => item.active && expected.Any(stack => stack.Type == item.type)),
                    "loading a world does not spawn uncollected drops before the claimant requests recovery");
                resident.ClaimCommissionOnServer(visitor);
                check(!Main.item.Any(item => item.active) && DownedBossSystem.SectReputation == restoredReputation
                    && DownedBossSystem.ClaimedCommissions.SetEquals(claims),
                    "cold server does not grant rewards or reputation on replay of its saved commission");
                CommissionRecovery.Handle(visitor, resident, visitor.GetModPlayer<CommissionRewardPlayer>().WorldToken());
                check(!Main.item.Any(item => item.active), "same player slot without the saved credential cannot recover drops");
                string path = Path.Combine(Main.SavePath, "XianXia", "TownClaimInput", "Claimant.plr");
                Player claimant = Player.LoadPlayer(path, false).Player;
                if (chain)
                    check(claimant.inventory[0].type == first && claimant.inventory[0].stack == claimant.inventory[0].maxStack
                        && claimant.inventory[1].type == second && claimant.inventory[1].stack == quest.Stack2,
                        "cold character retains the one-unit top-up and the complete second reward");
                const int peer = 2;
                claimant.whoAmI = peer;
                claimant.active = true;
                claimant.Center = resident.NPC.Center;
                claimant.SetTalkNPC(resident.NPC.whoAmI, false);
                check(!claimant.GetModPlayer<CommissionRewardPlayer>().WorldToken().SequenceEqual(
                    visitor.GetModPlayer<CommissionRewardPlayer>().WorldToken()), "loaded and unrelated characters have distinct credentials");
                Array.Fill(Main.timeItemSlotCannotBeReusedFor, 10);
                string busy = AuditRecoveryClick(check, resident, claimant, expected.ToArray());
                check(!Main.item.Any(item => item.active) && busy == Language.GetTextValue("Mods.XianXia.NPCs.Commission.RecoveryBusy", expected.Count),
                    "blocked recovery preserves every pending stack and reports the exact deficit");
                Array.Clear(Main.timeItemSlotCannotBeReusedFor);
                string recovered = AuditRecoveryClick(check, resident, claimant, expected.ToArray());
                var restored = Main.item.Where(item => item.active).ToArray();
                check(Matches(restored) && restored.All(item => item.playerIndexTheItemIsReservedFor == peer)
                    && expected.All(stack => recovered.Contains($"{Lang.GetItemNameValue(stack.Type)} ×{stack.Stack}")),
                    "original credential recovers the exact remaining stacks with localized names and amounts");
                AuditRecoveryClick(check, resident, claimant);
                check(Main.item.Where(item => item.active).SequenceEqual(restored)
                    && DownedBossSystem.SectReputation == restoredReputation && DownedBossSystem.ClaimedCommissions.SetEquals(claims),
                    "replaying recovery cannot duplicate drops or reputation");
                foreach (Item collected in restored.Skip(1)) collected.active = false;
                var partial = new TagCompound();
                ModContent.GetInstance<CommissionRecovery>().SaveWorldData(partial);
                check(partial.GetList<TagCompound>("drops").Count == 1, "collected stack is omitted on the next save");
                var remaining = restored[0];
                int remainingSlot = Array.FindIndex(Main.item, item => ReferenceEquals(item, remaining));
                if (remaining.stack > 1)
                {
                    remaining.stack--;
                    var reduced = new TagCompound();
                    ModContent.GetInstance<CommissionRecovery>().SaveWorldData(reduced);
                    remaining.stack++;
                    var merged = new TagCompound();
                    ModContent.GetInstance<CommissionRecovery>().SaveWorldData(merged);
                    check(ItemIO.Load(merged.GetList<TagCompound>("drops").Single().GetCompound("reward")).stack == remaining.stack - 1,
                        "native consecutive world saves preserve the lowest observed outstanding quantity");
                }
                Main.item[remainingSlot] = remaining.Clone();
                var reused = new TagCompound();
                ModContent.GetInstance<CommissionRecovery>().SaveWorldData(reused);
                check(!reused.ContainsKey("drops"), "identical replacement in a reused slot is never recoverable");
                return;
            }

            world.LoadWorldData(new TagCompound());

            string blocked = resident.ClaimCommissionOnServer(visitor).ToString();
            check(blocked.Contains(Language.GetTextValue(CultivationBossNames.DisplayKey(quest.Boss)), StringComparison.Ordinal)
                && DownedBossSystem.ClaimedCommissions.Count == 0 && !Main.item.Any(item => item.active),
                "fresh resident names the missing prerequisite and grants no reward before the boss defeat");

            DownedBossSystem.MarkDowned(quest.Boss);
            int reputation = DownedBossSystem.SectReputation;
            var (winner, receipt) = AuditCompetingTownCommissionRequests(check, resident, visitor);
            var rewards = Main.item.Where(item => item.active).ToArray();
            string summary = CommissionRewards.Describe(new[] { (first, quest.Stack1), (second, quest.Stack2) }).ToString();
            int expectedReputation = reputation + quest.Reputation;
            check(receipt == Language.GetTextValue($"Mods.XianXia.NPCs.Commission.{resident.Name}.Claimed",
                    quest.Reputation, expectedReputation, summary, Language.GetTextValue("Mods.XianXia.NPCs.Commission.Dropped")), "fresh resident returns the localized receipt for the actual reward");
            check(DownedBossSystem.ClaimedCommissions.SetEquals(new[] { quest.Id })
                && DownedBossSystem.SectReputation == expectedReputation, "fresh resident records the commission and exact reputation gain");
            check(rewards.Length == 2 && rewards.All(item => item.playerIndexTheItemIsReservedFor == winner)
                && rewards.Any(item => item.type == first && item.stack == quest.Stack1)
                && rewards.Any(item => item.type == second && item.stack == quest.Stack2),
                "fresh resident creates exactly two reserved reward stacks with the configured quantities");

            resident.ClaimCommissionOnServer(visitor);
            check(Main.item.Where(item => item.active).SequenceEqual(rewards)
                && DownedBossSystem.SectReputation == expectedReputation && DownedBossSystem.ClaimedCommissions.SetEquals(new[] { quest.Id }),
                "fresh resident does not add any reward or reputation on repeat claim");
            if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SAVE_TOWN_CLAIM") == "1")
            {
                check(rewards.All(reward => reward.active && reward.playerIndexTheItemIsReservedFor == winner),
                    "world archive captures the claim with both reward stacks still on the ground");
                if (chain)
                {
                    var gates = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
                    try
                    {
                        Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                        DownedBossSystem.MarkDowned(next.Boss);
                        int priorTotal = DownedBossSystem.SectReputation;
                        string path = Path.Combine(Main.SavePath, "XianXia", "TownClaims", resident.Name + ".plr");
                        var claimant = Player.LoadPlayer(path, false).Player;
                        claimant.whoAmI = winner;
                        claimant.active = true;
                        claimant.Center = resident.NPC.Center;
                        claimant.SetTalkNPC(resident.NPC.whoAmI, false);
                        AuditCommissionPickupSync(check, claimant, first, second);
                        claimant.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.DaoSevering;
                        string followup = AuditRecoveryClick(check, resident, claimant);
                        var drops = Main.item.Where(item => item.active).ToArray();
                        check(DownedBossSystem.ClaimedCommissions.SetEquals(claims)
                            && DownedBossSystem.SectReputation == priorTotal + next.Reputation
                            && Matches(drops) && drops.All(item => item.playerIndexTheItemIsReservedFor == winner)
                            && followup.Contains(Lang.GetItemNameValue(TypeOf(next.Reward1))),
                            $"followup claim preserves the partially collected initial stack and grants both new stacks: {followup}, drops={drops.Length}, match={Matches(drops)}");
                        WriteCultivationPlayerFiles(claimant, path);
                    }
                    finally { (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = gates; }
                }
                var snapshot = new TagCompound();
                ModContent.GetInstance<CommissionRecovery>().SaveWorldData(snapshot);
                check(snapshot.GetList<TagCompound>("drops").Count == expected.Count, "save captures exactly the outstanding reward stacks");
                SaveAuditWorldArchive(check, Path.Combine(Main.SavePath, "XianXia", "TownClaims"), resident.Name);
            }
        }
        finally
        {
            items.CopyTo(Main.item, 0);
            reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            world.LoadWorldData(savedWorld);
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }

    private static (int Winner, string Receipt) AuditCompetingTownCommissionRequests(Action<bool, string> check,
        CultivationTownNPC resident, Player visitor)
    {
        var before = (Main.netMode, Main.myPlayer, Main.player[1], Netplay.Connection, Netplay.Clients[0], Netplay.Clients[1],
            NetMessage.buffer[0].broadcast, NetMessage.buffer[1].broadcast, Main.npcChatText);
        var replies = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
        var outgoing = new AuditOutputSocket(true);
        using var header = resident.Mod.GetPacket();
        int offset = (int)header.BaseStream.Position;
        byte kind = ((MemoryStream)header.BaseStream).ToArray()[2];
        bool IsReply(byte[] packet) => packet.Length > offset && packet[2] == kind && packet[offset] == 2;
        try
        {
            var other = new Player { whoAmI = 1, active = true, statLife = 100, Center = visitor.Center };
            Main.player[1] = other;
            other.SetTalkNPC(resident.NPC.whoAmI, false);
            var requests = new byte[2][];
            Netplay.Connection = new RemoteServer { Socket = outgoing };
            Main.netMode = NetmodeID.MultiplayerClient;
            for (int peer = 0; peer < 2; peer++)
            {
                Netplay.Clients[peer] = new RemoteClient { Id = peer, State = 10, IsActive = true, Socket = replies[peer] };
                NetMessage.buffer[peer].broadcast = true;
                Main.myPlayer = peer;
                outgoing.Sent.Clear();
                string shop = null;
                resident.OnChatButtonClicked(false, ref shop);
                requests[peer] = outgoing.Sent.Single()[offset..];
                check(requests[peer].Length == 40 && requests[peer][0] == CommissionRequests.BoundClaim && requests[peer][39] == resident.CommissionContact
                    && BitConverter.ToInt16(requests[peer], 1) == resident.NPC.whoAmI,
                    "both visitors address the cold-reloaded NPC through the actual commission button");
            }

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            int winner = Language.ActiveCulture == GameCulture.FromCultureName(GameCulture.CultureName.Chinese) ? 1 : 0;
            int otherPeer = 1 - winner;
            check(!requests[0][7..39].SequenceEqual(requests[1][7..39]), "different characters send distinct recovery credentials");
            if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SAVE_TOWN_CLAIM") == "1")
            {
                string folder = Path.Combine(Main.SavePath, "XianXia", "TownClaims");
                Directory.CreateDirectory(folder);
                WriteCultivationPlayerFiles(Main.player[winner], Path.Combine(folder, resident.Name + ".plr"));
                check(requests[winner][7..39].SequenceEqual(Main.player[winner].GetModPlayer<CommissionRewardPlayer>().WorldToken()),
                    "native winning packet uses the archived character's world credential");
            }
            using (var first = new BinaryReader(new MemoryStream(requests[winner]))) resident.Mod.HandlePacket(first, winner);
            check(replies[winner].Sent.Count(IsReply) == 1 && !replies[otherPeer].Sent.Any(IsReply),
                "winning commission response is addressed only to its requester");
            var awarded = Main.item.Where(item => item.active)
                .Select(item => (item.whoAmI, item.type, item.stack, item.playerIndexTheItemIsReservedFor)).ToArray();
            var waitingPlayer = Main.player[otherPeer];
            waitingPlayer.active = false;
            try
            {
                using var disconnected = new BinaryReader(new MemoryStream(requests[otherPeer]));
                resident.Mod.HandlePacket(disconnected, otherPeer);
                check(!replies[otherPeer].Sent.Any(IsReply), "pending commission request from an inactive visitor receives no server response");
            }
            finally { waitingPlayer.active = true; }
            using (var second = new BinaryReader(new MemoryStream(requests[otherPeer]))) resident.Mod.HandlePacket(second, otherPeer);
            check(replies[winner].Sent.Count(IsReply) == 1 && replies[otherPeer].Sent.Count(IsReply) == 1
                && Main.item.Where(item => item.active)
                    .Select(item => (item.whoAmI, item.type, item.stack, item.playerIndexTheItemIsReservedFor)).SequenceEqual(awarded),
                "second pending commission receives private feedback without new drops or changed reservations");

            string ReadReceipt(int peer)
            {
                using var reader = new BinaryReader(new MemoryStream(replies[peer].Sent.Single(IsReply)[offset..]));
                check(reader.ReadByte() == 2 && reader.ReadInt16() == resident.NPC.whoAmI
                    && reader.ReadUInt32() == BitConverter.ToUInt32(requests[peer], 3),
                    "native receipt matches the request ID of the addressed visitor");
                return NetworkText.Deserialize(reader).ToString();
            }
            string receipt = ReadReceipt(winner);
            check(ReadReceipt(otherPeer) == Language.GetTextValue("Mods.XianXia.NPCs.Commission.AlreadyClaimed"),
                "second visitor receives the already claimed receipt for the original commission");
            const string conversationText = "New visit";
            var original = Main.player[winner];
            try
            {
                var replacement = new Player { whoAmI = winner, active = true, statLife = 100, Center = original.Center };
                Main.player[winner] = replacement;
                using (var stale = new BinaryReader(new MemoryStream(requests[winner]))) resident.Mod.HandlePacket(stale, winner);
                check(replies[winner].Sent.Count(IsReply) == 1,
                    "old visitor request is ignored when the replacement slot has no open conversation");

                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = winner;
                replacement.SetTalkNPC(resident.NPC.whoAmI, false);
                Main.npcChatText = conversationText;
                using var late = new BinaryReader(new MemoryStream(replies[winner].Sent.Single(IsReply)[offset..]));
                resident.Mod.HandlePacket(late, 256);
                check(Main.npcChatText == conversationText,
                    "old commission reply cannot overwrite the replacement visitor's new conversation with the same resident");
            }
            finally { Main.player[winner] = original; }
            return (winner, receipt);
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.player[1], Netplay.Connection, Netplay.Clients[0], Netplay.Clients[1],
                NetMessage.buffer[0].broadcast, NetMessage.buffer[1].broadcast, Main.npcChatText) = before;
        }
    }

    private static void AuditCommissionPickupSync(Action<bool, string> check, Player claimant, int first, int second)
    {
        int peer = claimant.whoAmI;
        var before = (Main.netMode, Main.myPlayer, Main.player[peer], Netplay.Connection, Netplay.Clients[peer],
            NetMessage.buffer[peer].broadcast, Main.showItemText);
        var server = (Item[])Main.item.Clone();
        int a = Array.FindIndex(server, item => item.active && item.type == first);
        int b = Array.FindIndex(server, item => item.active && item.type == second);
        int left = server[a].stack - 1, taken = server[b].stack;
        var inbound = new AuditOutputSocket(true);
        var outbound = new AuditOutputSocket(true);
        var grab = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Decode(byte[] packet, int sender)
        {
            byte[] payload = packet[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = sender, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            check(kind == packet[2], "native commission pickup decodes the original item update");
        }
        try
        {
            Main.showItemText = false;
            Main.player[peer] = claimant;
            Netplay.Clients[peer] = new RemoteClient { Id = peer, State = 10, IsActive = true, Socket = inbound };
            NetMessage.buffer[peer].broadcast = true;
            void CheckGroundIsolation(string side)
            {
                Item ordinary = new Item(first);
                check(!ItemLoader.CanStackInWorld(Main.item[a], ordinary)
                    && !ItemLoader.CanStackInWorld(ordinary, Main.item[a])
                    && ItemLoader.CanStackInWorld(ordinary, new Item(first))
                    && ItemLoader.CanStack(ordinary, Main.item[a]),
                    $"native {side} isolates both commission merge directions but allows inventory stacking");
            }
            CheckGroundIsolation("server");
            foreach (int slot in new[] { a, b })
            {
                NetMessage.SendData(MessageID.SyncItem, peer, number: slot);
                NetMessage.SendData(MessageID.ItemOwner, peer, number: slot);
                Main.item[slot] = new Item { whoAmI = slot };
            }
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Netplay.Connection = new RemoteServer { Socket = outbound };
            foreach (var packet in inbound.Sent.Where(p => p[2] is MessageID.SyncItem or MessageID.ItemOwner))
                Decode(packet, 256);
            CheckGroundIsolation("decoded owner");
            Item detached = Main.item[a].Clone();
            check(ItemLoader.CanStackInWorld(detached, new Item(first))
                && ItemLoader.CanStackInWorld(new Item(first), detached)
                && !ItemLoader.CanStackInWorld(Main.item[a], detached),
                "a detached clone can merge without clearing protection on the original reward");
            for (int i = 0; i < 58; i++) claimant.inventory[i] = new Item(ItemID.DirtBlock, 9999);
            claimant.inventory[0] = new Item(first);
            claimant.inventory[0].stack = claimant.inventory[0].maxStack - 1;
            foreach (int slot in new[] { a, b })
            {
                Main.item[slot].position = claimant.position;
                Main.item[slot].noGrabDelay = 0;
            }
            grab.Invoke(claimant, new object[] { peer });
            check(claimant.inventory[0].stack == claimant.inventory[0].maxStack && Main.item[a].stack == left
                && Main.item[b].stack == taken, "one free unit in an existing stack admits only one commission item");
            Main.item[a].noGrabDelay = 60;
            claimant.inventory[1].TurnToAir();
            grab.Invoke(claimant, new object[] { peer });
            check(claimant.inventory[1].type == second && claimant.inventory[1].stack == taken && !Main.item[b].active,
                "freeing a separate slot picks up the complete second reward");
            check(ItemLoader.CanStackInWorld(claimant.inventory[1].Clone(), new Item(second))
                && !ItemLoader.CanStackInWorld(Main.item[a], new Item(first)),
                "a re-dropped inventory copy can merge while the partially collected reward stays isolated");
            var updates = outbound.Sent.Where(p => p[2] == MessageID.SyncItem).ToArray();
            string trace = string.Join(",", updates.Select(p => $"{BitConverter.ToInt16(p, 3)}:{BitConverter.ToInt16(p, 21)}"));
            check(updates.Any(p => BitConverter.ToInt16(p, 3) == a) && updates.Any(p => BitConverter.ToInt16(p, 3) == b),
                $"native pickup sends updates for both reward slots: {trace}");
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            server.CopyTo(Main.item, 0);
            var recovery = ModContent.GetInstance<CommissionRecovery>();
            Main.item[a].timeSinceTheItemHasBeenReservedForSomeone = 23;
            foreach (var packet in updates) Decode(packet, peer);
            inbound.Sent.Clear();
            recovery.PreUpdateItems();
            recovery.PreUpdateItems();
            check(Main.item[a].timeSinceTheItemHasBeenReservedForSomeone == 23
                && inbound.Sent.Count(p => p[2] == MessageID.ItemOwner && BitConverter.ToInt16(p, 3) == a && p[5] == peer) == 1,
                "partial sync restores only the previous reservation age and sends one ownership correction");
            check(ReferenceEquals(Main.item[a], server[a]) && Main.item[a].playerIndexTheItemIsReservedFor == peer,
                $"partial sync preserves original stack identity and ownership: same={ReferenceEquals(Main.item[a], server[a])}, owner={Main.item[a].playerIndexTheItemIsReservedFor}, peer={peer}");
            check(Main.item[a].active && Main.item[a].type == first && Main.item[a].stack == left && !Main.item[b].active,
                $"server applies the client's actual partial stack and full removal: {trace}, left={Main.item[a].stack}, active={Main.item[b].active}");
            CheckGroundIsolation("server after partial sync");
            // Simulate an unrelated unit merging after the real partial pickup was acknowledged.
            Main.item[a].stack++;
            try
            {
                recovery.PreUpdateItems();
                var mergedSnapshot = new TagCompound();
                recovery.SaveWorldData(mergedSnapshot);
                var recorded = mergedSnapshot.GetList<TagCompound>("drops")
                    .Select(entry => ItemIO.Load(entry.GetCompound("reward"))).Single(item => item.type == first);
                check(recorded.stack == left && Main.item[a].stack == left + 1,
                    "native partial pickup followed by a merge cannot refill the saved commission balance");
            }
            finally { Main.item[a].stack = left; }
            byte[] partial = updates.First(p => BitConverter.ToInt16(p, 3) == a);
            foreach (bool replace in new[] { false, true })
            {
                Decode(partial, peer);
                if (replace) Main.player[peer] = new Player { whoAmI = peer, active = true };
                else claimant.active = false;
                recovery.PreUpdateItems();
                check(Main.item[a].playerIndexTheItemIsReservedFor == Main.maxPlayers,
                    "a disconnected claimant or a replacement in the same slot cannot inherit a pending correction");
                Main.player[peer] = claimant;
                claimant.active = true;
                Main.item[a].playerIndexTheItemIsReservedFor = peer;
            }
        }
        finally
        {
            if (Main.netMode == NetmodeID.MultiplayerClient) server.CopyTo(Main.item, 0);
            (Main.netMode, Main.myPlayer, Main.player[peer], Netplay.Connection, Netplay.Clients[peer],
                NetMessage.buffer[peer].broadcast, Main.showItemText) = before;
        }
    }

    private static string AuditRecoveryClick(Action<bool, string> check, CultivationTownNPC resident, Player claimant,
        params (int Type, int Stack)[] pending)
    {
        int peer = claimant.whoAmI;
        var before = (Main.netMode, Main.myPlayer, Main.player[peer], Netplay.Connection, Netplay.Clients[peer],
            NetMessage.buffer[peer].broadcast, Main.npcChatText);
        using var header = resident.Mod.GetPacket();
        int offset = (int)header.BaseStream.Position;
        byte kind = ((MemoryStream)header.BaseStream).ToArray()[2];
        var outbound = new AuditOutputSocket(true);
        var inbound = new AuditOutputSocket(true);
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Main.player[peer] = claimant;
            Netplay.Connection = new RemoteServer { Socket = outbound };
            claimant.SetTalkNPC(-1, false);
            claimant.SetTalkNPC(resident.NPC.whoAmI, false);
            claimant.SetTalkNPC(resident.NPC.whoAmI, false);
            byte[] query = outbound.Sent.Single(p => p.Length > offset && p[2] == kind && p[offset] == CommissionRequests.BoundPreview)[offset..];
            check(query.Length == 40 && query[39] == resident.CommissionContact,
                "native recovery preview identifies the intended resident without a claim phase");
            outbound.Sent.Clear();
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Netplay.Clients[peer] = new RemoteClient { Id = peer, State = 10, IsActive = true, Socket = inbound };
            NetMessage.buffer[peer].broadcast = true;
            int reputation = DownedBossSystem.SectReputation;
            int drops = Main.item.Count(item => item.active);
            foreach (byte target in new[] { (byte)(resident.CommissionContact % 5 + 1),
                (byte)(resident.CommissionContact | CommissionRequests.FollowupFlag) })
            {
                byte[] mismatched = (byte[])query.Clone();
                mismatched[39] = target;
                using var invalid = new BinaryReader(new MemoryStream(mismatched));
                resident.Mod.HandlePacket(invalid, peer);
                check(inbound.Sent.Count == 0 && DownedBossSystem.SectReputation == reputation
                    && Main.item.Count(item => item.active) == drops,
                    "native recovery preview rejects other contacts and claim flags before accepting the original ID");
            }
            using (var preview = new BinaryReader(new MemoryStream(query))) resident.Mod.HandlePacket(preview, peer);
            check(inbound.Sent.Count == (pending.Length == 0 ? 0 : 1) && DownedBossSystem.SectReputation == reputation
                && Main.item.Count(item => item.active) == drops, "opening chat previews only outstanding stacks without issuing rewards");
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Main.npcChatText = "Original dialogue";
            if (pending.Length > 0)
            {
                byte[] hint = inbound.Sent.Single()[offset..];
                byte[] wrongKind = (byte[])hint.Clone();
                wrongKind[0] = 2;
                using (var receipt = new BinaryReader(new MemoryStream(wrongKind))) resident.Mod.HandlePacket(receipt, 256);
                check(Main.npcChatText == "Original dialogue", "native claim reply cannot replace a pending recovery preview");
                using var previewReply = new BinaryReader(new MemoryStream(hint));
                resident.Mod.HandlePacket(previewReply, 256);
                check(hint[0] == 20 && Main.npcChatText.EndsWith("Original dialogue")
                    && Main.npcChatText.Contains(Language.GetTextValue("Mods.XianXia.NPCs.Commission.Button"))
                    && pending.All(stack => Main.npcChatText.Contains($"{Lang.GetItemNameValue(stack.Type)} ×{stack.Stack}")),
                    "private recovery hint shows the actual localized stacks and button while retaining resident dialogue");
            }
            inbound.Sent.Clear();
            string shop = null;
            resident.OnChatButtonClicked(false, ref shop);
            byte[] request = outbound.Sent.Single()[offset..];
            check(request.Length == 40 && request[0] == CommissionRequests.BoundClaim && request[39] == (resident.CommissionContact | CommissionRequests.FollowupFlag), "reloaded claimant sends a credentialed request from a different slot");

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Netplay.Clients[peer] = new RemoteClient { Id = peer, State = 10, IsActive = true, Socket = inbound };
            NetMessage.buffer[peer].broadcast = true;
            using var reader = new BinaryReader(new MemoryStream(request));
            resident.Mod.HandlePacket(reader, peer);
            byte[] packet = inbound.Sent.Single(p => p.Length > offset && p[2] == kind && p[offset] == 2);
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Main.npcChatText = "";
            using var reply = new BinaryReader(new MemoryStream(packet[offset..]));
            resident.Mod.HandlePacket(reply, 256);
            check(Main.npcChatText.Length > 0 && !Main.npcChatText.Contains("Mods.XianXia."),
                "the actual correlated reply updates the reloaded claimant's conversation");
            return Main.npcChatText;
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.player[peer], Netplay.Connection, Netplay.Clients[peer],
                NetMessage.buffer[peer].broadcast, Main.npcChatText) = before;
        }
    }

    private static void AuditReloadedTownPurchase(Action<bool, string> check, NPC resident, Player visitor, string shopName, List<Item> rows)
    {
        var before = (Main.npcShop, Main.oldNPCShop, Main.instance.shop, Main.shopSellbackHelper,
            Main.mouseItem, Main.mouseLeft, Main.mouseLeftRelease, Main.stackSplit);
        var activeItems = Main.item.Where(item => item.active).ToHashSet();
        try
        {
            var chest = new Chest();
            rows.CopyTo(chest.item, 0);
            NPCLoader.ModifyActiveShop(resident, shopName, chest.item);
            Main.instance.shop = before.shop == null ? new Chest[100] : (Chest[])before.shop.Clone();
            Main.instance.shop[1] = chest;
            Main.SetNPCShopIndex(1);
            Main.shopSellbackHelper = new ItemShopSellbackHelper();
            visitor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1.0 };
            int index = Array.FindIndex(chest.item, item => item is { IsAir: false, shopCustomPrice: not 0 } && item.value > 0);
            check(index >= 0, "fresh resident has a purchasable stock row after shop callbacks");
            Item offer = chest.item[index];
            visitor.GetItemExpectedPrice(offer, out _, out long quote);
            check(quote > 0, "fresh resident quotes a positive price for its stock");
            foreach (bool funded in new[] { false, true })
            {
                long wallet = funded ? quote : quote - 1;
                SetAuditCoinWallet(visitor, wallet);
                Main.mouseItem = new Item();
                Main.mouseLeft = Main.mouseLeftRelease = true;
                Main.stackSplit = 0;
                ItemSlot.LeftClick(chest.item, ItemSlot.Context.ShopItem, index);
                check(funded ? Main.mouseItem.type == offer.type && Main.mouseItem.stack == 1 : Main.mouseItem.IsAir,
                    "fresh resident delivers exactly one shop item only when the visitor can pay");
                check(CountAuditCoins(visitor) == (funded ? 0 : wallet), "fresh resident purchase charges exactly the quoted price or leaves coins untouched");
            }
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(visitor.inventory, ItemSlot.Context.InventoryItem, 0);
            check(Main.mouseItem.IsAir && visitor.inventory[0].type == offer.type && visitor.inventory[0].stack == 1
                && Main.item.Where(item => item.active).ToHashSet().SetEquals(activeItems),
                "fresh resident purchase transfers one item to the backpack without a second delivery in the world");
        }
        finally
        {
            Main.SetNPCShopIndex(before.npcShop);
            (_, Main.oldNPCShop, Main.instance.shop, Main.shopSellbackHelper,
                Main.mouseItem, Main.mouseLeft, Main.mouseLeftRelease, Main.stackSplit) = before;
        }
    }
}
