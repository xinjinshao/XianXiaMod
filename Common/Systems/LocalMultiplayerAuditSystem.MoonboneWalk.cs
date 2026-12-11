using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Content.Items.Materials;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private void CheckMoonboneWalk(bool server)
    {
        bool courtChest = File.Exists(Path.Combine(Main.SavePath, "heaven-court-chest.enabled"));
        bool thunderChest = File.Exists(Path.Combine(Main.SavePath, "thunder-shrine-chest.enabled"));
        bool shallowChest = File.Exists(Path.Combine(Main.SavePath, "shallow-chamber-chest.enabled"));
        bool greenwoodChest = File.Exists(Path.Combine(Main.SavePath, "greenwood-garden-chest.enabled"));
        bool sectChest = File.Exists(Path.Combine(Main.SavePath, "sect-ruin-chest.enabled"));
        bool furnaceChest = File.Exists(Path.Combine(Main.SavePath, "furnace-workshop-chest.enabled"));
        if (furnaceChest || sectChest || greenwoodChest || courtChest || thunderChest || shallowChest
            || File.Exists(Path.Combine(Main.SavePath, "moonbone-chest.enabled")))
        {
            CheckCaveChest(server, furnaceChest ? ChestSite.FurnaceWorkshop
                : sectChest ? ChestSite.SectRuin : greenwoodChest ? ChestSite.GreenwoodGarden
                : shallowChest ? ChestSite.ShallowChamber : thunderChest ? ChestSite.ThunderShrine
                : courtChest ? ChestSite.HeavenCourt : ChestSite.Moonbone);
            return;
        }
        bool court = File.Exists(Path.Combine(Main.SavePath, "heaven-court-walk.enabled"));
        string structure = court ? "heaven court" : "moonbone";
        string marker = Path.Combine(Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName, "cave-walk-target.txt");
        if (server)
        {
            var connectors = court ? ModContent.GetInstance<FallenHeavenCourtSystem>().Connectors
                : ModContent.GetInstance<MoonboneTerraceSystem>().Connectors;
            int courtNumber = 1;
            if (court && (!int.TryParse(File.ReadAllText(Path.Combine(Main.SavePath, "heaven-court-walk.enabled")), out courtNumber)
                || courtNumber < 1 || courtNumber > connectors.Count))
            { FailWipe("requested connected heaven court is missing"); return; }
            var entry = court
                ? connectors.OrderBy(pair => pair.Key.X).ThenBy(pair => pair.Key.Y).ElementAt(courtNumber - 1)
                : connectors.FirstOrDefault();
            if (entry.Value.Width == 0) { FailWipe($"{structure} connector registry missing on server"); return; }
            var (area, path) = (entry.Key, entry.Value);
            bool left = path.Right == area.Left;
            int sign = left ? 1 : -1;
            int entryX = (left ? path.Left : path.Right) * 16 - sign * 10;
            int landingX = (left ? area.Left + 3 : area.Right - 3) * 16;
            File.WriteAllText(marker + ".tmp", $"{entryX},{landingX},{(path.Bottom - 1) * 16}");
            File.Move(marker + ".tmp", marker, true);
            if (court) Report($"Loopback heaven court selected={courtNumber} at={area.X},{area.Y}");
            Report($"Loopback {structure} route distance={System.Math.Abs(landingX - entryX)}");
            role = null;
            return;
        }

        var player = Main.LocalPlayer;
        if (!player.active || player.dead || !File.Exists(marker)) return;
        var fields = File.ReadAllText(marker).Split(',');
        if (fields.Length != 3 || !int.TryParse(fields[0], out int start)
            || !int.TryParse(fields[1], out int target) || !int.TryParse(fields[2], out int floor)) return;
        if (!bossReady)
        {
            player.position = new Vector2(start - player.width / 2f, floor - player.height);
            player.velocity = Vector2.Zero;
            if (Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y != 0f)
                bossReady = true;
            else if (++wormTicks > 240) FailWipe($"{structure} entrance tiles did not finish loading");
            if (!bossReady) return;
            wormTicks = 0;
        }
        ++wormTicks;
        player.immune = true;
        player.immuneTime = 2;
        player.fallStart = (int)(player.position.Y / 16);
        if (System.Math.Abs(player.Bottom.Y - floor) > 6 || wormTicks > 240)
        { FailWipe($"{structure} walk left the floor or stopped: {player.Center} returning={matched}"); return; }

        int inward = target > start ? 1 : -1;
        int origin = matched ? target : start;
        int direction = matched ? -inward : inward;
        int distance = (int)((player.Center.X - origin) * direction);
        if (distance >= System.Math.Abs(target - start))
        {
            Report($"Loopback {structure} walk {role} leg={(matched ? "out" : "in")} distance={distance} ticks={wormTicks}");
            if (matched)
            {
                player.velocity.X = 0;
                role = null;
                return;
            }
            matched = true;
            wormTicks = 0;
            direction = -inward;
        }
        // The regular Terraria update moves the player and resolves collisions.
        player.velocity.X = direction * 2.5f;
    }

    private static readonly (int Type, int Stack)[] MoonboneChestSupplies =
        [(ItemID.RecallPotion, 2), (ItemID.Glowstick, 12), (ItemID.Rope, 30)];

    private static readonly (int Type, int Stack)[] CourtChestSupplies =
        [(ItemID.HunterPotion, 2), (ItemID.Torch, 20), (ItemID.RecallPotion, 2)];

    private static readonly (int Type, int Stack)[] ThunderChestSupplies =
        [(ItemID.FeatherfallPotion, 2), (ItemID.RecallPotion, 2), (ItemID.Rope, 30)];

    private static readonly (int Type, int Stack)[] ShallowChestSupplies =
        [(ItemID.Torch, 12), (ItemID.Rope, 25), (ItemID.MiningPotion, 1)];

    private static readonly (int Type, int Stack)[] GreenwoodChestSupplies =
        [(ItemID.BottledWater, 2), (ItemID.Daybloom, 2), (ItemID.Mushroom, 2)];

    private static readonly (int Type, int Stack)[] FurnaceChestSupplies =
        [(ItemID.IronOre, 9), (ItemID.Wood, 10), (ItemID.RecallPotion, 1)];

    private enum ChestSite { Moonbone, HeavenCourt, ThunderShrine, ShallowChamber, GreenwoodGarden, SectRuin, FurnaceWorkshop }

    private static System.Collections.Generic.IEnumerable<(int X, int Y, int Start, int Stop)> ChestSites(
        ChestSite site, bool lootedMine, bool rightEntrance)
    {
        if (site is ChestSite.SectRuin or ChestSite.FurnaceWorkshop)
        {
            bool furnace = site == ChestSite.FurnaceWorkshop;
            var rooms = furnace ? ModContent.GetInstance<FurnaceWorkshopSystem>().Workshops
                : ModContent.GetInstance<SectRuinHallSystem>().Halls;
            var paths = furnace ? ModContent.GetInstance<FurnaceWorkshopPathSystem>().Paths
                : ModContent.GetInstance<SectRuinPathSystem>().Paths;
            int roomChestOffset = furnace ? FurnaceWorkshopSystem.SupplyChestOffset : SectRuinHallSystem.SupplyChestOffset;
            foreach (var room in rooms)
            foreach (var path in paths)
            {
                if (!WorldGenerationAccess.HasCavityToCenterClearance(path, room, requireFooting: true)) continue;
                bool left = path.Right == room.Left;
                int x = room.Left + roomChestOffset;
                yield return (x, path.Bottom - 3, left ? path.Left * 16 - 10 : path.Right * 16 + 10,
                    (x + (left ? -2 : 3)) * 16);
            }
            yield break;
        }
        if (site == ChestSite.GreenwoodGarden)
        {
            foreach (var garden in ModContent.GetInstance<GreenwoodGardenSystem>().Gardens)
            {
                if (!GreenwoodGardenSystem.HasLevelApproach(garden, left: !rightEntrance)) continue;
                if (rightEntrance ? !GreenwoodGardenSystem.CanWalkToShelter(garden, left: false)
                    : !GreenwoodGardenSystem.HasClearEntranceSweep(garden, left: true)) continue;
                int x = garden.Left + GreenwoodGardenSystem.SupplyChestOffset;
                yield return (x, garden.Bottom - GreenwoodGardenSystem.SoilDepth - 2,
                    (rightEntrance ? garden.Right + 1 : garden.Left - 1) * 16,
                    (x + (rightEntrance ? 3 : -2)) * 16);
            }
            yield break;
        }
        if (site == ChestSite.ShallowChamber)
        {
            var system = ModContent.GetInstance<ShallowSpiritChamberSystem>();
            foreach (var chamber in system.Chambers)
            {
                if (!lootedMine && !ShallowSpiritChamberSystem.OreSeamIntact(chamber)) continue;
                system.Spans.TryGetValue(chamber, out int span);
                int x = chamber.Left + ShallowSpiritChamberSystem.SupplyChestOffset;
                int y = chamber.Top + ShallowSpiritChamberSystem.FloorRow - 2;
                if (lootedMine)
                {
                    if (ShallowMineIsSpent(x, y)) yield return (x, y, 0, 0);
                    continue;
                }
                foreach (bool left in new[] { true, false })
                {
                    if (!system.CanWalkFromCave(chamber, left)) continue;
                    int edge = left ? chamber.Left + System.Math.Min(0, span) : chamber.Right + System.Math.Max(0, span);
                    yield return (x, y, edge * 16 + (left ? -10 : 10), (x + (left ? -2 : 3)) * 16);
                }
            }
            yield break;
        }
        if (site == ChestSite.ThunderShrine)
        {
            foreach (var shrine in ModContent.GetInstance<ThunderCloudShrineSystem>().Shrines)
            {
                if (!ThunderCloudShrineSystem.StoneIntact(shrine)) continue;
                int x = shrine.Left + ThunderCloudShrineSystem.SupplyChestOffset;
                // Approach from the clear floor between the stone and the chest when possible.
                int landing = shrine.Left + 29;
                while (landing >= shrine.Left + 27 && !ThunderCloudShrineSystem.HasExteriorLandingClearance(shrine, landing))
                    landing--;
                int stop = x - 2;
                if (landing < shrine.Left + 27)
                {
                    stop = x + 3;
                    landing = stop + 3;
                    while (landing < shrine.Right - 1 && !ThunderCloudShrineSystem.HasExteriorLandingClearance(shrine, landing))
                        landing++;
                    if (landing >= shrine.Right - 1) continue;
                }
                yield return (x, shrine.Bottom - ThunderCloudShrineSystem.FloorDepth - 2,
                    landing * 16 + 8, stop * 16);
            }
            yield break;
        }
        bool court = site == ChestSite.HeavenCourt;
        var connectors = court ? ModContent.GetInstance<FallenHeavenCourtSystem>().Connectors
            : ModContent.GetInstance<MoonboneTerraceSystem>().Connectors;
        int chestOffset = court ? FallenHeavenCourtSystem.SupplyChestOffset : MoonboneTerraceSystem.SupplyChestOffset;
        foreach (var (area, path) in connectors)
        {
            int x = area.Left + chestOffset;
            bool left = path.Right == area.Left;
            yield return (x, path.Bottom - 3, left ? path.Left * 16 - 10 : path.Right * 16 + 10,
                (x + (left ? -2 : 3)) * 16);
        }
    }

    private void CheckCaveChest(bool server, ChestSite site)
    {
        var (structure, supplies) = site switch
        {
            ChestSite.FurnaceWorkshop => ("Furnace workshop", FurnaceChestSupplies),
            ChestSite.SectRuin => ("Sect ruin", null),
            ChestSite.GreenwoodGarden => ("Greenwood garden", GreenwoodChestSupplies),
            ChestSite.ShallowChamber => ("Shallow chamber", ShallowChestSupplies),
            ChestSite.ThunderShrine => ("Thunder shrine", ThunderChestSupplies),
            ChestSite.HeavenCourt => ("Heaven court", CourtChestSupplies),
            _ => ("Moonbone", MoonboneChestSupplies)
        };
        string log = $"Loopback {structure} chest";
        string root = Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName;
        string target = Path.Combine(root, "moonbone-chest.txt");
        bool reload = File.Exists(Path.Combine(root, "server", "moonbone-reload.enabled"));
        bool mine = site == ChestSite.ShallowChamber && File.Exists(Path.Combine(Main.SavePath, "shallow-chamber-mine.enabled"));
        bool contend = mine && File.Exists(Path.Combine(Main.SavePath, "shallow-mine-contend.enabled"));
        string miningInventory = Path.Combine(root, contend ? $"shallow-mining-{role}.txt" : "shallow-mining-inventory.txt");
        bool rightEntrance = (site == ChestSite.ShallowChamber && File.Exists(Path.Combine(Main.SavePath, "shallow-chamber-right.enabled")))
            || (site == ChestSite.GreenwoodGarden && File.Exists(Path.Combine(Main.SavePath, "greenwood-garden-right.enabled")));
        bool walkToChest = !reload && (site != ChestSite.Moonbone || File.Exists(Path.Combine(Main.SavePath, "moonbone-chest-walk.enabled")));
        bool smelt = site == ChestSite.FurnaceWorkshop && File.Exists(Path.Combine(Main.SavePath, "furnace-workshop-smelt.enabled"));
        bool smith = smelt && File.Exists(Path.Combine(Main.SavePath, "furnace-workshop-chain.enabled"));
        bool saveSectSupplies = site == ChestSite.SectRuin && File.Exists(Path.Combine(Main.SavePath, "sect-ruin-stock.enabled"));
        string approach = Path.Combine(root, "moonbone-chest-approach.txt");
        bool released = File.Exists(Path.Combine(root, "moonbone-release.enabled"));
        if (server)
        {
            if (reload)
            {
                string savedTarget = File.ReadAllText(target);
                foreach (var (x, y, _, _) in ChestSites(site, lootedMine: mine, rightEntrance))
                {
                    if (savedTarget != $"{x},{y}") continue;
                    int index = Chest.FindChest(x, y);
                    if (index >= 0 && Main.chest[index].item.All(item => item.IsAir))
                    {
                        Report($"{log} server reloaded empty");
                        if (mine) Report($"{log} server reloaded mined cell");
                        role = null;
                        return;
                    }
                }
                FailWipe($"looted {structure} chest missing or stocked after restart");
                return;
            }
            if (!bossReady)
            {
                var sites = ChestSites(site, lootedMine: false, rightEntrance);
                string selection = Path.Combine(Main.SavePath, "furnace-workshop-index.txt");
                if (site == ChestSite.FurnaceWorkshop && File.Exists(selection))
                {
                    if (!int.TryParse(File.ReadAllText(selection), out int number) || number < 1)
                    { FailWipe("invalid Furnace workshop index"); return; }
                    sites = sites.OrderBy(candidate => candidate.X).ThenBy(candidate => candidate.Y).Skip(number - 1).Take(1);
                    Report($"{log} server selected workshop={number}");
                }
                foreach (var (x, y, start, stop) in sites)
                {
                    if (rightEntrance && start <= stop) continue;
                    int index = Chest.FindChest(x, y);
                    if (index < 0) continue;
                    Chest candidate = Main.chest[index];
                    if (site == ChestSite.SectRuin)
                    {
                        var rolled = SectRuinChestSupplies(candidate);
                        if (rolled == null) continue;
                        Report($"{log} server bundle={string.Join('/', rolled.Select(supply => supply.Stack))}");
                    }
                    else if (!ChestHasSupplies(candidate, supplies)) continue;
                    if (mine && (!HasShallowOre(x - 6, y + 2) || !HasShallowOre(x - 2, y + 2))) continue;
                    moonboneChestIndex = index;
                    if (walkToChest)
                    {
                        File.WriteAllText(approach, $"{start},{stop}");
                        if (rightEntrance) Report($"{log} server entrance=right");
                        Report($"{log} server approach distance={System.Math.Abs(start - stop)}");
                    }
                    File.WriteAllText(target + ".tmp", $"{x},{y}");
                    File.Move(target + ".tmp", target, true);
                    bossReady = true;
                    break;
                }
                if (!bossReady) FailWipe($"no stocked natural {structure} chest with a connected entrance");
            }
            else if (!released)
            {
                var owners = Main.player.Where(player => player.active && player.chest == moonboneChestIndex).ToArray();
                if (owners.Length > 1)
                { FailWipe($"natural {structure} chest has multiple owners"); return; }
                if (!matched && File.Exists(Path.Combine(root, "moonbone-observe.enabled")) && owners.Length == 1
                    && ++wormTicks >= 60)
                {
                    Report($"{log} server exclusive owner={owners[0].name}");
                    matched = true;
                }
            }
            else if (Main.chest[moonboneChestIndex].item.All(item => item.IsAir)
                && !Main.player.Any(player => player.active && player.chest == moonboneChestIndex))
            {
                var file = Main.ActiveWorldFileData;
                Chest savedChest = Main.chest[moonboneChestIndex];
                if (contend)
                {
                    if (!ShallowMineIsSpent(savedChest.x, savedChest.y)
                        || !File.Exists(Path.Combine(root, "shallow-mining-Reader0.txt"))
                        || !File.Exists(Path.Combine(root, "shallow-mining-Reader1.txt"))) return;
                    Report($"{log} server confirmed one mined cell and empty chest");
                }
                else if (mine && (!ShallowMineIsSpent(savedChest.x, savedChest.y) || !File.Exists(miningInventory))) return;
                if (file.IsCloudSave || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Worlds", "SummonProbe.wld")))
                { FailWipe($"unexpected {structure} audit world path"); return; }
                WorldFile.SaveWorld(false);
                Report($"{log} server emptied, released and saved");
                role = null;
            }
            return;
        }

        var local = Main.LocalPlayer;
        if (!local.active || !File.Exists(target)) return;
        string[] coordinates = File.ReadAllText(target).Split(',');
        if (coordinates.Length != 2 || !int.TryParse(coordinates[0], out int chestX)
            || !int.TryParse(coordinates[1], out int chestY)) return;
        local.immune = true;
        local.immuneTime = 2;
        local.noFallDmg = true;
        if (local.dead)
        { FailWipe($"player died before opening {structure} chest: {role}"); return; }
        if (greenwoodBrewing)
        {
            BrewGreenwoodSupplies(local, chestX, chestY, log);
            return;
        }
        if (workshopSmelting)
        {
            if (workshopSmithing)
                SmithWorkshopChain(local, chestX, chestY, log);
            else
                SmeltWorkshopSupplies(local, chestX, chestY, log, smith);
            return;
        }
        if (shallowMining)
        {
            if (contend)
                CheckShallowMiningContest(local, chestX, chestY, log, root, miningInventory);
            else
                CheckShallowMining(local, chestX, chestY, log, miningInventory);
            return;
        }
        if (walkToChest && !moonboneChestReached)
        {
            WalkToCaveChest(local, approach, chestX, chestY, log, hasSteps: site == ChestSite.Moonbone,
                descend: site == ChestSite.ThunderShrine);
            return;
        }
        if (local.chest < 0)
        {
            if (!walkToChest)
                local.Center = new Vector2(chestX * 16 - 12, (chestY + 2) * 16 - local.height / 2f);
            local.velocity = Vector2.Zero;
            local.fallStart = (int)(local.position.Y / 16);
            if (++wormTicks % 30 == 0)
            {
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                if (Main.tile[chestX, chestY].HasTile)
                {
                    if (reload || File.Exists(Path.Combine(root, "moonbone-contend.enabled")))
                    {
                        NetMessage.SendData(MessageID.RequestChestOpen, number: chestX, number2: chestY);
                        if (!reload && !matched)
                        {
                            Report($"{log} {role} requested");
                            matched = true;
                        }
                    }
                    else if (!bossReady)
                    {
                        Report($"{log} {role} ready");
                        bossReady = true;
                    }
                }
            }
            if ((reload || released) && wormTicks > 3600) FailWipe($"{structure} chest open timed out for {role}");
            return;
        }

        int opened = local.chest;
        Chest chest = Main.chest[opened];
        if (chest == null || chest.x != chestX || chest.y != chestY)
        { FailWipe($"unexpected {structure} chest for {role}"); return; }
        if (!reload && !released) return;
        if (reload)
        {
            string kind = site switch
            {
                ChestSite.GreenwoodGarden => "Garden",
                ChestSite.FurnaceWorkshop => "Workshop",
                ChestSite.SectRuin => "Hall",
                ChestSite.ShallowChamber => "Chamber",
                ChestSite.Moonbone => "Terrace",
                ChestSite.HeavenCourt => "Court",
                ChestSite.ThunderShrine => "Shrine",
                _ => null
            };
            if (!CheckSupplyLedgerNotice(local, chestX, chestY, kind, log)) return;
        }
        bool saveSectWinner = false;
        if (site == ChestSite.SectRuin) supplies = SectRuinChestSupplies(chest);
        if (!reload && supplies != null && ChestHasSupplies(chest, supplies))
        {
            string failure = TakeChestSupplies(local, chest, supplies);
            if (failure != null) { FailWipe(failure); return; }
            Report($"{log} {role} collected {string.Join('/', supplies.Select(supply => supply.Stack))}");
            saveSectWinner = saveSectSupplies;
            if (smelt)
            {
                workshopSmelting = true;
                wormTicks = 0;
            }
            if (site == ChestSite.GreenwoodGarden && File.Exists(Path.Combine(Main.SavePath, "greenwood-garden-brew.enabled")))
            {
                greenwoodBrewing = true;
                wormTicks = 0;
            }
            if (mine)
            {
                shallowMining = true;
                shallowMineStoneBefore = CountShallowStones(local);
                wormTicks = 0;
            }
        }
        else
        {
            if (chest.item.Any(item => !item.IsAir))
            { FailWipe($"second client reopened a stocked {structure} chest"); return; }
            Report($"{log} {role} opened empty");
            if (reload && saveSectSupplies)
                Report($"{log} {role} reloaded sect inventory {string.Join('/', SectRuinInventory(local))}");
            if (reload && smelt)
            {
                if (!HasWorkshopInventory(local, bars: smith ? 2 : 3, ore: 0, chain: smith ? 15 : 0))
                { FailWipe($"workshop smelter reloaded with unexpected inventory: {role}"); return; }
                Report($"{log} {role} reloaded workshop inventory {WorkshopInventoryEvidence(smith)}");
            }
            if (reload && site == ChestSite.GreenwoodGarden
                && File.Exists(Path.Combine(Main.SavePath, "greenwood-garden-brew.enabled")))
            {
                if (CountCarriedItem(local, ItemID.RegenerationPotion) != 2
                    || GreenwoodChestSupplies.Any(supply => CountCarriedItem(local, supply.Type) != 0))
                { FailWipe($"Greenwood brewer reloaded with unexpected potions or ingredients: {role}"); return; }
                Report($"{log} {role} reloaded brewing inventory potions=2 ingredients=0");
            }
            if (mine && reload)
            {
                if (!ShallowMineIsSpent(chestX, chestY))
                { FailWipe("client received restored ore or lost adjacent ore after restart"); return; }
                Report($"{log} {role} confirmed mined cell after restart");
                string[] evidence = File.ReadAllText(miningInventory).Split(',');
                if (evidence.Length != 2 || evidence[0] != role || !int.TryParse(evidence[1], out int expected)
                    || expected < (contend ? 0 : 1) || CountShallowStones(local) != expected)
                { FailWipe($"shallow miner did not reload the saved stone inventory: {role}"); return; }
                Report($"{log} {role} reloaded mining inventory stones={expected}");
            }
        }
        local.chest = -1;
        NetMessage.SendData(MessageID.SyncPlayerChest, number: -1);
        if (saveSectWinner)
        {
            int[] inventory = SectRuinInventory(local);
            if (!inventory.SequenceEqual(supplies.Select(supply => supply.Stack)))
            { FailWipe("Sect ruin winner has unexpected inventory before saving"); return; }
            if (!SaveChestAuditCharacter(local)) return;
            Report($"{log} {role} saved sect inventory {string.Join('/', inventory)}");
        }
        if (contend && !reload)
        {
            shallowMining = true;
            shallowMineStoneBefore = CountShallowStones(local);
            wormTicks = 0;
        }
        if (!shallowMining && !greenwoodBrewing && !workshopSmelting)
        {
            if (mine && !reload)
            {
                // The observer has finished opening the chest. Keep their pickup range away from the mine.
                local.Center = new Vector2((chestX + 7) * 16, local.Center.Y);
                local.velocity = Vector2.Zero;
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            role = null;
        }
    }

    private int moonboneChestIndex;
    private string expectedSupplyNotice;
    private int supplyNoticeCount;
    private bool greenwoodBrewing;
    private bool workshopSmelting, workshopSmithing;
    private bool moonboneChestWalking, moonboneChestReached;
    private bool shallowMining;
    private bool shallowMineReady, shallowMineStruck;
    private int shallowMineSettledTicks;
    private int shallowMineStoneBefore;

    private bool CheckSupplyLedgerNotice(Player player, int chestX, int chestY, string kind, string log)
    {
        if (kind == null) return true;
        var ledger = new Item(ModContent.ItemType<Content.Items.Guides.SectLedger>()).ModItem;
        var origin = player.Center.ToTileCoordinates();
        string offset = NearbySupplyGuide.RelativeLocation(origin, new Point(chestX, chestY));
        expectedSupplyNotice = ledger.GetLocalization("Guidance.Supply" + kind).Format(offset);
        supplyNoticeCount = 0;
        int previous = player.altFunctionUse;
        try
        {
            if (!ledger.AltFunctionUse(player)) { FailWipe("Sect Ledger did not accept its alternate use"); return false; }
            player.altFunctionUse = 2;
            ledger.UseItem(player);
            if (supplyNoticeCount == 1)
            {
                Report($"{log} {role} read ledger hint for empty chest");
                return true;
            }
            FailWipe($"Sect Ledger emitted {supplyNoticeCount} matching {kind} supply hints");
            return false;
        }
        finally
        {
            expectedSupplyNotice = null;
            player.altFunctionUse = previous;
        }
    }

    private void SmeltWorkshopSupplies(Player player, int chestX, int chestY, string log, bool smith)
    {
        int destination = (chestX - 5) * 16;
        if (++wormTicks > 240 || System.Math.Abs(player.Bottom.Y - (chestY + 2) * 16) > 6)
        { FailWipe($"workshop smelter could not reach the furnace: {player.Center}"); return; }
        if (player.Center.X > destination)
        {
            player.velocity.X = -2.5f;
            return;
        }
        player.velocity.X = 0;
        player.AdjTiles();
        int slot = System.Array.FindIndex(player.inventory, 0, 50, item => item.IsAir);
        if (slot < 0 || !player.adjTile[TileID.Furnaces] || !Main.mouseItem.IsAir
            || !HasWorkshopInventory(player, bars: 0, ore: 9))
        { FailWipe("workshop smelting requires the furnace and the collected supplies"); return; }
        for (int batch = 1; batch <= 3; batch++)
        {
            Recipe recipe = AvailableChestRecipe(ItemID.IronBar);
            if (recipe == null) { FailWipe($"workshop recipe unavailable for batch {batch}"); return; }
            Main.CraftItem(recipe);
            if (Main.mouseItem.type != ItemID.IronBar || Main.mouseItem.stack != 1)
            { FailWipe($"workshop smelting produced an unexpected result for batch {batch}"); return; }
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);
            if (!Main.mouseItem.IsAir || !HasWorkshopInventory(player, bars: batch, ore: 9 - 3 * batch))
            { FailWipe($"workshop inventory mismatch after batch {batch}"); return; }
        }
        if (AvailableChestRecipe(ItemID.IronBar) != null) { FailWipe("workshop supplied a fourth iron bar"); return; }
        if (smith)
        {
            if (AvailableChestRecipe(ItemID.Chain) != null) { FailWipe("workshop chain available before reaching the anvil"); return; }
            workshopSmithing = true;
            wormTicks = 0;
            return;
        }
        SaveWorkshopCrafter(player, log, smith: false);
    }

    private void SmithWorkshopChain(Player player, int chestX, int chestY, string log)
    {
        int destination = (chestX + 9) * 16;
        if (++wormTicks > 300 || System.Math.Abs(player.Bottom.Y - (chestY + 2) * 16) > 6)
        { FailWipe($"workshop smith could not reach the anvil: {player.Center}"); return; }
        if (player.Center.X < destination)
        {
            player.velocity.X = 2.5f;
            return;
        }
        player.velocity.X = 0;
        player.AdjTiles();
        int slot = System.Array.FindIndex(player.inventory, 0, 50, item => item.IsAir);
        Recipe recipe = AvailableChestRecipe(ItemID.Chain);
        if (slot < 0 || !player.adjTile[TileID.Anvils] || recipe == null || !Main.mouseItem.IsAir)
        { FailWipe("workshop chain recipe unavailable at the anvil"); return; }
        Main.CraftItem(recipe);
        if (Main.mouseItem.type != ItemID.Chain || Main.mouseItem.stack != 15)
        { FailWipe("workshop chain recipe did not produce fifteen chains"); return; }
        Main.mouseLeft = Main.mouseLeftRelease = true;
        ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);
        if (!Main.mouseItem.IsAir || !HasWorkshopInventory(player, bars: 2, ore: 0, chain: 15))
        { FailWipe("workshop inventory mismatch after crafting chain"); return; }
        SaveWorkshopCrafter(player, log, smith: true);
    }

    private void SaveWorkshopCrafter(Player player, string log, bool smith)
    {
        if (!SaveChestAuditCharacter(player)) return;
        Report($"{log} {role} saved workshop inventory {WorkshopInventoryEvidence(smith)}");
        role = null;
    }

    private static string WorkshopInventoryEvidence(bool smith) =>
        smith ? "bars=2 ore=0 wood=10 recall=1 chain=15" : "bars=3 ore=0 wood=10 recall=1";

    private static bool HasWorkshopInventory(Player player, int bars, int ore, int chain = 0) =>
        CountCarriedItem(player, ItemID.IronBar) == bars && CountCarriedItem(player, ItemID.IronOre) == ore
        && CountCarriedItem(player, ItemID.Wood) == 10 && CountCarriedItem(player, ItemID.RecallPotion) == 1
        && CountCarriedItem(player, ItemID.Chain) == chain;

    private static Recipe AvailableChestRecipe(int type)
    {
        Recipe.FindRecipes();
        return Main.availableRecipe.Take(Main.numAvailableRecipes).Select(index => Main.recipe[index])
            .FirstOrDefault(recipe => recipe.createItem.type == type);
    }

    private void BrewGreenwoodSupplies(Player player, int chestX, int chestY, string log)
    {
        int destination = (chestX + 5) * 16;
        if (++wormTicks > 240 || System.Math.Abs(player.Bottom.Y - (chestY + 2) * 16) > 6)
        { FailWipe($"Greenwood brewer could not reach the bottle station: {player.Center}"); return; }
        if (player.Center.X < destination)
        {
            player.velocity.X = 2.5f;
            return;
        }
        player.velocity.X = 0;
        player.AdjTiles();

        int Count(int type) => CountCarriedItem(player, type);
        int slot = System.Array.FindIndex(player.inventory, 0, 50, item => item.IsAir);
        if (slot < 0 || !player.adjTile[TileID.Bottles] || !Main.mouseItem.IsAir
            || Count(ItemID.RegenerationPotion) != 0 || GreenwoodChestSupplies.Any(supply => Count(supply.Type) != supply.Stack))
        { FailWipe("Greenwood brewing requires the bottle station and exactly the collected ingredients"); return; }
        for (int batch = 1; batch <= 2; batch++)
        {
            Recipe recipe = AvailableChestRecipe(ItemID.RegenerationPotion);
            if (recipe == null) { FailWipe($"Greenwood regeneration recipe unavailable for batch {batch}"); return; }
            Main.CraftItem(recipe);
            if (Main.mouseItem.type != ItemID.RegenerationPotion || Main.mouseItem.stack != 1
                || GreenwoodChestSupplies.Any(supply => Count(supply.Type) != supply.Stack - batch))
            { FailWipe($"Greenwood brewing produced an unexpected result for batch {batch}"); return; }
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);
            if (!Main.mouseItem.IsAir || Count(ItemID.RegenerationPotion) != batch)
            { FailWipe($"Greenwood potion failed to enter inventory for batch {batch}"); return; }
        }
        if (AvailableChestRecipe(ItemID.RegenerationPotion) != null) { FailWipe("Greenwood supplied an unexpected third batch"); return; }
        Report($"{log} {role} brewed 2 regeneration potions at bottle station");
        if (!SaveChestAuditCharacter(player)) return;
        Report($"{log} {role} saved brewing inventory");
        role = null;
    }

    private static int CountCarriedItem(Player player, int type) =>
        player.inventory.Where(item => item.type == type).Sum(item => item.stack);

    private static bool HasShallowOre(int x, int y) =>
        Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<SpiritOreTile>();

    private static bool ShallowMineIsSpent(int chestX, int chestY) =>
        !Main.tile[chestX - 6, chestY + 2].HasTile && HasShallowOre(chestX - 2, chestY + 2);

    private static int CountShallowStones(Player player) =>
        player.inventory.Where(item => item.type == ModContent.ItemType<LowGradeSpiritStone>()).Sum(item => item.stack);

    private void CheckShallowMiningContest(Player player, int chestX, int chestY, string log, string root, string miningInventory)
    {
        int x = chestX - 6, y = chestY + 2;
        bool orePresent = HasShallowOre(x, y);
        float target = x * 16 + (orePresent ? 24 : 8);
        player.velocity.X = System.Math.Clamp((target - player.Center.X) * 0.3f, -2.5f, 2.5f);
        if (++wormTicks > 3600)
        { FailWipe("shallow mining contest timed out"); return; }
        if (System.Math.Abs(player.Center.X - target) > 3) return;
        if (!shallowMineReady)
        {
            if (!orePresent) { FailWipe("contested ore was already mined"); return; }
            Report($"{log} {role} mine ready");
            shallowMineReady = true;
        }
        if (!File.Exists(Path.Combine(root, "shallow-first-strikes.enabled"))) return;
        if (!shallowMineStruck)
        {
            if (!orePresent) { FailWipe("contested ore disappeared before both initial strikes"); return; }
            player.PickTile(x, y, new Item(ItemID.CopperPickaxe).pick);
            Report($"{log} {role} struck intact ore");
            shallowMineStruck = true;
            return;
        }
        if (!File.Exists(Path.Combine(root, "shallow-finish-mining.enabled"))) return;
        if (orePresent)
        {
            if (wormTicks % 12 == 0) player.PickTile(x, y, new Item(ItemID.CopperPickaxe).pick);
            return;
        }
        if (!ShallowMineIsSpent(chestX, chestY))
        { FailWipe("adjacent shallow ore changed during the contest"); return; }
        if (++shallowMineSettledTicks < 90) return;
        int received = CountShallowStones(player) - shallowMineStoneBefore;
        if (received is < 0 or > 1)
        { FailWipe($"invalid contested mining inventory delta={received}"); return; }
        Report($"{log} {role} contested stones={received}");
        SaveShallowMiner(player, CountShallowStones(player), log, miningInventory);
    }

    private void CheckShallowMining(Player player, int chestX, int chestY, string log, string miningInventory)
    {
        int x = chestX - 6, y = chestY + 2;
        bool orePresent = HasShallowOre(x, y);
        float target = x * 16 + (orePresent ? 24 : 8);
        player.velocity.X = System.Math.Clamp((target - player.Center.X) * 0.3f, -2.5f, 2.5f);
        if (++wormTicks > 600)
        {
            int stone = ModContent.ItemType<LowGradeSpiritStone>();
            var drops = Main.item.Where(item => item.active && item.type == stone)
                .Select(item => item.Center).ToArray();
            FailWipe($"shallow chamber mining or pickup timed out: ore={orePresent} player={player.Center} stones={string.Join(' ', drops)}");
            return;
        }
        if (System.Math.Abs(player.Center.X - target) > 3) return;
        if (orePresent && wormTicks % 12 == 0)
            player.PickTile(x, y, new Item(ItemID.CopperPickaxe).pick);
        int received = CountShallowStones(player) - shallowMineStoneBefore;
        if (received == 0) return;
        if (received != 1 || !ShallowMineIsSpent(chestX, chestY))
        { FailWipe($"unexpected shallow mining result stones={received}"); return; }
        Report($"{log} {role} mined and picked up 1 stone");
        SaveShallowMiner(player, shallowMineStoneBefore + received, log, miningInventory);
    }

    private void SaveShallowMiner(Player player, int total, string log, string miningInventory)
    {
        if (!SaveChestAuditCharacter(player)) return;
        File.WriteAllText(miningInventory + ".tmp", $"{role},{total}");
        File.Move(miningInventory + ".tmp", miningInventory, true);
        Report($"{log} {role} saved mining inventory stones={total}");
        role = null;
    }

    private bool SaveChestAuditCharacter(Player player)
    {
        var file = Main.ActivePlayerFileData;
        string expectedPath = Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr"));
        if (file.IsCloudSave || file.Player != player || (role != "Reader0" && role != "Reader1")
            || Path.GetFullPath(file.Path) != expectedPath)
        { FailWipe("unexpected chest audit character path"); return false; }
        Player.SavePlayer(file);
        if (!File.Exists(expectedPath) || !File.Exists(Path.ChangeExtension(expectedPath, ".tplr")))
        { FailWipe("chest audit character save files are missing"); return false; }
        return true;
    }

    private void WalkToCaveChest(Player player, string approach, int chestX, int chestY, string log, bool hasSteps, bool descend)
    {
        var coordinates = File.ReadAllText(approach).Split(',');
        if (coordinates.Length != 2 || !int.TryParse(coordinates[0], out int start)
            || !int.TryParse(coordinates[1], out int stop) || start == stop)
        { FailWipe("invalid Moonbone chest approach"); return; }
        int floor = (chestY + 2) * 16;
        if (descend && !thunderLanded)
        {
            if (!TryThunderLanding(player, start / 16, chestY + 2, log)) return;
            thunderLanded = true;
            moonboneChestWalking = true;
            wormTicks = 0;
        }
        int direction = System.Math.Sign(stop - start);
        bool crossesSteps = hasSteps && direction > 0;
        player.fallStart = (int)(player.position.Y / 16);
        if (!moonboneChestWalking)
        {
            player.position = new Vector2(start - player.width / 2f, floor - player.height);
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16);
            // Collision can return zero on a fully loaded landing. Use the client section map.
            int floorRow = chestY + 2;
            int left = (int)player.position.X / 16, right = (int)(player.Right.X - 1f) / 16;
            int top = (int)player.position.Y / 16;
            if (!Main.sectionManager.TileLoaded(left, top) || !Main.sectionManager.TileLoaded(right, top)
                || !Main.sectionManager.TileLoaded(left, floorRow) || !Main.sectionManager.TileLoaded(right, floorRow)
                || !Main.sectionManager.TileLoaded(chestX, chestY) || !Main.tile[chestX, chestY].HasTile)
            {
                if (++wormTicks > 600) FailWipe($"{log} approach tiles did not load at {player.position}");
                if (wormTicks % 30 == 0) NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                return;
            }
            moonboneChestWalking = true;
            wormTicks = 0;
        }
        if (++wormTicks > 600 || player.Bottom.Y > floor + 6 || (!crossesSteps && player.Bottom.Y < floor - 6))
        { FailWipe($"Moonbone chest approach stopped at {player.Center}"); return; }
        if (crossesSteps && player.Bottom.Y <= floor - 4 * 16 + 6)
            moonboneChestClimbed = true;
        if ((player.Center.X - stop) * direction >= 0)
        {
            player.velocity.X = 0;
            if (System.Math.Abs(player.Bottom.Y - floor) > 6) return;
            if (crossesSteps && !moonboneChestClimbed)
            { FailWipe("Moonbone chest approach missed the raised terrace"); return; }
            Report($"{log} {role} walked distance={(int)System.Math.Abs(start - player.Center.X)} ticks={wormTicks}");
            moonboneChestReached = true;
            wormTicks = 0;
            return;
        }
        float speed = 2.5f * direction;
        if (crossesSteps
            && Collision.TileCollision(player.position, Vector2.UnitY, player.width, player.height).Y == 0f
            && Collision.TileCollision(player.position, new Vector2(speed, 0), player.width, player.height).X != speed)
            player.velocity.Y = -6.5f;
        player.velocity.X = speed;
    }

    private bool moonboneChestClimbed;

    private static bool ChestHasSupplies(Chest chest, (int Type, int Stack)[] supplies) =>
        chest.item.Take(supplies.Length).Select(item => (item.type, item.stack))
            .SequenceEqual(supplies) && chest.item.Skip(supplies.Length).All(item => item.IsAir);

    private static (int Type, int Stack)[] SectRuinChestSupplies(Chest chest)
    {
        int stones = chest.item[0].stack, shards = chest.item[1].stack, recall = chest.item[2].stack;
        if (stones is < 6 or > 10 || shards is < 2 or > 4 || recall is < 1 or > 2) return null;
        (int Type, int Stack)[] bundle =
            [(ModContent.ItemType<LowGradeSpiritStone>(), stones), (ModContent.ItemType<ArtifactBlankShard>(), shards),
                (ItemID.RecallPotion, recall), (ItemID.Torch, 10)];
        return ChestHasSupplies(chest, bundle) ? bundle : null;
    }

    private static int[] SectRuinInventory(Player player) =>
        [CountCarriedItem(player, ModContent.ItemType<LowGradeSpiritStone>()),
            CountCarriedItem(player, ModContent.ItemType<ArtifactBlankShard>()),
            CountCarriedItem(player, ItemID.RecallPotion), CountCarriedItem(player, ItemID.Torch)];

    private static string TakeChestSupplies(Player player, Chest chest, (int Type, int Stack)[] supplies)
    {
        if (!Main.mouseItem.IsAir) return "chest transfer requires an empty cursor";
        for (int slot = 0; slot < supplies.Length; slot++)
        {
            int destination = System.Array.FindIndex(player.inventory, 0, 50, item => item.IsAir);
            if (destination < 0) return "no free inventory space for chest supplies";
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(chest.item, ItemSlot.Context.ChestItem, slot);
            Main.mouseLeft = Main.mouseLeftRelease = true;
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, destination);
            Item supply = player.inventory[destination];
            if (!chest.item[slot].IsAir || !Main.mouseItem.IsAir
                || (supply.type, supply.stack) != supplies[slot])
                return $"chest supply transfer failed at slot {slot}";
        }
        return null;
    }
}
