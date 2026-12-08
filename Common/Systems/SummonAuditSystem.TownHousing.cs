using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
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
        const int width = 14;
        const int height = 8;
        int left = Main.maxTilesX / 2 - width / 2;
        const int top = 80;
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
                cultivation.cultivationStage = stage > CultivationStage.None ? stage - 1 : CultivationStage.None;
                check(!npc.CanTownNPCSpawn(0), $"native town eligibility starts locked for {npc.Name}");
                if (stage > CultivationStage.None)
                {
                    cultivation.cultivationStage = stage;
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility at exact realm for {npc.Name}");
                    cultivation.cultivationStage = CultivationStage.None;
                }
                if (item != ItemID.None)
                {
                    player.inventory[0].SetDefaults(item);
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility from carried item for {npc.Name}");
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
                    check(npc.CanTownNPCSpawn(0), $"native town eligibility from shared boss progress for {npc.Name}");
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
        }
    }
}
